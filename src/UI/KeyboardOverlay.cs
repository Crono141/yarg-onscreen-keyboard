using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YargOnscreenKeyboard.Game;
using YargOnscreenKeyboard.Model;

namespace YargOnscreenKeyboard.UI
{
    /// <summary>
    /// Draws a <see cref="KeyboardModel"/>: a panel at the bottom of the screen with the typed text, three rows (the
    /// strum bar's up / middle / down) and a hint line. It has its own canvas, built in code, so it doesn't depend on
    /// YARG's menu prefabs; only YARG's font is borrowed. It never takes pointer input. Main thread only.
    /// </summary>
    internal sealed class KeyboardOverlay
    {
        private const float ReferenceWidth = 1920, ReferenceHeight = 1080;
        private const float PanelWidth = 980, RowHeight = 104;

        private static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.96f);
        private static readonly Color TextBoxColor = new Color(0.11f, 0.12f, 0.16f, 1f);
        private static readonly Color CellColor = new Color(0.16f, 0.17f, 0.22f, 1f);
        private static readonly Color RowColor = new Color(0.25f, 0.27f, 0.36f, 1f);
        private static readonly Color SelectedColor = new Color(1f, 0.83f, 0.23f, 1f);
        private static readonly Color MarkerColor = new Color(0.3f, 0.3f, 0.36f, 1f);
        private static readonly Color LabelColor = new Color(0.94f, 0.94f, 0.96f, 1f);
        private static readonly Color SelectedLabelColor = new Color(0.08f, 0.08f, 0.1f, 1f);
        private static readonly Color HintColor = new Color(0.62f, 0.66f, 0.74f, 1f);

        /// <summary>Yellow, Blue, Orange: the fret colors that pick a column (or a character in a group).</summary>
        private static readonly Color[] FretColors =
        {
            new Color(1f, 0.86f, 0.1f, 1f),
            new Color(0.18f, 0.45f, 1f, 1f),
            new Color(1f, 0.5f, 0.05f, 1f),
        };

        private static readonly string[] RootLabels = { "LETTERS", "DONE", "NUMBERS & SYMBOLS" };

        private readonly GameObject _root;
        private readonly TextMeshProUGUI _text;
        private readonly GameObject _header;
        private readonly GameObject[] _rows = new GameObject[3];
        private readonly Image[] _markers = new Image[3];
        private readonly Image[,] _cells = new Image[3, 3];
        private readonly TextMeshProUGUI[,] _labels = new TextMeshProUGUI[3, 3];
        private readonly TextMeshProUGUI _hint;
        private TMP_FontAsset _font;

        public KeyboardOverlay()
        {
            _root = new GameObject("YargOnscreenKeyboard Canvas");
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000; // above YARG's menus, dialogs and toasts
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = NewImage("Panel", _root.transform, PanelColor);
            var panelRect = (RectTransform) panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 36f);
            panelRect.sizeDelta = new Vector2(PanelWidth, 0f);
            var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(24, 24, 22, 18);
            column.spacing = 10;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            var textBox = NewImage("Text", panel.transform, TextBoxColor);
            Height(textBox.gameObject, 76);
            _text = NewLabel(textBox.transform, 42, TextAlignmentOptions.MidlineLeft);
            ((RectTransform) _text.transform).offsetMin = new Vector2(18, 0);

            _header = NewRow("Columns", panel.transform, 12, 10);
            NewMarker(_header.transform).color = Color.clear;
            foreach (var color in FretColors)
                Widen(NewImage("Fret", _header.transform, color).gameObject);

            for (int r = 0; r < 3; r++)
            {
                _rows[r] = NewRow("Row " + r, panel.transform, RowHeight, 10);
                _markers[r] = NewMarker(_rows[r].transform);
                for (int c = 0; c < 3; c++)
                {
                    _cells[r, c] = NewImage("Cell", _rows[r].transform, CellColor);
                    Widen(_cells[r, c].gameObject);
                    _labels[r, c] = NewLabel(_cells[r, c].transform, 44, TextAlignmentOptions.Center);
                }
            }

            _hint = NewLabel(NewRow("Hint", panel.transform, 56, 0).transform, 22, TextAlignmentOptions.Center);
            _hint.color = HintColor;
            Widen(_hint.gameObject);

            _root.SetActive(false);
        }

        public void Show(KeyboardModel model, InputStyle style)
        {
            if (_font == null) UseYargFont();
            _root.SetActive(true);
            Render(model, style);
        }

        public void Hide() => _root.SetActive(false);

        public void Render(KeyboardModel model, InputStyle style)
        {
            _text.text = model.Text + "_";
            _header.SetActive(model.View == KeyboardView.Grid);

            for (int r = 0; r < 3; r++)
            {
                bool rowVisible = model.View != KeyboardView.Group || r < model.Group.Length;
                _rows[r].SetActive(rowVisible);
                if (!rowVisible) continue;

                bool rowSelected = r == model.Row;
                _markers[r].color = model.View == KeyboardView.Group ? FretColors[r] : rowSelected ? Color.white : MarkerColor;

                for (int c = 0; c < 3; c++)
                {
                    bool singleColumn = model.View != KeyboardView.Grid;
                    bool visible = !singleColumn || c == 0;
                    _cells[r, c].gameObject.SetActive(visible);
                    if (!visible) continue;

                    bool cellSelected = rowSelected && (singleColumn || c == model.Column);
                    _cells[r, c].color = cellSelected ? SelectedColor : rowSelected ? RowColor : CellColor;
                    _labels[r, c].color = cellSelected ? SelectedLabelColor : LabelColor;
                    _labels[r, c].text = CellText(model, r, c);
                }
            }

            _hint.text = Hint(model.View, style);
        }

        private static string Hint(KeyboardView view, InputStyle style)
        {
            switch (style)
            {
                case InputStyle.Drums:
                    return view switch
                    {
                        KeyboardView.Root => "Yellow / Blue pad: move     Green: choose     Kick: delete     Red: cancel",
                        KeyboardView.Grid => "Yellow / Blue pad: row     Kick: column     Green: open     Red: back (kick deletes there)",
                        _ => "Yellow / Blue pad: move     Green: type     Kick: type a capital     Red: back",
                    };
                case InputStyle.Pointer:
                    return view switch
                    {
                        KeyboardView.Root => "D-pad up / down: point     A: choose     B: cancel     Hold B or Back: delete",
                        KeyboardView.Grid => "Hold the d-pad toward a cell     A: open     B, then A: done     Hold B or Back: delete",
                        _ => "D-pad up / down: point     A: type (hold for a capital)     B: back     Hold B: delete",
                    };
                default:
                    return view switch
                    {
                        KeyboardView.Root => "Strum: move     Green: choose     Red: cancel     Hold Red or Select: delete",
                        KeyboardView.Grid => "Strum: row     Yellow / Blue / Orange: open     Red, then Green: done     Hold Red: delete",
                        _ => "Strum + Green, or Yellow / Blue / Orange: type (hold for a capital)     Red: back     Hold Red: delete",
                    };
            }
        }

        private static string CellText(KeyboardModel model, int row, int column)
        {
            switch (model.View)
            {
                case KeyboardView.Root:
                    return RootLabels[row];
                case KeyboardView.Grid:
                    return string.Join(" ", model.Grid.Cell(row, column).Select(Display));
                default:
                    return Display(model.Group[row]);
            }
        }

        /// <summary>
        /// Letters are shown lowercase, as a quick press types them (a long press types a capital). Space is shown by
        /// name, since YARG's font may not have a visible-space glyph.
        /// </summary>
        private static string Display(char c) => c == ' ' ? "space" : c.ToString();

        /// <summary>Takes the font of a text YARG is showing, so the keyboard looks like part of the game.</summary>
        private void UseYargFont()
        {
            var yargText = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.font != null && !t.transform.IsChildOf(_root.transform));
            _font = yargText != null ? yargText.font : TMP_Settings.defaultFontAsset;
            if (_font == null) return;
            foreach (var label in _root.GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = _font;
        }

        // ------------------------------------------------------------ building blocks

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI NewLabel(Transform parent, float size, TextAlignmentOptions alignment)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform) go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = go.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.alignment = alignment;
            label.color = LabelColor;
            label.richText = false; // typed text is shown as is
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static GameObject NewRow(string name, Transform parent, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Height(go, height);
            var row = go.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
            return go;
        }

        private static Image NewMarker(Transform parent)
        {
            var marker = NewImage("Marker", parent, MarkerColor);
            var layout = marker.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = layout.minWidth = 14;
            return marker;
        }

        private static void Height(GameObject go, float height)
        {
            if (!go.TryGetComponent<LayoutElement>(out var layout)) layout = go.AddComponent<LayoutElement>();
            layout.preferredHeight = layout.minHeight = height;
        }

        private static void Widen(GameObject go)
        {
            if (!go.TryGetComponent<LayoutElement>(out var layout)) layout = go.AddComponent<LayoutElement>();
            layout.flexibleWidth = 1;
        }
    }
}
