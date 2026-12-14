using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace GoodEnoughCraft
{
    public enum TouchSamplePhase { Began, Moved, Stationary, Ended, Canceled }

    /// <summary>One touch sample; the seam the harness/tests drive.</summary>
    public struct TouchSample
    {
        public int Id;
        public TouchSamplePhase Phase;
        public Vector2 Pos; // bottom-left origin pixels
        public TouchSample(int id, TouchSamplePhase phase, Vector2 pos)
        {
            Id = id; Phase = phase; Pos = pos;
        }
    }

    /// <summary>
    /// Minecraft Bedrock-style touch layer (Godot v0.2.3 parity):
    /// dynamic left-thumb joystick (rim = sprint), drag to look,
    /// tap to place at the tap point, hold to mine under the finger
    /// with a progress ring, JUMP/FLY/LAMP/DOWN/pause buttons,
    /// tappable hotbar. Left-handed setting mirrors the layout.
    /// Appears automatically on mobile / first touch.
    ///
    /// Loop 3 fix round 2 (Wade, iOS): buttons were ~36-58 px on a
    /// phone (scale floor 0.6) and held state only registered on
    /// Moved/Stationary phases, so JUMP/DOWN/FLY appeared dead.
    /// Now: phone-sized targets (JUMP ~86 px+), held state tracked
    /// by touch id from Began until Ended regardless of phase,
    /// latched press counters (see TouchState), visible pressed
    /// state, FLY shows ON/OFF, JUMP reads UP while flying.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TouchControls : MonoBehaviour
    {
        public bool LayerEnabled { get; set; }
        // Harness diagnostics (regression 2026-12-14).
        public int JoyTouchId => _joyTouchId;
        public int LookTouchId => _lookTouchId;
        public bool LookDragging => _lookDragging;
        public System.Func<bool> IsFlying;
        public System.Func<bool> IsLampOn;
        public System.Func<float> MineProgressProvider;

        private bool _seenTouch;
        private float _lastJumpPressAt = -10f;

        /// <summary>Minecraft creative: double-tap jump toggles
        /// flight (alongside the FLY button).</summary>
        public const float DoubleTapWindow = 0.35f;
        public static bool IsDoubleTap(float lastPressAt, float now) =>
            now - lastPressAt <= DoubleTapWindow + 0.001f;
        private int _joyTouchId = -1;
        private Vector2 _joyOrigin;
        private Vector2 _joyPos;
        private int _lookTouchId = -1;
        private Vector2 _lookStart;
        private Vector2 _lookLast;
        private float _lookStartTime;
        private bool _lookDragging;
        private bool _lookMining;
        // touch id -> button name, from Began until Ended/Canceled.
        private readonly Dictionary<int, string> _buttonByTouch =
            new Dictionary<int, string>();
        private readonly HashSet<string> _pressedButtons =
            new HashSet<string>();
        private Texture2D _white;
        private float _simulatedAt = -100f;
        private int _w = 1280;
        private int _h = 720;

        /// <summary>Touch UI scale per form factor (fix round 4:
        /// match all platforms). Old formula: phone 0.9 but
        /// tablet/desktop 1.47-1.5 (FLY 106px, JUMP 141px).
        /// Now phone 1.0 (JUMP 96px, FLY/LAMP 72px), tablet 1.15,
        /// desktop 1.25.</summary>
        public static float ScaleFor(int w, int h) =>
            ShellUi.FormFactorFor(w, h) switch
            {
                ShellUi.FormFactor.Phone => 1.0f,
                ShellUi.FormFactor.Tablet => 1.15f,
                _ => 1.25f,
            };

        private float Scale => ScaleFor(_w, _h);

        /// <summary>Hold time before touch mining starts
        /// (Minecraft: cracking begins almost immediately on
        /// hold; 0.28s read as unresponsive). Tap-to-place window
        /// is the same threshold.</summary>
        public const float MineHoldThreshold = 0.12f;
        /// <summary>Release within this window (no drag) = tap
        /// place, Minecraft-style.</summary>
        public const float TapPlaceWindow = 0.28f;

        private bool LeftHanded =>
            InputPoller.Settings != null && InputPoller.Settings.leftHanded;

        private void Awake()
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            if (Application.isMobilePlatform)
            {
                _seenTouch = true;
                TouchState.SeenEver = true;
            }
        }

        /// <summary>Button rect in GUI space (top-left origin).</summary>
        public Rect ButtonRect(string name) => ButtonRect(name, _w, _h, LeftHanded);

        public static Rect ButtonRect(string name, int w, int h, bool left)
        {
            float s = ScaleFor(w, h);
            Rect FromSide(float offsetFromSide, float fromBottom, float size)
            {
                float x = left ? offsetFromSide
                               : w - offsetFromSide - size;
                return new Rect(x, h - fromBottom - size, size, size);
            }
            // Sit above the hotbar (two rows in portrait are taller).
            // Above hotbar AND name pill (portrait inspection:
            // DOWN sat behind the pill).
            float baseFromBottom =
                GrayboxHud.HotbarTopFromBottom(w, h) + 6f;
            switch (name)
            {
                case "jump":
                    return FromSide(20 * s, baseFromBottom, 96 * s);
                case "down":
                    return FromSide(132 * s, baseFromBottom, 80 * s);
                case "fly":
                    return FromSide(20 * s, baseFromBottom + 112 * s, 80 * s);
                case "lamp":
                    return FromSide(112 * s, baseFromBottom + 112 * s, 80 * s);
                case "pause":
                    return new Rect(left ? w - 80 * s : 16 * s,
                                    16 * s, 64 * s, 64 * s);
                default: return Rect.zero;
            }
        }

        /// <summary>Joystick claim zone: bottom corner only
        /// (Loop 4 fix, Wade: dig/place "confined to a small
        /// portion of the screen"). Minecraft Bedrock touch mode
        /// taps/holds ANYWHERE on the target block; the old zone
        /// claimed the whole left 42% of the screen for the
        /// joystick, so dig/place only worked on the right side.
        /// Now only the bottom-corner thumb area starts the
        /// joystick; every other touch (incl. upper-left) is
        /// look / tap-place / hold-mine at the finger.</summary>
        public static bool IsJoystickZone(Vector2 pos, int w, int h,
                                          bool left)
        {
            float hotbar = GrayboxHud.HotbarTopFromBottom(w, h) + 8f;
            if (pos.y < hotbar) return false;
            // Regression fix 2026-12-14 (Wade: can't move): the
            // 120px-tall zone was too small in portrait — a natural
            // thumb start above it became a look/mine touch and
            // movement never engaged. Zone reaches 55% of height
            // (still leaves upper screen for dig/place/look).
            float zoneTop = Mathf.Max(hotbar + 120f * ScaleFor(w, h),
                                      h * 0.55f);
            if (pos.y > zoneTop) return false;
            return left ? pos.x > w * 0.58f : pos.x < w * 0.42f;
        }

        private bool InMoveZone(Vector2 pos) =>
            IsJoystickZone(pos, _w, _h, LeftHanded);

        private void ResetTouchTracking()
        {
            _joyTouchId = -1;
            _lookTouchId = -1;
            _lookDragging = false;
            _lookMining = false;
            _buttonByTouch.Clear();
            _pressedButtons.Clear();
            TouchState.MoveAxes = Vector2.zero;
            TouchState.Sprint = false;
            TouchState.JumpHeld = false;
            TouchState.DownHeld = false;
            TouchState.Mining = false;
        }

        private void OnDisable() => ResetTouchTracking();

        private void OnDestroy()
        {
            if (_white != null) Destroy(_white);
        }

        private void Update()
        {
            // Harness simulation in progress: do not let the empty
            // device poll prune simulated held touches.
            if (Time.time - _simulatedAt < 3f) return;
            _w = Screen.width;
            _h = Screen.height;
            Touchscreen screen = Touchscreen.current;
            if (!LayerEnabled || screen == null)
            {
                ResetTouchTracking();
                TouchState.Active = false;
                return;
            }
            var samples = new List<TouchSample>();
            foreach (TouchControl touch in screen.touches)
            {
                var phase = touch.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None)
                    continue;
                samples.Add(new TouchSample(
                    touch.touchId.ReadValue(),
                    phase == UnityEngine.InputSystem.TouchPhase.Began
                        ? TouchSamplePhase.Began
                    : phase == UnityEngine.InputSystem.TouchPhase.Moved
                        ? TouchSamplePhase.Moved
                    : phase == UnityEngine.InputSystem.TouchPhase.Stationary
                        ? TouchSamplePhase.Stationary
                    : phase == UnityEngine.InputSystem.TouchPhase.Ended
                        ? TouchSamplePhase.Ended
                        : TouchSamplePhase.Canceled,
                    touch.position.ReadValue()));
            }
            ProcessTouches(samples);
        }

        /// <summary>Harness/test seam: drive the real touch logic
        /// with synthesized samples at a given screen size.</summary>
        public void SimulateTouches(IReadOnlyList<TouchSample> samples,
                                    int width, int height)
        {
            _w = width;
            _h = height;
            _simulatedAt = Time.time;
            LayerEnabled = true;
            ProcessTouches(samples);
        }

        private void ProcessTouches(IReadOnlyList<TouchSample> samples)
        {
            if (samples.Count > 0)
            {
                _seenTouch = true;
                TouchState.SeenEver = true;
            }
            TouchState.Active = _seenTouch;
            if (!_seenTouch) return;

            var presentIds = new HashSet<int>();
            foreach (TouchSample touch in samples)
            {
                presentIds.Add(touch.Id);
                Vector2 pos = touch.Pos; // bottom-left origin
                Vector2 guiPos = new Vector2(pos.x, _h - pos.y);

                switch (touch.Phase)
                {
                    case TouchSamplePhase.Began:
                    {
                        // Fix round 4 (Wade: LAMP/FLY flicker when
                        // pressed): some WebGL/iOS backends re-report
                        // Began for a held touch. Without this guard
                        // each re-report re-increments the press
                        // counter and the toggle flips every frame.
                        // A Began for an already-tracked id is a
                        // held touch, not a new press.
                        if (_buttonByTouch.ContainsKey(touch.Id) ||
                            touch.Id == _joyTouchId ||
                            touch.Id == _lookTouchId)
                            continue;
                        InputPoller.NoteTouch();
                        string button = ButtonAt(guiPos);
                        if (button != null)
                        {
                            _buttonByTouch[touch.Id] = button;
                            _pressedButtons.Add(button);
                            if (button == "jump")
                            {
                                if (IsDoubleTap(_lastJumpPressAt, Time.time))
                                {
                                    TouchState.FlyPressCount++;
                                    _lastJumpPressAt = -10f;
                                }
                                else _lastJumpPressAt = Time.time;
                            }
                            else if (button == "pause")
                                TouchState.PausePressCount++;
                            else if (button == "fly")
                                TouchState.FlyPressCount++;
                            else if (button == "lamp")
                                TouchState.LampPressCount++;
                            continue;
                        }
                        int slot = GrayboxHud.HotbarSlotAt(guiPos, _w, _h);
                        if (slot >= 0)
                        {
                            TouchState.HotbarTapped = slot;
                            TouchState.HotbarTapCount++;
                            _buttonByTouch[touch.Id] = "hotbar";
                            continue;
                        }
                        if (_joyTouchId < 0 && InMoveZone(pos))
                        {
                            _joyTouchId = touch.Id;
                            _joyOrigin = pos;
                            _joyPos = pos;
                        }
                        else if (_lookTouchId < 0)
                        {
                            _lookTouchId = touch.Id;
                            _lookStart = pos;
                            _lookLast = pos;
                            _lookStartTime = Time.time;
                            _lookDragging = false;
                            _lookMining = false;
                        }
                        break;
                    }
                    case TouchSamplePhase.Moved:
                    case TouchSamplePhase.Stationary:
                    {
                        if (touch.Id == _joyTouchId) _joyPos = pos;
                        else if (touch.Id == _lookTouchId)
                        {
                            // REGRESSION 2026-12-14 (Wade: can't
                            // pan): mining engaged at 0.12s before a
                            // slow/low-fps drag crossed the threshold,
                            // and _lookMining then blocked dragging
                            // forever. Dragging must cancel mining
                            // (Minecraft: drag = look, still hold =
                            // mine).
                            if (!_lookDragging &&
                                Vector2.Distance(pos, _lookStart) >
                                    14 * Scale)
                            {
                                _lookDragging = true;
                                _lookMining = false;
                            }
                            if (_lookDragging)
                                TouchState.LookDelta += pos - _lookLast;
                            _lookLast = pos;
                        }
                        break;
                    }
                    case TouchSamplePhase.Ended:
                    case TouchSamplePhase.Canceled:
                    {
                        if (touch.Id == _joyTouchId) _joyTouchId = -1;
                        else if (touch.Id == _lookTouchId)
                        {
                            float held = Time.time - _lookStartTime;
                            // Tap tolerance (Minecraft): a quick tap
                            // places even if it ran slightly past
                            // the mine-start threshold; cracking had
                            // barely begun, intent was a tap.
                            if (!_lookDragging &&
                                held < TapPlaceWindow &&
                                touch.Phase == TouchSamplePhase.Ended)
                            {
                                TouchState.PlaceTapCount++;
                                TouchState.PlaceScreenPos = pos;
                            }
                            _lookTouchId = -1;
                            _lookMining = false;
                        }
                        _buttonByTouch.Remove(touch.Id);
                        break;
                    }
                }
            }

            // Prune tracked ids whose touch vanished without an
            // Ended/Canceled phase (OS gesture, focus loss).
            if (_joyTouchId >= 0 && !presentIds.Contains(_joyTouchId))
                _joyTouchId = -1;
            if (_lookTouchId >= 0 && !presentIds.Contains(_lookTouchId))
            {
                _lookTouchId = -1;
                _lookMining = false;
                _lookDragging = false;
            }
            var vanished = new List<int>();
            foreach (int id in _buttonByTouch.Keys)
                if (!presentIds.Contains(id)) vanished.Add(id);
            foreach (int id in vanished) _buttonByTouch.Remove(id);

            // Held/pressed state from tracked button touches: true
            // from Began until Ended, whatever phase the backend
            // reports for a still finger (the old Moved/Stationary-
            // only check is why JUMP/DOWN read as dead on iOS).
            _pressedButtons.Clear();
            foreach (string button in _buttonByTouch.Values)
                _pressedButtons.Add(button);
            TouchState.JumpHeld = _pressedButtons.Contains("jump");
            TouchState.DownHeld = _pressedButtons.Contains("down");

            // Hold-to-mine: still press past the threshold.
            if (_lookTouchId >= 0 && !_lookDragging &&
                Time.time - _lookStartTime >= MineHoldThreshold)
                _lookMining = true;
            TouchState.Mining = _lookMining && _lookTouchId >= 0;
            if (TouchState.Mining) TouchState.MineScreenPos = _lookLast;
            // Highlight the block under the finger from touch-down
            // (Minecraft shows the targeted block immediately),
            // not only once mining starts.
            TouchState.Interacting = _lookTouchId >= 0 && !_lookDragging;
            if (TouchState.Interacting)
                TouchState.MineScreenPos = _lookLast;

            // Joystick axes.
            if (_joyTouchId >= 0)
            {
                float radius = 70 * Scale;
                Vector2 delta = _joyPos - _joyOrigin;
                Vector2 axes = delta / radius;
                if (axes.magnitude > 1f) axes.Normalize();
                TouchState.MoveAxes = axes;
                TouchState.Sprint = axes.y > 0.92f;
            }
            else
            {
                TouchState.MoveAxes = Vector2.zero;
                TouchState.Sprint = false;
            }
        }

        private string ButtonAt(Vector2 guiPos)
        {
            // Slightly expanded hit rects: fingers are not cursors.
            float pad = 10 * Scale;
            foreach (string name in new[]
                     { "pause", "fly", "lamp", "jump", "down" })
            {
                Rect r = ButtonRect(name);
                r.xMin -= pad; r.xMax += pad;
                r.yMin -= pad; r.yMax += pad;
                if (r.Contains(guiPos)) return name;
            }
            return null;
        }

        private void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white);
            GUI.color = old;
        }

        private void DrawButton(string name, string label, bool active = false)
        {
            Rect rect = ButtonRect(name);
            bool pressed = _pressedButtons.Contains(name);
            Color bg = pressed ? new Color(0.45f, 0.70f, 0.95f, 0.75f)
                     : active ? new Color(0.25f, 0.62f, 0.28f, 0.65f)
                     : new Color(0f, 0f, 0f, 0.42f);
            Fill(rect, bg);
            float b = 2.5f * Scale;
            Color border = pressed || active
                ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            Fill(new Rect(rect.x, rect.y, rect.width, b), border);
            Fill(new Rect(rect.x, rect.yMax - b, rect.width, b), border);
            Fill(new Rect(rect.x, rect.y, b, rect.height), border);
            Fill(new Rect(rect.xMax - b, rect.y, b, rect.height), border);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(20 * Scale),
                fontStyle = FontStyle.Bold,
            };
            style.normal.textColor = Color.white;
            GUI.Label(rect, label, style);
        }

        private void OnGUI()
        {
            if (!LayerEnabled || !_seenTouch) return;
            _w = Screen.width;
            _h = Screen.height;
            float s = Scale;
            bool flying = IsFlying != null && IsFlying();
            DrawButton("jump", flying ? "UP" : "JUMP");
            if (flying) DrawButton("down", "DOWN");
            DrawButton("fly", flying ? "FLY\nON" : "FLY", active: flying);
            // LAMP shows ON state like FLY (fix round 3: lamp read
            // as not working in daylight — no indicator, subtle
            // effect). Green + ON text makes the toggle obvious.
            bool lampOn = IsLampOn != null && IsLampOn();
            DrawButton("lamp", lampOn ? "LAMP\nON" : "LAMP",
                       active: lampOn);
            DrawButton("pause", "II");

            if (_joyTouchId >= 0)
            {
                float radius = 70 * s;
                var originGui = new Vector2(_joyOrigin.x, _h - _joyOrigin.y);
                Fill(new Rect(originGui.x - radius, originGui.y - radius,
                              radius * 2, radius * 2),
                     new Color(1f, 1f, 1f, 0.10f));
                var knobGui = new Vector2(_joyPos.x, _h - _joyPos.y);
                float kr = 30 * s;
                Fill(new Rect(knobGui.x - kr, knobGui.y - kr, kr * 2, kr * 2),
                     new Color(1f, 1f, 1f, 0.35f));
            }

            if (TouchState.Mining && MineProgressProvider != null)
            {
                float fraction = MineProgressProvider();
                var center = new Vector2(TouchState.MineScreenPos.x,
                    _h - TouchState.MineScreenPos.y);
                float r = 34 * s;
                const int segments = 40;
                for (int i = 0; i < segments; i++)
                {
                    float a = (i / (float)segments) * Mathf.PI * 2f -
                              Mathf.PI / 2f;
                    var p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    bool filled = i / (float)segments <= fraction;
                    Fill(new Rect(p.x - 4 * s, p.y - 4 * s, 8 * s, 8 * s),
                         filled ? Color.white
                                : new Color(1f, 1f, 1f, 0.3f));
                }
            }
        }
    }
}
