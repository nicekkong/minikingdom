using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>타워의 사격, 투사체, 범위 피해, 기절, 불.</summary>
    public partial class Battle
    {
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
            if (TowerCatalog.Style(t.Kind, t.Tier) == AttackStyle.Arrow)
            {
                p = new Projectile(_nextProjectileId++, t.Id, t.Kind, t.Tier, t.Position, PositionOf(target)) { Target = target };
            }
            else
            {
                // 돌이 떨어질 때까지 적이 걸을 곳을 겨눈다. 멈춰 있는 동안은 걷지 않는다.
                float walking = Math.Max(0f, TowerCatalog.BoulderFlightTime - target.StunLeft);
                Vec2 aim = _config.Map.Path.PointAt(target.Distance + target.Def.Speed * walking);
                p = new Projectile(_nextProjectileId++, t.Id, t.Kind, t.Tier, t.Position, aim);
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
                bool flying = p.Style == AttackStyle.Arrow ? StepArrow(p, dt) : StepBoulder(p, dt);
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
                Damage(target, p.Damage, p.DamageType);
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
                Damage(e, p.Damage, p.DamageType);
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

                if (burn > 0f) Hit(e, burn, false);
                if (!e.Alive || e.BurnAccum <= 0f) continue;

                // 불을 벗어나도 마지막 알림 뒤 0.5초가 찰 때까지 모아 둔다.
                e.BurnClock += dt;
                if (e.BurnClock >= BurnReportSeconds - RangeEpsilon) FlushBurn(e);
            }

            foreach (FirePatch f in _fires) f.TimeLeft -= dt;
            _fires.RemoveAll(f => f.TimeLeft <= RangeEpsilon);
        }

        void FlushBurn(Enemy e)
        {
            if (e.BurnAccum > 0f) Raise(BattleEventType.EnemyHit, e.Id, PositionOf(e), e.BurnAccum);
            e.BurnAccum = 0f;
            e.BurnClock = 0f;
        }
    }
}
