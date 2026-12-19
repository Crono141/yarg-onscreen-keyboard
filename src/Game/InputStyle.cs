namespace YargOnscreenKeyboard.Game
{
    /// <summary>
    /// How a player's menu actions drive the keyboard. Which physical button sends which action is up to the player's
    /// own YARG menu bindings; the style only covers the one thing drums lack: a way to move left and right.
    /// </summary>
    public enum InputStyle
    {
        /// <summary>Guitars, gamepads, keys, the computer keyboard: Up/Down/Left/Right step the highlight.</summary>
        Strum,
        /// <summary>Drums: yellow/blue pads (Up/Down) step rows; the kick (Orange) moves the column right, wrapping.</summary>
        Drums,
    }

    /// <summary>The config setting: Auto picks by the player's profile (drums or not); the others force one style for everyone.</summary>
    public enum InputStyleSetting { Auto, Strum, Drums }
}
