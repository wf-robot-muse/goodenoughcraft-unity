using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodEnoughCraft
{
    /// <summary>
    /// First-person controller with MINECRAFT benchmark constants
    /// (Wade 2026-12-16: "The benchmark is Minecraft itself"):
    /// walk 4.317, sprint 5.612, fly 10.79 (sprint-fly 2x),
    /// jump height 1.2522 blocks, swim ~2.2 surface. Input
    /// comes through the
    /// remappable Bindings table (keyboard/mouse/gamepad) plus the
    /// touch layer state. Pointer lock on click for mouse play;
    /// gamepad/touch play never requires pointer lock.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public const float WalkSpeed = 4.317f; // Minecraft walk
        public const float SprintSpeed = 5.612f; // Minecraft sprint
        public const float FlySpeed = 10.79f; // Minecraft creative fly
        public const float JumpVelocity = 8.37f; // v^2/2g = 1.25 blocks at g=28 (Minecraft 1.2522)
        public const float Gravity = 28.0f;
        public const float MaxFallSpeed = 45.0f;
        public const float Reach = 8.0f; // Bedrock touch creative is 11.5; kept, flagged to Wade
        public const float EyeHeight = 1.62f;
        public const float MaxFlyHeight =
            TerrainGenerator.WorldHeight + 32f;
        public const float TouchSensitivity = GameSettings.DefaultTouchSensitivity; // 0.06 deg/px default (was 0.14, then 0.09; Wade 2026-12-17 still too sensitive, now slider-adjustable)

        public Camera Eye { get; private set; }
        public bool Flying { get; private set; }
        public bool FlashlightOn { get; private set; }
        public bool PointerLocked => Cursor.lockState == CursorLockMode.Locked;
        public bool SuppressMineUntilRelease { get; private set; }
        /// <summary>False while menus are open; GameApp owns this.</summary>
        public bool ControlEnabled { get; set; }
        public float Yaw => _yaw;
        public float TargetYaw => _targetYaw;
        public float TargetPitch => _targetPitch;
        public float Pitch => _pitch;
        public bool InWaterNow => InWater();
        public float HorizontalSpeed =>
            new Vector2(_velocity.x, _velocity.z).magnitude;
        public bool Grounded =>
            _controller != null && _controller.isGrounded;
        // Loop 5 juice/audio hooks.
        public System.Action<float> OnLanded; // fall speed m/s
        public System.Action OnSplash;
        // No footstep hook: Wade (2026-12-15) does not like the
        // walking footsteps sound; jump/landing sounds stay.
        private bool _wasGrounded = true;
        private bool _wasInWater;
        private float _landDip;

        private CharacterController _controller;
        private VoxelWorld _world;
        private Light _flashlight;
        private float _yaw;
        private float _pitch;
        private float _targetYaw;
        private float _targetPitch;
        private float _verticalVelocity;
        private Vector3 _velocity;      // smoothed horizontal/fly velocity
        private float _jumpBufferUntil;
        private float _lastJumpPressAt = -10f;
        private float _coyoteUntil;
        private Vector3 _spawn;
        private int _flyPressSeen;
        private int _lampPressSeen;

        public void Init(VoxelWorld world, Vector3 spawn)
        {
            _world = world;
            _spawn = spawn;
            transform.position = spawn;

            _controller = gameObject.AddComponent<CharacterController>();
            _controller.radius = 0.35f;
            _controller.height = 1.8f;
            _controller.center = new Vector3(0f, 0.9f, 0f);
            _controller.stepOffset = 1.05f; // one-block auto-step
            _controller.slopeLimit = 50f;
            _controller.skinWidth = 0.05f;

            var eyeGo = new GameObject("Eye");
            eyeGo.transform.SetParent(transform, false);
            eyeGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            Eye = eyeGo.AddComponent<Camera>();
            Eye.fieldOfView = 75f;
            Eye.nearClipPlane = 0.08f;
            Eye.farClipPlane = 260f;
            RenderQuality.ConfigureCamera(Eye);
            eyeGo.AddComponent<AudioListener>();

            var lampGo = new GameObject("Flashlight");
            lampGo.transform.SetParent(eyeGo.transform, false);
            _flashlight = lampGo.AddComponent<Light>();
            _flashlight.type = LightType.Spot;
            _flashlight.spotAngle = 55f;
            _flashlight.range = 30f;
            _flashlight.intensity = 60f;
            _flashlight.color = new Color(1f, 0.95f, 0.85f);
            // Shadow-casting spotlight (Wade decision (f)
            // 2026-12-17): tier-gated in RenderQuality (high/
            // balanced on, low off) for phone heat. The voxel
            // shader multiplies its cone globals by this light's
            // URP shadow attenuation, so walls block the beam.
            _flashlight.shadows = LightShadows.Soft;
            _flashlight.shadowBias = 0.05f;
            _flashlight.shadowNormalBias = 0.4f;
            _flashlight.shadowNearPlane = 0.1f;
            _flashlight.shadowStrength = 1f;
            _flashlight.enabled = false;
        }

        public void SetFlashlight(bool on)
        {
            FlashlightOn = on;
            if (_flashlight != null) _flashlight.enabled = on;
            UpdateFlashlightGlobals();
        }

        /// <summary>
        /// The graybox shader is unlit by scene lights, so the
        /// flashlight reaches the world through shader globals
        /// (position/direction/cone), updated every frame while on.
        /// </summary>
        private void UpdateFlashlightGlobals()
        {
            if (Eye == null) return;
            if (_flashlight != null)
                _flashlight.shadows =
                    RenderQuality.FlashlightShadowsEnabled
                        ? LightShadows.Soft : LightShadows.None;
            Vector3 pos = Eye.transform.position;
            Vector3 dir = Eye.transform.forward;
            Shader.SetGlobalVector("_GecFlashPos",
                new Vector4(pos.x, pos.y, pos.z, 30f));
            // cos(55°/2 outer) ≈ 0.887; widen slightly for falloff.
            Shader.SetGlobalVector("_GecFlashDir",
                new Vector4(dir.x, dir.y, dir.z, 0.82f));
            Shader.SetGlobalColor("_GecFlashColor",
                new Color(1f, 0.95f, 0.85f, FlashlightOn ? 2.2f : 0f));
        }

        public static void ClearFlashlightGlobals() =>
            Shader.SetGlobalColor("_GecFlashColor",
                new Color(1f, 0.95f, 0.85f, 0f));

        private void OnDestroy() => ClearFlashlightGlobals();

        public void SetFlying(bool flying)
        {
            Flying = flying;
            _verticalVelocity = 0f;
            if (!flying) _velocity.y = 0f;
        }

        /// <summary>Fly wish direction (fix round 3, Wade: the
        /// right-hand look control points the flying direction).
        /// Forward follows camera pitch (Minecraft creative style:
        /// look down + forward = descend, look up + forward =
        /// climb); strafe stays horizontal. UP/DOWN buttons are
        /// vertical trim on top of this.</summary>
        public static Vector3 FlyWish(Vector2 move, float yawDeg,
                                      float pitchDeg)
        {
            Quaternion look = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            Vector3 forward = look * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, yawDeg, 0f) *
                            Vector3.right;
            Vector3 wish = right * move.x + forward * move.y;
            return wish.magnitude > 1f ? wish.normalized : wish;
        }

        /// <summary>Frame-rate independent exponential damping.</summary>
        private static Vector3 Damp(Vector3 current, Vector3 target,
                                    float lambda, float dt) =>
            Vector3.Lerp(current, target, 1f - Mathf.Exp(-lambda * dt));

        /// <summary>Camera look smoothing step (Loop 4 fix:
        /// smoother movement). REGRESSION 2026-12-14: this blend
        /// was mistakenly placed in RestoreState, so _yaw/_pitch
        /// never followed the look target and pan was dead.
        /// It must run every frame in Update after input
        /// accumulates into the targets.</summary>
        public static void SmoothLook(float yaw, float pitch,
                                      float targetYaw, float targetPitch,
                                      float dt,
                                      out float newYaw, out float newPitch)
        {
            float blend = 1f - Mathf.Exp(-28f * Mathf.Max(dt, 0f));
            newYaw = Mathf.LerpAngle(yaw, targetYaw, blend);
            newPitch = Mathf.Lerp(pitch, targetPitch, blend);
        }

        /// <summary>Restore saved transform/state (slot load).</summary>
        public void RestoreState(Vector3 position, float yaw, float pitch,
                                 bool flying, bool flashlight)
        {
            if (_controller != null) _controller.enabled = false;
            // World border clamp on respawn/teleport/save-load.
            transform.position = WorldBorder.ClampPosition(position);
            _yaw = _targetYaw = yaw;
            _pitch = _targetPitch = Mathf.Clamp(pitch, -89f, 89f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (Eye != null)
                Eye.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            if (_controller != null) _controller.enabled = true;
            _velocity = Vector3.zero;
            _verticalVelocity = 0f;
            SetFlying(flying);
            SetFlashlight(flashlight);
        }

        public void Respawn() =>
            RestoreState(_spawn, _yaw, 0f, Flying, FlashlightOn);

        private void Update()
        {
            if (!ControlEnabled) return;
            Mouse mouse = Mouse.current;
            bool touchActive = TouchState.TouchDefaultForAutoJump;

            if (mouse != null && !mouse.leftButton.isPressed)
                SuppressMineUntilRelease = false;
            // Any real mouse use marks the mouse as current device,
            // so switching back from gamepad/touch always works.
            if (mouse != null &&
                (mouse.leftButton.wasPressedThisFrame ||
                 mouse.rightButton.wasPressedThisFrame ||
                 (PointerLocked &&
                  mouse.delta.ReadValue().sqrMagnitude > 0.01f)))
                InputPoller.NoteKeyboardMouse();
            // Click-to-lock: a click is mouse intent, whatever device
            // was used before — except a click synthesized by a touch
            // that just began (mobile browsers emulate mouse events).
            bool recentTouch = Time.time - InputPoller.LastTouchTime < 0.5f;
            if (!recentTouch && !PointerLocked && mouse != null &&
                mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                SuppressMineUntilRelease = true; // locking click never mines
                return;
            }

            GameSettings settings = InputPoller.Settings;

            bool flyPressed = InputPoller.Pressed("fly_toggle");
            // Minecraft creative: double-tap jump toggles flight.
            if (InputPoller.Pressed("jump"))
            {
                if (TouchControls.IsDoubleTap(_lastJumpPressAt, Time.time))
                {
                    flyPressed = true;
                    _lastJumpPressAt = -10f;
                }
                else _lastJumpPressAt = Time.time;
            }
            if (TouchState.FlyPressCount != _flyPressSeen)
            {
                _flyPressSeen = TouchState.FlyPressCount;
                flyPressed = true;
            }
            if (flyPressed) SetFlying(!Flying);
            bool lampPressed = InputPoller.Pressed("flashlight");
            if (TouchState.LampPressCount != _lampPressSeen)
            {
                _lampPressSeen = TouchState.LampPressCount;
                lampPressed = true;
            }
            if (lampPressed) SetFlashlight(!FlashlightOn);
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                Respawn();

            // Look: mouse (pointer-locked), right stick, touch drag.
            if (PointerLocked && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float sens = settings != null ? settings.mouseSensitivity : GameSettings.DefaultMouseSensitivity;
                _targetYaw += delta.x * sens;
                _targetPitch = Mathf.Clamp(
                    _targetPitch - delta.y * sens, -89f, 89f);
            }
            Vector2 padLook = InputPoller.PadLookDegrees(Time.deltaTime);
            _targetYaw += padLook.x;
            _targetPitch = Mathf.Clamp(_targetPitch - padLook.y, -89f, 89f);
            if (TouchState.LookDelta != Vector2.zero)
            {
                float touchSens = settings != null
                    ? settings.touchSensitivity : TouchSensitivity;
                _targetYaw += TouchState.LookDelta.x * touchSens;
                _targetPitch = Mathf.Clamp(
                    _targetPitch - TouchState.LookDelta.y * touchSens,
                    -89f, 89f);
                TouchState.LookDelta = Vector2.zero; // consumed
            }
            SmoothLook(_yaw, _pitch, _targetYaw, _targetPitch,
                       Time.deltaTime, out _yaw, out _pitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Eye.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            // Never fall through ungenerated chunks.
            if (!_world.IsLoadedAt(transform.position)) return;

            Vector2 moveInput = InputPoller.MoveAxes();
            if (TouchState.MoveAxes != Vector2.zero)
                moveInput = TouchState.MoveAxes;
            if (moveInput.magnitude > 1f) moveInput.Normalize();
            Vector3 wish = transform.right * moveInput.x +
                           transform.forward * moveInput.y;
            if (Flying)
                wish = FlyWish(moveInput, _yaw, _pitch);
            bool sprint = InputPoller.Held("sprint") || TouchState.Sprint;
            bool jump = InputPoller.Held("jump") || TouchState.JumpHeld;
            bool flyUp = InputPoller.Held("fly_up") || TouchState.JumpHeld;
            bool flyDown = InputPoller.Held("fly_down") || TouchState.DownHeld;
            bool autoJump = settings != null &&
                            settings.AutoJumpEffective(touchActive);
            // Auto-jump setting genuinely controls one-block step-up
            // (Godot parity; desktop default off, touch on — Wade
            // confirmed keep at the Loop 3 gate). While flying the
            // step offset is zero so flight never snaps up ledges.
            _controller.stepOffset = Flying ? 0f : autoJump ? 1.02f : 0.3f;

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (InputPoller.Pressed("jump") || TouchState.JumpHeld)
                _jumpBufferUntil = Time.time + 0.15f;
            if (_controller.isGrounded)
                _coyoteUntil = Time.time + 0.12f;

            Vector3 velocity;
            if (Flying)
            {
                // Smooth flight: accelerate/damp toward the target
                // velocity instead of instant start/stop
                // (Loop 3 gate: "flying physics is poor").
                float flySpeed = sprint ? FlySpeed * 2f : FlySpeed; // Minecraft sprint-fly = 2x
                float vertical = (flyUp ? 1f : 0f) - (flyDown ? 1f : 0f);
                Vector3 target = wish * flySpeed +
                                 Vector3.up * (vertical * flySpeed * 0.75f);
                _velocity = Damp(_velocity, target, 5.5f, dt);
                velocity = _velocity;
                _verticalVelocity = 0f;
            }
            else
            {
                bool inWater = InWater();
                float speed = sprint ? SprintSpeed : WalkSpeed;
                if (inWater) speed *= 0.51f; // Minecraft surface swim ~2.2 (4.317*0.51)
                // Grounded: snappy but not instant. Air: limited
                // authority so jumps keep their arc.
                float lambda = _controller.isGrounded ? 16f
                             : inWater ? 6f : 3.5f;
                Vector3 horizontal = Damp(
                    new Vector3(_velocity.x, 0f, _velocity.z),
                    wish * speed, lambda, dt);
                _velocity.x = horizontal.x;
                _velocity.z = horizontal.z;

                if (_controller.isGrounded && _verticalVelocity < 0f)
                    _verticalVelocity = -2f;
                if (inWater)
                {
                    float targetY = jump ? 4.5f : -2.5f;
                    _verticalVelocity = Mathf.Lerp(_verticalVelocity,
                        targetY, 1f - Mathf.Exp(-6f * dt));
                }
                else
                {
                    bool bufferedJump = Time.time <= _jumpBufferUntil &&
                                        Time.time <= _coyoteUntil;
                    bool autoHop = autoJump && _controller.isGrounded &&
                                   moveInput.sqrMagnitude > 0.01f &&
                                   BlockedAhead(wish);
                    if (bufferedJump || autoHop)
                    {
                        _verticalVelocity = JumpVelocity;
                        _jumpBufferUntil = 0f;
                        _coyoteUntil = 0f;
                    }
                    else
                        _verticalVelocity = Mathf.Max(
                            _verticalVelocity - Gravity * dt,
                            -MaxFallSpeed);
                }
                velocity = new Vector3(_velocity.x, _verticalVelocity,
                                       _velocity.z);
            }

            // Substep so a frame hitch cannot tunnel through blocks.
            int steps = Mathf.Max(1, Mathf.CeilToInt(velocity.magnitude * dt / 0.4f));
            for (int i = 0; i < steps; i++)
                _controller.Move(velocity * (dt / steps));
            // Killed by a wall/floor: don't keep pushing velocity
            // into it (prevents jitter and stored-up launches).
            if ((_controller.collisionFlags & CollisionFlags.Sides) != 0 &&
                !Flying)
            {
                _velocity.x *= 0.5f;
                _velocity.z *= 0.5f;
            }
            if ((_controller.collisionFlags & CollisionFlags.Above) != 0 &&
                _verticalVelocity > 0f)
                _verticalVelocity = 0f;

            // Sprint/fly FOV kick for speed feedback.
            float targetFov = sprint && moveInput.sqrMagnitude > 0.01f
                ? 82f : 75f;
            Eye.fieldOfView = Mathf.Lerp(Eye.fieldOfView, targetFov,
                                         1f - Mathf.Exp(-8f * dt));

            // Loop 5 feedback: landing dip + thud, splash on water
            // entry. (Walking footsteps removed 2026-12-15.)
            bool groundedNow = _controller.isGrounded;
            if (groundedNow && !_wasGrounded && !Flying &&
                _verticalVelocity < -3f)
            {
                _landDip = Mathf.Clamp(-_verticalVelocity * 0.012f,
                                       0.03f, 0.16f);
                OnLanded?.Invoke(-_verticalVelocity);
            }
            _wasGrounded = groundedNow;
            bool inWaterNow = InWater();
            if (inWaterNow && !_wasInWater && !Flying)
                OnSplash?.Invoke();
            _wasInWater = inWaterNow;
            _landDip = Mathf.Lerp(_landDip, 0f,
                                  1f - Mathf.Exp(-9f * dt));
            Eye.transform.localPosition =
                new Vector3(0f, EyeHeight - _landDip, 0f);

            // World border: hard clamp both axes (walk/fly/swim).
            Vector3 clamped = WorldBorder.ClampPosition(
                transform.position);
            if (clamped != transform.position)
            {
                transform.position = clamped;
                _velocity.x = 0f;
                _velocity.z = 0f;
            }
            if (transform.position.y < -8f) Respawn();
            // Soft ceiling: unbounded fly-up loses the world and
            // float precision; cap above build height.
            if (transform.position.y > MaxFlyHeight)
            {
                Vector3 p = transform.position;
                p.y = MaxFlyHeight;
                transform.position = p;
                if (_verticalVelocity > 0f) _verticalVelocity = 0f;
            }
            if (FlashlightOn) UpdateFlashlightGlobals();
        }

        /// <summary>Auto-jump trigger: solid block at foot level ahead,
        /// clear at head level (stepOffset handles most; this covers
        /// the cases where the controller snags).</summary>
        private bool BlockedAhead(Vector3 wish)
        {
            if (wish.sqrMagnitude < 0.01f || !_controller.isGrounded)
                return false;
            Vector3 ahead = transform.position + wish.normalized * 0.55f;
            int x = Mathf.FloorToInt(ahead.x);
            int z = Mathf.FloorToInt(ahead.z);
            int footY = Mathf.FloorToInt(transform.position.y + 0.2f);
            return Blocks.IsSolid(_world.GetBlock(x, footY, z)) &&
                   !Blocks.IsSolid(_world.GetBlock(x, footY + 1, z)) &&
                   !Blocks.IsSolid(_world.GetBlock(x, footY + 2, z));
        }

        private bool InWater()
        {
            Vector3 p = transform.position + Vector3.up * 0.4f;
            return _world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y),
                                   Mathf.FloorToInt(p.z)) == Blocks.Water;
        }

        /// <summary>Player AABB, for the cannot-place-inside-player check.</summary>
        public Bounds PlayerBounds =>
            new Bounds(transform.position + Vector3.up * 0.9f,
                       new Vector3(0.7f, 1.8f, 0.7f));
    }

    /// <summary>
    /// Touch layer state, written by TouchControls each frame and read
    /// by the player/interactor. Screen positions are in pixels with
    /// origin bottom-left (Unity convention).
    /// </summary>
    public static class TouchState
    {
        public static bool Active;          // touch layer visible/used
        /// <summary>Any real touch seen this session. Survives layer
        /// disable/pause/session reset: Settings must show the same
        /// auto-jump default the player will actually use, and the
        /// layer is inactive while Settings is open (Loop 3 re-test:
        /// auto-jump acted on but the toggle showed off).</summary>
        public static bool SeenEver;
        /// <summary>Single predicate for the auto-jump touch default,
        /// used by BOTH the player and the Settings toggle/summary so
        /// display and behavior can never disagree.</summary>
        public static bool TouchDefaultForAutoJump =>
            Active || SeenEver || Application.isMobilePlatform;
        public static Vector2 MoveAxes;     // joystick, y forward
        public static bool Sprint;          // joystick pushed to rim
        public static Vector2 LookDelta;    // pixels, consumed by player
        public static bool JumpHeld;
        public static bool DownHeld;
        // Latched press events (counters, consumed by readers).
        // One-frame bools cleared by the producer raced with reader
        // Update order and could be cleared before ever being read
        // (FLY/LAMP/pause/hotbar presses lost). Counters cannot be
        // lost: readers compare against the last count they saw.
        public static int FlyPressCount;
        public static int LampPressCount;
        public static int PausePressCount;
        public static int PlaceTapCount;
        public static int HotbarTapCount;
        public static bool Mining;          // hold-to-mine in progress
        public static bool Interacting;     // finger down, not dragging
        public static Vector2 MineScreenPos;
        public static Vector2 PlaceScreenPos;
        public static int HotbarTapped = -1; // slot of latest tap

        public static void Reset()
        {
            Active = false;
            MoveAxes = Vector2.zero;
            Sprint = JumpHeld = DownHeld = Mining = Interacting = false;
            LookDelta = Vector2.zero;
            // SeenEver and press counters intentionally survive.
        }
    }
}
