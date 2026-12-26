using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.EditorTools
{
    public static partial class UiBuilder
    {
        const float HeroButtonSize = 148f, HeroGap = 14f;
        static readonly Vector2 BottomLeft = Vector2.zero;
        static readonly Color HeroPriceGold = new Color(1f, .87f, .42f);

        /// <summary>
        /// 왼쪽 아래(카드 판의 왼쪽)의 영웅 버튼, 그 위의 특수 공격 버튼과 안내 쪽지, 오른쪽 위로 뜨는 영웅 카드 3장, 묘비 위의 남은 초.
        /// 가장 좁은 화면(펼친 접이식)에서도 버튼 줄이 카드 판에 닿지 않는다.
        /// </summary>
        static void BuildHeroes(GameObject root, RectTransform safe, BattleRunner runner, PlacementController placement, Hud hud, TowerMenu menu,
            TowerInfoBubble bubble, RangeRing ring)
        {
            var views = Object.FindAnyObjectByType<BattleViews>();
            var controller = root.GetComponent<HeroController>();
            var size = new Vector2(HeroButtonSize, HeroButtonSize);
            Sprite frame = UiArt.HeroFrame((int)HeroButtonSize, 26);

            // 깃발(부르기 전)과 얼굴(부른 뒤)
            UiButton button = Button(safe, "Hero Button", BottomLeft, new Vector2(HeroGap, 10f), size, UiArt.Plaque("button_hero", 148, 148, 26, 0xA4652E, 0x5E3314), Vector4.zero);
            Image selected = Draw(Stretch(button.transform, "Selected", -UiArt.Margin).gameObject, frame);
            selected.gameObject.SetActive(false);
            RectTransform flag = Stretch(button.transform, "Flag Face", 0f);
            Picture(flag, "Icon", UiArt.HeroFlag(), Centre, new Vector2(0f, 18f), 88f);
            Label(flag, "Label", Strings.Hero, 32f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, -44f), new Vector2(136f, 40f), middle: true);
            RectTransform face = Stretch(button.transform, "Hero Face", 0f);
            Sprite[] faces = HeroCatalog.Kinds.Select(k => HeroPortrait("HeroFace_" + k)).ToArray();
            Image faceImage = Picture(face, "Face", faces[0], Centre, new Vector2(0f, 12f), 116f);
            Picture(face, "Bar", UiArt.HeroBarBack(), Centre, new Vector2(0f, -52f), 0f).rectTransform.sizeDelta = new Vector2(120f, 22f);
            Image fill = Picture(face, "Hp", UiArt.HeroBarFill(), Centre, new Vector2(0f, -52f), 0f);
            fill.rectTransform.sizeDelta = new Vector2(114f, 16f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            RectTransform dead = Stretch(face, "Dead", 0f);
            Picture(dead, "Shade", UiArt.CooldownShade(), Centre, new Vector2(0f, 8f), 128f);
            TMP_Text respawn = Label(dead, "Respawn", "", 44f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, 8f), new Vector2(136f, 60f), middle: true);
            dead.gameObject.SetActive(false);
            face.gameObject.SetActive(false);

            // 특수 공격: 쿨타임이 남은 만큼 어두운 원이 덮고, 다 차면 걷힌다.
            UiButton special = Button(safe, "Hero Special", BottomLeft, new Vector2(HeroGap, 10f + HeroButtonSize + HeroGap), size,
                UiArt.Plaque("button_hero_special", 148, 148, 70, 0xD9822B, 0x7A3A10), Vector4.zero);
            Image aiming = Draw(Stretch(special.transform, "Aiming", -UiArt.Margin).gameObject, UiArt.HeroFrame((int)HeroButtonSize, 70));
            aiming.gameObject.SetActive(false);
            Sprite[] icons = UiArt.HeroSpecials();
            Image icon = Picture(special.transform, "Icon", icons[0], Centre, new Vector2(0f, 6f), 96f);
            Image cooldown = Picture(special.transform, "Cooldown", UiArt.CooldownShade(), Centre, new Vector2(0f, 4f), 128f);
            cooldown.type = Image.Type.Filled;
            cooldown.fillMethod = Image.FillMethod.Radial360;
            cooldown.fillOrigin = (int)Image.Origin360.Top;
            cooldown.fillClockwise = true;
            cooldown.fillAmount = 0f;
            TMP_Text cooldownText = Label(special.transform, "Cooldown Seconds", "", 52f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, 4f), new Vector2(136f, 70f), middle: true);
            cooldownText.gameObject.SetActive(false);
            special.gameObject.SetActive(false);

            // 무엇을 누를지 알려 주는 쪽지. 특수 버튼 위에 뜬다.
            RectTransform note = Paper(safe, "Hero Note", BottomLeft, new Vector2(HeroGap, 10f + (HeroButtonSize + HeroGap) * 2f), new Vector2(360f, 78f));
            Sprite noteFlag = UiArt.HeroFlag();
            Image noteIcon = Picture(note, "Icon", noteFlag, new Vector2(0f, .5f), new Vector2(42f, 0f), 50f);
            TMP_Text noteText = Label(note, "Text", Strings.TapPathToHire, 34f, PaperInk, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(76f, 0f), new Vector2(330f, 60f), outlined: false);
            foreach (Graphic graphic in note.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            note.gameObject.SetActive(false);

            RectTransform cards = BuildHeroCards(safe, out UiButton[] cardButtons, out TMP_Text[] prices);

            // 묘비 위에 띄우는 남은 초. 판 위의 것이라 누를 수 없다.
            RectTransform tag = Area(root.transform, "Hero Grave Tag", Centre, Bottom, Vector2.zero, new Vector2(132f, 66f));
            Skin(tag, UiArt.Plaque("hero_grave_tag", 132, 66, 22, 0x4A3A5A, 0x241A2E));
            TMP_Text graveText = Label(tag, "Grave Seconds", "", 40f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, 4f), new Vector2(124f, 56f), middle: true);
            foreach (Graphic graphic in tag.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            tag.gameObject.SetActive(false);

            PrefabBuilder.Assign(controller, ("_runner", runner), ("_placement", placement), ("_hud", hud), ("_menu", menu), ("_bubble", bubble),
                ("_views", views), ("_camera", Camera.main), ("_ring", ring));
            PrefabBuilder.Assign(root.GetComponent<HeroPanel>(), ("_runner", runner), ("_controller", controller), ("_views", views), ("_camera", Camera.main),
                ("_root", (RectTransform)root.transform),
                ("_button", button), ("_flagFace", flag.gameObject), ("_heroFace", face.gameObject), ("_face", faceImage), ("_faces", faces),
                ("_hpFill", fill), ("_deadShade", dead.gameObject), ("_respawn", respawn), ("_selected", selected.gameObject),
                ("_special", special), ("_specialIcon", icon), ("_specialIcons", icons), ("_cooldown", cooldown), ("_cooldownText", cooldownText), ("_aiming", aiming.gameObject),
                ("_cards", cards), ("_cardButtons", cardButtons), ("_cardPrices", prices),
                ("_note", note), ("_noteText", noteText), ("_noteIcon", noteIcon), ("_noteFlag", noteFlag), ("_graveTag", tag), ("_graveText", graveText));
            PrefabBuilder.Assign(menu, ("_heroes", controller));
            PrefabBuilder.Assign(hud, ("_heroes", controller));
        }

        const float HeroCardWidth = 280f, HeroCardHeight = 300f, HeroCardGap = 12f;

        // 영웅 버튼 줄의 오른쪽, 카드 판 위로 뜬다. 버튼 줄과 카드 판은 가리지 않는다.
        static RectTransform BuildHeroCards(RectTransform safe, out UiButton[] buttons, out TMP_Text[] prices)
        {
            int count = HeroCatalog.Kinds.Count;
            var size = new Vector2(20f * 2f + HeroCardWidth * count + HeroCardGap * (count - 1), 20f + 56f + HeroCardHeight + 20f);
            RectTransform panel = Wood(safe, "Hero Cards", BottomLeft, new Vector2(HeroGap * 2f + HeroButtonSize, 10f + HeroButtonSize + HeroGap), size, 30, 96, 57);
            Label(panel, "Title", Strings.HeroCardsTitle, 40f, Cream, TextAlignmentOptions.Left, TopLeft, new Vector2(30f, -16f), new Vector2(320f, 52f));
            Label(panel, "Only One", Strings.HeroOnlyOne, 28f, new Color(1f, .86f, .66f), TextAlignmentOptions.Right, TopRight, new Vector2(-30f, -24f), new Vector2(480f, 40f));

            buttons = new UiButton[count];
            prices = new TMP_Text[count];
            for (int i = 0; i < count; i++)
            {
                HeroKind kind = HeroCatalog.Kinds[i];
                UiButton card = Button(panel, kind + " Hero", BottomLeft, new Vector2(20f + i * (HeroCardWidth + HeroCardGap), 20f), new Vector2(HeroCardWidth, HeroCardHeight), null, Vector4.zero);
                PaperSkin(card.transform);
                Picture(card.transform, "Picture", HeroPortrait("Hero_" + kind), Centre, new Vector2(50f, 54f), 136f); // 왼쪽 위의 값(바바리안 머리가 가장 가깝다)을 가리지 않게 오른쪽
                RectTransform price = Area(card.transform, "Price", TopLeft, TopLeft, new Vector2(10f, -10f), new Vector2(120f, 48f));
                Picture(price, "Coin", _coin, new Vector2(0f, .5f), new Vector2(22f, 0f), 42f);
                prices[i] = Label(price, "Amount", Strings.Number(HeroCatalog.Cost(kind)), 38f, HeroPriceGold, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(46f, 0f), new Vector2(76f, 48f));
                Label(card.transform, "Name", Strings.HeroName(kind), 36f, PaperInk, TextAlignmentOptions.Center, Centre, new Vector2(0f, -40f), new Vector2(260f, 46f), outlined: false, middle: true);
                TMP_Text line = Label(card.transform, "Line", Strings.HeroLine(kind), 27f, PaperInkSoft, TextAlignmentOptions.Center, Centre, new Vector2(0f, -102f), new Vector2(250f, 72f), outlined: false, middle: true);
                line.textWrappingMode = TextWrappingModes.Normal;
                buttons[i] = card;
            }
            panel.gameObject.SetActive(false);
            return panel;
        }

        static Sprite HeroPortrait(string name)
        {
            string path = $"{UiArt.PortraitDir}/{name}.png";
            if (!File.Exists(path)) throw new FileNotFoundException("[MK] 영웅 그림이 없다. Capture.HeroPortraits를 먼저 실행한다: " + path);
            return UiArt.ImportSprite(path, Vector4.zero, true);
        }
    }
}
