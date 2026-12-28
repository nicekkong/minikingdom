using System;
using System.Collections.Generic;

namespace MiniKingdom.Core
{
    /// <summary>타워의 사격, 투사체, 번개, 광선, 파동, 범위 피해, 기절, 얼림, 불.</summary>
    public partial class Battle
    {
        // 쿨다운의 나머지 때문에 파동이 한 틱 일찍 와도 얼림을 다음 파동으로 미루지 않는다.
        const float FreezeSlack = 0.05f;

        readonly List<Enemy> _chained = new List<Enemy>(); // 이번 번개가 이미 맞힌 적

        void UpdateTowers(float dt)
        {
            for (int i = 0; i < _towers.Count; i++) UpdateTower(_towers[i], dt);
        }

        void UpdateTower(Tower t, float dt)
        {
            switch (TowerCatalog.Style(t.Kind, t.Tier))
            {
                case AttackStyle.Arrow:
                case AttackStyle.Boulder:
                case AttackStyle.Bolt:
                    UpdateShooter(t, dt);
                    break;
                case AttackStyle.Beam:
                    UpdateBeam(t, dt);
                    break;
                case AttackStyle.Pulse:
                    UpdatePulse(t, dt);
                    break;
            }
        }

        void UpdateShooter(Tower t, float dt)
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

        // 사거리 안의 모든 적을 한 번에 친다. 아무도 없으면 쏘지 않고 기다린다.
        void UpdatePulse(Tower t, float dt)
        {
            t.SinceFreeze += dt;
            if (t.Cooldown > 0f) t.Cooldown -= dt;
            if (t.Cooldown > 0f || PickTarget(t) == null) return;

            TowerStats s = t.Stats;
            t.Cooldown += s.Interval;
            bool freeze = s.FreezeEvery > 0f && t.SinceFreeze >= s.FreezeEvery - FreezeSlack;
            if (freeze) t.SinceFreeze = 0f;
            Raise(BattleEventType.FrostPulse, t.Id, t.Position, s.Range);

            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy e = _enemies[i];
                if (!e.Alive || !InRange(t, e)) continue;
                Chill(e, s); // 이 파동의 피해부터 한파를 받는다.
                Damage(e, s.Damage, TowerCatalog.DamageOf(t.Kind));
                if (freeze && e.Alive) Freeze(e, s.FreezeTime);
            }
        }

        // 감속은 겹치지 않는다. 가장 센 것 하나, 남은 시간은 긴 쪽.
        static void Chill(Enemy e, TowerStats s)
        {
            e.Slow = Math.Max(e.Slow, s.Slow);
            e.SlowLeft = Math.Max(e.SlowLeft, s.SlowTime);
            if (s.Vulnerable <= 0f) return;
            e.Vulnerable = Math.Max(e.Vulnerable, s.Vulnerable);
            e.VulnerableLeft = Math.Max(e.VulnerableLeft, s.SlowTime);
        }

        internal void Freeze(Enemy e, float seconds)
        {
            float time = Control(e, seconds);
            if (time <= 0f) return;
            e.FrozenLeft = Math.Max(e.FrozenLeft, time);
            Raise(BattleEventType.Frozen, e.Id, PositionOf(e), time);
        }

        // 기절과 얼림(감속은 아니다)을 걸고 걸린 시간을 돌려준다. 적의 저항만큼 짧아진다.
        // 저항이 있는 적은 걸려 있는 동안과, 풀린 뒤 걸려 있던 시간만큼은 다시 걸리지 않는다(0을 돌려준다).
        internal float Control(Enemy e, float seconds)
        {
            float time = seconds * (1f - e.Def.ControlResist);
            if (e.Def.ControlResist > 0f)
            {
                if (e.ControlLockout > 0f) return 0f;
                e.ControlLockout = 2f * time;
            }
            e.StunLeft = Math.Max(e.StunLeft, time);
            return time;
        }

        // 대상이 살아 있고 사거리 안이면 바꾸지 않는다. 같은 대상을 오래 쏠수록 배율이 오른다.
        void UpdateBeam(Tower t, float dt)
        {
            Enemy target = KeepOrPickTarget(t);
            if (t.BeamTargetId != target?.Id)
            {
                if (t.BeamTargetId.HasValue) StopBeam(t, FindEnemy(t.BeamTargetId.Value));
                t.BeamTargetId = target?.Id;
            }
            else if (target != null) t.BeamTime += dt;
            if (target == null) return;

            TowerStats s = t.Stats;
            t.BeamPower = Math.Min(s.BeamMax, 1f + s.BeamRamp * t.BeamTime);
            float damage = s.Damage * t.BeamPower * dt; // 마법 피해라 갑옷을 무시한다.
            t.BeamAccum += Wound(target, damage);
            t.BeamClock += dt;
            if (target.Hp <= 0f) Kill(target);
            else if (t.BeamClock >= DamageReportSeconds - RangeEpsilon) FlushBeam(t, target);
        }

        void StopBeam(Tower t, Enemy target)
        {
            FlushBeam(t, target);
            t.BeamTargetId = null;
            t.BeamTime = 0f;
            t.BeamPower = 1f;
        }

        void FlushBeam(Tower t, Enemy target)
        {
            if (t.BeamAccum > 0f) Raise(BattleEventType.BeamTick, t.Id, PositionOf(target), t.BeamAccum);
            t.BeamAccum = 0f;
            t.BeamClock = 0f;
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
            AttackStyle style = TowerCatalog.Style(t.Kind, t.Tier);
            Projectile p;
            switch (style)
            {
                case AttackStyle.Arrow:
                case AttackStyle.Bolt:
                    p = new Projectile(_nextProjectileId++, t.Id, t.Kind, t.Tier, t.Position, PositionOf(target)) { Target = target };
                    break;
                case AttackStyle.Boulder:
                    // 돌이 떨어질 때까지 적이 걸을 곳을 겨눈다. 병사에게 붙잡히거나 영웅에게 막히거나 도발된 적은
                    // 걷지 않으므로(MoveEnemies) 선 곳을 겨눈다.
                    bool held = target.SoldierHolder != 0 || target.Blocked || target.TauntLeft > 0f;
                    float lead = held ? 0f : WalkDistance(target, TowerCatalog.BoulderFlightTime);
                    Vec2 aim = _config.Map.Path.PointAt(target.Distance + lead);
                    p = new Projectile(_nextProjectileId++, t.Id, t.Kind, t.Tier, t.Position, aim);
                    break;
                default:
                    throw new InvalidOperationException($"투사체가 없는 공격 방식: {style}");
            }
            p.Chain = s.Chain;
            p.ChainRange = s.ChainRange;
            p.ChainFalloff = s.ChainFalloff;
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
                bool flying;
                switch (p.Style)
                {
                    case AttackStyle.Arrow: flying = StepHoming(p, TowerCatalog.ArrowSpeed, dt); break;
                    case AttackStyle.Bolt: flying = StepHoming(p, TowerCatalog.BoltSpeed, dt); break;
                    case AttackStyle.Boulder: flying = StepBoulder(p, dt); break;
                    default: throw new InvalidOperationException($"투사체가 없는 공격 방식: {p.Style}");
                }
                if (flying) _projectiles[keep++] = p;
            }
            _projectiles.RemoveRange(keep, _projectiles.Count - keep);
        }

        // 날고 있으면 true.
        bool StepHoming(Projectile p, float speed, float dt)
        {
            Enemy target = p.Target;
            if (!target.Alive) return false; // 죽었거나 통과했으면 말없이 사라진다.

            Vec2 current = p.Position;
            Vec2 goal = PositionOf(target);
            float remaining = Vec2.Distance(current, goal);
            float step = speed * dt;
            if (step >= remaining)
            {
                Raise(BattleEventType.ProjectileImpact, p.Id, goal, 0f);
                Damage(target, p.Damage, p.DamageType);
                if (p.Chain > 0) JumpChain(p, target);
                return false;
            }
            p.From = current;
            p.To = goal;
            p.Progress = step / remaining;
            return true;
        }

        // 맞은 적에서 가장 가까운, 아직 안 맞은 적에게 바로 튄다. 튈 때마다 피해가 줄어든다.
        void JumpChain(Projectile p, Enemy from)
        {
            _chained.Clear();
            _chained.Add(from);
            float damage = p.Damage;
            for (int jump = 0; jump < p.Chain; jump++)
            {
                Vec2 origin = PositionOf(from);
                Enemy next = null;
                float nearest = p.ChainRange + RangeEpsilon;
                foreach (Enemy e in _enemies)
                {
                    if (!e.Alive || _chained.Contains(e)) continue;
                    float d = Vec2.Distance(origin, PositionOf(e));
                    if (d > nearest) continue;
                    next = e;
                    nearest = d;
                }
                if (next == null) return;

                damage *= p.ChainFalloff;
                _chained.Add(next);
                Raise(BattleEventType.ChainJumped, p.Id, PositionOf(next), damage);
                Damage(next, damage, p.DamageType);
                from = next;
            }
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
                if (e.Alive) Control(e, p.Stun);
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
                if (e.BurnClock >= DamageReportSeconds - RangeEpsilon) FlushBurn(e);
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
