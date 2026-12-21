using System;
using System.Collections;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using YargOnscreenKeyboard.Game;
using YargOnscreenKeyboard.Model;
using YargOnscreenKeyboard.UI;

namespace YargOnscreenKeyboard
{
    /// <summary>Which held menu button opens the keyboard. A short press keeps doing what YARG does with it.</summary>
    public enum HoldButton { None, Select, Start, Yellow, Blue, Orange }

    /// <summary>
    /// Opens the keyboard over a text field, routes every menu press to <see cref="KeyboardModel"/> while it's open,
    /// and writes the text into the field as it changes (so pages that search as you type, like YARG's music library,
    /// update live). Two ways to open it: a text field gets focus (a mouse click, or a dialog focusing its field), or a
    /// player holds the configured button on a screen with a text field. Lives on the plugin's persistent object.
    /// Any failure talking to YARG switches the keyboard off and is logged, never thrown into the game.
    /// </summary>
    internal sealed class KeyboardController : MonoBehaviour
    {
        /// <summary>
        /// After the computer keyboard sends a menu action (Tab is YARG's Search key), focus changes in this window
        /// are left to the computer keyboard: that player is typing for real.
        /// </summary>
        private const float ComputerKeyboardGraceSeconds = 1.5f;

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> OpenOnFocus;
        internal static ConfigEntry<HoldButton> OpenHoldButton;
        internal static ConfigEntry<float> OpenHoldSeconds;
        internal static ConfigEntry<InputStyleSetting> StyleSetting;
        internal static ConfigEntry<float> CapitalHoldSeconds;
        internal static ConfigEntry<bool> AutoCapitalize;
        internal static ConfigEntry<float> DeleteHoldSeconds;
        internal static ConfigEntry<bool> OwnerOnly;

        /// <summary>After the first delete of a held Red, further deletes come this often.</summary>
        private const float DeleteRepeatSeconds = 0.12f;

        /// <summary>
        /// Red is down and it isn't yet known whether it's a short press (back / cancel, done on release) or a hold
        /// (backspace, repeating). Not used on drums, where Red acts at once.
        /// </summary>
        private bool _redDown, _redDeleting;
        private float _redAt, _nextDeleteAt;
        private InputStyle _redStyle;

        /// <summary>
        /// A press that will type a character, waiting to see whether it's short (lowercase) or long (capital). The
        /// character is fixed when the button goes down: on a gamepad, letting go of the d-pad moves the highlight.
        /// </summary>
        private sealed class PendingType
        {
            public KeyInput Input;
            public int Index;
            public InputStyle Style;
            public float At;
        }

        private PendingType _pending;

        private bool _checked, _enabled;

        private bool _holdHeld, _openedThisHold;
        private float _holdDownAt;
        private float _lastComputerKeyboardAt = float.NegativeInfinity;

        /// <summary>A field the player is typing into with a computer keyboard: don't open over it while it has focus.</summary>
        private TMP_InputField _leftToComputerKeyboard;
        private float _leftAt;

        /// <summary>Focus comes back a frame or two after it's handed over, so the hand-off isn't forgotten before then.</summary>
        private const float HandOffSeconds = 0.5f;

        private KeyboardModel _model;
        private TMP_InputField _field;
        private KeyboardOverlay _overlay;
        private Keyboard _textInputSource;

        /// <summary>The hints for whoever drives the keyboard: who opened it, then whoever it belongs to pressing.</summary>
        private HintKind _hints = HintKind.Guitar;

        /// <summary>The hints for the player holding the open button.</summary>
        private HintKind _holdHints = HintKind.Guitar;

        /// <summary>Whether gamepads can be told from guitars in this YARG build (the startup hook check).</summary>
        private bool _knowGamepads;

        /// <summary>Whether the search box's focused look can be kept on in this YARG build (the startup hook check).</summary>
        private bool _searchLook;

        /// <summary>
        /// The player the keyboard belongs to while it's open: who held the button to open it, or, if it opened on
        /// focus (a mouse click, a dialog), the first player to press a button on it. Null until then. Other players'
        /// presses are swallowed (they don't reach the menus underneath either). The computer keyboard always gets
        /// through: it belongs to whoever sits at the computer.
        /// </summary>
        private object _owner;

        /// <summary>The player holding the open button right now.</summary>
        private object _holdPlayer;

        private void Update()
        {
            if (!_checked)
            {
                _checked = true;
                _enabled = CheckHooks();
            }
            if (!_enabled) return;

            try
            {
                if (_model != null)
                {
                    if (_field == null || !_field.isActiveAndEnabled) Close("the text field went away");
                    else if (YargBridge.MenuInputBlocked()) Close("YARG stopped taking menu input (a dialog or the folder picker opened)");
                    else if (_field.isFocused)
                    {
                        Unfocus(_field); // clicked again: YARG would block menu input
                        SearchLook(true); // and YARG undims the screen when the search box loses focus
                    }
                    else if (_pending != null && Time.unscaledTime - _pending.At >= CapitalHoldSeconds.Value)
                        ResolvePending(shifted: true); // still held: a capital, typed now so the player sees it
                    else if (_redDown) UpdateRedHold();
                    return;
                }

                var focused = FocusedField();
                if (focused != _leftToComputerKeyboard && Time.unscaledTime - _leftAt > HandOffSeconds)
                    _leftToComputerKeyboard = null;

                if (OpenOnFocus.Value && focused != null && focused != _leftToComputerKeyboard)
                {
                    // Nothing could drive the keyboard while YARG ignores menu input; leave the field to the mouse
                    // and the computer keyboard.
                    if (YargBridge.MenuInputBlocked()) return;
                    if (Time.unscaledTime - _lastComputerKeyboardAt < ComputerKeyboardGraceSeconds)
                    {
                        _leftToComputerKeyboard = focused;
                        _leftAt = Time.unscaledTime;
                    }
                    else
                        TryOpen(focused, "text field focused", null);
                    return;
                }

                if (_holdHeld && !_openedThisHold && Time.unscaledTime - _holdDownAt >= OpenHoldSeconds.Value)
                {
                    _openedThisHold = true;
                    var field = FindTargetField(out string why);
                    if (field != null && YargBridge.MenuInputBlocked()) Log.LogInfo($"Held {OpenHoldButton.Value}, but YARG isn't taking menu input right now.");
                    else if (field != null)
                    {
                        _hints = _holdHints;
                        TryOpen(field, $"{OpenHoldButton.Value} held", _holdPlayer);
                    }
                    else Log.LogInfo($"Held {OpenHoldButton.Value}, but {why}.");
                }
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        private bool CheckHooks()
        {
            HookChecker.Result hooks;
            try
            {
                hooks = HookChecker.Check(YargBridge.YargAssemblies().Concat(AppDomain.CurrentDomain.GetAssemblies()).Distinct());
            }
            catch (Exception e)
            {
                Log.LogError($"Hook check failed to run, so the keyboard is off: {e}");
                return false;
            }

            if (!hooks.IsFeatureAvailable(HookTargets.Keyboard))
            {
                Log.LogWarning($"The keyboard is off: this YARG build lacks {hooks.Missing.Count} of {hooks.Checked} " +
                               "things it needs (it needs a nightly from late 2026 or newer):");
                foreach (var (target, problem) in hooks.Missing)
                    Log.LogWarning($"  {target}: {problem}");
                return false;
            }

            try
            {
                YargBridge.SubscribeMenuInput(OnMenuButton);
            }
            catch (Exception e)
            {
                Log.LogError($"Couldn't listen to YARG's menu input, so the keyboard is off: {e}");
                return false;
            }

            string ways = (OpenOnFocus.Value ? "click a text field" : "") +
                          (OpenOnFocus.Value && OpenHoldButton.Value != HoldButton.None ? ", or " : "") +
                          (OpenHoldButton.Value != HoldButton.None ? $"hold {OpenHoldButton.Value} on a screen with one" : "");
            KeyboardOverlay.ReadYargColors = hooks.IsFeatureAvailable(HookTargets.Colors);
            if (!KeyboardOverlay.ReadYargColors)
                Log.LogWarning("Can't read YARG's button colors in this build; the keyboard uses its own copy of them.");
            YargLook.ReadGlyphs = hooks.IsFeatureAvailable(HookTargets.Glyphs);
            if (!YargLook.ReadGlyphs)
                Log.LogWarning("Can't read YARG's button glyphs in this build; the hints name the buttons instead.");
            if (!hooks.IsFeatureAvailable(HookTargets.ProfileScreen))
                Log.LogWarning("Can't recognise YARG's profile screen in this build; the keyboard may cancel a rename there. Rename with a computer keyboard.");
            _searchLook = hooks.IsFeatureAvailable(HookTargets.SearchLook);
            if (!_searchLook)
                Log.LogWarning("Can't keep the search box's focused look in this build; the screen undims while typing.");
            _knowGamepads = hooks.IsFeatureAvailable(HookTargets.Gamepad);
            if (!_knowGamepads)
                Log.LogWarning("Can't tell gamepads from guitars in this build; gamepads get the guitar hints.");

            string found = hooks.Missing.Count == 0 ? $"all {hooks.Checked}" : $"{hooks.Checked - hooks.Missing.Count} of {hooks.Checked}";
            Log.LogInfo($"Hook check: {found} YARG targets found. To type: {(ways.Length > 0 ? ways : "both ways to open are turned off in the config")}.");
            return true;
        }

        /// <summary>
        /// Which hints suit a player: drums by their style; a gamepad by YARG's own device families; the computer
        /// keyboard (no player) moves with the arrows, so it gets the gamepad's.
        /// </summary>
        private HintKind HintsFor(InputStyle? style, object player)
        {
            if (style == InputStyle.Drums) return HintKind.Drums;
            if (player == null) return HintKind.Gamepad;
            if (!_knowGamepads) return HintKind.Guitar;
            try
            {
                return YargBridge.PlaysWithGamepad(player) ? HintKind.Gamepad : HintKind.Guitar;
            }
            catch (Exception e)
            {
                _knowGamepads = false;
                Log.LogWarning($"Couldn't tell a gamepad from a guitar; gamepads get the guitar hints: {e.Message}");
                return HintKind.Guitar;
            }
        }

        private static InputStyle? Effective(InputStyle? detected)
        {
            if (detected == null) return null; // the computer keyboard steps like a guitar, whatever the setting
            return StyleSetting.Value switch
            {
                InputStyleSetting.Strum => InputStyle.Strum,
                InputStyleSetting.Drums => InputStyle.Drums,
                _ => detected,
            };
        }

        /// <summary>Raw menu input, presses and releases, from every device. Runs inside YARG's input processing, so it never throws.</summary>
        private void OnMenuButton(KeyInput? input, bool pressed, InputStyle? detected, object player)
        {
            if (!_enabled) return;
            try
            {
                HandleMenuButton(input, pressed, detected, player);
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        private void HandleMenuButton(KeyInput? input, bool pressed, InputStyle? detected, object player)
        {
            // Another player letting go of the same button must not finish the owner's press.
            bool fromOwner = !OwnerOnly.Value || player == null || _owner == null || ReferenceEquals(player, _owner);
            if (!pressed && fromOwner && _pending != null && input == _pending.Input)
                ResolvePending(shifted: false); // released early: lowercase
            if (!pressed && fromOwner && _redDown && input == KeyInput.Red)
                ReleaseRed();

            var style = Effective(detected);
            if (style == null)
            {
                // The computer keyboard (YARG's default menu keys). Its Select is Backspace: never treat it as a hold.
                if (pressed) _lastComputerKeyboardAt = Time.unscaledTime;
                return;
            }

            if (input == null || input != ToKeyInput(OpenHoldButton.Value)) return;

            if (pressed)
            {
                if (_holdHeld) return;
                _holdHeld = true;
                _holdPlayer = player;
                _holdHints = HintsFor(style, player);
                // Inside the keyboard the button has its own job; holding it there must not reopen it after closing.
                _openedThisHold = _model != null;
                _holdDownAt = Time.unscaledTime;
            }
            else if (player == null || _holdPlayer == null || ReferenceEquals(player, _holdPlayer))
            {
                _holdHeld = false;
                _holdPlayer = null;
            }
        }

        private static KeyInput? ToKeyInput(HoldButton button) => button switch
        {
            HoldButton.Select => KeyInput.Select,
            HoldButton.Start => KeyInput.Start,
            HoldButton.Yellow => KeyInput.Yellow,
            HoldButton.Blue => KeyInput.Blue,
            HoldButton.Orange => KeyInput.Orange,
            _ => null,
        };

        private void TryOpen(TMP_InputField field, string how, object owner)
        {
            _field = field;
            _owner = owner;
            _model = new KeyboardModel(field.text ?? "", field.characterLimit, AutoCapitalize.Value ? CaseMode.Words : CaseMode.Lower);
            _pending = null;
            _redDown = false;

            Unfocus(field);
            SearchLook(true);

            if (!YargBridge.StartIntercepting(OnPress))
            {
                Log.LogWarning("YARG's menu navigation isn't ready; can't open the keyboard here.");
                _model = null;
                _field = null;
                return;
            }

            // Someone who starts typing on a computer keyboard gets the text field back.
            _textInputSource = Keyboard.current;
            if (_textInputSource != null) _textInputSource.onTextInput += OnComputerKeyboardText;

            _overlay ??= new KeyboardOverlay();
            _overlay.Show(_model, _hints, field);
            Log.LogInfo($"Keyboard opened for \"{field.name}\" ({how}).");
        }

        /// <summary>Every menu press while the keyboard is open. Returns true to keep YARG's menus from seeing it.</summary>
        private bool OnPress(KeyInput? input, InputStyle? detected, object player)
        {
            if (_model == null) return false;
            if (player != null && OwnerOnly.Value)
            {
                if (_owner == null) _owner = player; // opened on focus: the first player to press takes it
                else if (!ReferenceEquals(player, _owner)) return true; // someone else's: swallowed
            }
            if (input == null) return true; // e.g. Search: swallowed so the menu underneath stays put

            var effective = Effective(detected);
            var style = effective ?? InputStyle.Strum;
            var hints = HintsFor(effective, player);
            if (hints != _hints)
            {
                _hints = hints;
                _overlay.Render(_model, _hints);
            }

            if (_pending != null || _redDown) return true; // a press is still down: ignore the rest until it's decided

            try
            {
                // Drums act on Red at once: a pad can't be held, and some MIDI kits never report a release, which
                // would turn every Red into a runaway delete.
                if (input == KeyInput.Red && style != InputStyle.Drums)
                {
                    _redDown = true;
                    _redDeleting = false;
                    _redAt = Time.unscaledTime;
                    _redStyle = style;
                    return true;
                }

                // A press that types a letter waits: short is lowercase, long is a capital. Drum pads can't be held,
                // so drums type at once (and use SHIFT on the bottom row for capitals).
                if (_model.View == KeyboardView.Group && !_model.IsOnBottomRow)
                {
                    int index = TypingIndex(input.Value);
                    if (style != InputStyle.Drums && index >= 0)
                    {
                        _pending = new PendingType { Input = input.Value, Index = index, Style = style, At = Time.unscaledTime };
                        return true;
                    }
                }

                var key = style == InputStyle.Drums ? Hints.ForDrums(input.Value) : input.Value;
                AfterApply(_model.Apply(key), style);
            }
            catch (Exception e)
            {
                Disable(e);
            }
            return true;
        }

        /// <summary>In a group: which character a button types (Green the highlighted one, the colors by position), else -1.</summary>
        private int TypingIndex(KeyInput input) => input switch
        {
            KeyInput.Green => _model.Column, // a group's characters are side by side
            KeyInput.Yellow => 0,
            KeyInput.Blue => 1,
            KeyInput.Orange => 2,
            _ => -1,
        };

        /// <summary>Red held past the threshold deletes, then keeps deleting while it stays down.</summary>
        private void UpdateRedHold()
        {
            float now = Time.unscaledTime;
            if (!_redDeleting)
            {
                if (now - _redAt < DeleteHoldSeconds.Value) return;
                _redDeleting = true;
            }
            else if (now < _nextDeleteAt)
            {
                return;
            }
            _nextDeleteAt = now + DeleteRepeatSeconds;
            AfterApply(_model.Apply(KeyInput.Select), _redStyle);
        }

        /// <summary>Red let go: if it never started deleting, it was a short press, so go back (or cancel at the root).</summary>
        private void ReleaseRed()
        {
            _redDown = false;
            if (_redDeleting || _model == null) return;
            AfterApply(_model.Apply(KeyInput.Red), _redStyle);
        }

        private void ResolvePending(bool shifted)
        {
            var pending = _pending;
            _pending = null;
            if (pending == null || _model == null) return;
            AfterApply(_model.Type(pending.Index, shifted), pending.Style);
        }

        private void AfterApply(KeyboardResult result, InputStyle style)
        {
            switch (result)
            {
                case KeyboardResult.Done:
                    // Closing always keeps the text: on a search box that's the filter the player just typed.
                    WriteText();
                    _field.onEndEdit?.Invoke(_field.text);
                    Close("closed, text kept");
                    break;
                default:
                    WriteText();
                    _overlay.Render(_model, _hints);
                    break;
            }
        }

        /// <summary>
        /// A character typed on a computer keyboard while the overlay is open: that player wants to type for real. Close
        /// the overlay, give the text field its focus back with the character added, and stay out of the way until the
        /// field loses focus.
        /// </summary>
        private void OnComputerKeyboardText(char c)
        {
            if (_model == null || char.IsControl(c)) return;
            try
            {
                var field = _field;
                WriteText();
                Close("typing on a computer keyboard");
                if (field == null) return;

                _leftToComputerKeyboard = field;
                _leftAt = Time.unscaledTime;
                if (field.characterLimit <= 0 || field.text.Length < field.characterLimit) field.text += c;
                StartCoroutine(FocusAtEnd(field));
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        /// <summary>TMP activates a field on its next update and may select all its text then; put the caret at the end instead.</summary>
        private static IEnumerator FocusAtEnd(TMP_InputField field)
        {
            bool selectAll = field.onFocusSelectAll;
            field.onFocusSelectAll = false;
            field.ActivateInputField();
            yield return null;
            yield return null;
            if (field != null)
            {
                field.MoveTextEnd(false);
                field.onFocusSelectAll = selectAll;
            }
        }

        /// <summary>YARG ignores all menu input while a text field has focus, so the keyboard keeps the focus off it.</summary>
        private static void Unfocus(TMP_InputField field)
        {
            if (field.isFocused) field.DeactivateInputField();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == field.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Setting the field's text raises its change event, which is what makes live search work.</summary>
        private void WriteText()
        {
            if (_field != null && _model != null && _field.text != _model.Text) _field.text = _model.Text;
        }

        /// <summary>
        /// Keeps the music library's search box looking focused (the screen dimmed around it) while the keyboard types
        /// into it, though the keyboard has taken its focus away. Without this, a click on the box dimmed and undimmed
        /// the screen twice (Crono141, 2026-12-20). Fails soft.
        /// </summary>
        private void SearchLook(bool focused)
        {
            if (!_searchLook || _field == null) return;
            try
            {
                YargBridge.SetSearchFocusLook(_field, focused);
            }
            catch (Exception e)
            {
                _searchLook = false;
                Log.LogWarning($"Couldn't keep the search box's focused look; the screen undims while typing: {e.Message}");
            }
        }

        private void Close(string reason)
        {
            YargBridge.StopIntercepting();
            if (_textInputSource != null)
            {
                _textInputSource.onTextInput -= OnComputerKeyboardText;
                _textInputSource = null;
            }
            _overlay?.Hide();
            if (_field != null) SearchLook(_field.isFocused);
            _pending = null;
            _redDown = false;
            _model = null;
            _field = null;
            _owner = null;
            Log.LogInfo($"Keyboard closed ({reason}).");
        }

        private void Disable(Exception e)
        {
            Log.LogError($"Talking to YARG failed, so the keyboard is now off until YARG restarts: {e}");
            _enabled = false;
            try
            {
                if (_model != null) Close("error");
                YargBridge.UnsubscribeMenuInput();
            }
            catch { /* already failing; nothing more to do */ }
        }

        private void OnDestroy()
        {
            if (!_enabled) return;
            try
            {
                if (_model != null) Close("plugin unloaded");
                YargBridge.UnsubscribeMenuInput();
            }
            catch { /* shutting down */ }
        }

        // ------------------------------------------------------------ which text field

        /// <summary>The text field that has keyboard focus right now, if it takes free text.</summary>
        private static TMP_InputField FocusedField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var field = selected != null ? selected.GetComponentInParent<TMP_InputField>() : null;
            return field != null && field.isFocused && IsTypeable(field) ? field : null;
        }

        /// <summary>For the hold button: the selected field; else the music library's search box; else the screen's only text field.</summary>
        private static TMP_InputField FindTargetField(out string why)
        {
            why = null;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var field = selected != null ? selected.GetComponentInParent<TMP_InputField>() : null;
            if (IsTypeable(field)) return field;

            field = YargBridge.MusicLibrarySearchField();
            if (IsTypeable(field)) return field;

            var fields = FindObjectsByType<TMP_InputField>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(IsTypeable)
                .ToList();
            if (fields.Count == 1) return fields[0];

            why = fields.Count == 0
                ? "there's no text field on this screen"
                : $"there are {fields.Count} text fields on this screen and none is selected";
            return null;
        }

        /// <summary>
        /// Text fields that take free text. Number fields are left alone: typing into them skips their checks. So are
        /// the folder picker's fields (YARG ignores menu input while the picker is open) and the profile screen's name
        /// fields (they end their edit when the keyboard takes their focus, cancelling the rename).
        /// </summary>
        private static bool IsTypeable(TMP_InputField field) =>
            field != null && field.isActiveAndEnabled && field.interactable && !field.readOnly && !YargBridge.InFilePicker(field) &&
            !YargBridge.OnProfileScreen(field) &&
            field.contentType is TMP_InputField.ContentType.Standard or TMP_InputField.ContentType.Autocorrected
                or TMP_InputField.ContentType.Alphanumeric or TMP_InputField.ContentType.Name;
    }
}
