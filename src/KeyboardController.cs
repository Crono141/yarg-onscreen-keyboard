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
        private string _original;
        private KeyboardOverlay _overlay;
        private Keyboard _textInputSource;

        /// <summary>The style of whoever pressed last; the overlay's hints follow it.</summary>
        private InputStyle _style = InputStyle.Strum;

        /// <summary>Directions held on a pointing device (Pointer style), from press and release events.</summary>
        private bool _up, _down, _left, _right;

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
                    else if (_field.isFocused) Unfocus(_field); // clicked again: YARG would block menu input
                    return;
                }

                var focused = FocusedField();
                if (focused != _leftToComputerKeyboard && Time.unscaledTime - _leftAt > HandOffSeconds)
                    _leftToComputerKeyboard = null;

                if (OpenOnFocus.Value && focused != null && focused != _leftToComputerKeyboard)
                {
                    if (Time.unscaledTime - _lastComputerKeyboardAt < ComputerKeyboardGraceSeconds)
                    {
                        _leftToComputerKeyboard = focused;
                        _leftAt = Time.unscaledTime;
                    }
                    else
                        TryOpen(focused, "text field focused");
                    return;
                }

                if (_holdHeld && !_openedThisHold && Time.unscaledTime - _holdDownAt >= OpenHoldSeconds.Value)
                {
                    _openedThisHold = true;
                    var field = FindTargetField(out string why);
                    if (field != null) TryOpen(field, $"{OpenHoldButton.Value} held");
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
            Log.LogInfo($"Hook check: all {hooks.Checked} YARG targets found. To type: {(ways.Length > 0 ? ways : "both ways to open are turned off in the config")}.");
            return true;
        }

        private static InputStyle? Effective(InputStyle? detected)
        {
            if (detected == null) return null; // the computer keyboard steps like a guitar, whatever the setting
            return StyleSetting.Value switch
            {
                InputStyleSetting.Strum => InputStyle.Strum,
                InputStyleSetting.Drums => InputStyle.Drums,
                InputStyleSetting.Pointer => InputStyle.Pointer,
                _ => detected,
            };
        }

        /// <summary>Raw menu input, presses and releases, from every device. Runs inside YARG's input processing, so it never throws.</summary>
        private void OnMenuButton(KeyInput? input, bool pressed, InputStyle? detected)
        {
            if (!_enabled) return;
            try
            {
                HandleMenuButton(input, pressed, detected);
            }
            catch (Exception e)
            {
                Disable(e);
            }
        }

        private void HandleMenuButton(KeyInput? input, bool pressed, InputStyle? detected)
        {
            var style = Effective(detected);
            if (style == null)
            {
                // The computer keyboard (YARG's default menu keys). Its Select is Backspace: never treat it as a hold.
                if (pressed) _lastComputerKeyboardAt = Time.unscaledTime;
                return;
            }

            if (style == InputStyle.Pointer && TrackDirection(input, pressed))
            {
                if (_model != null)
                {
                    _style = InputStyle.Pointer;
                    Point();
                }
                return;
            }

            if (input == null || input != ToKeyInput(OpenHoldButton.Value)) return;

            if (pressed)
            {
                if (_holdHeld) return;
                _holdHeld = true;
                // Inside the keyboard the button has its own job; holding it there must not reopen it after closing.
                _openedThisHold = _model != null;
                _holdDownAt = Time.unscaledTime;
            }
            else
            {
                _holdHeld = false;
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

        private void TryOpen(TMP_InputField field, string how)
        {
            _field = field;
            _original = field.text ?? "";
            _model = new KeyboardModel(_original, field.characterLimit, CaseMode.Words);

            Unfocus(field);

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
            _overlay.Show(_model, _style);
            if (_style == InputStyle.Pointer) Point();
            Log.LogInfo($"Keyboard opened for \"{field.name}\" ({how}).");
        }

        /// <returns>True if it was a direction (now tracked).</returns>
        private bool TrackDirection(KeyInput? input, bool pressed)
        {
            switch (input)
            {
                case KeyInput.Up: _up = pressed; return true;
                case KeyInput.Down: _down = pressed; return true;
                case KeyInput.Left: _left = pressed; return true;
                case KeyInput.Right: _right = pressed; return true;
                default: return false;
            }
        }

        /// <summary>Pointer style: the highlight follows the held direction; neutral is the middle cell.</summary>
        private void Point()
        {
            int vertical = (_down ? 1 : 0) - (_up ? 1 : 0);
            int horizontal = (_right ? 1 : 0) - (_left ? 1 : 0);
            _model.Point(vertical, horizontal);
            _overlay.Render(_model, _style);
        }

        /// <summary>Every menu press while the keyboard is open. Returns true to keep YARG's menus from seeing it.</summary>
        private bool OnPress(KeyInput? input, InputStyle? detected)
        {
            if (_model == null) return false;
            if (input == null) return true; // e.g. Search: swallowed so the menu underneath stays put

            var style = Effective(detected) ?? InputStyle.Strum;
            _style = style;

            // Pointer style: directions come from the raw press/release events (see OnMenuButton), not single presses.
            if (style == InputStyle.Pointer && input is KeyInput.Up or KeyInput.Down or KeyInput.Left or KeyInput.Right)
                return true;

            var key = style == InputStyle.Drums && input == KeyInput.Orange ? KeyInput.CycleColumn : input.Value;

            try
            {
                switch (_model.Apply(key))
                {
                    case KeyboardResult.Done:
                        WriteText();
                        _field.onEndEdit?.Invoke(_field.text);
                        Close("done");
                        break;
                    case KeyboardResult.Cancelled:
                        _field.text = _original;
                        Close("cancelled");
                        break;
                    default:
                        WriteText();
                        // After a view change the cursor is back in the middle; a still-held direction points again.
                        if (style == InputStyle.Pointer) Point();
                        else _overlay.Render(_model, _style);
                        break;
                }
            }
            catch (Exception e)
            {
                Disable(e);
            }
            return true;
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

        private void Close(string reason)
        {
            YargBridge.StopIntercepting();
            if (_textInputSource != null)
            {
                _textInputSource.onTextInput -= OnComputerKeyboardText;
                _textInputSource = null;
            }
            _overlay?.Hide();
            _model = null;
            _field = null;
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

        /// <summary>Text fields that take free text. Number fields are left alone: typing into them skips their checks.</summary>
        private static bool IsTypeable(TMP_InputField field) =>
            field != null && field.isActiveAndEnabled && field.interactable && !field.readOnly &&
            field.contentType is TMP_InputField.ContentType.Standard or TMP_InputField.ContentType.Autocorrected
                or TMP_InputField.ContentType.Alphanumeric or TMP_InputField.ContentType.Name;
    }
}
