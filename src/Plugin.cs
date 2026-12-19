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

            var host = new GameObject("YargOnscreenKeyboard");
            DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<KeyboardController>();

            Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded.");
        }
    }
}
