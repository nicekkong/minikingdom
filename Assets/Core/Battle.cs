using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    public enum BattleState { Preparing, Fighting, Intermission, Won, Lost }

    /// <summary>한 판의 전투 규칙. Tick으로만 시간이 흐른다.</summary>
    public class Battle
    {
        public const float IntermissionSeconds = 12f;
        const float SpawnEpsilon = 1e-5f;
        const float RangeEpsilon = 1e-4f;
        const float BurnReportSeconds = 0.5f;

        readonly BattleConfig _config;
        readonly List<Enemy> _enemies = new List<Enemy>();
        readonly List<BattleEvent> _events = new List<BattleEvent>();
        readonly List<Tower> _towers = new List<Tower>();
        readonly List<Projectile> _projectiles = new List<Projectile>();
        readonly List<FirePatch> _fires = new List<FirePatch>();
        int[] _spawned = new int[0]; // 현재 웨이브의 묶음별로 내보낸 수
        float _waveTime;
        int _nextEnemyId = 1;
        int _nextTowerId = 1;
        int _nextProjectileId = 1;

        public Battle(BattleConfig config)
        {
            _config = config;
            Gold = config.StartGold;
            Lives = config.StartLives;
            State = BattleState.Preparing;
        }

        public BattleState State { get; private set; }
        public int Gold { get; private set; }
        public int Lives { get; private set; }
        public int WavesStarted { get; private set; }
        public float Countdown { get; private set; }

        /// <summary>적 목록. 죽거나 통과한 적은 같은 Tick 안에서 빠진다. Damage로 죽인 적도 목록은 Tick에서만 바뀌므로 순회 중 호출해도 안전하며, 순회할 때 Alive를 확인한다.</summary>
        public IReadOnlyList<Enemy> Enemies => _enemies;

        public IReadOnlyList<Tower> Towers => _towers;
        public IReadOnlyList<Projectile> Projectiles => _projectiles;
        public IReadOnlyList<FirePatch> Fires => _fires;

        public bool StartNextWave()
        {
            if (State == BattleState.Preparing)
            {
                BeginWave();
                return true;
            }
            if (State == BattleState.Intermission)
            {
                Gold += (int)Math.Ceiling(Countdown);
                BeginWave();
                return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            if (State == BattleState.Won || State == BattleState.Lost) return;
            if (State == BattleState.Intermission) CountDownIntermission(dt);
            if (State == BattleState.Fighting)
            {
                _waveTime += dt;
                MoveEnemies(dt);
                SpawnDueEnemies();
                UpdateTowers(dt);
                UpdateProjectiles(dt);
                UpdateFires(dt);
                RemoveDeadEnemies();
                CheckLost();
                CheckWaveCleared();
            }
            else if (State == BattleState.Intermission)
            {
                // 남은 돌과 불은 웨이브 사이에도 끝까지 간다.
                UpdateProjectiles(dt);
                UpdateFires(dt);
            }
        }

        public PlacementResult CheckPlacement(Vec2 pos)
        {
            var circles = new List<Circle>(_towers.Count);
            foreach (Tower t in _towers) circles.Add(new Circle(t.Position, TowerCatalog.Radius));
            return Placement.Check(_config.Map, pos, TowerCatalog.Radius, circles);
        }

        /// <summary>타워를 세운다. 끝난 전투이거나, 자리가 안 되거나, 금화가 모자라면 false이고 아무것도 바뀌지 않는다.</summary>
        public bool TryPlace(TowerKind kind, Vec2 pos, out Tower tower)
        {
            tower = null;
            if (State == BattleState.Won || State == BattleState.Lost) return false;
            if (CheckPlacement(pos) != PlacementResult.Ok) return false;
            int cost = TowerCatalog.Cost(kind, Tier.Base);
            if (Gold < cost) return false;

            Gold -= cost;
            tower = new Tower(_nextTowerId++, kind, pos, cost);
            _towers.Add(tower);
            Raise(BattleEventType.TowerPlaced, tower.Id, pos, cost);
            return true;
        }

        public void DrainEvents(List<BattleEvent> into)
        {
            into.AddRange(_events);
            _events.Clear();
        }

        /// <summary>적에게 피해를 준다. 목록은 건드리지 않으므로 Enemies를 순회하며 불러도 안전하다(죽은 적은 다음 정리 단계에서 빠진다).</summary>
        public void Damage(Enemy e, float amount)
        {
            if (State == BattleState.Won || State == BattleState.Lost) return;
            Hit(e, amount, true);
        }

        // direct가 거짓이면 불 피해다. EnemyHit는 바로 올리지 않고 모아 두었다가 FlushBurn에서 올린다.
        void Hit(Enemy e, float amount, bool direct)
        {
            if (e == null || !e.Alive) return;
            Vec2 pos = PositionOf(e);
            e.Hp -= amount;
            if (direct) Raise(BattleEventType.EnemyHit, e.Id, pos, amount);
            else e.BurnAccum += amount;
            if (e.Hp > 0f) return;

            FlushBurn(e);
            e.Alive = false;
            Gold += e.Def.Reward;
            Raise(BattleEventType.EnemyDied, e.Id, pos, e.Def.Reward);
        }

        // ---- Tick 단계 ----

        void CountDownIntermission(float dt)
        {
            Countdown -= dt;
            if (Countdown <= 0f) BeginWave();
        }

        void MoveEnemies(float dt)
        {
            float length = _config.Map.Path.Length;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive) continue;

                float moving = dt;
                if (e.StunLeft > 0f)
                {
                    float stunned = Math.Min(e.StunLeft, dt);
                    e.StunLeft -= stunned;
                    moving -= stunned;
                }
                e.Distance += e.Def.Speed * moving;
                if (e.Distance >= length) Leak(e);
            }
        }

        void SpawnDueEnemies()
        {
            WaveDef wave = _config.Waves[WavesStarted - 1];
            for (int g = 0; g < wave.Groups.Count; g++)
            {
                SpawnGroup group = wave.Groups[g];
                while (_spawned[g] < group.Count && group.TimeOf(_spawned[g]) <= _waveTime + SpawnEpsilon)
                {
                    float late = Math.Max(0f, _waveTime - group.TimeOf(_spawned[g]));
                    _spawned[g]++;
                    Spawn(group.Kind, late);
                }
            }
        }

        void RemoveDeadEnemies() => _enemies.RemoveAll(e => !e.Alive);

        // ---- 타워와 투사체 ----

        void UpdateTowers(float dt)
        {
            for (int i = 0; i < _towers.Count; i++) UpdateTower(_towers[i], dt);
        }

        void UpdateTower(Tower t, float dt)
        {
            if (t.Cooldown > 0f) t.Cooldown -= dt;

            if (t.BurstLeft > 0)
            {
                t.BurstTimer -= dt;
                while (t.BurstLeft > 0 && t.BurstTimer <= 0f)
                {
                    Enemy target = KeepOrPickTarget(t);
                    if (target == null)
                    {
                        t.BurstLeft = 0; // 사거리 안에 아무도 없으면 남은 화살은 버린다.
                        break;
                    }
                    Launch(t, target);
                    t.BurstLeft--;
                    t.BurstTimer += TowerCatalog.BurstInterval;
                }
                return;
            }

            Enemy picked = PickTarget(t);
            t.TargetId = picked?.Id;
            if (picked == null || t.Cooldown > 0f) return;

            Launch(t, picked);
            t.Cooldown += t.Stats.Interval;
            t.BurstLeft = t.Stats.Burst - 1;
            t.BurstTimer = TowerCatalog.BurstInterval;
        }

        Enemy KeepOrPickTarget(Tower t)
        {
            if (t.TargetId.HasValue)
            {
                foreach (Enemy e in _enemies)
                    if (e.Id == t.TargetId.Value && e.Alive && InRange(t, e)) return e;
            }
            Enemy picked = PickTarget(t);
            t.TargetId = picked?.Id;
            return picked;
        }

        Enemy PickTarget(Tower t)
        {
            Enemy best = null;
            float bestScore = 0f;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || !InRange(t, e)) continue;

                float score;
                switch (t.Priority)
                {
                    case TargetPriority.Strongest: score = e.Hp; break;
                    case TargetPriority.Closest: score = -Vec2.Distance(t.Position, PositionOf(e)); break;
                    default: score = e.Distance; break;
                }
                if (best == null || score > bestScore)
                {
                    best = e;
                    bestScore = score;
                }
            }
            return best;
        }

        bool InRange(Tower t, Enemy e)
        {
            TowerStats s = t.Stats;
            float d = Vec2.Distance(t.Position, PositionOf(e));
            return d <= s.Range + RangeEpsilon && d >= s.MinRange;
        }

        void Launch(Tower t, Enemy target)
        {
            TowerStats s = t.Stats;
            Projectile p;
            if (t.Kind == TowerKind.Archer)
            {
                p = new Projectile(_nextProjectileId++, t.Kind, t.Position, PositionOf(target)) { Target = target };
            }
            else
            {
                // 돌이 떨어질 때까지 적이 걸을 곳을 겨눈다. 멈춰 있는 동안은 걷지 않는다.
                float walking = Math.Max(0f, TowerCatalog.BoulderFlightTime - target.StunLeft);
                Vec2 aim = _config.Map.Path.PointAt(target.Distance + target.Def.Speed * walking);
                p = new Projectile(_nextProjectileId++, t.Kind, t.Position, aim);
            }
            p.Damage = s.Damage;
            p.Splash = s.Splash;
            p.Stun = s.Stun;
            p.FireDps = s.FireDps;
            p.FireTime = s.FireTime;
            _projectiles.Add(p);
            Raise(BattleEventType.TowerFired, t.Id, t.Position, 0f);
        }

        void UpdateProjectiles(float dt)
        {
            int keep = 0;
            for (int i = 0; i < _projectiles.Count; i++)
            {
                Projectile p = _projectiles[i];
                bool flying = p.Kind == TowerKind.Archer ? StepArrow(p, dt) : StepBoulder(p, dt);
                if (flying) _projectiles[keep++] = p;
            }
            _projectiles.RemoveRange(keep, _projectiles.Count - keep);
        }

        // 날고 있으면 true.
        bool StepArrow(Projectile p, float dt)
        {
            Enemy target = p.Target;
            if (!target.Alive) return false; // 죽었거나 통과했으면 말없이 사라진다.

            Vec2 current = p.Position;
            Vec2 goal = PositionOf(target);
            float remaining = Vec2.Distance(current, goal);
            float step = TowerCatalog.ArrowSpeed * dt;
            if (step >= remaining)
            {
                Raise(BattleEventType.ProjectileImpact, p.Id, goal, 0f);
                Damage(target, p.Damage);
                return false;
            }
            p.From = current;
            p.To = goal;
            p.Progress = step / remaining;
            return true;
        }

        bool StepBoulder(Projectile p, float dt)
        {
            p.Elapsed += dt;
            if (p.Elapsed < TowerCatalog.BoulderFlightTime)
            {
                p.Progress = p.Elapsed / TowerCatalog.BoulderFlightTime;
                return true;
            }
            p.Progress = 1f;
            Land(p);
            return false;
        }

        void Land(Projectile p)
        {
            Raise(BattleEventType.ProjectileImpact, p.Id, p.To, p.Splash);
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || Vec2.Distance(PositionOf(e), p.To) > p.Splash + RangeEpsilon) continue;
                Damage(e, p.Damage);
                if (e.Alive) e.StunLeft = Math.Max(e.StunLeft, p.Stun);
            }
            if (p.FireDps > 0f && p.FireTime > 0f)
            {
                _fires.Add(new FirePatch(p.To, p.Splash, p.FireDps, p.FireTime));
                Raise(BattleEventType.FireStarted, p.Id, p.To, p.Splash);
            }
        }

        void UpdateFires(float dt)
        {
            if (_fires.Count == 0) return;

            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive) continue;

                // 겹친 불은 가장 센 것 하나만 피해를 준다.
                Vec2 pos = PositionOf(e);
                float burn = 0f;
                foreach (FirePatch f in _fires)
                {
                    if (Vec2.Distance(pos, f.Position) > f.Radius + RangeEpsilon) continue;
                    burn = Math.Max(burn, f.Dps * Math.Min(dt, f.TimeLeft));
                }

                if (burn > 0f)
                {
                    Hit(e, burn, false);
                    if (!e.Alive) continue;
                    e.BurnClock += dt;
                    if (e.BurnClock >= BurnReportSeconds - RangeEpsilon) FlushBurn(e);
                }
                else if (e.BurnAccum > 0f)
                {
                    FlushBurn(e);
                }
            }

            foreach (FirePatch f in _fires) f.TimeLeft -= dt;
            _fires.RemoveAll(f => f.TimeLeft <= 0f);
        }

        void FlushBurn(Enemy e)
        {
            if (e.BurnAccum > 0f) Raise(BattleEventType.EnemyHit, e.Id, PositionOf(e), e.BurnAccum);
            e.BurnAccum = 0f;
            e.BurnClock = 0f;
        }

        void CheckLost()
        {
            if (Lives > 0) return;
            State = BattleState.Lost;
            Raise(BattleEventType.Lost, 0, default, 0f);
        }

        void CheckWaveCleared()
        {
            if (State != BattleState.Fighting || _enemies.Count > 0 || !AllSpawned()) return;

            int bonus = 40 + 10 * WavesStarted;
            Gold += bonus;
            Raise(BattleEventType.WaveCleared, WavesStarted, default, bonus);

            if (WavesStarted >= _config.Waves.Count)
            {
                State = BattleState.Won;
                Raise(BattleEventType.Won, 0, default, 0f);
            }
            else
            {
                State = BattleState.Intermission;
                Countdown = IntermissionSeconds;
            }
        }

        // ---- 도우미 ----

        void BeginWave()
        {
            WavesStarted++;
            _waveTime = 0f;
            _spawned = new int[_config.Waves[WavesStarted - 1].Groups.Count];
            State = BattleState.Fighting;
            Countdown = 0f;
            Raise(BattleEventType.WaveStarted, WavesStarted, default, 0f);
        }

        // late: 이번 Tick 안에서 나올 시각보다 늦은 만큼. 그만큼 이미 걸은 것으로 친다.
        void Spawn(EnemyKind kind, float late)
        {
            EnemyDef def = _config.Enemies[kind];
            var e = new Enemy(_nextEnemyId++, def) { Distance = def.Speed * late };
            _enemies.Add(e);
            Raise(BattleEventType.EnemySpawned, e.Id, PositionOf(e), 0f);
        }

        void Leak(Enemy e)
        {
            e.Alive = false;
            Lives = Math.Max(0, Lives - e.Def.LeakDamage);
            Raise(BattleEventType.EnemyLeaked, e.Id, _config.Map.Path.PointAt(e.Distance), e.Def.LeakDamage);
        }

        bool AllSpawned()
        {
            WaveDef wave = _config.Waves[WavesStarted - 1];
            for (int g = 0; g < wave.Groups.Count; g++)
                if (_spawned[g] < wave.Groups[g].Count) return false;
            return true;
        }

        Vec2 PositionOf(Enemy e) => _config.Map.Path.PointAt(e.Distance);

        void Raise(BattleEventType type, int id, Vec2 position, float amount) =>
            _events.Add(new BattleEvent(type, id, position, amount));
    }
}
