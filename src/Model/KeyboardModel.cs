using System;
using System.Text;

namespace YargOnscreenKeyboard.Model
{
    /// <summary>
    /// The inputs the keyboard reacts to. The plugin maps YARG's menu actions onto these one to one, so the same
    /// logic serves guitars, gamepads and drums, with the player's own bindings. Kept separate from YARG's enum so
    /// this file has no Unity or YARG references and can be unit-tested outside the game.
    /// </summary>
    public enum KeyInput
    {
        Up, Down, Left, Right, Green, Red, Yellow, Blue, Orange, Start, Select,
        /// <summary>Move the grid's column highlight one step right, wrapping around. The drums' kick sends this.</summary>
        CycleColumn,
    }

    public enum KeyboardView { Root, Grid, Group }

    public enum KeyboardResult
    {
        /// <summary>The input did nothing (e.g. Up on the top row).</summary>
        None,
        /// <summary>The cursor, view or text changed: redraw.</summary>
        Changed,
        /// <summary>The player finished: use <see cref="KeyboardModel.Text"/>.</summary>
        Done,
        /// <summary>The player backed out: <see cref="KeyboardModel.Text"/> is back to what it was on open.</summary>
        Cancelled,
    }

    public enum CaseMode
    {
        /// <summary>Type letters as they are in the layout (lowercase).</summary>
        Lower,
        /// <summary>Capitalize the first letter of the text and every letter after a space.</summary>
        Words,
        Upper,
    }

    /// <summary>
    /// State and rules of the on-screen keyboard: three views (root, 3x3 grid, group of three characters), each three
    /// rows tall to match the strum bar. Design: docs/DESIGN.md.
    ///
    /// Rules that apply everywhere: Up/Down move the row highlight and never wrap; Select deletes the last character;
    /// Red goes back one view, and at the root cancels. Every view opens with the middle row (and middle column)
    /// highlighted, so any row is at most one strum away. Going back from a group restores the grid cursor; going back
    /// from the grid lands on Done (the root's middle row), so Red + Green finishes and Red twice cancels. Start also
    /// finishes, but on nightly YARG's overshell takes the Start button, so nothing may rely on it.
    /// </summary>
    public sealed class KeyboardModel
    {
        private const int Middle = 1;
        private const int Last = KeyboardGrid.Size - 1;

        private readonly string _original;
        private readonly StringBuilder _text;
        private readonly int _maxLength;
        private readonly CaseMode _caseMode;

        private int _gridRow = Middle, _gridColumn = Middle;

        public KeyboardModel(string initialText = "", int maxLength = 0, CaseMode caseMode = CaseMode.Lower)
        {
            _original = initialText ?? "";
            _text = new StringBuilder(_original);
            _maxLength = maxLength;
            _caseMode = caseMode;
            View = KeyboardView.Root;
            Row = Middle;
        }

        public string Text => _text.ToString();
        public KeyboardView View { get; private set; }

        /// <summary>The highlighted row in the current view, 0 (top) to 2 (bottom).</summary>
        public int Row { get; private set; }

        /// <summary>In the grid: the highlighted column, 0 (Yellow) to 2 (Orange). In a group: the column it came from.</summary>
        public int Column => _gridColumn;

        /// <summary>The grid open in the Grid and Group views (letters or symbols); null at the root.</summary>
        public KeyboardGrid Grid { get; private set; }

        /// <summary>The characters listed in the Group view.</summary>
        public string Group => Grid?.Cell(_gridRow, _gridColumn) ?? "";

        public bool IsFull => _maxLength > 0 && _text.Length >= _maxLength;

        /// <param name="shifted">
        /// Type a letter as a capital, whatever the case mode. The plugin sends this for a long press on guitar and
        /// gamepad, and for the kick on drums. Only matters when the input types a character.
        /// </param>
        public KeyboardResult Apply(KeyInput input, bool shifted = false)
        {
            _shifted = shifted;
            try { return ApplyInput(input); }
            finally { _shifted = false; }
        }

        /// <summary>
        /// Types the character at <paramref name="index"/> (0-2) of the open group, as if its button had been pressed
        /// then. Used when the decision between a short and a long press comes after the highlight may have moved.
        /// </summary>
        public KeyboardResult Type(int index, bool shifted)
        {
            if (View != KeyboardView.Group) return KeyboardResult.None;
            _shifted = shifted;
            try { return TypeFromGroup(index); }
            finally { _shifted = false; }
        }

        private bool _shifted;

        private KeyboardResult ApplyInput(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Start:
                    return KeyboardResult.Done;
                case KeyInput.Select:
                    return Backspace();
                case KeyInput.Up:
                    return MoveRow(-1);
                case KeyInput.Down:
                    return MoveRow(+1);
            }

            switch (View)
            {
                case KeyboardView.Root: return ApplyRoot(input);
                case KeyboardView.Grid: return ApplyGrid(input);
                case KeyboardView.Group: return ApplyGroup(input);
                default: throw new InvalidOperationException(View.ToString());
            }
        }

        private KeyboardResult ApplyRoot(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Green:
                    switch (KeyboardLayout.Root[Row])
                    {
                        case RootItem.Letters: return OpenGrid(KeyboardLayout.Letters);
                        case RootItem.Symbols: return OpenGrid(KeyboardLayout.Symbols);
                        default: return KeyboardResult.Done;
                    }
                case KeyInput.Red:
                    _text.Clear().Append(_original);
                    return KeyboardResult.Cancelled;
                default:
                    return KeyboardResult.None;
            }
        }

        private KeyboardResult ApplyGrid(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Left: return MoveColumn(-1);
                case KeyInput.Right: return MoveColumn(+1);
                case KeyInput.CycleColumn: return SetColumn((_gridColumn + 1) % KeyboardGrid.Size);
                case KeyInput.Green: return OpenGroup(_gridColumn);
                case KeyInput.Yellow: return OpenGroup(0);
                case KeyInput.Blue: return OpenGroup(1);
                case KeyInput.Orange: return OpenGroup(2);
                case KeyInput.Red:
                    Grid = null;
                    View = KeyboardView.Root;
                    Row = Middle;
                    return KeyboardResult.Changed;
                default:
                    return KeyboardResult.None;
            }
        }

        private KeyboardResult ApplyGroup(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Green: return TypeFromGroup(Row);
                case KeyInput.Yellow: return TypeFromGroup(0);
                case KeyInput.Blue: return TypeFromGroup(1);
                case KeyInput.Orange: return TypeFromGroup(2);
                case KeyInput.Red:
                    View = KeyboardView.Grid;
                    Row = _gridRow;
                    return KeyboardResult.Changed;
                default:
                    return KeyboardResult.None;
            }
        }

        private KeyboardResult OpenGrid(KeyboardGrid grid)
        {
            Grid = grid;
            View = KeyboardView.Grid;
            Row = _gridRow = Middle;
            _gridColumn = Middle;
            return KeyboardResult.Changed;
        }

        private KeyboardResult OpenGroup(int column)
        {
            if (Grid.Cell(Row, column).Length == 0) return KeyboardResult.None;
            _gridRow = Row;
            _gridColumn = column;
            View = KeyboardView.Group;
            Row = Math.Min(Middle, Group.Length - 1);
            return KeyboardResult.Changed;
        }

        /// <summary>Types one character, then returns to the grid with the cursor in the middle, ready for the next.</summary>
        private KeyboardResult TypeFromGroup(int index)
        {
            string group = Group;
            if (index < 0 || index >= group.Length) return KeyboardResult.None;
            if (!IsFull) _text.Append(ApplyCase(group[index]));

            View = KeyboardView.Grid;
            Row = _gridRow = Middle;
            _gridColumn = Middle;
            return KeyboardResult.Changed;
        }

        private char ApplyCase(char c)
        {
            if (!char.IsLetter(c)) return c;
            if (_shifted) return char.ToUpperInvariant(c);
            switch (_caseMode)
            {
                case CaseMode.Upper:
                    return char.ToUpperInvariant(c);
                case CaseMode.Words:
                    bool wordStart = _text.Length == 0 || _text[_text.Length - 1] == ' ';
                    return wordStart ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
                default:
                    return char.ToLowerInvariant(c);
            }
        }

        private KeyboardResult Backspace()
        {
            if (_text.Length == 0) return KeyboardResult.None;
            _text.Length--;
            return KeyboardResult.Changed;
        }

        private KeyboardResult MoveRow(int delta)
        {
            int rows = View == KeyboardView.Group ? Group.Length : KeyboardGrid.Size;
            int row = Math.Max(0, Math.Min(rows - 1, Row + delta));
            if (row == Row) return KeyboardResult.None;
            Row = row;
            return KeyboardResult.Changed;
        }

        private KeyboardResult MoveColumn(int delta) => SetColumn(Math.Max(0, Math.Min(Last, _gridColumn + delta)));

        private KeyboardResult SetColumn(int column)
        {
            if (column == _gridColumn) return KeyboardResult.None;
            _gridColumn = column;
            return KeyboardResult.Changed;
        }

        /// <summary>
        /// Points the highlight in a direction, for gamepads and d-pads: -1/0/+1 vertically (up/none/down) and
        /// horizontally (left/none/right), so the eight directions and the center cover the 3x3 grid. The caller sends
        /// (0, 0) when the stick or d-pad returns to neutral, which snaps back to the middle. At the root and in a group
        /// only the vertical direction counts.
        /// </summary>
        public KeyboardResult Point(int vertical, int horizontal)
        {
            int rows = View == KeyboardView.Group ? Group.Length : KeyboardGrid.Size;
            int row = Math.Max(0, Math.Min(rows - 1, Middle + Math.Sign(vertical)));
            int column = View == KeyboardView.Grid ? Middle + Math.Sign(horizontal) : _gridColumn;
            if (row == Row && column == _gridColumn) return KeyboardResult.None;
            Row = row;
            _gridColumn = column;
            return KeyboardResult.Changed;
        }
    }
}
