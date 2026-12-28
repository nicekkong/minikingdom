using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>화면을 그림 파일로 저장한다. 그래픽 장치가 필요하므로 -nographics 없이 실행한다.</summary>
    public static class Capture
    {
        const string ShotDir = "Builds/shots";

        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1920, 1080), new Vector2Int(2400, 1080), new Vector2Int(1280, 720),
        };

        [MenuItem("MiniKingdom/Capture Scene")]
        public static void Scene()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (Vector2Int size in Sizes) Save($"meadow_{size.x}x{size.y}", size);
            Debug.Log("[MK] Capture.Scene 완료");
        }

        // ---- 전투 중간 ----

        /// <summary>실제 전투를 공개 API로 돌려 마지막 웨이브의 모습을 저장한다. 타워 4개인 판(30초)과, 모든 단계가 섞이고 적이 질긴 판이다.</summary>
        [MenuItem("MiniKingdom/Capture Battle")]
        public static void Battle()
        {
            Play("battle", 30f, 1f, new[]
            {
                (TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.BranchA), (TowerKind.Catapult, new Vec2(-2.0f, -1.0f), Tier.BranchB),
                (TowerKind.Archer, new Vec2(-2.1f, -2.3f), Tier.Reinforced), (TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.BranchA),
            }, Sizes);
            Play("battle_late", 27f, 7f, new[]
            {
                (TowerKind.Archer, new Vec2(-3.4f, 1.7f), Tier.Base), (TowerKind.Archer, new Vec2(0.9f, 1.7f), Tier.FinalA),
                (TowerKind.Catapult, new Vec2(-1.2f, 1.7f), Tier.FinalB), (TowerKind.Archer, new Vec2(0.3f, -1.05f), Tier.FinalB),
                (TowerKind.Catapult, new Vec2(-5.6f, 0.2f), Tier.Base), (TowerKind.Catapult, new Vec2(3.2f, -0.9f), Tier.Reinforced),
                (TowerKind.Archer, new Vec2(-2.4f, -1.9f), Tier.BranchB), (TowerKind.Catapult, new Vec2(6.4f, -2.4f), Tier.FinalA),
            }, new[] { Sizes[0] });
            Debug.Log("[MK] Capture.Battle 완료");
        }

        // toughness: 적 체력의 배율. 강한 타워가 많은 판에서도 길이 비지 않게 한다.
        // 앞 웨이브는 목숨을 넉넉히 주고 빠르게 넘긴 뒤, 마지막 웨이브를 seconds초까지 진행한다.
        static void Play(string name, float seconds, float toughness, (TowerKind kind, Vec2 at, Tier tier)[] towers, Vector2Int[] sizes)
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            var runner = Object.FindAnyObjectByType<BattleRunner>();
            var views = Object.FindAnyObjectByType<BattleViews>();
            views.Connect();
            BattleConfig slice = MeadowVillage.CreateBattle();
            var enemies = slice.Enemies.ToDictionary(e => e.Key,
                e => new EnemyDef(e.Key, e.Value.Hp * toughness, e.Value.Speed, e.Value.Reward, e.Value.LeakDamage,
                    e.Value.HeroDamage, e.Value.HeroInterval, e.Value.SoldierDamage, e.Value.SoldierInterval));
            runner.Begin(new BattleConfig(slice.Map, slice.Waves, enemies, 9999, 999));
            Core.Battle battle = runner.Battle;
            foreach (var plan in towers)
            {
                if (!battle.TryPlace(plan.kind, plan.at, out Tower tower)) throw new InvalidOperationException($"[MK] {plan.at.X}, {plan.at.Y}에 놓을 수 없다: {battle.CheckPlacement(plan.at)}");
                foreach (Tier step in StepsTo(plan.tier)) battle.TryUpgrade(tower.Id, tower.Tier, step);
            }

            float waveTime = 0f;
            while (battle.WavesStarted < slice.Waves.Count || waveTime < seconds)
            {
                if (battle.State == BattleState.Won || battle.State == BattleState.Lost) throw new InvalidOperationException("[MK] 찍기 전에 전투가 끝났다.");
                battle.StartNextWave();
                runner.Step(BattleClock.Step);
                if (battle.WavesStarted < slice.Waves.Count) continue;
                waveTime += BattleClock.Step;
                views.Refresh(BattleClock.Step);
                // 편집 모드에서는 Animator가 스스로 움직이지 않는다.
                if (waveTime < seconds - 2f) continue;
                foreach (Animator animator in Object.FindObjectsByType<Animator>())
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Update(BattleClock.Step);
                }
            }
            Debug.Log($"[MK] {name}: 적 {battle.Enemies.Count}, 투사체 {battle.Projectiles.Count}, 불 {battle.Fires.Count}, 쓰러지는 적 {views.FinishingCount}, 뼈 {views.BurstCount}");
            foreach (Vector2Int size in sizes) Save($"{name}_{size.x}x{size.y}", size);
        }

        static IEnumerable<Tier> StepsTo(Tier tier)
        {
            switch (tier)
            {
                case Tier.Base: return new Tier[0];
                case Tier.Reinforced: return new[] { tier };
                case Tier.BranchA:
                case Tier.BranchB: return new[] { Tier.Reinforced, tier };
                default: return new[] { Tier.Reinforced, tier == Tier.FinalA ? Tier.BranchA : Tier.BranchB, tier };
            }
        }

        // ---- 모아 보기 ----

        /// <summary>타워를 종류마다 한 줄로 나란히 세운 그림과, 적을 가까이에서 본 그림을 저장한다. 한 장에 v0.1의 두 종류, 새 종류를 나눠 담는다.</summary>
        [MenuItem("MiniKingdom/Capture Towers")]
        public static void Towers()
        {
            // 장면을 열면 앞서 읽은 프리팹 참조가 풀리므로 장면마다 다시 읽는다.
            foreach ((string name, int first, int rows) in new[] { ("towers", 0, 2), ("towers_new", 2, 3) })
            {
                OpenStudio(out Transform stage);
                TowerView[] towers = PrefabBuilder.Towers();
                for (int row = 0; row < rows; row++)
                for (int i = 0; i < 6; i++)
                {
                    GameObject tower = Stand(stage, towers[(first + row) * 6 + i].gameObject, new Vector3((i - 2.5f) * 1.9f, 0f, ((rows - 1) * 0.5f - row) * 3.2f / (rows == 2 ? 1f : 1.45f)), 0f);
                    foreach (Transform part in tower.transform)
                        if (part.name != "Body") part.localRotation = Quaternion.Euler(0f, 150f, 0f);
                }
                SaveStudio(name, new Vector3(0f, 0.6f, 0f), rows == 2 ? 12.6f : 15f, new Vector2Int(1920, 1080));
            }

            float[] turns = { 180f, 130f, 90f, 0f };
            foreach ((string name, int first, int rows) in new[] { ("enemies", 0, 2), ("enemies_new", 2, 3) })
            {
                OpenStudio(out Transform stage);
                EnemyView[] enemies = PrefabBuilder.Enemies();
                for (int row = 0; row < rows; row++)
                {
                    EnemyView kind = enemies[first + row];
                    float z = ((rows - 1) * 0.5f - row) * (rows == 2 ? 1.3f : 1.6f), gap = kind.Height / 0.8f;
                    for (int i = 0; i < turns.Length; i++)
                        Pose(Stand(stage, kind.gameObject, new Vector3((i - 2.75f) * 0.95f * Mathf.Max(1f, gap * 0.8f), 0f, z), turns[i]), "Move", 0.2f + i * 0.23f);
                    for (int i = 0; i < 2; i++)
                        Pose(Stand(stage, kind.gameObject, new Vector3((1.75f + i * 1.15f) * Mathf.Max(1f, gap * 0.8f), 0f, z), 120f), "Death", i == 0 ? 0.25f : 0.8f);
                }
                SaveStudio(name, new Vector3(0.1f, 0.3f, 0f), rows == 2 ? 6.8f : 9.5f, new Vector2Int(1920, 1080));
            }
            Debug.Log("[MK] Capture.Towers 완료");
        }

        /// <summary>heroes.png: 세 영웅을 줄마다 서기, 달리기, 공격, 특수 공격 자세와 묘비로 나란히 세운다. 그리고 1920x1080의 final_hero_*.png.</summary>
        [MenuItem("MiniKingdom/Capture Heroes")]
        public static void Heroes()
        {
            OpenStudio(out Transform stage);
            HeroView[] heroes = HeroPrefabs.Heroes();
            string[] states = { "Idle", "Move", "Attack", "Special" };
            for (int row = 0; row < heroes.Length; row++)
            {
                float z = (1f - row) * 1.5f;
                for (int i = 0; i < states.Length; i++)
                    Pose(Stand(stage, heroes[row].gameObject, new Vector3((i - 2.2f) * 1.25f, 0f, z), i == 1 ? 90f : 160f), states[i], 0.35f);
                GameObject grave = Stand(stage, heroes[row].gameObject, new Vector3(2.9f, 0f, z), 160f);
                grave.transform.Find("Model").gameObject.SetActive(false);
                grave.transform.Find("Halo").gameObject.SetActive(false);
                grave.transform.Find("Grave").gameObject.SetActive(true);
            }
            SaveStudio("heroes", new Vector3(0.2f, 0.4f, 0f), 8.6f, new Vector2Int(1920, 1080));

            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                FinalHeroes(Sizes[0]);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Heroes 완료");
        }

        static void Pose(GameObject enemy, string state, float at)
        {
            var animator = enemy.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면에 나오기 전에도 자세를 잡는다
            animator.Rebind();
            animator.Update(0f);
            animator.Play(state, 0, at);
            animator.Update(0f);
        }

        static GameObject Stand(Transform stage, GameObject prefab, Vector3 at, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        // 게임과 같은 빛과 카메라 각도에서 지도만 치우고 풀밭 한 장을 깐다.
        static void OpenStudio(out Transform stage)
        {
            var scene = EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<Renderer>(true) != null) root.SetActive(false);
            stage = new GameObject("Studio").transform;
            var ground = new BoardGeometry.MeshBuffer();
            var grass = new Vector2(.0625f, .42f);
            ground.Quad(new Vector3(-40, 0, -40), new Vector3(-40, 0, 40), new Vector3(40, 0, 40), new Vector3(40, 0, -40), grass, grass, grass, grass);
            PrefabBuilder.Show(stage, "Ground", ground.ToMesh("ground"), "Medieval", Vector3.zero, Quaternion.identity, Vector3.one);
        }

        static void SaveStudio(string name, Vector3 centre, float distance, Vector2Int size)
        {
            Transform camera = Camera.main.transform;
            camera.position = centre - camera.forward * distance;
            Render(name, size);
        }

        // ---- HUD ----

        /// <summary>
        /// 시작 전, 전투 중, 배치 중, 타워 메뉴를 세 가지 비율로 저장한다.
        /// 기기에서 UI는 화면 효과가 끝난 그림 위에 바로 그려지는데 그런 UI는 파일로 찍히지 않는다.
        /// 그래서 UI만 다른 카메라로 투명하게 찍어 효과가 끝난 게임 화면 위에 겹친다. 2400x1080에는 왼쪽 노치 90픽셀을 흉내 낸다.
        /// </summary>
        [MenuItem("MiniKingdom/Capture HUD")]
        public static void HudShots()
        {
            foreach (Vector2Int size in Sizes)
            {
                string at = $"{size.x}x{size.y}";
                using (var ui = new HudStage(size))
                {
                    ui.Save("hud_start_" + at);

                    ui.Point(new Vec2(-2.6f, 1.75f), TowerKind.Archer);
                    ui.Save("hud_place_valid_" + at);
                    ui.Point(new Vec2(1.6f, -0.3f), TowerKind.Catapult);
                    ui.Save("hud_place_invalid_" + at);
                    ui.Placement.Cancel();

                    ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Base);
                    ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.Base);
                    ui.Runner.Battle.StartNextWave();
                    ui.Run(11f);
                    ui.Save("hud_battle_" + at);
                    ui.Menu.Open(ui.Runner.Battle.Towers[0]);
                    ui.Save("hud_menu_" + at);
                    ui.Menu.Close();
                    while (ui.Runner.Battle.State != BattleState.Intermission) ui.Run(0.1f);
                    ui.Run(4f);
                    ui.Runner.Speed = 2;
                    ui.Save("hud_intermission_" + at);
                }
                using (var ui = new HudStage(size, gold: 1080))
                {
                    ui.Build(TowerKind.Archer, new Vec2(-7.3f, 0.2f), Tier.Reinforced);
                    ui.Build(TowerKind.Catapult, new Vec2(5.4f, -3.85f), Tier.Reinforced);
                    ui.Menu.Open(ui.Runner.Battle.Towers[0]);
                    ui.Save("hud_branch_left_" + at);
                    ui.Menu.Open(ui.Runner.Battle.Towers[1]);
                    ui.Save("hud_branch_corner_" + at);
                }
                // 금광이 다 선 뒤 카드를 누른 모습. 궁수 값만 남겨 잠긴 카드와 금화가 모자란 카드를 나란히 본다.
                int gold = TowerCatalog.MaxMines * TowerCatalog.Cost(TowerKind.Mine, Tier.Base) + TowerCatalog.Cost(TowerKind.Archer, Tier.Base);
                using (var ui = new HudStage(size, gold))
                {
                    ui.Build(TowerKind.Mine, new Vec2(-3.4f, 1.7f), Tier.Base);
                    ui.Build(TowerKind.Mine, new Vec2(-1.2f, 1.7f), Tier.Base);
                    ui.Build(TowerKind.Mine, new Vec2(0.9f, 1.7f), Tier.Base);
                    ui.TapCard(TowerKind.Mine);
                    ui.Save("hud_mine_limit_" + at);
                }
                if (size != Sizes[0]) continue;
                using (var ui = new HudStage(size, gold: 2000))
                {
                    ui.Build(TowerKind.Archer, new Vec2(0.6f, 1.6f), Tier.FinalB);
                    ui.Menu.Open(ui.Runner.Battle.Towers[0]);
                    ui.Save("hud_menu_max_" + at);
                }
            }
            Debug.Log("[MK] Capture.HudShots 완료");
        }

        /// <summary>장면을 열어 전투를 공개 API로 진행하고, 게임 화면과 UI를 겹쳐 저장한다.</summary>
        sealed class HudStage : IDisposable
        {
            public readonly BattleRunner Runner;
            public readonly PlacementController Placement;
            public readonly TowerMenu Menu;
            public readonly GameFlow Flow;
            public readonly HeroController Heroes;
            readonly BattleViews _views;
            readonly FxDirector _fx;
            readonly Hud _hud;
            readonly Camera _world, _ui;
            readonly Vector2Int _size;
            readonly RenderTexture _target;

            public HudStage(Vector2Int size, int gold = 0)
            {
                EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
                _size = size;
                Runner = Object.FindAnyObjectByType<BattleRunner>();
                _views = Object.FindAnyObjectByType<BattleViews>();
                _fx = Object.FindAnyObjectByType<FxDirector>();
                _hud = Object.FindAnyObjectByType<Hud>();
                Placement = Object.FindAnyObjectByType<PlacementController>();
                Menu = Object.FindAnyObjectByType<TowerMenu>();
                Flow = Object.FindAnyObjectByType<GameFlow>();
                Heroes = Object.FindAnyObjectByType<HeroController>();
                _views.Connect();
                _fx.Connect();
                if (gold > 0)
                {
                    BattleConfig slice = MeadowVillage.CreateBattle();
                    Runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, gold, slice.StartLives));
                }
                int layer = _hud.gameObject.layer;
                _target = new RenderTexture(size.x, size.y, 24);
                _world = Camera.main;
                _world.cullingMask &= ~(1 << layer);
                _world.targetTexture = _target;
                _world.GetComponent<BattleCamera>().Fit((float)size.x / size.y);

                _ui = new GameObject("UI Camera", typeof(Camera)).GetComponent<Camera>();
                _ui.clearFlags = CameraClearFlags.SolidColor;
                _ui.backgroundColor = Color.clear;
                _ui.orthographic = true;
                _ui.allowHDR = false;
                _ui.cullingMask = 1 << layer;
                _ui.transform.position = new Vector3(0f, 500f, 0f);
                _ui.targetTexture = _target;

                var canvas = _hud.GetComponent<Canvas>();
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _ui;
                canvas.planeDistance = 10f;
                canvas.scaleFactor = Mathf.Min(size.x / scaler.referenceResolution.x, size.y / scaler.referenceResolution.y); // 꺼 둔 CanvasScaler의 Expand와 같다
                float notch = size.x * 9 > size.y * 17 ? 90f : 0f;
                foreach (SafeArea safe in Object.FindObjectsByType<SafeArea>(FindObjectsInactive.Include)) safe.Apply(new Rect(notch, 0f, size.x - notch, size.y), size);
                Canvas.ForceUpdateCanvases();
            }

            public void Build(TowerKind kind, Vec2 at, Tier tier)
            {
                Core.Battle battle = Runner.Battle;
                if (!battle.TryPlace(kind, at, out Tower tower)) throw new InvalidOperationException($"[MK] {at.X}, {at.Y}에 놓을 수 없다: {battle.CheckPlacement(at)}, 금화 {battle.Gold}");
                foreach (Tier step in StepsTo(tier)) battle.TryUpgrade(tower.Id, tower.Tier, step);
            }

            public void TapCard(TowerKind kind)
            {
                foreach (TowerCard card in Object.FindObjectsByType<TowerCard>())
                    if (card.Kind == kind) card.OnPointerClick(new PointerEventData(Object.FindAnyObjectByType<EventSystem>()));
            }

            /// <summary>미리보기가 이 자리에 오도록 손가락을 둔다.</summary>
            public void Point(Vec2 ground, TowerKind kind)
            {
                Vector2 finger = _world.WorldToScreenPoint(new Vector3(ground.X, 0f, ground.Y));
                Placement.Begin(kind);
                Placement.Aim(finger - new Vector2(0f, PlacementController.Lift * _size.y));
            }

            /// <summary>판 위의 이 점을 손가락으로 누른다. 영웅 쪽이 받지 않으면 타워 메뉴가 받는다.</summary>
            public void TapBoard(Vec2 ground)
            {
                Vector2 at = _world.WorldToScreenPoint(new Vector3(ground.X, 0f, ground.Y));
                if (!Heroes.TapBoard(at)) Menu.Tap(at);
            }

            public void Run(float seconds)
            {
                for (float t = 0f; t < seconds; t += BattleClock.Step)
                {
                    Runner.Step(BattleClock.Step);
                    _views.Refresh(BattleClock.Step);
                    _fx.Refresh(BattleClock.Step);
                    _world.GetComponent<BattleCamera>().Step(BattleClock.Step);
                    foreach (Animator animator in Object.FindObjectsByType<Animator>())
                    {
                        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        animator.Update(BattleClock.Step);
                    }
                }
            }

            /// <summary>이 알림이 올 때까지 진행한다.</summary>
            public void RunUntil(Func<BattleEvent, bool> seen)
            {
                bool found = false;
                void Look(BattleEvent e) => found |= seen(e);
                Runner.OnBattleEvent += Look;
                for (int i = 0; i < 60 * 240 && !found; i++) Run(BattleClock.Step * 0.5f);
                Runner.OnBattleEvent -= Look;
                if (!found) throw new InvalidOperationException("[MK] 기다리던 일이 일어나지 않았다.");
            }

            /// <summary>금화를 넉넉히 주고 이 타워들만으로 끝까지 싸운 뒤 결과 화면을 띄운다.</summary>
            public void Finish((TowerKind kind, Vec2 at, Tier tier)[] towers)
            {
                BattleConfig slice = MeadowVillage.CreateBattle();
                Runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 5000, slice.StartLives));
                foreach (var plan in towers) Build(plan.kind, plan.at, plan.tier);
                while (!Runner.Finished)
                {
                    if (Runner.Battle.State != BattleState.Fighting) Runner.Battle.StartNextWave();
                    Runner.Step(BattleClock.Step);
                }
                Run(GameFlow.ResultDelay);
                Flow.Step(GameFlow.ResultDelay);
                Flow.Sync(true);
            }

            public void Save(string name)
            {
                Runner.Step(0f);
                _views.Refresh(0f);
                _fx.Refresh(0f);
                _hud.Refresh(0.4f);
                Menu.Refresh();
                Object.FindAnyObjectByType<TowerInfoBubble>(FindObjectsInactive.Include).Refresh();
                Heroes.Refresh();
                Object.FindAnyObjectByType<RallyController>().Refresh();
                Object.FindAnyObjectByType<HeroPanel>().Refresh();
                foreach (TowerCard card in Object.FindObjectsByType<TowerCard>()) card.Refresh();
                foreach (UiScreen screen in Object.FindObjectsByType<UiScreen>()) if (screen.IsOpen) screen.Show(true, true);
                Canvas.ForceUpdateCanvases();

                Color[] world = ReadLinear(_world, _size), ui = ReadLinear(_ui, _size);
                _world.targetTexture = _target;
                _ui.targetTexture = _target;
                for (int i = 0; i < world.Length; i++)
                {
                    float behind = 1f - ui[i].a; // UI 색에는 투명도가 이미 곱해져 있다
                    world[i] = new Color(Mathf.Clamp01(world[i].r) * behind + ui[i].r, Mathf.Clamp01(world[i].g) * behind + ui[i].g, Mathf.Clamp01(world[i].b) * behind + ui[i].b).gamma;
                    world[i].a = 1f;
                }
                var image = new Texture2D(_size.x, _size.y, TextureFormat.RGB24, false);
                image.SetPixels(world);
                Directory.CreateDirectory(ShotDir);
                File.WriteAllBytes($"{ShotDir}/{name}.png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }

            public void Dispose()
            {
                _world.targetTexture = null;
                _ui.targetTexture = null;
                _target.Release();
                Object.DestroyImmediate(_target);
            }
        }

        // ---- 마무리 확인 ----

        /// <summary>final_*.png. 폰, 펼친 접이식, 태블릿 비율에서 전투, 타워 메뉴, 카드 말풍선, 결과, 시작 화면, 영웅(싸우기, 특수 공격, 묘비)을 본다.</summary>
        [MenuItem("MiniKingdom/Capture Final")]
        public static void Final()
        {
            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                foreach (Vector2Int size in new[] { Sizes[0], Sizes[1], new Vector2Int(2176, 1812), new Vector2Int(1600, 1200) }) Final(size);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Final 완료");
        }

        static void Final(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            using (var ui = new HudStage(size, gold: 3000))
            {
                ui.Flow.Sync(true);
                ui.Save("final_start" + at);
                var title = Object.FindAnyObjectByType<StartPanel>();
                title.ShowContinue(true); // 저장이 있을 때의 시작 화면
                ui.Save("final_continue" + at);
                title.ShowContinue(false);
                ui.Flow.OpenMaps();
                ui.Flow.Sync(true);
                ui.Save("final_maps" + at);
                ui.Flow.Back();
                ui.Flow.Sync(true);
                ui.Flow.StartBattle();
                ui.Flow.Sync(true);
                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.BranchA);
                ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.BranchB);
                ui.Build(TowerKind.Archer, new Vec2(-7.3f, 0.2f), Tier.Reinforced);
                ui.Build(TowerKind.Catapult, new Vec2(5.4f, -3.85f), Tier.Base);
                ui.Runner.Battle.StartNextWave();
                ui.Run(4f);
                ui.Save("final_hud" + at);
                string[] shots = { "arrows", "burn", "branch", "upgrade" };
                for (int i = 0; i < shots.Length; i++)
                {
                    ui.Menu.Open(ui.Runner.Battle.Towers[i]);
                    ui.Save($"final_menu_{shots[i]}{at}");
                }
                ui.Menu.Close();
                // 카드를 누른 말풍선. 가장 왼쪽 카드는 판이 화면 안쪽으로 밀린다.
                foreach (TowerKind kind in new[] { TowerKind.Archer, TowerKind.Magic })
                {
                    ui.TapCard(kind);
                    ui.Save($"final_bubble_{kind.ToString().ToLowerInvariant()}{at}");
                }
                ui.TapCard(TowerKind.Magic);
                ui.Finish(new[] { (TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.FinalA), (TowerKind.Catapult, new Vec2(-2.0f, -1.0f), Tier.FinalB), (TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.BranchA) });
                ui.Save("final_result" + at);
            }
            // 가장 오른쪽 금광 카드: 금광이 다 섰고 금화도 다 써서 가격이 붉다.
            using (var ui = new HudStage(size, TowerCatalog.MaxMines * TowerCatalog.Cost(TowerKind.Mine, Tier.Base)))
            {
                ui.Flow.StartBattle();
                ui.Flow.Sync(true);
                foreach (Vec2 spot in new[] { new Vec2(-3.4f, 1.7f), new Vec2(-1.2f, 1.7f), new Vec2(0.9f, 1.7f) }) ui.Build(TowerKind.Mine, spot, Tier.Base);
                ui.TapCard(TowerKind.Mine);
                ui.Save("final_bubble_mine_limit" + at);
            }
            // 강과 다리: 타워 다섯 종류가 다 서 있고 적이 다리를 건너는 중
            using (var ui = new HudStage(size))
            {
                ui.Flow.StartBattle(RiverBridge.Id);
                BattleConfig river = RiverBridge.CreateBattle();
                ui.Runner.Begin(new BattleConfig(river.Map, river.Waves, river.Enemies, 3000, river.StartLives));
                ui.Flow.Sync(true);
                ui.Save("final_river_start" + at);
                foreach (var plan in RiverTowers()) ui.Build(plan.kind, plan.at, plan.tier);
                ui.Runner.Battle.StartNextWave();
                ui.Run(9f);
                ui.Save("final_river" + at);
            }
            FinalHeroes(size);
            FinalHeroControls(size);
            FinalBarracks(size);
        }

        /// <summary>
        /// barracks.png: 훈련소 여섯 단계와, 단계마다 병사의 서기, 달리기, 치기, 쓰러짐 자세. 왼쪽 끝에 크기를 견줄 영웅 기사를 세운다.
        /// 그리고 1920x1080의 final_barracks_*.png.
        /// </summary>
        [MenuItem("MiniKingdom/Capture Barracks")]
        public static void Barracks()
        {
            OpenStudio(out Transform stage);
            TowerView[] towers = PrefabBuilder.Towers().Where(t => t.Kind == TowerKind.Barracks).ToArray();
            for (int i = 0; i < towers.Length; i++) Stand(stage, towers[i].gameObject, new Vector3((i - 2.5f) * 1.9f, 0f, 2.6f), 0f);
            SoldierView[] soldiers = BarracksPrefabs.Soldiers();
            string[] states = { "Idle", "Move", "Attack", "Death" };
            for (int row = 0; row < soldiers.Length; row++)
            {
                float z = 1.2f - (row % 3) * 1.1f, x = row < 3 ? -4.6f : 0.6f;
                for (int i = 0; i < states.Length; i++)
                    Pose(Stand(stage, soldiers[row].gameObject, new Vector3(x + i * 0.95f, 0f, z), i == 1 ? 90f : 160f), states[i], i == 3 ? 0.7f : 0.35f);
            }
            Pose(Stand(stage, HeroPrefabs.Heroes()[0].gameObject, new Vector3(-6.0f, 0f, 0.1f), 160f), "Idle", 0.35f);
            SaveStudio("barracks", new Vector3(-0.3f, 0.5f, 0.6f), 11.5f, new Vector2Int(1920, 1080));

            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                FinalBarracks(Sizes[0]);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Barracks 완료");
        }

        /// <summary>
        /// final_barracks_*.png. 기본 훈련소의 병사가 집합 장소에 선 모습, 방패병과 창병이 붙잡은 적과 싸우는 모습,
        /// 훈련소 세 채(병사 아홉)와 영웅이 함께 싸우는 모습, 그리고 화면: 여섯 장의 카드 판(웨이브 시작 버튼과 함께),
        /// 3채를 다 지은 훈련소 카드와 말풍선, 훈련소 메뉴, 집합 장소 고르기.
        /// </summary>
        static void FinalBarracks(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            using (var ui = new HudStage(size, gold: 3000))
            {
                ui.Flow.StartBattle();
                ui.Flow.Sync(true);
                ui.Save("final_barracks_tray" + at);
                ui.TapCard(TowerKind.Barracks);
                ui.Save("final_barracks_bubble" + at);
                ui.TapCard(TowerKind.Barracks);
                Tower barracks = null;
                foreach (Vec2 spot in new[] { new Vec2(-3.4f, 1.7f), new Vec2(0.9f, 1.7f), new Vec2(2.2f, -1.0f) })
                {
                    ui.Build(TowerKind.Barracks, spot, Tier.Base);
                    barracks ??= ui.Runner.Battle.Towers[ui.Runner.Battle.Towers.Count - 1];
                }
                ui.Run(4f);
                ui.TapCard(TowerKind.Barracks);
                ui.Save("final_barracks_limit" + at);
                ui.TapCard(TowerKind.Barracks);
                ui.Menu.Open(barracks);
                ui.Save("final_barracks_menu" + at);
                var rally = Object.FindAnyObjectByType<RallyController>();
                rally.Press(barracks);
                if (!rally.Active) throw new InvalidOperationException("[MK] 집합 장소 고르기를 시작하지 못했다");
                ui.Save("final_barracks_rally" + at);
            }
            using (var ui = new HudStage(size))
            {
                BarracksBattle(ui);
                ui.Build(TowerKind.Barracks, new Vec2(-3.4f, 1.7f), Tier.Base);
                ui.Run(4f);
                ui.Save("final_barracks_base" + at);
            }
            foreach ((string name, Tier tier) in new[] { ("guard", Tier.BranchA), ("spear", Tier.BranchB) })
            {
                using (var ui = new HudStage(size))
                {
                    BarracksBattle(ui);
                    ui.Build(TowerKind.Barracks, new Vec2(-3.4f, 1.7f), tier);
                    ui.Run(4f);
                    ui.Runner.Battle.StartNextWave();
                    ui.RunUntil(e => e.Type == BattleEventType.EnemyHeld);
                    ui.Run(1.6f);
                    ui.Save($"final_barracks_{name}{at}");
                }
            }
            using (var ui = new HudStage(size))
            {
                BarracksBattle(ui);
                ui.Build(TowerKind.Barracks, new Vec2(-3.4f, 1.7f), Tier.Reinforced);
                ui.Build(TowerKind.Barracks, new Vec2(0.9f, 1.7f), Tier.FinalA);
                ui.Build(TowerKind.Barracks, new Vec2(2.2f, -1.0f), Tier.FinalB);
                MapPath path = MeadowVillage.Map.Path;
                if (ui.Runner.Battle.TryHireHero(HeroKind.Knight, path.PointAt(path.Length * 0.62f)) != HeroResult.Ok) throw new InvalidOperationException("[MK] 영웅을 부르지 못했다");
                ui.Run(4f);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.EnemyHeld);
                ui.Run(3.5f);
                ui.Save("final_barracks_fight" + at);
            }
        }

        // 초원 마을 웨이브 그대로에 궁수 탑 하나. 적은 질겨서 병사와 오래 싸운다.
        static void BarracksBattle(HudStage ui)
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            var enemies = slice.Enemies.ToDictionary(p => p.Key, p =>
            {
                EnemyDef d = p.Value;
                return new EnemyDef(d.Kind, d.Hp * 3f, d.Speed, d.Reward, d.LeakDamage, d.HeroDamage, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            });
            ui.Flow.StartBattle();
            ui.Runner.Begin(new BattleConfig(slice.Map, slice.Waves, enemies, 3000, 999));
            ui.Flow.Sync(true);
            ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Reinforced);
        }

        /// <summary>
        /// final_hero_ui_*.png. 영웅 카드 3장, 부른 뒤의 HUD(얼굴, 체력, 쿨타임), 고른 영웅, 유성 조준 원.
        /// 부활 대기(얼굴과 묘비 위의 남은 초)는 final_hero_grave에 함께 찍힌다.
        /// </summary>
        static void FinalHeroControls(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            MapPath path = MeadowVillage.Map.Path;
            using (var ui = new HudStage(size))
            {
                ui.Flow.StartBattle();
                ui.Flow.Sync(true);
                ui.Heroes.PressHeroButton();
                ui.Save("final_hero_ui_cards" + at);
                ui.Heroes.PickCard(HeroKind.Knight);
                ui.Save("final_hero_ui_placing" + at);
            }
            using (var ui = new HudStage(size))
            {
                HeroBattle(ui, 1f);
                ui.Heroes.PressHeroButton();
                ui.Heroes.PickCard(HeroKind.Knight);
                ui.TapBoard(path.PointAt(path.Length * 0.42f));
                if (!ui.Runner.Battle.HeroHired) throw new InvalidOperationException("[MK] 길을 눌러 영웅을 부르지 못했다");
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.EnemyBlocked);
                ui.Run(1.5f);
                ui.Heroes.PressSpecial();
                ui.Run(5f);
                ui.Save("final_hero_ui_hud" + at);
                ui.TapBoard(ui.Runner.Battle.Hero.Position);
                if (ui.Heroes.Mode != HeroMode.Selected) throw new InvalidOperationException("[MK] 영웅을 누르지 못했다");
                ui.Save("final_hero_ui_selected" + at);
            }
            using (var ui = new HudStage(size))
            {
                HeroBattle(ui, 1f);
                Hire(ui, HeroKind.Mage);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.EnemyBlocked);
                ui.Run(0.5f);
                ui.Heroes.PressSpecial();
                if (ui.Heroes.Mode != HeroMode.Aiming) throw new InvalidOperationException("[MK] 유성 조준을 시작하지 못했다");
                ui.Save("final_hero_ui_aim" + at);
            }
        }

        /// <summary>
        /// final_hero_*.png. 영웅마다 적을 막고 싸우는 모습과 특수 공격의 순간(함성 고리, 도끼 회오리, 떨어지는 유성과 떨어진 순간),
        /// 그리고 쓰러진 자리의 묘비.
        /// </summary>
        static void FinalHeroes(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            foreach (HeroKind kind in HeroCatalog.Kinds)
            {
                using (var ui = new HudStage(size))
                {
                    HeroBattle(ui, 1f);
                    Hire(ui, kind);
                    ui.Runner.Battle.StartNextWave();
                    ui.RunUntil(e => e.Type == BattleEventType.EnemyBlocked);
                    ui.Run(1.4f);
                    string name = kind.ToString().ToLowerInvariant();
                    ui.Save($"final_hero_{name}{at}");
                    Hero hero = ui.Runner.Battle.Hero;
                    Vec2 aim = kind == HeroKind.Mage ? MeadowVillage.Map.Path.PointAt(hero.PathDistance - 1.6f) : hero.Position;
                    if (ui.Runner.Battle.TrySpecial(aim) != HeroResult.Ok) throw new InvalidOperationException("[MK] 특수 공격을 쓰지 못했다: " + kind);
                    ui.Run(kind == HeroKind.Knight ? 0.18f : 0.5f);
                    ui.Save($"final_hero_{name}_special{at}");
                    if (kind != HeroKind.Mage) continue;
                    ui.RunUntil(e => e.Type == BattleEventType.MeteorImpact);
                    ui.Run(0.06f);
                    ui.Save($"final_hero_mage_meteor{at}");
                }
            }
            // 질긴 적에게 둘러싸인 마법사가 쓰러지고 묘비가 섰다.
            using (var ui = new HudStage(size))
            {
                HeroBattle(ui, 20f);
                Hire(ui, HeroKind.Mage);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.HeroDied);
                ui.Run(HeroView.GraveDelay + 0.5f);
                ui.Save($"final_hero_grave{at}");
            }
        }

        // 초원 마을 웨이브 그대로에 타워 둘. heroHit은 적이 영웅을 치는 힘의 배율이다.
        static void HeroBattle(HudStage ui, float heroHit)
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            var enemies = slice.Enemies.ToDictionary(p => p.Key, p =>
            {
                EnemyDef d = p.Value;
                return new EnemyDef(d.Kind, d.Hp * 3f, d.Speed, d.Reward, d.LeakDamage, d.HeroDamage * heroHit, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            });
            ui.Flow.StartBattle();
            ui.Runner.Begin(new BattleConfig(slice.Map, slice.Waves, enemies, 3000, 999));
            ui.Flow.Sync(true);
            ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Reinforced);
            ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.Base);
        }

        // 길의 가운데쯤, 타워 사이에 세운다.
        static void Hire(HudStage ui, HeroKind kind)
        {
            MapPath path = MeadowVillage.Map.Path;
            HeroResult result = ui.Runner.Battle.TryHireHero(kind, path.PointAt(path.Length * 0.42f));
            if (result != HeroResult.Ok) throw new InvalidOperationException($"[MK] 영웅을 부르지 못했다: {kind} {result}");
        }

        // 강 지도의 빈 자리에 놓는다. 자리가 바뀌면 Build가 어디서 막혔는지 알려 준다.
        static (TowerKind kind, Vec2 at, Tier tier)[] RiverTowers() => new[]
        {
            (TowerKind.Archer, new Vec2(-1.3f, -1.0f), Tier.BranchA), (TowerKind.Catapult, new Vec2(5.6f, 3.3f), Tier.Base),
            (TowerKind.Magic, new Vec2(-7.0f, 2.25f), Tier.Base), (TowerKind.Frost, new Vec2(-3.9f, -0.5f), Tier.Base),
            (TowerKind.Mine, new Vec2(4.3f, -2.9f), Tier.Base),
        };

        // ---- 효과 ----

        /// <summary>fx_*.png. 놓은 직후, 업그레이드, 돌이 떨어진 순간, 한꺼번에 죽을 때, 성에 닿았을 때, 웨이브 팻말.</summary>
        [MenuItem("MiniKingdom/Capture Fx")]
        public static void Fx()
        {
            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                foreach (Vector2Int size in new[] { Sizes[0], Sizes[2] }) Fx(size);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Fx 완료");
        }

        static void Fx(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            using (var ui = new HudStage(size, gold: 5000))
            {
                // 같은 효과를 몇 순간으로 나누어 본다.
                void Moments(string name, params float[] times)
                {
                    float now = 0f;
                    for (int i = 0; i < times.Length; i++)
                    {
                        ui.Run(times[i] - now);
                        now = times[i];
                        ui.Save($"fx_{name}{i + 1}{at}");
                    }
                }

                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Base);
                Moments("place", 0.07f, 0.17f, 0.35f);
                ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.Base);
                ui.Run(1f);
                Tower archer = ui.Runner.Battle.Towers[0];
                ui.Runner.Battle.TryUpgrade(archer.Id, Tier.Base, Tier.Reinforced);
                Moments("upgrade", 0.12f, 0.30f, 0.45f);
                ui.Runner.Battle.TryUpgrade(archer.Id, Tier.Reinforced, Tier.BranchA);
                ui.Run(1f);

                ui.Runner.Battle.StartNextWave();
                Moments("sign", 0.15f, 0.7f);
                ui.RunUntil(e => e.Type == BattleEventType.ProjectileImpact && e.Amount > 0f);
                Moments("boulder", 0.06f, 0.16f, 0.35f);
                ui.RunUntil(e => e.Type == BattleEventType.TowerFired && e.Id == archer.Id);
                Moments("arrow", 0.10f);
                ui.RunUntil(e => e.Type == BattleEventType.ProjectileImpact && e.Amount <= 0f);
                Moments("hit", 0.03f, 0.08f);
                ui.RunUntil(e => e.Type == BattleEventType.EnemyDied);
                Moments("reward", 0.15f);
                ui.RunUntil(e => e.Type == BattleEventType.WaveCleared);
                Moments("cleared", 0.6f);
            }
            using (var ui = new HudStage(size, gold: 9000))
            {
                foreach (Vec2 spot in new[] { new Vec2(2.2f, -1.0f), new Vec2(-2.0f, -1.0f), new Vec2(-5.6f, 0.2f) }) ui.Build(TowerKind.Catapult, spot, Tier.FinalA);
                ui.Build(TowerKind.Catapult, new Vec2(-1.2f, 1.7f), Tier.FinalB);
                ui.Build(TowerKind.Archer, new Vec2(0.9f, 1.7f), Tier.FinalA);
                while (ui.Runner.Battle.WavesStarted < ui.Runner.WaveCount)
                {
                    ui.Runner.Battle.StartNextWave();
                    ui.Run(BattleClock.Step * 1.5f);
                }
                ui.Run(0.7f);
                ui.Save("fx_sign_last" + at);
                int dead = 0;
                ui.RunUntil(e => e.Type == BattleEventType.EnemyDied && ++dead >= 12);
                ui.Run(0.10f);
                ui.Save("fx_deaths1" + at);
                ui.Run(0.5f);
                ui.Save("fx_deaths2" + at);
            }
            using (var ui = new HudStage(size))
            {
                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Base);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.EnemyLeaked);
                ui.Run(0.06f);
                ui.Save("fx_leak1" + at);
                ui.Run(0.12f);
                ui.Save("fx_leak2" + at);
            }
        }

        // ---- 새 타워와 적 ----

        /// <summary>
        /// tower_*.png. 번개와 튀는 줄, 약하고 센 광선, 서리 파동과 얼린 적, 금광의 금화와 현상금, 되살아나는 연기, 왕의 소환,
        /// 마법 탑, 서리 탑, 금광의 업그레이드 메뉴.
        /// </summary>
        [MenuItem("MiniKingdom/Capture New Towers")]
        public static void NewTowers()
        {
            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                NewTowers(Sizes[0]);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.NewTowers 완료");
        }

        // 이 적들만 나오는 두 웨이브. hp와 speed는 적 체력과 빠르기의 배율이다.
        static void Waves(HudStage ui, float hp, params (EnemyKind kind, int count, float interval)[] groups) => Waves(ui, hp, 1f, groups);

        static void Waves(HudStage ui, float hp, float speed, params (EnemyKind kind, int count, float interval)[] groups)
        {
            var defs = EnemyCatalog.All.ToDictionary(p => p.Key, p =>
            {
                EnemyDef d = p.Value;
                return new EnemyDef(d.Kind, d.Hp * hp, d.Speed * speed, d.Reward, d.LeakDamage, d.HeroDamage, d.HeroInterval, d.SoldierDamage, d.SoldierInterval, d.Armor, d.ControlResist, d.ReviveEvery, d.ReviveRange, d.ReviveCount, d.SummonCount);
            });
            var wave = new WaveDef(groups.Select(g => new SpawnGroup(g.kind, g.count, g.interval, 0f)).ToArray());
            ui.Runner.Begin(new BattleConfig(MeadowVillage.Map, new[] { wave, wave }, defs, 9000, 999));
        }

        static void NewTowers(Vector2Int size)
        {
            string at = $"_{size.x}x{size.y}";
            using (var ui = new HudStage(size))
            {
                Waves(ui, 6f, (EnemyKind.Minion, 14, 0.35f));
                ui.Build(TowerKind.Magic, new Vec2(-1.2f, 1.7f), Tier.FinalA);
                ui.Runner.Battle.StartNextWave();
                int magic = ui.Runner.Battle.Towers[0].Id;
                ui.Run(6f);
                ui.RunUntil(e => e.Type == BattleEventType.TowerFired && e.Id == magic);
                ui.Run(0.12f);
                ui.Save("tower_bolt" + at);
                ui.RunUntil(e => e.Type == BattleEventType.ChainJumped);
                ui.Run(0.04f);
                ui.Save("tower_chain" + at);
            }
            using (var ui = new HudStage(size))
            {
                // 적이 사거리 가운데쯤에 올 때 탑을 세우고, 아주 느리게 걷게 해 센 광선도 같은 거리에서 찍는다.
                var spot = new Vec2(0.9f, 1.7f);
                float reach = TowerCatalog.Stats(TowerKind.Magic, Tier.FinalB).Range * 0.6f;
                Waves(ui, 400f, 0.12f, (EnemyKind.Shield, 1, 1f));
                ui.Runner.Battle.StartNextWave();
                for (int i = 0; i < 60 * 400; i++)
                {
                    IReadOnlyList<Enemy> enemies = ui.Runner.Battle.Enemies;
                    if (enemies.Count > 0 && Vec2.Distance(spot, MeadowVillage.Map.Path.PointAt(enemies[0].Distance)) <= reach) break;
                    ui.Runner.Step(BattleClock.Step); // 화면은 찍을 때만 맞춘다
                }
                ui.Build(TowerKind.Magic, spot, Tier.FinalB);
                Tower beam = ui.Runner.Battle.Towers[0];
                ui.RunUntil(e => e.Type == BattleEventType.BeamTick);
                ui.Run(0.8f); // 세우는 효과와 웨이브 팻말이 지나가도록. 배율은 아직 낮다
                Debug.Log($"[MK] 약한 광선 배율 {beam.BeamPower:0.00}/{beam.Stats.BeamMax}");
                ui.Save("tower_beam_low" + at);
                for (int i = 0; i < 60 * 30 && beam.BeamPower < beam.Stats.BeamMax * 0.98f; i++) ui.Run(BattleClock.Step);
                ui.Save("tower_beam_high" + at);
            }
            using (var ui = new HudStage(size))
            {
                Waves(ui, 30f, (EnemyKind.Minion, 16, 0.3f), (EnemyKind.Rogue, 6, 0.6f));
                ui.Build(TowerKind.Frost, new Vec2(2.2f, -1.0f), Tier.FinalA);
                ui.Build(TowerKind.Frost, new Vec2(-2.0f, -1.0f), Tier.FinalB);
                ui.Runner.Battle.StartNextWave();
                ui.Run(5f);
                ui.RunUntil(e => e.Type == BattleEventType.FrostPulse);
                ui.Run(0.15f);
                ui.Save("tower_frost_pulse" + at);
                ui.RunUntil(e => e.Type == BattleEventType.Frozen);
                ui.Run(0.2f);
                ui.Save("tower_frozen" + at);
            }
            using (var ui = new HudStage(size))
            {
                Waves(ui, 1f, (EnemyKind.Minion, 10, 0.5f));
                ui.Build(TowerKind.Mine, new Vec2(-3.4f, 1.7f), Tier.FinalB);
                ui.Build(TowerKind.Archer, new Vec2(-1.2f, 1.7f), Tier.FinalA);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.BountyPaid);
                ui.Run(0.15f);
                ui.Save("tower_bounty" + at);
                ui.RunUntil(e => e.Type == BattleEventType.MinePaid);
                ui.Run(0.15f);
                ui.Save("tower_mine_coins" + at);
            }
            using (var ui = new HudStage(size))
            {
                Waves(ui, 1f, (EnemyKind.Mage, 2, 1.5f), (EnemyKind.Minion, 12, 0.4f));
                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Reinforced);
                ui.Runner.Battle.StartNextWave();
                ui.RunUntil(e => e.Type == BattleEventType.EnemyRevived);
                ui.Run(0.08f);
                ui.Save("tower_revive1" + at);
                ui.Run(0.3f);
                ui.Save("tower_revive2" + at);
            }
            using (var ui = new HudStage(size))
            {
                Waves(ui, 0.15f, (EnemyKind.King, 1, 1f));
                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.FinalA);
                ui.Runner.Battle.StartNextWave();
                ui.Run(2.5f);
                ui.Save("tower_king" + at);
                ui.RunUntil(e => e.Type == BattleEventType.KingSummoned);
                ui.Run(0.1f);
                ui.Save("tower_king_summon1" + at);
                ui.Run(0.5f);
                ui.Save("tower_king_summon2" + at);
            }
            using (var ui = new HudStage(size, gold: 9000))
            {
                ui.Build(TowerKind.Magic, new Vec2(-0.5f, 1.6f), Tier.Reinforced);
                ui.Build(TowerKind.Frost, new Vec2(2.2f, -1.0f), Tier.BranchA);
                ui.Build(TowerKind.Mine, new Vec2(-3.4f, 1.7f), Tier.BranchB);
                ui.Build(TowerKind.Mine, new Vec2(-5.6f, 0.2f), Tier.Base);
                string[] names = { "magic", "frost", "mine_bounty", "mine" };
                for (int i = 0; i < names.Length; i++)
                {
                    ui.Menu.Open(ui.Runner.Battle.Towers[i]);
                    ui.Save($"tower_menu_{names[i]}{at}");
                }
            }
        }

        // ---- 부하 시험 ----

        /// <summary>stress_*.png. 부하 시험의 전투와 마지막 표. 표의 숫자는 모양을 보려고 지어낸 것이다.</summary>
        [MenuItem("MiniKingdom/Capture Stress")]
        public static void Stress()
        {
            GameSettings.UseKeys("capture.");
            SaveSlot.UseKeys("capture.");
            try
            {
                foreach (Vector2Int size in new[] { Sizes[0], Sizes[1], new Vector2Int(1920, 1200), new Vector2Int(2176, 1812) })
                    using (var ui = new HudStage(size))
                    {
                        var stress = new StressBattle();
                        ui.Runner.Begin(stress.Config);
                        stress.Prepare(ui.Runner.Battle);
                        ui.Run(3f);
                        var holder = new GameObject("Stress");
                        var panel = new StressPanel(holder.transform);
                        // 게임 화면처럼 UI 카메라로 옮겨 그린다.
                        Canvas game = Object.FindAnyObjectByType<Hud>().GetComponent<Canvas>(), canvas = holder.GetComponentInChildren<Canvas>();
                        canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = game.worldCamera;
                        canvas.planeDistance = 5f;
                        canvas.scaleFactor = Mathf.Min(size.x / StressPanel.Reference.x, size.y / StressPanel.Reference.y); // 꺼 둔 CanvasScaler의 Expand와 같다
                        panel.ShowProgress(Strings.Stress.Measuring(1, 3, Strings.Stress.High, 25));
                        Layer();
                        ui.Save($"stress_battle_{size.x}x{size.y}");
                        panel.ShowTable(new[] { Strings.Stress.Version("1.0-0000000"), "Samsung SM-X000N (예시) / Adreno (TM) 000 / Vulkan", "2400 x 1080 / 120Hz / 7200MB / Android OS 16 / API-36 (EXAMPLE/EXAMPLE.000)" }, new[]
                        {
                            new StressMode.Result { Name = Strings.Stress.High, Average = 59.8f, Low = 41.2f, Worst = 34.1f, Main = 9.4f, Render = 5.2f, Gpu = 11.7f, FewestEnemies = 88, FewestTowers = 25, ThermalAfter = 1 },
                            new StressMode.Result { Name = Strings.Stress.Low, Average = 60f, Low = 55.1f, Worst = 18.9f, Main = 8.1f, Render = 4.4f, Gpu = 5.3f, FewestEnemies = 90, FewestTowers = 25, ThermalBefore = 1, ThermalAfter = 1 },
                            new StressMode.Result { Name = Strings.Stress.NoEnemyShadows, Average = 57.1f, Low = 48f, Worst = 100.2f, FewestEnemies = 61, FewestTowers = 24, ThermalBefore = -1 },
                        });
                        Layer();
                        ui.Save($"stress_table_{size.x}x{size.y}");

                        void Layer()
                        {
                            foreach (Transform t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = game.gameObject.layer;
                        }
                    }
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Stress 완료");
        }

        // ---- 시작, 일시정지, 설정, 확인, 결과 ----

        /// <summary>screen_*.png. 화면은 실제 GameFlow가 정한 대로 띄운다.</summary>
        [MenuItem("MiniKingdom/Capture Screens")]
        public static void Screens()
        {
            GameSettings.UseKeys("capture."); // 저장된 설정과 상관없이 늘 같은 그림
            SaveSlot.UseKeys("capture.");
            try
            {
                foreach (Vector2Int size in Sizes) Screens(size);
            }
            finally
            {
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
            }
            Debug.Log("[MK] Capture.Screens 완료");
        }

        /// <summary>낮은 화질에서 본 전투. 그림자가 남아 있고 글이 또렷한지 본다.</summary>
        [MenuItem("MiniKingdom/Capture Low Quality")]
        public static void LowQuality()
        {
            int level = QualitySettings.GetQualityLevel();
            GameSettings.UseKeys("capture.low.");
            SaveSlot.UseKeys("capture.low.");
            try
            {
                GameSettings.HighQuality = false;
                using (var ui = new HudStage(Sizes[0]))
                {
                    Object.FindAnyObjectByType<GraphicsQuality>().Apply();
                    ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Base);
                    ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.Base);
                    ui.Runner.Battle.StartNextWave();
                    ui.Run(11f);
                    ui.Save("low_quality_1920x1080");
                }
            }
            finally
            {
                GameSettings.DeleteAll();
                GameSettings.UseKeys(GameSettings.DefaultKeys);
                SaveSlot.UseKeys(SaveSlot.DefaultKeys);
                QualitySettings.SetQualityLevel(level, true);
            }
            Debug.Log("[MK] Capture.LowQuality 완료");
        }

        static void Screens(Vector2Int size)
        {
            string at = $"{size.x}x{size.y}";
            using (var ui = new HudStage(size))
            {
                ui.Flow.Sync(true);
                ui.Save("screen_start_" + at);
                ui.Flow.StartBattle();
                ui.Flow.Sync(true);
                ui.Build(TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.Base);
                ui.Build(TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.Base);
                ui.Runner.Battle.StartNextWave();
                ui.Run(11f);
                ui.Flow.Back();
                ui.Flow.Sync(false);
                ui.Save("screen_pause_" + at);
                ui.Flow.OpenSettings();
                ui.Flow.Sync(false);
                ui.Save("screen_settings_" + at);
                ui.Flow.Back();
                Object.FindAnyObjectByType<SettingsPanel>().Show(false, true);
                Object.FindAnyObjectByType<ConfirmDialog>(FindObjectsInactive.Include).Ask(Strings.AskRestart, Strings.ProgressIsLost, Strings.Restart, null);
                ui.Flow.Sync(false);
                ui.Save("screen_confirm_" + at);
            }
            using (var ui = new HudStage(size))
            {
                ui.Flow.StartBattle();
                ui.Finish(new[] { (TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.FinalA), (TowerKind.Catapult, new Vec2(-2.0f, -1.0f), Tier.FinalB), (TowerKind.Catapult, new Vec2(2.2f, -1.0f), Tier.BranchA) });
                ui.Save("screen_won_" + at);
            }
            using (var ui = new HudStage(size))
            {
                ui.Flow.StartBattle();
                ui.Finish(new[] { (TowerKind.Archer, new Vec2(-0.5f, 1.6f), Tier.BranchA), (TowerKind.Archer, new Vec2(2.2f, -1.0f), Tier.Reinforced) });
                ui.Save("screen_lost_" + at);
            }
        }

        // ---- 카드에 쓰는 타워 그림 ----

        /// <summary>타워 30개를 배경 없이 찍어 UI 그림으로 저장한다. UiBuilder.Build보다 먼저 한 번 실행한다.</summary>
        [MenuItem("MiniKingdom/Capture Portraits")]
        public static void Portraits()
        {
            OpenStudio(out Transform stage);
            foreach (Transform child in stage) child.gameObject.SetActive(false);
            Camera camera = PortraitCamera();
            foreach (TowerView prefab in PrefabBuilder.Towers())
            {
                GameObject tower = Stand(stage, prefab.gameObject, Vector3.zero, 24f);
                foreach (Transform part in tower.transform)
                    if (part.name != "Body") part.localRotation = Quaternion.Euler(0f, 165f, 0f);
                SavePortrait(camera, tower, $"{prefab.Kind}_{prefab.Tier}", 12f, 256);
                Object.DestroyImmediate(tower);
            }
            AssetDatabase.Refresh();
            Debug.Log("[MK] Capture.Portraits 완료");
        }

        /// <summary>
        /// 영웅 카드의 온몸 그림(Hero_*)과 얼굴 버튼의 머리 그림(HeroFace_*)을 배경 없이 저장한다. UiBuilder.Build보다 먼저 한 번 실행한다.
        /// </summary>
        [MenuItem("MiniKingdom/Capture Hero Portraits")]
        public static void HeroPortraits()
        {
            OpenStudio(out Transform stage);
            foreach (Transform child in stage) child.gameObject.SetActive(false);
            Camera camera = PortraitCamera();
            foreach (HeroKind kind in HeroCatalog.Kinds)
            {
                GameObject hero = Stand(stage, PrefabBuilder.Load<HeroView>("Hero_" + kind).gameObject, Vector3.zero, 160f);
                hero.transform.Find("Halo")?.gameObject.SetActive(false);
                Pose(hero, "Idle", 0.25f);
                float height = hero.GetComponent<HeroView>().Height;
                // 마법사는 모자가 키보다 높이 솟으므로 조금 더 위를 본다.
                float hat = kind == HeroKind.Mage ? 0.12f : 0f;
                camera.transform.position = Vector3.up * (height * 0.55f + hat) - camera.transform.forward * 9f;
                File.WriteAllBytes($"{UiArt.PortraitDir}/Hero_{kind}.png", Cutout(camera, 1024, 256));
                // 얼굴은 낮은 눈높이에서 본다. 위에서 보면 마법사의 모자 챙이 얼굴을 가린다.
                camera.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                camera.transform.position = Vector3.up * (height * 0.78f + hat) - camera.transform.forward * 3.2f;
                File.WriteAllBytes($"{UiArt.PortraitDir}/HeroFace_{kind}.png", Cutout(camera, 1024, 256));
                camera.transform.rotation = Quaternion.Euler(26f, 0f, 0f);
                Object.DestroyImmediate(hero);
            }
            AssetDatabase.Refresh();
            Debug.Log("[MK] Capture.HeroPortraits 완료");
        }

        static Camera PortraitCamera()
        {
            Camera camera = Camera.main;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.GetUniversalAdditionalCameraData().renderShadows = false;
            camera.transform.rotation = Quaternion.Euler(26f, 0f, 0f);
            camera.fieldOfView = 20f;
            Directory.CreateDirectory(UiArt.PortraitDir);
            return camera;
        }

        static void SavePortrait(Camera camera, GameObject subject, string name, float distance, int outputSize)
        {
            Renderer[] parts = subject.GetComponentsInChildren<Renderer>();
            Bounds bounds = parts[0].bounds;
            foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
            camera.transform.position = bounds.center - camera.transform.forward * distance;
            File.WriteAllBytes($"{UiArt.PortraitDir}/{name}.png", Cutout(camera, outputSize * 4, outputSize));
        }

        /// <summary>시작 화면의 성, 이겼을 때의 성, 졌을 때의 해골 문. UiBuilder.Build보다 먼저 한 번 실행한다.</summary>
        [MenuItem("MiniKingdom/Capture Illustrations")]
        public static void Illustrations()
        {
            OpenStudio(out Transform stage);
            foreach (Transform child in stage) child.gameObject.SetActive(false);
            Camera camera = PortraitCamera();

            Transform castle = Group(stage, "Castle");
            Model(castle, "building_castle_blue", Vector3.zero, 200f, 1f);
            SavePortrait(camera, castle.gameObject, "Castle", 24f, 512);

            // 금빛 깃발을 올린 성과 지켜 낸 궁수들
            Model(castle, "flag_yellow", new Vector3(0f, 3.25f, 0f), -90f, 4.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                Model(castle, "flag_yellow", new Vector3(side * 1.22f, 1.15f, -0.75f), side * -90f, 3.6f);
                GameObject tower = Stand(castle, PrefabBuilder.Load<TowerView>(side < 0f ? "Towers/Archer_Reinforced" : "Towers/Archer_FinalB").gameObject, new Vector3(side * 1.05f, 0f, -1.35f), 24f);
                foreach (Transform part in tower.transform)
                    if (part.name != "Body") part.localRotation = Quaternion.Euler(0f, 165f, 0f);
            }
            SavePortrait(camera, castle.gameObject, "Castle_Won", 24f, 768);
            Object.DestroyImmediate(castle.gameObject);

            // 장면에 있는 동굴 문을 그대로 쓰고 앞에 적을 세운다.
            GameObject entrance = stage.gameObject.scene.GetRootGameObjects().Single(root => root.name == "Board " + MeadowVillage.Id).transform.Find("Entrance").gameObject;
            Transform gate = Group(stage, "Gate");
            GameObject copy = Object.Instantiate(entrance, gate);
            copy.SetActive(true);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 168f, 0f));
            EnemyView[] enemies = PrefabBuilder.Enemies();
            Pose(Stand(gate, enemies[0].gameObject, new Vector3(-0.55f, 0f, -1.05f), 195f), "Move", 0.2f);
            Pose(Stand(gate, enemies[1].gameObject, new Vector3(0.10f, 0f, -1.45f), 178f), "Move", 0.45f);
            Pose(Stand(gate, enemies[0].gameObject, new Vector3(0.72f, 0f, -1.00f), 165f), "Move", 0.7f);
            SavePortrait(camera, gate.gameObject, "Gate_Lost", 18f, 768);

            AssetDatabase.Refresh();
            Debug.Log("[MK] Capture.Illustrations 완료");
        }

        /// <summary>
        /// 지도 고르기 카드의 그림. 장면을 새로 굽고(UI 없이) 판마다 전투 카메라로 찍는다. UiBuilder.Build보다 먼저 한 번 실행한다.
        /// </summary>
        [MenuItem("MiniKingdom/Capture Map Pictures")]
        public static void MapPictures()
        {
            SceneBuilder.Build();
            var boards = Object.FindAnyObjectByType<BoardSet>();
            Directory.CreateDirectory(UiArt.PortraitDir);
            var size = new Vector2Int(976, 752); // 카드 그림 칸 488×376의 두 배
            foreach (MapInfo map in MapCatalog.All)
            {
                boards.Show(map.Id);
                Camera.main.GetComponent<BattleCamera>().Fit((float)size.x / size.y);
                Render("map_" + map.Id, size);
                File.Copy($"{ShotDir}/map_{map.Id}.png", $"{UiArt.PortraitDir}/Map_{map.Id}.png", true);
            }
            boards.Show(MapCatalog.All[0].Id);
            AssetDatabase.Refresh();
            Debug.Log("[MK] Capture.MapPictures 완료");
        }

        /// <summary>앱 아이콘: 잔디 타일 위에 선 파란 성</summary>
        [MenuItem("MiniKingdom/Capture App Icon")]
        public static void AppIcon()
        {
            OpenStudio(out Transform stage);
            foreach (Transform child in stage) child.gameObject.SetActive(false);
            Camera camera = PortraitCamera();
            Transform group = Group(stage, "Icon");
            Model(group, "hex_grass", Vector3.zero, 30f, 1.75f);
            group.GetChild(0).localScale = Vector3.Scale(group.GetChild(0).localScale, new Vector3(1f, .32f, 1f));
            Model(group, "building_castle_blue", Vector3.zero, 200f, 1.25f);
            Model(group, "tree_single_A", new Vector3(-1.32f, 0f, -0.55f), 20f, 1.5f);
            Model(group, "tree_single_A", new Vector3(1.38f, 0f, -0.35f), 80f, 1.7f);
            Model(group, "tree_single_B", new Vector3(1.0f, 0f, -0.95f), 140f, 1.2f);
            Bounds bounds = new Bounds(group.position, Vector3.zero);
            foreach (Renderer part in group.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
            camera.transform.position = bounds.center - camera.transform.forward * 24f;
            EditorTools.AppIcon.Save(Cutout(camera, 2048, 512));
            Debug.Log("[MK] Capture.AppIcon 완료");
        }

        static Transform Group(Transform stage, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(stage, false);
            return group;
        }

        static void Model(Transform parent, string model, Vector3 at, float yaw, float scale)
        {
            GameObject go = PrefabBuilder.Spawn(model, parent);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
        }

        // 검은 배경과 흰 배경으로 두 번 찍으면 그 차이에서 투명도를 알 수 있다. 내용에 맞춰 정사각형으로 자른다.
        static byte[] Cutout(Camera camera, int size, int outputSize)
        {
            Color[] black = Shoot(camera, size, Color.black), white = Shoot(camera, size, Color.white);
            int minX = size, minY = size, maxX = 0, maxY = 0;
            for (int i = 0; i < black.Length; i++)
            {
                float alpha = Mathf.Clamp01(1f - (white[i].g - black[i].g));
                black[i].a = alpha < 0.02f ? 0f : alpha;
                if (alpha < 0.1f) continue;
                minX = Mathf.Min(minX, i % size); maxX = Mathf.Max(maxX, i % size);
                minY = Mathf.Min(minY, i / size); maxY = Mathf.Max(maxY, i / size);
            }
            float side = Mathf.Max(maxX - minX, maxY - minY) * 1.04f;
            float left = (minX + maxX) * 0.5f - side * 0.5f, bottom = (minY + maxY) * 0.5f - side * 0.5f;
            var result = new Color[outputSize * outputSize];
            float step = side / outputSize;
            const int taps = 4;
            for (int y = 0; y < outputSize; y++)
            for (int x = 0; x < outputSize; x++)
            {
                Color sum = Color.clear; // 투명도가 곱해진 선형 색
                for (int k = 0; k < taps * taps; k++)
                {
                    int px = Mathf.RoundToInt(left + (x + (k % taps + 0.5f) / taps) * step), py = Mathf.RoundToInt(bottom + (y + (k / taps + 0.5f) / taps) * step);
                    if (px >= 0 && py >= 0 && px < size && py < size && black[py * size + px].a > 0f) sum += black[py * size + px];
                }
                sum /= taps * taps;
                if (sum.a <= 0f) continue;
                // 게임 화면의 밝기(노출 +0.22)에 가깝게 조금 밝힌다.
                Color c = new Color(sum.r, sum.g, sum.b) / sum.a * 1.2f;
                c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b)).gamma;
                c.a = sum.a;
                result[y * outputSize + x] = c;
            }
            var image = new Texture2D(outputSize, outputSize, TextureFormat.RGBA32, false);
            image.SetPixels(result);
            byte[] png = image.EncodeToPNG();
            Object.DestroyImmediate(image);
            return png;
        }

        // 선형 색 그대로 읽는다.
        static Color[] Shoot(Camera camera, int size, Color background)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            return ReadLinear(camera, new Vector2Int(size, size));
        }

        static Color[] ReadLinear(Camera camera, Vector2Int size)
        {
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGBAFloat, false, true);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            Color[] pixels = image.GetPixels();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
            return pixels;
        }

        // ---- 저장 ----

        static void Save(string name, Vector2Int size)
        {
            Camera.main.GetComponent<BattleCamera>().Fit((float)size.x / size.y);
            Render(name, size);
        }

        static void Render(string name, Vector2Int size)
        {
            Directory.CreateDirectory(ShotDir);
            Camera camera = Camera.main;
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            // 첫 번째 그리기에서는 셰이더와 그림자가 아직 준비되지 않을 수 있어 두 번 그린다.
            camera.Render();
            camera.Render();

            RenderTexture.active = target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            image.Apply();
            File.WriteAllBytes($"{ShotDir}/{name}.png", image.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
