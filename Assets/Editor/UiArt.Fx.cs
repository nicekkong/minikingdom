using UnityEngine;

namespace MiniKingdom.EditorTools
{
    public static partial class UiArt
    {
        /// <summary>화면 가장자리만 붉은 그림. 가운데는 완전히 비어 있다.</summary>
        public static Sprite LeakEdge()
        {
            const int width = 256, height = 144;
            var paint = new Painter(width, height);
            paint.Fill(_ => -1f, p =>
            {
                // 모서리가 둥근 창의 바깥쪽이 붉다.
                float d = Box(p, V(width * 0.5f, height * 0.5f), V(width * 0.5f, height * 0.5f), 30f);
                float k = Mathf.Clamp01(1f + d / 27f);
                return new Color(.86f, .07f, .04f, 0.85f * k * k);
            });
            return paint.Save("leak_edge", false);
        }

        public static Sprite Rope()
        {
            const int width = 18, height = 110;
            var paint = new Painter(width, height);
            paint.Fill(p => Mathf.Abs(p.x - width * 0.5f) - 7f, Ink);
            paint.Fill(p => Mathf.Abs(p.x - width * 0.5f) - 4.5f, p =>
            {
                float strand = Mathf.Repeat((p.y + p.x * 1.1f) / 14f, 1f);
                return Shade(Hex(0xD9B376), Mathf.Lerp(0.62f, 1.08f, Mathf.Sin(strand * Mathf.PI)));
            });
            return paint.Save("rope", false);
        }
    }
}
