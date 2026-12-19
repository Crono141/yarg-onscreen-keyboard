using BepInEx;
using UnityEngine;
using YargOnscreenKeyboard.Game;

namespace YargOnscreenKeyboard
{
    /// <summary>
    /// Entry point. The keyboard lives on its own persistent object (BepInEx's own manager object can be destroyed by
    /// some games on scene load; YargNetplay does the same).
    /// </summary>
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            KeyboardController.Log = Logger;
            KeyboardController.OpenOnFocus = Config.Bind("Open", "OnTextFieldFocus", true,
                "Open the keyboard when a text field gets focus: a mouse click, or a dialog focusing its own field. " +
                "Not when the computer keyboard was just used (Tab is YARG's Search key): that player is typing for real.");
            KeyboardController.OpenHoldButton = Config.Bind("Open", "HoldButton", HoldButton.Select,
                "Menu button that opens the keyboard when held on a screen with a text field (the music library's search " +
                "box, a rename dialog). A short press still does its normal job in YARG's menus. None turns it off. " +
                "Start is taken by YARG's overshell in recent nightlies, and Yellow/Blue/Orange have jobs in the music " +
                "library, so Select is the best choice where it works.");
            KeyboardController.OpenHoldSeconds = Config.Bind("Open", "HoldSeconds", 0.5f,
                "How long the hold button must be held.");
            KeyboardController.StyleSetting = Config.Bind("Input", "Style", InputStyleSetting.Auto,
                "How menu actions drive the keyboard. Auto picks per player: a drums profile steps rows with the " +
                "yellow/blue pads and moves between columns with the kick; a guitar steps with the strum bar and opens " +
                "columns with the yellow/blue/orange frets; anything else (gamepad, keys, MIDI-pro adapter) points at a " +
                "cell with the held d-pad or stick, back to the middle when released. Strum, Drums or Pointer force " +
                "one style for everyone. The computer keyboard always steps with the arrow keys.");
            KeyboardController.CapitalHoldSeconds = Config.Bind("Typing", "CapitalHoldSeconds", 0.4f,
                "Hold the button that types a letter at least this long to type it as a capital; a quick press types " +
                "it lowercase. On drums, where a pad can't be held, the kick types the highlighted letter as a capital.");
            KeyboardController.AutoCapitalize = Config.Bind("Typing", "AutoCapitalize", false,
                "Also capitalize the first letter of the text and every letter after a space automatically.");
            KeyboardController.DeleteHoldSeconds = Config.Bind("Typing", "DeleteHoldSeconds", 0.5f,
                "Hold Red this long to delete the last character, and keep holding to keep deleting. A shorter press of " +
                "Red goes back, when it's released. Select also deletes, at once. On drums, the kick deletes on the " +
                "keyboard's first screen.");

            var host = new GameObject("YargOnscreenKeyboard");
            DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<KeyboardController>();

            Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded.");
        }
    }
}
