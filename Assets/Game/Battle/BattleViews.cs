using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>전투 상태를 화면 오브젝트와 짝지어 매 프레임 맞춘다. 규칙은 하나도 바꾸지 않는다.</summary>
    public class BattleViews : MonoBehaviour
    {
        const float BarGap = 0.16f; // 머리 위 체력 막대까지의 틈
        const float MageHatGap = 0.34f; // 마법사 모자 끝까지
        /// <summary>왕의 막대에 긋는 눈금 수. 병사를 부르는 체력 자리마다 하나.</summary>
        public const int KingNotches = MiniKingdom.Core.Battle.SummonThresholds;
        const int MaxBeams = 32;

        // 초원 마을 19웨이브(병사 96, 도적 45, 방패 20, 마법사 9, 모두 170명)가 한꺼번에 길에 있어도 새로 만들지 않는 수.
        // 쓰러지는 동안(0.62초)에도 자리를 차지하고, 되살아나거나 불려 나온 병사가 더해진다.
        static readonly (EnemyKind kind, int count)[] EnemyPrewarm =
        {
            (EnemyKind.Minion, 120), (EnemyKind.Rogue, 52), (EnemyKind.Shield, 24), (EnemyKind.Mage, 12), (EnemyKind.King, 2),
        };
        // 타워 25기가 모두 같은 종류여도 모자라지 않을 만큼. 광선은 투사체가 없어 GlowLines가 그린다.
        static readonly (AttackStyle style, int count)[] ProjectilePrewarm =
        {
            (AttackStyle.Arrow, 40), (AttackStyle.Boulder, 12), (AttackStyle.Bolt, 16),
        };
        const int FirePrewarm = 8, BurstPrewarm = 24;
        // 훈련소 세 채의 병사. 새로 지으면 늘 기본 단계로 나온다. 올린 단계의 모습은 올릴 때 하나씩 만든다.
        const int SoldierPrewarm = TowerCatalog.MaxBarracks * SoldierCatalog.Count;
        const float SoldierBarGap = 0.12f;

        // 약한 광선은 옅은 보라 실, 센 광선은 짙은 보라 띠에 흰 심이다. 차이가 한눈에 보이게 양 끝을 멀리 둔다.
        static readonly Color32 BeamGlowLow = new Color32(140, 70, 230, 80), BeamGlowHigh = new Color32(115, 35, 225, 255);
        static readonly Color32 BeamCoreLow = new Color32(215, 185, 255, 110), BeamCoreHigh = new Color32(255, 250, 255, 255);

        [SerializeField] BattleRunner _runner;
        [SerializeField] Camera _camera;
        [SerializeField] HealthBars _bars;
        [Tooltip("마법 탑의 광선")]
        [SerializeField] GlowLines _beams;
        [Header("부모")]
        [SerializeField] Transform _enemyParent;
        [SerializeField] Transform _towerParent;
        [SerializeField] Transform _projectileParent;
        [SerializeField] Transform _fxParent;
        [SerializeField] Transform _heroParent;
        [SerializeField] Transform _soldierParent;
        [Header("프리팹")]
        [SerializeField] EnemyView[] _enemyPrefabs = new EnemyView[0];
        [SerializeField] TowerView[] _towerPrefabs = new TowerView[0];
        [SerializeField] ProjectileView[] _projectilePrefabs = new ProjectileView[0];
        [SerializeField] FireView _firePrefab;
        [SerializeField] BoneBurst _burstPrefab;
        [Tooltip("HeroKind 순서")]
        [SerializeField] HeroView[] _heroPrefabs = new HeroView[0];
        [Tooltip("Tier 순서")]
        [SerializeField] SoldierView[] _soldierPrefabs = new SoldierView[0];

        readonly Dictionary<EnemyKind, ViewPool<EnemyView>> _enemyPools = new Dictionary<EnemyKind, ViewPool<EnemyView>>();
        readonly Dictionary<AttackStyle, ViewPool<ProjectileView>> _projectilePools = new Dictionary<AttackStyle, ViewPool<ProjectileView>>();
        readonly Dictionary<(TowerKind, Tier), ViewPool<TowerView>> _towerPools = new Dictionary<(TowerKind, Tier), ViewPool<TowerView>>();
        readonly Dictionary<Tier, ViewPool<SoldierView>> _soldierPools = new Dictionary<Tier, ViewPool<SoldierView>>();
        readonly List<SoldierView> _towerSoldiers = new List<SoldierView>(SoldierCatalog.Count);
        readonly List<EnemyView> _finishing = new List<EnemyView>(64);
        readonly List<BoneBurst> _bursts = new List<BoneBurst>(64);
        readonly int[] _beamTowers = new int[MaxBeams];
        readonly float[] _beamWidths = new float[MaxBeams];
        int _beamCount;
        float _beamClock;
        bool _arcaneHit;
        ViewPool<FireView> _firePool;
        ViewPool<BoneBurst> _burstPool;
        ViewSet<int, EnemyView> _enemies;
        ViewSet<int, TowerView> _towers;
        ViewSet<int, ProjectileView> _projectiles;
        ViewSet<FirePatch, FireView> _fires;
        ViewSet<int, SoldierView> _soldiers; // 병사 Id마다. 쓰러져 있는 동안에도 짝을 남긴다
        HeroView[] _heroes; // 종류마다 하나. 한 판에 하나만 보인다
        HeroView _hero;
        Battle _battle;
        bool _connected;

        public int EnemyCount => _enemies?.Count ?? 0;
        public int FinishingCount => _finishing.Count;
        public int BurstCount => _bursts.Count;
        public int ProjectileCount => _projectiles?.Count ?? 0;
        public int FireCount => _fires?.Count ?? 0;
        /// <summary>쓰러져 사라진 병사까지 포함한 병사 화면의 수.</summary>
        public int SoldierCount => _soldiers?.Count ?? 0;
        /// <summary>지금 그리고 있는 광선의 수.</summary>
        public int BeamCount => _beamCount;

        /// <summary>이 타워가 지금 광선을 쏘고 있으면 그 굵기(월드).</summary>
        public bool TryGetBeam(int towerId, out float width)
        {
            for (int i = 0; i < _beamCount; i++)
            {
                if (_beamTowers[i] != towerId) continue;
                width = _beamWidths[i];
                return true;
            }
            width = 0f;
            return false;
        }

        /// <summary>지금 길 위에 보이는 영웅. 부르기 전이면 null. 누른 곳이 영웅인지는 <see cref="HeroView.HitTest"/>로 본다.</summary>
        public HeroView Hero
        {
            get
            {
                Connect();
                return _hero;
            }
        }

        /// <summary>그 영웅의 주색. 아직 보이지 않는 영웅도 알 수 있다.</summary>
        public Color HeroColor(HeroKind kind) => _heroPrefabs[(int)kind].MainColor;

        public bool TryGetEnemy(int id, out EnemyView view)
        {
            Connect();
            return _enemies.TryGet(id, out view);
        }

        public bool TryGetTower(int id, out TowerView view)
        {
            Connect();
            return _towers.TryGet(id, out view);
        }

        /// <summary>
        /// 그 훈련소의 병사 화면(쓰러져 사라진 병사 포함). 누른 곳이 병사인지는 <see cref="SoldierView.HitTest"/>로 본다.
        /// 돌려주는 목록은 다음 부름에서 다시 채워 쓰므로 들고 있지 않는다. 메모리를 새로 잡지 않는다.
        /// </summary>
        public IReadOnlyList<SoldierView> SoldiersOf(int towerId)
        {
            Connect();
            FollowRestart();
            _towerSoldiers.Clear();
            for (int i = 0; i < _soldiers.Count; i++)
                if (_soldiers[i].TowerId == towerId) _towerSoldiers.Add(_soldiers[i]);
            return _towerSoldiers;
        }

        public bool TryGetSoldier(int id, out SoldierView view)
        {
            Connect();
            return _soldiers.TryGet(id, out view);
        }

        void OnEnable() => Connect();

        void OnDisable() => Disconnect();

        /// <summary>전투 알림을 그만 듣는다.</summary>
        public void Disconnect()
        {
            if (!_connected) return;
            _runner.OnBattleEvent -= Handle;
            _connected = false;
        }

        // 편집 모드에서는 불리지 않으므로 장면 파일에 만들어 둔 것이 저장되지 않는다.
        void Start() => Prewarm();

        /// <summary>큰 웨이브 도중에 새로 만들지 않도록 적 종류와 공격 방식마다 미리 만들어 둔다. 타워는 세울 때 하나씩 만들어도 된다.</summary>
        public void Prewarm()
        {
            Connect();
            foreach ((EnemyKind kind, int count) in EnemyPrewarm) _enemyPools[kind].Prewarm(count);
            foreach ((AttackStyle style, int count) in ProjectilePrewarm) _projectilePools[style].Prewarm(count);
            _firePool.Prewarm(FirePrewarm);
            _burstPool.Prewarm(BurstPrewarm);
            for (int i = 0; i < _heroes.Length; i++) HeroOf((HeroKind)i);
            if (_soldierPools.TryGetValue(Tier.Base, out ViewPool<SoldierView> recruits)) recruits.Prewarm(SoldierPrewarm);
        }

        void LateUpdate() => Refresh(Time.deltaTime);

        /// <summary>전투 알림을 듣기 시작한다. 여러 번 불러도 한 번만 듣는다.</summary>
        public void Connect()
        {
            if (_connected) return;
            if (_enemies == null) CreatePools();
            _runner.OnBattleEvent += Handle;
            _connected = true;
        }

        /// <summary>지금 전투 상태에 화면을 맞춘다. deltaTime은 배속을 곱하지 않은 실제 시간이다.</summary>
        public void Refresh(float deltaTime)
        {
            Connect();
            FollowRestart();
            float timeScale = _runner.TimeScale;
            float elapsed = deltaTime * timeScale;

            _bars.Begin(_camera.transform);
            RefreshEnemies(timeScale, elapsed);
            RefreshHero(timeScale, elapsed);
            RefreshSoldiers(timeScale, elapsed);
            _bars.End();
            RefreshTowers(elapsed);
            if (_runner.Finished) WindDown(elapsed);
            else
            {
                RefreshProjectiles(elapsed);
                RefreshFires(elapsed);
            }
            FinishEnemies(timeScale, elapsed);
            RefreshBursts(elapsed);
        }

        // ---- 전투 알림 ----

        void Handle(BattleEvent e)
        {
            FollowRestart();
            switch (e.Type)
            {
                case BattleEventType.EnemyHit:
                    if (_enemies.TryGet(e.Id, out EnemyView hit)) hit.Hit(_arcaneHit);
                    _arcaneHit = false;
                    break;
                // 맞은 적은 바로 다음 알림에 온다. 번개에 맞은 적은 보랏빛으로 번쩍인다.
                case BattleEventType.ProjectileImpact:
                    _arcaneHit = e.Amount <= 0f && _projectiles.TryGet(e.Id, out ProjectileView landed) && landed.Style == AttackStyle.Bolt;
                    break;
                case BattleEventType.ChainJumped:
                    _arcaneHit = true;
                    break;
                case BattleEventType.EnemyDied:
                    if (_enemies.Detach(e.Id, out EnemyView dead))
                    {
                        dead.Collapse();
                        _finishing.Add(dead);
                    }
                    break;
                case BattleEventType.EnemyLeaked:
                    if (_enemies.Detach(e.Id, out EnemyView leaked))
                    {
                        leaked.Leave();
                        _finishing.Add(leaked);
                    }
                    break;
                case BattleEventType.TowerFired:
                    if (_towers.TryGet(e.Id, out TowerView shooter)) shooter.Fire();
                    break;
                case BattleEventType.FrostPulse:
                case BattleEventType.MinePaid:
                    if (_towers.TryGet(e.Id, out TowerView pulsing)) pulsing.Pulse();
                    break;
                case BattleEventType.HeroHired:
                    ShowHero().Arrive();
                    break;
                case BattleEventType.HeroAttacked:
                    ShowHero()?.Attack(_enemies.TryGet(e.Id, out EnemyView struck) ? struck.transform.position : Ground(e.Position));
                    break;
                case BattleEventType.HeroHurt:
                    ShowHero()?.Hurt();
                    if (_enemies.TryGet(e.Id, out EnemyView striker)) striker.Swing();
                    break;
                case BattleEventType.HeroSpecial:
                    ShowHero()?.Special(Ground(e.Position));
                    break;
                case BattleEventType.HeroDied:
                    ShowHero()?.Fall();
                    break;
                case BattleEventType.HeroRevived:
                    ShowHero()?.Revive();
                    break;
                case BattleEventType.SoldierSpawned:
                    SoldierSpawned(e.Id);
                    break;
                case BattleEventType.SoldierAttacked:
                    SoldierAttacked(e.Id);
                    break;
                case BattleEventType.SoldierHurt:
                    if (TryFindSoldierAt(e.Position, out SoldierView hurt)) hurt.Hurt();
                    if (_enemies.TryGet(e.Id, out EnemyView hitter)) hitter.Swing();
                    break;
                case BattleEventType.SoldierDied:
                    if (_soldiers.TryGet(e.Id, out SoldierView fallen)) fallen.Fall();
                    break;
            }
        }

        void FollowRestart()
        {
            if (_battle == _runner.Battle) return;
            _battle = _runner.Battle;
            _enemies.Clear();
            _towers.Clear();
            _projectiles.Clear();
            _fires.Clear();
            _soldiers.Clear();
            foreach (EnemyView view in _finishing) _enemyPools[view.Kind].Release(view);
            _finishing.Clear();
            foreach (BoneBurst burst in _bursts) _burstPool.Release(burst);
            _bursts.Clear();
            _beamCount = 0;
            if (_beams != null) _beams.Clear();
            HideHero();
        }

        // ---- 상태 맞추기 ----

        void RefreshEnemies(float timeScale, float elapsed)
        {
            MapPath path = _runner.Map.Path;
            IReadOnlyList<Enemy> enemies = _battle.Enemies;
            bool finished = _runner.Finished;
            _enemies.BeginRound();
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                bool known = _enemies.TryKeep(enemy.Id, out EnemyView view);
                if (!enemy.Alive) continue; // 곧 올 죽음 알림이 쓰러뜨린다
                if (!known)
                {
                    view = _enemyPools[enemy.Def.Kind].Get();
                    view.Show(enemy, path);
                    // 마법사가 되살리거나 왕이 부른 병사는 금화를 주지 않는다. 그런 병사는 길 가운데 땅에서 솟아오른다.
                    if (enemy.Revived || enemy.Reward < enemy.Def.Reward) view.Rise();
                    _enemies.Add(enemy.Id, view);
                }
                if (finished) view.Stand(timeScale, elapsed);
                else view.Follow(enemy, timeScale, elapsed);
                // 왕의 막대는 다치기 전부터 크게 보이고, 병사를 부르는 자리에 눈금이 있다.
                bool king = enemy.Def.SummonCount > 0;
                if (enemy.Hp < enemy.Def.Hp || king)
                    _bars.Add(view.transform.position + Vector3.up * (view.Height + BarGap), enemy.Hp / enemy.Def.Hp, view.BarScale, king ? KingNotches : 0);
            }
            _enemies.EndRound();
        }

        // 전투의 영웅에 맞는 모습을 보인다. 부르기 전이면 null.
        HeroView ShowHero()
        {
            Hero hero = _battle.Hero;
            if (hero == null)
            {
                HideHero();
                return null;
            }
            HeroView view = HeroOf(hero.Kind);
            if (_hero == view) return view;
            HideHero();
            _hero = view;
            view.gameObject.SetActive(true);
            view.Show(hero, _runner.Map.Path);
            return view;
        }

        void HideHero()
        {
            if (_hero == null) return;
            _hero.gameObject.SetActive(false);
            _hero = null;
        }

        HeroView HeroOf(HeroKind kind)
        {
            int i = (int)kind;
            if (_heroes[i] != null) return _heroes[i];
            HeroView view = Instantiate(_heroPrefabs[i], _heroParent);
            view.gameObject.SetActive(false);
            return _heroes[i] = view;
        }

        void RefreshHero(float timeScale, float elapsed)
        {
            HeroView view = ShowHero();
            if (view == null) return;
            Hero hero = _battle.Hero;
            if (_runner.Finished) view.Stand(timeScale, elapsed);
            else view.Follow(hero, timeScale, elapsed);
            // 영웅의 막대는 늘 보인다. 쓰러져 있는 동안에는 묘비만 남는다.
            if (hero.State != HeroState.Dead)
                _bars.AddHero(view.transform.position + Vector3.up * (view.Height + BarGap + HatGap(hero.Kind)), hero.Hp / hero.MaxHp);
        }

        // 마법사의 큰 모자는 키(Height)보다 높이 솟아 있어 막대가 모자를 가리지 않게 더 띄운다.
        static float HatGap(HeroKind kind) => kind == HeroKind.Mage ? MageHatGap : 0f;

        static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Y);

        // ---- 훈련소 병사 ----

        // 병사는 쓰러져도 같은 Id로 다시 나오므로 짝을 그대로 둔다. 단계가 바뀌면 새 무장의 모습으로 바꾼다.
        // 이어 하기는 나오는 알림이 없으므로 전투 상태만 보고 세운다.
        void RefreshSoldiers(float timeScale, float elapsed)
        {
            IReadOnlyList<Soldier> soldiers = _battle.Soldiers;
            bool finished = _runner.Finished;
            _soldiers.BeginRound();
            for (int i = 0; i < soldiers.Count; i++)
            {
                Soldier soldier = soldiers[i];
                if (!_soldiers.TryKeep(soldier.Id, out SoldierView view)) view = ShowSoldier(soldier);
                else if (view.Tier != soldier.Tier)
                {
                    _soldiers.Detach(soldier.Id, out SoldierView old);
                    view = ShowSoldier(soldier);
                    view.Arrive(); // 새 무장으로 갈아입는다
                    ReleaseSoldier(old);
                }

                Vector3? target = null;
                bool helping = false;
                if (soldier.TargetId != 0 && _enemies.TryGet(soldier.TargetId, out EnemyView enemy))
                {
                    target = enemy.transform.position;
                    helping = !Holds(soldier, soldier.TargetId);
                }
                if (finished) view.Stand(timeScale, elapsed);
                else view.Follow(soldier, target, helping, timeScale, elapsed);
                // 다친 병사만 작은 막대를 띄운다. 아홉 명이 다 서 있어도 길이 막대로 덮이지 않는다.
                if (soldier.State != SoldierState.Dead && soldier.Hp < soldier.MaxHp && view.BodyShown)
                    _bars.AddSoldier(view.transform.position + Vector3.up * (view.Height + SoldierBarGap), soldier.Hp / soldier.MaxHp);
            }
            _soldiers.EndRound();
        }

        static bool Holds(Soldier soldier, int enemyId)
        {
            IReadOnlyList<int> holding = soldier.Holding;
            for (int i = 0; i < holding.Count; i++)
                if (holding[i] == enemyId) return true;
            return false;
        }

        SoldierView ShowSoldier(Soldier soldier)
        {
            SoldierView view = _soldierPools[soldier.Tier].Get();
            view.Show(soldier, _runner.Map.Path);
            _soldiers.Add(soldier.Id, view);
            return view;
        }

        void ReleaseSoldier(SoldierView view) => _soldierPools[view.Tier].Release(view);

        // 탑에서 처음 나오거나 쓰러졌다가 다시 나왔다. 문 앞에서 작게 튀어 오른다.
        void SoldierSpawned(int id)
        {
            Soldier soldier = FindSoldier(id);
            if (soldier == null) return;
            if (_soldiers.TryGet(id, out SoldierView view))
            {
                if (view.Tier != soldier.Tier)
                {
                    _soldiers.Detach(id, out SoldierView old);
                    ReleaseSoldier(old);
                    view = ShowSoldier(soldier);
                }
                else view.Show(soldier, _runner.Map.Path);
            }
            else view = ShowSoldier(soldier);
            view.Arrive();
        }

        // 알림에는 맞은 적만 있다. 그 적을 치고 있는 병사 가운데 가장 오래 쉰 병사가 휘두른다.
        void SoldierAttacked(int enemyId)
        {
            IReadOnlyList<Soldier> soldiers = _battle.Soldiers;
            SoldierView swinger = null;
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (soldiers[i].TargetId != enemyId || !_soldiers.TryGet(soldiers[i].Id, out SoldierView view)) continue;
                if (swinger == null || view.SinceSwing > swinger.SinceSwing) swinger = view;
            }
            if (swinger == null) return;
            swinger.Attack(_enemies.TryGet(enemyId, out EnemyView struck) ? struck.transform.position : swinger.transform.position + swinger.transform.forward);
        }

        // 맞은 병사는 알림의 자리에 서 있다(쓰러져 붙잡기가 풀렸어도 자리는 남는다).
        bool TryFindSoldierAt(Vec2 at, out SoldierView view)
        {
            IReadOnlyList<Soldier> soldiers = _battle.Soldiers;
            float best = 0.05f * 0.05f;
            view = null;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Vec2 gap = soldiers[i].Position - at;
                float distance = gap.X * gap.X + gap.Y * gap.Y;
                if (distance > best || !_soldiers.TryGet(soldiers[i].Id, out SoldierView found)) continue;
                best = distance;
                view = found;
            }
            return view != null;
        }

        Soldier FindSoldier(int id)
        {
            IReadOnlyList<Soldier> soldiers = _battle.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
                if (soldiers[i].Id == id) return soldiers[i];
            return null;
        }

        void RefreshTowers(float elapsed)
        {
            IReadOnlyList<Tower> towers = _battle.Towers;
            _beamClock += elapsed;
            _beamCount = 0;
            _beams.Begin(_camera.transform);
            _towers.BeginRound();
            for (int i = 0; i < towers.Count; i++)
            {
                Tower tower = towers[i];
                if (!_towers.TryKeep(tower.Id, out TowerView view)) view = ShowTower(tower, null);
                else if (view.Tier != tower.Tier)
                {
                    _towers.Detach(tower.Id, out TowerView old);
                    view = ShowTower(tower, old);
                    ReleaseTower(old);
                }

                if (tower.TargetId.HasValue && _enemies.TryGet(tower.TargetId.Value, out EnemyView target)) view.AimAt(target.transform.position);
                else view.ClearAim();
                view.Refresh(elapsed);
                if (!_runner.Finished && tower.BeamTargetId.HasValue && _enemies.TryGet(tower.BeamTargetId.Value, out EnemyView lit)) Beam(tower, view, lit);
            }
            _towers.EndRound();
            _beams.End();
        }

        // 배율이 오를수록 굵고 밝다. 수정 끝에서 적의 가슴까지 조금씩 일렁인다. 멈추면 일렁임도 멈춘다.
        void Beam(Tower tower, TowerView view, EnemyView target)
        {
            if (_beamCount >= MaxBeams) return;
            float power = Mathf.InverseLerp(1f, Mathf.Max(1.01f, tower.Stats.BeamMax), tower.BeamPower);
            Vector3 from = view.Muzzle, to = target.transform.position + Vector3.up * (target.Height * 0.55f);
            int seed = (int)(_beamClock * 30f) + tower.Id * 977;
            float glow = Mathf.Lerp(0.16f, 0.75f, power), core = Mathf.Lerp(0.04f, 0.25f, power);
            Color32 outer = Color32.Lerp(BeamGlowLow, BeamGlowHigh, power), inner = Color32.Lerp(BeamCoreLow, BeamCoreHigh, power);
            _beams.Add(from, to, glow, outer, 0.05f, seed, 6);
            _beams.Add(from, to, core, inner, 0.02f, seed + 1, 6);
            // 끝의 빛도 배율을 따라 커진다.
            _beams.AddGlow(to, Mathf.Lerp(0.3f, 1.3f, power), outer);
            _beams.AddGlow(to, Mathf.Lerp(0.12f, 0.5f, power), inner);
            _beams.AddGlow(from, Mathf.Lerp(0.2f, 0.8f, power), inner);
            _beamTowers[_beamCount] = tower.Id;
            _beamWidths[_beamCount] = glow;
            _beamCount++;
        }

        TowerView ShowTower(Tower tower, TowerView replaced)
        {
            TowerView view = _towerPools[(tower.Kind, tower.Tier)].Get();
            view.Show(tower);
            if (replaced == null) view.FallIn();
            else
            {
                view.FaceLike(replaced);
                view.Assemble();
            }
            _towers.Add(tower.Id, view);
            return view;
        }

        void RefreshProjectiles(float elapsed)
        {
            IReadOnlyList<Projectile> projectiles = _battle.Projectiles;
            _projectiles.BeginRound();
            for (int i = 0; i < projectiles.Count; i++)
            {
                Projectile projectile = projectiles[i];
                if (!_projectiles.TryKeep(projectile.Id, out ProjectileView view))
                {
                    view = _projectilePools[projectile.Style].Get();
                    bool standing = _towers.TryGet(projectile.TowerId, out TowerView tower);
                    Vector3 muzzle = standing ? tower.Muzzle : new Vector3(projectile.From.X, 1f, projectile.From.Y);
                    view.Show(projectile, muzzle, standing ? tower.Tier : Tier.Base);
                    _projectiles.Add(projectile.Id, view);
                }
                Vector3 offset = projectile.TargetId.HasValue && _enemies.TryGet(projectile.TargetId.Value, out EnemyView target)
                    ? target.VisualOffset
                    : Vector3.zero;
                view.Refresh(projectile, offset, elapsed);
            }
            _projectiles.EndRound();
        }

        void RefreshFires(float elapsed)
        {
            IReadOnlyList<FirePatch> fires = _battle.Fires;
            _fires.BeginRound();
            for (int i = 0; i < fires.Count; i++)
            {
                if (!_fires.TryKeep(fires[i], out FireView view))
                {
                    view = _firePool.Get();
                    view.Show(fires[i]);
                    _fires.Add(fires[i], view);
                }
                view.Refresh(fires[i], elapsed);
            }
            _fires.EndRound();
        }

        // 전투가 끝나면 계산도 멈춰 투사체와 불이 목록에 남는다. 목록은 더 보지 않고 화면에 있던 것만 마무리한다.
        void WindDown(float elapsed)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                _projectiles[i].Coast(elapsed);
                if (_projectiles[i].Landed) _projectiles.ReleaseAt(i);
            }
            for (int i = _fires.Count - 1; i >= 0; i--)
            {
                _fires[i].DieDown(elapsed);
                if (_fires[i].Out) _fires.ReleaseAt(i);
            }
        }

        void FinishEnemies(float timeScale, float elapsed)
        {
            for (int i = _finishing.Count - 1; i >= 0; i--)
            {
                EnemyView view = _finishing[i];
                view.Finish(timeScale, elapsed);
                if (!view.Finished) continue;
                if (view.Collapsed)
                {
                    BoneBurst burst = _burstPool.Get();
                    burst.Show(view.transform.position, view.transform.rotation, view.Kind, i + _bursts.Count * 7);
                    _bursts.Add(burst);
                }
                _finishing.RemoveAt(i);
                _enemyPools[view.Kind].Release(view);
            }
        }

        void RefreshBursts(float elapsed)
        {
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                _bursts[i].Refresh(elapsed);
                if (!_bursts[i].Finished) continue;
                _burstPool.Release(_bursts[i]);
                _bursts.RemoveAt(i);
            }
        }

        // ---- 풀 ----

        void CreatePools()
        {
            foreach (EnemyView prefab in _enemyPrefabs) _enemyPools.Add(prefab.Kind, PoolOf(prefab, _enemyParent));
            foreach (ProjectileView prefab in _projectilePrefabs) _projectilePools.Add(prefab.Style, PoolOf(prefab, _projectileParent));
            foreach (TowerView prefab in _towerPrefabs) _towerPools.Add((prefab.Kind, prefab.Tier), PoolOf(prefab, _towerParent));
            _firePool = PoolOf(_firePrefab, _fxParent);
            _heroes = new HeroView[_heroPrefabs.Length];
            foreach (SoldierView prefab in _soldierPrefabs) _soldierPools.Add(prefab.Tier, PoolOf(prefab, _soldierParent));
            _burstPool = new ViewPool<BoneBurst>(() =>
            {
                BoneBurst burst = Instantiate(_burstPrefab, _fxParent);
                burst.Prepare();
                return burst;
            });

            _enemies = new ViewSet<int, EnemyView>(view => _enemyPools[view.Kind].Release(view));
            _towers = new ViewSet<int, TowerView>(ReleaseTower);
            _projectiles = new ViewSet<int, ProjectileView>(view => _projectilePools[view.Style].Release(view));
            _fires = new ViewSet<FirePatch, FireView>(_firePool.Release);
            _soldiers = new ViewSet<int, SoldierView>(ReleaseSoldier);
        }

        void ReleaseTower(TowerView view) => _towerPools[(view.Kind, view.Tier)].Release(view);

        static ViewPool<T> PoolOf<T>(T prefab, Transform parent) where T : Component =>
            new ViewPool<T>(() => Instantiate(prefab, parent));
    }
}
