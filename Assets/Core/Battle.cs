using System;
using System.Collections.Generic;
using System.Linq;

namespace MiniKingdom.Core
{
    public enum BattleState { Preparing, Fighting, Intermission, Won, Lost }

    /// <summary>한 판의 전투 규칙. Tick으로만 시간이 흐른다.</summary>
    public partial class Battle
    {
        public const float IntermissionSeconds = 12f;
        const float SpawnEpsilon = 1e-5f;
        const float RangeEpsilon = 1e-4f;
        internal const float DamageReportSeconds = 0.5f;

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

        /// <summary>지금 다음 웨이브를 부르면 받는 금화. 웨이브 사이가 아니면 0이다.</summary>
        public int EarlyCallBonus => State == BattleState.Intermission ? (int)Math.Ceiling(Countdown) : 0;

        /// <summary>적 목록. 죽거나 통과한 적은 같은 Tick 안에서 빠진다. Damage로 죽인 적도 목록은 Tick에서만 바뀌므로 순회 중 호출해도 안전하며, 순회할 때 Alive를 확인한다.</summary>
        public IReadOnlyList<Enemy> Enemies => _enemies;

        public IReadOnlyList<Tower> Towers => _towers;
        public IReadOnlyList<Projectile> Projectiles => _projectiles;
        public IReadOnlyList<FirePatch> Fires => _fires;

        /// <summary>더 놓을 수 있는 금광 수.</summary>
        public int MinesLeft
        {
            get
            {
                int left = TowerCatalog.MaxMines;
                foreach (Tower t in _towers)
                    if (t.Kind == TowerKind.Mine) left--;
                return left;
            }
        }

        /// <summary>지금 전투를 저장할 모양으로 옮긴다. 웨이브 사이가 아니면 null. 쓰러뜨린 수(Kills)는 부르는 쪽이 적는다.</summary>
        public BattleSave Snapshot(string mapId)
        {
            if (State != BattleState.Intermission) return null;
            var save = new BattleSave { MapId = mapId, WavesCleared = WavesStarted, Gold = Gold, Lives = Lives };
            foreach (Tower t in _towers)
                save.Towers.Add(new SavedTower
                {
                    Kind = t.Kind, Tier = t.Tier, X = t.Position.X, Y = t.Position.Y, Priority = t.Priority, Invested = t.Invested,
                });
            save.Barracks = SnapshotBarracks();
            save.Hero = SnapshotHero();
            return save;
        }

        /// <summary>
        /// 저장한 웨이브 사이에서 이어 한다. 타워의 쿨다운은 0부터다. 이벤트는 내지 않는다.
        /// 지도나 웨이브 수가 맞지 않거나, 이미 진 판이거나, 지금 규칙으로 놓을 수 없는 타워가 하나라도 있거나,
        /// 영웅이나 훈련소의 값이 지금 규칙에 맞지 않으면 null.
        /// </summary>
        public static Battle Resume(BattleConfig config, BattleSave save)
        {
            if (save == null || save.MapId != config.Map.Id) return null;
            if (save.WavesCleared < 1 || save.WavesCleared >= config.Waves.Count || save.Lives <= 0 || save.Gold < 0) return null;

            var battle = new Battle(config)
            {
                Gold = save.Gold,
                Lives = save.Lives,
                WavesStarted = save.WavesCleared,
                State = BattleState.Intermission,
                Countdown = IntermissionSeconds,
            };
            foreach (SavedTower saved in save.Towers)
            {
                var pos = new Vec2(saved.X, saved.Y);
                if (battle.CheckPlacement(saved.Kind, pos) != PlacementResult.Ok) return null;
                var tower = new Tower(battle._nextTowerId++, saved.Kind, pos, saved.Invested)
                {
                    Tier = saved.Tier,
                    Priority = saved.Priority,
                };
                battle._towers.Add(tower);
            }
            if (!battle.ResumeBarracks(save.Barracks)) return null;
            if (!battle.ResumeHero(save.Hero)) return null;
            return battle;
        }

        public bool StartNextWave()
        {
            if (State == BattleState.Preparing)
            {
                BeginWave();
                return true;
            }
            if (State == BattleState.Intermission)
            {
                Gold += EarlyCallBonus;
                BeginWave();
                return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            if (State == BattleState.Won || State == BattleState.Lost) return;
            if (State == BattleState.Preparing)
            {
                // 첫 웨이브 전에도 부른 영웅과 병사는 걷는다.
                UpdateHero(dt);
                UpdateSoldiers(dt);
            }
            if (State == BattleState.Intermission) CountDownIntermission(dt);
            if (State == BattleState.Fighting)
            {
                _waveTime += dt;
                MoveEnemies(dt);
                SpawnDueEnemies();
                UpdateHero(dt);
                UpdateSoldiers(dt);
                UpdateTowers(dt);
                UpdateProjectiles(dt);
                UpdateFires(dt);
                UpdateAbilities(dt);
                RemoveDeadEnemies();
                CheckLost();
                CheckWaveCleared();
            }
            else if (State == BattleState.Intermission)
            {
                // 타워 쿨다운과 남은 돌, 불, 영웅과 병사(걷기, 회복, 부활)는 웨이브 사이에도 계속 간다.
                UpdateHero(dt);
                UpdateSoldiers(dt);
                UpdateTowers(dt);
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

        /// <summary>그 종류의 타워를 놓을 수 있는지. 자리가 되어도 금광이 이미 다 서 있으면 MineLimit, 훈련소가 다 서 있으면 BarracksLimit.</summary>
        public PlacementResult CheckPlacement(TowerKind kind, Vec2 pos)
        {
            PlacementResult result = CheckPlacement(pos);
            if (result == PlacementResult.Ok && kind == TowerKind.Mine && MinesLeft <= 0) return PlacementResult.MineLimit;
            if (result == PlacementResult.Ok && kind == TowerKind.Barracks && BarracksLeft <= 0) return PlacementResult.BarracksLimit;
            return result;
        }

        /// <summary>타워를 세운다. 끝난 전투이거나, 자리가 안 되거나, 금화가 모자라면 false이고 아무것도 바뀌지 않는다.</summary>
        public bool TryPlace(TowerKind kind, Vec2 pos, out Tower tower)
        {
            tower = null;
            if (State == BattleState.Won || State == BattleState.Lost) return false;
            if (CheckPlacement(kind, pos) != PlacementResult.Ok) return false;
            int cost = TowerCatalog.Cost(kind, Tier.Base);
            if (Gold < cost) return false;

            Gold -= cost;
            tower = new Tower(_nextTowerId++, kind, pos, cost);
            _towers.Add(tower);
            Raise(BattleEventType.TowerPlaced, tower.Id, pos, cost);
            if (kind == TowerKind.Barracks) AddSoldiers(tower);
            return true;
        }

        /// <summary>
        /// 타워를 한 단계 올린다. from은 화면이 보고 있던 단계라서 실제와 다르면 거절한다(빠른 두 번 누름 방지).
        /// 끝난 전투, 모르는 타워, 이어지지 않는 단계, 금화 부족이면 false이고 아무것도 바뀌지 않는다.
        /// 올리면 능력치는 바로 바뀌고, 남은 쿨다운은 새 간격 안으로 줄이며, 하던 연발은 멈춘다.
        /// </summary>
        public bool TryUpgrade(int towerId, Tier from, Tier to)
        {
            if (State == BattleState.Won || State == BattleState.Lost) return false;
            Tower t = FindTower(towerId);
            if (t == null || t.Tier != from) return false;
            if (!TowerCatalog.NextTiers(from).Contains(to)) return false;
            int cost = TowerCatalog.Cost(t.Kind, to);
            if (Gold < cost) return false;

            Gold -= cost;
            t.Invested += cost;
            t.Tier = to;
            t.Cooldown = Math.Min(t.Cooldown, t.Stats.Interval);
            t.BurstLeft = 0;
            if (t.Kind == TowerKind.Barracks) RefitSoldiers(t);
            Raise(BattleEventType.TowerUpgraded, t.Id, t.Position, (int)to);
            return true;
        }

        /// <summary>타워를 팔고 환급을 받는다. 끝난 전투이거나 모르는 타워이면 false이고 refund는 0이다.</summary>
        public bool TrySell(int towerId, out int refund)
        {
            refund = 0;
            if (State == BattleState.Won || State == BattleState.Lost) return false;
            Tower t = FindTower(towerId);
            if (t == null) return false;

            refund = RefundFor(t);
            Gold += refund;
            _towers.Remove(t);
            if (t.Kind == TowerKind.Barracks) RemoveSoldiers(t);
            Raise(BattleEventType.TowerSold, t.Id, t.Position, refund);
            return true;
        }

        /// <summary>판매 환급: 들인 금화의 70%, 소수점 아래는 버린다.</summary>
        public int RefundFor(Tower t) => t.Invested * 70 / 100;

        /// <summary>겨눌 적의 우선순위를 바꾼다. 모르는 타워면 아무 일도 없다.</summary>
        public void SetPriority(int towerId, TargetPriority priority)
        {
            Tower t = FindTower(towerId);
            if (t != null) t.Priority = priority;
        }

        public void DrainEvents(List<BattleEvent> into)
        {
            into.AddRange(_events);
            _events.Clear();
        }

        /// <summary>적에게 피해를 준다. 목록은 건드리지 않으므로 Enemies를 순회하며 불러도 안전하다(죽은 적은 다음 정리 단계에서 빠진다).</summary>
        public void Damage(Enemy e, float amount) => Damage(e, amount, DamageType.Physical);

        /// <summary>물리 피해는 적의 갑옷만큼 줄어든다.</summary>
        public void Damage(Enemy e, float amount, DamageType type)
        {
            if (e == null || State == BattleState.Won || State == BattleState.Lost) return;
            if (type == DamageType.Physical) amount *= 1f - e.Def.Armor;
            Hit(e, amount, true);
        }

        // 모든 피해(화살, 돌, 번개, 파동, 불, 광선)가 지나는 곳. 갑옷을 뺀 뒤의 값에 한파를 곱해 깎고, 깎은 값을 돌려준다.
        float Wound(Enemy e, float amount)
        {
            if (e.VulnerableLeft > 0f) amount *= 1f + e.Vulnerable;
            e.Hp -= amount;
            return amount;
        }

        // direct가 거짓이면 불 피해다(갑옷을 무시한다). EnemyHit는 바로 올리지 않고 모아 두었다가 FlushBurn에서 올린다.
        void Hit(Enemy e, float amount, bool direct)
        {
            if (e == null || !e.Alive) return;
            Vec2 pos = PositionOf(e);
            amount = Wound(e, amount);
            if (direct) Raise(BattleEventType.EnemyHit, e.Id, pos, amount);
            else e.BurnAccum += amount;
            if (e.Hp <= 0f) Kill(e);
        }

        // 모아 둔 광선과 불 피해를 쓰러졌다는 알림보다 앞서 알린다.
        void Kill(Enemy e)
        {
            foreach (Tower t in _towers)
                if (t.BeamTargetId == e.Id) StopBeam(t, e);
            FlushBurn(e);
            e.Alive = false;
            if (e.Blocked) Unblock(e);
            if (e.SoldierHolder != 0) ReleaseHeld(e);
            RememberFallen(e);
            Gold += e.Reward;
            Raise(BattleEventType.EnemyDied, e.Id, PositionOf(e), e.Reward);
            if (e.Reward > 0) PayBounty(e);
        }

        // 겹친 현상금 금광은 가장 큰 것 하나만 준다.
        void PayBounty(Enemy e)
        {
            Vec2 pos = PositionOf(e);
            int bounty = 0;
            foreach (Tower t in _towers)
            {
                TowerStats s = t.Stats;
                if (s.Bounty > bounty && Vec2.Distance(t.Position, pos) <= s.Range + RangeEpsilon) bounty = s.Bounty;
            }
            if (bounty == 0) return;
            Gold += bounty;
            Raise(BattleEventType.BountyPaid, e.Id, pos, bounty);
        }

        void PayMines()
        {
            foreach (Tower t in _towers)
            {
                int income = t.Stats.Income;
                if (income <= 0) continue;
                Gold += income;
                Raise(BattleEventType.MinePaid, t.Id, t.Position, income);
            }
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

                // 영웅에게 막히거나, 병사에게 붙잡히거나, 도발된 적은 걷지 않지만 상태 시간은 간다.
                if (!e.Blocked && e.SoldierHolder == 0 && e.TauntLeft <= 0f) e.Distance += WalkDistance(e, dt);
                CountDownStatus(e, dt);
                if (e.Distance >= length) Leak(e);
            }
        }

        // 앞으로 seconds 동안 걷는 거리. 멈춰 있는 동안은 걷지 않고, 느려진 동안은 덜 걷는다.
        static float WalkDistance(Enemy e, float seconds)
        {
            float stunned = Math.Min(e.StunLeft, seconds);
            float slowed = Math.Max(0f, Math.Min(e.SlowLeft, seconds) - stunned);
            return e.Def.Speed * (seconds - stunned - slowed * e.Slow);
        }

        static void CountDownStatus(Enemy e, float dt)
        {
            e.StunLeft = CountDown(e.StunLeft, dt);
            e.FrozenLeft = CountDown(e.FrozenLeft, dt);
            e.TauntLeft = CountDown(e.TauntLeft, dt);
            e.ControlLockout = CountDown(e.ControlLockout, dt);
            e.SlowLeft = CountDown(e.SlowLeft, dt);
            if (e.SlowLeft <= 0f) e.Slow = 0f;
            e.VulnerableLeft = CountDown(e.VulnerableLeft, dt);
            if (e.VulnerableLeft <= 0f) e.Vulnerable = 0f;
        }

        // 부동소수점 찌꺼기는 0으로 친다.
        static float CountDown(float left, float dt) => left - dt > RangeEpsilon ? left - dt : 0f;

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

        void RemoveDeadEnemies()
        {
            // 통과해서 목록에서 빠지는 적을 광선이 가리킨 채로 두지 않는다(쓰러진 적은 Kill에서 이미 놓았다).
            foreach (Tower t in _towers)
            {
                if (!t.BeamTargetId.HasValue) continue;
                Enemy target = FindEnemy(t.BeamTargetId.Value);
                if (!target.Alive) StopBeam(t, target);
            }
            _enemies.RemoveAll(e => !e.Alive);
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
            PayMines();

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
            _fallen.Clear();
            _spawned = new int[_config.Waves[WavesStarted - 1].Groups.Count];
            State = BattleState.Fighting;
            Countdown = 0f;
            Raise(BattleEventType.WaveStarted, WavesStarted, default, 0f);
        }

        // late: 이번 Tick 안에서 나올 시각보다 늦은 만큼. 그만큼 이미 걸은 것으로 친다.
        void Spawn(EnemyKind kind, float late)
        {
            Enemy e = AddEnemy(kind, _config.Enemies[kind].Speed * late);
            Raise(BattleEventType.EnemySpawned, e.Id, PositionOf(e), 0f);
        }

        Enemy AddEnemy(EnemyKind kind, float distance)
        {
            var e = new Enemy(_nextEnemyId++, _config.Enemies[kind]) { Distance = distance };
            _enemies.Add(e);
            return e;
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

        Enemy FindEnemy(int id)
        {
            foreach (Enemy e in _enemies)
                if (e.Id == id) return e;
            return null;
        }

        Tower FindTower(int id)
        {
            foreach (Tower t in _towers)
                if (t.Id == id) return t;
            return null;
        }

        Vec2 PositionOf(Enemy e) => _config.Map.Path.PointAt(e.Distance);

        void Raise(BattleEventType type, int id, Vec2 position, float amount) =>
            _events.Add(new BattleEvent(type, id, position, amount));
    }
}
