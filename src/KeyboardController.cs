using System;
using System.Linq;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using YargOnscreenKeyboard.Game;
using YargOnscreenKeyboard.Model;
using YargOnscreenKeyboard.UI;

namespace YargOnscreenKeyboard
{
    /// <summary>
    /// Opens the keyboard when a player holds Select on a screen with a text field, routes every menu press to
    /// <see cref="KeyboardModel"/> while it's open, and writes the text into the field as it changes (so pages that
    /// search as you type, like YARG's music library, update live). Lives on the plugin's persistent object.
    /// Any failure talking to YARG switches the keyboard off and is logged, never thrown into the game.
    /// </summary>
    internal sealed class KeyboardController : MonoBehaviour
    {
        /// <summary>How long Select must be held to open the keyboard. A short press keeps doing what YARG does with it.</summary>
        private const float HoldSeconds = 0.5f;

        internal static ManualLogSource Log;

        private bool _checked, _enabled;

        private bool _selectHeld, _openedThisHold;
        private float _selectDownAt;

        private KeyboardModel _model;
        private TMP_InputField _field;
        private string _original;
        private KeyboardOverlay _overlay;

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
                    return;
                }

                if (_selectHeld && !_openedThisHold && Time.unscaledTime - _selectDownAt >= HoldSeconds)
                {
                    _openedThisHold = true;
                    TryOpen();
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

            Log.LogInfo($"Hook check: all {hooks.Checked} YARG targets found. Hold Select on a screen with a text field to type.");
            return true;
        }

        /// <summary>Raw menu input, presses and releases. Only Select from a player (not the computer keyboard) counts.</summary>
        private void OnMenuButton(KeyInput? input, bool pressed, bool fromPlayer)
        {
            // On a computer keyboard, YARG's default Select is Backspace: holding it while typing must not open us.
            if (input != KeyInput.Select || !fromPlayer) return;

            if (pressed)
            {
                if (_selectHeld) return;
                _selectHeld = true;
                // Inside the keyboard Select is backspace; holding it there must not reopen the keyboard after closing.
                _openedThisHold = _model != null;
                _selectDownAt = Time.unscaledTime;
            }
            else
            {
                _selectHeld = false;
            }
        }

        private void TryOpen()
        {
            var field = FindTargetField(out string why);
            if (field == null)
            {
                Log.LogInfo($"Held Select, but {why}.");
                return;
            }

            _field = field;
            _original = field.text ?? "";
            _model = new KeyboardModel(_original, field.characterLimit, CaseMode.Words);

            // YARG ignores all menu input while a text field has focus, so take the focus away.
            if (field.isFocused) field.DeactivateInputField();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == field.gameObject)
                EventSystem.current.SetSelectedGameObject(null);

            if (!YargBridge.StartIntercepting(OnPress))
            {
                Log.LogWarning("YARG's menu navigation isn't ready; can't open the keyboard here.");
                _model = null;
                _field = null;
                return;
            }

            _overlay ??= new KeyboardOverlay();
            _overlay.Show(_model);
            Log.LogInfo($"Keyboard opened for \"{field.name}\".");
        }

        /// <summary>Every menu press while the keyboard is open. Returns true to keep YARG's menus from seeing it.</summary>
        private bool OnPress(KeyInput? input)
        {
            if (_model == null) return false;
            if (input == null) return true; // e.g. Search: swallowed so the menu underneath stays put

            try
            {
                switch (_model.Apply(input.Value))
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
                        _overlay.Render(_model);
                        break;
                }
            }
            catch (Exception e)
            {
                Disable(e);
            }
            return true;
        }

        /// <summary>Setting the field's text raises its change event, which is what makes live search work.</summary>
        private void WriteText()
        {
            if (_field != null && _field.text != _model.Text) _field.text = _model.Text;
        }

        private void Close(string reason)
        {
            YargBridge.StopIntercepting();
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

        /// <summary>The focused field; else the music library's search box; else the screen's only text field.</summary>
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
