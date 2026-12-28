using System;

namespace MiniKingdom.Core
{
    /// <summary>영웅: 부르기, 걷기, 막기, 통상 공격, 맞기, 쓰러짐과 부활, 회복, 특수 공격, 저장.</summary>
    public partial class Battle
    {
        /// <summary>마지막으로 맞은 뒤 이만큼 지나야 회복한다.</summary>
        public const float HeroRegenDelay = 2f;
        /// <summary>유성을 부른 뒤 땅에 떨어지기까지의 시간.</summary>
        public const float MeteorDelay = 0.8f;
        /// <summary>회오리 도끼가 이 간격마다 친다. 한 번에 초당 피해 × 이 간격을 준다.</summary>
        const float WhirlwindHitSeconds = 0.5f;

        // 떨어지는 중인 유성. 남은 시간이 0이면 없다.
        float _meteorLeft;
        Vec2 _meteorTarget;

        /// <summary>부른 영웅. 부르기 전에는 null.</summary>
        public Hero Hero { get; private set; }

        /// <summary>이번 판에 영웅을 이미 불렀는지. 한 판에 한 번뿐이다.</summary>
        public bool HeroHired => Hero != null;

        // 부르기와 이동을 받는 상태.
        bool HeroCommandsOpen =>
            State == BattleState.Preparing || State == BattleState.Fighting || State == BattleState.Intermission;

        bool OnPath(Vec2 pos) => _config.Map.Path.DistanceTo(pos) <= _config.Map.PathHalfWidth;

        /// <summary>그곳에 영웅을 세울 수 있는지(길 위인지). 끝난 판이면 NotNow.</summary>
        public HeroResult CheckHeroSpot(Vec2 pos)
        {
            if (!HeroCommandsOpen) return HeroResult.NotNow;
            return OnPath(pos) ? HeroResult.Ok : HeroResult.NotOnPath;
        }

        /// <summary>금화를 내고 영웅을 길 위 가장 가까운 곳에 세운다. Ok가 아니면 아무것도 바뀌지 않는다.</summary>
        public HeroResult TryHireHero(HeroKind kind, Vec2 pos)
        {
            if (!HeroCommandsOpen) return HeroResult.NotNow;
            if (HeroHired) return HeroResult.AlreadyHired;
            HeroResult spot = CheckHeroSpot(pos);
            if (spot != HeroResult.Ok) return spot;
            int cost = HeroCatalog.Cost(kind);
            if (Gold < cost) return HeroResult.NoGold;

            Gold -= cost;
            var hero = new Hero(kind);
            PlaceHero(hero, _config.Map.Path.Project(pos));
            hero.Destination = hero.PathDistance;
            hero.SinceHurt = HeroRegenDelay;
            Hero = hero;
            Raise(BattleEventType.HeroHired, (int)kind, hero.Position, cost);
            return HeroResult.Ok;
        }

        /// <summary>유성 낙하를 떨어뜨릴 수 있는 거리(마법사의 사거리). 마법사가 아니거나 부르기 전이면 0.</summary>
        public float HeroSpecialRange => Hero != null && Hero.Kind == HeroKind.Mage ? Hero.Stats.AttackRange : 0f;

        /// <summary>
        /// 특수 공격을 쓴다. 기사와 바바리안은 target을 보지 않고, 걷던 중이면 그 자리에 멈춰서 쓴다. 마법사는 target에 유성을 떨어뜨리며,
        /// target이 HeroSpecialRange보다 멀면 OutOfRange다. Ok가 아니면 아무것도 바뀌지 않는다(쿨타임도 쓰지 않는다).
        /// </summary>
        public HeroResult TrySpecial(Vec2 target)
        {
            if (!HeroCommandsOpen || Hero == null) return HeroResult.NotNow;
            Hero h = Hero;
            if (h.State == HeroState.Dead) return HeroResult.Dead;
            if (h.SpecialLeft > 0f) return HeroResult.Cooling;
            if (h.Kind == HeroKind.Mage && Vec2.Distance(h.Position, target) > HeroSpecialRange + RangeEpsilon)
                return HeroResult.OutOfRange;

            HeroStats s = h.Stats;
            // 걷던 기사와 바바리안은 그 자리에 멈춰서 쓴다(도발과 회오리는 선 자리가 중심이다). 마법사는 걸으며 쓴다.
            if (h.Kind != HeroKind.Mage && h.State == HeroState.Walking)
            {
                h.Destination = h.PathDistance;
                h.State = HeroState.Standing;
            }
            h.SpecialLeft = s.SpecialCooldown;
            Vec2 center = h.Kind == HeroKind.Mage ? target : h.Position;
            Raise(BattleEventType.HeroSpecial, (int)h.Kind, center, s.SpecialRadius);
            switch (h.Kind)
            {
                case HeroKind.Knight: Taunt(h); break;
                case HeroKind.Barbarian: StartWhirlwind(h); break;
                case HeroKind.Mage:
                    _meteorTarget = target;
                    _meteorLeft = MeteorDelay;
                    break;
            }
            return HeroResult.Ok;
        }

        /// <summary>영웅을 누른 곳(길 위 가장 가까운 점)까지 걸어가게 한다. 걷기 시작하면 막던 적을 바로 놓는다.</summary>
        public HeroResult TryMoveHero(Vec2 pos)
        {
            if (!HeroCommandsOpen || Hero == null) return HeroResult.NotNow;
            Hero h = Hero;
            if (h.State == HeroState.Dead) return HeroResult.Dead;
            if (!OnPath(pos)) return HeroResult.NotOnPath;

            float destination = _config.Map.Path.Project(pos);
            if (Math.Abs(destination - h.PathDistance) <= RangeEpsilon)
            {
                h.Destination = h.PathDistance;
                if (h.State == HeroState.Walking) h.State = HeroState.Standing;
                return HeroResult.Ok;
            }
            ReleaseBlocked(h);
            EndTaunt(h);
            h.Destination = destination;
            h.State = HeroState.Walking;
            return HeroResult.Ok;
        }

        // ---- Tick 단계 ----

        void UpdateHero(float dt)
        {
            Hero h = Hero;
            if (h == null) return;
            h.SpecialLeft = CountDown(h.SpecialLeft, dt); // 쓰러져 있어도 쿨타임은 간다.
            UpdateMeteor(dt); // 이미 부른 유성은 마법사가 쓰러져도 떨어진다.
            if (h.State == HeroState.Dead)
            {
                h.RespawnLeft = CountDown(h.RespawnLeft, dt);
                if (h.RespawnLeft <= 0f) ReviveHero(h);
                return;
            }

            h.SinceHurt += dt;
            h.TauntLeft = CountDown(h.TauntLeft, dt);
            if (h.State == HeroState.Walking) WalkHero(h, dt);
            ForgetGoneEnemies(h);
            if (h.State == HeroState.Standing) BlockEnemies(h);
            UpdateWhirlwind(h, dt);
            HeroAttack(h, dt);
            BlockedEnemiesAttack(h, dt);
            if (h.State != HeroState.Dead) TauntedEnemiesAttack(h, dt);
            if (h.State != HeroState.Dead) RegenerateHero(h, dt);
        }

        void WalkHero(Hero h, float dt)
        {
            float gap = h.Destination - h.PathDistance;
            float step = h.Stats.WalkSpeed * dt;
            if (Math.Abs(gap) <= step + RangeEpsilon)
            {
                PlaceHero(h, h.Destination);
                h.State = HeroState.Standing;
            }
            else PlaceHero(h, h.PathDistance + Math.Sign(gap) * step);
        }

        // 쓰러지거나 통과해 목록에서 빠진 적은 막기 자리를 비운다.
        void ForgetGoneEnemies(Hero h)
        {
            h.BlockingList.RemoveAll(id =>
            {
                Enemy e = FindEnemy(id);
                return e == null || !e.Alive;
            });
        }

        // 영웅 바로 앞 BlockRange 안에 든 적을 자리가 남는 만큼 막는다. 영웅보다 앞선 적은 막지 않는다.
        void BlockEnemies(Hero h)
        {
            HeroStats s = h.Stats;
            for (int i = 0; i < _enemies.Count && h.Blocking.Count < s.BlockCount; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || e.Blocked || e.SoldierHolder != 0) continue; // 병사가 붙잡은 적은 막지 않는다.
                if (e.Distance > h.PathDistance + RangeEpsilon || e.Distance < h.PathDistance - s.BlockRange - RangeEpsilon) continue;
                e.Blocked = true;
                e.HeroCooldown = e.Def.HeroInterval;
                h.BlockingList.Add(e.Id);
                Raise(BattleEventType.EnemyBlocked, e.Id, PositionOf(e), 0f);
            }
        }

        // 서 있을 때만 친다. 막은 적이 먼저이고, 없으면 사거리 안에서 가장 앞선 적이다.
        void HeroAttack(Hero h, float dt)
        {
            if (h.AttackCooldown > 0f) h.AttackCooldown -= dt;
            if (h.State != HeroState.Standing || h.AttackCooldown > 0f) return;
            Enemy target = HeroTarget(h);
            if (target == null) return;

            HeroStats s = h.Stats;
            h.AttackCooldown += s.Interval;
            Vec2 center = PositionOf(target);
            Raise(BattleEventType.HeroAttacked, target.Id, center, s.Damage);
            Damage(target, s.Damage, s.DamageType);
            if (s.Splash <= 0f) return;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (e == target || !e.Alive || Vec2.Distance(PositionOf(e), center) > s.Splash + RangeEpsilon) continue;
                Damage(e, s.Damage, s.DamageType);
            }
        }

        Enemy HeroTarget(Hero h)
        {
            foreach (int id in h.Blocking)
            {
                Enemy blocked = FindEnemy(id);
                if (blocked != null && blocked.Alive) return blocked;
            }
            Enemy best = null;
            float range = h.Stats.AttackRange + RangeEpsilon;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || Vec2.Distance(h.Position, PositionOf(e)) > range) continue;
                if (best == null || e.Distance > best.Distance) best = e;
            }
            return best;
        }

        // 막힌 적만 영웅을 친다. 얼거나 기절한 적은 치지 않고, 그동안 공격 시계도 멈춘다.
        void BlockedEnemiesAttack(Hero h, float dt)
        {
            for (int i = 0; i < h.Blocking.Count; i++)
            {
                Enemy e = FindEnemy(h.Blocking[i]);
                if (e == null || !e.Alive || e.StunLeft > 0f || e.FrozenLeft > 0f) continue;
                e.HeroCooldown -= dt;
                if (e.HeroCooldown > RangeEpsilon) continue;
                e.HeroCooldown += e.Def.HeroInterval;
                HurtHero(h, e, e.Def.HeroDamage);
                if (h.State == HeroState.Dead) return;
            }
        }

        void HurtHero(Hero h, Enemy attacker, float amount)
        {
            if (h.TauntLeft > 0f) amount *= h.Stats.SpecialPower;
            h.Hp -= amount;
            h.SinceHurt = 0f;
            Raise(BattleEventType.HeroHurt, attacker.Id, h.Position, amount);
            if (h.Hp <= 0f) KillHero(h);
        }

        void KillHero(Hero h)
        {
            h.Hp = 0f;
            ReleaseBlocked(h);
            EndTaunt(h);
            h.SpinLeft = 0f;
            h.State = HeroState.Dead;
            h.Destination = h.PathDistance;
            h.RespawnLeft = h.Stats.RespawnSeconds;
            h.AttackCooldown = 0f;
            Raise(BattleEventType.HeroDied, (int)h.Kind, h.Position, h.RespawnLeft);
        }

        void ReviveHero(Hero h)
        {
            h.RespawnLeft = 0f;
            h.Hp = h.MaxHp;
            h.State = HeroState.Standing;
            h.Destination = h.PathDistance;
            h.SinceHurt = HeroRegenDelay;
            Raise(BattleEventType.HeroRevived, (int)h.Kind, h.Position, h.Hp);
        }

        // 막은 적이 없고 맞지 않은 지 HeroRegenDelay가 지났으면 찬다.
        static void RegenerateHero(Hero h, float dt)
        {
            if (h.Blocking.Count > 0 || h.SinceHurt < HeroRegenDelay - RangeEpsilon || h.Hp >= h.MaxHp) return;
            h.Hp = Math.Min(h.MaxHp, h.Hp + h.Stats.RegenPerSecond * dt);
        }

        // 쓰러진 적을 막기에서 바로 뺀다.
        void Unblock(Enemy e)
        {
            e.Blocked = false;
            Hero?.BlockingList.Remove(e.Id);
        }

        // 막고 있던 적을 모두 놓는다. 다음 걷기 단계부터 바로 걷는다.
        void ReleaseBlocked(Hero h)
        {
            foreach (int id in h.Blocking)
            {
                Enemy e = FindEnemy(id);
                if (e != null) e.Blocked = false;
            }
            h.BlockingList.Clear();
        }

        // ---- 특수 공격 ----

        // 도발의 함성: 반경 안의 적을 막는 수와 상관없이 그 자리에 세워 기사를 치게 한다. 끌어오지 않는다.
        // 저항이 있는 적(해골 왕)은 ControlResist만큼 짧게 멈춘다.
        void Taunt(Hero h)
        {
            HeroStats s = h.Stats;
            h.TauntLeft = s.SpecialSeconds;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || Vec2.Distance(h.Position, PositionOf(e)) > s.SpecialRadius + RangeEpsilon) continue;
                float time = s.SpecialSeconds * (1f - e.Def.ControlResist);
                if (time <= 0f) continue;
                if (!e.Blocked && e.TauntLeft <= 0f) e.HeroCooldown = e.Def.HeroInterval;
                e.TauntLeft = Math.Max(e.TauntLeft, time);
            }
        }

        // 기사가 걷기 시작하거나 쓰러지면 도발이 끝나고 멈췄던 적은 바로 다시 걷는다.
        void EndTaunt(Hero h)
        {
            h.TauntLeft = 0f;
            foreach (Enemy e in _enemies) e.TauntLeft = 0f;
        }

        // 도발된 적이 기사를 친다. 막힌 적은 BlockedEnemiesAttack에서 이미 쳤으므로 빼고, 얼거나 기절한 적도 치지 않는다.
        void TauntedEnemiesAttack(Hero h, float dt)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || e.Blocked || e.TauntLeft <= 0f || e.StunLeft > 0f || e.FrozenLeft > 0f) continue;
                e.HeroCooldown -= dt;
                if (e.HeroCooldown > RangeEpsilon) continue;
                e.HeroCooldown += e.Def.HeroInterval;
                HurtHero(h, e, e.Def.HeroDamage);
                if (h.State == HeroState.Dead) return;
            }
        }

        // 회오리 도끼: 바로 한 번 치고, SpecialSeconds 동안 WhirlwindHitSeconds마다 반경 안의 모든 적을 친다. 막기는 그대로다.
        void StartWhirlwind(Hero h)
        {
            h.SpinLeft = h.Stats.SpecialSeconds;
            h.SpinHits = 0;
            UpdateWhirlwind(h, 0f);
        }

        void UpdateWhirlwind(Hero h, float dt)
        {
            if (h.SpinLeft <= 0f) return;
            HeroStats s = h.Stats;
            h.SpinLeft = CountDown(h.SpinLeft, dt);
            int hits = Math.Max(1, (int)Math.Round(s.SpecialSeconds / WhirlwindHitSeconds));
            float damage = s.SpecialPower * s.SpecialSeconds / hits; // 모두 합하면 초당 피해 × 도는 시간
            float elapsed = s.SpecialSeconds - h.SpinLeft;
            while (h.SpinHits < hits && elapsed + RangeEpsilon >= h.SpinHits * WhirlwindHitSeconds)
            {
                h.SpinHits++;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    Enemy e = _enemies[i];
                    if (!e.Alive || Vec2.Distance(h.Position, PositionOf(e)) > s.SpecialRadius + RangeEpsilon) continue;
                    Damage(e, damage, s.DamageType);
                }
            }
        }

        void UpdateMeteor(float dt)
        {
            if (_meteorLeft <= 0f) return;
            _meteorLeft = CountDown(_meteorLeft, dt);
            if (_meteorLeft <= 0f) LandMeteor();
        }

        // 반경 안의 적에게 마법 피해를 주고, 살아남은 적은 기존 기절(ControlResist 적용)을 건다.
        void LandMeteor()
        {
            HeroStats s = HeroCatalog.Stats(HeroKind.Mage);
            Raise(BattleEventType.MeteorImpact, 0, _meteorTarget, s.SpecialRadius);
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || Vec2.Distance(_meteorTarget, PositionOf(e)) > s.SpecialRadius + RangeEpsilon) continue;
                Damage(e, s.SpecialPower, DamageType.Magic);
                if (e.Alive) Control(e, s.SpecialSeconds);
            }
        }

        // ---- 저장 ----

        SavedHero SnapshotHero()
        {
            Hero h = Hero;
            if (h == null) return null;
            return new SavedHero
            {
                Kind = h.Kind, PathDistance = h.PathDistance, Destination = h.Destination, Hp = h.Hp,
                RespawnLeft = h.RespawnLeft, SpecialLeft = h.SpecialLeft, Hired = true,
            };
        }

        // 저장한 영웅을 세운다. 없으면(부르지 않았으면) 그대로 둔다. 지금 규칙에 맞지 않는 값이면 false.
        // 쓰러져 있으면 RespawnLeft가 0보다 크고 체력은 0이다. 통상 공격 쿨다운은 0부터, 회복은 바로 시작한다.
        // 체력, 쿨타임, 부활 시간이 지금 영웅 값보다 크면(값을 줄인 뒤의 예전 저장) 버리지 않고 최댓값으로 자른다.
        bool ResumeHero(SavedHero saved)
        {
            if (saved == null || !saved.Hired) return true;
            HeroStats s = HeroCatalog.Stats(saved.Kind);
            float length = _config.Map.Path.Length;
            bool dead = saved.RespawnLeft > 0f;
            if (saved.PathDistance < 0f || saved.PathDistance > length) return false;
            if (saved.Destination < 0f || saved.Destination > length) return false;
            if (saved.SpecialLeft < 0f || saved.RespawnLeft < 0f) return false;
            if (dead ? saved.Hp != 0f || saved.Destination != saved.PathDistance : saved.Hp <= 0f)
                return false;

            var hero = new Hero(saved.Kind)
            {
                Hp = Math.Min(saved.Hp, s.MaxHp),
                Destination = saved.Destination,
                RespawnLeft = Math.Min(saved.RespawnLeft, s.RespawnSeconds),
                SpecialLeft = Math.Min(saved.SpecialLeft, s.SpecialCooldown),
                SinceHurt = HeroRegenDelay,
            };
            PlaceHero(hero, saved.PathDistance);
            hero.State = dead ? HeroState.Dead
                : saved.Destination != saved.PathDistance ? HeroState.Walking : HeroState.Standing;
            Hero = hero;
            return true;
        }

        void PlaceHero(Hero h, float distance)
        {
            h.PathDistance = distance;
            h.Position = _config.Map.Path.PointAt(distance);
        }
    }
}
