using MiniKingdom.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.EditorTools
{
    /// <summary>전투 효과 가운데 화면에 그리는 것: 웨이브 팻말과 붉은 가장자리. 둘 다 입력을 막지 않는다.</summary>
    public static partial class UiBuilder
    {
        // HUD와 다른 화면보다 뒤, 판보다 앞에 놓인다.
        static void BuildLeakFlash(Transform root)
        {
            RectTransform edge = Stretch(root, "Leak Flash", 0f);
            Draw(edge.gameObject, UiArt.LeakEdge());
            edge.gameObject.AddComponent<LeakFlash>();
            edge.gameObject.SetActive(false);
        }

        // 위쪽 웨이브 판에 매달려 있다. 그 판보다 먼저 만들어 밧줄 끝이 판 뒤로 숨는다.
        static void BuildWaveSign(RectTransform safe)
        {
            RectTransform holder = Area(safe, "Wave Banner", Top, Top, Vector2.zero, new Vector2(460f, 300f));
            RectTransform board = Area(holder, "Board", Top, Top, Vector2.zero, new Vector2(460f, 300f));
            foreach (float x in new[] { -130f, 130f })
            {
                RectTransform rope = Area(board, "Rope", Top, Top, new Vector2(x, -60f), new Vector2(18f, 110f));
                Draw(rope.gameObject, UiArt.Rope());
            }
            RectTransform plank = Area(board, "Plank", Top, Top, new Vector2(0f, -120f), new Vector2(460f, 116f));
            Skin(plank, UiArt.WoodPanel("wood_wave_banner", 460, 116, 28, 58, 33));
            Image carving = Draw(Stretch(plank, "Carving", 12f).gameObject, _carving);
            carving.type = Image.Type.Sliced;
            carving.pixelsPerUnitMultiplier = 1.5f;
            carving.color = new Color(.16f, .07f, .02f, .42f);
            TMP_Text title = Label(plank, "Title", "", 56f, Cream, TextAlignmentOptions.Center, Centre, Vector2.zero, new Vector2(430f, 80f), middle: true);
            RectTransform bonus = Area(plank, "Bonus", Centre, Centre, new Vector2(0f, -29f), new Vector2(200f, 46f));
            Picture(bonus, "Coin", _coin, Centre, new Vector2(-46f, 0f), 40f);
            TMP_Text amount = Label(bonus, "Amount", "", 38f, new Color(1f, .87f, .42f), TextAlignmentOptions.Left, Centre, new Vector2(48f, 0f), new Vector2(130f, 46f), middle: true);
            PrefabBuilder.Assign(holder.gameObject.AddComponent<WaveSign>(), ("_board", board), ("_title", title), ("_bonus", bonus.gameObject), ("_bonusText", amount));
            holder.gameObject.SetActive(false);
        }
    }
}
