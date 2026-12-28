using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>
    /// 훈련소 병사: 내보내기, 걷기, 붙잡기, 함께 치기, 맞기, 쓰러짐과 부활, 회복, 집합 장소.
    /// 영웅 규칙(Battle.Hero.cs)과 코드와 수치를 공유하지 않는다. 적의 막힘 표시도 따로(Enemy.SoldierHolder)다.
    /// </summary>
    public partial class Battle
    {
        readonly List<Soldier> _soldiers = new List<Soldier>();
        readonly Dictionary<int, float> _rally = new Dictionary<int, float>(); // 훈련소 Id → 집합 장소의 진행 거리
        int _nextSoldierId = 1; // 0은 '병사 없음'이다(Enemy.SoldierHolder).

        /// <summary>모든 훈련소의 병사. 쓰러진 병사도 들어 있다.</summary>
        public IReadOnlyList<Soldier> Soldiers => _soldiers;

        /// <summary>더 지을 수 있는 훈련소 수.</summary>
        public int BarracksLeft
        {
            get
            {
                int left = TowerCatalog.MaxBarracks;
                foreach (Tower t in _towers)
                    if (t.Kind == TowerKind.Barracks) left--;
                return left;
            }
        }

        /// <summary>그 훈련소의 병사(자리 순서). 모르는 탑이거나 훈련소가 아니면 비어 있다.</summary>
        public IReadOnlyList<Soldier> SoldiersOf(int towerId)
        {
            var list = new List<Soldier>(SoldierCatalog.Count);
            foreach (Soldier s in _soldiers)
                if (s.TowerId == towerId) list.Add(s);
            return list;
        }

        /// <summary>그 훈련소의 집합 장소(길 위 점). 모르는 탑이거나 훈련소가 아니면 (0, 0).</summary>
        public Vec2 RallyOf(int towerId) =>
            _rally.TryGetValue(towerId, out float distance) ? _config.Map.Path.PointAt(distance) : default;

        // 집합 장소 명령을 받는 상태. 일시정지는 화면이 명령을 막는다.
        bool RallyCommandsOpen =>
            State == BattleState.Preparing || State == BattleState.Fighting || State == BattleState.Intermission;

        /// <summary>
        /// 그곳을 집합 장소로 정할 수 있는지. 누른 곳이 탑 중심에서 RallyRange 안이고 길 위여야 한다.
        /// 끝난 판이면 NotNow, 모르는 탑이거나 훈련소가 아니면 NotBarracks.
        /// </summary>
        public RallyResult CheckRally(int towerId, Vec2 point)
        {
            if (!RallyCommandsOpen) return RallyResult.NotNow;
            Tower t = FindTower(towerId);
            if (t == null || t.Kind != TowerKind.Barracks) return RallyResult.NotBarracks;
            if (Vec2.Distance(t.Position, point) > SoldierCatalog.RallyRange + RangeEpsilon) return RallyResult.OutOfRange;
            if (_config.Map.Path.DistanceTo(point) > _config.Map.PathHalfWidth) return RallyResult.NotOnPath;
            return RallyResult.Ok;
        }

        /// <summary>
        /// 집합 장소를 누른 곳에서 가장 가까운 길 위 점으로 옮긴다. 살아 있는 병사는 붙잡던 적을 바로 놓고 걸어간다(걷는 동안 막지 않는다).
        /// 쓰러진 병사는 다시 나오면 새 집합 장소로 간다. Ok가 아니면 아무것도 바뀌지 않는다.
        /// </summary>
        public RallyResult TrySetRally(int towerId, Vec2 point)
        {
            RallyResult result = CheckRally(towerId, point);
            if (result != RallyResult.Ok) return result;

            float rally = _config.Map.Path.Project(point);
            _rally[towerId] = rally;
            foreach (Soldier s in _soldiers)
            {
                if (s.TowerId != towerId) continue;
                s.Destination = StandSpot(rally, s.Slot);
                if (s.State == SoldierState.Dead) continue;
                ReleaseHolding(s);
                s.TargetId = 0;
                s.State = SoldierState.Walking;
            }
            Raise(BattleEventType.RallyMoved, towerId, _config.Map.Path.PointAt(rally), 0f);
            return RallyResult.Ok;
        }

        // ---- 짓기, 업그레이드, 팔기 ----

        // 지으면 탑에서 가장 가까운 길 위가 집합 장소다. 세 병사는 탑에서 나와 그곳으로 걷는다.
        void AddSoldiers(Tower t)
        {
            float rally = _config.Map.Path.Project(t.Position);
            _rally[t.Id] = rally;
            for (int slot = 0; slot < SoldierCatalog.Count; slot++)
            {
                var s = new Soldier(_nextSoldierId++, t.Id, slot, t.Tier) { Destination = StandSpot(rally, slot) };
                PutAtTower(s, t);
                _soldiers.Add(s);
                Raise(BattleEventType.SoldierSpawned, s.Id, t.Position, s.Hp);
            }
        }

        // 살아 있는 병사는 새 무장으로 바뀌고 체력이 새 최대치로 찬다. 쓰러진 병사는 남은 시간을 그대로 기다린다.
        void RefitSoldiers(Tower t)
        {
            foreach (Soldier s in _soldiers)
            {
                if (s.TowerId != t.Id) continue;
                s.Tier = t.Tier;
                if (s.State == SoldierState.Dead) continue;
                SoldierStats stats = s.Stats;
                s.Hp = stats.MaxHp;
                s.AttackCooldown = Math.Min(s.AttackCooldown, stats.Interval);
                // 지금 단계표에서는 올려도 막는 수가 줄지 않아 돌지 않는다. 표를 바꿔 줄어들게 되면 넘치는 적을 놓는다.
                while (s.HoldingList.Count > stats.HoldCount) Release(s, s.HoldingList[s.HoldingList.Count - 1]);
            }
        }

        // 팔면 병사도 사라지고 붙잡혀 있던 적은 다음 걷기 단계부터 바로 걷는다.
        void RemoveSoldiers(Tower t)
        {
            foreach (Soldier s in _soldiers)
                if (s.TowerId == t.Id) ReleaseHolding(s);
            _soldiers.RemoveAll(s => s.TowerId == t.Id);
            _rally.Remove(t.Id);
        }

        // ---- 저장 ----

        List<SavedBarracks> SnapshotBarracks()
        {
            var list = new List<SavedBarracks>();
            for (int i = 0; i < _towers.Count; i++)
            {
                if (_towers[i].Kind != TowerKind.Barracks) continue;
                var saved = new SavedBarracks { TowerIndex = i, Rally = RallyOf(_towers[i].Id) };
                foreach (Soldier s in SoldiersOf(_towers[i].Id))
                    saved.Soldiers.Add(new SavedSoldier { Slot = s.Slot, Hp = s.Hp, State = s.State, RespawnLeft = s.RespawnLeft });
                list.Add(saved);
            }
            return list;
        }

        // 저장한 훈련소의 병사를 세운다. 타워를 모두 세운 뒤에 부른다. 지금 규칙에 맞지 않는 값이면 false.
        // 저장은 웨이브 사이뿐이라 살아 있는 병사는 걷던 중이었어도 설 곳에 서 있게 둔다. 공격 쿨다운은 0부터, 회복은 바로 시작한다.
        // 되살리는 것은 새로 내보내는 것이 아니라서 이벤트를 내지 않는다. 줄이 없는 훈련소는 가까운 길에 새 병사를 세운다.
        // 체력과 부활 시간이 지금 병사 값보다 크면(값을 줄인 뒤의 예전 저장) 버리지 않고 최댓값으로 자른다.
        bool ResumeBarracks(List<SavedBarracks> saved)
        {
            var byTower = new SavedBarracks[_towers.Count];
            foreach (SavedBarracks b in saved)
            {
                int i = b.TowerIndex;
                if (i < 0 || i >= _towers.Count || _towers[i].Kind != TowerKind.Barracks || byTower[i] != null) return false;
                // 집합 범위는 보지 않는다. 누른 곳을 길 위로 옮긴 점이라 범위를 조금 넘을 수 있다.
                if (_config.Map.Path.DistanceTo(b.Rally) > _config.Map.PathHalfWidth) return false;
                if (!ValidSoldiers(b.Soldiers)) return false;
                byTower[i] = b;
            }

            for (int i = 0; i < _towers.Count; i++)
            {
                Tower t = _towers[i];
                if (t.Kind != TowerKind.Barracks) continue;
                SavedBarracks b = byTower[i];
                float rally = _config.Map.Path.Project(b != null ? b.Rally : t.Position);
                _rally[t.Id] = rally;
                for (int slot = 0; slot < SoldierCatalog.Count; slot++)
                {
                    var s = new Soldier(_nextSoldierId++, t.Id, slot, t.Tier) { Destination = StandSpot(rally, slot) };
                    s.PathDistance = s.Destination;
                    s.Position = _config.Map.Path.PointAt(s.Destination);
                    s.State = SoldierState.Standing;
                    SavedSoldier was = b?.Soldiers.Find(x => x.Slot == slot);
                    if (was != null)
                    {
                        s.Hp = Math.Min(was.Hp, s.MaxHp);
                        s.RespawnLeft = Math.Min(was.RespawnLeft, s.Stats.RespawnSeconds);
                        if (was.State == SoldierState.Dead) s.State = SoldierState.Dead;
                    }
                    _soldiers.Add(s);
                }
            }
            return true;
        }

        // 자리 0~2가 하나씩이고, 쓰러진 병사는 체력 0에 남은 시간이 있고, 살아 있는 병사는 체력이 있고 남은 시간이 없다.
        static bool ValidSoldiers(List<SavedSoldier> soldiers)
        {
            if (soldiers.Count != SoldierCatalog.Count) return false;
            var taken = new bool[SoldierCatalog.Count];
            foreach (SavedSoldier s in soldiers)
            {
                if (s.Slot < 0 || s.Slot >= SoldierCatalog.Count || taken[s.Slot]) return false;
                taken[s.Slot] = true;
                bool dead = s.State == SoldierState.Dead;
                if (dead ? s.Hp != 0f || s.RespawnLeft <= 0f : s.Hp <= 0f || s.RespawnLeft != 0f) return false;
            }
            return true;
        }

        // ---- Tick 단계 ----

        // 영웅 다음에 부른다(같은 틱에 닿으면 영웅이 먼저 막는다).
        void UpdateSoldiers(float dt)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                Soldier s = _soldiers[i];
                if (s.State == SoldierState.Dead)
                {
                    s.RespawnLeft = CountDown(s.RespawnLeft, dt);
                    if (s.RespawnLeft <= 0f) RespawnSoldier(s);
                    continue;
                }
                s.SinceHurt += dt;
                if (s.State == SoldierState.Walking) WalkSoldier(s, dt);
                ForgetGoneEnemies(s);
                if (s.State == SoldierState.Standing) HoldEnemies(s);
            }
            // 모두 붙잡은 뒤에 친다. 그래야 이번 틱에 붙잡힌 적을 돕는 병사도 바로 칠 수 있다.
            for (int i = 0; i < _soldiers.Count; i++)
                if (_soldiers[i].State != SoldierState.Dead) SoldierAttack(_soldiers[i], dt);
            for (int i = 0; i < _soldiers.Count; i++)
                if (_soldiers[i].State != SoldierState.Dead) HeldEnemiesAttack(_soldiers[i], dt);
            for (int i = 0; i < _soldiers.Count; i++)
                if (_soldiers[i].State != SoldierState.Dead) RegenerateSoldier(_soldiers[i], dt);
        }

        // 설 곳까지 곧게 걷는다(탑에서 나올 때는 길 밖에서 출발한다).
        void WalkSoldier(Soldier s, float dt)
        {
            Vec2 target = _config.Map.Path.PointAt(s.Destination);
            float step = s.Stats.MoveSpeed * dt;
            Vec2 gap = target - s.Position;
            if (gap.Length <= step + RangeEpsilon)
            {
                s.Position = target;
                s.PathDistance = s.Destination;
                s.State = SoldierState.Standing;
                return;
            }
            s.Position += gap.Normalized * step;
            s.PathDistance = _config.Map.Path.Project(s.Position);
        }

        // 쓰러지거나 통과해 목록에서 빠진 적은 붙잡기 자리를 비운다.
        void ForgetGoneEnemies(Soldier s)
        {
            // 병사마다 틱마다 돌아서 람다와 RemoveAll을 쓰지 않는다(할당 없음).
            for (int i = s.HoldingList.Count - 1; i >= 0; i--)
            {
                Enemy e = FindEnemy(s.HoldingList[i]);
                if (e == null || !e.Alive) s.HoldingList.RemoveAt(i);
            }
        }

        // 병사 바로 앞 HoldRange 안에 든 적을 자리가 남는 만큼 붙잡는다. 영웅이 막았거나 다른 병사가 붙잡은 적은 건너뛴다.
        void HoldEnemies(Soldier s)
        {
            SoldierStats stats = s.Stats;
            for (int i = 0; i < _enemies.Count && s.HoldingList.Count < stats.HoldCount; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || e.Blocked || e.SoldierHolder != 0) continue;
                if (e.Distance > s.PathDistance + RangeEpsilon || e.Distance < s.PathDistance - stats.HoldRange - RangeEpsilon) continue;
                e.SoldierHolder = s.Id;
                e.SoldierCooldown = e.Def.SoldierInterval;
                s.HoldingList.Add(e.Id);
                Raise(BattleEventType.EnemyHeld, e.Id, PositionOf(e), s.Id);
            }
        }

        // 서 있을 때만 친다. 자기가 붙잡은 적이 먼저이고, 없으면 같은 훈련소의 다른 병사가 붙잡은 적이다.
        // 붙잡히지 않은 적은 치지 않는다. 창병 갈래는 물리 방어를 ArmorPierce만큼 무시한다.
        void SoldierAttack(Soldier s, float dt)
        {
            if (s.AttackCooldown > 0f) s.AttackCooldown -= dt;
            Enemy target = s.State == SoldierState.Standing ? SoldierTarget(s) : null;
            s.TargetId = target?.Id ?? 0;
            if (target == null || s.AttackCooldown > 0f) return;

            SoldierStats stats = s.Stats;
            s.AttackCooldown += stats.Interval;
            Raise(BattleEventType.SoldierAttacked, target.Id, PositionOf(target), stats.Damage);
            float armor = target.Def.Armor * (1f - stats.ArmorPierce);
            Hit(target, stats.Damage * (1f - armor), true);
        }

        // 돕는 병사는 거리를 보지 않는다. 같은 훈련소의 세 병사는 한 집합 장소 둘레(±StandSpacing)에 서므로 늘 가깝다.
        Enemy SoldierTarget(Soldier s)
        {
            Enemy own = FirstHeld(s);
            if (own != null) return own;
            foreach (Soldier mate in _soldiers)
            {
                if (mate == s || mate.TowerId != s.TowerId || mate.State == SoldierState.Dead) continue;
                Enemy held = FirstHeld(mate);
                if (held != null) return held;
            }
            return null;
        }

        Enemy FirstHeld(Soldier s)
        {
            // IReadOnlyList를 foreach로 돌면 열거자가 할당되므로 번호로 돈다.
            for (int i = 0; i < s.HoldingList.Count; i++)
            {
                Enemy e = FindEnemy(s.HoldingList[i]);
                if (e != null && e.Alive) return e;
            }
            return null;
        }

        // 붙잡힌 적만 그 병사를 친다. 얼거나 기절한 적, 기사에게 도발된 적(기사를 친다)은 치지 않고 그동안 공격 시계도 멈춘다.
        void HeldEnemiesAttack(Soldier s, float dt)
        {
            for (int i = 0; i < s.HoldingList.Count; i++)
            {
                Enemy e = FindEnemy(s.HoldingList[i]);
                if (e == null || !e.Alive || e.StunLeft > 0f || e.FrozenLeft > 0f || e.TauntLeft > 0f) continue;
                e.SoldierCooldown -= dt;
                if (e.SoldierCooldown > RangeEpsilon) continue;
                e.SoldierCooldown += e.Def.SoldierInterval;
                HurtSoldier(s, e, e.Def.SoldierDamage);
                if (s.State == SoldierState.Dead) return;
            }
        }

        void HurtSoldier(Soldier s, Enemy attacker, float amount)
        {
            s.Hp -= amount;
            s.SinceHurt = 0f;
            Raise(BattleEventType.SoldierHurt, attacker.Id, s.Position, amount);
            if (s.Hp <= 0f) KillSoldier(s);
        }

        void KillSoldier(Soldier s)
        {
            s.Hp = 0f;
            ReleaseHolding(s);
            s.TargetId = 0;
            s.State = SoldierState.Dead;
            s.RespawnLeft = s.Stats.RespawnSeconds;
            s.AttackCooldown = 0f;
            Raise(BattleEventType.SoldierDied, s.Id, s.Position, s.RespawnLeft);
        }

        // 금화 없이 탑에서 새로 나와 집합 장소로 걷는다. 단계는 쓰러져 있는 동안 올렸어도 지금 탑의 단계다.
        void RespawnSoldier(Soldier s)
        {
            Tower t = FindTower(s.TowerId);
            s.RespawnLeft = 0f;
            s.Hp = s.MaxHp;
            s.SinceHurt = SoldierCatalog.RegenDelay;
            s.AttackCooldown = 0f;
            PutAtTower(s, t);
            Raise(BattleEventType.SoldierSpawned, s.Id, t.Position, s.Hp);
        }

        // 붙잡은 적이 없고, 돕고 있지도 않고, 맞지 않은 지 RegenDelay가 지났으면 찬다.
        static void RegenerateSoldier(Soldier s, float dt)
        {
            if (s.Holding.Count > 0 || s.TargetId != 0 || s.Hp >= s.MaxHp) return;
            if (s.SinceHurt < SoldierCatalog.RegenDelay - RangeEpsilon) return;
            s.Hp = Math.Min(s.MaxHp, s.Hp + s.Stats.RegenPerSecond * dt);
        }

        // ---- 도우미 ----

        // 쓰러진 적을 붙잡기에서 바로 뺀다.
        void ReleaseHeld(Enemy e)
        {
            Soldier s = FindSoldier(e.SoldierHolder);
            if (s != null) s.HoldingList.Remove(e.Id);
            e.SoldierHolder = 0;
        }

        // 붙잡고 있던 적을 모두 놓는다. 다음 걷기 단계부터 바로 걷는다.
        void ReleaseHolding(Soldier s)
        {
            while (s.HoldingList.Count > 0) Release(s, s.HoldingList[0]);
        }

        void Release(Soldier s, int enemyId)
        {
            s.HoldingList.Remove(enemyId);
            Enemy e = FindEnemy(enemyId);
            if (e != null && e.SoldierHolder == s.Id) e.SoldierHolder = 0;
        }

        void PutAtTower(Soldier s, Tower t)
        {
            s.Position = t.Position;
            s.PathDistance = _config.Map.Path.Project(t.Position);
            s.State = SoldierState.Walking;
        }

        // 자리 0은 집합 장소에, 1은 조금 뒤에, 2는 조금 앞에 선다.
        float StandSpot(float rally, int slot)
        {
            float offset = slot == 1 ? -SoldierCatalog.StandSpacing : slot == 2 ? SoldierCatalog.StandSpacing : 0f;
            return Math.Max(0f, Math.Min(_config.Map.Path.Length, rally + offset));
        }

        Soldier FindSoldier(int id)
        {
            if (id == 0) return null;
            foreach (Soldier s in _soldiers)
                if (s.Id == id) return s;
            return null;
        }
    }
}
