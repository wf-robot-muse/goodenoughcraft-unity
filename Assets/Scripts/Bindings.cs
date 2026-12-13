using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Remappable actions, mirroring the Godot DEFAULT_BINDINGS table.
    /// A binding spec is a compact string:
    ///   key:&lt;Key enum&gt;  mouse:Left|Right|Middle|ScrollUp|ScrollDown
    ///   pad:&lt;GamepadButton enum&gt;  padaxis:&lt;axis&gt;+|-
    /// Effective bindings repair partial rebinds: if a saved set lost
    /// its gamepad (or keyboard/mouse) events, the defaults for that
    /// category are restored alongside — an action can never be
    /// stripped of a whole device category (Godot v0.2.1 lesson).
    /// </summary>
    public static class Bindings
    {
        public static readonly (string Id, string Label)[] Actions =
        {
            ("move_forward", "Move forward"),
            ("move_back", "Move back"),
            ("move_left", "Move left"),
            ("move_right", "Move right"),
            ("jump", "Jump / swim up"),
            ("sprint", "Sprint"),
            ("fly_toggle", "Toggle fly"),
            ("fly_up", "Fly up"),
            ("fly_down", "Fly down"),
            ("flashlight", "Flashlight"),
            ("mine", "Mine block"),
            ("place", "Place block"),
            ("hotbar_next", "Hotbar next"),
            ("hotbar_prev", "Hotbar previous"),
            ("hotbar_1", "Hotbar slot 1"),
            ("hotbar_2", "Hotbar slot 2"),
            ("hotbar_3", "Hotbar slot 3"),
            ("hotbar_4", "Hotbar slot 4"),
            ("hotbar_5", "Hotbar slot 5"),
            ("hotbar_6", "Hotbar slot 6"),
            ("hotbar_7", "Hotbar slot 7"),
            ("hotbar_8", "Hotbar slot 8"),
            ("hotbar_9", "Hotbar slot 9"),
            ("hotbar_10", "Hotbar slot 10"),
            ("pause", "Pause menu"),
        };

        private static readonly Dictionary<string, string[]> Defaults =
            new Dictionary<string, string[]>
            {
                ["move_forward"] = new[] { "key:W", "padaxis:LeftStickY+" },
                ["move_back"] = new[] { "key:S", "padaxis:LeftStickY-" },
                ["move_left"] = new[] { "key:A", "padaxis:LeftStickX-" },
                ["move_right"] = new[] { "key:D", "padaxis:LeftStickX+" },
                ["jump"] = new[] { "key:Space", "pad:ButtonSouth" },
                ["sprint"] = new[] { "key:LeftShift", "key:RightShift", "pad:LeftStick" },
                ["fly_toggle"] = new[] { "key:F", "pad:ButtonNorth" },
                ["fly_up"] = new[] { "key:Space", "pad:RightShoulder" },
                // Godot default is Ctrl; Unity WebGL uses C because
                // Ctrl+W closes the browser tab (Loop 2 decision).
                ["fly_down"] = new[] { "key:C", "pad:LeftShoulder" },
                ["flashlight"] = new[] { "key:L", "pad:RightStick" },
                ["mine"] = new[] { "mouse:Left", "pad:RightTrigger" },
                ["place"] = new[] { "mouse:Right", "pad:LeftTrigger" },
                ["hotbar_next"] = new[] { "mouse:ScrollDown", "pad:DPadRight" },
                ["hotbar_prev"] = new[] { "mouse:ScrollUp", "pad:DPadLeft" },
                ["hotbar_1"] = new[] { "key:Digit1" },
                ["hotbar_2"] = new[] { "key:Digit2" },
                ["hotbar_3"] = new[] { "key:Digit3" },
                ["hotbar_4"] = new[] { "key:Digit4" },
                ["hotbar_5"] = new[] { "key:Digit5" },
                ["hotbar_6"] = new[] { "key:Digit6" },
                ["hotbar_7"] = new[] { "key:Digit7" },
                ["hotbar_8"] = new[] { "key:Digit8" },
                ["hotbar_9"] = new[] { "key:Digit9" },
                ["hotbar_10"] = new[] { "key:Digit0" },
                ["pause"] = new[] { "key:Escape", "pad:Start" },
            };

        public static bool IsKnownAction(string action) =>
            action != null && Defaults.ContainsKey(action);

        public static bool IsPadSpec(string spec) =>
            spec != null && (spec.StartsWith("pad:") || spec.StartsWith("padaxis:"));

        public static bool IsValidSpec(string spec)
        {
            if (string.IsNullOrEmpty(spec) || spec.Length > 64) return false;
            int colon = spec.IndexOf(':');
            if (colon <= 0) return false;
            string kind = spec.Substring(0, colon);
            string value = spec.Substring(colon + 1);
            switch (kind)
            {
                case "key":
                    return Enum.TryParse(value, out Key key) && key != Key.None;
                case "mouse":
                    return value == "Left" || value == "Right" ||
                           value == "Middle" || value == "ScrollUp" ||
                           value == "ScrollDown";
                case "pad":
                    return Enum.TryParse(value, out GamepadButton _);
                case "padaxis":
                    if (value.Length < 2) return false;
                    char sign = value[value.Length - 1];
                    string axis = value.Substring(0, value.Length - 1);
                    return (sign == '+' || sign == '-') &&
                           (axis == "LeftStickX" || axis == "LeftStickY" ||
                            axis == "RightStickX" || axis == "RightStickY" ||
                            axis == "LeftTrigger" || axis == "RightTrigger");
                default:
                    return false;
            }
        }

        /// <summary>Saved specs for an action, validated; null if none saved.</summary>
        private static List<string> SavedSpecs(GameSettings settings, string action)
        {
            if (settings?.bindings == null) return null;
            foreach (BindingEntry entry in settings.bindings)
            {
                if (entry == null || entry.action != action) continue;
                var specs = new List<string>();
                if (entry.specs != null)
                    foreach (string spec in entry.specs)
                        if (IsValidSpec(spec) && !specs.Contains(spec))
                            specs.Add(spec);
                return specs;
            }
            return null;
        }

        /// <summary>
        /// The bindings actually in force, with strip-protection repair.
        /// </summary>
        public static List<string> EffectiveSpecs(GameSettings settings, string action)
        {
            if (!Defaults.TryGetValue(action, out string[] defaults))
                return new List<string>();
            List<string> saved = SavedSpecs(settings, action);
            if (saved == null || saved.Count == 0)
                return new List<string>(defaults);
            var result = new List<string>(saved);
            bool hasPad = result.Exists(IsPadSpec);
            bool hasKbMouse = result.Exists(s => !IsPadSpec(s));
            foreach (string spec in defaults)
            {
                if (IsPadSpec(spec) && !hasPad && !result.Contains(spec))
                    result.Add(spec);
                if (!IsPadSpec(spec) && !hasKbMouse && !result.Contains(spec))
                    result.Add(spec);
            }
            return result;
        }

        /// <summary>Rebind one action to a single captured spec.</summary>
        public static void Rebind(GameSettings settings, string action, string spec)
        {
            if (settings == null || !IsKnownAction(action) || !IsValidSpec(spec))
                return;
            settings.bindings.RemoveAll(e => e == null || e.action == action);
            settings.bindings.Add(new BindingEntry
            {
                action = action,
                specs = new List<string> { spec },
            });
        }

        public static void ResetAll(GameSettings settings)
        {
            if (settings != null) settings.bindings.Clear();
        }

        public static string PrettySpec(string spec)
        {
            if (!IsValidSpec(spec)) return spec ?? "";
            int colon = spec.IndexOf(':');
            string kind = spec.Substring(0, colon);
            string value = spec.Substring(colon + 1);
            switch (kind)
            {
                case "key":
                    if (value.StartsWith("Digit")) return value.Substring(5);
                    if (value == "LeftShift" || value == "RightShift") return "Shift";
                    return value;
                case "mouse":
                    return value == "ScrollUp" ? "Wheel up"
                         : value == "ScrollDown" ? "Wheel down"
                         : value + " mouse";
                case "pad":
                    return "Pad " + value;
                case "padaxis":
                    return "Pad " + value;
                default:
                    return spec;
            }
        }

        public static string Summary(GameSettings settings, string action)
        {
            List<string> specs = EffectiveSpecs(settings, action);
            if (specs.Count == 0) return "(unbound)";
            var parts = new List<string>();
            foreach (string spec in specs) parts.Add(PrettySpec(spec));
            return string.Join(" / ", parts);
        }
    }

    /// <summary>
    /// Polls the current devices against the effective bindings.
    /// GameApp sets Settings when a profile is selected.
    /// </summary>
    public static class InputPoller
    {
        public static GameSettings Settings { get; set; } = new GameSettings();
        public static string LastGamepadInput { get; private set; } = "(none yet)";
        public static bool LastInputWasGamepad { get; private set; }
        public static bool LastInputWasTouch { get; set; }

        private static readonly Dictionary<string, List<string>> Cache =
            new Dictionary<string, List<string>>();
        private static GameSettings _cachedFor;
        private static int _cachedBindingCount = -1;

        private static List<string> Specs(string action)
        {
            int count = Settings?.bindings?.Count ?? 0;
            if (!ReferenceEquals(_cachedFor, Settings) || count != _cachedBindingCount)
            {
                Cache.Clear();
                _cachedFor = Settings;
                _cachedBindingCount = count;
            }
            if (!Cache.TryGetValue(action, out List<string> specs))
            {
                specs = Bindings.EffectiveSpecs(Settings, action);
                Cache[action] = specs;
            }
            return specs;
        }

        public static void InvalidateCache() => Cache.Clear();

        private static float AxisValue(string axis)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return 0f;
            switch (axis)
            {
                case "LeftStickX": return pad.leftStick.x.ReadValue();
                case "LeftStickY": return pad.leftStick.y.ReadValue();
                case "RightStickX": return pad.rightStick.x.ReadValue();
                case "RightStickY": return pad.rightStick.y.ReadValue();
                case "LeftTrigger": return pad.leftTrigger.ReadValue();
                case "RightTrigger": return pad.rightTrigger.ReadValue();
                default: return 0f;
            }
        }

        private static ButtonControl PadButton(string name)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return null;
            if (!Enum.TryParse(name, out GamepadButton button)) return null;
            try { return pad[button]; }
            catch { return null; }
        }

        private static bool SpecHeld(string spec)
        {
            int colon = spec.IndexOf(':');
            string kind = spec.Substring(0, colon);
            string value = spec.Substring(colon + 1);
            switch (kind)
            {
                case "key":
                    Keyboard kb = Keyboard.current;
                    return kb != null && Enum.TryParse(value, out Key key) &&
                           kb[key].isPressed;
                case "mouse":
                    Mouse mouse = Mouse.current;
                    if (mouse == null) return false;
                    if (value == "Left") return mouse.leftButton.isPressed;
                    if (value == "Right") return mouse.rightButton.isPressed;
                    if (value == "Middle") return mouse.middleButton.isPressed;
                    return false; // scroll is press-only
                case "pad":
                    ButtonControl button = PadButton(value);
                    return button != null && button.isPressed;
                case "padaxis":
                    float v = AxisValue(value.Substring(0, value.Length - 1));
                    return value.EndsWith("+") ? v > 0.5f : v < -0.5f;
                default:
                    return false;
            }
        }

        private static bool SpecPressed(string spec)
        {
            int colon = spec.IndexOf(':');
            string kind = spec.Substring(0, colon);
            string value = spec.Substring(colon + 1);
            switch (kind)
            {
                case "key":
                    Keyboard kb = Keyboard.current;
                    return kb != null && Enum.TryParse(value, out Key key) &&
                           kb[key].wasPressedThisFrame;
                case "mouse":
                    Mouse mouse = Mouse.current;
                    if (mouse == null) return false;
                    if (value == "Left") return mouse.leftButton.wasPressedThisFrame;
                    if (value == "Right") return mouse.rightButton.wasPressedThisFrame;
                    if (value == "Middle") return mouse.middleButton.wasPressedThisFrame;
                    float scroll = mouse.scroll.ReadValue().y;
                    if (value == "ScrollUp") return scroll > 0.01f;
                    if (value == "ScrollDown") return scroll < -0.01f;
                    return false;
                case "pad":
                    ButtonControl button = PadButton(value);
                    return button != null && button.wasPressedThisFrame;
                case "padaxis":
                    // Analog press edge is approximated by held state;
                    // trigger mining uses pad buttons, sticks use axes.
                    return SpecHeld(spec);
                default:
                    return false;
            }
        }

        public static bool Held(string action)
        {
            foreach (string spec in Specs(action))
                if (SpecHeld(spec))
                {
                    if (Bindings.IsPadSpec(spec)) NoteGamepad(spec);
                    else LastInputWasGamepad = false;
                    return true;
                }
            return false;
        }

        public static bool Pressed(string action)
        {
            foreach (string spec in Specs(action))
                if (SpecPressed(spec))
                {
                    if (Bindings.IsPadSpec(spec)) NoteGamepad(spec);
                    else LastInputWasGamepad = false;
                    return true;
                }
            return false;
        }

        private static void NoteGamepad(string spec)
        {
            LastGamepadInput = Bindings.PrettySpec(spec);
            LastInputWasGamepad = true;
        }

        /// <summary>Analog move axes: keys (digital) + left stick.</summary>
        public static Vector2 MoveAxes()
        {
            float x = (Held("move_right") ? 1f : 0f) - (Held("move_left") ? 1f : 0f);
            float y = (Held("move_forward") ? 1f : 0f) - (Held("move_back") ? 1f : 0f);
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (stick.magnitude > 0.15f)
                {
                    x = stick.x;
                    y = stick.y;
                    NoteGamepad("padaxis:LeftStickX+");
                }
            }
            var move = new Vector2(x, y);
            if (move.sqrMagnitude > 1f) move.Normalize();
            return move;
        }

        /// <summary>Right-stick look, degrees this frame.</summary>
        public static Vector2 PadLookDegrees(float deltaTime)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return Vector2.zero;
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.magnitude < 0.12f) return Vector2.zero;
            NoteGamepad("padaxis:RightStickX+");
            const float degreesPerSecond = 140f; // Godot 2.4 rad/s ≈ 137.5
            return new Vector2(stick.x, stick.y) * degreesPerSecond * deltaTime;
        }

        /// <summary>
        /// Capture the next pressed control as a binding spec for the
        /// rebind UI. Returns null when nothing was pressed this frame.
        /// Escape returns "key:Escape" so the caller can cancel.
        /// </summary>
        public static string CaptureNextInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
                foreach (KeyControl control in kb.allKeys)
                    if (control.wasPressedThisFrame &&
                        control.keyCode != Key.None)
                        return "key:" + control.keyCode;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) return "mouse:Left";
                if (mouse.rightButton.wasPressedThisFrame) return "mouse:Right";
                if (mouse.middleButton.wasPressedThisFrame) return "mouse:Middle";
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.01f) return "mouse:ScrollUp";
                if (scroll < -0.01f) return "mouse:ScrollDown";
            }
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                foreach (GamepadButton button in Enum.GetValues(typeof(GamepadButton)))
                {
                    ButtonControl control;
                    try { control = pad[button]; }
                    catch { continue; }
                    if (control != null && control.wasPressedThisFrame)
                        return "pad:" + button;
                }
                string[] axes = { "LeftStickX", "LeftStickY", "RightStickX",
                                  "RightStickY", "LeftTrigger", "RightTrigger" };
                foreach (string axis in axes)
                {
                    float v = AxisValue(axis);
                    if (v > 0.7f) return "padaxis:" + axis + "+";
                    if (v < -0.7f) return "padaxis:" + axis + "-";
                }
            }
            return null;
        }
    }
}
