using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>외부 그림 없이 코드로 만드는 텍스처. 같은 입력이면 늘 같은 파일이 나온다.</summary>
    public static class GeneratedTextures
    {
        public const string Dir = "Assets/Art/Generated";
        public const int WoodPlanks = 8; // 나무 텍스처 한 장에 들어가는 판자 수

        // ---- 초록으로 바꾼 KayKit 색표 ----

        /// <summary>색표의 노란 잔디 칸에 타일 색조를 미리 곱해, 색조를 입힌 타일과 같은 초록이 되게 한다.</summary>
        public static string BuildMeadowPalette(string sourcePath, Color linearTint)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(sourcePath));
            Color[] pixels = texture.GetPixels();
            int cell = texture.width / 8, row = texture.height / 4;
            // 잔디 칸: 왼쪽 첫 열, 아래에서 둘째 줄
            for (int y = row; y < row * 2; y++)
            for (int x = 0; x < cell; x++)
            {
                int i = y * texture.width + x;
                Color tinted = (pixels[i].linear * linearTint).gamma;
                tinted.a = 1f;
                pixels[i] = tinted;
            }
            // 나뭇잎 칸(둘째 열): 청록 기운을 줄여 잔디와 어울리게 한다.
            for (int y = row; y < row * 2; y++)
            for (int x = cell; x < cell * 2; x++)
            {
                int i = y * texture.width + x;
                Color leaf = pixels[i];
                pixels[i] = new Color(leaf.r + leaf.g * .30f, leaf.g * .97f, leaf.b * .62f, 1f);
            }
            return Save("meadow_palette", texture.width, texture.height, pixels);
        }

        /// <summary>색표의 모든 칸에 change를 적용한 사본. 영웅의 주색을 바꿀 때 쓴다.</summary>
        public static string BuildRecoloredPalette(string sourcePath, string name, Func<Color, Color> change)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(sourcePath));
            Color[] pixels = texture.GetPixels().Select(change).ToArray();
            int width = texture.width, height = texture.height;
            UnityEngine.Object.DestroyImmediate(texture);
            return Save(name, width, height, pixels);
        }

        // ---- 나무 ----

        /// <summary>가로로 놓인 판자. 네 방향으로 이어 붙일 수 있다.</summary>
        public static string BuildWood()
        {
            const int size = 2048;
            const int plankPixels = size / WoodPlanks;
            var dark = new Color(.25f, .155f, .095f);
            var light = new Color(.53f, .365f, .225f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int plank = y / plankPixels;
                float inPlank = (y % plankPixels + 0.5f) / plankPixels;
                float edge = Mathf.Min(inPlank, 1f - inPlank) * plankPixels; // 판자 틈까지의 픽셀 수
                float joint = Hash(plank, 91, 5) * size;                     // 판자가 끝나고 새 판자가 시작하는 곳
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float wave = Noise(u * 6f, inPlank * 2.2f + plank * 7f, 6, plank) - 0.5f;
                    float across = inPlank + wave * 0.28f;
                    float rings = 0.5f + 0.5f * Mathf.Sin(across * 34f + Noise(u * 10f, inPlank * 5f, 10, plank + 31) * 5f);
                    float fine = Noise(u * 40f, across * 70f, 40, plank + 57);
                    float finer = Noise(u * 90f, across * 190f, 90, plank + 83);
                    float tone = 0.42f + (rings - 0.5f) * 0.20f + (fine - 0.5f) * 0.30f + (finer - 0.5f) * 0.20f
                                 + (Hash(plank, 13, 2) - 0.5f) * 0.26f + wave * 0.25f;
                    Color c = Color.Lerp(dark, light, Mathf.Clamp01(tone));
                    c = Color.Lerp(c, new Color(c.r * 1.05f, c.g * .93f, c.b * .82f), Hash(plank, 29, 3));

                    float toJoint = Mathf.Abs(Mathf.Repeat(x - joint + size * 0.5f, size) - size * 0.5f);
                    float gap = Mathf.Min(edge, toJoint);
                    c *= Mathf.Lerp(0.34f, 1f, Mathf.SmoothStep(0f, 1f, gap / 7f));
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            return Import(Save("wood_planks", size, size, pixels), TextureWrapMode.Repeat, size, alpha: false);
        }

        // ---- 길 ----

        /// <summary>가로는 길을 따라 반복되고 세로는 길의 폭이다. 바깥쪽은 어두워지며 잔디로 사라진다.</summary>
        public static string BuildRoad(float halfWidth, float meshHalfWidth)
        {
            const int width = 1024, height = 256;
            var sand = new Color(.90f, .74f, .51f);
            var rut = new Color(.80f, .62f, .40f);
            var rim = new Color(.56f, .40f, .24f);
            var soil = new Color(.20f, .25f, .08f);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width;
                float side = ((y + 0.5f) / height * 2f - 1f) * meshHalfWidth;
                float wobble = (Noise(u * 14f, side > 0f ? 3.5f : 9.5f, 14, 7) - 0.5f) * 0.05f;
                float d = Mathf.Abs(side) + wobble;

                float track = Mathf.Exp(-Mathf.Pow((d - halfWidth * 0.48f) / 0.085f, 2f));
                float grain = Noise(u * 64f, side * 16f + 40f, 64, 11) - 0.5f;
                float patch = Noise(u * 12f, side * 3f + 20f, 12, 17) - 0.5f;
                Color c = Color.Lerp(sand, rut, Mathf.Clamp01(track * 0.55f + patch * 0.5f + 0.1f));
                c *= 1f + grain * 0.10f;
                c = Color.Lerp(c, rim, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth - 0.085f, halfWidth, d)) * 0.85f);
                float outside = Mathf.InverseLerp(halfWidth, meshHalfWidth - 0.03f, d);
                c = Color.Lerp(c, soil, Mathf.Clamp01(outside * 3f));
                c.a = d <= halfWidth ? 1f : Mathf.Pow(1f - outside, 1.6f) * 0.75f;
                if (outside <= 0f) c.a = 1f;
                pixels[y * width + x] = c;
            }
            var random = new System.Random(5);
            for (int i = 0; i < 90; i++) DrawPebble(pixels, width, height, random, halfWidth / meshHalfWidth);
            return Import(Save("road", width, height, pixels), TextureWrapMode.Repeat, width, alpha: true);
        }

        /// <summary>
        /// 강물. 가운데는 깊은 파랑, 물가로 갈수록 옅은 물빛과 흰 물거품, 젖은 모래 둑, 그 바깥은 풀밭으로 스며드는 흙빛 그늘이다.
        /// 가로(u)는 물이 흐르는 방향이고 이어 붙여도 이음매가 없다.
        /// </summary>
        public static string BuildRiver(float waterHalfWidth, float bankWidth, float meshHalfWidth)
        {
            const int width = 1024, height = 256;
            var deep = new Color(.11f, .42f, .74f);
            var shallow = new Color(.27f, .70f, .86f);
            var foam = new Color(.90f, .98f, .97f);
            var wet = new Color(.46f, .37f, .23f);
            var sand = new Color(.86f, .73f, .50f);
            var soil = new Color(.20f, .25f, .08f);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width;
                float side = ((y + 0.5f) / height * 2f - 1f) * meshHalfWidth;
                float wobble = (Noise(u * 10f, side > 0f ? 2.5f : 7.5f, 10, 23) - 0.5f) * 0.08f;
                float d = Mathf.Abs(side) + wobble;
                Color c;
                if (d < waterHalfWidth)
                {
                    float t = d / waterHalfWidth; // 0: 가운데, 1: 물가
                    c = Color.Lerp(deep, shallow, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 1f, t)));
                    // 물이 흐르는 쪽으로 길쭉한 밝은 물결
                    float ripple = Noise(u * 26f, side * 7f + 3f, 26, 31);
                    float streak = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.80f, ripple)) * (1f - Mathf.InverseLerp(0.80f, 1f, t));
                    c = Color.Lerp(c, Color.Lerp(shallow, foam, 0.55f), streak * 0.6f);
                    // 물가를 따라 끊어졌다 이어지는 거품 띠
                    float edge = Mathf.Exp(-Mathf.Pow((d - (waterHalfWidth - 0.05f)) / 0.022f, 2f));
                    float broken = Mathf.InverseLerp(0.30f, 0.65f, Noise(u * 44f, side * 3f + 11f, 44, 41));
                    c = Color.Lerp(c, foam, Mathf.Clamp01(edge * (0.35f + 0.65f * broken)));
                    c.a = 1f;
                }
                else if (d < waterHalfWidth + bankWidth)
                {
                    float t = (d - waterHalfWidth) / bankWidth;
                    float grain = Noise(u * 64f, side * 16f + 40f, 64, 11) - 0.5f;
                    c = Color.Lerp(wet, sand, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, t)));
                    c = Color.Lerp(c, soil, Mathf.InverseLerp(0.75f, 1f, t) * 0.55f);
                    c *= 1f + grain * 0.12f;
                    c.a = 1f;
                }
                else
                {
                    float outside = Mathf.InverseLerp(waterHalfWidth + bankWidth, meshHalfWidth - 0.03f, d);
                    c = Color.Lerp(Color.Lerp(sand, soil, 0.55f), soil, Mathf.Clamp01(outside * 3f));
                    c.a = Mathf.Pow(1f - outside, 1.6f) * 0.8f;
                }
                pixels[y * width + x] = c;
            }
            return Import(Save("river", width, height, pixels), TextureWrapMode.Repeat, width, alpha: true);
        }

        static void DrawPebble(Color[] pixels, int width, int height, System.Random random, float roadShare)
        {
            int cx = random.Next(width);
            float across = (float)(random.NextDouble() * 2 - 1) * (roadShare - 0.14f);
            int cy = (int)((across * 0.5f + 0.5f) * height);
            float radius = 2f + (float)random.NextDouble() * 4.5f;
            float shade = random.NextDouble() < 0.5 ? 1.10f : 0.84f;
            int r = Mathf.CeilToInt(radius);
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int y = cy + dy;
                if (y < 0 || y >= height) continue;
                float cover = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy));
                int i = y * width + (cx + dx + width) % width;
                float a = pixels[i].a;
                pixels[i] *= Mathf.Lerp(1f, shade, cover);
                pixels[i].a = a;
            }
        }

        /// <summary>가장자리로 갈수록 옅어지는 검은 그림자(세로 방향).</summary>
        public static string BuildSoftShadow()
        {
            const int width = 4, height = 64;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float t = y / (height - 1f);
                pixels[y * width + x] = new Color(.05f, .02f, .01f, 0.72f * Mathf.Pow(1f - t, 2f));
            }
            return Import(Save("soft_shadow", width, height, pixels), TextureWrapMode.Clamp, height, alpha: true);
        }

        /// <summary>불이 난 자리: 가운데는 검게 그을리고 바깥은 주황으로 달아오른 원.</summary>
        public static string BuildScorch()
        {
            const int size = 256;
            var ember = new Color(1f, .46f, .08f);
            var ash = new Color(.13f, .06f, .04f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float angle = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 0.5f;
                float edge = 0.90f + (Noise(angle * 12f, 0.5f, 12, 41) - 0.5f) * 0.18f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / edge;
                float cracks = Noise(dx * 5f + 20f, dy * 5f + 20f, 64, 43);
                Color c = Color.Lerp(ash, ember, Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.70f, .95f, d)) * 0.8f + (cracks - 0.5f) * 0.7f));
                c.a = 0.72f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, d)));
                pixels[y * size + x] = c;
            }
            return Import(Save("scorch", size, size, pixels), TextureWrapMode.Clamp, size, alpha: true);
        }

        // ---- 입자 ----

        /// <summary>덩이진 둥근 먼지. 색은 입자마다 입힌다.</summary>
        public static string BuildPuff() => Mask("fx_puff", 64, 64, (x, y) =>
        {
            float lumps = (Noise(x * 2.2f + 10f, y * 2.2f + 10f, 64, 17) - 0.5f) * 0.45f;
            return 0.9f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.40f, 0.95f, Mathf.Sqrt(x * x + y * y) - lumps * 0.5f)));
        });

        /// <summary>바닥에 퍼지는 고리. 바깥은 또렷하고 안쪽으로 옅어진다.</summary>
        public static string BuildRing() => Mask("fx_ring", 128, 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.88f, r)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.90f, 0.98f, r)));
        });

        /// <summary>네 갈래로 반짝이는 빛.</summary>
        public static string BuildSpark() => Mask("fx_spark", 64, 64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), core = Mathf.Clamp01(1f - r * 1.5f);
            float star = Mathf.Clamp01(1f - (Mathf.Sqrt(Mathf.Abs(x)) + Mathf.Sqrt(Mathf.Abs(y))) / 0.98f);
            return Mathf.Clamp01(core * core * 1.4f + star * 2.2f);
        });

        /// <summary>화살 꼬리. 왼쪽 끝이 화살이고 오른쪽으로 갈수록 가늘고 옅다.</summary>
        public static string BuildTail() => Mask("fx_tail", 64, 16, (x, y) =>
        {
            float along = (x + 1f) * 0.5f, width = Mathf.Lerp(0.95f, 0.25f, along);
            return (1f - along) * Mathf.Clamp01(1.6f * (1f - Mathf.Abs(y) / width));
        });

        /// <summary>번개 줄과 광선. 가로(x)로 가운데가 가장 진하고, 세로(y)로도 옅어져 정사각형으로 쓰면 둥근 빛이 된다.</summary>
        public static string BuildBeam() => Mask("fx_beam", 32, 32, (x, y) =>
        {
            float across = Mathf.Clamp01(1f - x * x), along = Mathf.Clamp01(1f - y * y);
            return across * across * along * along * (0.75f + 0.25f * Mathf.Clamp01(1f - Mathf.Abs(x) * 3f));
        });

        // 흰 그림에 투명도만 그린다. x와 y는 가운데가 0이고 끝이 1이다.
        static string Mask(string name, int width, int height, Func<float, float, float> alpha)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / width * 2f - 1f, (y + 0.5f) / height * 2f - 1f)));
            return Import(Save(name, width, height, pixels), TextureWrapMode.Clamp, Mathf.Max(width, height), alpha: true);
        }

        // ---- 공용 ----

        static string Save(string name, int width, int height, Color[] pixels)
        {
            Directory.CreateDirectory(Dir);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            string path = $"{Dir}/{name}.png";
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png)) File.WriteAllBytes(path, png);
            return path;
        }

        static string Import(string path, TextureWrapMode wrap, int maxSize, bool alpha)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.maxTextureSize = maxSize;
            importer.anisoLevel = 4;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = alpha;
            if (EditorUtility.IsDirty(importer)) importer.SaveAndReimport();
            return path;
        }

        internal static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        // x 방향으로 periodX마다 반복되는 값 노이즈(0~1)
        internal static float Noise(float x, float y, int periodX, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = (x0 % periodX + periodX) % periodX, xb = (xa + 1) % periodX;
            return Mathf.Lerp(Mathf.Lerp(Hash(xa, y0, seed), Hash(xb, y0, seed), fx),
                              Mathf.Lerp(Hash(xa, y0 + 1, seed), Hash(xb, y0 + 1, seed), fx), fy);
        }
    }
}
