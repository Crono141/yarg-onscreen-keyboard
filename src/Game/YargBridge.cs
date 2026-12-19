// The NoInlining pattern for YARG-facing calls comes from YARG-Setlist-Bridge (src/SetlistProbe.cs),
// https://github.com/d4g/YARG-Setlist-Bridge, released under the Unlicense.

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using YARG.Core.Input;
using YARG.Input;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Navigation;
using YARG.Player;
using YargOnscreenKeyboard.Model;

namespace YargOnscreenKeyboard.Game
{
    /// <summary>
    /// Everything that names YARG types. Each method is kept out of line, so when a YARG update renames something the
    /// JIT failure is thrown at the call site, where <see cref="KeyboardController"/> catches it and switches the
    /// keyboard off. Main thread only.
    /// </summary>
    internal static class YargBridge
    {
        /// <summary>A menu button went down or up. <paramref name="fromPlayer"/> is false for the computer keyboard.</summary>
        public delegate void MenuButtonHandler(KeyInput? input, bool pressed, bool fromPlayer);

        /// <summary>Returns true to consume the press.</summary>
        public delegate bool PressHandler(KeyInput? input);

        private static MenuButtonHandler _buttonHandler;
        private static Func<NavigationContext, bool> _interceptor;
        private static PressHandler _pressHandler;

        private static AccessTools.FieldRef<SongSearchingField, TMP_InputField> _searchField;

        /// <summary>
        /// The game's and YARG.Core's assemblies, loaded now. The CLR loads an assembly only when first used, so on the
        /// first frame YARG.Core may not be loaded yet, and a hook check over the AppDomain alone would miss it.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static System.Reflection.Assembly[] YargAssemblies() =>
            new[] { typeof(Navigator).Assembly, typeof(GameInput).Assembly };

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SubscribeMenuInput(MenuButtonHandler handler)
        {
            _buttonHandler = handler;
            InputManager.MenuInput += OnMenuInput;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void UnsubscribeMenuInput()
        {
            InputManager.MenuInput -= OnMenuInput;
            _buttonHandler = null;
        }

        private static void OnMenuInput(YargPlayer player, ref GameInput input)
        {
            _buttonHandler?.Invoke(ToKeyInput((MenuAction) input.Action), input.Button, player != null);
        }

        /// <summary>
        /// Takes every new menu press (and up/down repeats) from every player until <see cref="StopIntercepting"/>.
        /// YARG drops all menu input while a text field has focus, so the caller must unfocus the field first.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool StartIntercepting(PressHandler handler)
        {
            if (Navigator.Instance == null) return false;
            _pressHandler = handler;
            _interceptor ??= ctx => _pressHandler != null && _pressHandler(ToKeyInput(ctx.Action));
            Navigator.Instance.AddInputInterceptor(_interceptor);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void StopIntercepting()
        {
            _pressHandler = null;
            if (Navigator.Instance != null && _interceptor != null)
                Navigator.Instance.RemoveInputInterceptor(_interceptor);
        }

        /// <summary>The music library's search box, if the library is on screen.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static TMP_InputField MusicLibrarySearchField()
        {
            var search = UnityEngine.Object.FindAnyObjectByType<SongSearchingField>(FindObjectsInactive.Exclude);
            if (search == null || !search.isActiveAndEnabled) return null;
            _searchField ??= AccessTools.FieldRefAccess<SongSearchingField, TMP_InputField>("_searchField");
            return _searchField(search);
        }

        /// <summary>
        /// Through the interceptor, YARG has already applied lefty flip (it swaps up/down). The raw MenuInput event is
        /// unflipped, but only Select is read from it.
        /// </summary>
        private static KeyInput? ToKeyInput(MenuAction action) => action switch
        {
            MenuAction.Up => KeyInput.Up,
            MenuAction.Down => KeyInput.Down,
            MenuAction.Left => KeyInput.Left,
            MenuAction.Right => KeyInput.Right,
            MenuAction.Green => KeyInput.Green,
            MenuAction.Red => KeyInput.Red,
            MenuAction.Yellow => KeyInput.Yellow,
            MenuAction.Blue => KeyInput.Blue,
            MenuAction.Orange => KeyInput.Orange,
            MenuAction.Start => KeyInput.Start,
            MenuAction.Select => KeyInput.Select,
            _ => null,
        };
    }
}
