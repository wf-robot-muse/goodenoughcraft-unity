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
        public int JoyTouchId => _moveTouch?.Id ?? -1;
        public int LookTouchId => _lookTouch?.Id ?? -1;
        public bool LookDragging => _lookTouch != null;
        public bool MoveActive => _moveTouch != null;
        public Vector2 JoyOrigin => _moveTouch?.Start ?? Vector2.zero;
        public Vector2 JoyPos => _moveTouch?.Last ?? Vector2.zero;
        public int PendingPlaceCount => _pendingPlaces.Count;
        /// <summary>Harness: hold-to-dig engaged (drift-protected).</summary>
        public bool MineDriftProtected =>
            _mineTouch != null && _mineTouch.MiningEngaged;
        /// <summary>Injectable clock seam for unit tests.</summary>
        public System.Func<float> Clock = () => Time.time;
        private float Now => Clock();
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
        // Loop 4 round 2 (Wade 2026-12-14): no joystick dead
        // zone. Every non-button/hotbar touch starts Pending:
        // tap = place (buffered), hold still = dig, drag =
        // floating joystick on the move side / look on the look
        // side — the same disambiguation the right side already
        // had, applied everywhere incl. lower-left.
        private enum TrackMode { Pending, Move, Look }
        private sealed class Track
        {
            public int Id;
            public Vector2 Start;
            public Vector2 Last;
            public float StartTime;
            public TrackMode Mode = TrackMode.Pending;
            public bool Mining;
            /// <summary>Latched once hold-to-dig engages;
            /// raises the drag-cancel threshold to the drift
            /// tolerance until the touch ends or cancels.</summary>
            public bool MiningEngaged;
            /// <summary>Stillness anchor: mining only engages
            /// after the finger has stayed within
            /// MineStillRadiusPx of here for the hold
            /// threshold, so a slow pan start does not engage
            /// mining before it crosses
            /// the drag threshold.</summary>
            public Vector2 AnchorPos;
            public float AnchorTime;
        }
        private readonly Dictionary<int, Track> _tracks =
            new Dictionary<int, Track>();
        private Track _moveTouch;
        private Track _lookTouch;
        private Track _mineTouch;
        // Buffered place taps: (due time, screen pos).
        private readonly List<(float due, Vector2 pos)> _pendingPlaces =
            new List<(float, Vector2)>();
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
        /// <summary>Place buffer (Wade 2026-12-14: placing was
        /// too abrupt, buffer like digging but slightly
        /// shorter; 2026-12-15: a little longer, 0.08 -> 0.10,
        /// still shorter than the 0.12 dig hold): a tap's block
        /// sets this long after touch-down, not instantly on
        /// release.</summary>
        public const float PlaceBufferSeconds = 0.10f;
        /// <summary>Release within this window (no drag) = tap
        /// place, Minecraft-style.</summary>
        public const float TapPlaceWindow = 0.28f;
        /// <summary>Drag distance that classifies a pending
        /// touch as joystick-move / look.</summary>
        public const float DragThresholdPx = 14f;
        /// <summary>Mining drift tolerance (Wade 2026-12-17):
        /// once hold-to-dig has engaged, accidental finger
        /// drift up to this far is ignored — no pan, no move,
        /// mining continues on the locked touch. Only a
        /// deliberate drag beyond it cancels into look/move
        /// (and cancels the dig). Within the radius the dig
        /// stays locked on its one block (Option B).</summary>
        public const float MineDriftTolerancePx = 48f;
        /// <summary>Finger must stay within this radius for
        /// MineHoldThreshold before mining engages.</summary>
        public const float MineStillRadiusPx = 6f;
        /// <summary>Joystick full-deflection radius (rim=sprint
        /// forward).</summary>
        public const float JoystickRadiusPx = 70f;

        /// <summary>Move side of the screen (drag = floating
        /// joystick); the other side drags to look. Tap/hold
        /// interact works on BOTH sides — there is no dead
        /// zone. Left-handed mirrors.</summary>
        public static bool IsMoveSide(Vector2 pos, int w, bool left) =>
            left ? pos.x > w * 0.5f : pos.x < w * 0.5f;

        /// <summary>Joystick deadzone (fraction of radius):
        /// deflections inside it produce no movement, so a
        /// resting/drifting thumb does not creep (Wade
        /// 2026-12-17: movement still too sensitive).</summary>
        public const float JoystickDeadzone = 0.12f;
        /// <summary>Joystick response exponent after the
        /// deadzone (was 1.4 with no deadzone): half deflection
        /// now gives ~0.22 speed (was ~0.38), quarter ~0.03;
        /// rim stays full speed.</summary>
        public const float JoystickCurveExponent = 1.8f;

        /// <summary>Joystick axes from drag offset: clamped to
        /// unit circle, deadzone + softened low-end curve so
        /// small deflections give fine control; rim = full
        /// speed (sprint judged on raw deflection).</summary>
        public static Vector2 JoystickAxes(Vector2 delta, float scale)
        {
            Vector2 axes = delta / (JoystickRadiusPx * scale);
            float mag = axes.magnitude;
            if (mag > 1f) { axes.Normalize(); mag = 1f; }
            if (mag <= JoystickDeadzone) return Vector2.zero;
            float curved = Mathf.Pow(
                (mag - JoystickDeadzone) / (1f - JoystickDeadzone),
                JoystickCurveExponent);
            return axes * (curved / mag);
        }

        /// <summary>Sprint at forward rim, judged on RAW
        /// deflection so the softened curve does not move the
        /// sprint threshold.</summary>
        public static bool JoystickSprint(Vector2 delta, float scale) =>
            delta.y / (JoystickRadiusPx * scale) > 0.92f;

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
                case "sneak":
                    // Same thumb spot as DOWN; sneak doubles as
                    // fly-down, so one button serves both.
                    return FromSide(132 * s, baseFromBottom, 80 * s);
                case "pick":
                    // Top row beside pause/inventory: stacking
                    // above FLY/LAMP ran off a 390px-tall phone.
                    return new Rect(left ? w - 236 * s : 168 * s,
                                    16 * s, 64 * s, 64 * s);
                case "camera":
                    return new Rect(left ? w - 312 * s : 244 * s,
                                    16 * s, 64 * s, 64 * s);
                case "pause":
                    return new Rect(left ? w - 80 * s : 16 * s,
                                    16 * s, 64 * s, 64 * s);
                case "inventory":
                    // Beside pause, mirrored with it.
                    return new Rect(left ? w - 160 * s : 92 * s,
                                    16 * s, 64 * s, 64 * s);
                default: return Rect.zero;
            }
        }

        private void ResetTouchTracking()
        {
            _tracks.Clear();
            _moveTouch = null;
            _lookTouch = null;
            _mineTouch = null;
            _pendingPlaces.Clear();
            _buttonByTouch.Clear();
            _pressedButtons.Clear();
            TouchState.MoveAxes = Vector2.zero;
            TouchState.Sprint = false;
            TouchState.JumpHeld = false;
            TouchState.DownHeld = false;
            TouchState.SneakHeld = false;
            TouchState.Mining = false;
            TouchState.Interacting = false;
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
            float now = Now;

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
                        // Fix round 4 flicker guard: a Began for an
                        // already-tracked id is a held touch
                        // re-reported by the backend, not a press.
                        if (_buttonByTouch.ContainsKey(touch.Id) ||
                            _tracks.ContainsKey(touch.Id))
                        {
                            if (_tracks.TryGetValue(touch.Id,
                                    out Track held))
                                held.Last = pos;
                            continue;
                        }
                        InputPoller.NoteTouch();
                        string button = ButtonAt(guiPos);
                        if (button != null)
                        {
                            _buttonByTouch[touch.Id] = button;
                            _pressedButtons.Add(button);
                            if (button == "jump")
                            {
                                if (IsDoubleTap(_lastJumpPressAt, now))
                                {
                                    TouchState.FlyPressCount++;
                                    _lastJumpPressAt = -10f;
                                }
                                else _lastJumpPressAt = now;
                            }
                            else if (button == "pause")
                                TouchState.PausePressCount++;
                            else if (button == "fly")
                                TouchState.FlyPressCount++;
                            else if (button == "lamp")
                                TouchState.LampPressCount++;
                            else if (button == "inventory")
                                TouchState.InventoryPressCount++;
                            else if (button == "pick")
                                TouchState.PickPressCount++;
                            else if (button == "camera")
                                TouchState.CameraPressCount++;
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
                        // Pending: tap/hold/drag decided by what
                        // the finger does next, anywhere on
                        // screen (no joystick dead zone).
                        _tracks[touch.Id] = new Track
                        {
                            Id = touch.Id, Start = pos, Last = pos,
                            StartTime = now,
                            AnchorPos = pos, AnchorTime = now,
                        };
                        break;
                    }
                    case TouchSamplePhase.Moved:
                    case TouchSamplePhase.Stationary:
                    {
                        if (!_tracks.TryGetValue(touch.Id,
                                out Track track)) break;
                        Vector2 prev = track.Last;
                        track.Last = pos;
                        if (!track.MiningEngaged &&
                            Vector2.Distance(pos, track.AnchorPos) >
                                MineStillRadiusPx * Scale)
                        {
                            track.AnchorPos = pos;
                            track.AnchorTime = now;
                        }
                        if (track.Mode == TrackMode.Look)
                            TouchState.LookDelta += pos - prev;
                        else if (track.Mode == TrackMode.Pending &&
                                 Vector2.Distance(pos, track.Start) >
                                     (track.MiningEngaged
                                         ? MineDriftTolerancePx
                                         : DragThresholdPx) * Scale)
                        {
                            ClassifyDrag(track, pos);
                        }
                        break;
                    }
                    case TouchSamplePhase.Ended:
                    case TouchSamplePhase.Canceled:
                    {
                        if (_tracks.TryGetValue(touch.Id,
                                out Track track))
                        {
                            float held = now - track.StartTime;
                            // Tap = place, buffered: block sets
                            // PlaceBufferSeconds after touch-down
                            // (Wade: not abrupt; slightly shorter
                            // than the dig hold threshold). A tap
                            // released after the buffer elapsed
                            // places immediately.
                            if (track.Mode == TrackMode.Pending &&
                                held < TapPlaceWindow &&
                                touch.Phase == TouchSamplePhase.Ended)
                            {
                                _pendingPlaces.Add((
                                    track.StartTime +
                                        PlaceBufferSeconds, pos));
                            }
                            ReleaseTrack(track);
                        }
                        _buttonByTouch.Remove(touch.Id);
                        break;
                    }
                }
            }

            // Prune tracked ids whose touch vanished without an
            // Ended/Canceled phase (OS gesture, focus loss).
            // Only prune when samples were actually polled this
            // frame (empty list = buffered-place tick).
            if (samples.Count > 0)
            {
                var vanishedTracks = new List<Track>();
                foreach (Track track in _tracks.Values)
                    if (!presentIds.Contains(track.Id))
                        vanishedTracks.Add(track);
                foreach (Track track in vanishedTracks)
                    ReleaseTrack(track);
                var vanished = new List<int>();
                foreach (int id in _buttonByTouch.Keys)
                    if (!presentIds.Contains(id)) vanished.Add(id);
                foreach (int id in vanished)
                    _buttonByTouch.Remove(id);
            }

            // Held/pressed state from tracked button touches.
            _pressedButtons.Clear();
            foreach (string button in _buttonByTouch.Values)
                _pressedButtons.Add(button);
            TouchState.JumpHeld = _pressedButtons.Contains("jump");
            TouchState.SneakHeld = _pressedButtons.Contains("sneak");
            TouchState.DownHeld = _pressedButtons.Contains("down") ||
                                  TouchState.SneakHeld;

            // Hold-to-mine: a still pending touch past the
            // threshold digs under the finger (anywhere,
            // including lower-left and as a second finger while
            // moving). Once engaged, drift up to
            // MineDriftTolerancePx is ignored (Wade 2026-12-17);
            // only a deliberate larger drag cancels mining and
            // classifies as move/look.
            _mineTouch = null;
            Track interactTouch = null;
            foreach (Track track in _tracks.Values)
            {
                if (track.Mode != TrackMode.Pending) continue;
                track.Mining = track.MiningEngaged ||
                    (now - track.StartTime >= MineHoldThreshold &&
                     now - track.AnchorTime >= MineHoldThreshold);
                if (track.Mining)
                {
                    track.MiningEngaged = true;
                    _mineTouch = track;
                }
                interactTouch = track;
            }
            TouchState.Mining = _mineTouch != null;
            // Highlight block under finger from touch-down.
            Track shown = _mineTouch ?? interactTouch;
            TouchState.Interacting = shown != null;
            if (shown != null)
                TouchState.MineScreenPos = shown.Last;

            // Buffered places due now.
            for (int i = _pendingPlaces.Count - 1; i >= 0; i--)
            {
                if (now < _pendingPlaces[i].due) continue;
                TouchState.PlaceScreenPos = _pendingPlaces[i].pos;
                TouchState.PlaceTapCount++;
                _pendingPlaces.RemoveAt(i);
            }

            // Floating joystick axes from drag offset.
            if (_moveTouch != null)
            {
                Vector2 delta = _moveTouch.Last - _moveTouch.Start;
                TouchState.MoveAxes = JoystickAxes(delta, Scale);
                TouchState.Sprint = JoystickSprint(delta, Scale);
            }
            else
            {
                TouchState.MoveAxes = Vector2.zero;
                TouchState.Sprint = false;
            }
        }

        private void ClassifyDrag(Track track, Vector2 pos)
        {
            track.Mining = false;
            track.MiningEngaged = false;
            bool moveSide = IsMoveSide(track.Start, _w, LeftHanded);
            // Preferred role by side; if taken (second finger
            // while moving/looking), fall back to the other role
            // so the finger still does something intuitive.
            if (moveSide && _moveTouch == null)
            {
                track.Mode = TrackMode.Move;
                _moveTouch = track;
            }
            else if (!moveSide && _lookTouch == null)
            {
                track.Mode = TrackMode.Look;
                _lookTouch = track;
            }
            else if (_lookTouch == null)
            {
                track.Mode = TrackMode.Look;
                _lookTouch = track;
            }
            else if (_moveTouch == null)
            {
                track.Mode = TrackMode.Move;
                _moveTouch = track;
            }
            // else: both roles taken; stay Pending so tap/hold
            // interact still works for this finger.
        }

        private void ReleaseTrack(Track track)
        {
            if (_moveTouch == track) _moveTouch = null;
            if (_lookTouch == track) _lookTouch = null;
            if (_mineTouch == track) _mineTouch = null;
            _tracks.Remove(track.Id);
        }

        private string ButtonAt(Vector2 guiPos)
        {
            // Slightly expanded hit rects: fingers are not cursors.
            float pad = 10 * Scale;
            foreach (string name in new[]
                     { "pause", "inventory", "pick", "camera",
                       "fly", "lamp", "jump", "sneak", "down" })
            {
                Rect r = ButtonRect(name);
                r.xMin -= pad; r.xMax += pad;
                r.yMin -= pad; r.yMax += pad;
                if (r.Contains(guiPos)) return name;
            }
            return null;
        }

        private void FillCircle(Vector2 center, float radius,
                                Color color)
        {
            const int rows = 9;
            for (int i = 0; i < rows; i++)
            {
                float t = (i + 0.5f) / rows * 2f - 1f;
                float half = radius * Mathf.Sqrt(
                    Mathf.Max(0f, 1f - t * t));
                float rowH = radius * 2f / rows;
                Fill(new Rect(center.x - half,
                              center.y + t * radius - rowH * 0.5f,
                              half * 2f, rowH + 1f), color);
            }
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
                fontSize = Mathf.RoundToInt(
                    (label.Length > 4 ? 16 : 20) * Scale),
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
            DrawButton("sneak", flying ? "DOWN" : "SNEAK",
                       active: TouchState.SneakHeld);
            DrawButton("pick", "PICK");
            DrawButton("camera", "CAM");
            DrawButton("inventory", "BAG");
            DrawButton("fly", flying ? "FLY\nON" : "FLY", active: flying);
            // LAMP shows ON state like FLY (fix round 3: lamp read
            // as not working in daylight — no indicator, subtle
            // effect). Green + ON text makes the toggle obvious.
            bool lampOn = IsLampOn != null && IsLampOn();
            DrawButton("lamp", lampOn ? "LAMP\nON" : "LAMP",
                       active: lampOn);
            DrawButton("pause", "II");

            // Floating joystick visual: base where the thumb
            // landed, knob follows (clamped to rim). Shown from
            // touch-down on the move side so the control reads
            // as a joystick before the drag classifies.
            Track joyShown = _moveTouch;
            if (joyShown == null)
                foreach (Track track in _tracks.Values)
                    if (track.Mode == TrackMode.Pending &&
                        IsMoveSide(track.Start, _w, LeftHanded))
                        joyShown = track;
            if (joyShown != null)
            {
                float radius = JoystickRadiusPx * s;
                var originGui = new Vector2(joyShown.Start.x,
                                            _h - joyShown.Start.y);
                FillCircle(originGui, radius,
                           new Color(1f, 1f, 1f, 0.12f));
                Vector2 knob = joyShown.Last;
                Vector2 offset = knob - joyShown.Start;
                if (offset.magnitude > radius)
                    knob = joyShown.Start +
                           offset.normalized * radius;
                var knobGui = new Vector2(knob.x, _h - knob.y);
                float kr = 30 * s;
                FillCircle(knobGui, kr,
                           new Color(1f, 1f, 1f, 0.38f));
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
