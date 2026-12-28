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
    /// <summary>
    /// 영웅 셋(기사, 바바리안, 마법사)과 유성의 프리팹. KayKit Adventurers 모델에서 쓰는 무기만 남겨 피부 메시 하나로 굽는다.
    /// 영웅마다 주색과 실루엣이 달라 휴대폰 1배 화면에서도 누가 누구인지 보인다.
    /// </summary>
    static class HeroPrefabs
    {
        const string RunClip = "Running_A", DeathClip = "Death_A", RiseClip = "Lie_StandUp";
        // 모래 길 위에서 1배 화면으로도 보이도록 크게 세운다. 프리팹 파일의 Grave 크기와 같아야 한다.
        const float GraveScale = 1.7f;

        sealed class Look
        {
            public HeroKind Kind;
            public string Model, Idle, Attack, Special;
            public bool SpecialLoops;
            public string[] Drop;      // 모델에 함께 든 것 중 쓰지 않는 무기와 방패
            public string Weapon;      // 묘비에 기대어 두는 무기
            public float Height;       // 서 있는 키(월드). 해골 병사는 0.78이다
            public Color Color;        // 주색. 발밑 빛과 효과가 쓴다
            public Func<Color, Color> Palette; // 색표의 색을 주색 쪽으로 바꾼다. null이면 받은 그대로
        }

        // 기사: 은빛 갑옷은 파르스름한 강철로, 붉은 망토와 깃은 파랑으로. 해골의 뼈빛과 섞이지 않는다.
        static Color BlueKnight(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.18f && v > 0.3f && v < 0.97f) return Color.HSVToRGB(0.60f, 0.32f, v * 0.96f);
            if ((h < 0.05f || h > 0.90f) && s > 0.45f) return Color.HSVToRGB(0.60f, s, v);
            return c;
        }

        // 바바리안: 파란 옷을 붉은 옷으로. 기사의 파랑과 겹치지 않는다.
        static Color RedBarbarian(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (h > 0.52f && h < 0.68f && s > 0.25f) return Color.HSVToRGB(0.01f, Mathf.Min(1f, s * 1.4f), v);
            return c;
        }

        static readonly Look[] Looks =
        {
            // 방패 기사: 파르스름한 강철 갑옷, 파란 망토. 한 손 검과 방패.
            new Look
            {
                Kind = HeroKind.Knight, Model = "Knight", Idle = "Idle", Attack = "1H_Melee_Attack_Chop", Special = "Cheer",
                Drop = new[] { "1H_Sword_Offhand", "2H_Sword", "Rectangle_Shield", "Round_Shield", "Spike_Shield" }, Weapon = "1H_Sword",
                Height = 1.12f, Color = new Color(.30f, .58f, 1f), Palette = BlueKnight,
            },
            // 바바리안: 붉은 옷, 큰 양손 도끼. 넓고 묵직하다.
            new Look
            {
                Kind = HeroKind.Barbarian, Model = "Barbarian", Idle = "2H_Melee_Idle", Attack = "2H_Melee_Attack_Chop", Special = "2H_Melee_Attack_Spinning",
                SpecialLoops = true, Drop = new[] { "1H_Axe", "1H_Axe_Offhand", "Barbarian_Round_Shield" }, Weapon = "2H_Axe",
                Height = 1.16f, Color = new Color(1f, .42f, .22f), Palette = RedBarbarian,
            },
            // 숲의 마법사: 보라 모자와 옷, 긴 지팡이. 키가 크고 가늘다.
            new Look
            {
                Kind = HeroKind.Mage, Model = "Mage", Idle = "Idle", Attack = "Spellcast_Shoot", Special = "Spellcast_Raise",
                Drop = new[] { "1H_Wand", "Spellbook", "Spellbook_open" }, Weapon = "2H_Staff",
                Height = 1.10f, Color = new Color(.72f, .40f, 1f),
            },
        };

        /// <summary>영웅 모델 파일 이름.</summary>
        internal static readonly string[] Models = Looks.Select(l => l.Model).ToArray();

        /// <summary>이 모델의 색표를 바꾸는 식. 받은 그대로 쓰면 null.</summary>
        internal static Func<Color, Color> PaletteOf(string model) => Looks.First(l => l.Model == model).Palette;

        /// <summary>이 모델에서 가져올 동작과 이어 도는지. 나머지 동작은 가져오지 않는다.</summary>
        internal static (string clip, bool loop)[] ClipsOf(string model)
        {
            Look look = Looks.First(l => l.Model == model);
            return new[]
            {
                (look.Idle, true), (RunClip, true), (look.Attack, false), (look.Special, look.SpecialLoops), (DeathClip, false), (RiseClip, false),
            };
        }

        public static HeroView[] Heroes() => HeroCatalog.Kinds.Select(kind => PrefabBuilder.Load<HeroView>("Hero_" + kind)).ToArray();

        public static void Build()
        {
            foreach (Look look in Looks) BuildHero(look);
            BuildMeteor();
        }

        // ---- 영웅 ----

        static void BuildHero(Look look)
        {
            string modelPath = PrefabBuilder.ModelPath(look.Model);
            AnimationClip idle = PrefabBuilder.Clip(modelPath, look.Idle), move = PrefabBuilder.Clip(modelPath, RunClip);
            AnimationClip attack = PrefabBuilder.Clip(modelPath, look.Attack), special = PrefabBuilder.Clip(modelPath, look.Special);
            AnimationClip death = PrefabBuilder.Clip(modelPath, DeathClip), rise = PrefabBuilder.Clip(modelPath, RiseClip);

            GameObject model = Spawn(look);
            idle.SampleAnimation(model, 0f);
            float scale = look.Height / ModelHeight(model);
            float stride = PrefabBuilder.MeasureStride(model, move) * scale;
            Object.DestroyImmediate(model); // 동작을 재느라 자세가 바뀌었으므로 새로 만든다
            model = Spawn(look);
            Mesh grave = Grave(look, model);

            Mesh mesh = MeshBaker.CombineSkinned($"{PrefabBuilder.MeshDir}/Hero_{look.Kind}.asset", model, _ => 1f, out Transform[] bones);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) Object.DestroyImmediate(part.gameObject);
            PrefabBuilder.KeepOnly(model.transform, bones);

            Material material = ArtImport.LoadMaterial(look.Model);
            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(model.transform, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones.First(b => b.name == "hips");
            skin.sharedMaterial = material;
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(new Vector3(0f, 0.6f, 0f), Vector3.one * 3.6f); // 쓰러지고 도끼를 돌려도 벗어나지 않는 크기

            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = Controller(look.Kind, idle, move, attack, special, death, rise);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var root = new GameObject("Hero_" + look.Kind);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * scale;
            GameObject halo = Halo(root.transform, look);
            GameObject stone = PrefabBuilder.Show(root.transform, "Grave", grave, "Medieval", Vector3.zero, Quaternion.identity, Vector3.one * GraveScale);
            stone.GetComponent<MeshRenderer>().sharedMaterials = new[] { ArtImport.LoadMaterial("Medieval"), material };
            stone.SetActive(false);

            PrefabBuilder.Assign(root.AddComponent<HeroView>(), ("_kind", look.Kind), ("_model", model.transform), ("_animator", animator), ("_renderer", skin),
                ("_material", material), ("_flashMaterial", ArtImport.LoadMaterial("EnemyFlash")), ("_grave", stone.transform), ("_halo", halo),
                ("_color", look.Color), ("_strideSpeed", stride), ("_height", look.Height), ("_tapRadius", 0.45f),
                ("_attackSeconds", attack.length), ("_specialSeconds", special.length), ("_riseSeconds", rise.length));
            PrefabBuilder.SavePrefab(root);
            Debug.Log($"[MK] Hero_{look.Kind}: 꼭짓점 {mesh.vertexCount}, 삼각형 {mesh.triangles.Length / 3}, 뼈 {bones.Length}, 크기 {scale:0.000}, 1배속 걸음 {stride:0.00}/초, " +
                      $"동작 {string.Join(", ", new[] { idle, move, attack, special, death, rise }.Select(c => $"{c.name} {c.length:0.00}"))}");
        }

        static GameObject Spawn(Look look)
        {
            GameObject model = PrefabBuilder.Spawn(look.Model, null);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                if (look.Drop.Contains(part.name)) Object.DestroyImmediate(part.gameObject);
            return model;
        }

        // 피부를 지금 자세로 구워 가장 높은 점을 잰다. 발은 0에 있다.
        internal static float ModelHeight(GameObject model)
        {
            float top = 0f;
            Matrix4x4 toRoot = model.transform.worldToLocalMatrix;
            foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                Matrix4x4 m = toRoot * skinned.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices) top = Mathf.Max(top, m.MultiplyPoint3x4(v).y);
                Object.DestroyImmediate(baked);
            }
            return top;
        }

        static RuntimeAnimatorController Controller(HeroKind kind, AnimationClip idle, AnimationClip move, AnimationClip attack, AnimationClip special, AnimationClip death, AnimationClip rise)
        {
            Directory.CreateDirectory(PrefabBuilder.Dir);
            string path = $"{PrefabBuilder.Dir}/Hero_{kind}.controller";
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
            State("Special", special);
            State("Death", death);
            State("Rise", rise);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // 발밑에 까는 영웅 색 고리. 체력 막대와 먼지보다 먼저 그린다.
        static GameObject Halo(Transform root, Look look)
        {
            Material ring = ArtImport.LoadMaterial("FxRing");
            Material material = ArtImport.Transparent(ArtImport.EnsureMaterial("HeroHalo_" + look.Kind, "Universal Render Pipeline/Particles/Unlit"), 2935);
            material.SetTexture("_BaseMap", ring.GetTexture("_BaseMap"));
            Color tint = look.Color;
            tint.a = 1f;
            material.SetColor("_BaseColor", tint);
            var quad = new BoardGeometry.MeshBuffer();
            quad.Quad(new Vector3(-.5f, 0f, -.5f), new Vector3(-.5f, 0f, .5f), new Vector3(.5f, 0f, .5f), new Vector3(.5f, 0f, -.5f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            GameObject halo = PrefabBuilder.Show(root, "Halo", quad.Save("hero_halo"), "HeroHalo_" + look.Kind, Vector3.up * 0.04f, Quaternion.identity, Vector3.one * 1.2f);
            var renderer = halo.GetComponent<MeshRenderer>();
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return halo;
        }

        // ---- 묘비 ----

        /// <summary>둥근 머리의 돌 묘비와 받침, 앞에 기대 둔 영웅의 무기. 돌은 Medieval, 무기는 영웅 재질이다.</summary>
        static Mesh Grave(Look look, GameObject model)
        {
            var parts = new GameObject("parts");
            var stone = new BoardGeometry.MeshBuffer();
            stone.Append(Box(new Vector3(0.50f, 0.07f, 0.30f), TowerPrefabs.StoneDark), Matrix4x4.Translate(new Vector3(0f, 0.035f, 0f)));
            stone.Append(Arch(0.34f, 0.40f, 0.09f, TowerPrefabs.StoneLight), Matrix4x4.Translate(new Vector3(0f, 0.07f, -0.04f)));
            // 앞면에 새긴 십자
            stone.Append(Box(new Vector3(0.035f, 0.17f, 0.02f), TowerPrefabs.StoneDark), Matrix4x4.Translate(new Vector3(0f, 0.30f, 0.01f)));
            stone.Append(Box(new Vector3(0.11f, 0.035f, 0.02f), TowerPrefabs.StoneDark), Matrix4x4.Translate(new Vector3(0f, 0.33f, 0.01f)));
            PrefabBuilder.Show(parts.transform, "Stone", stone.ToMesh("grave_stone"), "Medieval", Vector3.zero, Quaternion.identity, Vector3.one);

            // 영웅의 무기를 가장 긴 쪽이 서도록 세워 묘비 앞에 비스듬히 기댄다.
            Mesh shape = model.GetComponentsInChildren<MeshFilter>().First(f => f.name == look.Weapon).sharedMesh;
            Vector3 extent = shape.bounds.size;
            Vector3 axis = extent.x >= extent.y && extent.x >= extent.z ? Vector3.right : extent.y >= extent.z ? Vector3.up : Vector3.forward;
            GameObject held = PrefabBuilder.Show(parts.transform, "Weapon", shape, look.Model, Vector3.zero,
                Quaternion.Euler(-12f, 0f, 20f) * Quaternion.FromToRotation(axis, Vector3.up), Vector3.one);
            var drawn = held.GetComponent<MeshRenderer>();
            held.transform.localScale = Vector3.one * ((look.Kind == HeroKind.Mage ? 0.46f : 0.38f) / drawn.bounds.size.y);
            Bounds placed = drawn.bounds;
            held.transform.position += new Vector3(0.11f - placed.center.x, 0.07f - placed.min.y, 0.10f - placed.center.z);

            Mesh mesh = MeshBaker.Combine($"{PrefabBuilder.MeshDir}/Grave_{look.Kind}.asset", parts, out Material[] materials);
            Object.DestroyImmediate(parts);
            if (materials.Length != 2 || materials[0] != ArtImport.LoadMaterial("Medieval")) throw new InvalidOperationException("[MK] 묘비 재질 순서가 다르다");
            return mesh;
        }

        // 원점을 가운데에 둔 상자
        static BoardGeometry.MeshBuffer Box(Vector3 size, Vector2 uv)
        {
            var b = new BoardGeometry.MeshBuffer();
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => new Vector3(x * h.x, y * h.y, z * h.z);
            b.Outward(uv, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            b.Outward(uv, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
            b.Outward(uv, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
            b.Outward(uv, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
            b.Outward(uv, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
            b.Outward(uv, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
            return b;
        }

        // 아래가 평평하고 위가 반원인 판. 바닥 가운데가 원점이고 앞이 +z다.
        static BoardGeometry.MeshBuffer Arch(float width, float height, float depth, Vector2 uv)
        {
            const int steps = 8;
            float r = width * 0.5f, middle = height * 0.5f;
            // 면의 방향은 Outward가 맞추도록 판의 가운데를 원점으로 두고 만든 뒤 올린다.
            var outline = new List<Vector2> { new Vector2(r, -middle) };
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.PI * i / steps;
                outline.Add(new Vector2(Mathf.Cos(a) * r, height - r - middle + Mathf.Sin(a) * r));
            }
            outline.Add(new Vector2(-r, -middle));
            var b = new BoardGeometry.MeshBuffer();
            float z = depth * 0.5f;
            var front = new BoardGeometry.MeshBuffer();
            front.Outward(uv, outline.Select(p => new Vector3(p.x, p.y, z)).ToArray());
            front.Outward(uv, outline.Select(p => new Vector3(p.x, p.y, -z)).ToArray());
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % outline.Count];
                front.Outward(uv, new Vector3(p.x, p.y, -z), new Vector3(p.x, p.y, z), new Vector3(q.x, q.y, z), new Vector3(q.x, q.y, -z));
            }
            b.Append(front, Matrix4x4.Translate(Vector3.up * middle));
            return b;
        }

        // ---- 유성 ----

        /// <summary>불타는 큰 돌. 떨어지는 방향(-y)의 뒤로 불꽃이 눕는다. FxDirector가 하늘에서 떨어뜨린다.</summary>
        static void BuildMeteor()
        {
            var parts = new GameObject("parts");
            PrefabBuilder.Spawn("projectile_catapult", parts.transform);
            var root = new GameObject("Meteor");
            GameObject rock = PrefabBuilder.Bake(root.transform, "Rock", parts, "Meteor");
            rock.transform.localScale = Vector3.one * 2.0f;
            Mesh flame = PrefabBuilder.GeneratedMesh("flame");
            for (int i = 0; i < 5; i++)
            {
                float yaw = i * 72f;
                Vector3 at = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.07f + Vector3.up * 0.06f;
                PrefabBuilder.Show(root.transform, "Flame", flame, "Flame", at, Quaternion.Euler(0f, yaw, (i % 2 == 0 ? 8f : -8f)), new Vector3(0.95f, i == 0 ? 1.6f : 1.15f, 0.95f));
            }
            PrefabBuilder.SavePrefab(root);
        }
    }
}
