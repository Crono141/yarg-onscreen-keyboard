namespace YargOnscreenKeyboard.Game
{
    /// <summary>How a player's menu actions drive the keyboard. Which physical button sends which action is up to YARG's bindings.</summary>
    public enum InputStyle
    {
        /// <summary>Guitars and the computer keyboard: Up/Down step the highlight; Yellow/Blue/Orange open a column.</summary>
        Strum,
        /// <summary>Drums: yellow/blue pads (Up/Down) step rows; the kick (Orange) moves the column right, wrapping.</summary>
        Drums,
        /// <summary>Gamepads, keys, MIDI-pro adapters: the held d-pad or stick points at a cell; neutral is the middle.</summary>
        Pointer,
    }

    /// <summary>The config setting: Auto picks per player (see YargBridge.StyleOf); the others force one style for everyone.</summary>
    public enum InputStyleSetting { Auto, Strum, Drums, Pointer }
}
