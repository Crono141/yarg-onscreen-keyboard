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
        private const float PanelWidth = 980, RowHeight = 96, BottomRowHeight = 72;

        private static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.96f);
        private static readonly Color TextBoxColor = new Color(0.11f, 0.12f, 0.16f, 1f);
        private static readonly Color CellColor = new Color(0.16f, 0.17f, 0.22f, 1f);
        private static readonly Color RowColor = new Color(0.25f, 0.27f, 0.36f, 1f);
        /// <summary>
        /// The highlighted cell: near white, so it isn't mistaken for a button color (it was yellow until 0.10.0, which
        /// looked like the Yellow column wherever the highlight was).
        /// </summary>
        private static readonly Color SelectedColor = new Color(0.93f, 0.94f, 0.97f, 1f);
        private static readonly Color MarkerColor = new Color(0.3f, 0.3f, 0.36f, 1f);
        private static readonly Color LabelColor = new Color(0.94f, 0.94f, 0.96f, 1f);
        private static readonly Color SelectedLabelColor = new Color(0.08f, 0.08f, 0.1f, 1f);
        private static readonly Color HintColor = new Color(0.62f, 0.66f, 0.74f, 1f);

        /// <summary>
        /// Yellow, Blue, Orange: the buttons that pick a column (or a character in a group). Read from YARG's help bar
        /// each time the keyboard opens (<see cref="YargBridge.HelpBarColors"/>); these are YARG's values as of nightly
        /// b4513 (Assets/Art/Menu/Data/NavigationIcons.asset), used when they can't be read.
        /// </summary>
        private static readonly Color[] DefaultFretColors =
        {
            new Color(0.9882353f, 0.8352941f, 0.28235295f, 1f),
            new Color(0.07058824f, 0.44313726f, 1f, 1f),
            new Color(1f, 0.5176471f, 0.07450981f, 1f),
        };

        /// <summary>Set by the controller: whether YARG's help bar colors can be read in this build.</summary>
        internal static bool ReadYargColors;

        /// <summary>
        /// The first screen's cells: what each opens, shown by example rather than named (Crono141, 2026-12-20:
        /// "NUMBERS &amp; SYMBOLS" didn't fit a third of the row).
        /// </summary>
        private static readonly string[] RootLabels = { "ABCDEF", "CLEAR", "123!@#" };

        /// <summary>Height of the fret-color stripe at the foot of each bottom-row cell.</summary>
        private const float StripeHeight = 6;
        private static readonly Color ShiftOnColor = new Color(0.35f, 0.6f, 1f, 1f);
        private const int Rows = KeyboardModel.BottomRow + 1;

        private readonly GameObject _root;
        private readonly TextMeshProUGUI _text;
        private readonly GameObject _header;
        private readonly GameObject[] _rows = new GameObject[Rows];
        private readonly Image[] _markers = new Image[Rows];
        private readonly Image[,] _cells = new Image[Rows, 3];
        private readonly TextMeshProUGUI[,] _labels = new TextMeshProUGUI[Rows, 3];
        private readonly TextMeshProUGUI _hint;
        private readonly Image[] _headerFrets = new Image[3];
        private readonly Image[] _stripes = new Image[3];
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
            for (int c = 0; c < 3; c++)
            {
                _headerFrets[c] = NewImage("Fret", _header.transform, DefaultFretColors[c]);
                Widen(_headerFrets[c].gameObject);
            }

            for (int r = 0; r < Rows; r++)
            {
                bool bottom = r == KeyboardModel.BottomRow;
                _rows[r] = NewRow(bottom ? "Bottom Row" : "Row " + r, panel.transform, bottom ? BottomRowHeight : RowHeight, 10);
                _markers[r] = NewMarker(_rows[r].transform);
                for (int c = 0; c < 3; c++)
                {
                    _cells[r, c] = NewImage("Cell", _rows[r].transform, CellColor);
                    Widen(_cells[r, c].gameObject);
                    _labels[r, c] = NewLabel(_cells[r, c].transform, bottom ? 32 : 44, TextAlignmentOptions.Center);
                    if (bottom) _stripes[c] = AddStripe(_cells[r, c].transform, DefaultFretColors[c]);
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
            UseYargColors();
            _root.SetActive(true);
            Render(model, style);
        }

        public void Hide() => _root.SetActive(false);

        public void Render(KeyboardModel model, InputStyle style)
        {
            _text.text = model.Text + "_";
            // The color header sits over the cells, which line up with Yellow / Blue / Orange in every view.
            _header.SetActive(true);

            RenderBottomRow(model);
            for (int r = 0; r < KeyboardModel.BottomRow; r++)
            {
                // The root and a group are one row: their cells side by side, on the middle row.
                bool rowVisible = model.View == KeyboardView.Grid || r == 1;
                _rows[r].SetActive(rowVisible);
                if (!rowVisible) continue;

                bool rowSelected = r == model.Row;
                _markers[r].color = rowSelected ? Color.white : MarkerColor;

                for (int c = 0; c < 3; c++)
                {
                    _cells[r, c].gameObject.SetActive(true);
                    // The root's labels may wrap onto two lines if a font draws them wider than a third of the row.
                    _labels[r, c].textWrappingMode = model.View == KeyboardView.Root ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;

                    bool cellSelected = rowSelected && c == model.Column;
                    _cells[r, c].color = cellSelected ? SelectedColor : rowSelected ? RowColor : CellColor;
                    _labels[r, c].color = cellSelected ? SelectedLabelColor : LabelColor;
                    _labels[r, c].text = CellText(model, r, c);
                }
            }

            _hint.text = Hint(model.View, style);
        }

        /// <summary>SPACE / DELETE / SHIFT, always shown, under the Yellow / Blue / Orange columns.</summary>
        private void RenderBottomRow(KeyboardModel model)
        {
            int r = KeyboardModel.BottomRow;
            bool rowSelected = model.IsOnBottomRow;
            _markers[r].color = rowSelected ? Color.white : MarkerColor;
            for (int c = 0; c < 3; c++)
            {
                bool cellSelected = rowSelected && c == model.Column;
                bool shiftOn = c == (int) BottomKey.Shift && model.ShiftArmed;
                _cells[r, c].color = cellSelected ? SelectedColor : shiftOn ? ShiftOnColor : rowSelected ? RowColor : CellColor;
                _labels[r, c].color = cellSelected ? SelectedLabelColor : LabelColor;
                _labels[r, c].text = (BottomKey) c switch
                {
                    BottomKey.Space => "space",
                    BottomKey.Delete => "delete",
                    _ => model.ShiftArmed ? "SHIFT on" : "shift",
                };
            }
        }

        private static string Hint(KeyboardView view, InputStyle style)
        {
            if (style == InputStyle.Drums)
            {
                return view switch
                {
                    KeyboardView.Root => "Kick: move     Green: choose     Blue pad: space / delete / shift     Red: close (keeps the text)",
                    KeyboardView.Grid => "Yellow / Blue pad: row     Kick: column     Green: open     Red: back",
                    _ => "Kick: next letter     Green: type     Blue pad: space / delete / shift     Red: back",
                };
            }
            return view switch
            {
                KeyboardView.Root => "Yellow / Blue / Orange: open     Down: space / delete / shift     Red: close (keeps the text)",
                KeyboardView.Grid => "Up / Down: row     Yellow / Blue / Orange, or Left / Right + Green: open     Red: back",
                _ => "Yellow / Blue / Orange, or Left / Right + Green: type (hold for a capital)     Down: space / delete / shift     Red: back",
            };
        }

        private static string CellText(KeyboardModel model, int row, int column)
        {
            switch (model.View)
            {
                case KeyboardView.Root:
                    return RootLabels[column];
                case KeyboardView.Grid:
                    return string.Join(" ", model.Grid.Cell(row, column).Select(Display));
                default:
                    return column < model.Group.Length ? Display(model.Group[column]) : "";
            }
        }

        /// <summary>
        /// Letters are shown lowercase, as a quick press types them (a long press types a capital). Space is shown by
        /// name, since YARG's font may not have a visible-space glyph.
        /// </summary>
        private static string Display(char c) => c == ' ' ? "space" : c.ToString();

        /// <summary>Colors the Yellow / Blue / Orange header and stripes like YARG's help bar buttons.</summary>
        private void UseYargColors()
        {
            Color[] colors = null;
            if (ReadYargColors)
            {
                try { colors = YargBridge.HelpBarColors(); }
                catch (System.Exception e)
                {
                    ReadYargColors = false;
                    KeyboardController.Log.LogWarning($"Couldn't read YARG's button colors; using the keyboard's own: {e.Message}");
                }
            }
            colors ??= DefaultFretColors;
            for (int c = 0; c < 3; c++)
            {
                var color = colors[c];
                color.a = 1f;
                _headerFrets[c].color = color;
                _stripes[c].color = color;
            }
        }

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

        /// <summary>A thin bar of a fret color along the foot of a cell: which colored button picks it.</summary>
        private static Image AddStripe(Transform cell, Color color)
        {
            var stripe = NewImage("Stripe", cell, color);
            var rect = (RectTransform) stripe.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, StripeHeight);
            return stripe;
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
