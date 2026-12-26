using System;

namespace MiniKingdom.Core
{
    /// <summary>영웅: 부르기, 걷기, 막기, 통상 공격, 맞기, 쓰러짐과 부활, 회복.</summary>
    public partial class Battle
    {
        /// <summary>마지막으로 맞은 뒤 이만큼 지나야 회복한다.</summary>
        public const float HeroRegenDelay = 2f;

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
            h.Destination = destination;
            h.State = HeroState.Walking;
            return HeroResult.Ok;
        }

        // ---- Tick 단계 ----

        void UpdateHero(float dt)
        {
            Hero h = Hero;
            if (h == null) return;
            if (h.State == HeroState.Dead)
            {
                h.RespawnLeft = CountDown(h.RespawnLeft, dt);
                if (h.RespawnLeft <= 0f) ReviveHero(h);
                return;
            }

            h.SinceHurt += dt;
            if (h.State == HeroState.Walking) WalkHero(h, dt);
            ForgetGoneEnemies(h);
            if (h.State == HeroState.Standing) BlockEnemies(h);
            HeroAttack(h, dt);
            BlockedEnemiesAttack(h, dt);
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
                if (!e.Alive || e.Blocked) continue;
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
            h.Hp -= amount;
            h.SinceHurt = 0f;
            Raise(BattleEventType.HeroHurt, attacker.Id, h.Position, amount);
            if (h.Hp <= 0f) KillHero(h);
        }

        void KillHero(Hero h)
        {
            h.Hp = 0f;
            ReleaseBlocked(h);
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

        void PlaceHero(Hero h, float distance)
        {
            h.PathDistance = distance;
            h.Position = _config.Map.Path.PointAt(distance);
        }
    }
}
