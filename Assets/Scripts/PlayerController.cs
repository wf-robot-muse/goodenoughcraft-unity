using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodEnoughCraft
{
    /// <summary>
    /// First-person controller with Godot parity constants
    /// (scripts/player.gd): walk 6, sprint 10, fly 22, jump 8.6,
    /// gravity 28, max fall 45. CharacterController stepOffset gives
    /// the one-block auto-step. Pointer lock on click (WebGL-safe).
    /// Gamepad/touch arrive in Loop 3 with the shell.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public const float WalkSpeed = 6.0f;
        public const float SprintSpeed = 10.0f;
        public const float FlySpeed = 22.0f;
        public const float JumpVelocity = 8.6f;
        public const float Gravity = 28.0f;
        public const float MaxFallSpeed = 45.0f;
        public const float Reach = 8.0f;
        public const float MouseSensitivity = 0.12f; // degrees per pixel
        public const float EyeHeight = 1.62f;

        public Camera Eye { get; private set; }
        public bool Flying { get; private set; }
        public bool PointerLocked => Cursor.lockState == CursorLockMode.Locked;
        public bool SuppressMineUntilRelease { get; private set; }

        private CharacterController _controller;
        private VoxelWorld _world;
        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _spawn;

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
            _controller.slopeLimit = 45f;
            _controller.skinWidth = 0.08f;

            var eyeGo = new GameObject("Eye");
            eyeGo.transform.SetParent(transform, false);
            eyeGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            Eye = eyeGo.AddComponent<Camera>();
            Eye.fieldOfView = 75f;
            Eye.nearClipPlane = 0.08f;
            Eye.farClipPlane = 260f;
            Eye.clearFlags = CameraClearFlags.SolidColor;
            Eye.backgroundColor = new Color(0.62f, 0.78f, 0.90f);
            eyeGo.AddComponent<AudioListener>();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            if (!mouse.leftButton.isPressed) SuppressMineUntilRelease = false;
            if (!PointerLocked && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                SuppressMineUntilRelease = true; // locking click never mines
                return;
            }
            // Esc exits pointer lock in the browser itself; nothing to do.
            if (!PointerLocked) return;

            if (keyboard.fKey.wasPressedThisFrame)
            {
                Flying = !Flying;
                _verticalVelocity = 0f;
            }
            if (keyboard.rKey.wasPressedThisFrame)
            {
                _controller.enabled = false;
                transform.position = _spawn;
                _controller.enabled = true;
                _verticalVelocity = 0f;
            }

            if (PointerLocked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * MouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * MouseSensitivity, -89f, 89f);
            }
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Eye.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            // Never fall through ungenerated chunks.
            if (!_world.IsLoadedAt(transform.position)) return;

            Vector2 moveInput = Vector2.zero;
            if (keyboard.wKey.isPressed) moveInput.y += 1f;
            if (keyboard.sKey.isPressed) moveInput.y -= 1f;
            if (keyboard.dKey.isPressed) moveInput.x += 1f;
            if (keyboard.aKey.isPressed) moveInput.x -= 1f;
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            Vector3 wish = transform.right * moveInput.x + transform.forward * moveInput.y;
            bool sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            bool jump = keyboard.spaceKey.isPressed;
            bool down = keyboard.cKey.isPressed; // not Ctrl: Ctrl+W closes the tab

            Vector3 velocity;
            if (Flying)
            {
                float vertical = (jump ? 1f : 0f) - (down ? 1f : 0f);
                velocity = wish * FlySpeed + Vector3.up * (vertical * FlySpeed);
                _verticalVelocity = 0f;
            }
            else
            {
                bool inWater = InWater();
                if (_controller.isGrounded && _verticalVelocity < 0f)
                    _verticalVelocity = -2f;
                if (inWater)
                {
                    _verticalVelocity = jump
                        ? 4.5f
                        : Mathf.Max(_verticalVelocity - Gravity * 0.25f * Time.deltaTime, -4f);
                }
                else
                {
                    if (_controller.isGrounded && jump)
                        _verticalVelocity = JumpVelocity;
                    else
                        _verticalVelocity = Mathf.Max(
                            _verticalVelocity - Gravity * Time.deltaTime, -MaxFallSpeed);
                }
                float speed = sprint ? SprintSpeed : WalkSpeed;
                if (inWater) speed *= 0.6f;
                velocity = wish * speed + Vector3.up * _verticalVelocity;
            }

            // Substep so a frame hitch cannot tunnel through blocks.
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(velocity.magnitude * dt / 0.4f));
            for (int i = 0; i < steps; i++)
                _controller.Move(velocity * (dt / steps));

            if (transform.position.y < -8f)
            {
                _controller.enabled = false;
                transform.position = _spawn;
                _controller.enabled = true;
                _verticalVelocity = 0f;
            }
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
}
