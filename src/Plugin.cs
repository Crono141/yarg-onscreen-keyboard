using BepInEx;
using UnityEngine;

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

            var host = new GameObject("YargOnscreenKeyboard");
            DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<KeyboardController>();

            Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded.");
        }
    }
}
