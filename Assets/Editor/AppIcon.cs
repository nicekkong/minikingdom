using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>앱 아이콘과 시작할 때 잠깐 보이는 화면. 그림은 Capture.AppIcon이 게임의 모델로 한 번 만들어 둔다.</summary>
    public static class AppIcon
    {
        const string Dir = "Assets/Art/Icon";
        const string Foreground = Dir + "/icon_foreground.png", Background = Dir + "/icon_background.png";
        const string Square = Dir + "/icon_square.png", Round = Dir + "/icon_round.png";
        const int Size = 432;        // 적응형 아이콘의 가장 큰 크기
        const int SubjectSize = 270; // 어떤 모양으로 잘려도 보이는 가운데(지름 264)에 그림의 몸통이 들어온다

        static readonly Color Light = new Color(1f, .86f, .46f), Deep = new Color(.93f, .50f, .13f);
        static readonly Color Wood = new Color(.23f, .12f, .06f);

        /// <summary>cutout: 배경이 투명한 정사각형 그림(PNG).</summary>
        public static void Save(byte[] cutout)
        {
            Directory.CreateDirectory(Dir);
            var subject = new Texture2D(2, 2);
            subject.LoadImage(cutout);
            Write(Foreground, Size, uv => Placed(subject, uv, SubjectSize / (float)Size));
            Write(Background, Size, Sunburst);
            // 적응형을 쓰지 않는 곳에 나오는 아이콘. 가장자리가 잘리지 않으므로 그림을 더 크게 넣는다.
            Write(Square, 192, uv => Cut(Whole(subject, uv), RoundedBox(uv, 0.18f), 192));
            Write(Round, 192, uv => Cut(Whole(subject, uv), (uv - Vector2.one * .5f).magnitude - .5f, 192));
            Object.DestroyImmediate(subject);
            AssetDatabase.Refresh();
            foreach (string path in new[] { Foreground, Background, Square, Round }) Import(path);
        }

        static Color Whole(Texture2D subject, Vector2 uv)
        {
            Color top = Placed(subject, uv, 0.9f);
            Color mixed = Color.Lerp(Sunburst(Vector2.one * .5f + (uv - Vector2.one * .5f) * 0.72f), top, top.a);
            mixed.a = 1f;
            return mixed;
        }

        static Color Placed(Texture2D subject, Vector2 uv, float share)
        {
            Vector2 p = (uv - Vector2.one * .5f) / share + Vector2.one * .5f;
            return p.x < 0f || p.y < 0f || p.x > 1f || p.y > 1f ? Color.clear : subject.GetPixelBilinear(p.x, p.y);
        }

        // 가운데에서 퍼지는 햇살
        static Color Sunburst(Vector2 uv)
        {
            Vector2 p = uv - Vector2.one * .5f;
            Color color = Color.Lerp(Light, Deep, Mathf.SmoothStep(0f, 1f, p.magnitude * 1.45f));
            float ray = Mathf.Clamp01(0.5f + Mathf.Sin(Mathf.Atan2(p.y, p.x) * 12f) * p.magnitude * 40f);
            color = Color.Lerp(color, Light, ray * 0.28f);
            color.a = 1f;
            return color;
        }

        static float RoundedBox(Vector2 uv, float radius)
        {
            var q = new Vector2(Mathf.Abs(uv.x - .5f) - .5f + radius, Mathf.Abs(uv.y - .5f) - .5f + radius);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        static Color Cut(Color color, float distance, int size)
        {
            color.a *= Mathf.Clamp01(0.5f - distance * size);
            return color;
        }

        // 화소마다 4x4로 나누어 칠해 가장자리를 부드럽게 한다.
        static void Write(string path, int size, Func<Vector2, Color> paint)
        {
            const int taps = 4;
            var image = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color sum = Color.clear;
                for (int k = 0; k < taps * taps; k++)
                {
                    Color c = paint(new Vector2((x + (k % taps + .5f) / taps) / size, (y + (k / taps + .5f) / taps) / size));
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                }
                float a = sum.a / (taps * taps);
                image.SetPixel(x, y, sum.a <= 0f ? Color.clear : new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, a));
            }
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }

        static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        /// <summary>아이콘과 시작 화면을 프로젝트 설정에 넣는다.</summary>
        public static void Apply()
        {
            Assign(AndroidPlatformIconKind.Adaptive, Background, Foreground);
            Assign(AndroidPlatformIconKind.Round, Round);
            Assign(AndroidPlatformIconKind.Legacy, Square);

            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = Wood;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            var castle = AssetDatabase.LoadAssetAtPath<Sprite>(UiArt.PortraitDir + "/Castle.png");
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, castle) }; // 2초가 가장 짧다
            if (PlayerSettings.SplashScreen.showUnityLogo) Debug.LogWarning("[MK] 이 사용권에서는 Unity 로고를 끌 수 없다.");
        }

        static void Assign(PlatformIconKind kind, params string[] layers)
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (PlatformIcon icon in icons)
                for (int i = 0; i < layers.Length; i++)
                    icon.SetTexture(AssetDatabase.LoadAssetAtPath<Texture2D>(layers[i]) ?? throw new FileNotFoundException("[MK] 먼저 Capture.AppIcon을 실행해야 한다: " + layers[i]), i);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
    }
}
