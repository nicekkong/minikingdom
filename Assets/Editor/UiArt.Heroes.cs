using System;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    public static partial class UiArt
    {
        /// <summary>영웅 부르기 깃발: 나무 깃대에 끝이 갈라진 파란 깃발과 금빛 별.</summary>
        public static Sprite HeroFlag()
        {
            Func<Vector2, float> pole = p => Line(p, 34, 14, 34, 112, 5f);
            Func<Vector2, float> banner = p => Polygon(p, V(38, 108), V(108, 108), V(90, 84), V(108, 60), V(38, 60)) - 2f;
            Painter paint = Icon(p => Mathf.Min(pole(p), banner(p)), Hex(0x5FA2FF), Hex(0x2554C7));
            paint.Fill(pole, Hex(0xC48A4A));
            paint.Fill(p => Disc(p, 34, 114, 7), Hex(0xFFD54A));
            paint.Fill(p => Star(p, 64, 84, 15f, 6.5f), Hex(0xFFE27A));
            return paint.Save("icon_hero_flag", true);
        }

        /// <summary>특수 공격 아이콘(HeroKind 순서): 함성 방패, 회오리 도끼, 떨어지는 유성.</summary>
        public static Sprite[] HeroSpecials()
        {
            // 도발의 함성: 파란 방패와 양옆으로 퍼지는 함성 줄
            Func<Vector2, float> shield = p => Polygon(p, V(36, 96), V(92, 96), V(92, 62), V(64, 22), V(36, 62));
            Func<Vector2, float> waves = p => Mathf.Min(Mathf.Min(Line(p, 16, 74, 24, 88, 4f), Line(p, 16, 60, 24, 50, 4f)),
                Mathf.Min(Line(p, 112, 74, 104, 88, 4f), Line(p, 112, 60, 104, 50, 4f)));
            Painter shout = Icon(p => Mathf.Min(shield(p), waves(p)), Hex(0x8FC0FF), Hex(0x2F67D8));
            shout.Fill(waves, Hex(0xFFE27A));
            shout.Fill(p => Mathf.Min(Line(p, 64, 36, 64, 86, 5f), Line(p, 46, 72, 82, 72, 5f)), Hex(0xFFE27A));

            // 회오리 도끼: 붉은 자루의 큰 도끼날과 둘러 도는 바람
            Func<Vector2, float> handle = p => Line(p, 40, 22, 82, 102, 5f);
            Func<Vector2, float> blade = p => Mathf.Max(Disc(p, 84, 96, 26), -Disc(p, 64, 112, 18));
            Func<Vector2, float> swirl = p => Mathf.Max(Mathf.Abs(Disc(p, 64, 64, 50)) - 4f, p.x - 64f - (p.y - 64f) * 0.2f);
            Painter whirl = Icon(p => Mathf.Min(Mathf.Min(handle(p), blade(p)), swirl(p)), Hex(0xE9EEF2), Hex(0x9AA6B2));
            whirl.Fill(handle, Hex(0xB44A2A));
            whirl.Fill(swirl, Hex(0xFFB15C));

            // 유성 낙하: 오른쪽 위에서 불꼬리를 끌며 떨어지는 돌. 꼬리는 점점 가늘어지는 불덩이를 이어 그린다.
            Func<Vector2, float> tail = p => Mathf.Min(Mathf.Min(Disc(p, 66, 66, 24), Disc(p, 82, 82, 18)), Mathf.Min(Disc(p, 96, 96, 12), Disc(p, 108, 108, 7)));
            Func<Vector2, float> rock = p => Disc(p, 50, 50, 27);
            Painter meteor = Icon(p => Mathf.Min(tail(p), rock(p)), Hex(0xFFE27A), Hex(0xF0641E));
            meteor.Fill(p => Mathf.Min(Disc(p, 62, 62, 14), Disc(p, 78, 78, 9)), Hex(0xFFF3C0));
            meteor.Fill(rock, p => Color.Lerp(Hex(0x5B3A2A), Hex(0x9A6A4A), p.y / 80f));
            meteor.Fill(p => Disc(p, 42, 42, 7), Hex(0x3A2418));
            meteor.Fill(p => Disc(p, 58, 54, 5), Hex(0x3A2418));
            meteor.Fill(p => Line(p, 36, 62, 44, 70, 3f), new Color(1f, .8f, .5f, .7f));
            return new[] { shout.Save("icon_hero_taunt", true), whirl.Save("icon_hero_whirl", true), meteor.Save("icon_hero_meteor", true) };
        }

        /// <summary>쿨타임이 남은 만큼 둥글게 덮는 어두운 원. 버튼보다 조금 작다.</summary>
        public static Sprite CooldownShade()
        {
            var paint = new Painter(128, 128);
            paint.Fill(p => Disc(p, 64, 64, 62), new Color(.06f, .03f, .01f, .66f));
            return paint.Save("hero_cooldown", true);
        }

        /// <summary>얼굴 버튼의 체력 막대. 바탕은 어두운 홈, 채움은 흰색이라 색은 쓰는 쪽에서 입힌다.</summary>
        public static Sprite HeroBarBack() => Bar("hero_bar_back", Ink, Hex(0x3A2214));

        public static Sprite HeroBarFill() => Bar("hero_bar_fill", Color.white, Color.white);

        static Sprite Bar(string name, Color edge, Color face)
        {
            const int width = 128, height = 24;
            var paint = new Painter(width, height);
            paint.Fill(p => Box(p, V(width * 0.5f, height * 0.5f), V(width * 0.5f, height * 0.5f), 10f), edge);
            paint.Fill(p => Box(p, V(width * 0.5f, height * 0.5f), V(width * 0.5f - 3f, height * 0.5f - 3f), 8f), face);
            return paint.Save(name, false);
        }

        /// <summary>고른 영웅의 얼굴 버튼과 조준 중인 특수 버튼을 두르는 금빛 테. 파일은 사방으로 Margin만큼 더 크다.</summary>
        public static Sprite HeroFrame(int size, int radius) => GoldFrame($"hero_frame_{size}_{radius}", size, size, radius);

        /// <summary>집합 장소를 고르는 동안 타워 메뉴의 집합 장소 버튼을 두르는 같은 금빛 테.</summary>
        public static Sprite RallyFrame(int width, int height, int radius) => GoldFrame($"rally_frame_{width}x{height}_{radius}", width, height, radius);

        static Sprite GoldFrame(string name, int width, int height, int radius)
        {
            var paint = new Painter(width + Margin * 2, height + Margin * 2);
            Vector2 centre = V(paint.Width * 0.5f, paint.Height * 0.5f), half = V(width * 0.5f + 8f, height * 0.5f + 8f);
            paint.Fill(p => Mathf.Abs(Box(p, centre, half, radius + 8f)) - 9f, new Color(1f, .84f, .34f, .45f), 10f);
            paint.Fill(p => Mathf.Abs(Box(p, centre, half, radius + 8f)) - 4.5f, Hex(0xFFE27A));
            return paint.Save(name, false);
        }

        /// <summary>집합 장소 아이콘: 모래 길 위에 꽂은 깃대와 붉은 삼각 깃발, 깃대 아래의 엇갈린 칼.</summary>
        public static Sprite RallyFlag()
        {
            Func<Vector2, float> pole = p => Line(p, 58, 26, 58, 112, 5f);
            Func<Vector2, float> pennant = p => Polygon(p, V(62, 110), V(110, 92), V(62, 74)) - 2f;
            Func<Vector2, float> swords = p => Mathf.Min(Line(p, 30, 22, 54, 58, 4f), Line(p, 98, 22, 74, 58, 4f));
            Func<Vector2, float> ground = p => Box(p, V(64, 24), V(46, 10), 10f);
            Painter paint = Icon(p => Mathf.Min(Mathf.Min(ground(p), pole(p)), Mathf.Min(pennant(p), swords(p))), Hex(0xFF6A5A), Hex(0xC91F2B));
            paint.Fill(ground, Hex(0xE8C27A));
            paint.Fill(swords, Hex(0xDDE4EA));
            paint.Fill(pole, Hex(0xC48A4A));
            paint.Fill(p => Disc(p, 58, 114, 7), Hex(0xFFD54A));
            paint.Fill(p => Line(p, 70, 102, 92, 94, 3f), new Color(1f, 1f, 1f, .55f));
            return paint.Save("icon_rally_flag", true);
        }

        // 다섯 뿔 별
        static float Star(Vector2 p, float x, float y, float outer, float inner)
        {
            var v = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                v[i] = V(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r);
            }
            return Polygon(p, v);
        }
    }
}
