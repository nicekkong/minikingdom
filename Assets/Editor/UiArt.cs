using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>나무 판, 버튼, 아이콘 그림을 코드로 그린다. 같은 입력이면 늘 같은 파일이 나온다.</summary>
    public static partial class UiArt
    {
        public const string Dir = "Assets/Art/UI/Generated";
        public const string PortraitDir = "Assets/Art/UI/Portraits";
        /// <summary>판과 버튼 그림이 실제 크기보다 사방으로 더 큰 만큼(그림자 자리).</summary>
        public const int Margin = 16;

        static readonly Color Ink = Hex(0x2E1608);

        static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        // ---- 칠하기 도구 ----

        /// <summary>왼쪽 아래가 (0,0)인 그림판. 모양은 부호 있는 거리(안쪽이 음수)로 나타낸다.</summary>
        class Painter
        {
            public readonly int Width, Height;
            readonly Color[] _pixels;

            public Painter(int width, int height)
            {
                Width = width;
                Height = height;
                _pixels = new Color[width * height];
            }

            public void Fill(Func<Vector2, float> shape, Func<Vector2, Color> color, float softness = 1f)
            {
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float cover = Mathf.Clamp01(0.5f - shape(p) / softness);
                    if (cover <= 0f) continue;
                    Color top = color(p);
                    float a = top.a * cover;
                    Color under = _pixels[y * Width + x];
                    float outA = a + under.a * (1f - a);
                    if (outA <= 0f) continue;
                    Color mixed = (top * a + under * (under.a * (1f - a))) / outA;
                    mixed.a = outA;
                    _pixels[y * Width + x] = mixed;
                }
            }

            public void Fill(Func<Vector2, float> shape, Color color, float softness = 1f) => Fill(shape, _ => color, softness);

            public Sprite Save(string name, bool mipmaps)
            {
                Directory.CreateDirectory(Dir);
                var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                texture.SetPixels(_pixels);
                byte[] png = texture.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(texture);
                string path = $"{Dir}/{name}.png";
                if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png)) File.WriteAllBytes(path, png);
                return ImportSprite(path, Vector4.zero, mipmaps);
            }
        }

        /// <summary>그림 파일을 스프라이트로 가져온다. border는 늘려도 그대로 두는 가장자리(왼쪽, 아래, 오른쪽, 위)다.</summary>
        public static Sprite ImportSprite(string path, Vector4 border, bool mipmaps)
        {
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("[MK] 그림이 없다: " + path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = mipmaps;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            // 크기가 4의 배수가 아니면 기본 형식(ETC2)으로는 압축되지 않는다. ASTC는 크기를 가리지 않고, 4x4면 눈으로 구별되지 않는다.
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_4x4, compressionQuality = 100,
            });
            importer.maxTextureSize = 2048;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            else EditorUtility.ClearDirty(importer);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float Box(Vector2 p, Vector2 centre, Vector2 half, float radius)
        {
            var q = new Vector2(Mathf.Abs(p.x - centre.x) - half.x + radius, Mathf.Abs(p.y - centre.y) - half.y + radius);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        static float Disc(Vector2 p, float x, float y, float radius) => Vector2.Distance(p, new Vector2(x, y)) - radius;

        static float Line(Vector2 p, float ax, float ay, float bx, float by, float radius)
        {
            Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - radius;
        }

        /// <summary>다각형까지의 거리. 안쪽이 음수다.</summary>
        static float Polygon(Vector2 p, params Vector2[] v)
        {
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                best = Mathf.Min(best, Line(p, v[j].x, v[j].y, v[i].x, v[i].y, 0f));
                if (v[i].y > p.y != v[j].y > p.y && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
            }
            return inside ? -best : best;
        }

        static Color Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        // ---- 나무 판 ----

        /// <summary>깎은 나무 판. 파일은 사방으로 Margin만큼 더 크다.</summary>
        public static Sprite WoodPanel(string name, int width, int height, int radius, int plankHeight, int seed)
        {
            var paint = new Painter(width + Margin * 2, height + Margin * 2);
            var centre = new Vector2(paint.Width * 0.5f, paint.Height * 0.5f);
            var half = new Vector2(width * 0.5f, height * 0.5f);
            float Edge(Vector2 p) => Box(p, centre, half, radius);

            paint.Fill(p => Box(p + new Vector2(0f, 5f), centre, half, radius), new Color(.08f, .03f, .01f, .55f), 18f);
            paint.Fill(Edge, Ink, 1.5f);
            Color dark = Hex(0x7A4420), light = Hex(0xB9763D);
            paint.Fill(p => Edge(p) + 4f, p =>
            {
                float along = p.x / 90f, down = p.y / plankHeight;
                int plank = Mathf.FloorToInt(down);
                float inPlank = down - plank;
                float wave = GeneratedTextures.Noise(along * 0.6f, inPlank * 1.6f + plank * 9f, 64, seed) - 0.5f;
                float rings = 0.5f + 0.5f * Mathf.Sin((inPlank + wave * 0.30f) * plankHeight * 0.34f);
                float fine = GeneratedTextures.Noise(p.x / 26f, p.y * 0.55f, 128, seed + 3);
                float tone = 0.50f + (rings - 0.5f) * 0.20f + (fine - 0.5f) * 0.34f + (GeneratedTextures.Hash(plank, seed, 7) - 0.5f) * 0.22f;
                Color c = Color.Lerp(dark, light, tone);
                float seam = Mathf.Min(inPlank, 1f - inPlank) * plankHeight;
                if (height > plankHeight * 1.5f) c = Shade(c, Mathf.Lerp(.52f, 1f, Mathf.SmoothStep(0f, 1f, seam / 3.5f)));

                // 가장자리는 밝은 테두리로 올라오고, 그 안쪽은 한 단 깎여 들어간다.
                float depth = -Edge(p) - 4f;
                float up = (p.y - centre.y) / half.y;
                if (depth < 11f) c = Shade(Color.Lerp(c, light, .35f), up > 0f ? Mathf.Lerp(1.34f, 1.10f, depth / 11f) : Mathf.Lerp(.80f, 1.02f, depth / 11f));
                else if (depth < 14f) c = Shade(c, .50f);
                else if (depth < 24f && up > 0f) c = Shade(c, Mathf.Lerp(.70f, .96f, (depth - 14f) / 10f));
                else c = Shade(c, .96f);
                return c;
            });
            return paint.Save(name, false);
        }

        // ---- 도톰한 버튼 ----

        /// <summary>색을 칠한 나무 조각 같은 버튼. 아래쪽에 두께가 보인다.</summary>
        public static Sprite Plaque(string name, int width, int height, int radius, int face, int lip)
        {
            const float thickness = 11f;
            Color top = Shade(Hex(face), 1.14f), bottom = Shade(Hex(face), .90f);
            var paint = new Painter(width + Margin * 2, height + Margin * 2);
            var centre = new Vector2(paint.Width * 0.5f, paint.Height * 0.5f);
            var half = new Vector2(width * 0.5f, height * 0.5f);
            var faceCentre = centre + new Vector2(0f, thickness * 0.5f);
            var faceHalf = half - new Vector2(4f, 4f + thickness * 0.5f);
            float Face(Vector2 p) => Box(p, faceCentre, faceHalf, radius - 4f);

            paint.Fill(p => Box(p + new Vector2(0f, 5f), centre, half, radius), new Color(.08f, .03f, .01f, .55f), 18f);
            paint.Fill(p => Box(p, centre, half, radius), Ink, 1.5f);
            paint.Fill(p => Box(p, centre, half - Vector2.one * 4f, radius - 4f), Hex(lip));
            paint.Fill(Face, p =>
            {
                float t = Mathf.Clamp01((p.y - faceCentre.y) / (faceHalf.y * 2f) + 0.5f);
                Color c = Color.Lerp(bottom, top, t);
                float depth = -Face(p);
                if (depth < 5f) c = Color.Lerp(c, p.y > faceCentre.y ? Color.white : Hex(lip), p.y > faceCentre.y ? .50f : .22f);
                return c;
            });
            // 위쪽 절반의 은은한 광택
            paint.Fill(p => Mathf.Max(Face(p) + 9f, faceCentre.y + faceHalf.y * 0.12f - p.y), new Color(1f, 1f, 1f, .13f));
            return paint.Save(name, false);
        }

        /// <summary>둥근 빛 번짐. 버튼 뒤에 깔아 눈길을 끈다.</summary>
        public static Sprite Glow(int width, int height)
        {
            var paint = new Painter(width, height);
            var centre = new Vector2(width * 0.5f, height * 0.5f);
            const float spread = 52f;
            var half = new Vector2(width * 0.5f - spread, height * 0.5f - spread);
            paint.Fill(_ => -1f, p =>
            {
                float k = Mathf.Clamp01(1f - Mathf.Max(0f, Box(p, centre, half, 30f)) / spread);
                return new Color(1f, .84f, .34f, k * k * .95f);
            });
            return paint.Save("glow", false);
        }

        /// <summary>단계 표시에 쓰는 흰 마름모. 색은 쓰는 쪽에서 입힌다.</summary>
        public static Sprite Pip()
        {
            var paint = new Painter(64, 64);
            float Diamond(Vector2 p) => (Mathf.Abs(p.x - 32f) + Mathf.Abs(p.y - 32f)) * .7071f - 19f;
            paint.Fill(Diamond, Shade(Color.white, .22f));
            paint.Fill(p => Diamond(p) + 5f, p => Shade(Color.white, p.y > 32f ? 1f : .82f));
            return paint.Save("pip", true);
        }

        // ---- 아이콘 (128x128) ----

        const float OutlineWidth = 7f;

        static Painter Icon(Func<Vector2, float> shape, Color top, Color bottom)
        {
            var paint = new Painter(128, 128);
            paint.Fill(p => shape(p) - OutlineWidth, Ink);
            paint.Fill(shape, p => Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, (p.y - 24f) / 80f)));
            return paint;
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        public static Sprite Coin()
        {
            Painter paint = Icon(p => Disc(p, 64, 64, 50), Hex(0xFFD54A), Hex(0xE8921C));
            paint.Fill(p => Mathf.Abs(Disc(p, 64, 64, 38)) - 3f, Hex(0xB86A10));
            paint.Fill(p => Disc(p, 64, 64, 35), p => Color.Lerp(Hex(0xF5A827), Hex(0xFFE27A), p.y / 128f));
            // 가운데에 왕관
            Func<Vector2, float> crown = p => Polygon(p, V(42, 48), V(40, 78), V(53, 65), V(64, 84), V(75, 65), V(88, 78), V(86, 48));
            paint.Fill(p => crown(p) - 1.5f, Hex(0xA85C0C));
            paint.Fill(p => Line(p, 34, 92, 46, 102, 4f), new Color(1f, 1f, 1f, .75f));
            return paint.Save("icon_coin", true);
        }

        public static Sprite Heart()
        {
            Func<Vector2, float> heart = p => Mathf.Min(Mathf.Min(Disc(p, 42, 78, 27), Disc(p, 86, 78, 27)),
                Polygon(p, V(20.5f, 62), V(64, 16), V(107.5f, 62), V(86, 84), V(64, 82), V(42, 84)));
            Painter paint = Icon(heart, Hex(0xFF6A5A), Hex(0xC91F2B));
            paint.Fill(p => Line(p, 32, 82, 42, 91, 6f), new Color(1f, 1f, 1f, .65f));
            return paint.Save("icon_heart", true);
        }

        public static Sprite Skull()
        {
            Func<Vector2, float> skull = p => Mathf.Min(Disc(p, 64, 72, 43), Box(p, V(64, 32), V(25, 20), 9f));
            Painter paint = Icon(skull, Hex(0xFFF6E0), Hex(0xD9C39A));
            paint.Fill(p => Disc(p, 46, 66, 13), Ink);
            paint.Fill(p => Disc(p, 82, 66, 13), Ink);
            paint.Fill(p => Polygon(p, V(57, 43), V(71, 43), V(64, 55)) - 1f, Ink);
            foreach (int x in new[] { 52, 64, 76 }) paint.Fill(p => Line(p, x, 14, x, 27, 2.5f), Ink);
            return paint.Save("icon_skull", true);
        }

        static Func<Vector2, float> Arrowhead(float x, float width) =>
            p => Polygon(p, V(x, 30), V(x, 98), V(x + width, 64)) - 5f;

        public static Sprite SpeedOne() => Icon(Arrowhead(44, 52), Hex(0xFFF3D6), Hex(0xE9CB94)).Save("icon_speed1", true);

        public static Sprite SpeedTwo()
        {
            Painter paint = Icon(p => Mathf.Min(Arrowhead(16, 46)(p), Arrowhead(64, 46)(p)), Hex(0xFFE27A), Hex(0xF5A01F));
            return paint.Save("icon_speed2", true);
        }

        public static Sprite Pause() => Icon(p => Mathf.Min(Box(p, V(43, 64), V(13, 36), 6f), Box(p, V(85, 64), V(13, 36), 6f)),
            Hex(0xFFF3D6), Hex(0xE9CB94)).Save("icon_pause", true);

        /// <summary>판매: 끈으로 묶은 돈주머니</summary>
        public static Sprite Bag()
        {
            Func<Vector2, float> bag = p => Mathf.Min(Mathf.Min(Disc(p, 64, 46, 36), Box(p, V(64, 38), V(42, 24), 22f)),
                Polygon(p, V(52, 74), V(40, 108), V(64, 101), V(88, 108), V(76, 74)) - 2f);
            Painter paint = Icon(bag, Hex(0xE2A765), Hex(0xA4652E));
            paint.Fill(p => Line(p, 49, 82, 79, 82, 5f), Hex(0x7C1F1A));
            paint.Fill(p => Disc(p, 64, 44, 19), Hex(0xB86A10));
            paint.Fill(p => Disc(p, 64, 44, 15), Hex(0xFFD54A));
            return paint.Save("icon_sell", true);
        }

        /// <summary>우선순위: 맨 앞의 적(깃발), 강한 적(왕관), 가까운 적(과녁)</summary>
        public static Sprite[] Priorities()
        {
            Painter flag = Icon(p => Mathf.Min(Line(p, 36, 18, 36, 108, 5f), Polygon(p, V(40, 104), V(106, 82), V(40, 58)) - 2f), Hex(0xFF7A55), Hex(0xC92B22));
            flag.Fill(p => Line(p, 36, 18, 36, 108, 5f), Hex(0xF0D6A0));

            Func<Vector2, float> crownShape = p => Polygon(p, V(24, 30), V(18, 88), V(43, 62), V(64, 100), V(85, 62), V(110, 88), V(104, 30)) - 3f;
            Painter crown = Icon(crownShape, Hex(0xFFE27A), Hex(0xEE9A1E));
            crown.Fill(p => Mathf.Max(crownShape(p), p.y - 44f), Hex(0xC8761A));
            crown.Fill(p => Disc(p, 64, 58, 7), Hex(0xC92B22));

            Painter target = Icon(p => Disc(p, 64, 64, 48), Hex(0xFFF3D6), Hex(0xF0D6A0));
            target.Fill(p => Mathf.Abs(Disc(p, 64, 64, 36)) - 6f, Hex(0xD23A2C));
            target.Fill(p => Disc(p, 64, 64, 14), Hex(0xD23A2C));
            return new[] { flag.Save("icon_first", true), crown.Save("icon_strongest", true), target.Save("icon_closest", true) };
        }

        public static Sprite Cross()
        {
            Func<Vector2, float> cross = p => Mathf.Min(Line(p, 34, 34, 94, 94, 13f), Line(p, 34, 94, 94, 34, 13f));
            return Icon(cross, Hex(0xFF6A5A), Hex(0xC91F2B)).Save("icon_cross", true);
        }

        /// <summary>더 지을 수 없는 카드에 붙는 자물쇠</summary>
        public static Sprite Lock()
        {
            Func<Vector2, float> body = p => Box(p, V(64, 48), V(42, 32), 12f);
            Func<Vector2, float> shackle = p => Mathf.Max(Mathf.Abs(Disc(p, 64, 82, 23)) - 8f, 70f - p.y);
            Painter paint = Icon(p => Mathf.Min(body(p), shackle(p)), Hex(0xFFE27A), Hex(0xE8921C));
            paint.Fill(p => Mathf.Max(shackle(p), 80f - p.y), Hex(0xF0D6A0));
            paint.Fill(p => Mathf.Min(Disc(p, 64, 54, 10), Box(p, V(64, 40), V(5, 13), 3f)), Ink);
            return paint.Save("icon_lock", true);
        }

        /// <summary>카드를 끌라는 안내에 쓰는 위쪽 화살표</summary>
        public static Sprite DragUp()
        {
            Func<Vector2, float> up = p => Mathf.Min(Polygon(p, V(26, 62), V(102, 62), V(64, 104)) - 4f, Box(p, V(64, 42), V(14, 24), 5f));
            return Icon(up, Hex(0xFFE27A), Hex(0xF5A01F)).Save("icon_drag", true);
        }

        /// <summary>
        /// 말풍선 나무 판 아래로 내민 뾰족한 끝. 위쪽은 판 뒤로 들어가고 아래 끝이 카드를 가리킨다.
        /// 판의 아래 가장자리처럼 밝은 테두리 안에 한 단 어두운 나무가 있다.
        /// </summary>
        public static Sprite BubbleTail(int width, int height)
        {
            var paint = new Painter(width, height);
            float w = width, h = height;
            Func<Vector2, float> outer = p => Polygon(p, V(2f, h + 4f), V(w - 2f, h + 4f), V(w * 0.5f, 2f));
            paint.Fill(p => outer(p + new Vector2(0f, 4f)), new Color(.08f, .03f, .01f, .55f), 6f);
            paint.Fill(outer, Ink, 1.5f);
            Color rim = Shade(Color.Lerp(Hex(0x9A5D2E), Hex(0xB9763D), .35f), .86f), face = Shade(Hex(0x9A5D2E), .96f);
            paint.Fill(p => outer(p) + 4f, rim);
            paint.Fill(p => outer(p) + 12f, p => Color.Lerp(Shade(face, .82f), face, Mathf.Clamp01(p.y / h)));
            return paint.Save("bubble_tail", false);
        }
    }
}
