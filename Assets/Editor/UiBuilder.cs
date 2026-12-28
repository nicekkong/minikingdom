using System;
using System.IO;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>전투 장면에 HUD, 타워 카드, 타워 메뉴, 배치 미리보기를 붙인다. 있으면 지우고 다시 만든다.</summary>
    public static partial class UiBuilder
    {
        public const string RootName = "UI";
        const string PlacementName = "Placement";
        const string EventsName = "Event System";
        const string KenneyRpg = "Assets/Art/UI/KenneyRpg/";
        const string KenneyBorders = "Assets/Art/UI/KenneyBorders/";
        const int UiLayer = 5;

        static readonly Color Cream = new Color(1f, .95f, .83f);
        static readonly Color PaperInk = new Color(.27f, .14f, .06f);
        static readonly Color PaperInkSoft = new Color(.42f, .26f, .14f);
        static readonly Vector2 Centre = new Vector2(.5f, .5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), BottomRight = new Vector2(1f, 0f), Top = new Vector2(.5f, 1f), Bottom = new Vector2(.5f, 0f);

        static TMP_FontAsset _font;
        static Material _outlined, _thick;
        static Sprite _paper, _carving, _coin;

        [MenuItem("MiniKingdom/Build UI")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SceneBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == RootName || root.name == PlacementName || root.name == EventsName) Object.DestroyImmediate(root);

            _font = UiFont.Build(out _outlined, out _thick);
            _paper = UiArt.ImportSprite(KenneyRpg + "panel_beigeLight.png", Vector4.one * 12f, false);
            _carving = UiArt.ImportSprite(KenneyBorders + "panel-border-005.png", Vector4.one * 30f, false);
            _coin = UiArt.Coin();

            new GameObject(EventsName, typeof(EventSystem), typeof(InputSystemUIInputModule));
            BuildWorld(out PlacementController placement, out GameObject[] ghosts, out RangeRing placementRing, out RangeRing menuRing, out RangeRing heroRing, out RangeRing[] rallyRings);
            BuildCanvas(placement, ghosts, placementRing, menuRing, heroRing, rallyRings);

            EditorSceneManager.SaveScene(scene, SceneBuilder.ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MK] UiBuilder.Build 완료");
        }

        // ---- 판 위의 미리보기와 사거리 원 ----

        static void BuildWorld(out PlacementController placement, out GameObject[] ghosts, out RangeRing placementRing, out RangeRing menuRing, out RangeRing heroRing, out RangeRing[] rallyRings)
        {
            var root = new GameObject(PlacementName, typeof(PlacementController));
            placement = root.GetComponent<PlacementController>();
            ArtImport.Transparent(ArtImport.EnsureMaterial("RangeRing", "Universal Render Pipeline/Particles/Unlit"), 2600);
            placementRing = Ring(root.transform, "Placement Range");
            menuRing = Ring(root.transform, "Selected Range");
            heroRing = Ring(root.transform, "Hero Range");
            rallyRings = new[] { Ring(root.transform, "Rally Range"), Ring(root.transform, "Rally Point") }; // 집합 범위, 지금의 집합 장소
            ghosts = TowerCatalog.Kinds.Select(kind => Ghost(root.transform, $"{kind}_Base")).ToArray(); // TowerKind 순서
        }

        static RangeRing Ring(Transform parent, string name)
        {
            var ring = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RangeRing));
            ring.transform.SetParent(parent, false);
            var renderer = ring.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ArtImport.LoadMaterial("RangeRing");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ring.SetActive(false);
            return ring.GetComponent<RangeRing>();
        }

        // 실제 타워 프리팹을 비쳐 보이는 재질로 바꾼 것
        static GameObject Ghost(Transform parent, string prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Load<TowerView>("Towers/" + prefab).gameObject, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Ghost " + prefab;
            go.GetComponent<TowerView>().Rest();
            Object.DestroyImmediate(go.GetComponent<TowerView>());
            foreach (MeshRenderer part in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.sharedMaterials = part.sharedMaterials.Select(GhostMaterial).ToArray();
                part.shadowCastingMode = ShadowCastingMode.Off;
            }
            go.SetActive(false);
            return go;
        }

        static Material GhostMaterial(Material source)
        {
            Material ghost = ArtImport.EnsureLit("Ghost" + source.name, AssetDatabase.GetAssetPath(source.GetTexture("_BaseMap")));
            return ArtImport.Transparent(ghost, 2900);
        }

        // ---- 화면 ----

        static void BuildCanvas(PlacementController placement, GameObject[] ghosts, RangeRing placementRing, RangeRing menuRing, RangeRing heroRing, RangeRing[] rallyRings)
        {
            var runner = Object.FindAnyObjectByType<BattleRunner>();
            var root = new GameObject(RootName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Hud), typeof(TowerMenu), typeof(GameFlow), typeof(HeroController), typeof(HeroPanel),
                typeof(RallyController)) { layer = UiLayer };
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // 폰에서는 늘 높이 1080에 맞는다. 펼친 접이식처럼 폭이 1340보다 좁아지면 폭에 맞춰 줄어, 가장 넓은 결과 판도 잘리지 않는다.
            scaler.referenceResolution = new Vector2(1340f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var hud = root.GetComponent<Hud>();
            var menu = root.GetComponent<TowerMenu>();

            RectTransform tap = Stretch(root.transform, "Board Tap", 0f);
            HitArea(tap.gameObject, Vector4.zero);
            BuildLeakFlash(root.transform);
            RectTransform safe = Stretch(root.transform, "Safe Area", 0f);
            safe.gameObject.AddComponent<SafeArea>();
            var hudScreen = safe.gameObject.AddComponent<UiScreen>();

            // 왼쪽 위: 목숨과 금화
            RectTransform purse = Wood(safe, "Purse", TopLeft, new Vector2(20f, -12f), new Vector2(450f, 104f), 24, 104, 3);
            Picture(purse, "Heart", UiArt.Heart(), new Vector2(0f, .5f), new Vector2(56f, 0f), 62f);
            TMP_Text lives = Label(purse, "Lives", "", 54f, Cream, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(94f, 0f), new Vector2(86f, 70f));
            RectTransform gold = Area(purse, "Gold", new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(184f, 0f), new Vector2(246f, 84f));
            Picture(gold, "Coin", _coin, new Vector2(0f, .5f), new Vector2(34f, 0f), 66f);
            TMP_Text goldText = Label(gold, "Amount", "", 54f, new Color(1f, .87f, .42f), TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(74f, 0f), new Vector2(168f, 70f));

            BuildWaveSign(safe);

            // 가운데 위: 웨이브
            RectTransform sign = Wood(safe, "Wave Sign", Top, new Vector2(0f, -12f), new Vector2(336f, 92f), 24, 92, 8);
            Picture(sign, "Skull", UiArt.Skull(), new Vector2(0f, .5f), new Vector2(58f, 0f), 58f);
            TMP_Text wave = Label(sign, "Wave", "", 44f, Cream, TextAlignmentOptions.Center, new Vector2(0f, .5f), new Vector2(92f, 0f), new Vector2(222f, 70f));

            // 오른쪽 위: 배속과 일시정지. 위쪽은 화면 끝까지 12뿐이므로 누르는 영역을 아래로 더 넓힌다.
            var topTouch = new Vector4(22f, 30f, 22f, 12f);
            Sprite brown = UiArt.Plaque("button_brown", 104, 104, 24, 0xA4652E, 0x5E3314);
            UiButton pause = Button(safe, "Pause", TopRight, new Vector2(-24f, -12f), new Vector2(104f, 104f), brown, topTouch);
            Picture(pause.transform, "Icon", UiArt.Pause(), Centre, new Vector2(0f, 5f), 62f);
            UiButton speed = Button(safe, "Speed", TopRight, new Vector2(-172f, -12f), new Vector2(104f, 104f), brown, topTouch);
            Image speedIcon = Picture(speed.transform, "Icon", UiArt.SpeedOne(), Centre, new Vector2(0f, 20f), 52f);
            TMP_Text speedText = Label(speed.transform, "Text", "", 32f, Cream, TextAlignmentOptions.Center, Centre, new Vector2(0f, -24f), new Vector2(100f, 40f), middle: true);

            // 아래: 타워 카드 6장을 한 줄로. 카드 판 위로는 길이 지나가 지을 자리가 없으므로, 카드로 되돌려 취소해도 잃는 자리가 없다.
            // 판은 영웅 버튼과 다음 웨이브 버튼 사이에 들어가도록 조금 왼쪽에 둔다. 가장 좁은 화면(펼친 접이식)에서도 셋이 닿지 않는다.
            int cards = TowerCatalog.Kinds.Count;
            RectTransform tray = Wood(safe, "Card Tray", Bottom, new Vector2(CardTrayX, 10f), new Vector2(CardPitch * cards + CardInset * 2f - 8f, 138f), 26, 69, 12);
            for (int i = 0; i < cards; i++)
                Card(tray, TowerCatalog.Kinds[i], CardInset + i * CardPitch, runner, placement, hud);

            // 끌어 놓는 법 쪽지는 카드 바로 위에 떠 있다가 첫 타워를 지으면 사라진다.
            RectTransform hint = Paper(safe, "Drag Hint", Bottom, new Vector2(CardTrayX, 162f), new Vector2(332f, 116f));
            Picture(hint, "Icon", UiArt.DragUp(), new Vector2(0f, .5f), new Vector2(48f, 0f), 62f);
            Label(hint, "Top", Strings.DragHintTop, 34f, PaperInk, TextAlignmentOptions.Left, Centre, new Vector2(42f, 22f), new Vector2(236f, 44f), outlined: false, middle: true);
            Label(hint, "Bottom", Strings.DragHintBottom, 34f, PaperInk, TextAlignmentOptions.Left, Centre, new Vector2(42f, -22f), new Vector2(236f, 44f), outlined: false, middle: true);

            // 금광이 다 섰다는 쪽지는 끌기 안내가 뜨는 자리에 잠깐 뜬다.
            RectTransform limit = Paper(safe, "Limit Note", Bottom, new Vector2(CardTrayX, 162f), new Vector2(430f, 78f));
            Picture(limit, "Cross", UiArt.Cross(), new Vector2(0f, .5f), new Vector2(44f, 0f), 52f);
            TMP_Text limitText = Label(limit, "Text", Strings.Problem(PlacementResult.MineLimit), 36f, PaperInk, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(82f, 0f), new Vector2(332f, 60f), outlined: false);
            // 배치 쪽지와 같은 여백. 금광과 훈련소 가운데 긴 글에 맞춘다.
            float longest = new[] { PlacementResult.MineLimit, PlacementResult.BarracksLimit }.Max(r => limitText.GetPreferredValues(Strings.Problem(r)).x);
            limit.sizeDelta = new Vector2(112f + longest, limit.sizeDelta.y);
            foreach (Graphic graphic in limit.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            limit.gameObject.SetActive(false);

            // 카드를 누르면 뜨는 설명은 카드 판과 쪽지 위에 그린다.
            TowerInfoBubble bubble = BuildBubble(root, safe, tray, runner, placement, menu);
            foreach (TowerCard card in tray.GetComponentsInChildren<TowerCard>(true)) PrefabBuilder.Assign(card, ("_bubble", bubble));

            // 오른쪽 아래: 시작과 다음 웨이브. 카드 6장이 들어가도록 폭을 줄이고 그림과 글을 위아래로 쌓는다.
            UiButton next = Button(safe, "Next Wave", BottomRight, new Vector2(-NextWaveMargin, 22f), new Vector2(NextWaveWidth, 150f), null, Vector4.zero);
            RectTransform startFace = Stretch(next.transform, "Start Face", 0f);
            RectTransform glowRect = Stretch(startFace, "Glow", -56f);
            Image glow = Draw(glowRect.gameObject, UiArt.Glow(452, 262));
            Skin(startFace, UiArt.Plaque("button_start_narrow", (int)NextWaveWidth, 150, 34, 0xF2951A, 0x9A4308));
            Picture(startFace, "Icon", UiArt.SpeedOne(), Centre, new Vector2(0f, 34f), 58f);
            Shrink(Label(startFace, "Text", Strings.StartWave, 40f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(0f, -26f), new Vector2(NextWaveWidth - 16f, 56f), middle: true), 30f);
            RectTransform countdownFace = Stretch(next.transform, "Countdown Face", 0f);
            Skin(countdownFace, UiArt.Plaque("button_next_narrow", (int)NextWaveWidth, 150, 34, 0x5F9E2C, 0x2F5A12));
            Shrink(Label(countdownFace, "Title", Strings.NextWave, 36f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(0f, 38f), new Vector2(NextWaveWidth - 16f, 50f), middle: true), 28f);
            TMP_Text seconds = Label(countdownFace, "Seconds", "", 44f, Cream, TextAlignmentOptions.Right, Centre, new Vector2(-56f, -22f), new Vector2(88f, 60f), middle: true);
            Picture(countdownFace, "Coin", _coin, Centre, new Vector2(10f, -22f), 42f);
            TMP_Text bonus = Label(countdownFace, "Bonus", "", 44f, new Color(1f, .87f, .42f), TextAlignmentOptions.Left, Centre, new Vector2(66f, -22f), new Vector2(68f, 60f), middle: true);
            Shrink(bonus, 28f);

            // 배치할 수 없을 때 뜨는 쪽지
            RectTransform tag = Paper(root.transform, "Placement Tag", Centre, Vector2.zero, new Vector2(344f, 78f));
            tag.pivot = Centre;
            Picture(tag, "Cross", UiArt.Cross(), new Vector2(0f, .5f), new Vector2(44f, 0f), 52f);
            TMP_Text tagText = Label(tag, "Text", "", 36f, PaperInk, TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(82f, 0f), new Vector2(256f, 60f), outlined: false);
            foreach (Graphic graphic in tag.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            tag.gameObject.SetActive(false);

            BuildMenu(root, safe, tap.gameObject, runner, placement, hud, menu, menuRing);
            PrefabBuilder.Assign(menu, ("_bubble", bubble));
            BuildHeroes(root, safe, runner, placement, hud, menu, bubble, heroRing);
            var rally = root.GetComponent<RallyController>();
            UiButton stop = BuildRallyStop(safe);
            PrefabBuilder.Assign(rally, ("_runner", runner), ("_placement", placement), ("_hud", hud), ("_menu", menu), ("_heroes", root.GetComponent<HeroController>()),
                ("_camera", Camera.main), ("_ring", rallyRings[0]), ("_point", rallyRings[1]), ("_stop", stop), ("_root", (RectTransform)root.transform), ("_safeArea", safe),
                ("_leftAt", RallyStopLeft), ("_rightAt", RallyStopRight));
            PrefabBuilder.Assign(menu, ("_rally", rally));
            foreach (TowerCard card in tray.GetComponentsInChildren<TowerCard>(true)) PrefabBuilder.Assign(card, ("_heroes", root.GetComponent<HeroController>()));
            BuildScreens(root, hudScreen, runner, placement, menu);

            PrefabBuilder.Assign(placement, ("_runner", runner), ("_camera", Camera.main), ("_ghosts", ghosts), ("_ring", placementRing),
                ("_canvas", canvas), ("_cancelArea", tray), ("_tag", tag), ("_tagText", tagText));
            PrefabBuilder.Assign(hud, ("_runner", runner), ("_placement", placement), ("_bubble", bubble), ("_lives", lives), ("_gold", goldText), ("_goldGroup", gold), ("_wave", wave),
                ("_speed", speed), ("_speedText", speedText), ("_speedIcon", speedIcon), ("_speedOne", UiArt.SpeedOne()), ("_speedTwo", UiArt.SpeedTwo()),
                ("_pause", pause),
                ("_next", next), ("_startFace", startFace.gameObject), ("_countdownFace", countdownFace.gameObject), ("_startPulse", startFace), ("_glow", glow),
                ("_seconds", seconds), ("_bonus", bonus), ("_hint", hint.gameObject), ("_limitNote", limit), ("_limitText", limitText));
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = UiLayer;
            hud.Refresh(0f);
        }

        // 카드 칸(누르는 폭 144 = 48dp)과 판 가장자리에서 첫 카드까지. 다음 웨이브 버튼은 그 오른쪽에 남는 폭에 맞춘다.
        const float CardTrayX = -22f, CardPitch = 144f, CardInset = 8f, NextWaveWidth = 210f, NextWaveMargin = 16f;

        // 그림과 값만 있는 작은 카드. 누르는 영역은 위아래로 넓혀 48dp(144)를 채우고, 옆 카드와는 겹치지 않는다.
        static void Card(RectTransform tray, TowerKind kind, float x, BattleRunner runner, PlacementController placement, Hud hud)
        {
            var size = new Vector2(CardPitch - 8f, 118f);
            UiButton button = Button(tray, kind + " Card", Vector2.zero, new Vector2(x, 10f), size, null, new Vector4(4f, 20f, 4f, 6f));
            PaperSkin(button.transform);
            Picture(button.transform, "Picture", Portrait(kind, Tier.Base), Centre, new Vector2(0f, 16f), 100f);
            Picture(button.transform, "Coin", _coin, Centre, new Vector2(-26f, -36f), 36f);
            TMP_Text price = Label(button.transform, "Price", Strings.Number(TowerCatalog.Cost(kind, Tier.Base)), 36f, new Color(1f, .87f, .42f), TextAlignmentOptions.Left, Centre, new Vector2(22f, -36f), new Vector2(64f, 44f), middle: true);
            Image badge = Picture(button.transform, "Lock", UiArt.Lock(), new Vector2(1f, 1f), new Vector2(-26f, -26f), 52f);
            badge.gameObject.SetActive(false);
            PrefabBuilder.Assign(button.gameObject.AddComponent<TowerCard>(), ("_kind", kind), ("_runner", runner), ("_placement", placement), ("_hud", hud), ("_button", button), ("_price", price), ("_lock", badge));
        }

        // ---- 타워 메뉴 ----

        static void BuildMenu(GameObject root, RectTransform safe, GameObject tap, BattleRunner runner, PlacementController placement, Hud hud, TowerMenu menu, RangeRing ring)
        {
            RectTransform panel = Wood(root.transform, "Tower Menu", Centre, Vector2.zero, new Vector2(620f, 530f), 30, 88, 21);
            panel.pivot = Centre;
            TMP_Text title = Label(panel, "Title", "", 44f, Cream, TextAlignmentOptions.Left, TopLeft, new Vector2(44f, -22f), new Vector2(360f, 60f));
            var pips = new Image[4];
            Sprite pip = UiArt.Pip();
            for (int i = 0; i < pips.Length; i++) pips[i] = Picture(panel, "Pip " + (i + 1), pip, TopRight, new Vector2(-184f + i * 44f, -51f), 46f);

            Sprite price = UiArt.Plaque("button_price", 148, 64, 18, 0x5F9E2C, 0x2F5A12);
            UpgradeOption single = SingleOption(panel);
            UpgradeOption branchA = BranchOption(panel, "Branch A", -88f, price);
            UpgradeOption branchB = BranchOption(panel, "Branch B", -242f, price);

            // 우선순위와 판매는 위아래로만 넓힌다. 둘 사이 틈은 아무 버튼도 아니다.
            var rowTouch = new Vector4(0f, 22f, 0f, 22f);
            UiButton priority = Button(panel, "Priority", Vector2.zero, new Vector2(22f, 22f), new Vector2(340f, 100f), UiArt.Plaque("button_priority", 340, 100, 24, 0xA4652E, 0x5E3314), rowTouch);
            Sprite[] icons = UiArt.Priorities();
            Image priorityIcon = Picture(priority.transform, "Icon", icons[0], new Vector2(0f, .5f), new Vector2(58f, 5f), 66f);
            Label(priority.transform, "Label", Strings.Priority, 28f, new Color(1f, .86f, .66f), TextAlignmentOptions.Left, Centre, new Vector2(40f, 24f), new Vector2(220f, 36f), middle: true);
            TMP_Text priorityText = Label(priority.transform, "Value", "", 40f, Cream, TextAlignmentOptions.Left, Centre, new Vector2(40f, -12f), new Vector2(220f, 52f), middle: true);

            // 훈련소에는 우선순위가 없어 그 자리에 집합 장소 버튼이 온다. 누르면 판은 숨고 화면 구석에 그만두기 버튼이 뜬다(BuildRallyStop).
            UiButton rally = Button(panel, "Rally Button", Vector2.zero, new Vector2(22f, 22f), new Vector2(340f, 100f), UiArt.Plaque("button_rally", 340, 100, 24, 0xA4652E, 0x5E3314), rowTouch);
            Picture(rally.transform, "Icon", UiArt.RallyFlag(), new Vector2(0f, .5f), new Vector2(58f, 5f), 72f);
            Label(rally.transform, "Label", Strings.RallyLabel, 28f, new Color(1f, .86f, .66f), TextAlignmentOptions.Left, Centre, new Vector2(40f, 24f), new Vector2(220f, 36f), middle: true);
            Label(rally.transform, "Value", Strings.Rally, 40f, Cream, TextAlignmentOptions.Left, Centre, new Vector2(40f, -12f), new Vector2(220f, 52f), middle: true);
            rally.gameObject.SetActive(false);

            UiButton sell = Button(panel, "Sell", BottomRight, new Vector2(-22f, 22f), new Vector2(216f, 100f), UiArt.Plaque("button_sell", 216, 100, 24, 0xB8402C, 0x661A10), rowTouch);
            Picture(sell.transform, "Icon", UiArt.Bag(), new Vector2(0f, .5f), new Vector2(54f, 5f), 68f);
            Label(sell.transform, "Label", Strings.Sell, 28f, new Color(1f, .86f, .78f), TextAlignmentOptions.Left, Centre, new Vector2(48f, 24f), new Vector2(110f, 36f), middle: true);
            TMP_Text refund = Label(sell.transform, "Refund", "", 40f, new Color(1f, .87f, .42f), TextAlignmentOptions.Left, Centre, new Vector2(48f, -12f), new Vector2(110f, 52f), middle: true);

            PrefabBuilder.Assign(menu, ("_runner", runner), ("_placement", placement), ("_hud", hud), ("_camera", Camera.main), ("_ring", ring), ("_tapSurface", tap),
                ("_root", (RectTransform)root.transform), ("_safeArea", safe), ("_panel", panel), ("_title", title), ("_pips", pips),
                ("_single", single), ("_branchA", branchA), ("_branchB", branchB), ("_priority", priority), ("_priorityText", priorityText),
                ("_priorityIcon", priorityIcon), ("_priorityIcons", icons), ("_sell", sell), ("_refund", refund),
                ("_rallyButton", rally),
                ("_portraits", TowerCatalog.Kinds.SelectMany(k => Enum.GetValues(typeof(Tier)).Cast<Tier>().Select(t => Portrait(k, t))).ToArray()));
            panel.gameObject.SetActive(false);
        }

        const float RallyStopWidth = 380f, RallyStopHeight = 110f;
        // 왼쪽은 영웅 버튼과 특수 공격 버튼 위(영웅 안내 쪽지 자리. 영웅 조작이 시작되면 고르기가 끝나 함께 뜨지 않는다), 오른쪽은 웨이브 버튼 위.
        static readonly Vector2 RallyStopLeft = new Vector2(HeroGap, 10f + (HeroButtonSize + HeroGap) * 2f + 17f), RallyStopRight = new Vector2(-NextWaveMargin, 22f + 150f + 30f);

        /// <summary>
        /// 집합 장소를 고르는 동안 메뉴 판 대신 뜨는 버튼. 무엇을 누를지(원 안의 길)와 '그만두기'를 쓰고 금빛 테를 두른다.
        /// RallyController가 집합 범위 원을 가리지 않는 아래 구석(왼쪽 또는 오른쪽)으로 옮긴다. 누르는 영역은 위아래로 넓혀 48dp다.
        /// </summary>
        static UiButton BuildRallyStop(RectTransform safe)
        {
            var touch = new Vector4(0f, 17f, 0f, 17f);
            UiButton stop = Button(safe, "Rally Stop", BottomLeft, RallyStopLeft, new Vector2(RallyStopWidth, RallyStopHeight),
                UiArt.Plaque("button_rally_stop", (int)RallyStopWidth, (int)RallyStopHeight, 24, 0xA4652E, 0x5E3314), touch);
            Image frame = Draw(Stretch(stop.transform, "Aiming", -UiArt.Margin).gameObject, UiArt.RallyFrame((int)RallyStopWidth, (int)RallyStopHeight, 24));
            frame.raycastTarget = false;
            Picture(stop.transform, "Icon", UiArt.RallyFlag(), new Vector2(0f, .5f), new Vector2(60f, 4f), 76f);
            Shrink(Label(stop.transform, "Label", Strings.TapPathInRing, 30f, new Color(1f, .86f, .66f), TextAlignmentOptions.Left, Centre, new Vector2(52f, 26f), new Vector2(264f, 40f), middle: true), 24f);
            Label(stop.transform, "Value", Strings.StopRally, 42f, Cream, TextAlignmentOptions.Left, Centre, new Vector2(52f, -14f), new Vector2(264f, 56f), middle: true);
            stop.gameObject.SetActive(false);
            return stop;
        }

        static UpgradeOption BranchOption(RectTransform panel, string name, float y, Sprite priceSkin)
        {
            UiButton button = Button(panel, name, TopLeft, new Vector2(22f, y), new Vector2(576f, 144f), null, Vector4.zero);
            PaperSkin(button.transform);
            Image picture = Picture(button.transform, "Picture", null, new Vector2(0f, .5f), new Vector2(72f, 4f), 146f);
            TMP_Text title = Label(button.transform, "Name", "", 40f, PaperInk, TextAlignmentOptions.Left, TopLeft, new Vector2(146f, -18f), new Vector2(260f, 54f), outlined: false);
            TMP_Text line = Label(button.transform, "Line", "", 34f, PaperInkSoft, TextAlignmentOptions.Left, TopLeft, new Vector2(146f, -82f), new Vector2(416f, 46f), outlined: false);
            RectTransform tag = Area(button.transform, "Price", TopRight, TopRight, new Vector2(-14f, -12f), new Vector2(148f, 64f));
            Skin(tag, priceSkin);
            TMP_Text price = PriceOn(tag);
            UpgradeOption option = button.gameObject.AddComponent<UpgradeOption>();
            PrefabBuilder.Assign(option, ("_button", button), ("_picture", picture), ("_name", title), ("_line", line), ("_priceTag", tag.gameObject), ("_price", price));
            return option;
        }

        static UpgradeOption SingleOption(RectTransform panel)
        {
            UiButton button = Button(panel, "Upgrade", TopLeft, new Vector2(22f, -88f), new Vector2(576f, 298f), null, Vector4.zero);
            PaperSkin(button.transform);
            Image picture = Picture(button.transform, "Picture", null, new Vector2(0f, .5f), new Vector2(112f, 6f), 236f);
            TMP_Text title = Label(button.transform, "Name", "", 44f, PaperInk, TextAlignmentOptions.Left, TopLeft, new Vector2(226f, -18f), new Vector2(336f, 56f), outlined: false);
            TMP_Text line = Label(button.transform, "Line", "", 32f, PaperInkSoft, TextAlignmentOptions.Left, TopLeft, new Vector2(226f, -70f), new Vector2(340f, 44f), outlined: false);

            RectTransform stats = Area(button.transform, "Stats", TopLeft, TopLeft, new Vector2(226f, -118f), new Vector2(336f, 88f));
            (RectTransform row, TMP_Text label, TMP_Text now, TMP_Text next) damage = StatRow(stats, "Damage Row", Strings.Damage, 0f), range = StatRow(stats, "Range Row", Strings.Range, -42f), extra = StatRow(stats, "Extra Row", Strings.Arrows, -49f);
            extra.row.gameObject.SetActive(false);

            RectTransform tag = Area(button.transform, "Price", BottomRight, BottomRight, new Vector2(-16f, 18f), new Vector2(334f, 68f));
            Skin(tag, UiArt.Plaque("button_upgrade", 334, 68, 20, 0x5F9E2C, 0x2F5A12));
            Label(tag, "Text", Strings.Upgrade, 36f, Color.white, TextAlignmentOptions.Center, Centre, new Vector2(-66f, 4f), new Vector2(180f, 50f), middle: true);
            TMP_Text price = PriceOn(tag, 92f);
            // 누를 수 없으므로 버튼 모양을 쓰지 않는다.
            RectTransform badge = Area(button.transform, "Max", TopLeft, TopLeft, new Vector2(226f, -150f), new Vector2(334f, 84f));
            Picture(badge, "Crown", UiArt.Priorities()[(int)TargetPriority.Strongest], new Vector2(0f, .5f), new Vector2(36f, 2f), 72f);
            Label(badge, "Text", Strings.MaxTier, 48f, new Color(.70f, .36f, .03f), TextAlignmentOptions.Left, new Vector2(0f, .5f), new Vector2(86f, 0f), new Vector2(240f, 64f), outlined: false);

            UpgradeOption option = button.gameObject.AddComponent<UpgradeOption>();
            PrefabBuilder.Assign(option, ("_button", button), ("_picture", picture), ("_name", title), ("_line", line), ("_priceTag", tag.gameObject), ("_price", price),
                ("_maxBadge", badge.gameObject), ("_stats", stats.gameObject),
                ("_damageRow", damage.row.gameObject), ("_damageLabel", damage.label), ("_damageNow", damage.now), ("_damageNext", damage.next),
                ("_rangeRow", range.row.gameObject), ("_rangeLabel", range.label), ("_rangeNow", range.now), ("_rangeNext", range.next),
                ("_extra", extra.row.gameObject), ("_extraLabel", extra.label), ("_extraNow", extra.now), ("_extraNext", extra.next), ("_lines", new[] { title.rectTransform, line.rectTransform, damage.row, range.row }));
            return option;
        }

        static (RectTransform row, TMP_Text label, TMP_Text now, TMP_Text next) StatRow(RectTransform parent, string name, string label, float y)
        {
            RectTransform row = Area(parent, name, TopLeft, TopLeft, new Vector2(0f, y), new Vector2(336f, 42f));
            TMP_Text text = Label(row, "Label", label, 32f, PaperInkSoft, TextAlignmentOptions.Left, TopLeft, Vector2.zero, new Vector2(112f, 42f), outlined: false);
            // "웨이브 금화"처럼 긴 이름은 글자를 줄여 한 줄에 넣는다.
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = 32f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_Text now = Label(row, "Now", "", 36f, PaperInk, TextAlignmentOptions.Right, TopLeft, new Vector2(112f, 0f), new Vector2(72f, 42f), outlined: false);
            Image arrow = Picture(row, "Arrow", UiArt.ImportSprite(KenneyRpg + "arrowBrown_right.png", Vector4.zero, false), TopLeft, new Vector2(212f, -21f), 28f);
            arrow.preserveAspect = true;
            TMP_Text next = Label(row, "Next", "", 36f, new Color(.18f, .45f, .05f), TextAlignmentOptions.Left, TopLeft, new Vector2(240f, 0f), new Vector2(90f, 42f), outlined: false);
            // "0.8초"처럼 단위가 붙은 값도 칸 안에 넣는다.
            foreach (TMP_Text value in new[] { now, next })
            {
                value.enableAutoSizing = true;
                value.fontSizeMin = 24f;
                value.fontSizeMax = 36f;
                value.textWrappingMode = TextWrappingModes.NoWrap;
            }
            return (row, text, now, next);
        }

        static TMP_Text PriceOn(RectTransform tag, float x = 0f)
        {
            Picture(tag, "Coin", _coin, Centre, new Vector2(x - 38f, 4f), 46f);
            return Label(tag, "Amount", "", 42f, Cream, TextAlignmentOptions.Left, Centre, new Vector2(x + 32f, 4f), new Vector2(84f, 52f), middle: true);
        }

        static Sprite Portrait(TowerKind kind, Tier tier)
        {
            string path = $"{UiArt.PortraitDir}/{kind}_{tier}.png";
            if (!File.Exists(path)) throw new FileNotFoundException("[MK] 타워 그림이 없다. Capture.Portraits를 먼저 실행한다: " + path);
            return UiArt.ImportSprite(path, Vector4.zero, true);
        }

        // ---- 부품 ----

        static RectTransform Area(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            return rect;
        }

        static RectTransform Stretch(Transform parent, string name, float inset)
        {
            RectTransform rect = Area(parent, name, Centre, Centre, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            return rect;
        }

        static Image Draw(GameObject go, Sprite sprite)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // 보이지 않지만 눌리는 영역. padding이 음수이면 그만큼 넓다.
        static Image HitArea(GameObject go, Vector4 padding)
        {
            Image image = Draw(go, null);
            image.color = Color.clear;
            image.canvasRenderer.cullTransparentMesh = true;
            image.raycastTarget = true;
            image.raycastPadding = padding;
            return image;
        }

        // UiArt가 그린 판. 그림자 자리만큼 바깥으로 넓다.
        static void Skin(Transform parent, Sprite sprite) => Draw(Stretch(parent, "Skin", -UiArt.Margin).gameObject, sprite);

        static RectTransform Wood(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size, int radius, int plank, int seed)
        {
            RectTransform rect = Area(parent, name, corner, corner, at, size);
            HitArea(rect.gameObject, Vector4.zero);
            string file = "wood_" + name.ToLowerInvariant().Replace(' ', '_');
            Skin(rect, UiArt.WoodPanel(file, (int)size.x, (int)size.y, radius, plank, seed));
            Image carving = Draw(Stretch(rect, "Carving", 11f).gameObject, _carving);
            carving.type = Image.Type.Sliced;
            carving.pixelsPerUnitMultiplier = 1.5f;
            carving.color = new Color(.16f, .07f, .02f, .42f);
            return rect;
        }

        static RectTransform Paper(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size)
        {
            RectTransform rect = Area(parent, name, corner, corner, at, size);
            PaperSkin(rect);
            return rect;
        }

        static void PaperSkin(Transform parent)
        {
            RectTransform shadow = Stretch(parent, "Shadow", 0f);
            shadow.offsetMin = new Vector2(0f, -5f);
            shadow.offsetMax = new Vector2(0f, -5f);
            Image dark = Sliced(shadow);
            dark.color = new Color(.14f, .06f, .02f, .65f);
            Sliced(Stretch(parent, "Paper", 0f));
        }

        static Image Sliced(RectTransform rect)
        {
            Image image = Draw(rect.gameObject, _paper);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.75f;
            return image;
        }

        // extraTouch: 보이는 것보다 더 눌리는 만큼(왼쪽, 아래, 오른쪽, 위)
        static UiButton Button(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size, Sprite skin, Vector4 extraTouch)
        {
            // 누를 때 가운데로 줄어들도록 중심점은 늘 가운데에 둔다.
            RectTransform rect = Area(parent, name, corner, Centre, at + Vector2.Scale(size, Centre - corner), size);
            Image hit = HitArea(rect.gameObject, -extraTouch);
            var button = rect.gameObject.AddComponent<UiButton>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (skin != null) Skin(rect, skin);
            return button;
        }

        static Image Picture(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 at, float size) =>
            Draw(Area(parent, name, anchor, Centre, at, Vector2.one * size).gameObject, sprite);

        static TMP_Text Label(Transform parent, string name, string content, float size, Color color, TextAlignmentOptions align, Vector2 anchor, Vector2 at, Vector2 area,
            bool outlined = true, bool middle = false)
        {
            RectTransform rect = Area(parent, name, anchor, middle ? Centre : anchor, at, area);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            if (outlined) text.fontSharedMaterial = _outlined;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
