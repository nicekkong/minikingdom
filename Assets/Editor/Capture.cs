using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
            EditorSceneManager.OpenScene(MeadowSceneBuilder.ScenePath);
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
            EditorSceneManager.OpenScene(MeadowSceneBuilder.ScenePath);
            var runner = Object.FindAnyObjectByType<BattleRunner>();
            var views = Object.FindAnyObjectByType<BattleViews>();
            views.Connect();
            BattleConfig slice = MeadowVillage.CreateSlice();
            var enemies = slice.Enemies.ToDictionary(e => e.Key,
                e => new EnemyDef(e.Key, e.Value.Hp * toughness, e.Value.Speed, e.Value.Reward, e.Value.LeakDamage));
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

        /// <summary>타워 12개를 나란히 세운 그림과, 두 적을 가까이에서 본 그림을 저장한다.</summary>
        [MenuItem("MiniKingdom/Capture Towers")]
        public static void Towers()
        {
            OpenStudio(out Transform stage);
            TowerView[] towers = PrefabBuilder.Towers();
            for (int i = 0; i < towers.Length; i++)
            {
                GameObject tower = Stand(stage, towers[i].gameObject, new Vector3((i % 6 - 2.5f) * 1.9f, 0f, i < 6 ? 1.6f : -1.6f), 0f);
                foreach (Transform part in tower.transform)
                    if (part.name != "Body") part.localRotation = Quaternion.Euler(0f, 150f, 0f);
            }
            SaveStudio("towers", new Vector3(0f, 0.6f, 0f), 12.6f, new Vector2Int(1920, 1080));

            OpenStudio(out stage);
            EnemyView[] enemies = PrefabBuilder.Enemies();
            float[] turns = { 180f, 130f, 90f, 0f };
            for (int kind = 0; kind < enemies.Length; kind++)
            for (int i = 0; i < turns.Length; i++)
            {
                GameObject enemy = Stand(stage, enemies[kind].gameObject, new Vector3((i - 2.75f) * 0.95f, 0f, kind == 0 ? 0.65f : -0.65f), turns[i]);
                Pose(enemy, "Move", 0.2f + i * 0.23f);
            }
            for (int kind = 0; kind < enemies.Length; kind++)
            for (int i = 0; i < 2; i++)
                Pose(Stand(stage, enemies[kind].gameObject, new Vector3(1.75f + i * 1.15f, 0f, kind == 0 ? 0.65f : -0.65f), 120f), "Death", i == 0 ? 0.25f : 0.8f);
            SaveStudio("enemies", new Vector3(0.1f, 0.3f, 0f), 6.8f, new Vector2Int(1920, 1080));
            Debug.Log("[MK] Capture.Towers 완료");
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
            var scene = EditorSceneManager.OpenScene(MeadowSceneBuilder.ScenePath);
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
            readonly BattleViews _views;
            readonly Hud _hud;
            readonly Camera _world, _ui;
            readonly Vector2Int _size;
            readonly RenderTexture _target;

            public HudStage(Vector2Int size, int gold = 0)
            {
                EditorSceneManager.OpenScene(MeadowSceneBuilder.ScenePath);
                _size = size;
                Runner = Object.FindAnyObjectByType<BattleRunner>();
                _views = Object.FindAnyObjectByType<BattleViews>();
                _hud = Object.FindAnyObjectByType<Hud>();
                Placement = Object.FindAnyObjectByType<PlacementController>();
                Menu = Object.FindAnyObjectByType<TowerMenu>();
                _views.Connect();
                if (gold > 0)
                {
                    BattleConfig slice = MeadowVillage.CreateSlice();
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
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _ui;
                canvas.planeDistance = 10f;
                canvas.scaleFactor = size.y / 1080f;
                var safe = Object.FindAnyObjectByType<SafeArea>();
                float notch = size.x * 9 > size.y * 17 ? 90f : 0f;
                safe.Apply(new Rect(notch, 0f, size.x - notch, size.y), size);
                Canvas.ForceUpdateCanvases();
            }

            public void Build(TowerKind kind, Vec2 at, Tier tier)
            {
                Core.Battle battle = Runner.Battle;
                if (!battle.TryPlace(kind, at, out Tower tower)) throw new InvalidOperationException($"[MK] {at.X}, {at.Y}에 놓을 수 없다: {battle.CheckPlacement(at)}, 금화 {battle.Gold}");
                foreach (Tier step in StepsTo(tier)) battle.TryUpgrade(tower.Id, tower.Tier, step);
            }

            /// <summary>미리보기가 이 자리에 오도록 손가락을 둔다.</summary>
            public void Point(Vec2 ground, TowerKind kind)
            {
                Vector2 finger = _world.WorldToScreenPoint(new Vector3(ground.X, 0f, ground.Y));
                Placement.Begin(kind);
                Placement.Aim(finger - new Vector2(0f, PlacementController.Lift * _size.y));
            }

            public void Run(float seconds)
            {
                for (float t = 0f; t < seconds; t += BattleClock.Step)
                {
                    Runner.Step(BattleClock.Step);
                    _views.Refresh(BattleClock.Step);
                    foreach (Animator animator in Object.FindObjectsByType<Animator>())
                    {
                        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        animator.Update(BattleClock.Step);
                    }
                }
            }

            public void Save(string name)
            {
                Runner.Step(0f);
                _views.Refresh(0f);
                _hud.Refresh(0.4f);
                Menu.Refresh(0f);
                foreach (TowerCard card in Object.FindObjectsByType<TowerCard>()) card.Refresh();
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

        // ---- 카드에 쓰는 타워 그림 ----

        /// <summary>타워 12개를 배경 없이 찍어 UI 그림으로 저장한다. UiBuilder.Build보다 먼저 한 번 실행한다.</summary>
        [MenuItem("MiniKingdom/Capture Portraits")]
        public static void Portraits()
        {
            OpenStudio(out Transform stage);
            foreach (Transform child in stage) child.gameObject.SetActive(false);
            Camera camera = Camera.main;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.GetUniversalAdditionalCameraData().renderShadows = false;
            camera.transform.rotation = Quaternion.Euler(26f, 0f, 0f);
            camera.fieldOfView = 20f;
            Directory.CreateDirectory(UiArt.PortraitDir);
            foreach (TowerView prefab in PrefabBuilder.Towers())
            {
                GameObject tower = Stand(stage, prefab.gameObject, Vector3.zero, 24f);
                foreach (Transform part in tower.transform)
                    if (part.name != "Body") part.localRotation = Quaternion.Euler(0f, 165f, 0f);
                Bounds bounds = default;
                foreach (Renderer part in tower.GetComponentsInChildren<Renderer>())
                {
                    if (bounds.size == Vector3.zero) bounds = part.bounds;
                    else bounds.Encapsulate(part.bounds);
                }
                camera.transform.position = bounds.center - camera.transform.forward * 12f;
                File.WriteAllBytes($"{UiArt.PortraitDir}/{prefab.Kind}_{prefab.Tier}.png", Cutout(camera, 1024, 256));
                Object.DestroyImmediate(tower);
            }
            AssetDatabase.Refresh();
            Debug.Log("[MK] Capture.Portraits 완료");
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
