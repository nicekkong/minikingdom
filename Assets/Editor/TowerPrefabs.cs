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
    /// <summary>타워 다섯 종류 × 여섯 단계의 모습(훈련소는 <see cref="BarracksPrefabs"/>). 움직이지 않는 부분은 메시 하나로 합치고, 도는 부분만 따로 둔다.</summary>
    static class TowerPrefabs
    {
        const string Folder = PrefabBuilder.Dir + "/Towers";
        internal const float DeckHeight = 1.40f;   // building_tower_base의 윗바닥
        const float ArcherModelHeight = 2.25f;
        const int ArcherTriangles = 1500;

        // Medieval 색표에서 쓰는 칸(UV)
        internal static readonly Vector2 StoneLight = new Vector2(.3125f, .42f);
        internal static readonly Vector2 StoneDark = new Vector2(.3125f, .33f);
        static readonly Vector2 Wood = new Vector2(.6875f, .90f);
        static readonly Vector2 Gold = new Vector2(.4375f, .735f);
        static readonly Vector2 GoldDark = new Vector2(.4375f, .62f);

        // 해골 색표에서 수정이 쓰는 칸. 보라는 흰-회색 칸에 ArcaneGlow의 보라를 곱한 색이고, 하늘빛은 위가 밝다.
        internal static readonly Vector2 VioletDeep = new Vector2(.9375f, .34f);
        internal static readonly Vector2 VioletLight = new Vector2(.9375f, .49f);
        internal static readonly Vector2 IceDeep = new Vector2(.4375f, .07f);
        internal static readonly Vector2 IceLight = new Vector2(.4375f, .235f);
        static readonly Vector2 RingGold = new Vector2(.3125f, .20f);
        static readonly Vector2 RingShade = new Vector2(.3125f, .10f);
        static readonly Vector2 Snow = new Vector2(.1875f, .97f);   // Medieval 색표의 흰 칸
        static readonly Vector2 SnowShade = new Vector2(.0625f, .64f); // 옅은 하늘빛. 칸 위쪽 끝은 밉맵에서 검은 칸과 섞인다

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

            foreach (Tier tier in Enum.GetValues(typeof(Tier)))
            {
                MagicTower(tier);
                FrostTower(tier);
                MineTower(tier);
            }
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

        // ---- 마법 탑: 받침 위에 떠 있는 보라 수정 ----

        static void MagicTower(Tier tier)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            bool chain = tier == Tier.BranchA || tier == Tier.FinalA;
            bool beam = tier == Tier.BranchB || tier == Tier.FinalB;
            string color = chain ? "yellow" : beam ? "red" : "blue";
            float tall = tier == Tier.Base ? 0.50f : final ? 0.74f : 0.66f;
            var parts = new GameObject("parts");
            Plinth(parts.transform, final);
            Part(parts, "building_tower_base_" + color, Vector3.zero, 180f, new Vector3(0.95f, tall, 0.95f));
            float deck = DeckHeight * tall;
            // 수정을 받치는 금빛 그릇
            Show(parts, "Cradle", Cradle(0.20f + (final ? 0.04f : 0f)), "Skeleton", new Vector3(0f, deck, 0f));
            if (tier != Tier.Base) Flag(parts, final ? "yellow" : color, deck, 0.36f, 35f, final ? 2.2f : 1.7f);
            if (final)
            {
                Flag(parts, "yellow", deck, 0.36f, 325f, 2.2f);
                for (int i = 0; i < 2; i++) Flag(parts, "yellow", 0.10f, 0.50f, i == 0 ? 150f : 210f, 1.5f);
            }
            if (tier == Tier.Reinforced || chain)
                for (int i = 0; i < (chain ? 3 : 2); i++)
                    Show(parts, "Shard", Crystals(new[] { new Shard(Vector3.zero, 12f, 0f, 0.20f, 0.05f) }, VioletDeep, VioletLight).ToMesh("shard"), "ArcaneGlow",
                        Around(0.45f, i * 120f + 100f, 0.07f));

            var root = new GameObject($"Magic_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);

            // 떠 있는 수정 묶음. 목표 쪽으로 돌고 끝에서 번개나 광선이 나온다.
            float lift = deck + 0.10f;
            Transform aimer = Child(root.transform, "Crystal", new Vector3(0f, lift, 0f));
            Shard[] shards;
            switch (tier)
            {
                case Tier.Base:
                    shards = new[] { new Shard(Vector3.zero, 0f, 0f, 0.46f, 0.10f), new Shard(new Vector3(0.09f, 0f, 0.03f), 22f, 20f, 0.24f, 0.06f) };
                    break;
                case Tier.Reinforced:
                    shards = new[]
                    {
                        new Shard(Vector3.zero, 0f, 0f, 0.56f, 0.12f), new Shard(new Vector3(0.11f, 0f, 0.02f), 24f, 10f, 0.30f, 0.07f),
                        new Shard(new Vector3(-0.09f, 0f, -0.05f), 20f, 200f, 0.26f, 0.06f),
                    };
                    break;
                case Tier.BranchA:
                case Tier.FinalA:
                    // 가운데 기둥에서 바깥으로 뻗은 가시. 번개가 이 끝에서 끝으로 튄다.
                    int spikes = final ? 6 : 4;
                    var list = new List<Shard> { new Shard(Vector3.zero, 0f, 0f, final ? 0.60f : 0.52f, 0.10f) };
                    for (int i = 0; i < spikes; i++) list.Add(new Shard(new Vector3(0f, 0.12f, 0f), 58f, i * 360f / spikes + 15f, final ? 0.30f : 0.26f, 0.045f));
                    shards = list.ToArray();
                    break;
                default:
                    // 한 덩어리의 큰 수정. 광선을 모으는 금테를 두른다.
                    shards = new[] { new Shard(Vector3.zero, 0f, 0f, final ? 0.64f : 0.58f, final ? 0.17f : 0.15f) };
                    break;
            }
            float top = shards[0].Height;
            PrefabBuilder.Show(aimer, "Shards", Saved($"Magic_{tier}_Crystal", Crystals(shards, VioletDeep, VioletLight)), "ArcaneGlow", Vector3.zero, Quaternion.identity, Vector3.one);
            if (beam)
            {
                var rings = new BoardGeometry.MeshBuffer();
                GoldRing(rings, 0.24f, top * 0.42f);
                if (final) GoldRing(rings, 0.21f, top * 0.70f);
                PrefabBuilder.Show(aimer, "Rings", Saved($"Magic_{tier}_Rings", rings), "Skeleton", Vector3.zero, Quaternion.identity, Vector3.one);
            }
            Transform muzzle = Child(aimer, "Muzzle", new Vector3(0f, top * (beam ? 0.55f : 0.9f), beam ? 0.10f : 0f));
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Magic), ("_tier", tier),
                ("_aimers", new[] { aimer }), ("_muzzles", new[] { muzzle }));
            PrefabBuilder.SavePrefab(root, Folder);
        }

        // ---- 서리 탑: 눈 덮인 받침과 하늘빛 얼음 결정 ----

        static void FrostTower(Tier tier)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            bool freeze = tier == Tier.BranchA || tier == Tier.FinalA;
            bool chill = tier == Tier.BranchB || tier == Tier.FinalB;
            string color = chill ? "green" : "blue";
            float tall = tier == Tier.Base ? 0.48f : final ? 0.72f : 0.64f;
            var parts = new GameObject("parts");
            Plinth(parts.transform, final);
            Part(parts, "building_tower_base_" + color, Vector3.zero, 180f, new Vector3(0.95f, tall, 0.95f));
            float deck = DeckHeight * tall;
            Show(parts, "Snow", SnowCap(final ? 0.34f : 0.30f), "Medieval", new Vector3(0f, deck, 0f));
            if (tier != Tier.Base) Flag(parts, final ? "yellow" : color, deck, 0.38f, 320f, final ? 2.2f : 1.7f);
            if (final)
            {
                Flag(parts, "yellow", deck, 0.38f, 40f, 2.2f);
                for (int i = 0; i < 2; i++) Flag(parts, "yellow", 0.10f, 0.50f, i == 0 ? 150f : 210f, 1.5f);
            }
            // 바닥에 솟은 얼음 조각
            int ground = tier == Tier.Base ? 0 : tier == Tier.Reinforced ? 2 : final ? 4 : 3;
            for (int i = 0; i < ground; i++)
                Show(parts, "Ice", Crystals(new[] { new Shard(Vector3.zero, 18f, 0f, 0.18f + 0.03f * (i % 2), 0.055f), new Shard(new Vector3(0.05f, 0f, 0f), 35f, 60f, 0.11f, 0.04f) }, IceDeep, IceLight).ToMesh("ice"), "CrystalGlow",
                    Around(0.46f, i * 360f / ground + 70f, 0.07f));

            var root = new GameObject($"Frost_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);

            Transform aimer = Child(root.transform, "Crystal", new Vector3(0f, deck + 0.04f, 0f));
            var shards = new List<Shard>();
            if (freeze)
            {
                // 빙결: 뭉툭한 큰 얼음덩이 둘레에 작은 결정
                shards.Add(new Shard(Vector3.zero, 0f, 0f, final ? 0.50f : 0.44f, final ? 0.19f : 0.17f, blunt: true));
                for (int i = 0; i < (final ? 5 : 3); i++) shards.Add(new Shard(Around(0.16f, i * 360f / (final ? 5 : 3), 0f), 30f, i * 360f / (final ? 5 : 3), 0.24f, 0.05f));
            }
            else if (chill)
            {
                // 한파: 가운데 가는 기둥과 사방으로 눕힌 고드름
                shards.Add(new Shard(Vector3.zero, 0f, 0f, final ? 0.60f : 0.54f, 0.08f));
                int spikes = final ? 8 : 6;
                for (int i = 0; i < spikes; i++) shards.Add(new Shard(new Vector3(0f, 0.06f + 0.05f * (i % 2), 0f), 72f, i * 360f / spikes, final ? 0.34f : 0.28f, 0.04f));
            }
            else
            {
                int count = tier == Tier.Base ? 3 : 5;
                shards.Add(new Shard(Vector3.zero, 0f, 0f, tier == Tier.Base ? 0.40f : 0.50f, 0.09f));
                for (int i = 1; i < count; i++) shards.Add(new Shard(Around(0.07f, i * 360f / (count - 1), 0f), 26f, i * 360f / (count - 1), 0.30f - 0.03f * (i % 2), 0.055f));
            }
            PrefabBuilder.Show(aimer, "Shards", Saved($"Frost_{tier}_Crystal", Crystals(shards.ToArray(), IceDeep, IceLight)), "CrystalGlow", Vector3.zero, Quaternion.identity, Vector3.one);
            Transform muzzle = Child(aimer, "Muzzle", new Vector3(0f, shards[0].Height * 0.5f, 0f));
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Frost), ("_tier", tier),
                ("_aimers", new[] { aimer }), ("_muzzles", new[] { muzzle }));
            PrefabBuilder.SavePrefab(root, Folder);
        }

        // ---- 금광: KayKit 광산 건물과 쌓인 금 ----

        static void MineTower(Tier tier)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            bool deep = tier == Tier.BranchA || tier == Tier.FinalA;
            bool bounty = tier == Tier.BranchB || tier == Tier.FinalB;
            string color = tier == Tier.Base ? "blue" : tier == Tier.Reinforced ? "yellow" : deep ? "red" : "green";
            var parts = new GameObject("parts");
            float floor = Plinth(parts.transform, final);
            float size = tier == Tier.Base ? 0.44f : final ? 0.52f : 0.48f;
            Part(parts, "building_mine_" + color, new Vector3(0f, floor, 0.04f), 180f, Vector3.one * size);
            switch (tier)
            {
                case Tier.Reinforced:
                    Part(parts, "sack", new Vector3(-0.36f, floor, -0.30f), 30f, Vector3.one * 0.95f);
                    Part(parts, "crate_A_big", new Vector3(0.38f, floor, -0.22f), -20f, Vector3.one * 0.55f);
                    break;
                case Tier.BranchA:
                case Tier.FinalA:
                    // 깊은 갱도: 버팀목 나무와 손수레
                    Part(parts, "resource_lumber", new Vector3(0.36f, floor, -0.30f), 70f, Vector3.one * 0.65f);
                    Part(parts, "wheelbarrow", new Vector3(-0.34f, floor, -0.32f), 200f, Vector3.one * 0.85f);
                    if (final) Part(parts, "crate_A_big", new Vector3(0.40f, floor, 0.20f), 15f, Vector3.one * 0.6f);
                    break;
                case Tier.BranchB:
                case Tier.FinalB:
                    // 현상금: 금화 자루와 통
                    Part(parts, "sack", new Vector3(-0.38f, floor, -0.28f), 30f, Vector3.one * 1.0f);
                    Part(parts, "barrel", new Vector3(0.38f, floor, -0.28f), 0f, Vector3.one * 1.0f);
                    break;
            }
            // 바위 앞 양쪽 모서리의 깃발. 전투 카메라에서 바위에 가리지 않고, 색으로 단계와 갈래를 알린다.
            if (tier != Tier.Base) Flag(parts, color, floor, 0.44f, 145f, final ? 2.1f : 1.8f);
            if (final) Flag(parts, "yellow", floor, 0.44f, 215f, 2.1f);

            var root = new GameObject($"Mine_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);

            // 입구 앞의 금 더미. 금화가 여기서 튀어 오른다. 단계가 오를수록 크다.
            int nuggets = tier == Tier.Base ? 3 : tier == Tier.Reinforced ? 5 : final ? 9 : 7;
            Transform aimer = Child(root.transform, "Gold", new Vector3(0f, floor, -0.36f));
            var pile = new List<Shard>();
            for (int i = 0; i < nuggets; i++)
            {
                float angle = i * 137.5f, reach = 0.05f + 0.035f * Mathf.Sqrt(i);
                pile.Add(new Shard(Around(reach, angle, 0f), 40f + 15f * (i % 3), angle, 0.07f + 0.015f * ((nuggets - i) % 3), 0.04f, blunt: true));
            }
            PrefabBuilder.Show(aimer, "Nuggets", Saved($"Mine_{tier}_Gold", Crystals(pile.ToArray(), GoldDark, Gold)), "Medieval", Vector3.zero, Quaternion.identity, Vector3.one);
            Transform muzzle = Child(aimer, "Muzzle", new Vector3(0f, 0.12f, 0f));
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Mine), ("_tier", tier),
                ("_aimers", new[] { aimer }), ("_muzzles", new[] { muzzle }));
            PrefabBuilder.SavePrefab(root, Folder);
        }

        // ---- 만든 메시 ----

        /// <summary>결정 하나. 바닥 at에서 tilt만큼 바깥으로 기울어 yaw 쪽을 향한다. blunt이면 끝이 뭉툭하다.</summary>
        internal readonly struct Shard
        {
            public readonly Vector3 At;
            public readonly float Tilt, Yaw, Height, Radius;
            public readonly bool Blunt;

            public Shard(Vector3 at, float tilt, float yaw, float height, float radius, bool blunt = false)
            {
                At = at;
                Tilt = tilt;
                Yaw = yaw;
                Height = height;
                Radius = radius;
                Blunt = blunt;
            }
        }

        /// <summary>여섯 모 결정 묶음. 아래는 진한 색, 위는 밝은 색이고 면마다 각이 져 장난감 보석처럼 보인다.</summary>
        internal static BoardGeometry.MeshBuffer Crystals(Shard[] shards, Vector2 deep, Vector2 light)
        {
            var all = new BoardGeometry.MeshBuffer();
            foreach (Shard shard in shards)
            {
                var one = new BoardGeometry.MeshBuffer();
                Vector2 middle = Vector2.Lerp(deep, light, 0.55f);
                BoardGeometry.Lathe(one, shard.Blunt
                    ? new[]
                    {
                        new Ring(0f, 0.70f, deep), new Ring(0.15f, 1f, middle), new Ring(0.70f, 0.95f, light), new Ring(1f, 0.45f, light), new Ring(1f, 0f, light),
                    }
                    : new[]
                    {
                        new Ring(0f, 0.55f, deep), new Ring(0.12f, 1f, middle), new Ring(0.72f, 0.92f, light), new Ring(1f, 0f, light),
                    }, 6);
                Quaternion turn = Quaternion.Euler(0f, shard.Yaw, 0f) * Quaternion.Euler(shard.Tilt, 0f, 0f);
                all.Append(one, Matrix4x4.TRS(shard.At, turn, new Vector3(shard.Radius, shard.Height, shard.Radius)));
            }
            return all;
        }

        // 프리팹이 따로 가리키는 메시는 파일로 남긴다. 몸체에 합칠 메시는 ToMesh로 충분하다.
        static Mesh Saved(string name, BoardGeometry.MeshBuffer buffer) => MeshBaker.Save($"{PrefabBuilder.MeshDir}/{name}.asset", buffer.ToMesh(name));

        // 수정을 받치는 금빛 그릇. 해골 색표의 금빛 칸을 쓴다.
        static Mesh Cradle(float radius)
        {
            var b = new BoardGeometry.MeshBuffer();
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(0f, radius * 0.55f, RingShade), new Ring(0.05f, radius * 0.75f, RingShade), new Ring(0.09f, radius, RingGold),
                new Ring(0.11f, radius, RingGold), new Ring(0.11f, radius * 0.7f, RingShade), new Ring(0.07f, 0f, RingShade),
            }, 8);
            return b.ToMesh("cradle");
        }

        static void GoldRing(BoardGeometry.MeshBuffer b, float radius, float height)
        {
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(height - 0.025f, radius, RingShade), new Ring(height + 0.025f, radius, RingGold),
                new Ring(height + 0.025f, radius - 0.04f, RingGold), new Ring(height - 0.025f, radius - 0.04f, RingShade), new Ring(height - 0.025f, radius, RingShade),
            }, 12);
        }

        // 탑 꼭대기에 쌓인 눈. 가장자리가 둥글게 흘러내린다.
        static Mesh SnowCap(float radius)
        {
            var b = new BoardGeometry.MeshBuffer();
            // 띠 하나가 두 색표 칸을 이으면 그 사이의 검은 칸까지 섞여 검은 선이 생긴다. 그래서 하늘빛 테와 흰 눈을 따로 돌려 깎는다.
            // Lathe는 층마다 반 면씩 돌리므로, 테의 셋째 층(두 층 = 한 면 돌림)과 눈의 첫 층(0)의 꼭짓점이 꼭 맞는다.
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(-0.02f, radius * 1.02f, SnowShade), new Ring(0.03f, radius, SnowShade), new Ring(0.08f, radius * 0.78f, SnowShade),
            }, 7, 0.5f);
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(0.08f, radius * 0.78f, Snow), new Ring(0.11f, radius * 0.42f, Snow), new Ring(0.12f, 0f, Snow),
            }, 7, 0.5f);
            return b.ToMesh("snow");
        }

        static void Show(GameObject parts, string name, Mesh mesh, string material, Vector3 at) =>
            PrefabBuilder.Show(parts.transform, name, mesh, material, at, Quaternion.identity, Vector3.one);

        // ---- 부품 ----

        /// <summary>모든 타워의 받침. 배치 반지름과 같은 크기이고, 최종 단계는 금테 두른 두 단이다. 윗면 높이를 돌려준다.</summary>
        internal static float Plinth(Transform parent, bool final)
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

        internal static void Flag(GameObject parts, string color, float height, float reach, float angle, float size) =>
            Part(parts, "flag_" + color, Around(reach, angle, height), 90f, Vector3.one * size);

        internal static Vector3 Around(float radius, float angle, float height) => Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, radius) + Vector3.up * height;

        internal static GameObject Part(GameObject parts, string model, Vector3 at, float yaw, Vector3 scale)
        {
            GameObject go = PrefabBuilder.Spawn(model, parts.transform);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            return go;
        }

        internal static Transform Child(Transform parent, string name, Vector3 at)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }
    }
}
