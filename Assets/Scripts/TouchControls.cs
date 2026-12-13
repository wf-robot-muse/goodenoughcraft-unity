using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Minecraft Bedrock-style touch layer (Godot v0.2.3 parity):
    /// dynamic left-thumb joystick (rim = sprint), drag to look,
    /// tap to place at the tap point, hold to mine under the finger
    /// with a progress ring, JUMP/FLY/LAMP/DOWN/pause buttons,
    /// tappable hotbar. Left-handed setting mirrors the layout.
    /// Appears automatically on mobile / first touch.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        public bool LayerEnabled { get; set; }
        public System.Func<bool> IsFlying;

        private bool _seenTouch;
        private int _joyTouchId = -1;
        private Vector2 _joyOrigin;
        private Vector2 _joyPos;
        private int _lookTouchId = -1;
        private Vector2 _lookStart;
        private Vector2 _lookLast;
        private float _lookStartTime;
        private bool _lookDragging;
        private bool _lookMining;
        private readonly System.Collections.Generic.HashSet<int> _buttonTouches =
            new System.Collections.Generic.HashSet<int>();
        private Texture2D _white;

        private float Scale =>
            Mathf.Clamp(Mathf.Min(Screen.height / 720f, Screen.width / 900f),
                        0.6f, 2.2f);

        private bool LeftHanded =>
            InputPoller.Settings != null && InputPoller.Settings.leftHanded;

        private void Awake()
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            if (Application.isMobilePlatform) _seenTouch = true;
        }

        private Rect ButtonRect(string name)
        {
            float s = Scale;
            bool left = LeftHanded;
            // Buttons sit opposite the joystick side.
            float sideX = left ? 24 * s : Screen.width - 24 * s;
            Rect FromSide(float offsetFromSide, float fromBottom, float size)
            {
                float x = left ? offsetFromSide
                               : Screen.width - offsetFromSide - size;
                return new Rect(x, Screen.height - fromBottom - size, size, size);
            }
            switch (name)
            {
                case "jump": return FromSide(24 * s, 170 * s, 96 * s);
                case "down": return FromSide(150 * s, 170 * s, 72 * s);
                case "fly": return FromSide(28 * s, 330 * s, 60 * s);
                case "lamp": return FromSide(104 * s, 330 * s, 60 * s);
                case "pause":
                    return new Rect(left ? Screen.width - 76 * s : 16 * s,
                                    16 * s, 60 * s, 60 * s);
                default: return Rect.zero;
            }
        }

        private bool InMoveZone(Vector2 pos)
        {
            // Joystick half, above the hotbar strip. pos is
            // bottom-left origin, so the hotbar is at LOW y.
            bool left = LeftHanded;
            if (pos.y < 100 * Scale) return false;
            return left ? pos.x > Screen.width * 0.58f
                        : pos.x < Screen.width * 0.42f;
        }

        /// <summary>
        /// Drop all tracked touches and held state (pause, disable,
        /// session end). A finger lifted while the layer was disabled
        /// never delivers Ended, so without this the player could
        /// keep moving/mining with no finger down after resume.
        /// _seenTouch is kept: the layer stays available.
        /// </summary>
        private void ResetTouchTracking()
        {
            _joyTouchId = -1;
            _lookTouchId = -1;
            _lookDragging = false;
            _lookMining = false;
            _buttonTouches.Clear();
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
            TouchState.ClearFrame();
            Touchscreen screen = Touchscreen.current;
            if (!LayerEnabled || screen == null)
            {
                ResetTouchTracking();
                TouchState.Active = false;
                return;
            }
            if (screen.touches.Count > 0 &&
                screen.touches[0].phase.ReadValue() !=
                    UnityEngine.InputSystem.TouchPhase.None)
                _seenTouch = true;
            TouchState.Active = _seenTouch;
            if (!_seenTouch) return;

            bool jumpHeld = false, downHeld = false;
            var presentIds = new System.Collections.Generic.HashSet<int>();
            foreach (TouchControl touch in screen.touches)
            {
                var phase = touch.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;
                int id = touch.touchId.ReadValue();
                presentIds.Add(id);
                Vector2 pos = touch.position.ReadValue(); // bottom-left origin
                Vector2 guiPos = new Vector2(pos.x, Screen.height - pos.y);

                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    InputPoller.NoteTouch();
                    if (HandleButtonPress(guiPos))
                    {
                        _buttonTouches.Add(id);
                        continue;
                    }
                    int slot = GrayboxHud.HotbarSlotAt(guiPos);
                    if (slot >= 0)
                    {
                        TouchState.HotbarTapped = slot;
                        _buttonTouches.Add(id);
                        continue;
                    }
                    if (_joyTouchId < 0 && InMoveZone(pos))
                    {
                        _joyTouchId = id;
                        _joyOrigin = pos;
                        _joyPos = pos;
                    }
                    else if (_lookTouchId < 0)
                    {
                        _lookTouchId = id;
                        _lookStart = pos;
                        _lookLast = pos;
                        _lookStartTime = Time.time;
                        _lookDragging = false;
                        _lookMining = false;
                    }
                }
                else if (phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                         phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    if (id == _joyTouchId) _joyPos = pos;
                    else if (id == _lookTouchId)
                    {
                        if (!_lookMining && !_lookDragging &&
                            Vector2.Distance(pos, _lookStart) > 18 * Scale)
                            _lookDragging = true;
                        if (_lookDragging)
                            TouchState.LookDelta += pos - _lookLast;
                        _lookLast = pos;
                    }
                    if (_buttonTouches.Contains(id))
                    {
                        if (ButtonRect("jump").Contains(guiPos)) jumpHeld = true;
                        if (ButtonRect("down").Contains(guiPos)) downHeld = true;
                    }
                }
                else if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                         phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    if (id == _joyTouchId) _joyTouchId = -1;
                    else if (id == _lookTouchId)
                    {
                        float held = Time.time - _lookStartTime;
                        if (!_lookDragging && !_lookMining && held < 0.28f &&
                            phase == UnityEngine.InputSystem.TouchPhase.Ended)
                        {
                            TouchState.PlaceTapped = true;
                            TouchState.PlaceScreenPos = pos;
                        }
                        _lookTouchId = -1;
                        _lookMining = false;
                    }
                    _buttonTouches.Remove(id);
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
            _buttonTouches.RemoveWhere(id => !presentIds.Contains(id));

            // Hold-to-mine: still press past the threshold.
            if (_lookTouchId >= 0 && !_lookDragging &&
                Time.time - _lookStartTime >= 0.28f)
                _lookMining = true;
            TouchState.Mining = _lookMining && _lookTouchId >= 0;
            if (TouchState.Mining) TouchState.MineScreenPos = _lookLast;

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
            TouchState.JumpHeld = jumpHeld;
            TouchState.DownHeld = downHeld;
        }

        private bool HandleButtonPress(Vector2 guiPos)
        {
            if (ButtonRect("pause").Contains(guiPos))
            {
                TouchState.PausePressed = true;
                return true;
            }
            if (ButtonRect("fly").Contains(guiPos))
            {
                TouchState.FlyPressed = true;
                return true;
            }
            if (ButtonRect("lamp").Contains(guiPos))
            {
                TouchState.LampPressed = true;
                return true;
            }
            return ButtonRect("jump").Contains(guiPos) ||
                   ButtonRect("down").Contains(guiPos);
        }

        private void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white);
            GUI.color = old;
        }

        private void DrawButton(string name, string label)
        {
            Rect rect = ButtonRect(name);
            Fill(rect, new Color(0f, 0f, 0f, 0.38f));
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(15 * Scale),
                fontStyle = FontStyle.Bold,
            };
            style.normal.textColor = Color.white;
            GUI.Label(rect, label, style);
        }

        private void OnGUI()
        {
            if (!LayerEnabled || !_seenTouch) return;
            float s = Scale;
            DrawButton("jump", "JUMP");
            if (IsFlying != null && IsFlying()) DrawButton("down", "DOWN");
            DrawButton("fly", "FLY");
            DrawButton("lamp", "LAMP");
            DrawButton("pause", "II");

            if (_joyTouchId >= 0)
            {
                float radius = 70 * s;
                var originGui = new Vector2(_joyOrigin.x,
                                            Screen.height - _joyOrigin.y);
                Fill(new Rect(originGui.x - radius, originGui.y - radius,
                              radius * 2, radius * 2),
                     new Color(1f, 1f, 1f, 0.10f));
                Vector2 knob = _joyPos;
                var knobGui = new Vector2(knob.x, Screen.height - knob.y);
                float kr = 30 * s;
                Fill(new Rect(knobGui.x - kr, knobGui.y - kr, kr * 2, kr * 2),
                     new Color(1f, 1f, 1f, 0.35f));
            }

            // Mine progress ring at the finger (arc approximated by
            // segments; fraction filled clockwise from top).
            if (TouchState.Mining && MineProgressProvider != null)
            {
                float fraction = MineProgressProvider();
                var center = new Vector2(TouchState.MineScreenPos.x,
                    Screen.height - TouchState.MineScreenPos.y);
                float r = 34 * s;
                const int segments = 40;
                for (int i = 0; i < segments; i++)
                {
                    float a = (i / (float)segments) * Mathf.PI * 2f - Mathf.PI / 2f;
                    var p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    bool filled = i / (float)segments <= fraction;
                    Fill(new Rect(p.x - 4 * s, p.y - 4 * s, 8 * s, 8 * s),
                         filled ? Color.white : new Color(1f, 1f, 1f, 0.3f));
                }
            }
        }

        public System.Func<float> MineProgressProvider;
    }
}
