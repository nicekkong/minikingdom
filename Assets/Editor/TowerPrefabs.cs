using System;
using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Ring = MiniKingdom.EditorTools.BoardGeometry.Ring;

namespace MiniKingdom.EditorTools
{
    /// <summary>타워 12개의 모습. 움직이지 않는 부분은 메시 하나로 합치고, 도는 부분만 따로 둔다.</summary>
    static class TowerPrefabs
    {
        const string Folder = PrefabBuilder.Dir + "/Towers";
        const float DeckHeight = 1.40f;   // building_tower_base의 윗바닥
        const float ArcherModelHeight = 2.25f;
        const int ArcherTriangles = 1500;

        // Medieval 색표에서 쓰는 칸(UV)
        static readonly Vector2 StoneLight = new Vector2(.3125f, .42f);
        static readonly Vector2 StoneDark = new Vector2(.3125f, .33f);
        static readonly Vector2 Wood = new Vector2(.6875f, .90f);
        static readonly Vector2 Gold = new Vector2(.4375f, .735f);
        static readonly Vector2 GoldDark = new Vector2(.4375f, .62f);

        // Adventurer 색표에서 두건이 쓰는 초록 칸을 바꿀 색(왼쪽 u, 아래 v). null이면 초록 그대로다.
        static readonly Vector2 BlueCloth = new Vector2(.375f, 0f);
        static readonly Vector2 RedCloth = new Vector2(.50f, 0f);

        public static void Build()
        {
            Mesh blue = ArcherFigure("Archer_Blue", BlueCloth);
            Mesh red = ArcherFigure("Archer_Red", RedCloth);
            Mesh green = ArcherFigure("Archer_Green", null);

            ArcherTower(Tier.Base, "blue", 0.52f, 0.95f, blue, 0.66f, 1);
            ArcherTower(Tier.Reinforced, "blue", 0.82f, 1.0f, blue, 0.62f, 2);
            ArcherTower(Tier.BranchA, "red", 0.74f, 1.0f, red, 0.56f, 3);
            ArcherTower(Tier.BranchB, "green", 1.02f, 0.80f, green, 0.72f, 1);
            ArcherTower(Tier.FinalA, "red", 0.80f, 1.0f, red, 0.58f, 3);
            ArcherTower(Tier.FinalB, "green", 1.10f, 0.80f, green, 0.76f, 1);

            CatapultTower(Tier.Base, "blue", 0f, 1.20f);
            CatapultTower(Tier.Reinforced, "blue", 0.46f, 1.15f);
            CatapultTower(Tier.BranchA, "blue", 0.50f, 1.38f);
            CatapultTower(Tier.BranchB, "red", 0.52f, 1.15f);
            CatapultTower(Tier.FinalA, "blue", 0.58f, 1.45f);
            CatapultTower(Tier.FinalB, "red", 0.60f, 1.22f);
        }

        // ---- 궁수 타워 ----

        static void ArcherTower(Tier tier, string color, float tall, float wide, Mesh figure, float archerHeight, int archers)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            var parts = new GameObject("parts");
            Plinth(parts.transform, final);
            Part(parts, "building_tower_base_" + color, Vector3.zero, 180f, new Vector3(wide, tall, wide));
            float deck = DeckHeight * tall;
            string flag = final ? "yellow" : color;

            switch (tier)
            {
                case Tier.Base:
                    Railing(parts, deck, wide * 0.455f, 0.45f);
                    Flag(parts, flag, deck, 0.34f, 30f, 1.35f);
                    break;
                case Tier.Reinforced:
                    Flag(parts, flag, deck, 0.36f, 0f, 2.3f);
                    Part(parts, "bucket_arrows", new Vector3(0f, deck, -0.30f), 0f, Vector3.one * 1.35f);
                    break;
                case Tier.BranchA:
                case Tier.FinalA:
                    Flag(parts, flag, deck, 0f, 0f, final ? 3.0f : 2.5f);
                    for (int i = 0; i < 3; i++)
                        Part(parts, "bucket_arrows", Around(0.36f, i * 120f + 60f, deck), 0f, Vector3.one * 1.35f);
                    break;
                default:
                    Flag(parts, flag, deck, 0.34f, 30f, final ? 2.4f : 2.0f);
                    if (final) Flag(parts, flag, deck, 0.34f, 330f, 2.4f);
                    break;
            }
            if (final)
                for (int i = 0; i < 2; i++) Flag(parts, "yellow", 0.10f, 0.50f, i == 0 ? 150f : 210f, 1.5f);

            var root = new GameObject($"Archer_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);

            var aimers = new List<Transform>();
            var muzzles = new List<Transform>();
            for (int i = 0; i < archers; i++)
            {
                Vector3 stand = archers == 1 ? new Vector3(0f, deck, 0f) : Around(0.23f, i * 360f / archers + (archers == 2 ? 90f : 0f), deck);
                float size = archerHeight / ArcherModelHeight;
                Transform aimer = Child(root.transform, "Archer " + i, stand);
                PrefabBuilder.Show(aimer, "Figure", figure, "Adventurer", Vector3.zero, Quaternion.identity, Vector3.one * size);
                aimers.Add(aimer);
                muzzles.Add(Child(aimer, "Muzzle", new Vector3(0f, archerHeight * 0.42f, archerHeight * 0.5f)));
            }
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Archer), ("_tier", tier),
                ("_aimers", aimers.ToArray()), ("_muzzles", muzzles.ToArray()));
            PrefabBuilder.SavePrefab(root, Folder);
        }

        /// <summary>석궁을 겨눈 두건 쓴 궁수. 동작 없이 자세 하나로 굳힌 메시다.</summary>
        static Mesh ArcherFigure(string name, Vector2? cloth)
        {
            GameObject model = PrefabBuilder.Spawn("RogueHooded", null);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                if (part.name == "1H_Crossbow" || part.name.StartsWith("Knife") || part.name == "Throwable") Object.DestroyImmediate(part.gameObject);
            AnimationClip aim = AssetDatabase.LoadAllAssetsAtPath(ArtImport.KayKitDir + "/Adventurers/RogueHooded.fbx")
                .OfType<AnimationClip>().First(c => c.name == "2H_Ranged_Aiming");
            aim.SampleAnimation(model, 0.3f);
            var recolored = new List<Mesh>();
            if (cloth.HasValue)
            {
                // 초록 칸(왼쪽 두 열, 위에서 둘째와 셋째 줄)의 명암을 새 칸으로 옮긴다.
                recolored = MeshBaker.Recolor(model, uv =>
                {
                    bool green = uv.x < .25f && uv.y > .5f && uv.y < .75f || uv.x > .125f && uv.x < .25f && uv.y > .25f && uv.y < .5f;
                    if (!green) return uv;
                    return cloth.Value + new Vector2(Mathf.Repeat(uv.x, .125f), .03f + Mathf.Repeat(uv.y, .25f) * .6f);
                });
            }
            var root = new GameObject("figure");
            model.transform.SetParent(root.transform, false);
            Mesh mesh = MeshBaker.Combine($"{PrefabBuilder.MeshDir}/{name}.asset", root, out _, ArcherTriangles);
            MeshBaker.Discard(recolored);
            Object.DestroyImmediate(root);
            return mesh;
        }

        // ---- 투석기 ----

        static void CatapultTower(Tier tier, string color, float tall, float size)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            bool rocks = tier == Tier.BranchA || tier == Tier.FinalA;
            bool fire = tier == Tier.BranchB || tier == Tier.FinalB;
            string flag = final ? "yellow" : color;
            var parts = new GameObject("parts");
            float deck = Plinth(parts.transform, final);
            if (tier == Tier.Base)
            {
                Part(parts, "projectile_catapult", new Vector3(0.38f, deck + 0.10f, -0.26f), 20f, Vector3.one * 0.85f);
                Part(parts, "projectile_catapult", new Vector3(0.24f, deck + 0.09f, -0.40f), 80f, Vector3.one * 0.75f);
            }
            else
            {
                deck = DeckHeight * tall;
                Part(parts, "building_tower_base_" + color, Vector3.zero, 180f, new Vector3(0.95f, tall, 0.95f));
            }

            if (tier == Tier.Base) Flag(parts, flag, deck, 0.46f, 320f, 1.5f);
            else Flag(parts, flag, deck, 0.44f, 30f, final ? 2.2f : 1.5f);
            if (final) Flag(parts, flag, deck, 0.44f, 330f, 2.2f);

            if (rocks)
            {
                Part(parts, "rock_single_C", new Vector3(-0.40f, 0.06f, -0.34f), 40f, Vector3.one * 1.15f);
                Part(parts, "rock_single_D", new Vector3(0.42f, 0.06f, -0.32f), 100f, Vector3.one * 1.15f);
                Part(parts, "projectile_catapult", new Vector3(0.16f, 0.20f, -0.48f), 10f, Vector3.one * 1.0f);
            }
            if (fire)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var at = new Vector3(0.40f * side, 0.06f, -0.36f);
                    Part(parts, "barrel", at, 0f, new Vector3(1.25f, 1.1f, 1.25f));
                    PrefabBuilder.Show(parts.transform, "Flame", PrefabBuilder.GeneratedMesh("flame"), "Flame", at + Vector3.up * 0.20f, Quaternion.Euler(0f, side * 60f, 0f), new Vector3(.45f, .40f, .45f));
                }
            }

            var root = new GameObject($"Catapult_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);
            BuildEngine(root, tier, color, deck, size, rocks, fire);
            PrefabBuilder.SavePrefab(root, Folder);
        }

        // 도는 투석기와 따로 움직이는 팔. KayKit 모델에서 팔은 이미 나뉘어 있다.
        static void BuildEngine(GameObject root, Tier tier, string color, float deck, float size, bool rocks, bool fire)
        {
            GameObject source = PrefabBuilder.Spawn("building_tower_catapult_" + color, null);
            Transform turretModel = source.transform.Find("catapult_turret_" + color);
            Transform armModel = turretModel.Find("catapult_arm_" + color);
            Vector3 pivot = armModel.localPosition;

            Transform aimer = Child(root.transform, "Engine", new Vector3(0f, deck, 0f));
            aimer.localScale = Vector3.one * size;
            PrefabBuilder.Show(aimer, "Turret", turretModel.GetComponent<MeshFilter>().sharedMesh, "Medieval", Vector3.zero, Quaternion.identity, Vector3.one);
            GameObject arm = PrefabBuilder.Show(aimer, "Arm", armModel.GetComponent<MeshFilter>().sharedMesh, "Medieval", pivot, Quaternion.identity, Vector3.one);
            Object.DestroyImmediate(source);

            // 그릇은 팔 끝(-z)에 있다.
            var cup = new Vector3(0f, 0.05f, -0.55f);
            var load = new GameObject("Load");
            load.transform.SetParent(arm.transform, false);
            load.transform.localPosition = cup + Vector3.up * (rocks ? 0.14f : 0.08f);
            Mesh stone = AssetDatabase.LoadAssetAtPath<Mesh>(PrefabBuilder.MeshDir + "/Boulder.asset");
            PrefabBuilder.Show(load.transform, "Stone", stone, "Medieval", Vector3.zero, Quaternion.identity, Vector3.one * (rocks ? 1.55f : 1.05f));
            if (fire) PrefabBuilder.Show(load.transform, "Flame", PrefabBuilder.GeneratedMesh("flame"), "Flame", Vector3.down * 0.03f, Quaternion.identity, new Vector3(.75f, .48f, .75f));

            Transform muzzle = Child(aimer, "Muzzle", pivot + new Vector3(0f, 0.55f, 0.05f));
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Catapult), ("_tier", tier),
                ("_aimers", new[] { aimer }), ("_muzzles", new[] { muzzle }), ("_arm", arm.transform), ("_load", load));
        }

        // ---- 부품 ----

        /// <summary>모든 타워의 받침. 배치 반지름과 같은 크기이고, 최종 단계는 금테 두른 두 단이다. 윗면 높이를 돌려준다.</summary>
        static float Plinth(Transform parent, bool final)
        {
            float r = TowerCatalog.Radius;
            var buffer = new BoardGeometry.MeshBuffer();
            float top = final ? 0.14f : 0.07f;
            BoardGeometry.Lathe(buffer, final
                ? new[]
                {
                    new Ring(0f, r + 0.03f, GoldDark), new Ring(0.05f, r + 0.03f, Gold), new Ring(0.07f, r, Gold), new Ring(0.07f, r - 0.03f, StoneDark),
                    new Ring(0.12f, r - 0.03f, StoneLight), new Ring(top, r - 0.06f, StoneLight), new Ring(top, 0f, StoneLight),
                }
                : new[]
                {
                    new Ring(0f, r, StoneDark), new Ring(0.05f, r, StoneLight), new Ring(top, r - 0.03f, StoneLight), new Ring(top, 0f, StoneLight),
                }, 12);
            PrefabBuilder.Show(parent, "Plinth", buffer.ToMesh("plinth"), "Medieval", Vector3.zero, Quaternion.identity, Vector3.one);
            return top;
        }

        // 여섯 변을 두르는 나무 난간. 울타리 모델은 원점에서 x로 1만큼 떨어져 있다.
        static void Railing(GameObject parts, float height, float reach, float scale)
        {
            for (int i = 0; i < 6; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 60f, 0f);
                GameObject fence = Part(parts, "fence_wood_straight", turn * new Vector3(reach - scale, 0f, 0f) + Vector3.up * height, 0f, Vector3.one * scale);
                fence.transform.localRotation = turn * fence.transform.localRotation;
            }
        }

        static void Flag(GameObject parts, string color, float height, float reach, float angle, float size) =>
            Part(parts, "flag_" + color, Around(reach, angle, height), 90f, Vector3.one * size);

        static Vector3 Around(float radius, float angle, float height) => Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, radius) + Vector3.up * height;

        static GameObject Part(GameObject parts, string model, Vector3 at, float yaw, Vector3 scale)
        {
            GameObject go = PrefabBuilder.Spawn(model, parts.transform);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            return go;
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }
    }
}
