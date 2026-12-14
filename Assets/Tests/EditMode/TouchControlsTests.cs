using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Loop 3 fix round 2: touch buttons must engage,
    /// hold, multi-touch, and be finger-sized on a phone.</summary>
    public sealed class TouchControlsTests
    {
        private GameObject _go;
        private TouchControls _touch;
        private const int W = 844;  // iPhone landscape CSS px
        private const int H = 390;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("TouchTest");
            _touch = _go.AddComponent<TouchControls>();
            TouchState.Reset();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private Vector2 Btn(string name)
        {
            Rect r = TouchControls.ButtonRect(name, W, H, left: false);
            return new Vector2(r.center.x, H - r.center.y);
        }

        private void Send(params TouchSample[] samples) =>
            _touch.SimulateTouches(samples, W, H);

        private static TouchSample S(int id, TouchSamplePhase ph, Vector2 p) =>
            new TouchSample(id, ph, p);

        [Test]
        public void PhoneTouchTargetsAreFingerSized()
        {
            foreach (string name in new[] { "jump", "down", "fly", "lamp", "pause" })
            {
                Rect r = TouchControls.ButtonRect(name, W, H, left: false);
                Assert.GreaterOrEqual(r.width, 56f, name + " width");
                Assert.GreaterOrEqual(r.height, 56f, name + " height");
            }
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(W, H), 56f,
                "hotbar slot landscape");
            // Portrait: two rows keep slots finger-sized.
            Assert.IsTrue(GrayboxHud.HotbarTwoRows(390, 844));
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(390, 844), 56f,
                "hotbar slot portrait");
            // Menu buttons: 60-unit height at phone canvas scale.
            Assert.GreaterOrEqual(60f * ShellUi.CanvasScaleFor(W, H), 44f);
            Assert.GreaterOrEqual(60f * ShellUi.CanvasScaleFor(390, 844), 44f);
        }

        [Test]
        public void FlyLampPausePressesLatch()
        {
            int fly = TouchState.FlyPressCount;
            int lamp = TouchState.LampPressCount;
            int pause = TouchState.PausePressCount;
            Send(S(1, TouchSamplePhase.Began, Btn("fly")));
            Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
            Send(S(2, TouchSamplePhase.Began, Btn("lamp")));
            Send(S(2, TouchSamplePhase.Ended, Btn("lamp")));
            Send(S(3, TouchSamplePhase.Began, Btn("pause")));
            Send(S(3, TouchSamplePhase.Ended, Btn("pause")));
            Assert.AreEqual(fly + 1, TouchState.FlyPressCount);
            Assert.AreEqual(lamp + 1, TouchState.LampPressCount);
            Assert.AreEqual(pause + 1, TouchState.PausePressCount);
        }

        [Test]
        public void JumpAndDownHeldFromBeganUntilEnded()
        {
            Send(S(1, TouchSamplePhase.Began, Btn("jump")));
            Assert.IsTrue(TouchState.JumpHeld, "held on Began frame");
            // Still finger: backend may report no phase change at
            // all; re-sending Began-less stationary must keep held.
            Send(S(1, TouchSamplePhase.Stationary, Btn("jump")));
            Assert.IsTrue(TouchState.JumpHeld);
            Send(S(1, TouchSamplePhase.Ended, Btn("jump")));
            Assert.IsFalse(TouchState.JumpHeld);

            Send(S(2, TouchSamplePhase.Began, Btn("down")));
            Assert.IsTrue(TouchState.DownHeld, "down held on Began");
            Send(S(2, TouchSamplePhase.Ended, Btn("down")));
            Assert.IsFalse(TouchState.DownHeld);
        }

        [Test]
        public void MultiTouchJoystickPlusJump()
        {
            var joy = new Vector2(W * 0.2f, H * 0.45f);
            Send(S(1, TouchSamplePhase.Began, joy),
                 S(2, TouchSamplePhase.Began, Btn("jump")));
            Send(S(1, TouchSamplePhase.Moved, joy + new Vector2(0, 60)),
                 S(2, TouchSamplePhase.Stationary, Btn("jump")));
            Assert.Greater(TouchState.MoveAxes.y, 0.5f);
            Assert.IsTrue(TouchState.JumpHeld);
            Send(S(1, TouchSamplePhase.Ended, joy),
                 S(2, TouchSamplePhase.Ended, Btn("jump")));
            Assert.IsFalse(TouchState.JumpHeld);
            Assert.AreEqual(Vector2.zero, TouchState.MoveAxes);
        }

        [Test]
        public void HotbarTapSelectsSlot()
        {
            int before = TouchState.HotbarTapCount;
            Rect slot = GrayboxHud.HotbarSlotRect(3, W, H);
            var pos = new Vector2(slot.center.x, H - slot.center.y);
            Send(S(1, TouchSamplePhase.Began, pos));
            Assert.AreEqual(before + 1, TouchState.HotbarTapCount);
            Assert.AreEqual(3, TouchState.HotbarTapped);
        }

        [Test]
        public void FlyWishFollowsLookPitch()
        {
            // Pitch down (+45 in Unity euler) + forward = descend.
            Vector3 down = PlayerController.FlyWish(
                Vector2.up, yawDeg: 180f, pitchDeg: 45f);
            Assert.Less(down.y, -0.5f, "look down + forward descends");
            Vector3 up = PlayerController.FlyWish(
                Vector2.up, yawDeg: 180f, pitchDeg: -45f);
            Assert.Greater(up.y, 0.5f, "look up + forward climbs");
            Vector3 level = PlayerController.FlyWish(
                Vector2.up, yawDeg: 180f, pitchDeg: 0f);
            Assert.AreEqual(0f, level.y, 0.001f);
            // Strafe stays horizontal even pitched.
            Vector3 strafe = PlayerController.FlyWish(
                Vector2.right, yawDeg: 180f, pitchDeg: 45f);
            Assert.AreEqual(0f, strafe.y, 0.001f);
        }

        [Test]
        public void PhoneTextAndHotbarSizes()
        {
            // 20-unit body text at phone canvas scale >= 18px.
            Assert.GreaterOrEqual(20f * ShellUi.CanvasScaleFor(W, H), 18f);
            Assert.GreaterOrEqual(20f * ShellUi.CanvasScaleFor(390, 844), 18f);
            Assert.GreaterOrEqual(60f * ShellUi.CanvasScaleFor(390, 844), 54f,
                "menu button height phone portrait");
            // Hotbar near-maximum fit (fix round 3).
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(W, H), 80f,
                "hotbar landscape");
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(390, 844), 72f,
                "hotbar portrait");
            Assert.LessOrEqual(TouchControls.MineHoldThreshold, 0.2f,
                "mining starts promptly on hold");
        }

        [Test]
        public void SustainedPressTogglesExactlyOnce()
        {
            // Fix round 4 flicker: backend re-reporting Began for a
            // held touch must not re-trigger FLY/LAMP.
            int fly = TouchState.FlyPressCount;
            for (int i = 0; i < 60; i++)
                Send(S(1, TouchSamplePhase.Began, Btn("fly")));
            Assert.AreEqual(fly + 1, TouchState.FlyPressCount,
                "60 re-reported Began = one toggle");
            Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
            int lamp = TouchState.LampPressCount;
            for (int i = 0; i < 60; i++)
                Send(S(2, TouchSamplePhase.Began, Btn("lamp")));
            Assert.AreEqual(lamp + 1, TouchState.LampPressCount);
            Send(S(2, TouchSamplePhase.Ended, Btn("lamp")));
            // Repeated real taps: one toggle each.
            for (int tap = 0; tap < 3; tap++)
            {
                Send(S(3, TouchSamplePhase.Began, Btn("fly")));
                Send(S(3, TouchSamplePhase.Ended, Btn("fly")));
            }
            Assert.AreEqual(fly + 4, TouchState.FlyPressCount);
        }

        [Test]
        public void ResponsiveScalePerFormFactor()
        {
            // Phone / tablet / desktop each sized accordingly.
            Assert.AreEqual(ShellUi.FormFactor.Phone,
                ShellUi.FormFactorFor(390, 844));
            Assert.AreEqual(ShellUi.FormFactor.Phone,
                ShellUi.FormFactorFor(844, 390));
            Assert.AreEqual(ShellUi.FormFactor.Tablet,
                ShellUi.FormFactorFor(1180, 820));
            Assert.AreEqual(ShellUi.FormFactor.Desktop,
                ShellUi.FormFactorFor(1920, 1080));
            // Body text px per platform: phone 21, tablet 23,
            // desktop 25 — none oversized, phone largest relative.
            Assert.AreEqual(21f, 20f * ShellUi.CanvasScaleFor(390, 844), 0.01f);
            Assert.AreEqual(23f, 20f * ShellUi.CanvasScaleFor(1180, 820), 0.01f);
            Assert.AreEqual(25f, 20f * ShellUi.CanvasScaleFor(1920, 1080), 0.01f);
            // Touch targets: phone JUMP 96px, tablet bigger,
            // desktop biggest but bounded.
            Assert.AreEqual(96f,
                TouchControls.ButtonRect("jump", 844, 390, false).width, 0.01f);
            Assert.Greater(
                TouchControls.ButtonRect("jump", 1180, 820, false).width, 96f);
            Assert.LessOrEqual(
                TouchControls.ButtonRect("jump", 1920, 1080, false).width, 130f);
            // Hotbar: phone landscape width-capped ~83, portrait 76.
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(844, 390), 82f);
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(390, 844), 75f);
            Assert.GreaterOrEqual(GrayboxHud.HotbarSlotSize(1180, 820), 100f);
        }

        [Test]
        public void DigPlaceLatencyConstants()
        {
            Assert.LessOrEqual(TouchControls.MineHoldThreshold, 0.12f,
                "crack feedback starts promptly on hold");
            Assert.LessOrEqual(BlockInteractor.BreakDelaySeconds, 0.05f,
                "no dead time between held breaks");
            Assert.LessOrEqual(BlockInteractor.PlaceRepeatSeconds, 0.18f);
            Assert.Greater(BlockInteractor.HighlightAlpha, 0.08f,
                "old highlight look restored");
            Assert.Less(BlockInteractor.HighlightAlpha, 0.28f,
                "but not the whitening old alpha");
        }

        [Test]
        public void DoubleTapJumpWindow()
        {
            Assert.IsTrue(TouchControls.IsDoubleTap(10f, 10.2f));
            Assert.IsTrue(TouchControls.IsDoubleTap(10f, 10.35f));
            Assert.IsFalse(TouchControls.IsDoubleTap(10f, 10.5f));
            Assert.IsFalse(TouchControls.IsDoubleTap(-10f, 0f));
        }

        [Test]
        public void DigPlaceFullScreenNotConfined()
        {
            // Loop 4 fix (Wade): dig/place confined to a small
            // portion of the screen. Minecraft touch mode acts
            // anywhere on the target; only the bottom-corner
            // thumb area claims the joystick.
            Assert.IsFalse(TouchControls.IsJoystickZone(
                new Vector2(W * 0.15f, H * 0.85f), W, H, false),
                "upper-left must dig/place/look");
            Assert.IsFalse(TouchControls.IsJoystickZone(
                new Vector2(W * 0.15f, H * 0.75f), W, H, false));
            Assert.IsFalse(TouchControls.IsJoystickZone(
                new Vector2(W * 0.5f, H * 0.5f), W, H, false));
            Assert.IsTrue(TouchControls.IsJoystickZone(
                new Vector2(W * 0.15f, H * 0.45f), W, H, false),
                "bottom-left corner is the joystick");
            Assert.IsTrue(TouchControls.IsJoystickZone(
                new Vector2(W * 0.85f, H * 0.45f), W, H, true));
            Assert.IsFalse(TouchControls.IsJoystickZone(
                new Vector2(W * 0.85f, H * 0.85f), W, H, true));
            Assert.IsFalse(TouchControls.IsJoystickZone(
                new Vector2(60f, 700f), 390, 844, false));
            Assert.IsTrue(TouchControls.IsJoystickZone(
                new Vector2(60f, 300f), 390, 844, false));
            // Regression 2026-12-14 (Wade: can't move): natural
            // portrait thumb start must claim the joystick.
            Assert.IsTrue(TouchControls.IsJoystickZone(
                new Vector2(60f, 430f), 390, 844, false),
                "portrait thumb height is joystick");
        }

        [Test]
        public void LookSmoothingFollowsTarget()
        {
            // Regression 2026-12-14 (Wade: can't pan): smoothing
            // blend was in RestoreState, yaw/pitch never followed
            // the look target. The step must move toward target
            // and converge.
            float yaw = 180f, pitch = 35f;
            for (int i = 0; i < 60; i++)
                PlayerController.SmoothLook(yaw, pitch, 240f, 0f,
                    1f / 60f, out yaw, out pitch);
            Assert.AreEqual(240f, yaw, 0.5f, "yaw follows target");
            Assert.AreEqual(0f, pitch, 0.5f, "pitch follows target");
            // One frame moves partway, not zero, not all.
            PlayerController.SmoothLook(0f, 0f, 90f, 45f, 1f / 60f,
                out float y1, out float p1);
            Assert.Greater(y1, 1f);
            Assert.Less(y1, 90f);
            Assert.Greater(p1, 0.5f);
        }

        [Test]
        public void JoystickAndLookDragSimultaneous()
        {
            // Move + pan together (multi-touch): joystick axes
            // AND look delta both produced; neither consumed by
            // the interact layer.
            var joy = new Vector2(W * 0.2f, H * 0.45f);
            var look = new Vector2(W * 0.6f, H * 0.6f);
            Send(S(1, TouchSamplePhase.Began, joy),
                 S(2, TouchSamplePhase.Began, look));
            TouchState.LookDelta = Vector2.zero;
            for (int i = 1; i <= 5; i++)
                Send(S(1, TouchSamplePhase.Moved,
                       joy + new Vector2(0, 60)),
                     S(2, TouchSamplePhase.Moved,
                       look + new Vector2(i * 20, -i * 10)));
            Assert.Greater(TouchState.MoveAxes.y, 0.5f,
                "joystick produces movement");
            Assert.Greater(TouchState.LookDelta.x, 50f,
                "look drag produces pan delta");
            Assert.Less(TouchState.LookDelta.y, -20f);
            Send(S(1, TouchSamplePhase.Ended, joy),
                 S(2, TouchSamplePhase.Ended, look));
        }

        [Test]
        public void AutoJumpToggleMatchesBehavior()
        {
            // Fresh profile: toggle initial value = effective value
            // for the same touch-default predicate the player uses.
            var fresh = new GameSettings();
            Assert.IsTrue(fresh.AutoJumpEffective(touchAvailable: true),
                "touch default on, toggle must show on");
            Assert.IsFalse(fresh.AutoJumpEffective(touchAvailable: false),
                "desktop default off, toggle must show off");
            // After the user toggles, stored value wins everywhere.
            fresh.autoJumpSet = true;
            fresh.autoJump = false;
            Assert.IsFalse(fresh.AutoJumpEffective(touchAvailable: true));
            fresh.autoJump = true;
            Assert.IsTrue(fresh.AutoJumpEffective(touchAvailable: false));
        }
    }
}
