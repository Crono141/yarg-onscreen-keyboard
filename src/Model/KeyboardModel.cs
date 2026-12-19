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
        /// <summary>Move the column highlight one step right, wrapping around. The drums' kick sends this.</summary>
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
    /// State and rules of the on-screen keyboard. Every view has three main rows (matching the strum bar) plus a bottom
    /// row that is always there: SPACE / DELETE / SHIFT, lined up with the Yellow / Blue / Orange columns. The views:
    /// the root (Letters / Done / Numbers & Symbols), a 3x3 grid of character groups, and one group of three characters.
    /// Design: docs/DESIGN.md.
    ///
    /// Rules that apply everywhere: Up/Down move the row highlight and never wrap (down from the last main row reaches
    /// the bottom row); Select deletes the last character; Red goes back one view, and at the root cancels. Every view
    /// opens with the middle row (and middle column) highlighted. Going back from a group restores the grid cursor;
    /// going back from the grid lands on Done, so Red + Green finishes and Red twice cancels. Start also finishes, but
    /// on nightly YARG's overshell takes the Start button, so nothing may rely on it. The bottom row's actions leave
    /// the view and cursor where they are, so deleting several characters is Green, Green, Green.
    /// </summary>
    public sealed class KeyboardModel
    {
        private const int Middle = 1;
        private const int Last = KeyboardGrid.Size - 1;

        /// <summary>The index of the bottom row (SPACE / DELETE / SHIFT) in every view.</summary>
        public const int BottomRow = KeyboardGrid.Size;

        private readonly string _original;
        private readonly StringBuilder _text;
        private readonly int _maxLength;
        private readonly CaseMode _caseMode;

        private int _gridRow = Middle, _gridColumn = Middle;
        private int _bottomColumn = Middle;
        private bool _shifted;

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

        /// <summary>The highlighted row: 0 (top) to 2 are the view's own rows, <see cref="BottomRow"/> is the bottom row.</summary>
        public int Row { get; private set; }

        public bool IsOnBottomRow => Row == BottomRow;

        /// <summary>
        /// The highlighted column, 0 (Yellow) to 2 (Orange): on the bottom row, its cell; in the grid, the grid's column;
        /// in a group, the column the group came from.
        /// </summary>
        public int Column => IsOnBottomRow ? _bottomColumn : _gridColumn;

        /// <summary>The grid open in the Grid and Group views (letters or symbols); null at the root.</summary>
        public KeyboardGrid Grid { get; private set; }

        /// <summary>The characters listed in the Group view.</summary>
        public string Group => Grid?.Cell(_gridRow, _gridColumn) ?? "";

        public bool IsFull => _maxLength > 0 && _text.Length >= _maxLength;

        /// <summary>SHIFT was chosen on the bottom row: the next letter typed is a capital.</summary>
        public bool ShiftArmed { get; private set; }

        /// <param name="shifted">
        /// Type a letter as a capital, whatever the case mode. The plugin sends this for a long press on guitar and
        /// gamepad. Only matters when the input types a character.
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

            if (IsOnBottomRow && input != KeyInput.Red) return ApplyBottom(input);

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
                case KeyInput.Left: return SetGridColumn(Math.Max(0, _gridColumn - 1));
                case KeyInput.Right: return SetGridColumn(Math.Min(Last, _gridColumn + 1));
                case KeyInput.CycleColumn: return SetGridColumn((_gridColumn + 1) % KeyboardGrid.Size);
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

        /// <summary>The bottom row, in any view. Its actions leave the view and cursor where they are.</summary>
        private KeyboardResult ApplyBottom(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Green: return ActivateBottom(_bottomColumn);
                case KeyInput.Yellow: return ActivateBottom(0);
                case KeyInput.Blue: return ActivateBottom(1);
                case KeyInput.Orange: return ActivateBottom(2);
                case KeyInput.Left: return SetBottomColumn(Math.Max(0, _bottomColumn - 1));
                case KeyInput.Right: return SetBottomColumn(Math.Min(Last, _bottomColumn + 1));
                case KeyInput.CycleColumn: return SetBottomColumn((_bottomColumn + 1) % KeyboardGrid.Size);
                default: return KeyboardResult.None;
            }
        }

        private KeyboardResult ActivateBottom(int column)
        {
            switch ((BottomKey) column)
            {
                case BottomKey.Space:
                    if (IsFull) return KeyboardResult.None;
                    _text.Append(' ');
                    return KeyboardResult.Changed;
                case BottomKey.Delete:
                    return Backspace();
                default:
                    ShiftArmed = !ShiftArmed;
                    return KeyboardResult.Changed;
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
            Row = Middle;
            return KeyboardResult.Changed;
        }

        /// <summary>Types one character, then returns to the grid with the cursor in the middle, ready for the next.</summary>
        private KeyboardResult TypeFromGroup(int index)
        {
            string group = Group;
            if (index < 0 || index >= group.Length) return KeyboardResult.None;
            if (!IsFull)
            {
                char c = group[index];
                _text.Append(ApplyCase(c));
                if (char.IsLetter(c)) ShiftArmed = false;
            }

            View = KeyboardView.Grid;
            Row = _gridRow = Middle;
            _gridColumn = Middle;
            return KeyboardResult.Changed;
        }

        private char ApplyCase(char c)
        {
            if (!char.IsLetter(c)) return c;
            if (_shifted || ShiftArmed) return char.ToUpperInvariant(c);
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
            int row = Math.Max(0, Math.Min(BottomRow, Row + delta));
            if (row == Row) return KeyboardResult.None;

            // The column carries over between the grid and the bottom row, which share the three color columns.
            if (row == BottomRow) _bottomColumn = View == KeyboardView.Grid ? _gridColumn : Middle;
            else if (IsOnBottomRow && View == KeyboardView.Grid) _gridColumn = _bottomColumn;

            Row = row;
            return KeyboardResult.Changed;
        }

        private KeyboardResult SetGridColumn(int column)
        {
            if (column == _gridColumn) return KeyboardResult.None;
            _gridColumn = column;
            return KeyboardResult.Changed;
        }

        private KeyboardResult SetBottomColumn(int column)
        {
            if (column == _bottomColumn) return KeyboardResult.None;
            _bottomColumn = column;
            return KeyboardResult.Changed;
        }
    }
}
