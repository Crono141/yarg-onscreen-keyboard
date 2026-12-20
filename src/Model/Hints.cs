using System.Collections.Generic;

namespace YargOnscreenKeyboard.Model
{
    /// <summary>
    /// Which instructions the hint line shows: picked from the player who opened the keyboard (Crono141, 2026-12-20).
    /// Only the hints differ: guitars and gamepads drive the keyboard the same way.
    /// </summary>
    public enum HintKind
    {
        /// <summary>Guitars, keys and anything else with colored buttons: the frets open, strum moves the row.</summary>
        Guitar,
        /// <summary>Gamepads and the computer keyboard: the d-pad or stick moves, Green picks, Red goes back.</summary>
        Gamepad,
        /// <summary>Drum kits: yellow pad up, blue pad down, the kick moves between columns, Green picks.</summary>
        Drums,
    }

    /// <summary>
    /// One instruction on the hint line: YARG's glyphs for <see cref="Buttons"/>, then <see cref="Label"/>, with
    /// <see cref="Hold"/> (what holding does) under it in smaller type, as YARG's help bar shows "(HOLD) FILTERS". Up
    /// stands for YARG's up/down glyph, Left for its left/right (d-pad) glyph.
    /// </summary>
    public sealed class Hint
    {
        public readonly KeyInput[] Buttons;
        public readonly string Label;
        public readonly string Hold;

        public Hint(string label, params KeyInput[] buttons) : this(label, null, buttons) { }

        public Hint(string label, string hold, params KeyInput[] buttons)
        {
            Label = label;
            Hold = hold;
            Buttons = buttons;
        }
    }

    /// <summary>
    /// The hint line for each view and kind of player, like YARG's own help bar at the foot of its menus. The colored
    /// buttons read in the order they sit on the instrument: a guitar's frets (Green, Red, Yellow, Blue, Orange), or a
    /// kit's pads left to right (Red, Yellow, Blue, Green) with the kick last. The d-pad and strum come after them.
    /// </summary>
    public static class Hints
    {
        private const KeyInput Y = KeyInput.Yellow, B = KeyInput.Blue, O = KeyInput.Orange;
        private const KeyInput G = KeyInput.Green, R = KeyInput.Red;

        public static IReadOnlyList<Hint> For(KeyboardView view, HintKind kind, bool onBottomRow = false)
        {
            bool root = view == KeyboardView.Root && !onBottomRow;
            bool group = view == KeyboardView.Group && !onBottomRow;
            string redLabel = root ? "Close" : "Back";

            switch (kind)
            {
                case HintKind.Drums:
                    // A pad can't be held, so drums have no hold actions: they delete and shift on the bottom row.
                    return new[]
                    {
                        new Hint(redLabel, R), new Hint("Up", Y), new Hint("Down", B),
                        new Hint(group ? "Type" : "Select", G), new Hint("Next Column", O),
                    };

                case HintKind.Gamepad:
                    return new[]
                    {
                        group ? new Hint("Type", "Capital", G) : new Hint("Select", G),
                        new Hint(redLabel, "Delete", R),
                        new Hint("Move", KeyInput.Up, KeyInput.Left),
                    };

                default:
                    if (onBottomRow)
                    {
                        return new[]
                        {
                            new Hint(redLabel, "Delete", R), new Hint("Space", Y), new Hint("Delete", B), new Hint("Shift", O),
                            new Hint("Row", KeyInput.Up),
                        };
                    }

                    return view switch
                    {
                        KeyboardView.Root => new[]
                        {
                            new Hint("Close", "Delete", R), new Hint("Letters", Y), new Hint("Clear", B), new Hint("Symbols", O),
                        },
                        KeyboardView.Grid => new[]
                        {
                            new Hint("Back", "Delete", R), new Hint("Open", Y, B, O), new Hint("Row", KeyInput.Up),
                        },
                        _ => new[]
                        {
                            new Hint("Back", "Delete", R), new Hint("Type", "Capital", Y, B, O), new Hint("Row", KeyInput.Up),
                        },
                    };
            }
        }

        /// <summary>
        /// What a drum kit's buttons mean on the keyboard: the yellow and blue cymbals step rows like the pads (so the
        /// hints' "Yellow: Up, Blue: Down" is true of either), and the kick moves the column highlight.
        /// </summary>
        public static KeyInput ForDrums(KeyInput input) => input switch
        {
            KeyInput.Yellow => KeyInput.Up,
            KeyInput.Blue => KeyInput.Down,
            KeyInput.Orange => KeyInput.CycleColumn,
            _ => input,
        };
    }
}
