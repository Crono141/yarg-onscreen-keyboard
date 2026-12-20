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

    /// <summary>The hint line for each view and kind of player, like YARG's own help bar at the foot of its menus.</summary>
    public static class Hints
    {
        private const KeyInput Y = KeyInput.Yellow, B = KeyInput.Blue, O = KeyInput.Orange;

        public static IReadOnlyList<Hint> For(KeyboardView view, HintKind kind)
        {
            switch (kind)
            {
                case HintKind.Drums:
                    return view switch
                    {
                        KeyboardView.Root => new[]
                        {
                            new Hint("Next", O), new Hint("Select", KeyInput.Green),
                            new Hint("Space / Delete / Shift", B), new Hint("Close", KeyInput.Red),
                        },
                        KeyboardView.Grid => new[]
                        {
                            new Hint("Up", Y), new Hint("Down", B), new Hint("Next Column", O),
                            new Hint("Select", KeyInput.Green), new Hint("Back", KeyInput.Red),
                        },
                        _ => new[]
                        {
                            new Hint("Next", O), new Hint("Type", KeyInput.Green),
                            new Hint("Space / Delete / Shift", B), new Hint("Back", KeyInput.Red),
                        },
                    };

                case HintKind.Gamepad:
                    return new[]
                    {
                        new Hint("Move", KeyInput.Up, KeyInput.Left),
                        view == KeyboardView.Group ? new Hint("Type", "Capital", KeyInput.Green) : new Hint("Select", KeyInput.Green),
                        new Hint(view == KeyboardView.Root ? "Close" : "Back", "Delete", KeyInput.Red),
                    };

                default:
                    return view switch
                    {
                        KeyboardView.Root => new[]
                        {
                            new Hint("Open", Y, B, O), new Hint("Space / Delete / Shift", KeyInput.Up),
                            new Hint("Close", "Delete", KeyInput.Red),
                        },
                        KeyboardView.Grid => new[]
                        {
                            new Hint("Row", KeyInput.Up), new Hint("Open", Y, B, O),
                            new Hint("Back", "Delete", KeyInput.Red),
                        },
                        _ => new[]
                        {
                            new Hint("Type", "Capital", Y, B, O), new Hint("Space / Delete / Shift", KeyInput.Up),
                            new Hint("Back", "Delete", KeyInput.Red),
                        },
                    };
            }
        }
    }
}
