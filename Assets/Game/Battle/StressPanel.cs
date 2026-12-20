#if MK_STRESS || UNITY_EDITOR // 부하 버전과 편집기 테스트에서만 쓴다
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniKingdom.Game
{
    /// <summary>부하 시험의 진행 글과 마지막 결과 표. 화면 캡처 한 장으로 읽을 수 있게 크게 그린다.</summary>
    public class StressPanel
    {
        const float NameWidth = 400f, CellWidth = 160f;
        internal static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        // 게임의 목표: 평균 58fps, 하위 1% 45fps
        const float WantedAverage = 58f, WantedLow = 45f;
        const int EnoughEnemies = 75; // 이보다 줄었으면 덜 무거웠던 것이라 그 줄은 쓰지 않는다

        static readonly Color Cream = new Color(1f, .95f, .83f), Good = new Color(.70f, 1f, .45f), Bad = new Color(1f, .55f, .40f), Soft = new Color(.85f, .74f, .58f);

        readonly RectTransform _root;
        readonly TMP_FontAsset _font;
        readonly TMP_Text _progress;

        public StressPanel(Transform parent)
        {
            _font = Object.FindAnyObjectByType<Hud>().GetComponentInChildren<TMP_Text>(true).font;
            var go = new GameObject("Stress Panel", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); // 표가 뒤쪽 버튼을 가린다
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 16:9보다 좁은 화면에서도 표가 잘리지 않는다
            _root = (RectTransform)go.transform;
            Fill(_root);
            _progress = Label(_root, 0f, 190f, 1700f, 36f, Cream, TextAlignmentOptions.Center);
            _progress.rectTransform.anchorMin = _progress.rectTransform.anchorMax = new Vector2(.5f, 225f / 1080f); // 타워 카드 위. 카드는 화면 높이에 맞춰 커진다
            _progress.rectTransform.anchoredPosition = Vector2.zero;
        }

        public void ShowProgress(string text) => _progress.text = text;

        public void ShowTable(IReadOnlyList<string> device, IReadOnlyList<StressMode.Result> results)
        {
            _progress.gameObject.SetActive(false);
            var back = new GameObject("Back", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(_root, false);
            var rect = (RectTransform)back.transform;
            Fill(rect);
            back.GetComponent<Image>().color = new Color(.16f, .08f, .04f, 1f);

            Label(rect, 0f, 430f, 1760f, 64f, Cream, TextAlignmentOptions.Center).text = Strings.Stress.Title;
            for (int i = 0; i < device.Count; i++) Label(rect, 0f, 355f - i * 46f, 1760f, 34f, Soft, TextAlignmentOptions.Center).text = device[i];
            Row(rect, 180f, Strings.Stress.Columns, 34f, _ => Soft);
            for (int i = 0; i < results.Count; i++)
            {
                StressMode.Result r = results[i];
                string[] cells =
                {
                    r.Name, Number(r.Average), Number(r.Low), Number(r.Worst), StressMode.Number(r.Main), StressMode.Number(r.Render), StressMode.Number(r.Gpu),
                    r.ThermalBefore < 0 ? "-" : $"{r.ThermalBefore} > {r.ThermalAfter}",
                    r.FewestEnemies.ToString(CultureInfo.InvariantCulture), r.FewestTowers.ToString(CultureInfo.InvariantCulture),
                };
                Row(rect, 90f - i * 100f, cells, 46f, c => CellColor(r, c));
            }
            for (int i = 0; i < Strings.Stress.Notes.Length; i++) Label(rect, 0f, -260f - i * 50f, 1760f, 32f, Soft, TextAlignmentOptions.Center).text = Strings.Stress.Notes[i];
        }

        static Color CellColor(StressMode.Result r, int column)
        {
            switch (column)
            {
                case 1: return r.Average >= WantedAverage ? Good : Bad;
                case 2: return r.Low >= WantedLow ? Good : Bad;
                case 8: return r.FewestEnemies >= EnoughEnemies ? Cream : Bad;
                case 9: return r.FewestTowers >= StressBattle.Towers ? Cream : Bad;
                default: return Cream;
            }
        }

        static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static string Number(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);

        void Row(RectTransform parent, float y, IReadOnlyList<string> cells, float size, System.Func<int, Color> color)
        {
            float left = -0.5f * (NameWidth + CellWidth * (cells.Count - 1));
            for (int c = 0; c < cells.Count; c++)
            {
                float width = c == 0 ? NameWidth : CellWidth;
                Label(parent, left + width * 0.5f, y, width, size, color(c), c == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center).text = cells[c];
                left += width;
            }
        }

        TMP_Text Label(Transform parent, float x, float y, float width, float size, Color color, TextAlignmentOptions align)
        {
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true; // 긴 기기 이름도 한 줄에 담는다
            text.fontSizeMin = 16f;
            text.fontSizeMax = size;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(width, size * 1.5f);
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            return text;
        }
    }
}
#endif
