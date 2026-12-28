using MiniKingdom.Core;
using MiniKingdom.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.EditorTools
{
    /// <summary>카드를 누르면 그 카드 위에 뜨는 타워 설명 말풍선. 누를 곳이 없어 아래 카드와 판의 입력을 막지 않는다.</summary>
    public static partial class UiBuilder
    {
        const float BubbleWidth = 640f, BubbleHeight = 364f;
        static readonly Color PriceGold = new Color(1f, .87f, .42f);

        // 카드 판과 쪽지보다 나중에 만들어 그 위에 그린다.
        static TowerInfoBubble BuildBubble(GameObject root, RectTransform safe, RectTransform tray, BattleRunner runner, PlacementController placement, TowerMenu menu)
        {
            RectTransform panel = Wood(safe, "Tower Info", Bottom, new Vector2(CardTrayX, 188f), new Vector2(BubbleWidth, BubbleHeight), TowerInfoBubble.CornerRadius, 91, 41);

            // 뾰족한 끝은 판 뒤에서 아래로 나와 카드를 가리킨다.
            RectTransform tail = Area(panel, "Tail", Bottom, Top, new Vector2(0f, 10f), new Vector2(76f, 48f));
            Draw(tail.gameObject, UiArt.BubbleTail(76, 48));
            tail.SetAsFirstSibling();

            TMP_Text name = Label(panel, "Name", "", 44f, Cream, TextAlignmentOptions.Left, TopLeft, new Vector2(34f, -20f), new Vector2(400f, 58f));
            RectTransform priceTag = Area(panel, "Price", TopRight, TopRight, new Vector2(-30f, -21f), new Vector2(150f, 56f));
            Picture(priceTag, "Coin", _coin, new Vector2(0f, .5f), new Vector2(26f, 0f), 48f);
            TMP_Text price = Label(priceTag, "Amount", "", 44f, PriceGold, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(58f, 0f), new Vector2(92f, 56f));

            TMP_Text role = Label(panel, "Role", "", 32f, Cream, TextAlignmentOptions.Left, TopLeft, new Vector2(34f, -84f), new Vector2(572f, 44f));
            Shrink(role, 26f);

            // 능력치는 종이 띠 위에 칸으로 나란히. 칸 수만큼 TowerInfoBubble이 폭을 나눈다.
            RectTransform strip = Area(panel, "Stats", TopLeft, TopLeft, new Vector2(22f, -136f), new Vector2(596f, 104f));
            PaperSkin(strip);
            var stats = new RectTransform[3];
            var labels = new TMP_Text[3];
            var values = new TMP_Text[3];
            for (int i = 0; i < stats.Length; i++)
            {
                stats[i] = Area(strip, "Stat " + (i + 1), new Vector2(0f, .5f), Centre, new Vector2(99f + i * 198f, 0f), new Vector2(198f, 104f));
                labels[i] = Label(stats[i], "Label", "", 28f, PaperInkSoft, TextAlignmentOptions.Center, Top, new Vector2(0f, -10f), new Vector2(184f, 38f), outlined: false);
                Shrink(labels[i], 24f);
                values[i] = Label(stats[i], "Value", "", 38f, PaperInk, TextAlignmentOptions.Center, Bottom, new Vector2(0f, 10f), new Vector2(184f, 50f), outlined: false);
                Shrink(values[i], 28f);
            }

            RectTransform good = Area(panel, "Good Against", TopLeft, TopLeft, new Vector2(34f, -254f), new Vector2(572f, 44f));
            TMP_Text goodLabel = Label(good, "Label", Strings.GoodAgainstLabel, 30f, PriceGold, TextAlignmentOptions.Left, new Vector2(0f, .5f), Vector2.zero, new Vector2(140f, 44f));
            TMP_Text goodText = Label(good, "Text", "", 32f, Cream, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(140f, 0f), new Vector2(432f, 44f));
            Shrink(goodText, 26f);

            RectTransform drag = Area(panel, "Drag Line", TopLeft, TopLeft, new Vector2(34f, -302f), new Vector2(572f, 44f));
            Picture(drag, "Icon", UiArt.DragUp(), new Vector2(0f, .5f), new Vector2(20f, 0f), 46f);
            Label(drag, "Text", Strings.DragToPlace, 32f, Cream, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(52f, 0f), new Vector2(520f, 44f));

            // 금광이나 훈련소가 다 섰으면 끌기 안내 자리에 까닭을 쓴다.
            RectTransform limit = Area(panel, "Limit Line", TopLeft, TopLeft, new Vector2(34f, -302f), new Vector2(572f, 44f));
            Picture(limit, "Cross", UiArt.Cross(), new Vector2(0f, .5f), new Vector2(20f, 0f), 42f);
            TMP_Text limitText = Label(limit, "Text", Strings.Problem(PlacementResult.MineLimit), 32f, new Color(1f, .74f, .66f), TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(52f, 0f), new Vector2(520f, 44f));
            limit.gameObject.SetActive(false);

            foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            TowerInfoBubble bubble = panel.gameObject.AddComponent<TowerInfoBubble>();
            PrefabBuilder.Assign(bubble, ("_runner", runner), ("_placement", placement), ("_menu", menu), ("_root", (RectTransform)root.transform), ("_safeArea", safe),
                ("_tray", tray), ("_tail", tail), ("_name", name), ("_price", price), ("_role", role),
                ("_stats", stats), ("_statLabels", labels), ("_statValues", values),
                ("_goodAgainst", good), ("_goodLabel", goodLabel), ("_goodText", goodText), ("_dragLine", drag.gameObject), ("_limitLine", limit.gameObject), ("_limitText", limitText));
            panel.gameObject.SetActive(false);
            return bubble;
        }

        // 긴 글은 한 줄에 들도록 이 크기까지 줄인다.
        static void Shrink(TMP_Text text, float smallest)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = smallest;
            text.fontSizeMax = text.fontSize;
        }
    }
}
