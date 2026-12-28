using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MiniKingdom.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniKingdom.Game.Tests
{
    /// <summary>장면에 붙은 HUD, 카드, 타워 메뉴. 화면 비율은 캔버스와 카메라 크기를 직접 정해 흉내 낸다.</summary>
    public class UiTests
    {
        const float Foldable = 2176f / 1812f; // 펼친 접이식 폰을 가로로 든 것
        static readonly float[] Aspects = { 16f / 9f, 20f / 9f, 4f / 3f, Foldable };

        BattleRunner _runner;
        Hud _hud;
        TowerMenu _menu;
        PlacementController _placement;
        RectTransform _root;
        Camera _camera;
        Vector2 _size; // 캔버스 크기

        [SetUp]
        public void OpenScene()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Meadow.unity");
            _runner = Object.FindAnyObjectByType<BattleRunner>();
            _hud = Object.FindAnyObjectByType<Hud>();
            _menu = Object.FindAnyObjectByType<TowerMenu>();
            _placement = Object.FindAnyObjectByType<PlacementController>();
            _root = (RectTransform)_hud.transform;
            _camera = Camera.main;
        }

        [OneTimeTearDown]
        public void CloseScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        static IEnumerable<string> MapIds => MapCatalog.All.Select(m => m.Id);

        GameFlow Flow => Object.FindAnyObjectByType<GameFlow>();
        BoardSet Boards => Object.FindAnyObjectByType<BoardSet>();

        /// <summary>그 지도로 새 판을 연다. 판과 카메라 틀도 그 지도의 것이 된다.</summary>
        void Use(string mapId)
        {
            Flow.StartBattle(mapId);
            Assert.That(_runner.Map.Id, Is.EqualTo(mapId));
        }

        /// <summary>왼쪽 노치. 펼친 접이식은 화면이 커서 같은 구멍이 차지하는 폭이 작다.</summary>
        static float Notch(float aspect) => aspect < 1.25f ? 40f : 80f;

        void Resize(float aspect, float notch = 0f)
        {
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            Vector2 reference = scaler.referenceResolution;
            _size = new Vector2(reference.y * aspect, reference.y);
            // Expand는 기준보다 좁은 화면에서 폭을 지키고 높이를 늘린다.
            if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand) _size *= Mathf.Max(1f, reference.x / _size.x);
            _root.localScale = Vector3.one;
            _root.sizeDelta = _size;
            foreach (SafeArea area in _root.GetComponentsInChildren<SafeArea>(true)) area.Apply(new Rect(notch, 0f, _size.x - notch, _size.y), _size);
            _camera.aspect = aspect;
            _camera.GetComponent<BattleCamera>().Fit(aspect);
        }

        Rect InCanvas(Component component)
        {
            var rect = (RectTransform)component.transform;
            Vector2 min = _root.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            Vector2 max = _root.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Rect TouchArea(Rect rect, Vector4 padding) =>
            Rect.MinMaxRect(rect.xMin + padding.x, rect.yMin + padding.y, rect.xMax - padding.z, rect.yMax - padding.w);

        T Find<T>(string name) where T : Component => _root.GetComponentsInChildren<T>(true).Single(c => c.name == name);

        Tower Place(TowerKind kind, Vec2 at)
        {
            Assert.That(_runner.Battle.TryPlace(kind, at, out Tower tower), Is.True, $"{at.X}, {at.Y}");
            return tower;
        }

        void Rich() => _runner.Begin(new BattleConfig(_runner.Map, MeadowVillage.CreateBattle().Waves, MeadowVillage.CreateBattle().Enemies, 100000, 20));

        static IEnumerable<Vec2> OpenSpots(Battle battle)
        {
            for (float y = -4.4f; y <= 4.4f; y += 0.15f)
            for (float x = -8f; x <= 8f; x += 0.15f)
                if (battle.CheckPlacement(new Vec2(x, y)) == PlacementResult.Ok) yield return new Vec2(x, y);
        }

        // ---- 모양 ----

        [Test]
        public void All_text_uses_jua()
        {
            TMP_Text[] texts = _root.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(texts.Length, Is.GreaterThan(15));
            foreach (TMP_Text text in texts)
            {
                Assert.That(text.font.name, Is.EqualTo("Jua SDF"), text.name);
                Assert.That(text.fontSharedMaterial.name, Does.StartWith("Jua SDF"), text.name);
            }
            Assert.That(_root.GetComponentsInChildren<Text>(true), Is.Empty, "옛 Text는 쓰지 않는다");
            Assert.That(TMP_Settings.defaultFontAsset.name, Is.EqualTo("Jua SDF"));
        }

        [Test]
        public void Font_already_holds_every_character_of_the_strings()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Jua SDF.asset");
            string text = string.Concat(Regex.Matches(File.ReadAllText("Assets/Game/UI/Strings.cs"), "\"([^\"]*)\"").Select(m => m.Groups[1].Value));
            IEnumerable<char> missing = (text + "0123456789+/.").Where(c => c != '{' && c != '}' && !font.characterLookupTable.ContainsKey(c));
            Assert.That(new string(missing.Distinct().ToArray()), Is.Empty);
        }

        [Test]
        public void No_builtin_ui_sprites()
        {
            foreach (Image image in _root.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == null)
                {
                    bool filledByCode = image.GetComponentInParent<UpgradeOption>(true) != null;
                    Assert.That(image.color.a == 0f || filledByCode, Is.True, $"{image.name}: 그림 없이 보이는 사각형");
                    continue;
                }
                Assert.That(AssetDatabase.GetAssetPath(image.sprite), Does.StartWith("Assets/Art/UI/"), image.name);
            }
        }

        // 화면 밖이나 노치 아래로 나간 부분은 누를 수 없으므로 안전 영역으로 자른 뒤에 잰다.
        [Test]
        public void Buttons_are_at_least_48dp([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            UiButton[] buttons = _root.GetComponentsInChildren<UiButton>(true);
            // HUD 9(카드 6장), 영웅 5(버튼, 특수 공격, 영웅 카드 3장), 타워 메뉴 6(집합 장소 포함), 집합 장소 그만두기 1, 시작 3(이어 하기 포함), 지도 고르기 3, 일시정지 4, 설정 3, 확인 2, 결과 2
            Assert.That(buttons.Length, Is.EqualTo(38));
            foreach (UiButton button in buttons)
            {
                Rect touch = OnScreenTouch(button, safe);
                Assert.That(touch.width, Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), button.name + " 너비");
                Assert.That(touch.height, Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), button.name + " 높이");
            }
            foreach (Slider slider in _root.GetComponentsInChildren<Slider>(true))
                Assert.That(TouchArea(InCanvas(slider), slider.GetComponent<Image>().raycastPadding).height, Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), slider.name);
        }

        // ---- 시작, 일시정지, 설정, 확인, 결과 화면 ----

        [Test]
        public void Screens_fit_on_every_phone([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            string[] maps = MapIds.Select(id => "Map " + id).ToArray();
            foreach (string name in new[] { "Title Sign", "Pause Panel", "Settings Panel", "Confirm Panel", "Result Panel", "Play", "Continue", "Title Settings", "Byline", "Close Settings", "Maps Header", "Maps Back", "Tower Info", "Hero Button", "Hero Special", "Hero Cards", "Hero Note" }.Concat(maps))
            {
                Rect rect = InCanvas(Find<RectTransform>(name));
                Assert.That(rect.xMin >= safe.xMin && rect.xMax <= safe.xMax && rect.yMin >= safe.yMin && rect.yMax <= safe.yMax, Is.True, $"{name} {rect} / {safe}");
            }
        }

        [Test]
        public void Byline_sits_small_in_the_bottom_right_of_the_title([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            TMP_Text byline = Find<TMP_Text>("Byline");
            Rect at = InCanvas(byline);
            Assert.That(byline.text, Is.EqualTo("by nicekkong@gmail.com"));
            Assert.That(byline.GetComponentInParent<StartPanel>(true), Is.Not.Null, "시작 화면에만 나온다");
            Assert.That(byline.raycastTarget, Is.False);
            Assert.That(byline.GetPreferredValues().x, Is.LessThanOrEqualTo(at.width), "글이 자리를 넘치지 않는다");
            Assert.That(at.Overlaps(InCanvas(Find<RectTransform>("Play"))), Is.False);
            Assert.That(at.Overlaps(InCanvas(Find<RectTransform>("Continue"))), Is.False);
        }

        [Test]
        public void Hud_plates_fit_without_overlapping([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            // 영웅 버튼 줄(버튼, 특수 공격, 안내 쪽지)은 왼쪽 아래에서 카드 판과 끌기 안내에 닿지 않는다.
            string[] names = { "Purse", "Wave Sign", "Speed", "Pause", "Card Tray", "Next Wave", "Drag Hint", "Hero Button", "Hero Special", "Hero Note" };
            Rect[] plates = names.Select(n => InCanvas(Find<RectTransform>(n))).ToArray();
            for (int i = 0; i < plates.Length; i++)
            {
                Rect p = plates[i];
                Assert.That(p.xMin >= safe.xMin && p.xMax <= safe.xMax && p.yMin >= safe.yMin && p.yMax <= safe.yMax, Is.True, $"{names[i]} {p} / {safe}");
                for (int j = 0; j < i; j++) Assert.That(p.Overlaps(plates[j]), Is.False, $"{names[i]}, {names[j]}");
            }

            // 카드 6장은 판 안에 한 줄로 서고 서로 겹치지 않는다.
            Rect tray = plates[System.Array.IndexOf(names, "Card Tray")];
            Rect[] cards = TowerCatalog.Kinds.Select(k => InCanvas(Find<RectTransform>(k + " Card"))).ToArray();
            for (int i = 0; i < cards.Length; i++)
            {
                Rect c = cards[i];
                Assert.That(c.xMin >= tray.xMin && c.xMax <= tray.xMax && c.yMin >= tray.yMin && c.yMax <= tray.yMax, Is.True, $"{TowerCatalog.Kinds[i]} 카드 {c} / {tray}");
                if (i > 0) Assert.That(c.xMin, Is.GreaterThanOrEqualTo(cards[i - 1].xMax), "왼쪽에서 오른쪽으로 한 줄");
                Assert.That(c.center.y, Is.EqualTo(cards[0].center.y).Within(0.01f));
            }
        }

        // 훈련소가 여섯째 카드로 붙어도 카드 판은 영웅 버튼과 웨이브 시작 버튼 사이에 들어가고, 카드마다 48dp를 누를 수 있다.
        [Test]
        public void Six_tower_cards_fit_on_every_phone([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            Assert.That(TowerCatalog.Kinds.Count, Is.EqualTo(6));
            Assert.That(TowerCatalog.Kinds.Last(), Is.EqualTo(TowerKind.Barracks), "훈련소는 여섯째 카드");
            Rect Touch(string name)
            {
                var button = Find<UiButton>(name);
                return TouchArea(InCanvas(button), button.targetGraphic.raycastPadding);
            }
            Rect tray = InCanvas(Find<RectTransform>("Card Tray"));
            Rect hero = Touch("Hero Button"), next = Touch("Next Wave");
            Assert.That(tray.xMin, Is.GreaterThan(hero.xMax), "영웅 버튼 오른쪽");
            Assert.That(tray.xMax, Is.LessThan(next.xMin), "웨이브 시작 버튼 왼쪽");
            foreach (TowerKind kind in TowerCatalog.Kinds)
            {
                Rect card = Touch(kind + " Card");
                Assert.That(card.width, Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), kind + " 너비");
                Assert.That(Rect.MinMaxRect(Mathf.Max(card.xMin, safe.xMin), Mathf.Max(card.yMin, safe.yMin), Mathf.Min(card.xMax, safe.xMax), Mathf.Min(card.yMax, safe.yMax)).height,
                    Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), kind + " 높이");
                Assert.That(card.xMin >= safe.xMin && card.xMax <= safe.xMax, Is.True, $"{kind} {card} / {safe}");
                Assert.That(card.Overlaps(hero) || card.Overlaps(next), Is.False, kind + " 카드가 영웅 버튼이나 웨이브 시작 버튼과 겹친다");
            }
            // 웨이브 시작과 다음 웨이브 글은 좁아진 버튼 안에 한 줄로 든다.
            foreach ((string face, string part, string text) in new[] { ("Start Face", "Text", Strings.StartWave), ("Countdown Face", "Title", Strings.NextWave),
                         ("Countdown Face", "Seconds", Strings.Seconds(30)), ("Countdown Face", "Bonus", Strings.Bonus(99)) })
            {
                var label = Find<RectTransform>(face).Find(part).GetComponent<TMP_Text>();
                label.text = text;
                label.ForceMeshUpdate(true);
                Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 0.5f), text);
                Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(28f), text);
            }
        }

        [Test]
        public void Touch_areas_of_one_screen_never_overlap([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            foreach (string screen in new[] { "Safe Area", "Title Screen", "Map Screen", "Pause Screen", "Settings Screen", "Confirm Screen", "Result Screen" })
            {
                UiButton[] buttons = _root.Find(screen).GetComponentsInChildren<UiButton>(true);
                Assert.That(buttons, Is.Not.Empty, screen);
                for (int i = 0; i < buttons.Length; i++)
                for (int j = 0; j < i; j++)
                {
                    // 집합 장소 그만두기와 영웅 카드는 함께 뜨지 않는다(고르기를 시작하면 영웅 카드를 닫고, 영웅 조작이 시작되면 고르기가 끝난다).
                    if (Apart(buttons[i].name, buttons[j].name) || Apart(buttons[j].name, buttons[i].name)) continue;
                    Rect a = TouchArea(InCanvas(buttons[i]), buttons[i].targetGraphic.raycastPadding), b = TouchArea(InCanvas(buttons[j]), buttons[j].targetGraphic.raycastPadding);
                    float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    Assert.That(width > 0.01f && height > 0.01f, Is.False, $"{buttons[i].name}, {buttons[j].name}");
                }
            }
            // 영웅 버튼, 특수 공격, 영웅 카드도 HUD의 다른 버튼과 겹치지 않는다(위에서 함께 쟀다). 카드 판은 영웅 버튼을 가리지 않아 다시 눌러 닫을 수 있다.
            UiButton[] hud = _root.Find("Safe Area").GetComponentsInChildren<UiButton>(true);
            foreach (string name in new[] { "Hero Button", "Hero Special" }.Concat(HeroCatalog.Kinds.Select(k => k + " Hero")))
                Assert.That(hud.Select(b => b.name), Has.Member(name));
            Rect heroButton = TouchArea(InCanvas(Find<UiButton>("Hero Button")), Find<UiButton>("Hero Button").targetGraphic.raycastPadding);
            Assert.That(InCanvas(Find<RectTransform>("Hero Cards")).Overlaps(heroButton), Is.False, "영웅 카드가 영웅 버튼을 가린다");

            // 카드 말풍선은 누를 곳이 아니다. 떠 있어도 아래 카드와 판이 그대로 눌린다.
            Transform bubble = Find<RectTransform>("Tower Info");
            Assert.That(bubble.GetComponentsInChildren<UiButton>(true), Is.Empty);
            Assert.That(bubble.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name), Is.Empty, "Tower Info");
        }

        static bool Apart(string a, string b) => a == "Rally Stop" && b.EndsWith(" Hero");

        [Test]
        public void Title_spells_the_game_name()
        {
            string title = string.Concat(Find<RectTransform>("Title Front").GetComponentsInChildren<TMP_Text>(true).Select(t => t.text));
            Assert.That(title, Is.EqualTo(Strings.Title.Replace(" ", "")));
        }

        [Test]
        public void Longest_messages_fit_their_place()
        {
            void Fits(string name, params string[] contents)
            {
                var text = Find<TextMeshProUGUI>(name);
                foreach (string content in contents)
                    Assert.That(text.GetPreferredValues(content).x, Is.LessThanOrEqualTo(text.rectTransform.rect.width), content);
            }
            string start = Find<RectTransform>("Start Face").Find("Text").GetComponent<TMP_Text>().text;
            Assert.That(start, Is.EqualTo("웨이브 시작"));
            var startText = Find<RectTransform>("Start Face").Find("Text").GetComponent<TMP_Text>();
            Assert.That(startText.GetPreferredValues(start).x, Is.LessThanOrEqualTo(startText.rectTransform.rect.width));
            Fits("Question", Strings.AskRestart, Strings.AskHome, Strings.AskQuit);
            Fits("Detail", Strings.ProgressIsLost, Strings.SeeYou);
            Fits("Result Line", MapIds.Select(Strings.WonLine).Concat(new[] { Strings.WonPerfectly, Strings.LostLine(1), Strings.LostLine(5) }).ToArray());
            Fits("Tagline", Strings.Tagline);
            Fits("Map", MapIds.Select(Strings.MapName).ToArray());
            foreach (string id in MapIds)
            {
                Transform card = Find<RectTransform>("Map " + id);
                foreach ((string part, string text) in new[] { ("Name", Strings.MapName(id)), ("Line", Strings.MapLine(id)) })
                {
                    var label = card.Find(part).GetComponent<TMP_Text>();
                    Assert.That(label.text, Is.EqualTo(text));
                    Assert.That(label.GetPreferredValues(text).x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), text);
                }
            }
        }

        // ---- 지도 ----

        [Test]
        public void Every_map_has_a_korean_name_line_and_win_line()
        {
            Assert.That(MapIds.Select(Strings.MapName), Is.EqualTo(new[] { "초원 마을", "강과 다리" }), "화면에는 MapInfo.Name이 아니라 한국어 이름이 나온다");
            foreach (MapInfo map in MapCatalog.All)
            {
                Assert.That(Strings.MapName(map.Id), Is.Not.EqualTo(map.Id).And.Not.EqualTo(map.Name), map.Id);
                Assert.That(Strings.MapLine(map.Id), Is.Not.Empty.And.Not.EqualTo(map.Id), map.Id);
            }
            Assert.That(MapIds.Select(Strings.MapLine).Distinct().Count(), Is.EqualTo(MapCatalog.All.Count));
            // 받침이 있으면 '을', 없으면 '를'
            Assert.That(Strings.WonLine(MeadowVillage.Id), Is.EqualTo("초원 마을을 지켜 냈어요"));
            Assert.That(Strings.WonLine(RiverBridge.Id), Is.EqualTo("강과 다리를 지켜 냈어요"));
        }

        [Test]
        public void Title_ribbon_shows_the_tagline()
        {
            Assert.That(Find<TMP_Text>("Tagline").text, Is.EqualTo("왕국을 지켜라"));
            Assert.That(Strings.Tagline, Is.EqualTo("왕국을 지켜라"));
        }

        // 지도를 바꾸고 다시 하기를 눌러도, 처음으로 나가도 보이는 판과 전투 지도가 같다.
        [Test]
        public void Board_matches_the_battle_map()
        {
            void Expect(string id, string when)
            {
                Assert.That(_runner.Map.Id, Is.EqualTo(id), when);
                Assert.That(Boards.Shown, Is.EqualTo(id), when);
                foreach (string other in MapIds)
                    Assert.That(Boards.Root(other).activeSelf, Is.EqualTo(other == id), $"{when}: {other}");
                Assert.That(_camera.GetComponent<BattleCamera>().FramePoints, Is.EqualTo(Boards.Frame(id)), when + ": 카메라 틀");
            }
            Expect(MeadowVillage.Id, "저장된 장면");
            Use(RiverBridge.Id);
            Expect(RiverBridge.Id, "강 지도를 고름");
            Assert.That(Flow.Screen, Is.EqualTo(GameScreen.Battle));
            Flow.PlayAgain();
            Expect(RiverBridge.Id, "다시 하기");
            Flow.GoHome();
            Expect(RiverBridge.Id, "처음으로: 시작 화면 뒤에는 마지막에 고른 판");
            Flow.StartBattle();
            Expect(RiverBridge.Id, "같은 지도로 다시 시작");
            Use(MeadowVillage.Id);
            Expect(MeadowVillage.Id, "초원으로 돌아옴");
        }

        // 이어 하기는 저장한 판을 그 지도 위에서 그대로 잇는다. 새 판을 열지 않으므로 저장도 남는다.
        [Test]
        public void Continue_resumes_the_saved_map()
        {
            var battle = new Battle(RiverBridge.CreateBattle());
            Assert.That(battle.TryPlace(TowerKind.Archer, OpenSpots(battle).First(), out _), Is.True);
            battle.StartNextWave();
            for (int i = 0; i < 20000 && battle.State == BattleState.Fighting; i++)
            {
                battle.Tick(0.05f);
                foreach (Enemy enemy in battle.Enemies) battle.Damage(enemy, 9999f);
            }
            BattleSave save = battle.Snapshot(RiverBridge.Id);
            Assert.That(save, Is.Not.Null);
            SaveSlot.Save(save);
            try
            {
                Flow.ContinueBattle();
                Assert.That(Flow.Screen, Is.EqualTo(GameScreen.Battle));
                Assert.That(_runner.Map.Id, Is.EqualTo(RiverBridge.Id));
                Assert.That(Boards.Shown, Is.EqualTo(RiverBridge.Id));
                Assert.That(_runner.Battle.WavesStarted, Is.EqualTo(1));
                Assert.That(_runner.Battle.Towers.Count, Is.EqualTo(1));
                Assert.That(SaveSlot.Has, Is.True, "이어 하기는 저장을 지우지 않는다");
            }
            finally
            {
                SaveSlot.Clear();
            }
        }

        [Test]
        public void Continue_without_a_save_stays_on_the_title()
        {
            SaveSlot.Clear();
            Flow.GoHome();
            Battle before = _runner.Battle;
            Flow.ContinueBattle();
            Assert.That(Flow.Screen, Is.EqualTo(GameScreen.Title));
            Assert.That(_runner.Battle, Is.SameAs(before));
            Assert.That(Find<UiButton>("Continue").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Map_cards_follow_the_catalog_and_show_a_picture()
        {
            var panel = Object.FindAnyObjectByType<MapSelectPanel>(FindObjectsInactive.Include);
            Assert.That(panel.Cards.Count, Is.EqualTo(MapCatalog.All.Count));
            for (int i = 0; i < MapCatalog.All.Count; i++)
            {
                Assert.That(panel.Cards[i].name, Is.EqualTo("Map " + MapCatalog.All[i].Id));
                Image picture = panel.Cards[i].transform.Find("Picture").GetComponent<Image>();
                Assert.That(picture.sprite, Is.Not.Null);
                Assert.That(picture.sprite.name, Is.EqualTo("Map_" + MapCatalog.All[i].Id));
            }
        }

        [Test]
        public void Every_screen_blocks_what_is_behind_it()
        {
            foreach (string name in new[] { "Title Screen", "Pause Screen", "Settings Screen", "Confirm Screen", "Result Screen" })
            {
                var cover = Find<Image>(name);
                Assert.That(cover.raycastTarget, Is.True, name);
                Assert.That(InCanvas(cover).size, Is.EqualTo(_root.rect.size), name);
                Assert.That(cover.transform.GetSiblingIndex(), Is.GreaterThan(Find<RectTransform>("Tower Menu").GetSiblingIndex()), name);
                Assert.That(cover.gameObject.activeSelf, Is.False, name + ": 저장된 장면에서는 닫혀 있다");
            }
        }

        // 메뉴가 화면 구석에 열려도 줄어들지 않아야 한다.
        [Test]
        public void Menu_buttons_keep_their_size_in_the_corners([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            List<Vec2> spots = OpenSpots(_runner.Battle).ToList();
            foreach (Vec2 spot in new[] { spots.First(), spots.Last(), spots.OrderBy(p => p.X).First(), spots.OrderBy(p => p.X).Last() })
            {
                Rich();
                _menu.Open(Place(TowerKind.Archer, spot));
                foreach (UiButton button in Find<RectTransform>("Tower Menu").GetComponentsInChildren<UiButton>(true))
                {
                    Rect touch = OnScreenTouch(button, safe);
                    Assert.That(Mathf.Min(touch.width, touch.height), Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), $"{button.name} {spot.X}, {spot.Y}");
                }
            }
        }

        Rect OnScreenTouch(UiButton button, Rect safe)
        {
            Rect touch = TouchArea(InCanvas(button), button.targetGraphic.raycastPadding);
            return Rect.MinMaxRect(Mathf.Max(touch.xMin, safe.xMin), Mathf.Max(touch.yMin, safe.yMin), Mathf.Min(touch.xMax, safe.xMax), Mathf.Min(touch.yMax, safe.yMax));
        }

        [Test]
        public void Scene_has_one_ui()
        {
            Assert.That(Object.FindObjectsByType<Canvas>().Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>().Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<PlacementController>(FindObjectsInactive.Include).Length, Is.EqualTo(1));
            // 놓을 때, 고른 타워, 고른 영웅과 유성 조준, 집합 범위와 지금의 집합 장소
            Assert.That(Object.FindObjectsByType<RangeRing>(FindObjectsInactive.Include).Length, Is.EqualTo(5));
        }

        [Test]
        public void Hero_cards_show_name_price_and_line([ValueSource(nameof(HeroKinds))] HeroKind kind)
        {
            Transform card = Find<RectTransform>(kind + " Hero");
            TMP_Text[] texts = card.GetComponentsInChildren<TMP_Text>(true);
            string[] shown = texts.Select(t => t.text).ToArray();
            Assert.That(shown, Has.Member(Strings.HeroName(kind)));
            Assert.That(shown, Has.Member(Strings.Number(HeroCatalog.Cost(kind))));
            Assert.That(shown, Has.Member(Strings.HeroLine(kind)));
            Assert.That(card.Find("Picture").GetComponent<Image>().sprite.name, Is.EqualTo("Hero_" + kind), "온몸 그림");
            foreach (TMP_Text text in texts)
            {
                text.ForceMeshUpdate(true);
                Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.5f), text.text);
                Assert.That(text.textBounds.size.y, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 0.5f), text.text);
                Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(24f), text.text + ": 폰에서 읽을 수 있는 크기");
            }
        }

        static IEnumerable<HeroKind> HeroKinds => HeroCatalog.Kinds;

        // 판 위의 영웅 쪽지(묘비 위 남은 초)와 안내 쪽지는 누를 곳이 아니다.
        [Test]
        public void Hero_tags_do_not_catch_taps()
        {
            foreach (string name in new[] { "Hero Grave Tag", "Hero Note" })
                Assert.That(Find<RectTransform>(name).GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name), Is.Empty, name);
        }

        // ---- 자리 ----

        [Test]
        public void Every_open_spot_can_be_reached_with_the_finger([ValueSource(nameof(MapIds))] string map, [ValueSource(nameof(Aspects))] float aspect)
        {
            Use(map);
            Resize(aspect);
            Rect tray = InCanvas(Find<RectTransform>("Card Tray"));
            int count = 0;
            foreach (Vec2 spot in OpenSpots(_runner.Battle))
            {
                count++;
                Vector3 view = _camera.WorldToViewportPoint(new Vector3(spot.X, 0f, spot.Y));
                var finger = new Vector2(view.x, view.y - PlacementController.Lift);
                Assert.That(finger.x, Is.InRange(0f, 1f), $"{spot.X}, {spot.Y}");
                Assert.That(finger.y, Is.InRange(0.03f, 1f), $"{spot.X}, {spot.Y}");
                Assert.That(view.y, Is.LessThan(1f));
                var inCanvas = new Vector2((finger.x - 0.5f) * _size.x, (finger.y - 0.5f) * _size.y);
                Assert.That(tray.Contains(inCanvas), Is.False, $"{spot.X}, {spot.Y}: 손가락이 취소 영역에 놓인다");
            }
            Assert.That(count, Is.GreaterThan(300)); // 강 지도는 물이 자리를 차지해 초원(500여 곳)보다 적다
        }

        // 늘 떠 있는 HUD만 본다. 열린 타워 메뉴는 잠깐 가려도 된다.
        [Test]
        public void Hud_leaves_the_play_area_uncovered([ValueSource(nameof(MapIds))] string map, [ValueSource(nameof(Aspects))] float aspect)
        {
            Use(map);
            Resize(aspect);
            Rect[] plates = new[] { "Purse", "Wave Sign", "Speed", "Pause", "Card Tray", "Next Wave", "Hero Button", "Hero Special" }.Select(n => InCanvas(Find<RectTransform>(n))).ToArray();
            void AssertVisible(Vector3 point, string what)
            {
                Vector3 view = _camera.WorldToViewportPoint(point);
                var at = new Vector2((view.x - 0.5f) * _size.x, (view.y - 0.5f) * _size.y);
                Assert.That(plates.Any(p => p.Contains(at)), Is.False, $"{what} {point}");
            }

            foreach (Vec2 spot in OpenSpots(_runner.Battle)) AssertVisible(new Vector3(spot.X, 0f, spot.Y), "자리");
            MapPath path = _runner.Map.Path;
            for (float d = -RoadShape.EntranceLength; d <= path.Length; d += 0.2f)
            {
                Vector3 centre = RoadShape.PointAt(path, d), along = RoadShape.DirectionAt(path, d);
                Vector3 side = new Vector3(-along.z, 0f, along.x) * _runner.Map.PathHalfWidth;
                foreach (Vector3 at in new[] { centre, centre + side, centre - side }) AssertVisible(at, "길");
            }
            foreach (string part in new[] { "Darkness", "Skull", "Flame", "wall_straight_gate" })
            {
                MeshFilter[] found = GameObject.Find("Entrance").GetComponentsInChildren<MeshFilter>().Where(m => m.GetComponentsInParent<Transform>().Any(t => t.name == part)).ToArray();
                Assert.That(found, Is.Not.Empty, part);
                foreach (MeshFilter mesh in found) AssertMeshVisible(mesh, AssertVisible, "입구");
            }
            foreach (MeshFilter mesh in GameObject.Find("Obstacles").transform.GetChild(0).GetComponentsInChildren<MeshFilter>()) AssertMeshVisible(mesh, AssertVisible, "성");
        }

        static void AssertMeshVisible(MeshFilter mesh, System.Action<Vector3, string> check, string what)
        {
            foreach (Vector3 v in mesh.sharedMesh.vertices) check(mesh.transform.TransformPoint(v), what);
        }

        [Test]
        public void Menu_stays_on_screen_beside_the_tower([ValueSource(nameof(Aspects))] float aspect)
        {
            float notch = Notch(aspect);
            Resize(aspect, notch);
            var panel = Find<RectTransform>("Tower Menu");
            foreach (Vec2 spot in OpenSpots(_runner.Battle).Where((_, i) => i % 23 == 0).ToList())
            {
                Rich();
                Tower tower = Place(TowerKind.Archer, spot);
                _menu.Open(tower);
                Rect menu = InCanvas(panel);
                string where = $"{spot.X}, {spot.Y}";
                Assert.That(menu.xMin, Is.GreaterThanOrEqualTo(-_size.x * 0.5f + notch), where);
                Assert.That(menu.xMax, Is.LessThanOrEqualTo(_size.x * 0.5f), where);
                Assert.That(menu.yMin, Is.GreaterThanOrEqualTo(-_size.y * 0.5f), where);
                Assert.That(menu.yMax, Is.LessThanOrEqualTo(_size.y * 0.5f), where);
                if (aspect < 1.5f) continue; // 태블릿 폭에서는 타워를 조금 가릴 수 있다
                Vector3 view = _camera.WorldToViewportPoint(new Vector3(spot.X, 0.6f, spot.Y));
                Assert.That(menu.Contains(new Vector2((view.x - 0.5f) * _size.x, (view.y - 0.5f) * _size.y)), Is.False, where + ": 메뉴가 타워를 가린다");
            }
        }

        [Test]
        public void Sell_is_only_where_sell_is_drawn()
        {
            UiButton sell = Find<UiButton>("Sell"), priority = Find<UiButton>("Priority");
            Rect sellTouch = TouchArea(InCanvas(sell), sell.targetGraphic.raycastPadding);
            Rect priorityTouch = TouchArea(InCanvas(priority), priority.targetGraphic.raycastPadding);
            foreach (string name in new[] { "Upgrade", "Branch A", "Branch B" })
                Assert.That(sellTouch.Overlaps(InCanvas(Find<UiButton>(name))), Is.False, name);
            Assert.That(sellTouch.Overlaps(priorityTouch), Is.False, "우선순위와 겹친다");
            Assert.That(sellTouch.xMin, Is.GreaterThanOrEqualTo(InCanvas(sell).xMin), "둘 사이 틈은 판매가 아니다");
        }

        // ---- 동작 ----

        [Test]
        public void Five_digit_gold_fits_the_panel()
        {
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 88888, 20));
            _hud.Refresh(0f);
            TMP_Text gold = _root.Find("Safe Area/Purse/Gold/Amount").GetComponent<TMP_Text>();
            Assert.That(gold.text, Is.EqualTo("88888"));
            Assert.That(gold.preferredWidth, Is.LessThanOrEqualTo(gold.rectTransform.rect.width));
            Rect text = InCanvas(gold), panel = InCanvas(_root.Find("Safe Area/Purse"));
            Assert.That(panel.xMax - text.xMax, Is.GreaterThanOrEqualTo(18f));
        }

        [Test]
        public void Hud_follows_the_battle()
        {
            _hud.Refresh(0f);
            Assert.That(Find<TMP_Text>("Lives").text, Is.EqualTo("20"));
            Assert.That(Find<TMP_Text>("Wave").text, Is.EqualTo($"웨이브 1/{MeadowVillage.CreateBattle().Waves.Count}"));
            Assert.That(Find<RectTransform>("Start Face").gameObject.activeInHierarchy, Is.True);

            _runner.Battle.StartNextWave();
            _hud.Refresh(0f);
            Assert.That(Find<UiButton>("Next Wave").gameObject.activeSelf, Is.False, "싸우는 동안에는 부를 수 없다");

            // 적을 바로 없애 웨이브 사이로 간다.
            while (_runner.Battle.State == BattleState.Fighting)
            {
                _runner.Battle.Tick(0.05f);
                foreach (Enemy enemy in _runner.Battle.Enemies) _runner.Battle.Damage(enemy, 9999f);
            }
            _runner.Battle.Tick(3.5f);
            _hud.Refresh(0f);
            Assert.That(Find<RectTransform>("Countdown Face").gameObject.activeInHierarchy, Is.True);
            Assert.That(Find<TMP_Text>("Seconds").text, Is.EqualTo("9초"));
            Assert.That(Find<TMP_Text>("Bonus").text, Is.EqualTo("+" + _runner.Battle.EarlyCallBonus));
        }

        [Test]
        public void Menu_shows_each_step_of_the_tower()
        {
            Rich();
            Tower tower = Place(TowerKind.Archer, new Vec2(-3f, 1.7f));
            _menu.Open(tower);
            AssertOptions("Upgrade");
            _runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced);
            _menu.Refresh();
            AssertOptions("Branch A", "Branch B");
            _runner.Battle.TryUpgrade(tower.Id, Tier.Reinforced, Tier.BranchB);
            _runner.Battle.TryUpgrade(tower.Id, Tier.BranchB, Tier.FinalB);
            _menu.Refresh();
            AssertOptions("Upgrade");
            Assert.That(Find<RectTransform>("Max").gameObject.activeInHierarchy, Is.True);
            Assert.That(Find<UiButton>("Upgrade").interactable, Is.False);
        }

        void AssertOptions(params string[] names) =>
            Assert.That(_root.GetComponentsInChildren<UpgradeOption>(false).Select(o => o.name), Is.EquivalentTo(names));

        // 끝 단계의 진짜 이득은 공격력과 사거리만으로는 보이지 않는다.
        [TestCase(TowerKind.Archer, Tier.BranchA, Tier.FinalA, "화살 수", "3", "5")]
        [TestCase(TowerKind.Catapult, Tier.BranchB, Tier.FinalB, "불 피해", "14", "28")]
        [TestCase(TowerKind.Archer, Tier.BranchB, Tier.FinalB, null, null, null)]
        [TestCase(TowerKind.Catapult, Tier.BranchA, Tier.FinalA, null, null, null)]
        public void Final_upgrade_shows_arrows_and_fire_when_they_change(TowerKind kind, Tier branch, Tier final, string label, string now, string next)
        {
            Rich();
            Tower tower = Place(kind, new Vec2(-3f, 1.7f));
            float Line() => InCanvas(Find<UiButton>("Upgrade").transform.Find("Line")).yMax;
            _menu.Open(tower);
            float plain = Line();
            _runner.Battle.TryUpgrade(tower.Id, Tier.Base, Tier.Reinforced);
            _runner.Battle.TryUpgrade(tower.Id, Tier.Reinforced, branch);
            _menu.Refresh();
            var extra = Find<RectTransform>("Extra Row");
            Assert.That(extra.gameObject.activeInHierarchy, Is.EqualTo(label != null));
            if (label != null)
            {
                Assert.That(extra.GetComponentsInChildren<TMP_Text>().Select(t => t.text), Is.EqualTo(new[] { label, now, next }));
                foreach (TMP_Text text in extra.GetComponentsInChildren<TMP_Text>())
                    Assert.That(text.GetPreferredValues(text.text).x, Is.LessThanOrEqualTo(text.rectTransform.rect.width), text.text);
                Rect[] lines = new[] { "Name", "Line" }.Select(n => Letters(Find<UiButton>("Upgrade").transform.Find(n).GetComponent<TMP_Text>()))
                    .Concat(new[] { "Damage Row", "Range Row", "Extra Row" }.Select(n => Letters(Find<RectTransform>(n).GetComponentInChildren<TMP_Text>()))).Append(InCanvas(Find<UiButton>("Upgrade").transform.Find("Price"))).ToArray();
                for (int i = 1; i < lines.Length; i++) Assert.That(lines[i].yMax, Is.LessThanOrEqualTo(lines[i - 1].yMin), "줄 " + i);
            }
            _runner.Battle.TryUpgrade(tower.Id, branch, final);
            _menu.Refresh();
            Assert.That(extra.gameObject.activeInHierarchy, Is.False, "더 올릴 것이 없다");
            Assert.That(Line(), Is.EqualTo(plain).Within(0.01f), "제자리로 돌아온다");
        }

        // 글자가 실제로 차지하는 자리
        Rect Letters(TMP_Text text)
        {
            text.ForceMeshUpdate(true);
            Bounds b = text.textBounds;
            Vector2 min = _root.InverseTransformPoint(text.transform.TransformPoint(b.min)), max = _root.InverseTransformPoint(text.transform.TransformPoint(b.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // 보고만 있어도 전투 중에는 화면이 꺼지지 않는다.
        [Test]
        public void Screen_stays_on_only_while_a_battle_runs()
        {
            var flow = Object.FindAnyObjectByType<GameFlow>();
            void Expect(int sleep, string when)
            {
                flow.Sync(true);
                Assert.That(Screen.sleepTimeout, Is.EqualTo(sleep), when);
            }
            _runner.Restart();
            Expect(SleepTimeout.SystemSetting, "시작 화면");
            flow.StartBattle();
            Expect(SleepTimeout.NeverSleep, "첫 웨이브 전");
            _runner.Battle.StartNextWave();
            Expect(SleepTimeout.NeverSleep, "싸우는 중");
            _runner.Paused = true;
            Expect(SleepTimeout.SystemSetting, "일시정지");
            _runner.Paused = false;
            Expect(SleepTimeout.NeverSleep, "계속하기");
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 0, 1));
            _runner.Battle.StartNextWave();
            while (!_runner.Finished) _runner.Step(0.1f);
            flow.Step(GameFlow.ResultDelay * 0.5f);
            Assert.That(flow.Screen, Is.EqualTo(GameScreen.Battle));
            Expect(SleepTimeout.NeverSleep, "결과가 뜨기 전");
            flow.Step(GameFlow.ResultDelay);
            Assert.That(flow.Screen, Is.EqualTo(GameScreen.Result));
            Expect(SleepTimeout.SystemSetting, "결과 화면");
        }

        [Test]
        public void Prices_dim_when_gold_runs_out()
        {
            // 궁수 두 기를 사고 나면 업그레이드 값에 1이 모자라게 시작한다.
            int archer = TowerCatalog.Cost(TowerKind.Archer, Tier.Base);
            int reinforce = TowerCatalog.Cost(TowerKind.Archer, Tier.Reinforced);
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, archer * 2 + reinforce - 1, slice.StartLives));
            Tower tower = Place(TowerKind.Archer, new Vec2(-3f, 1.7f));
            _menu.Open(tower);
            var upgrade = Find<UiButton>("Upgrade");
            Assert.That(upgrade.Dimmed, Is.False);
            Place(TowerKind.Archer, new Vec2(0f, 1.7f));
            _menu.Refresh();
            Assert.That(upgrade.Dimmed, Is.True);
            foreach (TowerCard card in _root.GetComponentsInChildren<TowerCard>())
            {
                card.Refresh();
                Assert.That(card.GetComponent<UiButton>().Dimmed, Is.True);
            }
        }

        [Test]
        public void Six_cards_in_catalog_order_with_catalog_prices()
        {
            TowerCard[] cards = _root.GetComponentsInChildren<TowerCard>(true).OrderBy(c => InCanvas(c).xMin).ToArray();
            Assert.That(cards.Select(c => c.Kind), Is.EqualTo(TowerCatalog.Kinds));
            foreach (TowerCard card in cards)
            {
                Assert.That(card.name, Is.EqualTo(card.Kind + " Card"));
                Assert.That(card.transform.Find("Price").GetComponent<TMP_Text>().text, Is.EqualTo(Strings.Number(TowerCatalog.Cost(card.Kind, Tier.Base))));
                Assert.That(card.transform.Find("Picture").GetComponent<Image>().sprite.name, Is.EqualTo(card.Kind + "_Base"));
            }
        }

        // 금광이 다 서 있으면 금광 카드만 흐려지고 끌어도 배치가 시작되지 않는다. 하나를 팔면 다시 된다.
        [Test]
        public void Mine_card_dims_and_refuses_drag_at_the_mine_limit()
        {
            Rich();
            TowerCard mine = _root.GetComponentsInChildren<TowerCard>(true).Single(c => c.Kind == TowerKind.Mine);
            TowerCard archer = _root.GetComponentsInChildren<TowerCard>(true).Single(c => c.Kind == TowerKind.Archer);
            List<Vec2> spots = OpenSpots(_runner.Battle).ToList();
            var mines = new List<Tower>();
            for (int i = 0; i < TowerCatalog.MaxMines; i++)
            {
                mine.Refresh();
                Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.False, $"금광 {i}개");
                Assert.That(_runner.Battle.TryPlace(TowerKind.Mine, spots.First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.Ok), out Tower placed), Is.True);
                mines.Add(placed);
            }
            Assert.That(_runner.Battle.MinesLeft, Is.Zero);
            mine.Refresh();
            archer.Refresh();
            Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.True);
            Assert.That(archer.GetComponent<UiButton>().Dimmed, Is.False);
            var pointer = new PointerEventData(EventSystem.current ?? Object.FindAnyObjectByType<EventSystem>()) { position = new Vector2(Screen.width * 0.5f, 10f) };
            mine.OnBeginDrag(pointer);
            Assert.That(_placement.Active, Is.False, "끌 수 없다");

            Assert.That(_runner.Battle.TrySell(mines[0].Id, out _), Is.True);
            mine.Refresh();
            Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.False, "팔면 다시 지을 수 있다");
        }

        // 잠긴 금광 카드는 금화가 모자란 카드와 달리 자물쇠가 붙고, 자물쇠는 어두워지지 않는다.
        [Test]
        public void Capped_mine_card_wears_a_lock_that_a_poor_card_does_not()
        {
            Rich();
            TowerCard mine = _root.GetComponentsInChildren<TowerCard>(true).Single(c => c.Kind == TowerKind.Mine);
            var badge = mine.transform.Find("Lock");
            Assert.That(badge, Is.Not.Null);
            List<Vec2> spots = OpenSpots(_runner.Battle).ToList();
            var mines = new List<Tower>();
            for (int i = 0; i < TowerCatalog.MaxMines; i++)
            {
                Assert.That(_runner.Battle.TryPlace(TowerKind.Mine, spots.First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.Ok), out Tower placed), Is.True);
                mines.Add(placed);
            }
            mine.Refresh();
            Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.True);
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(badge.GetComponent<Image>().canvasRenderer.GetColor(), Is.EqualTo(Color.white), "자물쇠는 밝게 남는다");
            Assert.That(mine.transform.Find("Picture").GetComponent<Image>().canvasRenderer.GetColor(), Is.Not.EqualTo(Color.white));

            Assert.That(_runner.Battle.TrySell(mines[0].Id, out _), Is.True);
            BattleConfig slice = MeadowVillage.CreateBattle();
            _runner.Begin(new BattleConfig(slice.Map, slice.Waves, slice.Enemies, 0, slice.StartLives));
            mine.Refresh();
            Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.True, "금화가 모자란 카드");
            Assert.That(badge.gameObject.activeSelf, Is.False);
        }

        // Review Focus 5: 훈련소 3채를 다 지으면 훈련소 카드만 흐려지고 자물쇠가 붙으며, 끌어도 배치가 시작되지 않고 까닭을 띄운다. 하나를 팔면 다시 된다.
        [Test]
        public void Barracks_card_dims_at_limit()
        {
            Rich();
            TowerCard barracks = _root.GetComponentsInChildren<TowerCard>(true).Single(c => c.Kind == TowerKind.Barracks);
            TowerCard mine = _root.GetComponentsInChildren<TowerCard>(true).Single(c => c.Kind == TowerKind.Mine);
            List<Vec2> spots = OpenSpots(_runner.Battle).ToList();
            var built = new List<Tower>();
            for (int i = 0; i < TowerCatalog.MaxBarracks; i++)
            {
                barracks.Refresh();
                Assert.That(barracks.GetComponent<UiButton>().Dimmed, Is.False, $"훈련소 {i}채");
                Assert.That(_runner.Battle.TryPlace(TowerKind.Barracks, spots.First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.Ok), out Tower placed), Is.True);
                built.Add(placed);
            }
            Assert.That(_runner.Battle.BarracksLeft, Is.Zero);
            barracks.Refresh();
            mine.Refresh();
            Assert.That(barracks.GetComponent<UiButton>().Dimmed, Is.True);
            Assert.That(barracks.transform.Find("Lock").gameObject.activeSelf, Is.True, "금화가 모자란 것과 다르게 자물쇠");
            Assert.That(mine.GetComponent<UiButton>().Dimmed, Is.False, "금광 카드는 그대로");

            int denied = 0;
            void Count() => denied++;
            _hud.Denied += Count;
            var pointer = new PointerEventData(EventSystem.current ?? Object.FindAnyObjectByType<EventSystem>()) { position = new Vector2(Screen.width * 0.5f, 10f) };
            barracks.OnBeginDrag(pointer);
            _hud.Denied -= Count;
            Assert.That(_placement.Active, Is.False, "끌 수 없다");
            Assert.That(denied, Is.EqualTo(1), "거절 소리");
            _hud.Refresh(0f);
            Transform note = Find<RectTransform>("Limit Note");
            Assert.That(note.gameObject.activeSelf, Is.True, "까닭을 적은 쪽지");
            TMP_Text text = note.Find("Text").GetComponent<TMP_Text>();
            Assert.That(text.text, Is.EqualTo("훈련소는 3개까지예요"));
            Assert.That(text.GetPreferredValues(text.text).x, Is.LessThanOrEqualTo(InCanvas(note).width - 82f), "쪽지 안에 든다");

            Bubble.Toggle(TowerKind.Barracks, CardOf(TowerKind.Barracks));
            Transform limit = Bubble.transform.Find("Limit Line");
            Assert.That(limit.gameObject.activeSelf, Is.True, "말풍선도 한도를 알린다");
            Assert.That(limit.Find("Text").GetComponent<TMP_Text>().text, Is.EqualTo("훈련소는 3개까지예요"));
            Assert.That(Bubble.transform.Find("Drag Line").gameObject.activeSelf, Is.False);
            Bubble.Close();

            Assert.That(_runner.Battle.TrySell(built[0].Id, out _), Is.True);
            barracks.Refresh();
            _hud.Refresh(0f);
            Assert.That(barracks.GetComponent<UiButton>().Dimmed, Is.False, "팔면 다시 지을 수 있다");
            Assert.That(note.gameObject.activeSelf, Is.False, "자리가 나면 쪽지를 지운다");
            barracks.OnBeginDrag(pointer);
            Assert.That(_placement.Active, Is.True, "다시 끌 수 있다");
            _placement.Cancel();
        }

        [Test]
        public void Barracks_bubble_shows_role_line()
        {
            Bubble.Toggle(TowerKind.Barracks, CardOf(TowerKind.Barracks));
            Assert.That(Bubble.transform.Find("Role").GetComponent<TMP_Text>().text, Is.EqualTo("병사 셋이 길을 막고 싸워요"));
            Assert.That(Bubble.transform.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo("훈련소"));
            SoldierStats soldier = SoldierCatalog.Stats(Tier.Base);
            CollectionAssert.AreEqual(new[] { "병사 체력", "공격력", "공격 빠르기" }, TowerInfo.Rows(TowerKind.Barracks).Select(r => r.Label));
            CollectionAssert.AreEqual(new[] { Strings.Stat(soldier.MaxHp), Strings.Stat(soldier.Damage), Strings.PerSecond(1f / soldier.Interval) },
                TowerInfo.Rows(TowerKind.Barracks).Select(r => r.Value));
            Assert.That(Bubble.transform.Find("Limit Line").gameObject.activeSelf, Is.False, "아직 지을 수 있다");
            Assert.That(Strings.TowerName(TowerKind.Barracks, Tier.BranchA), Is.EqualTo("방패병"));
            Assert.That(Strings.TowerName(TowerKind.Barracks, Tier.FinalA), Is.EqualTo("왕실 근위대"));
            Assert.That(Strings.TowerName(TowerKind.Barracks, Tier.BranchB), Is.EqualTo("창병"));
            Assert.That(Strings.TowerName(TowerKind.Barracks, Tier.FinalB), Is.EqualTo("장창 부대"));
        }

        // 우선순위 자리에 훈련소만 '집합 장소' 버튼이 온다. 누르는 영역은 판매와 겹치지 않는다.
        [Test]
        public void Tower_menu_shows_rally_button_only_for_barracks()
        {
            Rich();
            var rally = Find<UiButton>("Rally Button");
            Assert.That(rally.transform.parent, Is.SameAs(Find<RectTransform>("Tower Menu")));
            _menu.Open(Place(TowerKind.Barracks, new Vec2(-3f, 1.7f)));
            Assert.That(rally.gameObject.activeInHierarchy, Is.True);
            Assert.That(Find<UiButton>("Priority").gameObject.activeInHierarchy, Is.False, "병사는 우선순위가 없다");
            Assert.That(Find<UiButton>("Sell").gameObject.activeInHierarchy, Is.True);
            Rect a = TouchArea(InCanvas(rally), rally.targetGraphic.raycastPadding), b = TouchArea(InCanvas(Find<UiButton>("Sell")), Find<UiButton>("Sell").targetGraphic.raycastPadding);
            Assert.That(a.Overlaps(b), Is.False, "판매와 겹치지 않는다");
            foreach (string part in new[] { "Label", "Value" })
            {
                TMP_Text text = rally.transform.Find(part).GetComponent<TMP_Text>();
                foreach (string content in part == "Label" ? new[] { Strings.RallyLabel } : new[] { Strings.Rally })
                {
                    text.text = content;
                    text.ForceMeshUpdate(true);
                    Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.5f), content);
                    Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(24f), content);
                }
            }
            foreach (TowerKind kind in new[] { TowerKind.Archer, TowerKind.Mine, TowerKind.Frost })
            {
                _menu.Open(Place(kind, kind == TowerKind.Archer ? new Vec2(0f, 1.7f) : kind == TowerKind.Mine ? new Vec2(2.2f, -1.0f) : new Vec2(-1.9f, 1.7f)));
                Assert.That(rally.gameObject.activeInHierarchy, Is.False, kind.ToString());
            }
        }

        // R9: 집합 장소를 고르는 동안 메뉴 판은 숨는다. 안내와 그만두기 버튼은 집합 범위 원을 가리지 않는 아래 구석에 뜬다.
        // 누르는 영역은 48dp이고 안전 영역 안이며 카드 판, 영웅 버튼, 웨이브 버튼, 위의 버튼과 겹치지 않는다. 그만두면 판이 돌아온다.
        [Test]
        public void Rally_stop_never_covers_the_ring([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rich();
            var rally = Object.FindAnyObjectByType<RallyController>();
            var stop = Find<UiButton>("Rally Stop");
            RectTransform panel = Find<RectTransform>("Tower Menu");
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            Rect Touch(UiButton button) => TouchArea(InCanvas(button), button.targetGraphic.raycastPadding);
            Rect[] hud = new[] { "Hero Button", "Hero Special", "Next Wave", "Pause", "Speed" }.Select(n => Touch(Find<UiButton>(n)))
                .Append(InCanvas(Find<RectTransform>("Card Tray"))).ToArray();
            Battle battle = _runner.Battle;
            List<Vec2> spots = OpenSpots(battle).Where(p => battle.CheckPlacement(TowerKind.Barracks, p) == PlacementResult.Ok).ToList();
            Assert.That(spots.Count, Is.GreaterThan(100));
            bool left = false, right = false;
            for (int i = 0; i < spots.Count; i += 5)
            {
                Tower tower = Place(TowerKind.Barracks, spots[i]);
                _menu.Open(tower);
                rally.Press(tower);
                Assert.That(rally.Active, Is.True);
                rally.Refresh();
                Assert.That(panel.gameObject.activeSelf, Is.False, "고르는 동안 메뉴 판은 숨는다");
                Assert.That(stop.gameObject.activeInHierarchy, Is.True);
                Rect bar = Touch(stop);
                string at = $"{spots[i].X:0.00}, {spots[i].Y:0.00}";
                Assert.That(bar.height, Is.GreaterThanOrEqualTo(UiButton.MinTouch - 0.01f), at);
                Assert.That(bar.xMin >= safe.xMin - 0.01f && bar.xMax <= safe.xMax + 0.01f && bar.yMin >= safe.yMin - 0.01f && bar.yMax <= safe.yMax + 0.01f, Is.True, at + ": 안전 영역 안");
                foreach (Rect other in hud) Assert.That(bar.Overlaps(other), Is.False, at + ": HUD 버튼과 겹친다");
                // 원(땅 위의 원이 화면에 비친 모양)의 어느 점도 버튼 아래에 없고, 버튼이 원 안에 들지도 않는다.
                var ring = new Vector2[64];
                for (int k = 0; k < ring.Length; k++)
                {
                    float a = k * Mathf.PI * 2f / ring.Length;
                    Vector3 view = _camera.WorldToViewportPoint(new Vector3(tower.Position.X + Mathf.Cos(a) * SoldierCatalog.RallyRange, 0f, tower.Position.Y + Mathf.Sin(a) * SoldierCatalog.RallyRange));
                    ring[k] = new Vector2((view.x - 0.5f) * _size.x, (view.y - 0.5f) * _size.y);
                    Assert.That(bar.Contains(ring[k]), Is.False, at + ": 그만두기 버튼이 원을 가린다");
                }
                Assert.That(Inside(ring, bar.center), Is.False, at + ": 그만두기 버튼이 원 안에 있다");
                if (bar.center.x < 0f) left = true;
                else right = true;
                rally.Cancel();
                Assert.That(panel.gameObject.activeSelf && !stop.gameObject.activeSelf, Is.True, "그만두면 메뉴 판이 돌아온다");
                Assert.That(_menu.Tower, Is.SameAs(tower));
                _menu.Close();
                Assert.That(battle.TrySell(tower.Id, out _), Is.True);
            }
            Assert.That(left && right, Is.True, "탑의 반대쪽 구석을 쓴다");
        }

        static bool Inside(Vector2[] polygon, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (polygon[i].y > point.y != polygon[j].y > point.y
                    && point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        [Test]
        public void Menu_closes_when_the_battle_restarts()
        {
            _menu.Open(Place(TowerKind.Archer, new Vec2(-3f, 1.7f)));
            _runner.Restart();
            _menu.Refresh();
            Assert.That(_menu.IsOpen, Is.False);
            Assert.That(Find<RectTransform>("Tower Menu").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Menu_closes_when_its_tower_is_gone()
        {
            Tower tower = Place(TowerKind.Archer, new Vec2(-3f, 1.7f));
            _menu.Open(tower);
            Assert.That(_runner.Battle.TrySell(tower.Id, out _), Is.True);
            _menu.Refresh();
            Assert.That(_menu.IsOpen, Is.False);
        }

        [Test]
        public void Next_wave_waits_while_paused()
        {
            _runner.Restart(); // 편집 모드에서는 Awake가 없다. 처음 시작하면 멈춤이 풀리므로 먼저 시작한다.
            _runner.Paused = true;
            _hud.Refresh(0f);
            _hud.CallNextWave();
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Preparing));
            Assert.That(Find<UiButton>("Next Wave").Dimmed, Is.True);
            _runner.Paused = false;
            _hud.Refresh(0f);
            Assert.That(Find<UiButton>("Next Wave").Dimmed, Is.False);
            _hud.CallNextWave();
            Assert.That(_runner.Battle.State, Is.EqualTo(BattleState.Fighting));
        }

        [Test]
        public void Tap_picks_the_nearest_tower_and_empty_ground_closes()
        {
            Tower left = Place(TowerKind.Archer, new Vec2(-3f, 1.7f));
            Tower right = Place(TowerKind.Archer, new Vec2(-1.9f, 1.7f));
            Vector2 Screen(float x, float y) => _camera.WorldToScreenPoint(new Vector3(x, 0.5f, y));
            _menu.Tap(Screen(-2.8f, 1.7f));
            Assert.That(_menu.Tower, Is.SameAs(left));
            _menu.Tap(Screen(-2.1f, 1.7f));
            Assert.That(_menu.Tower, Is.SameAs(right));
            _menu.Tap(Screen(3f, -1.2f));
            Assert.That(_menu.IsOpen, Is.False);
        }

        [Test]
        public void Preview_looks_different_where_building_is_impossible()
        {
            var ring = Object.FindObjectsByType<RangeRing>(FindObjectsInactive.Include).Single(r => r.name == "Placement Range");
            var tag = Find<RectTransform>("Placement Tag").gameObject;
            _placement.Begin(TowerKind.Archer);
            _placement.Move(new Vec2(-3f, 1.7f));
            Assert.That(ring.Visible && ring.Look == RingLook.Valid, Is.True);
            Assert.That(tag.activeSelf, Is.False);
            _placement.Move(new Vec2(0f, 0f));
            Assert.That(ring.Look, Is.EqualTo(RingLook.Invalid));
            Assert.That(tag.activeSelf, Is.True);
            Transform ghosts = _placement.transform;
            _placement.Begin(TowerKind.Catapult);
            _placement.Move(new Vec2(-3f, 1.7f));
            Assert.That(ghosts.Cast<Transform>().Count(t => t.name.StartsWith("Ghost") && t.gameObject.activeSelf), Is.EqualTo(1));
            _placement.Cancel();
            Assert.That(ghosts.Cast<Transform>().Any(t => t.gameObject.activeSelf), Is.False);
        }

        // ---- 카드 설명 말풍선 ----

        TowerInfoBubble Bubble => Find<TowerInfoBubble>("Tower Info");

        RectTransform CardOf(TowerKind kind) => Find<RectTransform>(kind + " Card");

        static IEnumerable<TowerKind> Kinds => TowerCatalog.Kinds;

        // 가장 왼쪽(궁수)과 가장 오른쪽(훈련소) 카드도 좁은 화면 밖으로 나가지 않는다. 판만 밀리고 화살표는 카드를 가리킨다.
        [Test]
        public void Bubble_fits_over_every_card([ValueSource(nameof(Aspects))] float aspect)
        {
            Resize(aspect, Notch(aspect));
            Rect safe = InCanvas(Object.FindAnyObjectByType<SafeArea>());
            string[] names = { "Purse", "Wave Sign", "Speed", "Pause", "Next Wave", "Card Tray" };
            Rect[] plates = names.Select(n => InCanvas(Find<RectTransform>(n))).ToArray();
            TowerInfoBubble bubble = Bubble;
            foreach (TowerKind kind in TowerCatalog.Kinds)
            {
                bubble.Toggle(kind, CardOf(kind));
                Assert.That(bubble.Shown, Is.EqualTo(kind));
                Rect panel = InCanvas(bubble), tail = InCanvas(bubble.transform.Find("Tail")), card = InCanvas(CardOf(kind));
                foreach ((string part, Rect r) in new[] { ("판", panel), ("화살표", tail) })
                {
                    Assert.That(r.xMin >= safe.xMin && r.xMax <= safe.xMax && r.yMin >= safe.yMin && r.yMax <= safe.yMax, Is.True, $"{kind} {part} {r} / {safe}");
                    for (int i = 0; i < plates.Length; i++) Assert.That(r.Overlaps(plates[i]), Is.False, $"{kind} {part}, {names[i]}");
                }
                Assert.That(tail.center.x, Is.InRange(card.xMin, card.xMax), $"{kind}: 화살표 끝이 카드를 가리킨다");
                Assert.That(tail.yMax, Is.GreaterThan(panel.yMin), "화살표는 판에 붙어 있다");
                Assert.That(tail.xMin - panel.xMin, Is.GreaterThanOrEqualTo(30f), "둥근 모서리에 걸리지 않는다");
                Assert.That(panel.xMax - tail.xMax, Is.GreaterThanOrEqualTo(30f), "둥근 모서리에 걸리지 않는다");
            }
            TowerKind last = TowerCatalog.Kinds.Last();
            bubble.Toggle(last, CardOf(last));
            Assert.That(bubble.IsOpen, Is.False, "같은 카드를 다시 누르면 닫힌다");
        }

        [Test]
        public void Bubble_shows_name_price_role_rows_and_good_against([ValueSource(nameof(Kinds))] TowerKind kind)
        {
            TowerInfoBubble bubble = Bubble;
            bubble.Toggle(kind, CardOf(kind));
            TMP_Text[] texts = bubble.GetComponentsInChildren<TMP_Text>(false);
            string[] shown = texts.Select(t => t.text).ToArray();
            var expected = new List<string>
            {
                Strings.TowerName(kind, Tier.Base), Strings.Number(TowerCatalog.Cost(kind, Tier.Base)), Strings.TowerRole(kind), Strings.GoodAgainst(kind), Strings.DragToPlace,
            };
            foreach (TowerInfo.Row row in TowerInfo.Rows(kind)) expected.AddRange(new[] { row.Label, row.Value });
            foreach (string text in expected) Assert.That(shown, Has.Member(text));
            Assert.That(shown, Has.No.Member(Strings.Problem(PlacementResult.MineLimit)), "금광이 남아 있으면 한도 줄은 없다");
            // 금광은 공격하지 않으므로 "좋은 상대" 이름표가 없다.
            Assert.That(bubble.transform.Find("Good Against/Label").gameObject.activeSelf, Is.EqualTo(kind != TowerKind.Mine), "좋은 상대 이름표");
            // 능력치 줄 수를 넘는 칸은 숨긴다.
            for (int i = 0; i < 3; i++)
                Assert.That(bubble.transform.Find("Stats/Stat " + (i + 1)).gameObject.activeSelf, Is.EqualTo(i < TowerInfo.Rows(kind).Count), $"능력치 칸 {i + 1}");
            foreach (TMP_Text text in texts)
            {
                text.ForceMeshUpdate(true);
                Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.5f), text.text);
                Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(24f), text.text + ": 폰에서 읽을 수 있는 크기");
            }
        }

        // ---- 새 타워 ----

        static IEnumerable<(TowerKind kind, Tier tier)> Steps =>
            from kind in TowerCatalog.Kinds from Tier tier in System.Enum.GetValues(typeof(Tier)) select (kind, tier);

        Tower Build(TowerKind kind, Vec2 at, Tier tier)
        {
            Tower tower = Place(kind, at);
            foreach (Tier step in new[] { Tier.Reinforced, tier == Tier.FinalA || tier == Tier.BranchA ? Tier.BranchA : Tier.BranchB, tier })
                if (tower.Tier != tier) _runner.Battle.TryUpgrade(tower.Id, tower.Tier, step);
            Assert.That(tower.Tier, Is.EqualTo(tier));
            return tower;
        }

        [Test]
        public void Every_step_of_every_tower_has_its_own_name_and_line()
        {
            Assert.That(Steps.Select(s => Strings.TowerName(s.kind, s.tier)).Distinct().Count(), Is.EqualTo(36));
            Assert.That(Steps.Select(s => Strings.TowerLine(s.kind, s.tier)).Distinct().Count(), Is.EqualTo(36));
            // 갈래는 기준 설계의 이름을 쓴다.
            Assert.That(Strings.TowerName(TowerKind.Magic, Tier.BranchA), Does.Contain("연쇄 번개"));
            Assert.That(Strings.TowerName(TowerKind.Magic, Tier.BranchB), Does.Contain("파멸 광선"));
            Assert.That(Strings.TowerName(TowerKind.Frost, Tier.BranchA), Does.Contain("빙결"));
            Assert.That(Strings.TowerName(TowerKind.Frost, Tier.BranchB), Does.Contain("한파"));
            Assert.That(Strings.TowerName(TowerKind.Mine, Tier.BranchA), Does.Contain("깊은 갱도"));
            Assert.That(Strings.TowerName(TowerKind.Mine, Tier.BranchB), Does.Contain("현상금"));
        }

        [Test]
        public void Names_and_lines_fit_every_card()
        {
            void Fits(TMP_Text text, string content) =>
                Assert.That(text.GetPreferredValues(content).x, Is.LessThanOrEqualTo(text.rectTransform.rect.width), content);
            Transform single = Find<UiButton>("Upgrade").transform, branch = Find<UiButton>("Branch A").transform;
            TMP_Text title = Find<RectTransform>("Tower Menu").Find("Title").GetComponent<TMP_Text>();
            foreach ((TowerKind kind, Tier tier) in Steps)
            {
                string name = Strings.TowerName(kind, tier), line = Strings.TowerLine(kind, tier);
                Fits(title, name);
                foreach (Transform card in new[] { single, branch })
                {
                    Fits(card.Find("Name").GetComponent<TMP_Text>(), name);
                    Fits(card.Find("Line").GetComponent<TMP_Text>(), line);
                }
            }
        }

        // 바뀌는 능력치만 보인다. 공격하는 타워는 v0.1처럼 공격력과 사거리를 늘 보이고, 셋째 줄은 바뀔 때만 나온다.
        [TestCase(TowerKind.Magic, Tier.BranchA, Tier.FinalA, "공격력 20 34|사거리 3.5 3.8|튀는 수 3 5")]
        [TestCase(TowerKind.Magic, Tier.BranchB, Tier.FinalB, "공격력 20 24|사거리 3.6 4")]
        [TestCase(TowerKind.Frost, Tier.Base, Tier.Reinforced, "공격력 2 3|사거리 2.6 3|감속 35% 45%")]
        [TestCase(TowerKind.Frost, Tier.BranchA, Tier.FinalA, "공격력 3 4|사거리 3 3.3|얼림 0.8초 1.2초")]
        [TestCase(TowerKind.Frost, Tier.BranchB, Tier.FinalB, "공격력 3 4|사거리 3 3.3|추가 피해 20% 40%")]
        [TestCase(TowerKind.Mine, Tier.Base, Tier.Reinforced, "웨이브 금화 25 40")]
        [TestCase(TowerKind.Mine, Tier.BranchA, Tier.FinalA, "웨이브 금화 60 95")]
        [TestCase(TowerKind.Mine, Tier.BranchB, Tier.FinalB, "웨이브 금화 45 60|현상금 2 4|사거리 3 3.2")]
        [TestCase(TowerKind.Barracks, Tier.Base, Tier.Reinforced, "병사 체력 50 90|공격력 4 7")]
        [TestCase(TowerKind.Barracks, Tier.BranchA, Tier.FinalA, "병사 체력 150 200|공격력 6 8")]
        [TestCase(TowerKind.Barracks, Tier.BranchB, Tier.FinalB, "병사 체력 100 130|공격력 12 20|방패 뚫기 50% 60%")]
        public void Menu_shows_the_stats_that_change(TowerKind kind, Tier from, Tier to, string rows)
        {
            Rich();
            _menu.Open(Build(kind, new Vec2(-3f, 1.7f), from));
            Assert.That(Find<UiButton>("Upgrade").GetComponent<UpgradeOption>().Tier, Is.EqualTo(to));
            string[] shown = new[] { "Damage Row", "Range Row", "Extra Row" }.Select(Find<RectTransform>).Where(r => r.gameObject.activeInHierarchy)
                .Select(r => string.Join(" ", new[] { "Label", "Now", "Next" }.Select(n => r.Find(n).GetComponent<TMP_Text>().text))).ToArray();
            Assert.That(string.Join("|", shown), Is.EqualTo(rows));
            foreach (string name in new[] { "Damage Row", "Range Row", "Extra Row" })
            foreach (TMP_Text text in Find<RectTransform>(name).GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate(true);
                Assert.That(text.isTextOverflowing, Is.False, text.text);
                Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.5f), text.text);
            }
        }

        // 금광과 서리 탑은 겨누지 않으므로 우선순위가 없고, 금광의 사거리는 현상금 갈래에만 있다.
        [Test]
        public void Mine_menu_has_no_priority_and_a_ring_only_for_bounty()
        {
            Rich();
            var ring = Object.FindObjectsByType<RangeRing>(FindObjectsInactive.Include).Single(r => r.name == "Selected Range");
            Tower mine = Build(TowerKind.Mine, new Vec2(-3f, 1.7f), Tier.Reinforced);
            _menu.Open(mine);
            Assert.That(Find<UiButton>("Priority").gameObject.activeInHierarchy, Is.False);
            Assert.That(Find<UiButton>("Sell").gameObject.activeInHierarchy, Is.True);
            Assert.That(ring.Visible, Is.False);
            _runner.Battle.TryUpgrade(mine.Id, Tier.Reinforced, Tier.BranchA);
            _menu.Refresh();
            Assert.That(ring.Visible, Is.False);
            _menu.Open(Build(TowerKind.Mine, new Vec2(0f, 1.7f), Tier.BranchB));
            Assert.That(ring.Visible, Is.True);
            // 서리 파동은 사거리 안의 모두에게 닿으므로 우선순위가 쓸모없다(R17).
            _menu.Open(Place(TowerKind.Frost, new Vec2(-1.9f, 1.7f)));
            Assert.That(Find<UiButton>("Priority").gameObject.activeInHierarchy, Is.False);
            Assert.That(ring.Visible, Is.True);
            _menu.Open(Place(TowerKind.Magic, new Vec2(2.2f, -1.0f)));
            Assert.That(Find<UiButton>("Priority").gameObject.activeInHierarchy, Is.True);
        }

        [Test]
        public void Every_kind_has_a_preview()
        {
            Transform ghosts = _placement.transform;
            foreach (TowerKind kind in TowerCatalog.Kinds)
            {
                _placement.Begin(kind);
                _placement.Move(new Vec2(-3f, 1.7f));
                Assert.That(ghosts.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("Ghost")).Select(t => t.name), Is.EqualTo(new[] { $"Ghost {kind}_Base" }));
            }
            _placement.Cancel();
        }

        [Test]
        public void Preview_names_water_and_the_mine_limit()
        {
            TMP_Text tag = Find<RectTransform>("Placement Tag").GetComponentInChildren<TMP_Text>(true);
            BattleConfig river = RiverBridge.CreateBattle();
            _runner.Begin(new BattleConfig(river.Map, river.Waves, river.Enemies, 100000, 20));
            Vec2 water = Enumerable.Range(0, 200).Select(i => new Vec2(-8f + i * 0.08f, 0f)).First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.InWater);
            _placement.Begin(TowerKind.Archer);
            _placement.Move(water);
            Assert.That(_placement.Result, Is.EqualTo(PlacementResult.InWater));
            Assert.That(tag.text, Is.EqualTo("물 위예요"));

            Rich();
            List<Vec2> spots = OpenSpots(_runner.Battle).ToList();
            for (int i = 0; i < TowerCatalog.MaxMines; i++)
                Assert.That(_runner.Battle.TryPlace(TowerKind.Mine, spots.First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.Ok), out _), Is.True);
            Vec2 open = spots.First(v => _runner.Battle.CheckPlacement(v) == PlacementResult.Ok);
            _placement.Begin(TowerKind.Mine);
            _placement.Move(open);
            Assert.That(_placement.Result, Is.EqualTo(PlacementResult.MineLimit));
            Assert.That(tag.text, Is.EqualTo("금광은 3개까지예요"));
            _placement.Begin(TowerKind.Archer);
            _placement.Move(open);
            Assert.That(_placement.Valid, Is.True, "다른 타워는 그 자리에 놓을 수 있다");
            _placement.Cancel();
        }
    }
}
