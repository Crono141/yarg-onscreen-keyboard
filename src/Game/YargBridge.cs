// The NoInlining pattern for YARG-facing calls comes from YARG-Setlist-Bridge (src/SetlistProbe.cs),
// https://github.com/d4g/YARG-Setlist-Bridge, released under the Unlicense.

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using YARG.Core;
using YARG.Core.Input;
using YARG.Input;
using YARG.Helpers;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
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
        /// <summary>
        /// A menu button went down or up. <paramref name="style"/> and <paramref name="player"/> are null for the
        /// computer keyboard; <paramref name="player"/> is otherwise the YARG player who pressed, compared by identity only.
        /// </summary>
        public delegate void MenuButtonHandler(KeyInput? input, bool pressed, InputStyle? style, object player);

        /// <summary>Returns true to consume the press. <paramref name="style"/> and <paramref name="player"/> are null for the computer keyboard.</summary>
        public delegate bool PressHandler(KeyInput? input, InputStyle? style, object player);

        private static MenuButtonHandler _buttonHandler;
        private static Func<NavigationContext, bool> _interceptor;
        private static PressHandler _pressHandler;

        private static AccessTools.FieldRef<SongSearchingField, TMP_InputField> _searchField;
        private static AccessTools.FieldRef<Navigator, NavigationInputBlockState> _blockState;
        private static Type _fileBrowserType;
        private static bool _fileBrowserLooked;

        /// <summary>
        /// Whether YARG is ignoring all menu input right now: something holds an input blocker (YARG's folder picker
        /// does, for as long as it's open) or menu input is switched off. The keyboard's interceptor gets nothing then,
        /// so the keyboard must not be open. True when the navigator doesn't exist yet.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool MenuInputBlocked()
        {
            var navigator = Navigator.Instance;
            if (navigator == null) return true;
            if (navigator.DisableMenuInputs) return true;
            _blockState ??= AccessTools.FieldRefAccess<Navigator, NavigationInputBlockState>("_inputBlockState");
            return _blockState(navigator).IsBlocked;
        }

        /// <summary>
        /// Whether a text field belongs to YARG's folder and file picker (SimpleFileBrowser). Those are for a mouse and a
        /// real keyboard, and YARG ignores menu input while the picker is open.
        /// </summary>
        public static bool InFilePicker(Component field)
        {
            if (!_fileBrowserLooked)
            {
                _fileBrowserLooked = true;
                _fileBrowserType = Type.GetType("SimpleFileBrowser.FileBrowser, SimpleFileBrowser.Runtime", false);
            }
            return _fileBrowserType != null && field != null && field.GetComponentInParent(_fileBrowserType, true) != null;
        }

        private static Type _profilesMenuType;
        private static bool _profilesMenuLooked;

        /// <summary>
        /// Whether a text field is on YARG's profile screen (a profile's or a binding set's name). Those fields end their
        /// edit when they lose focus (ProfileCenterPane.SetNameEditMode), and the keyboard has to take the focus away to
        /// get menu input, so opening there cancelled the rename at once (Crono141, 2026-12-21). Looked up by name, like
        /// the file picker, so a rename in YARG only switches this check off (the hook check logs it).
        /// </summary>
        public static bool OnProfileScreen(Component field)
        {
            if (!_profilesMenuLooked)
            {
                _profilesMenuLooked = true;
                _profilesMenuType = Type.GetType("YARG.Menu.ProfileList.ProfilesMenu, Assembly-CSharp", false);
            }
            return _profilesMenuType != null && field != null && field.GetComponentInParent(_profilesMenuType, true) != null;
        }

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
            var action = (MenuAction) input.Action;
            // Navigator swaps directions for lefty-flip profiles before menus see them; this raw event doesn't.
            if (player?.Profile.LeftyFlip == true)
            {
                action = action switch
                {
                    MenuAction.Up => MenuAction.Down,
                    MenuAction.Down => MenuAction.Up,
                    MenuAction.Left => MenuAction.Right,
                    MenuAction.Right => MenuAction.Left,
                    _ => action,
                };
            }
            _buttonHandler?.Invoke(ToKeyInput(action), input.Button, player != null ? StyleOf(player) : null, player);
        }

        /// <summary>
        /// How this player's actions drive the keyboard: by the profile's instrument setting (Crono141's suggestion: the
        /// profile already says what the player plays). Drums profiles, plastic or MIDI, use the kick to move between
        /// columns; everyone else steps with Up/Down/Left/Right.
        /// </summary>
        private static InputStyle StyleOf(YargPlayer player) =>
            player.Profile.GameMode is GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums
                ? InputStyle.Drums
                : InputStyle.Strum;

        /// <summary>
        /// Takes every new menu press (and up/down repeats) from every player until <see cref="StopIntercepting"/>.
        /// YARG drops all menu input while a text field has focus, so the caller must unfocus the field first.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool StartIntercepting(PressHandler handler)
        {
            if (Navigator.Instance == null) return false;
            _pressHandler = handler;
            _interceptor ??= ctx => _pressHandler != null &&
                                    _pressHandler(ToKeyInput(ctx.Action), ctx.Player != null ? StyleOf(ctx.Player) : null, ctx.Player);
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

        /// <summary>
        /// The colors of YARG's own Yellow / Blue / Orange button icons, as its help bar at the bottom of the screen draws
        /// them (<c>MenuData.NavigationIcons</c>). YARG gives each menu button one color for every instrument. Null if
        /// YARG's menu data isn't loaded yet.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Color[] HelpBarColors()
        {
            NavigationIcons icons;
            try { icons = MenuData.NavigationIcons; }
            catch (NullReferenceException) { return null; } // MenuData's singleton isn't up yet
            if (icons == null) return null;
            return new[]
            {
                icons.GetColor(MenuAction.Yellow),
                icons.GetColor(MenuAction.Blue),
                icons.GetColor(MenuAction.Orange),
            };
        }

        /// <summary>
        /// YARG's help-bar glyph for a button and its color: the pill for Green / Red / Yellow / Blue / Orange, the d-pad
        /// with left/right arrows for Left. Null sprite if YARG has none or its menu data isn't loaded yet.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Sprite HelpBarIcon(KeyInput input, out Color color)
        {
            color = Color.white;
            MenuAction? action = input switch
            {
                KeyInput.Green => MenuAction.Green,
                KeyInput.Red => MenuAction.Red,
                KeyInput.Yellow => MenuAction.Yellow,
                KeyInput.Blue => MenuAction.Blue,
                KeyInput.Orange => MenuAction.Orange,
                KeyInput.Left or KeyInput.Right => MenuAction.Left,
                _ => null,
            };
            if (action == null) return null;
            NavigationIcons icons;
            try { icons = MenuData.NavigationIcons; }
            catch (NullReferenceException) { return null; }
            if (icons == null || !icons.HasIcon(action.Value)) return null;
            color = icons.GetColor(action.Value);
            return icons.GetIcon(action.Value);
        }

        private static AccessTools.FieldRef<HelpBarButton, Sprite> _verticalIcon;

        /// <summary>
        /// YARG's up/down glyph, which only the help bar's buttons hold (it swaps their left/right glyph for it while a
        /// modifier is held). Null if no help-bar button exists yet.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Sprite UpDownIcon()
        {
            var button = UnityEngine.Object.FindAnyObjectByType<HelpBarButton>(FindObjectsInactive.Include);
            if (button == null) return null;
            _verticalIcon ??= AccessTools.FieldRefAccess<HelpBarButton, Sprite>("_verticalDirectionalIcon");
            return _verticalIcon(button);
        }

        /// <summary>
        /// Whether a player gets the gamepad's hints: unless a controller on their profile is an instrument (YARG's own
        /// <c>LayoutHelper.GetFamily</c>, which goes by the device layout). Controllers that only show up as generic
        /// joysticks count as gamepads.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool PlaysWithGamepad(object player)
        {
            if (!(player is YargPlayer yargPlayer)) return true;
            var controllers = yargPlayer.DeviceInfo?.Controllers;
            if (controllers == null) return true;
            foreach (var device in controllers)
            {
                if (device == null) continue;
                switch (device.GetFamily())
                {
                    case ControllerFamily.Gamepad:
                    case ControllerFamily.ComputerKeyboard:
                    case ControllerFamily.Mouse:
                    case ControllerFamily.Other:
                        break;
                    default:
                        return false; // an instrument
                }
            }
            return true;
        }

        private static AccessTools.FieldRef<SongSearchingField, GameObject> _focusBorder;
        private static AccessTools.FieldRef<SongSearchingField, UnityEngine.UI.Image> _focusBackground;

        /// <summary>
        /// Gives the music library's search box its focused look (the screen dimmed around it, and its border) or takes
        /// it away. YARG shows it while the box has focus; the keyboard has to take the focus away so menu input keeps
        /// coming, and keeps the look on while it types. Does nothing for any other field.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetSearchFocusLook(TMP_InputField field, bool focused)
        {
            if (field == null) return;
            var search = field.GetComponentInParent<SongSearchingField>(true);
            if (search == null) return;
            _searchField ??= AccessTools.FieldRefAccess<SongSearchingField, TMP_InputField>("_searchField");
            if (_searchField(search) != field) return;
            _focusBorder ??= AccessTools.FieldRefAccess<SongSearchingField, GameObject>("_focusBorder");
            _focusBackground ??= AccessTools.FieldRefAccess<SongSearchingField, UnityEngine.UI.Image>("_focusBackground");
            var border = _focusBorder(search);
            if (border != null && border.activeSelf != focused) border.SetActive(focused);
            var background = _focusBackground(search);
            if (background != null && background.enabled != focused) background.enabled = focused;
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
