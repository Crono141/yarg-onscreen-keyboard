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
        /// <summary>The player closed the keyboard (Red at the root, or Start): keep <see cref="KeyboardModel.Text"/>.</summary>
        Done,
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
    /// State and rules of the on-screen keyboard. The views: the root (Letters / Clear / Numbers &amp; Symbols, one row),
    /// a 3x3 grid of character groups, and one group: its three characters side by side in one row. Every view also has
    /// a bottom row that is always there: SPACE / DELETE / SHIFT. Columns line up with Yellow / Blue / Orange.
    /// Design: docs/DESIGN.md.
    ///
    /// Rules that apply everywhere: Up/Down move the row highlight and never wrap (down from the last row reaches the
    /// bottom row); Select deletes the last character; Red goes back one view, and at the root closes the keyboard
    /// keeping the text (so mashing Red never loses a search filter). Views opened going forward start in the middle;
    /// going back restores where the cursor was (back to the root highlights the grid you came from). Start also
    /// closes, but on nightly YARG's overshell takes the Start button. The bottom row's actions leave the view and cursor
    /// where they are, so deleting several characters is Green, Green, Green.
    /// </summary>
    public sealed class KeyboardModel
    {
        private const int Middle = 1;
        private const int Last = KeyboardGrid.Size - 1;

        /// <summary>The index of the bottom row (SPACE / DELETE / SHIFT) in every view.</summary>
        public const int BottomRow = KeyboardGrid.Size;

        private readonly StringBuilder _text;
        private readonly int _maxLength;
        private readonly CaseMode _caseMode;

        private int _gridRow = Middle, _gridColumn = Middle;
        private int _bottomColumn = Middle;
        private int _groupColumn = Middle;
        /// <summary>The root's highlighted cell: Letters to start with, so Green alone starts typing (never clears).</summary>
        private int _rootColumn;
        private bool _shifted;

        public KeyboardModel(string initialText = "", int maxLength = 0, CaseMode caseMode = CaseMode.Lower)
        {
            _text = new StringBuilder(initialText ?? "");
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
        /// The highlighted column, 0 (Yellow) to 2 (Orange): on the bottom row, its cell; at the root, Letters / Clear /
        /// Numbers &amp; Symbols; in a group, the character; in the grid, the grid's column.
        /// </summary>
        public int Column => IsOnBottomRow ? _bottomColumn : View switch
        {
            KeyboardView.Root => _rootColumn,
            KeyboardView.Group => _groupColumn,
            _ => _gridColumn,
        };

        /// <summary>The root cell highlighted (when not on the bottom row).</summary>
        public RootItem RootSelection => KeyboardLayout.Root[_rootColumn];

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

        /// <summary>The root: one row of three; a fret opens its cell at once, Green the highlighted one.</summary>
        private KeyboardResult ApplyRoot(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Green: return ActivateRoot(_rootColumn);
                case KeyInput.Yellow: return ActivateRoot(0);
                case KeyInput.Blue: return ActivateRoot(1);
                case KeyInput.Orange: return ActivateRoot(2);
                case KeyInput.Left: return SetRootColumn(Math.Max(0, _rootColumn - 1));
                case KeyInput.Right: return SetRootColumn(Math.Min(Last, _rootColumn + 1));
                case KeyInput.CycleColumn: return SetRootColumn((_rootColumn + 1) % KeyboardGrid.Size);
                case KeyInput.Red: return KeyboardResult.Done;
                default: return KeyboardResult.None;
            }
        }

        private KeyboardResult ActivateRoot(int column)
        {
            _rootColumn = column;
            switch (KeyboardLayout.Root[column])
            {
                case RootItem.Letters: return OpenGrid(KeyboardLayout.Letters);
                case RootItem.Symbols: return OpenGrid(KeyboardLayout.Symbols);
                default:
                    if (_text.Length == 0) return KeyboardResult.None;
                    _text.Clear();
                    return KeyboardResult.Changed;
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
                    // Back to the root on the grid's own cell, so Red then Green re-enters it (never Clear by accident).
                    _rootColumn = Grid == KeyboardLayout.Symbols ? 2 : 0;
                    Row = Middle;
                    Grid = null;
                    View = KeyboardView.Root;
                    return KeyboardResult.Changed;
                default:
                    return KeyboardResult.None;
            }
        }

        private KeyboardResult ApplyGroup(KeyInput input)
        {
            switch (input)
            {
                case KeyInput.Left: return SetGroupColumn(Math.Max(0, _groupColumn - 1));
                case KeyInput.Right: return SetGroupColumn(Math.Min(GroupLast, _groupColumn + 1));
                case KeyInput.CycleColumn: return SetGroupColumn((_groupColumn + 1) % (GroupLast + 1));
                case KeyInput.Green: return TypeFromGroup(_groupColumn);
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
            Row = Middle; // a group's characters are one row, side by side
            _groupColumn = Middle;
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
            int row;
            if (View != KeyboardView.Grid)
                row = delta > 0 ? BottomRow : Middle; // the root's or the group's one row, and the bottom row
            else
                row = Math.Max(0, Math.Min(BottomRow, Row + delta));
            if (row == Row) return KeyboardResult.None;

            // The column carries over between the grid or group and the bottom row: they share the three color columns.
            if (row == BottomRow)
            {
                _bottomColumn = View switch
                {
                    KeyboardView.Grid => _gridColumn,
                    KeyboardView.Group => _groupColumn,
                    _ => _rootColumn,
                };
            }
            else if (IsOnBottomRow)
            {
                if (View == KeyboardView.Grid) _gridColumn = _bottomColumn;
                else if (View == KeyboardView.Group) _groupColumn = Math.Min(_bottomColumn, GroupLast); // "yz" has no third
                else _rootColumn = _bottomColumn;
            }

            Row = row;
            return KeyboardResult.Changed;
        }

        private KeyboardResult SetRootColumn(int column)
        {
            if (column == _rootColumn) return KeyboardResult.None;
            _rootColumn = column;
            return KeyboardResult.Changed;
        }

        /// <summary>The group's last character: a group can be shorter than three ("yz").</summary>
        private int GroupLast => Math.Max(0, Group.Length - 1);

        private KeyboardResult SetGroupColumn(int column)
        {
            if (column == _groupColumn) return KeyboardResult.None;
            _groupColumn = column;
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
