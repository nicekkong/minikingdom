using System;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>시작, 일시정지, 설정, 결과 화면에 쓰는 그림.</summary>
    public static partial class UiArt
    {
        // ---- 천 띠 ----

        /// <summary>양 끝이 접혀 뒤로 넘어간 천 띠. 화면 제목을 얹는다.</summary>
        public static Sprite Ribbon(string name, int width, int height, int face, int dark)
        {
            const float tail = 78f, drop = 20f, tuck = 34f;
            var paint = new Painter(width + Margin * 2, height + Margin * 2 + (int)drop);
            float left = Margin + tail - tuck, right = paint.Width - left;
            float bottom = Margin + drop, top = bottom + height, middle = paint.Width * 0.5f;
            Color light = Shade(Hex(face), 1.16f), deep = Shade(Hex(face), .84f), back = Hex(dark);

            Func<Vector2, float> Side(float s) // s는 -1(왼쪽) 또는 1
            {
                float X(float fromEdge) => s < 0 ? Margin + fromEdge : paint.Width - Margin - fromEdge;
                return p => Polygon(p, V(X(0), bottom - drop), V(X(tail), bottom - drop), V(X(tail), top - drop), V(X(0), top - drop), V(X(26), (bottom + top) * 0.5f - drop)) - 2f;
            }
            Func<Vector2, float> Fold(float s)
            {
                float edge = s < 0 ? left : right;
                return p => Polygon(p, V(edge, bottom), V(edge - s * tuck, bottom), V(edge - s * tuck, bottom - drop));
            }
            var centre = new Vector2(middle, (top + bottom) * 0.5f);
            var half = new Vector2((right - left) * 0.5f, height * 0.5f);
            float Band(Vector2 p) => Box(p, centre, half, 7f);

            foreach (float s in new[] { -1f, 1f })
            {
                Func<Vector2, float> side = Side(s), fold = Fold(s);
                paint.Fill(p => side(p + new Vector2(0f, 5f)), new Color(.08f, .03f, .01f, .45f), 14f);
                paint.Fill(p => side(p) - 4f, Ink);
                paint.Fill(side, p => Color.Lerp(Shade(back, .92f), Shade(Hex(face), .86f), Mathf.Clamp01(Mathf.Abs(p.x - middle) / half.x - .86f) * 4f));
                paint.Fill(p => fold(p) - 3f, Ink);
                paint.Fill(fold, Shade(back, .62f));
            }
            paint.Fill(p => Band(p + new Vector2(0f, 7f)) - 2f, new Color(.08f, .03f, .01f, .55f), 16f);
            paint.Fill(p => Band(p) - 4f, Ink);
            paint.Fill(Band, p =>
            {
                float t = (p.y - bottom) / height;
                Color c = Color.Lerp(deep, light, Mathf.SmoothStep(0f, 1f, t));
                c = Shade(c, 1f + (GeneratedTextures.Noise(p.x / 70f, p.y / 400f, 64, 5) - .5f) * .12f); // 천의 은은한 주름
                return c;
            });
            // 바느질한 듯한 밝은 줄
            foreach (float y in new[] { bottom + 11f, top - 11f })
                paint.Fill(p => Mathf.Max(Mathf.Abs(p.y - y) - 1.8f, Mathf.Max(left + 10f - p.x, p.x - right + 10f)), new Color(1f, .93f, .72f, .62f));
            return paint.Save(name, false);
        }

        // ---- 빛과 그늘. 흰색으로 그리고 색은 쓰는 쪽에서 입힌다 ----

        /// <summary>가운데에서 퍼지는 빛줄기.</summary>
        public static Sprite Rays()
        {
            const int size = 512;
            var paint = new Painter(size, size);
            var centre = new Vector2(size * 0.5f, size * 0.5f);
            paint.Fill(_ => -1f, p =>
            {
                Vector2 d = p - centre;
                float r = d.magnitude / (size * 0.5f);
                float wedge = Mathf.Cos(Mathf.Atan2(d.y, d.x) * 14f) * r * 18f;
                float beam = Mathf.Clamp01(wedge + 0.5f);
                return new Color(1f, 1f, 1f, beam * Mathf.Pow(Mathf.Clamp01(1f - r), 1.1f));
            });
            return paint.Save("rays", false);
        }

        /// <summary>가장자리가 부드럽게 사라지는 둥근 빛.</summary>
        public static Sprite Halo()
        {
            const int size = 256;
            var paint = new Painter(size, size);
            paint.Fill(_ => -1f, p =>
            {
                float k = Mathf.Clamp01(1f - Vector2.Distance(p, V(size * 0.5f, size * 0.5f)) / (size * 0.5f));
                return new Color(1f, 1f, 1f, k * k * (3f - 2f * k));
            });
            return paint.Save("halo", false);
        }

        /// <summary>화면을 덮는 그늘. 가장자리로 갈수록 짙다.</summary>
        public static Sprite Shade(string name, float centreAlpha, float edgeAlpha)
        {
            const int width = 256, height = 144;
            var paint = new Painter(width, height);
            paint.Fill(_ => -1f, p =>
            {
                float r = new Vector2(p.x / width - 0.5f, (p.y / height - 0.5f) * 0.9f).magnitude * 1.6f;
                return new Color(1f, 1f, 1f, Mathf.Lerp(centreAlpha, edgeAlpha, Mathf.SmoothStep(0f, 1f, r)));
            });
            return paint.Save(name, false);
        }

        // ---- 막대와 스위치 ----

        static Painter Groove(int width, int height, Color top, Color bottom)
        {
            var paint = new Painter(width, height);
            var centre = V(width * 0.5f, height * 0.5f);
            float Shape(Vector2 p) => Box(p, centre, V(width * 0.5f - 1f, height * 0.5f - 1f), height * 0.5f - 1f);
            paint.Fill(Shape, Ink);
            paint.Fill(p => Shape(p) + 4f, p => Color.Lerp(bottom, top, p.y / height));
            return paint;
        }

        public static Sprite SliderTrack(int width, int height) => Groove(width, height, Hex(0x5B3A20), Hex(0x8A6038)).Save("slider_track", false);

        public static Sprite SliderFill(int width, int height)
        {
            Painter paint = Groove(width, height, Hex(0xFFC244), Hex(0xE98714));
            paint.Fill(p => Line(p, height * 0.5f, height * 0.66f, width - height * 0.5f, height * 0.66f, 2.5f), new Color(1f, 1f, 1f, .45f));
            return paint.Save("slider_fill", false);
        }

        public static Sprite SwitchTrack(string name, int width, int height, int top, int bottom) => Groove(width, height, Hex(top), Hex(bottom)).Save(name, false);

        /// <summary>슬라이더와 스위치의 둥근 나무 손잡이.</summary>
        public static Sprite Knob()
        {
            var paint = new Painter(128, 128);
            paint.Fill(p => Disc(p, 64, 59, 52), new Color(.08f, .03f, .01f, .5f), 12f);
            paint.Fill(p => Disc(p, 64, 64, 54), Ink);
            paint.Fill(p => Disc(p, 64, 64, 48), p => Color.Lerp(Hex(0xD79A5A), Hex(0xFFF0CF), p.y / 128f));
            paint.Fill(p => Disc(p, 64, 64, 34), p => Color.Lerp(Hex(0xFFF0CF), Hex(0xE2AE70), p.y / 128f));
            return paint.Save("knob", true);
        }

        // ---- 아이콘 ----

        static readonly Color CreamTop = Hex(0xFFF3D6), CreamBottom = Hex(0xE9CB94);

        public static Sprite Again()
        {
            Func<Vector2, float> arc = p =>
            {
                float angle = Mathf.Atan2(p.y - 62f, p.x - 64f) * Mathf.Rad2Deg; // 오른쪽 위를 비워 화살촉을 단다
                float ring = Mathf.Abs(Disc(p, 64, 62, 36)) - 9f;
                return angle > 14f && angle < 74f ? 9f : ring;
            };
            return Icon(p => Mathf.Min(arc(p), Polygon(p, V(72, 119), V(72, 73), V(108, 96)) - 2f), CreamTop, CreamBottom).Save("icon_again", true);
        }

        public static Sprite Home()
        {
            Func<Vector2, float> house = p => Mathf.Min(Polygon(p, V(14, 62), V(64, 108), V(114, 62)) - 4f, Box(p, V(64, 42), V(34, 24), 5f));
            Painter paint = Icon(house, CreamTop, CreamBottom);
            paint.Fill(p => Box(p, V(64, 32), V(11, 16), 5f), Ink);
            return paint.Save("icon_home", true);
        }

        public static Sprite Gear()
        {
            Func<Vector2, float> gear = p =>
            {
                Vector2 d = p - V(64, 64);
                float step = 45f * Mathf.Deg2Rad;
                float angle = Mathf.Repeat(Mathf.Atan2(d.y, d.x) + step * 0.5f, step) - step * 0.5f;
                var folded = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * d.magnitude;
                return Mathf.Min(d.magnitude - 37f, Box(folded, V(40, 0), V(13, 10), 4f));
            };
            Painter paint = Icon(gear, CreamTop, CreamBottom);
            paint.Fill(p => Disc(p, 64, 64, 17), Ink);
            return paint.Save("icon_gear", true);
        }

        /// <summary>빨간 버튼 위에 얹는 크림색 X</summary>
        public static Sprite CloseMark() =>
            Icon(p => Mathf.Min(Line(p, 34, 34, 94, 94, 11f), Line(p, 34, 94, 94, 34, 11f)), CreamTop, CreamBottom).Save("icon_close", true);

        public static Sprite Note()
        {
            Func<Vector2, float> note = p => Mathf.Min(Mathf.Min(Disc(p, 40, 32, 16), Disc(p, 88, 40, 16)),
                Mathf.Min(Mathf.Min(Line(p, 51, 34, 51, 92, 5f), Line(p, 99, 42, 99, 100, 5f)), Polygon(p, V(48, 78), V(48, 98), V(102, 108), V(102, 88)) - 2f));
            return Icon(note, Hex(0x9BD4F5), Hex(0x3E8FC4)).Save("icon_music", true);
        }

        public static Sprite Speaker()
        {
            Func<Vector2, float> Wave(float radius) => p =>
            {
                Vector2 d = p - V(58, 64);
                return Mathf.Abs(Mathf.Atan2(d.y, d.x)) > 0.72f ? 99f : Mathf.Abs(d.magnitude - radius) - 4.5f;
            };
            Func<Vector2, float> near = Wave(28f), far = Wave(48f);
            Func<Vector2, float> shape = p => Mathf.Min(Mathf.Min(Box(p, V(26, 64), V(12, 16), 4f), Polygon(p, V(26, 54), V(26, 74), V(62, 102), V(62, 26)) - 2f), Mathf.Min(near(p), far(p)));
            return Icon(shape, Hex(0xFFB36B), Hex(0xE0641E)).Save("icon_sfx", true);
        }

        /// <summary>양옆으로 떨리는 폰</summary>
        public static Sprite Vibrate()
        {
            Func<Vector2, float> marks = p => Mathf.Min(Mathf.Min(Line(p, 22, 44, 22, 84, 5f), Line(p, 106, 44, 106, 84, 5f)), Mathf.Min(Line(p, 8, 54, 8, 74, 4f), Line(p, 120, 54, 120, 74, 4f)));
            Painter paint = Icon(p => Mathf.Min(Box(p, V(64, 64), V(26, 46), 9f), marks(p)), Hex(0xC9F58A), Hex(0x5FAE34));
            paint.Fill(p => Box(p, V(64, 70), V(18, 28), 3f), Hex(0x2F4A1E));
            paint.Fill(p => Disc(p, 64, 28, 4.5f), Hex(0x2F4A1E));
            return paint.Save("icon_haptics", true);
        }

        /// <summary>화질: 반짝이는 별빛</summary>
        public static Sprite Sparkle()
        {
            Func<Vector2, float> Star(float x, float y, float r) => p =>
                Polygon(p, V(x, y + r), V(x + r * .24f, y + r * .24f), V(x + r, y), V(x + r * .24f, y - r * .24f), V(x, y - r), V(x - r * .24f, y - r * .24f), V(x - r, y), V(x - r * .24f, y + r * .24f)) - 2.5f;
            Func<Vector2, float> big = Star(54, 58, 44), small = Star(100, 98, 18);
            return Icon(p => Mathf.Min(big(p), small(p)), Hex(0xFFF0A0), Hex(0xF5B01F)).Save("icon_quality", true);
        }
    }
}
