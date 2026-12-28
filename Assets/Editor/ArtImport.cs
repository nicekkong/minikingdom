using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniKingdom.EditorTools
{
    /// <summary>KayKit 모델의 가져오기 설정과 공용 재질을 맞춘다. 여러 번 실행해도 결과가 같다.</summary>
    public static class ArtImport
    {
        public const string KayKitDir = "Assets/Art/KayKit";
        public const string MaterialDir = "Assets/Art/Materials";
        const string MedievalTexture = KayKitDir + "/Medieval/hexagons_medieval.png";
        const string SkeletonTexture = KayKitDir + "/Skeletons/skeleton_texture.png";
        const string RogueTexture = KayKitDir + "/Adventurers/rogue_texture.png";
        /// <summary>영웅 모델의 색표. 재질 이름은 모델 이름(Knight, Barbarian, Mage)이다.</summary>
        static string HeroTexture(string model) => $"{KayKitDir}/Adventurers/{model.ToLowerInvariant()}_texture.png";

        /// <summary>잔디 타일 색조 3종. 전용 텍스처의 초록은 이 셋의 평균이다.</summary>
        static readonly Color[] GrassTints =
        {
            new Color(.56f, .80f, .50f), new Color(.50f, .76f, .48f), new Color(.60f, .82f, .50f),
        };

        static readonly string[] LoopingClips = { "Walking", "Running", "Idle" };

        static int _reimported;

        [MenuItem("MiniKingdom/Import Art")]
        public static void Run()
        {
            _reimported = 0;
            AssetDatabase.Refresh();
            foreach (string path in new[] { MedievalTexture, SkeletonTexture, RogueTexture }) ImportPalette(path);
            foreach (string hero in HeroPrefabs.Models) ImportPalette(HeroTexture(hero));
            string meadowTexture = GeneratedTextures.BuildMeadowPalette(MedievalTexture, AverageLinearTint());
            ImportPalette(meadowTexture);

            Material medieval = EnsureLit("Medieval", meadowTexture);
            Material skeleton = EnsureLit("Skeleton", SkeletonTexture);
            Material glow = EnsureLit("SkeletonGlow", null);
            glow.SetColor("_BaseColor", new Color(1f, .85f, .2f));
            glow.EnableKeyword("_EMISSION");
            // None이면 URP가 재질을 검사할 때 _EMISSION을 꺼 버린다. 구운 빛은 쓰지 않으므로 이 값이 화면을 바꾸지는 않는다.
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            glow.SetColor("_EmissionColor", new Color(1f, .75f, .1f) * 2f);
            // 불꽃은 빛을 받지 않고 스스로 밝다. 1보다 조금 큰 값은 Bloom이 번지게 한다.
            Material flame = EnsureMaterial("Flame", "Universal Render Pipeline/Unlit");
            flame.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SkeletonTexture));
            flame.SetColor("_BaseColor", new Color(1.2f, 1.08f, 1f));
            // 서리 탑의 얼음과 마법 탑의 수정. 색표의 색이 조금 스스로 빛나 Bloom에 번지되, 면의 명암은 남긴다.
            Glowing(EnsureLit("CrystalGlow", SkeletonTexture, 0.55f), Color.white * 0.45f);
            // 해골 색표에는 진한 보라가 없어서, 흰-회색 칸에 보라를 곱한다.
            Material arcane = Glowing(EnsureLit("ArcaneGlow", SkeletonTexture, 0.55f), new Color(.55f, .22f, .95f) * 0.9f);
            arcane.SetColor("_BaseColor", new Color(.72f, .45f, 1f));
            // 날아가는 번개 수정. 탑의 수정보다 훨씬 밝게 빛나 Bloom에 번진다.
            Material bolt = Glowing(EnsureLit("BoltGlow", SkeletonTexture, 0.55f), new Color(.75f, .40f, 1f) * 2.4f);
            bolt.SetColor("_BaseColor", new Color(.85f, .65f, 1f));
            // 서리에 느려진 해골: 푸르게 물들고 조금 스스로 빛난다.
            Material chill = Glowing(EnsureLit("EnemyChill", SkeletonTexture), new Color(.10f, .30f, .55f));
            chill.SetColor("_BaseColor", new Color(.62f, .84f, 1f));
            // 얼린 적을 감싸는 얼음. 속이 비쳐 보인다.
            Material ice = Glowing(Transparent(EnsureLit("IceBlock", SkeletonTexture, 0.85f), 3000), new Color(.30f, .50f, .65f));
            ice.SetColor("_BaseColor", new Color(.86f, .96f, 1f, .58f));
            Material adventurer = EnsureLit("Adventurer", RogueTexture);
            foreach (string hero in HeroPrefabs.Models)
            {
                // 주색을 바꾼 영웅은 바꾼 사본을 쓴다.
                string texture = HeroTexture(hero);
                Func<Color, Color> palette = HeroPrefabs.PaletteOf(hero);
                if (palette != null)
                {
                    texture = GeneratedTextures.BuildRecoloredPalette(texture, hero.ToLowerInvariant() + "_palette", palette);
                    ImportPalette(texture);
                }
                EnsureLit(hero, texture);
            }
            // 훈련소 병사: 기사 색표를 단계의 옷 색으로 바꾼 사본.
            foreach ((string soldier, Func<Color, Color> change) in BarracksPrefabs.Palettes)
            {
                string texture = GeneratedTextures.BuildRecoloredPalette(HeroTexture("Knight"), soldier.ToLowerInvariant() + "_palette", change);
                ImportPalette(texture);
                EnsureLit(soldier, texture);
            }
            for (int i = 0; i < GrassTints.Length; i++)
                EnsureLit($"Grass_{i + 1}", MedievalTexture).SetColor("_BaseColor", GrassTints[i]);
            Material flash = EnsureLit("EnemyFlash", null);
            flash.EnableKeyword("_EMISSION");
            flash.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            flash.SetColor("_EmissionColor", Color.white * .85f);
            // 번개에 맞은 적: 짙은 보라로 번쩍여 밝은 번개 줄이 그 위에서 보인다.
            Material arcaneFlash = EnsureLit("EnemyFlashArcane", null);
            arcaneFlash.SetColor("_BaseColor", new Color(.42f, .18f, .75f));
            arcaneFlash.EnableKeyword("_EMISSION");
            arcaneFlash.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            arcaneFlash.SetColor("_EmissionColor", new Color(.38f, .10f, .85f) * .8f);
            Transparent(EnsureMaterial("HealthBar", "Universal Render Pipeline/Particles/Unlit"), 3100);
            Material scorch = Transparent(EnsureMaterial("Scorch", "Universal Render Pipeline/Unlit"), 2530);
            scorch.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedTextures.BuildScorch()));
            // 먼지는 체력 막대(3100)보다 먼저 그려 막대를 가리지 않는다.
            Effect("FxRing", GeneratedTextures.BuildRing(), 2940);
            Effect("FxDust", GeneratedTextures.BuildPuff(), 2950);
            Effect("FxTail", GeneratedTextures.BuildTail(), 2960);
            Effect("FxSpark", GeneratedTextures.BuildSpark(), 3120, glows: true);
            // 번개 줄과 광선. 밝은 모래 위에서도 보이게 더하지 않고 덮어 그리며, 색을 1보다 크게 올려 가운데가 Bloom에 번진다.
            // 띠가 어느 쪽을 향해도 보이게 양면으로 그린다.
            // 체력 막대(3100)보다 먼저 그려 센 광선의 빛이 막대를 가리지 않는다.
            Material arc = Effect("FxBeam", GeneratedTextures.BuildBeam(), 3090);
            arc.SetFloat("_Cull", 0f);
            arc.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f, 1f));
            Effect("FxBoltTail", GeneratedTextures.BuildTail(), 2965, glows: true).SetColor("_BaseColor", new Color(.80f, .50f, 1f));
            EnsureMaterial("FxPiece", "Universal Render Pipeline/Particles/Simple Lit");
            AssetDatabase.SaveAssets();

            foreach (string path in ModelPaths(KayKitDir + "/Medieval")) ImportStaticModel(path, _ => medieval);
            foreach (string path in ModelPaths(KayKitDir + "/Adventurers"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (HeroPrefabs.Models.Contains(name))
                {
                    Material hero = LoadMaterial(name);
                    ImportCharacter(path, _ => hero, HeroPrefabs.ClipsOf(name));
                }
                else if (IsCharacter(path)) ImportCharacter(path, _ => adventurer);
                else if (name == BarracksPrefabs.SwordModel || name == BarracksPrefabs.ShieldModel)
                {
                    Material knight = LoadMaterial("Knight"); // 병사의 칼과 방패는 기사 색표를 쓴다
                    ImportStaticModel(path, _ => knight);
                }
                else ImportStaticModel(path, _ => adventurer);
            }
            foreach (string path in ModelPaths(KayKitDir + "/Skeletons"))
            {
                Func<string, Material> pick = name => name.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0 ? glow : skeleton;
                if (IsCharacter(path)) ImportCharacter(path, pick);
                else ImportStaticModel(path, pick);
            }
            Debug.Log($"[MK] ArtImport.Run 완료 (다시 가져온 파일 {_reimported}개)");
        }

        public static Material GrassMaterial(int index) => LoadMaterial($"Grass_{index % GrassTints.Length + 1}");

        public static Material LoadMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{name}.mat");

        public static IEnumerable<string> ModelPaths(string dir) =>
            Directory.GetFiles(dir, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal);

        /// <summary>URP Lit 재질을 만들거나 다시 쓴다.</summary>
        public static Material EnsureLit(string name, string texturePath, float smoothness = 0.08f)
        {
            Material material = EnsureMaterial(name, "Universal Render Pipeline/Lit");
            if (texturePath != null) material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            // 거울 반사는 장난감 느낌에 필요 없고 모바일에서 비싸다.
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return material;
        }

        public static Material EnsureMaterial(string name, string shaderName)
        {
            Directory.CreateDirectory(MaterialDir);
            string path = $"{MaterialDir}/{name}.mat";
            Shader shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>알파로 섞이는 투명 재질로 바꾼다. queue가 클수록 나중에 그린다.</summary>
        public static Material Transparent(Material material, int queue)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = queue;
            material.SetFloat("_QueueOffset", queue - (int)RenderQueue.Transparent);
            return material;
        }

        static Material Glowing(Material material, Color emission)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        // 입자마다 색을 입히는 투명 재질. glows이면 뒤의 색에 더해 밝게 빛난다.
        static Material Effect(string name, string texturePath, int queue, bool glows = false)
        {
            Material material = Transparent(EnsureMaterial(name, "Universal Render Pipeline/Particles/Unlit"), queue);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor", Color.white);
            if (!glows) return material;
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            return material;
        }

        static bool IsCharacter(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name == "Skeleton_Minion" || name == "Skeleton_Rogue" || name == "Skeleton_Warrior" || name == "Skeleton_Mage"
                   || name == "RogueHooded";
        }

        static Color AverageLinearTint()
        {
            Color sum = Color.clear;
            foreach (Color tint in GrassTints) sum += tint.linear;
            return sum / GrassTints.Length;
        }

        static void ImportPalette(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("[MK] 텍스처가 없다: " + path);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            SaveIfChanged(importer, before);
        }

        static void ImportStaticModel(string path, Func<string, Material> pick)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            ApplyCommon(importer, before);
            RemapMaterials(importer, pick);
        }

        /// <summary>keep이 있으면 그 동작만 가져온다. 쓰지 않는 동작이 APK에 들어가지 않는다. 이어 도는지도 keep이 정한다.</summary>
        static void ImportCharacter(string path, Func<string, Material> pick, IReadOnlyCollection<(string clip, bool loop)> keep = null)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            ApplyCommon(importer, before);

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips.Length == 0) Debug.LogError("[MK] 동작을 찾지 못했다: " + path);
            if (keep != null)
            {
                clips = clips.Where(c => keep.Any(k => k.clip == c.name)).ToArray();
                if (clips.Length != keep.Count) Debug.LogError($"[MK] 영웅 동작이 모자란다: {path} ({clips.Length}/{keep.Count})");
            }
            foreach (ModelImporterClipAnimation clip in clips)
                clip.loopTime = keep != null ? keep.First(k => k.clip == clip.name).loop : LoopingClips.Any(word => clip.name.Contains(word));
            bool clipsChanged = !HasSameLoops(importer.clipAnimations, clips);
            if (clipsChanged) importer.clipAnimations = clips;
            RemapMaterials(importer, pick, clipsChanged);
        }

        static bool HasSameLoops(ModelImporterClipAnimation[] saved, ModelImporterClipAnimation[] wanted) =>
            saved.Select(c => (c.name, c.loopTime)).SequenceEqual(wanted.Select(c => (c.name, c.loopTime)));

        static void ApplyCommon(ModelImporter importer, string before)
        {
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            SaveIfChanged(importer, before);
        }

        /// <summary>재질을 연결한다. 바뀐 것이 있거나 mustSave이면 저장하고 다시 가져온다.</summary>
        static void RemapMaterials(ModelImporter importer, Func<string, Material> pick, bool mustSave = false)
        {
            // 이미 바꿔 건 재질은 모델 안에 남아 있지 않으므로 기존 연결 목록도 함께 본다.
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Material material in AssetDatabase.LoadAllAssetsAtPath(importer.assetPath).OfType<Material>()) names.Add(material.name);
            var map = importer.GetExternalObjectMap();
            foreach (AssetImporter.SourceAssetIdentifier id in map.Keys)
                if (id.type == typeof(Material)) names.Add(id.name);
            if (names.Count == 0) Debug.LogError("[MK] 재질을 찾지 못했다: " + importer.assetPath);

            bool changed = mustSave;
            foreach (string name in names)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                Material target = pick(name);
                if (map.TryGetValue(id, out UnityEngine.Object current) && current == target) continue;
                importer.AddRemap(id, target);
                changed = true;
            }
            if (changed) Reimport(importer);
        }

        // 같은 값을 다시 넣어도 바뀐 것으로 표시되므로, 저장된 내용끼리 비교한다.
        static void SaveIfChanged(AssetImporter importer, string before)
        {
            if (EditorJsonUtility.ToJson(importer) != before) Reimport(importer);
            else EditorUtility.ClearDirty(importer);
        }

        static void Reimport(AssetImporter importer)
        {
            importer.SaveAndReimport();
            _reimported++;
        }
    }
}
