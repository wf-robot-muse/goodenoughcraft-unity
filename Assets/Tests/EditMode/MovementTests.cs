using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Minecraft benchmark movement (Wade 2026-12-16:
    /// "Make it match Minecraft. Stop with the Godot parity.").</summary>
    public sealed class MovementTests
    {
        [Test]
        public void SpeedsMatchMinecraft()
        {
            Assert.AreEqual(4.317f, PlayerController.WalkSpeed, 0.001f);
            Assert.AreEqual(5.612f, PlayerController.SprintSpeed, 0.001f);
            Assert.AreEqual(10.79f, PlayerController.FlySpeed, 0.01f);
            // Sprint is 130% of walk in Minecraft.
            Assert.AreEqual(1.3f,
                PlayerController.SprintSpeed / PlayerController.WalkSpeed,
                0.01f);
        }

        [Test]
        public void JumpHeightMatchesMinecraft()
        {
            float height = PlayerController.JumpVelocity *
                           PlayerController.JumpVelocity /
                           (2f * PlayerController.Gravity);
            Assert.AreEqual(1.2522f, height, 0.01f,
                "Minecraft jump clears 1.25 blocks");
            Assert.Greater(height, 1.0f, "still clears one block");
        }

        [Test]
        public void SensitivityLowered()
        {
            Assert.AreEqual(0.09f, PlayerController.TouchSensitivity,
                0.0001f);
            Assert.AreEqual(0.09f,
                GameSettings.DefaultMouseSensitivity, 0.0001f);
            Assert.AreEqual(0.09f,
                new GameSettings().mouseSensitivity, 0.0001f);
        }

        [Test]
        public void OldSaveSensitivityMigratesUnlessUserSet()
        {
            var old = new GameSettings { mouseSensitivity = 0.12f };
            old.Validate();
            Assert.AreEqual(0.09f, old.mouseSensitivity, 0.0001f,
                "pre-flag save adopts new default");
            var user = new GameSettings
            {
                mouseSensitivity = 0.12f,
                mouseSensitivitySet = true,
            };
            user.Validate();
            Assert.AreEqual(0.12f, user.mouseSensitivity, 0.0001f,
                "slider-set value is kept");
        }

        [Test]
        public void JoystickCurveSoftensLowEndKeepsRim()
        {
            float r = TouchControls.JoystickRadiusPx;
            Vector2 half = TouchControls.JoystickAxes(
                new Vector2(0, r * 0.5f), 1f);
            Assert.Less(half.y, 0.5f, "half deflection < half speed");
            Assert.AreEqual(Mathf.Pow(0.5f, 1.4f), half.y, 0.001f);
            Vector2 rim = TouchControls.JoystickAxes(
                new Vector2(0, r), 1f);
            Assert.AreEqual(1f, rim.y, 0.001f, "rim = full speed");
            Vector2 quarter = TouchControls.JoystickAxes(
                new Vector2(0, r * 0.25f), 1f);
            Assert.Less(quarter.y, half.y, "monotonic");
            Assert.Greater(quarter.y, 0f);
        }

        [Test]
        public void SprintThresholdOnRawDeflection()
        {
            float r = TouchControls.JoystickRadiusPx;
            Assert.IsTrue(TouchControls.JoystickSprint(
                new Vector2(0, r * 0.95f), 1f));
            Assert.IsFalse(TouchControls.JoystickSprint(
                new Vector2(0, r * 0.85f), 1f));
            Assert.IsFalse(TouchControls.JoystickSprint(
                new Vector2(r, 0), 1f), "sideways rim does not sprint");
        }
    }
}
