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
        private const float PanelWidth = 980, RowHeight = 96, BottomRowHeight = 72, TopOffset = 215;

        private static readonly Color PanelColor = new Color(0.05f, 0.05f, 0.08f, 0.96f);
        private static readonly Color TextBoxColor = new Color(0.11f, 0.12f, 0.16f, 1f);
        private static readonly Color CellColor = new Color(0.16f, 0.17f, 0.22f, 1f);
        private static readonly Color RowColor = new Color(0.25f, 0.27f, 0.36f, 1f);
        // The highlighted cell is drawn like the music library's selected song (YargLook): it was yellow until 0.10.0,
        // which looked like the Yellow column, then near white; Crono141 asked for the song list's highlight (2026-12-20).
        private static readonly Color MarkerColor = new Color(0.3f, 0.3f, 0.36f, 1f);
        private static readonly Color LabelColor = new Color(0.94f, 0.94f, 0.96f, 1f);
        private static readonly Color SelectedLabelColor = Color.white;

        /// <summary>The help bar's label color for buttons at rest (YARG's HelpBarButton "cool grey").</summary>
        private static readonly Color HintColor = new Color(123 / 255f, 127 / 255f, 154 / 255f, 1f);
        private const float GlyphHeight = 30, HintFontSize = 20, HoldFontSize = 14;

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
        private static readonly Color ShiftOnColor = new Color(0.36f, 0.38f, 0.5f, 1f);
        private const int Rows = KeyboardModel.BottomRow + 1;

        private readonly GameObject _root;
        private readonly TextMeshProUGUI _text;
        private readonly GameObject _header;
        private readonly GameObject[] _rows = new GameObject[Rows];
        private readonly Image[] _markers = new Image[Rows];
        private readonly Image[,] _cells = new Image[Rows, 3];
        private readonly TextMeshProUGUI[,] _labels = new TextMeshProUGUI[Rows, 3];
        private readonly Image[,] _fades = new Image[Rows, 3];
        private readonly Transform _hintRow;
        private (KeyboardView, HintKind, bool, bool)? _hintShown;
        private readonly Image[] _headerFrets = new Image[3];
        private readonly Image[] _stripes = new Image[3];
        private TMP_FontAsset _font;
        // The look that goes with the font (face, outline, shadow): a font's own default material can have a heavy
        // outline that YARG never shows (Crono141 saw thick black borders, 2026-12-21).
        private Material _fontMaterial;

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
            // Just under the music library's header (Crono141, 2026-12-20): at the foot of the screen it covered YARG's
            // help bar and the players' strip.
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -TopOffset);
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
                    _fades[r, c] = NewImage("Fade", _cells[r, c].transform, Color.white);
                    Stretch(_fades[r, c].transform);
                    _fades[r, c].gameObject.SetActive(false);
                    _labels[r, c] = NewLabel(_cells[r, c].transform, bottom ? 32 : 44, TextAlignmentOptions.Center);
                    if (bottom) _stripes[c] = AddStripe(_cells[r, c].transform, DefaultFretColors[c]);
                }
            }

            var hintRow = NewRow("Hints", panel.transform, 56, 32);
            hintRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            hintRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            _hintRow = hintRow.transform;

            _root.SetActive(false);
        }

        /// <param name="field">The text field being typed into: its text's font and look are the keyboard's.</param>
        public void Show(KeyboardModel model, HintKind hints, TMP_InputField field = null)
        {
            UseYargFont(field);
            UseYargColors();
            _hintShown = null; // the glyphs may have loaded since last time
            _root.SetActive(true);
            Render(model, hints);
        }

        public void Hide() => _root.SetActive(false);

        public void Render(KeyboardModel model, HintKind hints)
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
                    Paint(r, c, cellSelected, rowSelected ? RowColor : CellColor);
                    _labels[r, c].text = CellText(model, r, c);
                }
            }

            ShowHints(model.View, hints, model.IsOnBottomRow);
        }

        /// <summary>A cell at rest is a flat color; the highlighted one is the song list's selected-row look.</summary>
        private void Paint(int r, int c, bool selected, Color rest)
        {
            var cell = _cells[r, c];
            cell.sprite = selected ? YargLook.Selected : null;
            cell.color = selected ? Color.white : rest;
            var fade = _fades[r, c];
            if (selected) fade.sprite = YargLook.Fade;
            fade.gameObject.SetActive(selected);
            _labels[r, c].color = selected ? SelectedLabelColor : LabelColor;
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
                Paint(r, c, cellSelected, shiftOn ? ShiftOnColor : rowSelected ? RowColor : CellColor);
                _labels[r, c].text = (BottomKey) c switch
                {
                    BottomKey.Space => "Space",
                    BottomKey.Delete => "Delete",
                    _ => model.ShiftArmed ? "Shift On" : "Shift",
                };
            }
        }

        /// <summary>
        /// The hint line, like YARG's help bar: each instruction is YARG's glyphs for its buttons (colored like the help
        /// bar's) and a label in capitals. A glyph YARG doesn't have becomes the button's name. Rebuilt only when it changes.
        /// </summary>
        private void ShowHints(KeyboardView view, HintKind kind, bool onBottomRow)
        {
            var key = (view, kind, onBottomRow, YargLook.ReadGlyphs);
            if (_hintShown == key) return;
            _hintShown = key;

            for (int i = _hintRow.childCount - 1; i >= 0; i--)
            {
                var old = _hintRow.GetChild(i).gameObject;
                old.SetActive(false); // Destroy waits for the end of the frame; this keeps it out of the layout now
                Object.Destroy(old);
            }

            foreach (var hint in Hints.For(view, kind, onBottomRow))
            {
                var item = NewRow("Hint", _hintRow, GlyphHeight, 8);
                item.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                item.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var missing = new System.Collections.Generic.List<string>();
                foreach (var button in hint.Buttons)
                {
                    var sprite = YargLook.Glyph(button, out var color);
                    if (sprite == null) { missing.Add(ButtonName(button)); continue; }
                    var glyph = NewImage("Glyph", item.transform, color);
                    glyph.sprite = sprite;
                    glyph.preserveAspect = true;
                    var layout = glyph.gameObject.AddComponent<LayoutElement>();
                    layout.preferredHeight = layout.minHeight = GlyphHeight;
                    float aspect = sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : 1f;
                    layout.preferredWidth = layout.minWidth = GlyphHeight * aspect;
                }

                // The label, and under it what holding does, like the help bar's "SORT BY..." / "(HOLD) FILTERS".
                var words = new GameObject("Words", typeof(RectTransform));
                words.transform.SetParent(item.transform, false);
                var stack = words.AddComponent<VerticalLayoutGroup>();
                stack.childAlignment = TextAnchor.MiddleLeft;
                stack.childControlWidth = stack.childControlHeight = true;
                stack.childForceExpandWidth = stack.childForceExpandHeight = false;
                stack.spacing = -2;

                string text = (missing.Count > 0 ? string.Join(" / ", missing) + ": " : "") + hint.Label;
                HintLabel(words.transform, text, HintFontSize);
                if (hint.Hold != null) HintLabel(words.transform, "(Hold) " + hint.Hold, HoldFontSize);
            }
        }

        private void HintLabel(Transform parent, string text, float size)
        {
            var label = NewLabel(parent, size, TextAlignmentOptions.MidlineLeft);
            label.text = text.ToUpperInvariant();
            label.color = HintColor;
            label.overflowMode = TextOverflowModes.Overflow;
            if (_font != null) label.font = _font;
            if (_fontMaterial != null) label.fontSharedMaterial = _fontMaterial;
        }

        private static string ButtonName(KeyInput button) => button switch
        {
            KeyInput.Up or KeyInput.Down => "Up / Down",
            KeyInput.Left or KeyInput.Right => "D-pad",
            _ => button.ToString(),
        };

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

        /// <summary>
        /// Takes the font and its look from the text field being typed into, so the keyboard looks like part of the
        /// game: each time it opens, since fields differ. Only if the field has no text of its own, from a text YARG is
        /// showing (whichever Unity lists first, which can change, so then only the first time).
        /// </summary>
        private void UseYargFont(TMP_InputField field)
        {
            TMP_Text source = field != null ? field.textComponent : null;
            if (source == null || source.font == null) source = field != null ? field.placeholder as TMP_Text : null;
            if (source == null || source.font == null)
            {
                if (_font != null) return;
                source = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(t => t.font != null && !t.transform.IsChildOf(_root.transform));
            }
            _font = source != null ? source.font : TMP_Settings.defaultFontAsset;
            _fontMaterial = source != null ? source.fontSharedMaterial : null;
            if (_font == null) return;
            foreach (var label in _root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                label.font = _font;
                if (_fontMaterial != null) label.fontSharedMaterial = _fontMaterial;
            }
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

        private static void Stretch(Transform child)
        {
            var rect = (RectTransform) child;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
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
