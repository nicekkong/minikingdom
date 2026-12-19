using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MiniKingdom.EditorTools
{
    /// <summary>TextMeshPro 필수 리소스와 Jua SDF 글꼴. 글꼴은 이것 하나만 쓴다.</summary>
    public static class UiFont
    {
        public const string FontPath = "Assets/Fonts/Jua SDF.asset";
        public const string OutlinePath = "Assets/Fonts/Jua SDF Outline.mat";
        public const string ThickPath = "Assets/Fonts/Jua SDF Thick.mat";
        const string SourcePath = "Assets/Fonts/Jua-Regular.ttf";
        const string StringsPath = "Assets/Game/UI/Strings.cs";
        const string TmpDir = "Assets/TextMesh Pro";
        const string SettingsPath = TmpDir + "/Resources/TMP Settings.asset";
        const string PackagePath = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        /// <summary>필수 리소스를 넣는다. 프로젝트에 이미 있으면 할 일이 없다.</summary>
        public static void ImportEssentials()
        {
            if (!File.Exists(SettingsPath))
            {
                // 공개 메서드 ImportPackage는 다음 프레임에 일하므로 -quit으로 끝나는 배치 실행에서는 아무것도 들어오지 않는다.
                MethodInfo import = typeof(AssetDatabase).GetMethod("ImportPackageImmediately", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (import == null) throw new MissingMethodException("[MK] AssetDatabase.ImportPackageImmediately가 없다. 메뉴에서 TMP 필수 리소스를 직접 넣어야 한다.");
                import.Invoke(null, new object[] { Path.GetFullPath(PackagePath) });
            }
            AssetDatabase.Refresh();
            Debug.Log($"[MK] UiFont.ImportEssentials 완료: {File.Exists(SettingsPath)}");
        }

        /// <summary>글꼴과 재질을 만들고, 화면에 나오는 글자를 모두 미리 넣는다. thick은 제목 글자 뒤에 깔 굵은 글자다.</summary>
        public static TMP_FontAsset Build(out Material outline, out Material thick)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath);
            if (settings == null) throw new InvalidOperationException("[MK] 먼저 UiFont.ImportEssentials를 실행해야 한다.");

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(SourcePath), 64, 7, GlyphRenderMode.SDFAA, 2048, 1024,
                    AtlasPopulationMode.Dynamic, false);
                AssetDatabase.CreateAsset(font, FontPath);
                font.atlasTexture.name = "Jua SDF Atlas";
                font.material.name = "Jua SDF Material";
                AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
                AssetDatabase.AddObjectToAsset(font.material, font);
                // 미리 넣어 둔 글자가 빌드에서 지워지지 않게 한다.
                PrefabBuilder.Assign(font, ("m_ClearDynamicDataOnBuild", false));
            }
            string needed = Characters();
            if (!font.HasCharacters(needed, out List<char> _))
            {
                if (!font.TryAddCharacters(needed, out string missing)) throw new InvalidOperationException("[MK] 글꼴에 넣지 못한 글자(Jua에 없거나 아틀라스가 가득 참): " + missing);
                EditorUtility.SetDirty(font);
            }

            outline = EnsureMaterial(OutlinePath, font);
            outline.EnableKeyword("OUTLINE_ON");
            outline.EnableKeyword("UNDERLAY_ON");
            outline.SetColor("_OutlineColor", new Color(.17f, .07f, .02f));
            outline.SetFloat("_OutlineWidth", 0.22f);
            outline.SetFloat("_FaceDilate", 0.18f);
            outline.SetColor("_UnderlayColor", new Color(.10f, .03f, .01f, .75f));
            outline.SetFloat("_UnderlayOffsetX", 0f);
            outline.SetFloat("_UnderlayOffsetY", -0.55f);
            outline.SetFloat("_UnderlayDilate", 0.25f);
            outline.SetFloat("_UnderlaySoftness", 0.15f);
            EditorUtility.SetDirty(outline);

            thick = EnsureMaterial(ThickPath, font);
            thick.SetFloat("_FaceDilate", 0.95f);
            thick.SetFloat("_OutlineWidth", 0f);
            EditorUtility.SetDirty(thick);

            UseOnlyJua(settings, font);
            AssetDatabase.SaveAssets();
            return font;
        }

        static Material EnsureMaterial(string path, TMP_FontAsset font)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = font.material.shader;
            material.SetTexture("_MainTex", font.atlasTexture);
            return material;
        }

        /// <summary>Strings.cs의 따옴표 안 글자와 숫자, 기호.</summary>
        public static string Characters()
        {
            string source = string.Concat(Regex.Matches(File.ReadAllText(StringsPath), "\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value));
            return new string((source + "0123456789+-/.,!?%: ").Distinct().OrderBy(c => c).Where(c => c != '{' && c != '}').ToArray());
        }

        // 기본 글꼴을 Jua로 바꾸고, 함께 들어온 다른 글꼴과 그림 문자는 지운다.
        static void UseOnlyJua(TMP_Settings settings, TMP_FontAsset font)
        {
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            so.FindProperty("m_fallbackFontAssets").ClearArray();
            so.FindProperty("m_defaultSpriteAsset").objectReferenceValue = null;
            so.FindProperty("m_EmojiFallbackTextAssets").ClearArray();
            so.FindProperty("m_UseModernHangulLineBreakingRules").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (string extra in new[] { "/Fonts", "/Resources/Fonts & Materials", "/Resources/Sprite Assets", "/Sprites" })
                if (AssetDatabase.IsValidFolder(TmpDir + extra)) AssetDatabase.DeleteAsset(TmpDir + extra);
        }
    }
}
