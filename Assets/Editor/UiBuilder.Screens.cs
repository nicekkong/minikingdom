using System;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.EditorTools
{
    /// <summary>시작, 지도 고르기, 일시정지, 설정, 확인, 결과 화면. 나중에 만든 화면이 위에 놓인다.</summary>
    public static partial class UiBuilder
    {
        const int Brown = 0xA4652E, BrownLip = 0x5E3314, Orange = 0xF2951A, OrangeLip = 0x9A4308, Red = 0xB8402C, RedLip = 0x661A10;
        static readonly Color Dark = new Color(.10f, .045f, .02f);

        static void BuildScreens(GameObject root, UiScreen hud, BattleRunner runner, PlacementController placement, TowerMenu menu)
        {
            StartPanel title = BuildTitle(root.transform);
            MapSelectPanel maps = BuildMaps(root.transform);
            PausePanel pause = BuildPause(root.transform, runner);
            ResultPanel result = BuildResult(root.transform, runner);
            SettingsPanel settings = BuildSettings(root.transform);
            ConfirmDialog confirm = BuildConfirm(root.transform);
            PrefabBuilder.Assign(root.GetComponent<GameFlow>(), ("_runner", runner), ("_placement", placement), ("_menu", menu), ("_hud", hud),
                ("_heroes", root.GetComponent<HeroController>()), ("_rally", root.GetComponent<RallyController>()), ("_boards", UnityEngine.Object.FindAnyObjectByType<BoardSet>()),
                ("_title", title), ("_maps", maps), ("_pause", pause), ("_result", result), ("_settings", settings), ("_confirm", confirm));
            foreach (UiScreen screen in new UiScreen[] { title, maps, pause, result, settings, confirm }) screen.gameObject.SetActive(false);
        }

        // 화면 전체를 덮어 뒤쪽 입력을 막는 그늘과, 안전 영역 안의 내용 자리
        static T Screen<T>(Transform root, string name, Sprite shade, Color tint, out RectTransform content) where T : UiScreen
        {
            RectTransform screen = Stretch(root, name, 0f);
            Image cover = Draw(screen.gameObject, shade);
            cover.color = tint;
            cover.raycastTarget = true;
            RectTransform safe = Stretch(screen, "Safe", 0f);
            safe.gameObject.AddComponent<SafeArea>();
            content = Stretch(safe, "Content", 0f);
            content.gameObject.AddComponent<CanvasGroup>();
            return screen.gameObject.AddComponent<T>();
        }

        static Sprite PanelShade() => UiArt.Shade("shade_panel", .52f, .80f);

        // 제목 띠. 나무 판의 위쪽 가장자리에 걸친다.
        static TMP_Text Header(RectTransform panel, string title, string sprite, int width, int face, int dark, float size = 58f)
        {
            RectTransform ribbon = Area(panel, "Header " + sprite, Top, Centre, new Vector2(0f, 2f), new Vector2(width, 108f));
            Ribbon(ribbon, sprite, face, dark);
            return Label(ribbon, "Title", title, size, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(0f, -3f), new Vector2(width - 160f, 90f), middle: true);
        }

        static void Ribbon(RectTransform at, string sprite, int face, int dark)
        {
            RectTransform cloth = Stretch(at, "Cloth", -UiArt.Margin);
            cloth.offsetMin += new Vector2(0f, -20f); // 뒤로 넘어간 끝이 아래로 처지는 만큼
            Draw(cloth.gameObject, UiArt.Ribbon(sprite, (int)at.sizeDelta.x, (int)at.sizeDelta.y, face, dark));
        }

        // 아이콘과 글이 나란한 큰 버튼
        static UiButton WideButton(Transform parent, string name, Vector2 at, Vector2 size, Sprite skin, Sprite icon, string text, float font, float textWidth)
        {
            UiButton button = Button(parent, name, Centre, at, size, skin, Touch(size));
            const float gap = 18f;
            float picture = icon == null ? 0f : font * 1.25f, total = textWidth + (icon == null ? 0f : picture + gap);
            if (icon != null) Picture(button.transform, "Icon", icon, Centre, new Vector2(-total * 0.5f + picture * 0.5f, 6f), picture);
            Label(button.transform, "Text", text, font, Color.white, TextAlignmentOptions.Center, Centre, new Vector2((total - textWidth) * 0.5f, 6f), new Vector2(textWidth, size.y - 20f), middle: true);
            return button;
        }

        // 아이콘 아래에 글이 있는 버튼
        static UiButton TileButton(Transform parent, string name, Vector2 at, Vector2 size, Sprite skin, Sprite icon, string text)
        {
            UiButton button = Button(parent, name, Centre, at, size, skin, Touch(size));
            Picture(button.transform, "Icon", icon, Centre, new Vector2(0f, size.y * 0.5f - 62f), 76f);
            Label(button.transform, "Text", text, 38f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, -size.y * 0.5f + 46f), new Vector2(size.x - 16f, 50f), middle: true);
            return button;
        }

        // 보이는 크기가 48dp보다 작으면 그만큼만 넓힌다.
        static Vector4 Touch(Vector2 size)
        {
            float x = Mathf.Max(0f, (UiButton.MinTouch - size.x) * 0.5f), y = Mathf.Max(0f, (UiButton.MinTouch - size.y) * 0.5f);
            return new Vector4(x, y, x, y);
        }

        static Sprite Illustration(string name)
        {
            string path = $"{UiArt.PortraitDir}/{name}.png";
            if (!File.Exists(path)) throw new FileNotFoundException("[MK] 화면 그림이 없다. Capture.Illustrations를 먼저 실행한다: " + path);
            return UiArt.ImportSprite(path, Vector4.zero, true);
        }

        // ---- 시작 ----

        static StartPanel BuildTitle(Transform root)
        {
            StartPanel screen = Screen<StartPanel>(root, "Title Screen", UiArt.Shade("shade_title", .22f, .66f), Dark, out RectTransform content);

            RectTransform logo = Area(content, "Logo", Centre, Centre, new Vector2(0f, 108f), new Vector2(1180f, 600f));
            Picture(logo, "Halo", UiArt.Halo(), Centre, new Vector2(0f, 130f), 900f).color = new Color(1f, .88f, .55f, .42f);
            logo.localScale = Vector3.one * 0.95f; // 판 위의 성과 문을 덜 가린다
            Picture(logo, "Archer", Portrait(Core.TowerKind.Archer, Core.Tier.FinalA), Centre, new Vector2(-318f, 158f), 290f);
            Picture(logo, "Catapult", Portrait(Core.TowerKind.Catapult, Core.Tier.BranchA), Centre, new Vector2(318f, 144f), 280f);
            Picture(logo, "Castle", Illustration("Castle"), Centre, new Vector2(0f, 215f), 400f);
            Wood(logo, "Title Sign", Centre, new Vector2(0f, -70f), new Vector2(1120f, 270f), 46, 90, 33);
            Letters(logo, Strings.Title, new Vector2(0f, -62f), 176f);
            RectTransform ribbon = Area(logo, "Tagline Ribbon", Centre, Centre, new Vector2(0f, -222f), new Vector2(500f, 88f));
            Ribbon(ribbon, "ribbon_map", 0xC23A2B, 0x7C1C14);
            Label(ribbon, "Tagline", Strings.Tagline, 48f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, 2f), new Vector2(320f, 70f), middle: true);

            UiButton play = Button(content, "Play", Bottom, new Vector2(0f, 64f), new Vector2(440f, 172f), null, Vector4.zero);
            RectTransform face = Stretch(play.transform, "Face", 0f);
            Image glow = Draw(Stretch(face, "Glow", -56f).gameObject, UiArt.Glow(452, 262));
            Skin(face, UiArt.Plaque("button_play", 440, 172, 40, Orange, OrangeLip));
            Picture(face, "Icon", UiArt.SpeedOne(), Centre, new Vector2(-104f, 7f), 100f);
            Label(face, "Text", Strings.Start, 88f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(52f, 7f), new Vector2(230f, 120f), middle: true);

            // 이어 할 판이 있을 때만 보인다. 시작 버튼 왼쪽에 조금 작게 둔다.
            UiButton resume = Button(content, "Continue", Bottom, new Vector2(-421f, 75f), new Vector2(330f, 150f), UiArt.Plaque("button_continue", 330, 150, 34, 0x5F9E2C, 0x2F5A12), Vector4.zero);
            Picture(resume.transform, "Icon", UiArt.Again(), Centre, new Vector2(-104f, 6f), 66f);
            Label(resume.transform, "Text", Strings.Continue, 54f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(36f, 6f), new Vector2(220f, 100f), middle: true);
            resume.gameObject.SetActive(false);

            UiButton settings = Button(content, "Title Settings", TopRight, new Vector2(-24f, -20f), new Vector2(112f, 112f), UiArt.Plaque("button_gear", 112, 112, 26, Brown, BrownLip), new Vector4(20f, 20f, 20f, 20f));
            Picture(settings.transform, "Icon", UiArt.Gear(), Centre, new Vector2(0f, 5f), 74f);

            Label(content, "Byline", Strings.Byline, 28f, Cream, TextAlignmentOptions.BottomRight, BottomRight, new Vector2(-36f, 24f), new Vector2(360f, 40f));

            PrefabBuilder.Assign(screen, ("_play", play), ("_continue", resume), ("_settings", settings), ("_playPulse", face), ("_glow", glow), ("_logo", logo));
            return screen;
        }

        // 제목 글자. 한 글자씩 완만한 활 모양으로 세우고, 짙은 두께 두 겹 위에 금빛 앞면을 얹는다.
        static void Letters(RectTransform parent, string title, Vector2 at, float size)
        {
            const float bend = 0.00006f, spacing = 6f;
            RectTransform shadow = Area(parent, "Title Shadow", Centre, Centre, at, Vector2.zero);
            RectTransform side = Area(parent, "Title Side", Centre, Centre, at, Vector2.zero);
            RectTransform front = Area(parent, "Title Front", Centre, Centre, at, Vector2.zero);
            float[] widths = title.Select(c => (c == ' ' ? 0.30f : _font.characterLookupTable[c].glyph.metrics.horizontalAdvance / _font.faceInfo.pointSize) * size + spacing).ToArray();
            float x = -widths.Sum() * 0.5f;
            for (int i = 0; i < title.Length; i++)
            {
                float middle = x + widths[i] * 0.5f;
                x += widths[i];
                if (title[i] == ' ') continue;
                // 홀짝으로 조금씩 어긋나게 해 나무 조각을 붙인 느낌을 준다.
                var spot = new Vector2(middle, -bend * middle * middle + (i % 2 == 0 ? 3f : -3f));
                float turn = -middle * 0.006f + (i % 2 == 0 ? 1.6f : -1.6f);
                Letter(shadow, title[i], size, spot + new Vector2(0f, -17f), turn, new Color(.09f, .035f, .012f), _thick);
                Letter(side, title[i], size, spot + new Vector2(0f, -7f), turn, new Color(.50f, .17f, .035f), _thick);
                TMP_Text face = Letter(front, title[i], size, spot, turn, Color.white, _outlined);
                face.enableVertexGradient = true;
                face.colorGradient = new VertexGradient(new Color(1f, .98f, .80f), new Color(1f, .98f, .80f), new Color(1f, .70f, .16f), new Color(1f, .70f, .16f));
            }
        }

        static TMP_Text Letter(RectTransform parent, char letter, float size, Vector2 at, float turn, Color color, Material material)
        {
            TMP_Text text = Label(parent, "Letter", letter.ToString(), size, color, TextAlignmentOptions.Center, Centre, at, Vector2.one * size * 1.2f, middle: true);
            text.fontSharedMaterial = material;
            text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            return text;
        }

        // ---- 지도 고르기 ----

        static MapSelectPanel BuildMaps(Transform root)
        {
            MapSelectPanel screen = Screen<MapSelectPanel>(root, "Map Screen", PanelShade(), Dark, out RectTransform content);
            RectTransform header = Area(content, "Maps Header", Top, Top, new Vector2(0f, -26f), new Vector2(620f, 108f));
            Ribbon(header, "ribbon_maps", 0x3F7FA8, 0x1E4964);
            Label(header, "Title", Strings.ChooseMap, 60f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(0f, -3f), new Vector2(460f, 90f), middle: true);

            UiButton back = Button(content, "Maps Back", TopLeft, new Vector2(28f, -22f), new Vector2(290f, 116f), UiArt.Plaque("button_back", 290, 116, 28, Brown, BrownLip), Touch(new Vector2(290f, 116f)));
            Image arrow = Picture(back.transform, "Icon", UiArt.SpeedOne(), Centre, new Vector2(-96f, 5f), 54f);
            arrow.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // 시작 버튼의 세모를 뒤집어 왼쪽을 가리킨다
            Label(back.transform, "Text", Strings.Back, 46f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(28f, 5f), new Vector2(200f, 80f), middle: true);

            var cards = new UiButton[MapCatalog.All.Count];
            Sprite plaque = UiArt.Plaque("button_map_start", 300, 96, 26, Orange, OrangeLip);
            for (int i = 0; i < cards.Length; i++)
            {
                string id = MapCatalog.All[i].Id;
                float x = (i - (cards.Length - 1) * 0.5f) * 600f;
                UiButton card = Button(content, "Map " + id, Centre, new Vector2(x, -50f), new Vector2(560f, 640f), null, Vector4.zero);
                RectTransform frame = Wood(card.transform, "Map Frame " + i, Centre, Vector2.zero, new Vector2(560f, 640f), 34, 98, 81 + i);
                frame.GetComponent<Image>().raycastTarget = false; // 카드 버튼이 눌린다
                Paper(card.transform, "Paper", Top, new Vector2(0f, -24f), new Vector2(512f, 400f));
                Draw(Area(card.transform, "Picture", Top, Top, new Vector2(0f, -36f), new Vector2(488f, 376f)).gameObject, MapPicture(id));
                Label(card.transform, "Name", Strings.MapName(id), 58f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, -150f), new Vector2(500f, 70f), middle: true);
                Label(card.transform, "Line", Strings.MapLine(id), 32f, new Color(1f, .87f, .60f), TextAlignmentOptions.Center, Centre, new Vector2(0f, -205f), new Vector2(510f, 46f), middle: true);
                RectTransform start = Area(card.transform, "Start", Bottom, Centre, new Vector2(0f, -10f), new Vector2(300f, 96f));
                Skin(start, plaque);
                Picture(start, "Icon", UiArt.SpeedOne(), Centre, new Vector2(-78f, 5f), 54f);
                Label(start, "Text", Strings.Start, 50f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(30f, 5f), new Vector2(160f, 76f), middle: true);
                cards[i] = card;
            }
            PrefabBuilder.Assign(screen, ("_content", content), ("_cards", cards), ("_back", back));
            return screen;
        }

        static Sprite MapPicture(string id)
        {
            string path = $"{UiArt.PortraitDir}/Map_{id}.png";
            if (!File.Exists(path)) throw new FileNotFoundException("[MK] 지도 그림이 없다. Capture.MapPictures를 먼저 실행한다: " + path);
            return UiArt.ImportSprite(path, Vector4.zero, true);
        }

        // ---- 일시정지 ----

        static PausePanel BuildPause(Transform root, BattleRunner runner)
        {
            PausePanel screen = Screen<PausePanel>(root, "Pause Screen", PanelShade(), Dark, out RectTransform content);
            RectTransform panel = Wood(content, "Pause Panel", Centre, new Vector2(0f, -20f), new Vector2(780f, 580f), 34, 97, 41);
            Header(panel, Strings.Paused, "ribbon_panel", 520, 0x3F7FA8, 0x1E4964);
            TMP_Text map = Label(panel, "Map", Strings.MapName(MeadowVillage.Id), 40f, new Color(1f, .87f, .60f), TextAlignmentOptions.Right, Centre, new Vector2(-188f, 186f), new Vector2(260f, 56f), middle: true);
            Picture(panel, "Skull", UiArt.Skull(), Centre, new Vector2(-18f, 188f), 48f);
            TMP_Text progress = Label(panel, "Progress", "", 40f, Cream, TextAlignmentOptions.Left, Centre, new Vector2(146f, 186f), new Vector2(260f, 56f), middle: true);
            UiButton resume = WideButton(panel, "Resume", new Vector2(0f, 68f), new Vector2(690f, 150f), UiArt.Plaque("button_resume", 690, 150, 34, Orange, OrangeLip), UiArt.SpeedOne(), Strings.Resume, 64f, 250f);
            Sprite tile = UiArt.Plaque("button_tile", 218, 190, 30, Brown, BrownLip);
            var size = new Vector2(218f, 190f);
            UiButton restart = TileButton(panel, "Restart", new Vector2(-236f, -140f), size, tile, UiArt.Again(), Strings.Restart);
            UiButton settings = TileButton(panel, "Pause Settings", new Vector2(0f, -140f), size, tile, UiArt.Gear(), Strings.Settings);
            UiButton home = TileButton(panel, "Home", new Vector2(236f, -140f), size, tile, UiArt.Home(), Strings.Home);
            PrefabBuilder.Assign(screen, ("_content", content), ("_shade", screen.GetComponent<Image>()), ("_runner", runner), ("_map", map), ("_progress", progress), ("_resume", resume), ("_restart", restart), ("_settings", settings), ("_home", home));
            return screen;
        }

        // ---- 설정 ----

        static SettingsPanel BuildSettings(Transform root)
        {
            SettingsPanel screen = Screen<SettingsPanel>(root, "Settings Screen", PanelShade(), Dark, out RectTransform content);
            RectTransform panel = Wood(content, "Settings Panel", Centre, new Vector2(0f, -20f), new Vector2(980f, 730f), 34, 104, 52);
            RectTransform card = Paper(panel, "Card", Centre, new Vector2(0f, 5f - 24f), new Vector2(920f, 612f));
            Header(panel, Strings.Settings, "ribbon_panel", 520, 0x3F7FA8, 0x1E4964);

            (Slider music, TMP_Text musicText) = VolumeRow(card, 0, UiArt.Note(), Strings.Music);
            (Slider sfx, TMP_Text sfxText) = VolumeRow(card, 1, UiArt.Speaker(), Strings.Sfx);
            UiSwitch haptics = SwitchRow(card, 2, UiArt.Vibrate(), Strings.Haptics, "Haptics", false);
            UiSwitch quality = SwitchRow(card, 3, UiArt.Sparkle(), Strings.QualityLabel, "Quality", true);
            for (int i = 0; i < 3; i++)
            {
                RectTransform line = Area(card, "Line " + i, Centre, Centre, new Vector2(0f, RowY(i) - 72f), new Vector2(840f, 4f));
                Draw(line.gameObject, UiArt.Halo()).color = new Color(.42f, .26f, .14f, .55f);
            }

            UiButton close = Button(panel, "Close Settings", TopRight, new Vector2(26f, 26f), new Vector2(112f, 112f), UiArt.Plaque("button_close", 112, 112, 30, Red, RedLip), Vector4.one * 18f);
            Picture(close.transform, "Icon", UiArt.CloseMark(), Centre, new Vector2(0f, 6f), 66f);
            PrefabBuilder.Assign(screen, ("_content", content), ("_close", close), ("_music", music), ("_musicText", musicText), ("_sfx", sfx), ("_sfxText", sfxText), ("_haptics", haptics), ("_quality", quality));
            return screen;
        }

        // 줄 간격 144는 누르는 영역의 가장 작은 크기다.
        static float RowY(int row) => 216f - row * UiButton.MinTouch;

        static void RowLabel(RectTransform card, int row, Sprite icon, string text)
        {
            Picture(card, text + " Icon", icon, Centre, new Vector2(-388f, RowY(row)), 78f);
            Label(card, text, text, 46f, PaperInk, TextAlignmentOptions.Left, Centre, new Vector2(-226f, RowY(row)), new Vector2(200f, 64f), outlined: false, middle: true);
        }

        static (Slider, TMP_Text) VolumeRow(RectTransform card, int row, Sprite icon, string text)
        {
            const int width = 420, height = 34;
            RowLabel(card, row, icon, text);
            RectTransform bar = Area(card, text + " Slider", Centre, Centre, new Vector2(78f, RowY(row)), new Vector2(width, height));
            HitArea(bar.gameObject, new Vector4(-44f, -(UiButton.MinTouch - height) * 0.5f, -44f, -(UiButton.MinTouch - height) * 0.5f));
            Draw(Stretch(bar, "Track", 0f).gameObject, UiArt.SliderTrack(width, height));
            Image fill = Draw(Stretch(bar, "Fill", 0f).gameObject, UiArt.SliderFill(width, height));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            Image knob = Picture(bar, "Knob", UiArt.Knob(), Centre, Vector2.zero, 84f);
            var slider = bar.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob.rectTransform;
            slider.SetValueWithoutNotify(0.7f);
            // 슬라이더가 손잡이의 세로 자리를 부모 높이에 맞춰 늘리므로, 높이를 더해 동그랗게 만든다.
            knob.rectTransform.sizeDelta = new Vector2(84f, 84f - height);
            TMP_Text value = Label(card, text + " Value", "", 44f, PaperInk, TextAlignmentOptions.Right, Centre, new Vector2(390f, RowY(row)), new Vector2(90f, 60f), outlined: false, middle: true);
            return (slider, value);
        }

        static UiSwitch SwitchRow(RectTransform card, int row, Sprite icon, string text, string name, bool quality)
        {
            const int width = 216, height = 88;
            RowLabel(card, row, icon, text);
            var size = new Vector2(width, height);
            UiButton button = Button(card, name + " Switch", Centre, new Vector2(326f, RowY(row)), size, null, Touch(size));
            Sprite on = UiArt.SwitchTrack("switch_on", width, height, 0x4E8A22, 0x7FC23E), off = UiArt.SwitchTrack("switch_off", width, height, 0x5B4A3C, 0x8C7863);
            Image track = Draw(Stretch(button.transform, "Track", 0f).gameObject, on);
            TMP_Text label = Label(button.transform, "State", "", 40f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(-38f, 1f), new Vector2(120f, 60f), middle: true);
            Image knob = Picture(button.transform, "Knob", UiArt.Knob(), Centre, new Vector2(64f, 0f), 88f);
            var result = button.gameObject.AddComponent<UiSwitch>();
            PrefabBuilder.Assign(result, ("_knob", knob.rectTransform), ("_track", track), ("_onTrack", on), ("_offTrack", off), ("_label", label), ("_quality", quality));
            return result;
        }

        // ---- 확인 ----

        static ConfirmDialog BuildConfirm(Transform root)
        {
            ConfirmDialog screen = Screen<ConfirmDialog>(root, "Confirm Screen", PanelShade(), Dark, out RectTransform content);
            RectTransform panel = Wood(content, "Confirm Panel", Centre, Vector2.zero, new Vector2(760f, 420f), 34, 105, 64);
            RectTransform card = Paper(panel, "Card", Top, new Vector2(0f, -28f), new Vector2(704f, 198f));
            TMP_Text question = Label(card, "Question", "", 54f, PaperInk, TextAlignmentOptions.Center, Centre, new Vector2(0f, 34f), new Vector2(680f, 74f), outlined: false, middle: true);
            TMP_Text detail = Label(card, "Detail", "", 37f, PaperInkSoft, TextAlignmentOptions.Center, Centre, new Vector2(0f, -38f), new Vector2(680f, 56f), outlined: false, middle: true);
            var size = new Vector2(340f, 132f);
            UiButton no = WideButton(panel, "Confirm No", new Vector2(-182f, -114f), size, UiArt.Plaque("button_no", 340, 132, 30, Brown, BrownLip), null, Strings.Cancel, 52f, 300f);
            UiButton yes = WideButton(panel, "Confirm Yes", new Vector2(182f, -114f), size, UiArt.Plaque("button_yes", 340, 132, 30, Red, RedLip), null, "", 52f, 300f);
            PrefabBuilder.Assign(screen, ("_content", content), ("_question", question), ("_detail", detail), ("_yes", yes), ("_no", no), ("_yesText", yes.GetComponentInChildren<TMP_Text>()));
            return screen;
        }

        // ---- 결과 ----

        static ResultPanel BuildResult(Transform root, BattleRunner runner)
        {
            ResultPanel screen = Screen<ResultPanel>(root, "Result Screen", PanelShade(), Dark, out RectTransform content);
            RectTransform panel = Wood(content, "Result Panel", Centre, new Vector2(0f, -30f), new Vector2(1280f, 690f), 38, 115, 73);

            // 지면 나무 판까지 어두운 보랏빛이 된다.
            RectTransform night = Stretch(panel, "Night", -UiArt.Margin);
            Draw(night.gameObject, panel.Find("Skin").GetComponent<Image>().sprite).color = new Color(.50f, .42f, .62f);

            // 왼쪽: 이기면 금빛 햇살 속의 성, 지면 보랏빛 안개 속의 해골 문
            Vector2 scene = new Vector2(-330f, -14f);
            Image rays = Picture(panel, "Rays", UiArt.Rays(), Centre, scene, 610f);
            rays.color = new Color(1f, .86f, .36f, .95f);
            Image sun = Picture(panel, "Sun", UiArt.Halo(), Centre, scene, 660f);
            sun.color = new Color(1f, .90f, .50f, .80f);
            Image castle = Picture(panel, "Castle", Illustration("Castle_Won"), Centre, scene, 560f);
            Image gloom = Picture(panel, "Gloom", UiArt.Halo(), Centre, scene, 640f);
            gloom.color = new Color(.62f, .40f, .95f, .60f);
            Image gate = Picture(panel, "Gate", Illustration("Gate_Lost"), Centre, scene, 560f);

            // 오른쪽: 한마디, 기록, 버튼
            const float x = 284f;
            RectTransform card = Paper(panel, "Card", Centre, new Vector2(x, 62f), new Vector2(620f, 386f));
            TMP_Text line = Label(card, "Result Line", "", 42f, PaperInk, TextAlignmentOptions.Center, Centre, new Vector2(0f, 138f), new Vector2(590f, 60f), outlined: false, middle: true);
            RectTransform rule = Area(card, "Rule", Centre, Centre, new Vector2(0f, 94f), new Vector2(560f, 4f));
            Draw(rule.gameObject, UiArt.Halo()).color = new Color(.42f, .26f, .14f, .6f);
            (TMP_Text waveLabel, TMP_Text wave) = ResultRow(card, 44f, UiArt.Priorities()[0], Strings.WavesHeld);
            (_, TMP_Text kills) = ResultRow(card, -42f, UiArt.Skull(), Strings.Kills);
            (_, TMP_Text lives) = ResultRow(card, -128f, UiArt.Heart(), Strings.LivesLeft);

            UiButton again = WideButton(panel, "Again", new Vector2(x - 115f, -234f), new Vector2(390f, 150f), UiArt.Plaque("button_again", 390, 150, 34, Orange, OrangeLip), UiArt.Again(), Strings.Restart, 56f, 224f);
            var homeSize = new Vector2(206f, 150f);
            UiButton home = Button(panel, "Result Home", Centre, new Vector2(x + 207f, -234f), homeSize, UiArt.Plaque("button_result_home", 206, 150, 30, Brown, BrownLip), Touch(homeSize));
            Picture(home.transform, "Icon", UiArt.Home(), Centre, new Vector2(0f, 26f), 64f);
            Label(home.transform, "Text", Strings.Home, 36f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, -34f), new Vector2(190f, 48f), middle: true);

            Transform won = Header(panel, Strings.Won, "ribbon_won", 660, 0xE79A16, 0x8C4A06, 76f).transform.parent;
            Transform lost = Header(panel, Strings.Lost, "ribbon_lost", 660, 0x6B4A86, 0x382048, 62f).transform.parent;
            PrefabBuilder.Assign(screen, ("_content", content), ("_runner", runner), ("_rays", rays.rectTransform), ("_line", line), ("_waveLabel", waveLabel), ("_wave", wave), ("_kills", kills), ("_lives", lives),
                ("_again", again), ("_home", home),
                ("_wonOnly", new[] { rays.gameObject, sun.gameObject, castle.gameObject, won.gameObject }), ("_lostOnly", new[] { night.gameObject, gloom.gameObject, gate.gameObject, lost.gameObject }));
            return screen;
        }

        static (TMP_Text label, TMP_Text value) ResultRow(RectTransform card, float y, Sprite icon, string text)
        {
            Picture(card, text + " Icon", icon, Centre, new Vector2(-252f, y), 62f);
            TMP_Text label = Label(card, text, text, 42f, PaperInkSoft, TextAlignmentOptions.Left, Centre, new Vector2(-60f, y), new Vector2(300f, 60f), outlined: false, middle: true);
            TMP_Text value = Label(card, text + " Value", "", 52f, PaperInk, TextAlignmentOptions.Right, Centre, new Vector2(200f, y), new Vector2(160f, 66f), outlined: false, middle: true);
            return (label, value);
        }
    }
}
