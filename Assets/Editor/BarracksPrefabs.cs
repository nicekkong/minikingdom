using System;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Ring = MiniKingdom.EditorTools.BoardGeometry.Ring;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// 훈련소 건물 여섯 단계(Towers/Barracks_*)와 병사 여섯 단계(Soldier_*)의 프리팹.
    /// 건물은 KayKit Medieval 조각(탑 받침, 성문 벽, 깃발, 소품)을 맞춰 굽는다. 병사는 영웅과 같은 Knight.fbx를 작게 줄여
    /// 단계마다 색표와 무장(칼, 방패, 직접 만든 창)을 바꾼다. 금빛 고리는 없다.
    /// </summary>
    static class BarracksPrefabs
    {
        const string Folder = PrefabBuilder.Dir + "/Towers";
        const string Model = "Knight";
        // 칼과 창 병사는 영웅 기사에서 이미 가져온 동작(HeroPrefabs.ClipsOf)을 쓰고, 방패병 갈래의 치기만 아래의 RogueHooded 동작이다.
        // 둘 다 프로젝트에 이미 있는 모델이라 새로 가져오는 파일은 없다.
        const string IdleClip = "Idle", RunClip = "Running_A", AttackClip = "1H_Melee_Attack_Chop", DeathClip = "Death_A";
        // 방패병 갈래는 칼 없이 방패를 내밀어 친다. 같은 KayKit 뼈대(Rig_Medium)의 두건 궁수 모델에 이미 들어 있는 동작이다(궁수 탑도 이 모델의 동작을 쓴다).
        const string ShieldBashModel = "RogueHooded", ShieldBashClip = "Block_Attack";
        /// <summary>병사 손에 드는 따로 받은 무기 모델. 기사 색표(knight_texture)를 쓴다.</summary>
        internal const string SwordModel = "sword_1handed", ShieldModel = "shield_badge";
        // Knight.fbx 안에 든 무기와 방패. 영웅과 헷갈리지 않게 모두 빼고 따로 받은 모델을 쥔다.
        static readonly string[] BuiltInArms = { "1H_Sword", "1H_Sword_Offhand", "2H_Sword", "Badge_Shield", "Rectangle_Shield", "Round_Shield", "Spike_Shield" };

        // 기사 색표의 칸(8열 4줄). 창 자루는 모래 길과 풀밭 위에서 보이는 짙은 밤색 나무, 창날은 강철이다.
        static readonly Vector2 PaletteWood = new Vector2(.80f, .84f);
        static readonly Vector2 PaletteWoodDark = new Vector2(.80f, .78f);
        static readonly Vector2 PaletteSteel = new Vector2(.42f, .93f);
        static readonly Vector2 PaletteSteelDark = new Vector2(.42f, .80f);
        static readonly Vector2 PaletteGold = new Vector2(.55f, .68f);

        // ---- 색표 ----

        // 기사 색표의 붉은 칸(망토, 깃털, 옷)인지. 갈색 가죽은 채도가 낮아 건드리지 않는다.
        static bool IsRed(float h, float s) => (h < 0.02f || h > 0.85f) && s > 0.55f;

        static bool IsSteel(float s, float v) => s < 0.18f && v > 0.3f && v < 0.97f;

        // 기사는 거의 갑옷이라 옷 색만 바꾸면 회색으로 보인다. 그래서 갑옷도 갈래의 색으로 물들인다.

        // 신병(기본, 강화): 풀빛 갑옷과 짙은 풀빛 옷.
        static Color Recruit(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (IsSteel(s, v)) return Color.HSVToRGB(0.29f, 0.40f, v * 0.92f);
            return IsRed(h, s) ? Color.HSVToRGB(0.31f, s * 0.8f, v * 0.7f) : c;
        }

        // 방패병: 붉게 물든 판금, 붉은 옷. 1배 화면에서 창병의 구릿빛과 갈리도록 밝고 진한 빨강이다.
        static Color Guard(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return IsSteel(s, v) ? Color.HSVToRGB(0.995f, 0.72f, Mathf.Min(1f, v * 1.0f)) : c;
        }

        // 왕실 근위대: 짙은 붉은 옷과 밝은 금빛 갑옷. 장창 부대의 갈색보다 노랗고 밝다.
        static Color Royal(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (IsSteel(s, v)) return Color.HSVToRGB(0.135f, 0.72f, Mathf.Min(1f, v * 1.25f));
            if (IsRed(h, s)) return Color.HSVToRGB(0.98f, Mathf.Min(1f, s * 1.1f), v * 0.8f);
            return c;
        }

        // 창병: 구릿빛 갑옷과 호박빛 옷. 근위대의 밝은 금빛보다 붉고 어둡다.
        static Color Spear(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (IsSteel(s, v)) return Color.HSVToRGB(0.075f, 0.55f, v * 0.85f);
            return IsRed(h, s) ? Color.HSVToRGB(0.11f, Mathf.Min(1f, s * 1.05f), Mathf.Min(1f, v * 1.05f)) : c;
        }

        /// <summary>병사 재질 이름과 기사 색표를 바꾸는 식. ArtImport가 색표 사본과 재질을 만든다.</summary>
        internal static readonly (string material, Func<Color, Color> change)[] Palettes =
        {
            ("Soldier_Recruit", Recruit), ("Soldier_Guard", Guard), ("Soldier_Royal", Royal), ("Soldier_Spear", Spear),
        };

        // ---- 병사 ----

        sealed class Look
        {
            public Tier Tier;
            public string Material;
            public bool Helmet, Cape, Sword;
            public float Shield;   // 방패 크기 배율. 0이면 들지 않는다
            public float Spear;    // 쥔 곳에서 창끝까지(모델 단위). 0이면 들지 않는다
            public float Height;   // 서 있는 키(월드). 영웅 기사는 1.12, 해골 병사는 0.78이다
            public bool ShieldBash; // 칼 대신 방패로 친다(방패병 갈래)
            public Color Color;    // 주색. 효과가 쓴다
        }

        // 키는 v0.4 첫 모습보다 15% 작다(의뢰인 요청, 2026-12-28). 영웅 기사(1.12)와 해골 병사(0.78)보다 작다.
        static readonly Look[] Looks =
        {
            // 신병: 칼 한 자루뿐이다. 풀빛 갑옷.
            new Look { Tier = Tier.Base, Material = "Soldier_Recruit", Helmet = true, Sword = true, Height = 0.65f, Color = new Color(.45f, .80f, .38f) },
            // 강화: 투구와 작은 방패를 더한다.
            new Look { Tier = Tier.Reinforced, Material = "Soldier_Recruit", Helmet = true, Sword = true, Shield = 1.0f, Height = 0.66f, Color = new Color(.45f, .80f, .38f) },
            // 방패병: 붉은 판금, 몸을 가리는 큰 방패 하나. 칼 없이 방패로 막고 방패로 친다.
            new Look { Tier = Tier.BranchA, Material = "Soldier_Guard", Helmet = true, Shield = 1.55f, ShieldBash = true, Height = 0.68f, Color = new Color(.86f, .22f, .22f) },
            // 창병: 구릿빛 갑옷, 키보다 긴 창.
            new Look { Tier = Tier.BranchB, Material = "Soldier_Spear", Helmet = true, Spear = 2.5f, Height = 0.66f, Color = new Color(.85f, .52f, .25f) },
            // 왕실 근위대: 금빛 갑옷과 망토, 가장 큰 방패. 방패병처럼 방패로 친다.
            new Look { Tier = Tier.FinalA, Material = "Soldier_Royal", Helmet = true, Cape = true, Shield = 1.75f, ShieldBash = true, Height = 0.70f, Color = new Color(1f, .78f, .28f) },
            // 장창 부대: 망토와 더 긴 창.
            new Look { Tier = Tier.FinalB, Material = "Soldier_Spear", Helmet = true, Cape = true, Spear = 2.9f, Height = 0.68f, Color = new Color(.85f, .52f, .25f) },
        };

        static Look LookOf(Tier tier) => Looks.First(l => l.Tier == tier);

        /// <summary>Tier 순서의 병사 프리팹.</summary>
        public static SoldierView[] Soldiers() =>
            Enum.GetValues(typeof(Tier)).Cast<Tier>().Select(tier => PrefabBuilder.Load<SoldierView>("Soldier_" + tier)).ToArray();

        public static void Build()
        {
            foreach (Tier tier in Enum.GetValues(typeof(Tier))) BuildSoldier(LookOf(tier));
            foreach (Tier tier in Enum.GetValues(typeof(Tier))) BuildBarracks(tier);
        }

        // 부위마다 남길 삼각형 비율. 화면에서 작으므로 몸통과 다리는 많이 줄이고, 줄이면 끊어지는 팔은 더 남긴다.
        static float KeepShare(string part)
        {
            if (part.Contains("Arm")) return 0.6f;
            if (part == "Knight_Head" || part == "Knight_Helmet") return 0.5f;
            if (part == "Knight_Body" || part.Contains("Leg")) return 0.45f;
            return 1f; // 망토와 무기는 이미 가볍다
        }

        static void BuildSoldier(Look look)
        {
            string modelPath = PrefabBuilder.ModelPath(Model);
            AnimationClip idle = PrefabBuilder.Clip(modelPath, IdleClip), move = PrefabBuilder.Clip(modelPath, RunClip);
            AnimationClip attack = look.ShieldBash ? PrefabBuilder.Clip(PrefabBuilder.ModelPath(ShieldBashModel), ShieldBashClip) : PrefabBuilder.Clip(modelPath, AttackClip);
            AnimationClip death = PrefabBuilder.Clip(modelPath, DeathClip);

            // 키는 무기 없이 잰다(창끝이 키가 되지 않게).
            GameObject model = Spawn(look, armed: false);
            idle.SampleAnimation(model, 0f);
            float scale = look.Height / HeroPrefabs.ModelHeight(model);
            float stride = PrefabBuilder.MeasureStride(model, move) * scale;
            Object.DestroyImmediate(model); // 동작을 재느라 자세가 바뀌었으므로 새로 만든다
            model = Spawn(look, armed: true);

            Mesh mesh = MeshBaker.CombineSkinned($"{PrefabBuilder.MeshDir}/Soldier_{look.Tier}.asset", model, KeepShare, out Transform[] bones);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) Object.DestroyImmediate(part.gameObject);
            PrefabBuilder.KeepOnly(model.transform, bones);

            Material material = ArtImport.LoadMaterial(look.Material);
            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(model.transform, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones.First(b => b.name == "hips");
            skin.sharedMaterial = material;
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(new Vector3(0f, 0.8f, 0f), Vector3.one * 5.2f); // 쓰러지고 긴 창을 휘둘러도 벗어나지 않는 크기(모델 단위)

            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = Controller(look.ShieldBash ? "Soldier_Shield" : "Soldier", idle, move, attack, death);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var root = new GameObject("Soldier_" + look.Tier);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * scale;
            PrefabBuilder.Assign(root.AddComponent<SoldierView>(), ("_tier", look.Tier), ("_model", model.transform), ("_animator", animator), ("_renderer", skin),
                ("_material", material), ("_flashMaterial", ArtImport.LoadMaterial("EnemyFlash")), ("_color", look.Color),
                ("_strideSpeed", stride), ("_height", look.Height), ("_tapRadius", 0.32f), ("_attackSeconds", attack.length));
            PrefabBuilder.SavePrefab(root);
            Debug.Log($"[MK] Soldier_{look.Tier}: 꼭짓점 {mesh.vertexCount}, 삼각형 {mesh.triangles.Length / 3}, 뼈 {bones.Length}, 크기 {scale:0.000}, 1배속 걸음 {stride:0.00}/초");
        }

        // 기사 모델에서 쓰지 않는 무기, 방패, 투구, 망토를 빼고 이 단계의 무장을 손에 쥐인다.
        static GameObject Spawn(Look look, bool armed)
        {
            GameObject model = PrefabBuilder.Spawn(Model, null);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                bool drop = BuiltInArms.Contains(part.name) || part.name == "Knight_Helmet" && !look.Helmet || part.name == "Knight_Cape" && !look.Cape;
                if (drop) Object.DestroyImmediate(part.gameObject);
            }
            if (!armed) return model;
            Transform right = Slot(model, "handslot.r"), left = Slot(model, "handslot.l");
            // 따로 받은 모델은 Knight.fbx 안의 같은 무기와 같은 자리(손잡이가 원점)에 맞춰져 있다.
            if (look.Sword) Hold(right, SwordModel, new Vector3(0f, 0.03f, 0f), 1f);
            if (look.Shield > 0f) Hold(left, ShieldModel, new Vector3(0f, 0.02f, 0.16f), look.Shield);
            // 손의 +y(칼날 쪽)는 서 있을 때 앞을 곧게, 칠 때 머리 위에서 앞으로 내려온다. +x는 서 있을 때 위를 본다.
            // 창은 칼 쪽에서 위로 35도 들어 쥐어, 서 있을 때 앞 위를 겨누는 창이 어느 쪽에서 보아도 몸 밖으로 나온다.
            if (look.Spear > 0f)
                PrefabBuilder.Show(right, "Spear", SpearMesh(look.Spear, look.Tier == Tier.FinalB), Model, new Vector3(0f, 0.03f, 0f), Quaternion.Euler(0f, 0f, -35f), Vector3.one);
            return model;
        }

        static Transform Slot(GameObject model, string name) => model.GetComponentsInChildren<Transform>().First(t => t.name == name);

        static void Hold(Transform slot, string item, Vector3 at, float size)
        {
            GameObject held = PrefabBuilder.Spawn(item, slot);
            held.transform.localPosition = at;
            held.transform.localScale *= size;
        }

        /// <summary>
        /// 나무 자루에 강철 날을 단 창. 손잡이가 원점이고 창끝이 +y로 length만큼 간다(칼과 같은 방향). 뒤로 조금 남는다.
        /// 휴대폰 1배 화면에서도 보이게 자루를 굵게 한다. long이면 금빛 테와 큰 날이다.
        /// </summary>
        static Mesh SpearMesh(float length, bool grand)
        {
            var b = new BoardGeometry.MeshBuffer();
            float butt = -0.7f, collar = length - 0.08f, blade = grand ? 0.66f : 0.55f, wide = grand ? 0.22f : 0.19f;
            const float shaft = 0.11f;
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(butt, 0f, PaletteWoodDark), new Ring(butt, shaft, PaletteWoodDark), new Ring(butt + 0.1f, shaft, PaletteWood), new Ring(collar, shaft, PaletteWood),
            }, 6);
            Vector2 band = grand ? PaletteGold : PaletteSteelDark;
            BoardGeometry.Lathe(b, new[]
            {
                new Ring(collar, shaft * 1.35f, band), new Ring(collar + 0.12f, shaft * 1.35f, band),
                new Ring(collar + 0.12f, wide, PaletteSteelDark), new Ring(collar + 0.12f + blade * 0.3f, wide, PaletteSteel), new Ring(collar + 0.12f + blade, 0f, PaletteSteel),
            }, 4); // 네 모 날이라 납작하지 않고 어느 쪽에서도 보인다
            return b.ToMesh(grand ? "long_spear" : "spear");
        }

        // 치는 동작이 갈래마다 다르므로 칼 병사와 방패 병사는 컨트롤러를 따로 쓴다.
        static RuntimeAnimatorController Controller(string name, AnimationClip idle, AnimationClip move, AnimationClip attack, AnimationClip death)
        {
            Directory.CreateDirectory(PrefabBuilder.Dir);
            string path = $"{PrefabBuilder.Dir}/{name}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState State(string name, AnimationClip clip)
            {
                AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
                if (state == null) state = machine.AddState(name);
                state.motion = clip;
                return state;
            }
            machine.defaultState = State("Idle", idle);
            State("Move", move);
            State("Attack", attack);
            State("Death", death);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---- 건물 ----

        /// <summary>
        /// 둥근 받침 위 뒤쪽에 낮은 탑, 앞(화면 쪽, -z)에 병사가 드나드는 성문 벽. 깃발과 소품의 색이 병사 옷과 같다.
        /// 방패병 갈래는 성문에 방패를 걸고, 창병 갈래는 창을 기대어 둔다.
        /// </summary>
        static void BuildBarracks(Tier tier)
        {
            bool final = tier == Tier.FinalA || tier == Tier.FinalB;
            bool guard = tier == Tier.BranchA || tier == Tier.FinalA;
            bool spear = tier == Tier.BranchB || tier == Tier.FinalB;
            string color = guard ? "red" : spear ? "yellow" : "green";
            float tall = tier == Tier.Base ? 0.40f : tier == Tier.Reinforced ? 0.50f : final ? 0.62f : 0.56f;
            var parts = new GameObject("parts");
            float floor = TowerPrefabs.Plinth(parts.transform, final);
            TowerPrefabs.Part(parts, "building_tower_base_" + color, new Vector3(0f, 0f, 0.16f), 180f, new Vector3(0.70f, tall, 0.70f));
            float deck = TowerPrefabs.DeckHeight * tall;
            float gate = tier == Tier.Base ? 0.40f : 0.44f;
            TowerPrefabs.Part(parts, "wall_straight_gate", new Vector3(0f, floor, -0.20f), 0f, Vector3.one * gate);

            string flag = final ? "yellow" : color;
            TowerPrefabs.Part(parts, "flag_" + flag, new Vector3(0f, deck, 0.16f), 90f, Vector3.one * (tier == Tier.Base ? 1.4f : final ? 2.1f : 1.8f));
            if (tier != Tier.Base) TowerPrefabs.Part(parts, "flag_" + flag, new Vector3(-0.40f, floor + gate * 1.30f, -0.22f), 90f, Vector3.one * 1.2f);
            if (final) TowerPrefabs.Part(parts, "flag_" + color, new Vector3(0.40f, floor + gate * 1.30f, -0.22f), 90f, Vector3.one * 1.2f);
            switch (tier)
            {
                case Tier.Base:
                    TowerPrefabs.Part(parts, "crate_A_big", new Vector3(0.38f, floor, 0.26f), 20f, Vector3.one * 0.6f);
                    break;
                case Tier.Reinforced:
                    TowerPrefabs.Part(parts, "crate_A_big", new Vector3(0.38f, floor, 0.26f), 20f, Vector3.one * 0.6f);
                    TowerPrefabs.Part(parts, "barrel", new Vector3(-0.38f, floor, 0.26f), 0f, Vector3.one * 0.9f);
                    break;
                case Tier.BranchA:
                case Tier.FinalA:
                    TowerPrefabs.Part(parts, "barrel", new Vector3(-0.38f, floor, 0.26f), 0f, Vector3.one * 0.9f);
                    if (final) TowerPrefabs.Part(parts, "barrel", new Vector3(0.38f, floor, 0.26f), 0f, Vector3.one * 0.9f);
                    break;
                default:
                    TowerPrefabs.Part(parts, "resource_lumber", new Vector3(0f, floor, 0.40f), 0f, Vector3.one * 0.6f);
                    break;
            }

            // 갈래의 무장을 성문 앞에 걸어 두어 멀리서도 갈래가 보인다. 무장은 병사 색표를 쓴다.
            string arms = LookOf(tier).Material;
            if (guard)
                for (int i = 0; i < 2; i++)
                {
                    GameObject shield = PrefabBuilder.Spawn(ShieldModel, parts.transform);
                    shield.transform.localPosition = new Vector3(i == 0 ? -0.27f : 0.27f, floor + gate * 0.62f, -0.43f);
                    shield.transform.localScale = Vector3.one * (final ? 0.29f : 0.24f);
                    Recolor(shield, arms);
                }
            if (spear)
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    PrefabBuilder.Show(parts.transform, "Spear", SpearMesh(final ? 2.9f : 2.5f, final), arms,
                        new Vector3(0.30f * side, floor + 0.20f, -0.44f), Quaternion.Euler(-8f, 0f, -14f * side), Vector3.one * 0.26f);
                }

            var root = new GameObject($"Barracks_{tier}");
            PrefabBuilder.Bake(root.transform, "Body", parts, root.name);
            // 도는 것이 없다. 탑 메뉴와 효과가 쓰는 자리만 둔다: 깃발(위), 성문(병사가 나오는 곳).
            Transform banner = TowerPrefabs.Child(root.transform, "Banner", new Vector3(0f, deck + 0.3f, 0.16f));
            Transform door = TowerPrefabs.Child(root.transform, "Gate", new Vector3(0f, floor + 0.2f, -0.45f));
            PrefabBuilder.Assign(root.AddComponent<TowerView>(), ("_kind", TowerKind.Barracks), ("_tier", tier),
                ("_aimers", new[] { banner }), ("_muzzles", new[] { door }));
            PrefabBuilder.SavePrefab(root, Folder);
        }

        static void Recolor(GameObject item, string material)
        {
            foreach (MeshRenderer renderer in item.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = ArtImport.LoadMaterial(material);
        }
    }
}
