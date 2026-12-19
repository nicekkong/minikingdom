using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniKingdom.EditorTools
{
    /// <summary>프로젝트 설정을 한 번에 적용한다. 여러 번 실행해도 결과가 같다.</summary>
    public static class ProjectSetup
    {
        const string SettingsDir = "Assets/Settings";
        const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";
        const string TemporaryAppId = "com.example.minikingdom.dev";

        [MenuItem("MiniKingdom/Apply Project Setup")]
        public static void Apply()
        {
            ApplyPlayerSettings();
            ApplyInputSystem();
            ApplyBackButton();
            ApplyNoAnalytics();
            AppIcon.Apply();
            var high = EnsureUrpAsset("URP_High", msaa: 4, shadowResolution: 2048, shadowDistance: 40f, renderScale: 1f, softShadows: true);
            var low = EnsureUrpAsset("URP_Low", msaa: 1, shadowResolution: 1024, shadowDistance: 32f, renderScale: 0.8f, softShadows: false);
            AssignPipelines(high, low);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MK] ProjectSetup.Apply 완료");
        }

        static void ApplyPlayerSettings()
        {
            var android = NamedBuildTarget.Android;

            PlayerSettings.productName = Game.Strings.Title;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(android, TemporaryAppId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.useCustomKeystore = false; // 맛보기 단계는 디버그 키로 서명한다
            PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.Android, true); // 판은 움직이지 않는다
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.enableFrameTimingStats = false; // 부하 버전에서만 켠다

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        // 새 입력 방식(Input System)만 사용한다. 값 1 = Input System Package (New).
        static void ApplyInputSystem()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null) { Debug.LogError("[MK] activeInputHandler 속성을 찾지 못했다."); return; }
            if (prop.intValue != 1)
            {
                prop.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 켜 두면 최신 안드로이드에서 뒤로 가기가 키 입력으로 오지 않을 수 있다. 게임이 직접 처리한다(GameFlow.Back).
        static void ApplyBackButton()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty property = so.FindProperty("androidPredictiveBackSupport");
            if (property == null) { Debug.LogError("[MK] androidPredictiveBackSupport 속성을 찾지 못했다."); return; }
            property.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 기기 정보를 Unity로 보내지 않는다. 코드에서 쓸 수 있는 속성이 없다.
        static void ApplyNoAnalytics()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty property = so.FindProperty("submitAnalytics");
            if (property == null) { Debug.LogError("[MK] submitAnalytics 속성을 찾지 못했다."); return; }
            property.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static UniversalRenderPipelineAsset EnsureUrpAsset(string name, int msaa, int shadowResolution, float shadowDistance, float renderScale, bool softShadows)
        {
            if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");

            string rendererPath = $"{SettingsDir}/{name}_Renderer.asset";
            string assetPath = $"{SettingsDir}/{name}.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            // Unity의 가짜 null 때문에 ?? 를 쓰지 않고 명시적으로 확인한다.
            var postProcess = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            if (postProcess == null) Debug.LogError("[MK] PostProcessData를 찾지 못했다: " + PostProcessDataPath);
            renderer.postProcessData = postProcess;
            EditorUtility.SetDirty(renderer);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            asset.msaaSampleCount = msaa;
            asset.mainLightShadowmapResolution = shadowResolution;
            asset.shadowDistance = shadowDistance;
            asset.renderScale = renderScale;
            SetSoftShadows(asset, softShadows);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(renderer);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        // 부드러운 그림자 설정은 코드에서 쓸 수 있는 속성이 없어 저장된 값을 직접 바꾼다.
        static void SetSoftShadows(UniversalRenderPipelineAsset asset, bool enabled)
        {
            var so = new SerializedObject(asset);
            SerializedProperty property = so.FindProperty("m_SoftShadowsSupported");
            if (property == null) { Debug.LogError("[MK] m_SoftShadowsSupported 속성을 찾지 못했다."); return; }
            property.boolValue = enabled;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 가장 낮은 품질 단계만 Low, 나머지는 High를 쓴다.
        static void AssignPipelines(RenderPipelineAsset high, RenderPipelineAsset low)
        {
            GraphicsSettings.defaultRenderPipeline = high;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = i == 0 ? low : high;
                QualitySettings.vSyncCount = 0; // 켜면 GraphicsQuality가 정한 60fps가 무시된다
                if (i > 0) continue;
                // 글과 아이콘이 흐려지거나 관절이 찢어져 보이지 않게 한다.
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.skinWeights = SkinWeights.TwoBones;
            }
            QualitySettings.SetQualityLevel(current, false);
        }
    }
}
