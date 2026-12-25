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
            ("sneak", "Sneak / fly down"),
            ("inventory", "Creative inventory"),
            ("pick_block", "Pick block"),
            ("camera_toggle", "Camera view (1st/3rd)"),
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
                ["jump"] = new[] { "key:Space", "pad:South" },
                // Round A Minecraft defaults: Shift sneaks,
                // Ctrl or double-tap W sprints. (Ctrl+W closes
                // browser tabs, so double-tap W is the WebGL
                // sprint; Ctrl works in native builds.)
                ["sprint"] = new[] { "key:LeftCtrl", "key:RightCtrl", "pad:LeftStick" },
                ["sneak"] = new[] { "key:LeftShift", "key:RightShift", "pad:East" },
                ["inventory"] = new[] { "key:E", "pad:West" },
                ["pick_block"] = new[] { "mouse:Middle", "pad:DpadUp" },
                ["camera_toggle"] = new[] { "key:F5", "pad:DpadDown" },
                ["fly_toggle"] = new[] { "key:F", "pad:North" },
                ["fly_up"] = new[] { "key:Space", "pad:RightShoulder" },
                // Godot default is Ctrl; Unity WebGL uses C because
                // Ctrl+W closes the browser tab (Loop 2 decision).
                ["fly_down"] = new[] { "key:C", "key:LeftShift", "key:RightShift", "pad:LeftShoulder" },
                ["flashlight"] = new[] { "key:L", "pad:RightStick" },
                ["mine"] = new[] { "mouse:Left", "pad:RightTrigger" },
                ["place"] = new[] { "mouse:Right", "pad:LeftTrigger" },
                ["hotbar_next"] = new[] { "mouse:ScrollDown", "pad:DpadRight" },
                ["hotbar_prev"] = new[] { "mouse:ScrollUp", "pad:DpadLeft" },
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
                    // IsDefined + leading-letter check: Enum.TryParse
                    // alone accepts numeric strings ("key:999") from
                    // imported settings, which then throw in kb[key].
                    return value.Length > 0 && char.IsLetter(value[0]) &&
                           Enum.TryParse(value, out Key key) &&
                           Enum.IsDefined(typeof(Key), key) &&
                           key != Key.None;
                case "mouse":
                    return value == "Left" || value == "Right" ||
                           value == "Middle" || value == "ScrollUp" ||
                           value == "ScrollDown";
                case "pad":
                    return value.Length > 0 && char.IsLetter(value[0]) &&
                           Enum.TryParse(value, out GamepadButton button) &&
                           Enum.IsDefined(typeof(GamepadButton), button);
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

        /// <summary>Action already using a spec, or null. A spec
        /// bound to two actions fires both (e.g. jump+forward on
        /// one key) and can strand pause; rebinds that collide
        /// are rejected instead.</summary>
        public static string ConflictingAction(GameSettings settings,
                                               string action, string spec)
        {
            foreach ((string id, string _) in Actions)
            {
                if (id == action) continue;
                // Intentional default sharing: Space = jump and
                // fly-up (context decides).
                if ((action == "jump" && id == "fly_up") ||
                    (action == "fly_up" && id == "jump")) continue;
                // Shift = sneak and fly-down (Minecraft creative).
                if ((action == "sneak" && id == "fly_down") ||
                    (action == "fly_down" && id == "sneak")) continue;
                if (EffectiveSpecs(settings, id).Contains(spec))
                    return id;
            }
            return null;
        }

        /// <summary>Rebind one action to a single captured spec.
        /// Returns false when rejected (invalid or conflicting).</summary>
        public static bool Rebind(GameSettings settings, string action, string spec)
        {
            if (settings == null || !IsKnownAction(action) ||
                !IsValidSpec(spec) ||
                ConflictingAction(settings, action, spec) != null)
                return false;
            settings.bindings.RemoveAll(e => e == null || e.action == action);
            settings.bindings.Add(new BindingEntry
            {
                action = action,
                specs = new List<string> { spec },
            });
            return true;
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
                    if (value == "LeftCtrl" || value == "RightCtrl") return "Ctrl";
                    return value;
                case "mouse":
                    return value == "ScrollUp" ? "Wheel up"
                         : value == "ScrollDown" ? "Wheel down"
                         : value + " mouse";
                case "pad":
                    switch (value)
                    {
                        case "South": return "Pad A (South)";
                        case "North": return "Pad Y (North)";
                        case "East": return "Pad B (East)";
                        case "West": return "Pad X (West)";
                        default: return "Pad " + value;
                    }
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

        /// <summary>
        /// Which device the player most recently actually used.
        /// Updated from real events (bound input, mouse click/look,
        /// touch begin), so switching devices always unsticks the
        /// click-to-lock / prompt / pause gating.
        /// </summary>
        public enum InputDevice { KeyboardMouse, Gamepad, Touch }
        public static InputDevice LastDevice { get; private set; } =
            InputDevice.KeyboardMouse;
        public static bool LastInputWasGamepad =>
            LastDevice == InputDevice.Gamepad;
        public static bool LastInputWasTouch =>
            LastDevice == InputDevice.Touch;
        public static float LastTouchTime { get; private set; } = -100f;

        public static void NoteKeyboardMouse() =>
            LastDevice = InputDevice.KeyboardMouse;

        public static void NoteTouch()
        {
            LastDevice = InputDevice.Touch;
            LastTouchTime = Time.time;
        }

        private static readonly Dictionary<string, List<string>> Cache =
            new Dictionary<string, List<string>>();
        private static GameSettings _cachedFor;
        private static int _cachedBindingHash;

        private static int BindingHash()
        {
            unchecked
            {
                int hash = 17;
                if (Settings?.bindings != null)
                    foreach (BindingEntry entry in Settings.bindings)
                    {
                        if (entry == null) continue;
                        hash = hash * 31 + (entry.action?.GetHashCode() ?? 0);
                        if (entry.specs != null)
                            foreach (string spec in entry.specs)
                                hash = hash * 31 + (spec?.GetHashCode() ?? 0);
                    }
                return hash;
            }
        }

        private static List<string> Specs(string action)
        {
            int hash = BindingHash();
            if (!ReferenceEquals(_cachedFor, Settings) ||
                hash != _cachedBindingHash)
            {
                Cache.Clear();
                _cachedFor = Settings;
                _cachedBindingHash = hash;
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
            if (!Enum.TryParse(name, out GamepadButton button) ||
                !Enum.IsDefined(typeof(GamepadButton), button)) return null;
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
                           Enum.IsDefined(typeof(Key), key) &&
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
                           Enum.IsDefined(typeof(Key), key) &&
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
                    else NoteKeyboardMouse();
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
                    else NoteKeyboardMouse();
                    return true;
                }
            return false;
        }

        /// <summary>Device category a binding spec belongs to.</summary>
        public enum SpecCategory { Key, Mouse, Pad }

        public static SpecCategory CategoryOf(string spec)
        {
            if (Bindings.IsPadSpec(spec)) return SpecCategory.Pad;
            return spec != null && spec.StartsWith("mouse:")
                ? SpecCategory.Mouse : SpecCategory.Key;
        }

        /// <summary>
        /// Held state restricted to one device category, so callers
        /// can gate by device (mouse specs need pointer lock, key/pad
        /// specs do not) instead of by action — a rebound mine/place
        /// stays live on whatever device it was bound to.
        /// </summary>
        public static bool HeldByCategory(string action, SpecCategory category)
        {
            foreach (string spec in Specs(action))
            {
                if (CategoryOf(spec) != category) continue;
                if (SpecHeld(spec))
                {
                    if (category == SpecCategory.Pad) NoteGamepad(spec);
                    else NoteKeyboardMouse();
                    return true;
                }
            }
            return false;
        }

        private static void NoteGamepad(string spec)
        {
            LastGamepadInput = Bindings.PrettySpec(spec);
            LastDevice = InputDevice.Gamepad;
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
