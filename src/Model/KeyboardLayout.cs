using System.Collections.Generic;

namespace YargOnscreenKeyboard.Model
{
    /// <summary>
    /// A 3x3 grid of cells. Each cell holds up to three characters, which open as a vertical list (a "group").
    /// Rows are the strum bar's up / middle / down; columns are the Yellow / Blue / Orange frets.
    /// </summary>
    public sealed class KeyboardGrid
    {
        public const int Size = 3;

        public readonly string Name;
        private readonly string[,] _cells;

        public KeyboardGrid(string name, string[,] cells)
        {
            Name = name;
            _cells = cells;
        }

        /// <summary>The characters of one cell, in order. Space is a plain ' '.</summary>
        public string Cell(int row, int column) => _cells[row, column] ?? "";
    }

    /// <summary>The grids the keyboard offers. Letters are stored lowercase; the model applies case when typing.</summary>
    public static class KeyboardLayout
    {
        public static readonly KeyboardGrid Letters = new KeyboardGrid("Letters", new[,]
        {
            { "abc", "def", "ghi" },
            { "jkl", "mno", "pqr" },
            { "stu", "vwx", "yz'" }, // the apostrophe for titles like "Don't Stop Believin'" (Crono141, 2026-12-20)
        });

        /// <summary>
        /// Digits first, then the symbols that turn up in song titles, artists and charter names. No space: the bottom
        /// row's SPACE is always there (it was in the last cell until 0.10.0, which looked like a symbol).
        /// </summary>
        public static readonly KeyboardGrid Symbols = new KeyboardGrid("Numbers & Symbols", new[,]
        {
            { "123", "456", "789" },
            { "0.,", "'-&", "!?:" },
            { "()/", "+#@", "_$*" },
        });

        /// <summary>
        /// The root view's one row, left to right under Yellow / Blue / Orange, so a fret opens each with one press
        /// (Crono141, 2026-12-20; it was one column, chosen with the strum bar and Green).
        /// </summary>
        public static readonly IReadOnlyList<RootItem> Root = new[] { RootItem.Letters, RootItem.Clear, RootItem.Symbols };
    }

    /// <summary>
    /// The root's cells. Clear empties the text field and keeps the keyboard open. (It was Done until Crono141, 2026-12-19:
    /// Red at the root now closes the keyboard keeping the text, so mashing Red never loses a search filter.)
    /// </summary>
    public enum RootItem { Letters, Clear, Symbols }

    /// <summary>The bottom row, in every view, lined up with the Yellow / Blue / Orange columns.</summary>
    public enum BottomKey { Space, Delete, Shift }
}
