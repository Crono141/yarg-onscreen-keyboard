using BepInEx;

namespace YargOnscreenKeyboard
{
    /// <summary>
    /// Entry point. Stage K0 only proves the plugin loads; the keyboard itself (watching YARG's text fields, the
    /// overlay, and feeding YARG's menu actions into <see cref="Model.KeyboardModel"/>) arrives in stage K1.
    /// </summary>
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Logger.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} loaded.");
        }
    }
}
