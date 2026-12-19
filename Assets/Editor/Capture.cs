using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
            var runner = Object.FindFirstObjectByType<BattleRunner>();
            var views = Object.FindFirstObjectByType<BattleViews>();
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
                foreach (Animator animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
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
