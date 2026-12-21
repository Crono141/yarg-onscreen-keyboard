// The HookTarget/HookTargets pattern is copied from Crono141/yarg-rhythmverse-browser (src/Game/HookTargets.cs),
// same author, MIT.

using System.Collections.Generic;

namespace YargOnscreenKeyboard.Game
{
    internal enum MemberKind { Type, Field, Property, Method, Event }

    /// <summary>One YARG type or member the plugin depends on. '|' in <see cref="Type"/> separates alternatives.</summary>
    internal sealed class HookTarget
    {
        public readonly string Feature;
        public readonly string Type;
        public readonly string Member;
        public readonly MemberKind Kind;

        public HookTarget(string feature, string type, string member, MemberKind kind)
        {
            Feature = feature;
            Type = type;
            Member = member;
            Kind = kind;
        }

        public override string ToString() => Kind == MemberKind.Type ? Type : $"{Type}.{Member}";
    }

    /// <summary>
    /// Every YARG internal the keyboard uses. Checked in game at startup (<see cref="HookChecker"/>) and offline
    /// against an install's DLLs (tools/HookAudit). If any is missing, the keyboard stays off and the log says why.
    /// </summary>
    internal static class HookTargets
    {
        public const string Keyboard = "Keyboard";

        /// <summary>Matching the help bar's button colors. Without it the keyboard keeps its own copy of those colors.</summary>
        public const string Colors = "Colors";

        /// <summary>YARG's button glyphs on the hint line. Without them the hint line names the buttons in words.</summary>
        public const string Glyphs = "Glyphs";

        /// <summary>Keeping the search box dimmed while the keyboard types into it. Without it the dimming goes off.</summary>
        public const string SearchLook = "SearchLook";

        /// <summary>Telling a gamepad from a guitar, for the hints. Without it gamepads get the guitar hints.</summary>
        public const string Gamepad = "Gamepad";

        /// <summary>Leaving the profile screen's name fields alone. Without it the keyboard would cancel a rename there.</summary>
        public const string ProfileScreen = "ProfileScreen";

        private const string Nav = "YARG.Menu.Navigation.";

        public static readonly IReadOnlyList<HookTarget> All = new[]
        {
            // Raw menu input with press and release, for "hold Select" (player is null for the computer keyboard).
            new HookTarget(Keyboard, "YARG.Input.InputManager", "MenuInput", MemberKind.Event),
            new HookTarget(Keyboard, "YARG.Core.Input.GameInput", "Action", MemberKind.Field),
            new HookTarget(Keyboard, "YARG.Core.Input.GameInput", "Button", MemberKind.Field),
            // Taking every menu press while the keyboard is open (nightly only; stable has no interceptors).
            new HookTarget(Keyboard, Nav + "Navigator", "AddInputInterceptor", MemberKind.Method),
            new HookTarget(Keyboard, Nav + "Navigator", "RemoveInputInterceptor", MemberKind.Method),
            new HookTarget(Keyboard, Nav + "NavigationContext", "Action", MemberKind.Field),
            new HookTarget(Keyboard, Nav + "NavigationContext", "Player", MemberKind.Field),
            // Not opening (and closing) while YARG ignores menu input, e.g. under its folder picker: the keyboard
            // couldn't hear any button then, and the player would be stuck.
            new HookTarget(Keyboard, Nav + "Navigator", "_inputBlockState", MemberKind.Field),
            new HookTarget(Keyboard, Nav + "Navigator", "DisableMenuInputs", MemberKind.Property),
            new HookTarget(Keyboard, Nav + "NavigationInputBlockState", "IsBlocked", MemberKind.Property),
            // Finding the music library's search box when it isn't focused.
            new HookTarget(Keyboard, "YARG.Menu.MusicLibrary.SongSearchingField", "_searchField", MemberKind.Field),
            // The help bar's button colors, so the keyboard's Yellow / Blue / Orange are YARG's own.
            new HookTarget(Colors, "YARG.Menu.Data.MenuData", "NavigationIcons", MemberKind.Property),
            new HookTarget(Colors, "YARG.Menu.Data.NavigationIcons", "GetColor", MemberKind.Method),
            // The help bar's glyphs, for the hint line.
            new HookTarget(Glyphs, "YARG.Menu.Data.MenuData", "NavigationIcons", MemberKind.Property),
            new HookTarget(Glyphs, "YARG.Menu.Data.NavigationIcons", "GetColor", MemberKind.Method),
            new HookTarget(Glyphs, "YARG.Menu.Data.NavigationIcons", "GetIcon", MemberKind.Method),
            new HookTarget(Glyphs, "YARG.Menu.Data.NavigationIcons", "HasIcon", MemberKind.Method),
            new HookTarget(Glyphs, "YARG.Menu.Persistent.HelpBarButton", "_verticalDirectionalIcon", MemberKind.Field),
            // The search box's focused look: the screen dimmed around it and its border.
            new HookTarget(SearchLook, "YARG.Menu.MusicLibrary.SongSearchingField", "_searchField", MemberKind.Field),
            new HookTarget(SearchLook, "YARG.Menu.MusicLibrary.SongSearchingField", "_focusBorder", MemberKind.Field),
            new HookTarget(SearchLook, "YARG.Menu.MusicLibrary.SongSearchingField", "_focusBackground", MemberKind.Field),
            // The profile screen, whose name fields the keyboard stays away from (YargBridge.OnProfileScreen).
            new HookTarget(ProfileScreen, "YARG.Menu.ProfileList.ProfilesMenu", null, MemberKind.Type),
            // Which players use a gamepad, for the hint line.
            new HookTarget(Gamepad, "YARG.Player.YargPlayer", "DeviceInfo", MemberKind.Property),
            new HookTarget(Gamepad, "YARG.Input.PlayerDeviceInfo", "Controllers", MemberKind.Property),
            new HookTarget(Gamepad, "YARG.Helpers.LayoutHelper", "GetFamily", MemberKind.Method),
            new HookTarget(Gamepad, "YARG.Menu.ProfileList.ControllerFamily", null, MemberKind.Type),
        };
    }
}
