using System.Linq;
using UnityEngine;
using YargOnscreenKeyboard.Game;
using YargOnscreenKeyboard.Model;

namespace YargOnscreenKeyboard.UI
{
    /// <summary>
    /// The pieces of YARG's own look the keyboard borrows: the music library's selected-row highlight, and the help
    /// bar's button glyphs and colors. Everything is taken from the running game where it can be; what can't be found
    /// falls back (the highlight is rebuilt from YARG's colors, a missing glyph becomes the button's name). Main thread.
    /// </summary>
    internal static class YargLook
    {
        /// <summary>Set by the controller from the startup hook check.</summary>
        internal static bool ReadGlyphs;

        // The music library's selected song row (nightly b4513, Assets/Prefabs/Menu/MusicLibrary/SongView.prefab):
        // "Selected Background" draws TrackSelectedBackground (a blue bar with brighter edges), and the row's
        // "Normal Gradient Background" draws MusicLibraryGradient over it (a dark fade toward the right).
        private const string SelectedSpriteName = "TrackSelectedBackground";
        private const string FadeSpriteName = "MusicLibraryGradient";

        // Their colors, for rebuilding them if the game's own aren't loaded: 3 px edges of (0, 194, 236) on an 80 px
        // bar of (0, 130, 186); the fade is (7, 7, 16), from about 9% opaque at the left to about 98% at the right.
        private static readonly Color32 BarColor = new Color32(0, 130, 186, 255);
        private static readonly Color32 EdgeColor = new Color32(0, 194, 236, 255);
        private static readonly Color32 FadeColor = new Color32(7, 7, 16, 255);

        private static Sprite _selected, _fade;
        private static bool _selectedFromYarg, _fadeFromYarg;

        /// <summary>The selected cell's background: YARG's own when the game has it loaded.</summary>
        public static Sprite Selected
        {
            get
            {
                if (!_selectedFromYarg)
                {
                    var yarg = FindSprite(SelectedSpriteName);
                    if (yarg != null) { _selected = yarg; _selectedFromYarg = true; }
                }
                return _selected ??= BuildBar();
            }
        }

        /// <summary>The dark fade drawn over the selected cell: YARG's own when the game has it loaded.</summary>
        public static Sprite Fade
        {
            get
            {
                if (!_fadeFromYarg)
                {
                    var yarg = FindSprite(FadeSpriteName);
                    if (yarg != null) { _fade = yarg; _fadeFromYarg = true; }
                }
                return _fade ??= BuildFade();
            }
        }

        /// <summary>YARG's glyph for a button and its color, or null. Up stands for up/down, Left for left/right.</summary>
        public static Sprite Glyph(KeyInput input, out Color color)
        {
            color = Color.white;
            if (!ReadGlyphs) return null;
            try
            {
                return input is KeyInput.Up or KeyInput.Down ? YargBridge.UpDownIcon() : YargBridge.HelpBarIcon(input, out color);
            }
            catch (System.Exception e)
            {
                ReadGlyphs = false;
                KeyboardController.Log.LogWarning($"Couldn't read YARG's button glyphs; the hints name the buttons instead: {e.Message}");
                return null;
            }
        }

        private static Sprite FindSprite(string name)
        {
            try
            {
                return Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s != null && s.name == name);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Sprite BuildBar()
        {
            const int height = 80, edge = 3;
            var texture = NewTexture(1, height);
            for (int y = 0; y < height; y++)
                texture.SetPixel(0, y, y < edge || y >= height - edge ? EdgeColor : BarColor);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite BuildFade()
        {
            const int width = 64;
            var texture = NewTexture(width, 1);
            texture.filterMode = FilterMode.Bilinear;
            for (int x = 0; x < width; x++)
            {
                Color color = FadeColor;
                color.a = 0.09f + 0.89f * x / (width - 1);
                texture.SetPixel(x, 0, color);
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D NewTexture(int width, int height) => new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
    }
}
