using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    /// <summary>전투 상태를 화면 오브젝트와 짝지어 매 프레임 맞춘다. 규칙은 하나도 바꾸지 않는다.</summary>
    public class BattleViews : MonoBehaviour
    {
        const float BarGap = 0.16f; // 머리 위 체력 막대까지의 틈

        [SerializeField] BattleRunner _runner;
        [SerializeField] Camera _camera;
        [SerializeField] HealthBars _bars;
        [Header("부모")]
        [SerializeField] Transform _enemyParent;
        [SerializeField] Transform _towerParent;
        [SerializeField] Transform _projectileParent;
        [SerializeField] Transform _fxParent;
        [Header("프리팹")]
        [SerializeField] EnemyView[] _enemyPrefabs = new EnemyView[0];
        [SerializeField] TowerView[] _towerPrefabs = new TowerView[0];
        [SerializeField] ProjectileView[] _projectilePrefabs = new ProjectileView[0];
        [SerializeField] FireView _firePrefab;
        [SerializeField] BoneBurst _burstPrefab;

        readonly Dictionary<EnemyKind, ViewPool<EnemyView>> _enemyPools = new Dictionary<EnemyKind, ViewPool<EnemyView>>();
        readonly Dictionary<TowerKind, ViewPool<ProjectileView>> _projectilePools = new Dictionary<TowerKind, ViewPool<ProjectileView>>();
        readonly Dictionary<(TowerKind, Tier), ViewPool<TowerView>> _towerPools = new Dictionary<(TowerKind, Tier), ViewPool<TowerView>>();
        readonly List<EnemyView> _finishing = new List<EnemyView>(64);
        readonly List<BoneBurst> _bursts = new List<BoneBurst>(64);
        ViewPool<FireView> _firePool;
        ViewPool<BoneBurst> _burstPool;
        ViewSet<int, EnemyView> _enemies;
        ViewSet<int, TowerView> _towers;
        ViewSet<int, ProjectileView> _projectiles;
        ViewSet<FirePatch, FireView> _fires;
        Battle _battle;
        bool _connected;

        public int EnemyCount => _enemies?.Count ?? 0;
        public int FinishingCount => _finishing.Count;
        public int BurstCount => _bursts.Count;
        public int ProjectileCount => _projectiles?.Count ?? 0;
        public int FireCount => _fires?.Count ?? 0;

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

        /// <summary>큰 웨이브 도중에 새로 만들지 않도록 미리 만들어 둔다. 타워는 세울 때 하나씩 만들어도 된다.</summary>
        public void Prewarm()
        {
            Connect();
            foreach (KeyValuePair<EnemyKind, ViewPool<EnemyView>> pool in _enemyPools) pool.Value.Prewarm(pool.Key == EnemyKind.Minion ? 60 : 20);
            foreach (KeyValuePair<TowerKind, ViewPool<ProjectileView>> pool in _projectilePools) pool.Value.Prewarm(pool.Key == TowerKind.Archer ? 30 : 8);
            _firePool.Prewarm(4);
            _burstPool.Prewarm(12);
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

            RefreshEnemies(timeScale, elapsed);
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
                    if (_enemies.TryGet(e.Id, out EnemyView hit)) hit.Hit();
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
            foreach (EnemyView view in _finishing) _enemyPools[view.Kind].Release(view);
            _finishing.Clear();
            foreach (BoneBurst burst in _bursts) _burstPool.Release(burst);
            _bursts.Clear();
        }

        // ---- 상태 맞추기 ----

        void RefreshEnemies(float timeScale, float elapsed)
        {
            MapPath path = _runner.Map.Path;
            IReadOnlyList<Enemy> enemies = _battle.Enemies;
            bool finished = _runner.Finished;
            _enemies.BeginRound();
            _bars.Begin(_camera.transform);
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                bool known = _enemies.TryKeep(enemy.Id, out EnemyView view);
                if (!enemy.Alive) continue; // 곧 올 죽음 알림이 쓰러뜨린다
                if (!known)
                {
                    view = PoolFor(enemy.Def.Kind).Get();
                    view.Show(enemy, path);
                    _enemies.Add(enemy.Id, view);
                }
                if (finished) view.Stand(timeScale, elapsed);
                else view.Follow(enemy, timeScale, elapsed);
                if (enemy.Hp < enemy.Def.Hp)
                    _bars.Add(view.transform.position + Vector3.up * (view.Height + BarGap), enemy.Hp / enemy.Def.Hp);
            }
            _bars.End();
            _enemies.EndRound();
        }

        void RefreshTowers(float elapsed)
        {
            IReadOnlyList<Tower> towers = _battle.Towers;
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
            }
            _towers.EndRound();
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
                    view = _projectilePools[projectile.Kind].Get();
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
            foreach (ProjectileView prefab in _projectilePrefabs) _projectilePools.Add(prefab.Kind, PoolOf(prefab, _projectileParent));
            foreach (TowerView prefab in _towerPrefabs) _towerPools.Add((prefab.Kind, prefab.Tier), PoolOf(prefab, _towerParent));
            _firePool = PoolOf(_firePrefab, _fxParent);
            _burstPool = new ViewPool<BoneBurst>(() =>
            {
                BoneBurst burst = Instantiate(_burstPrefab, _fxParent);
                burst.Prepare();
                return burst;
            });

            _enemies = new ViewSet<int, EnemyView>(view => _enemyPools[view.Kind].Release(view));
            _towers = new ViewSet<int, TowerView>(ReleaseTower);
            _projectiles = new ViewSet<int, ProjectileView>(view => _projectilePools[view.Kind].Release(view));
            _fires = new ViewSet<FirePatch, FireView>(_firePool.Release);
        }

        // TODO(Task 9): 방패 전사, 마법사, 왕의 프리팹이 생기면 지운다. 그때까지는 병사 모습을 빌려 쓴다.
        // 돌려놓을 때는 view.Kind(병사)를 따르므로 병사 풀로 돌아간다.
        ViewPool<EnemyView> PoolFor(EnemyKind kind) =>
            _enemyPools.TryGetValue(kind, out ViewPool<EnemyView> pool) ? pool : _enemyPools[EnemyKind.Minion];

        void ReleaseTower(TowerView view) => _towerPools[(view.Kind, view.Tier)].Release(view);

        static ViewPool<T> PoolOf<T>(T prefab, Transform parent) where T : Component =>
            new ViewPool<T>(() => Instantiate(prefab, parent));
    }
}
