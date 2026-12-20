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
                "How menu actions drive the keyboard. Auto goes by each player's profile: a drums profile steps rows " +
                "with the yellow/blue pads and moves between columns with the kick; every other instrument steps with " +
                "up/down/left/right (strum bar, d-pad or stick). Strum or Drums force one style for everyone.");
            KeyboardController.CapitalHoldSeconds = Config.Bind("Typing", "CapitalHoldSeconds", 0.4f,
                "Hold the button that types a letter at least this long to type it as a capital; a quick press types " +
                "it lowercase. SHIFT on the keyboard's bottom row also makes the next letter a capital (drum pads " +
                "can't be held, so that's the drums' way).");
            KeyboardController.AutoCapitalize = Config.Bind("Typing", "AutoCapitalize", false,
                "Also capitalize the first letter of the text and every letter after a space automatically.");
            KeyboardController.DeleteHoldSeconds = Config.Bind("Typing", "DeleteHoldSeconds", 0.5f,
                "Hold Red this long to delete the last character, and keep holding to keep deleting. A shorter press of " +
                "Red goes back, when it's released. Select and DELETE on the bottom row also delete. Not on drums, " +
                "where Red acts at once.");

            KeyboardController.OwnerOnly = Config.Bind("Input", "OnlyWhoOpenedIt", true,
                "Only the player who opened the keyboard can use it: who held the open button, or, when it opened on a " +
                "click, the first player to press a button on it. Other players' buttons do nothing until it closes. " +
                "The computer keyboard always works. Off: everyone's buttons drive it.");

            var host = new GameObject("YargOnscreenKeyboard");
            DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<KeyboardController>();

            Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded.");
        }
    }
}
