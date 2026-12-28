using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>적, 투사체, 효과 프리팹을 KayKit 모델로 만든다. 타워는 <see cref="TowerPrefabs"/>, 영웅은 <see cref="HeroPrefabs"/>, 훈련소와 병사는 <see cref="BarracksPrefabs"/>가 맡는다.</summary>
    public static class PrefabBuilder
    {
        public const string Dir = "Assets/Prefabs";
        public const string MeshDir = Dir + "/Meshes";

        // 해골 색표에서 쓰는 칸(UV)
        static readonly Vector2 BoneWhite = new Vector2(.05f, .46f);
        static readonly Vector2 EyeYellow = new Vector2(.94f, .06f);
        static readonly Vector2 CrownGold = new Vector2(.3125f, .20f);
        static readonly Vector2 CrownShade = new Vector2(.3125f, .09f);
        static readonly Vector2 GemRed = new Vector2(.9375f, .70f);

        // 방패 전사와 왕은 같은 해골 전사 모델이다. 왕은 이 키의 1.7배다.
        const float WarriorHeight = 0.84f, WarriorModelHeight = 2.30f, KingSize = 1.7f;

        /// <summary>부위마다 남길 삼각형 비율. 화면에서 큰 머리와, 줄이면 끊어지는 팔은 많이 남긴다.</summary>
        static float KeepShare(string part)
        {
            if (part == "Skeleton_Minion_Head") return 1f; // 눈구멍이 살아야 해골로 보인다
            if (part == "Skeleton_Rogue_Head" || part == "Skeleton_Warrior_Head") return 0.28f; // 두건과 투구에 거의 가린다
            if (part == "Crown") return 1f; // 만든 메시라 이미 가볍다
            if (part.Contains("Arm") || part.Contains("Blade") || part.Contains("Head") || part.Contains("Hood")) return 0.55f;
            if (part.Contains("Eyes") || part.Contains("Cape")) return 0.5f;
            return 0.28f;
        }

        [MenuItem("MiniKingdom/Build Prefabs")]
        public static void Build()
        {
            ArtImport.Run();
            _models = null;
            // 걷기 동작은 모두 초당 0.35 이하로 느려서 병사의 속도(1.1)에 맞추면 발이 서너 배로 빨리 구른다. 무거운 달리기가 자연스럽다.
            BuildEnemy(EnemyKind.Minion, "Skeleton_Minion", "Running_B", "1H_Melee_Attack_Chop", 0.78f, 2.17f, model => Hold(model, "Skeleton_Blade", "handslot.r", 0.85f));
            BuildEnemy(EnemyKind.Rogue, "Skeleton_Rogue", "Running_A", "Dualwield_Melee_Attack_Chop", 0.72f, 2.31f, model =>
            {
                Hold(model, "Skeleton_Blade", "handslot.r", 0.62f);
                Hold(model, "Skeleton_Blade", "handslot.l", 0.62f);
            });
            BuildEnemy(EnemyKind.Shield, "Skeleton_Warrior", "Running_B", "1H_Melee_Attack_Chop", WarriorHeight, WarriorModelHeight, model => Hold(model, "Skeleton_Shield_Large_A", "handslot.l", 1f));
            BuildEnemy(EnemyKind.Mage, "Skeleton_Mage", "Running_B", "Spellcast_Shoot", 0.80f, 2.30f, model => Hold(model, "Skeleton_Staff", "handslot.r", 1f));
            // 왕은 느려서 걷기 동작이 1배속 가까이에 맞는다. 투구 대신 금관을 쓴다.
            BuildEnemy(EnemyKind.King, "Skeleton_Warrior", "Walking_B", "1H_Melee_Attack_Chop", WarriorHeight * KingSize, WarriorModelHeight, model =>
            {
                Object.DestroyImmediate(model.GetComponentsInChildren<Renderer>().First(part => part.name == "Skeleton_Warrior_Helmet").gameObject);
                Hold(model, "Skeleton_Axe", "handslot.r", 1f);
                Hold(model, "Skeleton_Shield_Large_B", "handslot.l", 1f);
                Crown(model);
            }, barScale: 2.2f);
            BuildArrow();
            BuildBoulder();
            BuildBolt();
            BuildFirePatch();
            BuildBoneBurst();
            TowerPrefabs.Build();
            HeroPrefabs.Build();
            BarracksPrefabs.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[MK] PrefabBuilder.Build 완료");
        }

        // ---- 만들어진 프리팹 ----

        public static T Load<T>(string name) where T : Component =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{name}.prefab").GetComponent<T>();

        public static EnemyView[] Enemies() =>
            Enum.GetValues(typeof(EnemyKind)).Cast<EnemyKind>().Select(kind => Load<EnemyView>("Enemy_" + kind)).ToArray();

        public static ProjectileView[] Projectiles() => new[] { Load<ProjectileView>("Arrow"), Load<ProjectileView>("Boulder"), Load<ProjectileView>("Bolt") };

        /// <summary>
        /// 모든 타워의 모든 단계. 카드 순서(<see cref="TowerCatalog.Kinds"/>), 단계 순서다.
        /// 훈련소는 아직 카드에 없어도(Task 5에서 붙는다) 지을 수 있으므로 마지막에 함께 넣는다. 카드에 들어가도 한 번만 들어간다.
        /// </summary>
        public static TowerView[] Towers() =>
            (from kind in TowerCatalog.Kinds.Append(TowerKind.Barracks).Distinct() from tier in Enum.GetNames(typeof(Tier)) select Load<TowerView>($"Towers/{kind}_{tier}")).ToArray();

        // ---- 적 ----

        // attackClip은 영웅에게 막히거나 도발당해 영웅을 칠 때의 동작이다.
        static void BuildEnemy(EnemyKind kind, string modelName, string moveClip, string attackClip, float height, float modelHeight, Action<GameObject> equip, float barScale = 1f)
        {
            string modelPath = ModelPath(modelName);
            AnimationClip move = Clip(modelPath, moveClip), idle = Clip(modelPath, "Idle_Combat"), death = Clip(modelPath, "Death_C_Skeletons");
            AnimationClip attack = Clip(modelPath, attackClip);
            float scale = height / modelHeight;

            GameObject model = Spawn(modelName, null);
            float stride = MeasureStride(model, move) * scale;
            Object.DestroyImmediate(model); // 동작을 재느라 자세가 바뀌었으므로 새로 만든다
            model = Spawn(modelName, null);
            equip(model);
            var recolored = new List<Mesh>();
            foreach (Renderer eyes in model.GetComponentsInChildren<Renderer>().Where(r => r.name.EndsWith("_Eyes")))
                recolored.AddRange(MeshBaker.Recolor(eyes.gameObject, _ => EyeYellow)); // 눈도 같은 재질로 그린다

            Mesh mesh = MeshBaker.CombineSkinned($"{MeshDir}/Enemy_{kind}.asset", model, KeepShare, out Transform[] bones);
            MeshBaker.Discard(recolored);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) Object.DestroyImmediate(part.gameObject);
            KeepOnly(model.transform, bones);

            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(model.transform, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones.First(b => b.name == "hips");
            skin.sharedMaterial = ArtImport.LoadMaterial("Skeleton");
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one * 3.2f); // 쓰러질 때까지 벗어나지 않는 크기

            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = Controller(kind, move, idle, death, attack);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var root = new GameObject("Enemy_" + kind);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * scale;
            GameObject ice = IceBlock(root.transform, kind, height);
            Assign(root.AddComponent<EnemyView>(), ("_kind", kind), ("_model", model.transform), ("_animator", animator), ("_renderer", skin),
                ("_material", skin.sharedMaterial), ("_flashMaterial", ArtImport.LoadMaterial("EnemyFlash")), ("_arcaneFlashMaterial", ArtImport.LoadMaterial("EnemyFlashArcane")),
                ("_chillMaterial", ArtImport.LoadMaterial("EnemyChill")), ("_ice", ice),
                ("_strideSpeed", stride), ("_height", height), ("_barScale", barScale), ("_deathClipSeconds", death.length),
                ("_attackSeconds", attack.length));
            SavePrefab(root);
            Debug.Log($"[MK] Enemy_{kind}: 꼭짓점 {mesh.vertexCount}, 삼각형 {mesh.triangles.Length / 3}, 뼈 {bones.Length}, 1배속 걸음 {stride:0.00}/초");
        }

        // 얼린 적을 감싸는 뭉툭한 얼음 기둥 몇 개. 서리 탑의 수정과 같은 색칸을 쓴다. 처음에는 꺼 둔다.
        static GameObject IceBlock(Transform root, EnemyKind kind, float height)
        {
            float k = height / 0.78f;
            var shards = new List<TowerPrefabs.Shard> { new TowerPrefabs.Shard(Vector3.zero, 0f, 0f, 1.05f * height, 0.30f * k, blunt: true) };
            for (int i = 0; i < 5; i++)
            {
                float yaw = i * 72f + 20f;
                Vector3 at = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (0.20f * k);
                shards.Add(new TowerPrefabs.Shard(at, 16f + 6f * (i % 2), yaw, (0.55f + 0.12f * (i % 3)) * height, 0.16f * k, blunt: i % 2 == 0));
            }
            Mesh mesh = TowerPrefabs.Crystals(shards.ToArray(), TowerPrefabs.IceDeep, TowerPrefabs.IceLight).Save($"enemy_ice_{kind}");
            GameObject ice = Show(root, "Ice", mesh, "IceBlock", Vector3.zero, Quaternion.identity, Vector3.one);
            ice.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            ice.SetActive(false);
            return ice;
        }

        /// <summary>발이 땅에 닿아 있는 동안 뒤로 밀리는 속도. 걷기 속도를 여기에 맞추면 발이 미끄러지지 않는다.</summary>
        internal static float MeasureStride(GameObject model, AnimationClip clip)
        {
            Transform[] toes = model.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("toes.")).ToArray();
            const int samples = 60;
            var at = new Vector3[toes.Length, samples + 1];
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int s = 0; s <= samples; s++)
            {
                clip.SampleAnimation(model, clip.length * s / samples);
                for (int f = 0; f < toes.Length; f++)
                {
                    at[f, s] = model.transform.InverseTransformPoint(toes[f].position);
                    lowest = Mathf.Min(lowest, at[f, s].y);
                    highest = Mathf.Max(highest, at[f, s].y);
                }
            }
            var speeds = new List<float>();
            for (int f = 0; f < toes.Length; f++)
            for (int s = 0; s < samples; s++)
            {
                if (Mathf.Max(at[f, s].y, at[f, s + 1].y) > Mathf.Lerp(lowest, highest, 0.2f)) continue;
                float back = (at[f, s].z - at[f, s + 1].z) / (clip.length / samples);
                if (back > 0f) speeds.Add(back);
            }
            if (speeds.Count == 0) throw new InvalidOperationException("[MK] 발이 땅에 닿는 구간을 찾지 못했다: " + clip.name);
            speeds.Sort();
            return speeds[speeds.Count / 2];
        }

        static void Hold(GameObject model, string item, string slot, float size)
        {
            Transform hand = model.GetComponentsInChildren<Transform>().First(t => t.name == slot);
            GameObject held = Spawn(item, hand);
            held.transform.localScale *= size;
        }

        /// <summary>왕의 금관. 머리뼈에 붙여 피부 메시에 함께 굽는다. 테 위로 뾰족한 날 다섯 개와 앞의 붉은 보석.</summary>
        static void Crown(GameObject model)
        {
            Transform head = model.GetComponentsInChildren<Transform>().First(t => t.name == "head");
            var b = new BoardGeometry.MeshBuffer();
            const int points = 5;
            const float r = 0.36f, band = 0.16f;
            BoardGeometry.Lathe(b, new[]
            {
                new BoardGeometry.Ring(0f, r, CrownShade), new BoardGeometry.Ring(0.03f, r + 0.03f, CrownGold),
                new BoardGeometry.Ring(band, r + 0.02f, CrownGold), new BoardGeometry.Ring(band, r - 0.03f, CrownShade), new BoardGeometry.Ring(0f, r - 0.04f, CrownShade),
            }, points * 2);
            for (int i = 0; i < points; i++)
            {
                // 테의 바깥 면에 붙은 세모 날. 앞뒤 두 면이라 어느 쪽에서도 보인다.
                float a0 = (i - 0.5f) * 2f * Mathf.PI / points, a1 = (i + 0.5f) * 2f * Mathf.PI / points, mid = i * 2f * Mathf.PI / points;
                Vector3 Rim(float angle, float y, float radius) => new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                Vector3 left = Rim(a0 + 0.12f, band, r + 0.02f), right = Rim(a1 - 0.12f, band, r + 0.02f), tip = Rim(mid, band + 0.22f, r + 0.05f);
                Vector3 inLeft = Rim(a0 + 0.12f, band, r - 0.03f), inRight = Rim(a1 - 0.12f, band, r - 0.03f), inTip = Rim(mid, band + 0.22f, r);
                b.Triangle(left, tip, right, CrownGold);
                b.Triangle(inRight, inTip, inLeft, CrownShade);
                b.Quad(left, inLeft, inTip, tip, CrownGold, CrownGold, CrownGold, CrownGold);
                b.Quad(right, tip, inTip, inRight, CrownShade, CrownShade, CrownShade, CrownShade);
                b.Outward(GemRed, Rim(mid, band + 0.21f, r + 0.07f), Rim(mid - 0.05f, band + 0.17f, r + 0.07f), Rim(mid, band + 0.13f, r + 0.07f), Rim(mid + 0.05f, band + 0.17f, r + 0.07f));
            }
            // 머리뼈 기준 위치는 모델에 따라 다르므로 머리 꼭대기에 맞춘다.
            Renderer skull = model.GetComponentsInChildren<Renderer>().First(part => part.name.EndsWith("_Head"));
            GameObject crown = Show(head, "Crown", b.ToMesh("crown"), "Skeleton", Vector3.zero, Quaternion.identity, Vector3.one);
            crown.transform.position = new Vector3(head.position.x, skull.bounds.max.y - 0.22f, head.position.z);
            crown.transform.rotation = model.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
            crown.transform.localScale = Vector3.one * (skull.bounds.size.x / (2f * r) * 0.62f) / head.lossyScale.x;
        }

        // 피부가 쓰는 뼈와 그 윗뼈만 남긴다. 조종용 뼈까지 움직이지 않게 해 계산을 줄인다.
        internal static void KeepOnly(Transform model, Transform[] bones)
        {
            var keep = new HashSet<Transform>();
            foreach (Transform bone in bones)
                for (Transform t = bone; t != null; t = t.parent) keep.Add(t);
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
                if (t != null && !keep.Contains(t)) Object.DestroyImmediate(t.gameObject);
        }

        static RuntimeAnimatorController Controller(EnemyKind kind, AnimationClip move, AnimationClip idle, AnimationClip death, AnimationClip attack)
        {
            Directory.CreateDirectory(Dir);
            string path = $"{Dir}/Enemy_{kind}.controller";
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
            machine.defaultState = State("Move", move);
            State("Idle", idle);
            State("Death", death);
            State("Attack", attack);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        internal static AnimationClip Clip(string modelPath, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().First(c => c.name == name);

        // ---- 투사체 ----

        static void BuildArrow()
        {
            var parts = new GameObject("parts");
            GameObject arrow = Spawn("arrow", parts.transform);
            // 나무 탑과 모래 길 위에서도 보이게 화살대는 밝은 크림색, 깃은 빨강으로 바꾼다.
            List<Mesh> recolored = MeshBaker.Recolor(arrow, uv => uv.x < .25f && uv.y > .25f && uv.y < .75f ? new Vector2(.56f, .17f) : uv.x < .5f && uv.y > .75f ? uv : new Vector2(.05f, .47f));
            arrow.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f) * arrow.transform.localRotation; // 화살촉이 +z
            arrow.transform.localScale = Vector3.Scale(arrow.transform.localScale, new Vector3(1.9f, 0.95f, 1.9f));

            var root = new GameObject("Arrow");
            GameObject model = Bake(root.transform, "Model", parts, "Arrow");
            MeshBaker.Discard(recolored);
            Assign(root.AddComponent<ProjectileView>(), ("_style", AttackStyle.Arrow), ("_model", model.transform), ("_tail", Tail(root.transform, "FxTail")));
            SavePrefab(root);
        }

        // 뒤로 길이 1인 꼬리. 어느 쪽에서 보아도 보이게 두 면을 엇갈린다.
        static Transform Tail(Transform arrow, string material, float half = 0.065f)
        {
            var b = new BoardGeometry.MeshBuffer();
            foreach (Vector3 side in new[] { Vector3.right * half, Vector3.up * half })
            {
                b.Quad(-side, side, side + Vector3.back, Vector3.back - side, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                b.Quad(Vector3.back - side, side + Vector3.back, side, -side, Vector2.right, Vector2.one, Vector2.up, Vector2.zero);
            }
            GameObject tail = Show(arrow, "Tail", b.Save(material == "FxTail" ? "arrow_tail" : "bolt_tail"), material, Vector3.zero, Quaternion.identity, Vector3.one);
            tail.GetComponent<MeshRenderer>().receiveShadows = false;
            return tail.transform;
        }

        static void BuildBoulder()
        {
            var parts = new GameObject("parts");
            Spawn("projectile_catapult", parts.transform);
            var root = new GameObject("Boulder");
            GameObject model = Bake(root.transform, "Model", parts, "Boulder");
            model.transform.localScale = Vector3.one * 1.55f;

            // 불꽃은 나는 방향의 뒤로 눕는다.
            var flames = new GameObject("Flames");
            flames.transform.SetParent(root.transform, false);
            for (int i = 0; i < 3; i++)
                Show(flames.transform, "Flame", GeneratedMesh("flame"), "Flame", Vector3.zero, Quaternion.Euler(-90f + (i - 1) * 22f, i * 40f, 0f), new Vector3(1.0f, i == 1 ? 0.85f : 0.62f, 1.0f));
            Assign(root.AddComponent<ProjectileView>(), ("_style", AttackStyle.Boulder), ("_model", model.transform), ("_flames", flames));
            SavePrefab(root);
        }

        // 마법 탑의 번개: 빛나는 보라 수정 두 개가 맞붙은 마름모. 짧고 굵은 빛 꼬리가 따른다. 앞이 +z.
        static void BuildBolt()
        {
            var shards = new[]
            {
                new TowerPrefabs.Shard(Vector3.zero, 90f, 0f, 0.30f, 0.09f), new TowerPrefabs.Shard(Vector3.zero, 90f, 180f, 0.16f, 0.09f),
            };
            Mesh mesh = TowerPrefabs.Crystals(shards, TowerPrefabs.VioletDeep, TowerPrefabs.VioletLight).Save("bolt");
            var root = new GameObject("Bolt");
            GameObject model = Show(root.transform, "Model", mesh, "BoltGlow", Vector3.zero, Quaternion.identity, Vector3.one);
            model.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Assign(root.AddComponent<ProjectileView>(), ("_style", AttackStyle.Bolt), ("_model", model.transform), ("_tail", Tail(root.transform, "FxBoltTail", 0.11f)));
            SavePrefab(root);
        }

        // ---- 효과 ----

        static void BuildFirePatch()
        {
            var root = new GameObject("FirePatch");
            var ground = new BoardGeometry.MeshBuffer();
            ground.Quad(new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1),
                Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            Show(root.transform, "Scorch", ground.Save("ground_quad"), "Scorch", Vector3.up * 0.03f, Quaternion.identity, Vector3.one);

            Mesh flame = GeneratedMesh("flame");
            var groups = new Transform[2];
            for (int g = 0; g < groups.Length; g++)
            {
                var parts = new GameObject("parts");
                for (int i = g; i < 11; i += groups.Length)
                {
                    float angle = i * 137.5f * Mathf.Deg2Rad, reach = 0.78f * Mathf.Sqrt((i + 0.3f) / 11f);
                    float tall = Mathf.Lerp(0.72f, 0.46f, reach) * (1f + 0.22f * EnemyView.Spread(i, 3));
                    Show(parts.transform, "Flame", flame, "Flame", new Vector3(Mathf.Cos(angle) * reach, 0.02f, Mathf.Sin(angle) * reach),
                        Quaternion.Euler(0f, i * 77f, 0f), new Vector3(tall * 0.62f, tall, tall * 0.62f));
                }
                groups[g] = Bake(root.transform, "Flames " + g, parts, "FirePatch_" + g).transform;
            }
            Assign(root.AddComponent<FireView>(), ("_flames", groups));
            SavePrefab(root);
        }

        static void BuildBoneBurst()
        {
            var root = new GameObject("BoneBurst");
            Mesh bone = BoardGeometry.Bone("bone", BoneWhite);
            var pieces = new List<Transform>();
            void Piece(string name, Mesh mesh, float size) =>
                pieces.Add(Show(root.transform, name, mesh, "Skeleton", Vector3.zero, Quaternion.identity, Vector3.one * size).transform);
            Piece("Skull", GeneratedMesh("skull"), 0.30f);
            foreach (float size in new[] { 0.30f, 0.26f, 0.26f, 0.22f, 0.20f }) Piece("Bone", bone, size);

            GameObject rogue = Spawn("Skeleton_Rogue", null);
            foreach (Renderer part in rogue.GetComponentsInChildren<Renderer>())
                if (part.name != "Skeleton_Rogue_Hood") Object.DestroyImmediate(part);
            var parts = new GameObject("parts");
            rogue.transform.SetParent(parts.transform, false);
            rogue.transform.localPosition = new Vector3(0f, -1.7f, 0f);
            GameObject hood = Bake(root.transform, "Hood", parts, "RogueHood", 260);
            hood.transform.localScale = Vector3.one * 0.30f;
            pieces.Add(hood.transform);

            Assign(root.AddComponent<BoneBurst>(), ("_pieces", pieces.ToArray()), ("_roguePiece", hood));
            SavePrefab(root);
        }

        // ---- 공용 도구 ----

        static Dictionary<string, string> _models;

        internal static string ModelPath(string name)
        {
            if (_models == null) _models = ArtImport.ModelPaths(ArtImport.KayKitDir).ToDictionary(Path.GetFileNameWithoutExtension, p => p);
            return _models[name];
        }

        /// <summary>모델의 복사본을 만든다. 원본 파일의 회전과 크기는 그대로 둔다.</summary>
        internal static GameObject Spawn(string model, Transform parent)
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(model)), parent, false);
            go.name = model;
            return go;
        }

        internal static Mesh GeneratedMesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedTextures.Dir}/{name}.asset");

        internal static GameObject Show(Transform parent, string name, Mesh mesh, string material, Vector3 at, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial(material);
            bool glows = material == "Flame" || material == "Scorch" || material.StartsWith("Fx", StringComparison.Ordinal);
            renderer.shadowCastingMode = glows ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return go;
        }

        /// <summary>parts 아래의 모델을 메시 하나로 합쳐 parent에 붙이고 parts는 지운다.</summary>
        internal static GameObject Bake(Transform parent, string name, GameObject parts, string meshName, int maxTriangles = int.MaxValue)
        {
            Mesh mesh = MeshBaker.Combine($"{MeshDir}/{meshName}.asset", parts, out Material[] materials, maxTriangles);
            Object.DestroyImmediate(parts);
            GameObject go = Show(parent, name, mesh, materials[0].name, Vector3.zero, Quaternion.identity, Vector3.one);
            go.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        internal static void SavePrefab(GameObject root, string folder = Dir)
        {
            Directory.CreateDirectory(folder);
            PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{root.name}.prefab", out bool saved);
            if (!saved) Debug.LogError("[MK] 프리팹을 저장하지 못했다: " + root.name);
            Object.DestroyImmediate(root);
        }

        /// <summary>직렬화되는 비공개 필드를 채운다. 이름이 틀리면 바로 알 수 있게 예외를 낸다.</summary>
        internal static void Assign(Object component, params (string field, object value)[] values)
        {
            var so = new SerializedObject(component);
            foreach ((string field, object value) in values)
            {
                SerializedProperty property = so.FindProperty(field);
                if (property == null) throw new ArgumentException($"[MK] {component.GetType().Name}에 {field} 필드가 없다.");
                if (value is Array items)
                {
                    property.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)items.GetValue(i);
                }
                else if (value is Object reference) property.objectReferenceValue = reference;
                else if (value is bool flag) property.boolValue = flag;
                else if (value is float number) property.floatValue = number;
                else if (value is Color color) property.colorValue = color;
                else if (value is Enum choice) property.enumValueIndex = Convert.ToInt32(choice);
                else throw new ArgumentException($"[MK] {field}: 다룰 수 없는 값이다.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
