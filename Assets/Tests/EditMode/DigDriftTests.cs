using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Wade 2026-12-17: (1) hold-to-dig finger drift
    /// registered as move/pan and cancelled digging, worst on
    /// hard blocks; (2) hard blocks took too long to dig —
    /// Minecraft creative benchmark is instant break past the
    /// 0.12s hold threshold; (3) movement/panning still too
    /// sensitive — touch pan default 0.06 + slider, stronger
    /// joystick curve/deadzone.</summary>
    public sealed class DigDriftTests
    {
        private GameObject _go;
        private TouchControls _touch;
        private float _now;
        private const int W = 844;  // iPhone landscape
        private const int H = 390;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("DigDriftTest");
            _touch = _go.AddComponent<TouchControls>();
            _now = 100f;
            _touch.Clock = () => _now;
            InputPoller.Settings = new GameSettings();
            TouchState.Reset();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private void Send(params TouchSample[] samples) =>
            _touch.SimulateTouches(samples, W, H);

        private static TouchSample S(int id, TouchSamplePhase ph,
                                     Vector2 p) =>
            new TouchSample(id, ph, p);

        private Vector2 EngageMining(Vector2 pos, int id = 1)
        {
            Send(S(id, TouchSamplePhase.Began, pos));
            _now += TouchControls.MineHoldThreshold + 0.01f;
            Send(S(id, TouchSamplePhase.Stationary, pos));
            Assert.IsTrue(TouchState.Mining, "hold engages mining");
            Assert.IsTrue(_touch.MineDriftProtected);
            return pos;
        }

        [Test]
        public void Drift20And47PxKeepsMiningNoPanNoMove()
        {
            // Look side: drift must not pan.
            var pos = new Vector2(W * 0.65f, H * 0.55f);
            EngageMining(pos);
            TouchState.LookDelta = Vector2.zero;
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(20, 0)));
            Assert.IsTrue(TouchState.Mining, "20px drift keeps mining");
            Assert.AreEqual(Vector2.zero, TouchState.LookDelta,
                "20px drift does not pan");
            Assert.IsFalse(_touch.LookDragging);
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(47, 0)));
            Assert.IsTrue(TouchState.Mining, "47px drift keeps mining");
            Assert.AreEqual(Vector2.zero, TouchState.LookDelta,
                "47px drift does not pan");
            Assert.AreEqual(Vector2.zero, TouchState.MoveAxes);
            Send(S(1, TouchSamplePhase.Ended, pos + new Vector2(47, 0)));
            Assert.IsFalse(TouchState.Mining, "release ends mining");
        }

        [Test]
        public void Drift60PxCancelsIntoLook()
        {
            var pos = new Vector2(W * 0.65f, H * 0.55f);
            EngageMining(pos);
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(60, 0)));
            Assert.IsFalse(TouchState.Mining,
                "deliberate 60px drag cancels mining");
            Assert.IsTrue(_touch.LookDragging,
                "and becomes look/pan");
            Send(S(1, TouchSamplePhase.Ended, pos + new Vector2(60, 0)));
        }

        [Test]
        public void DriftOnMoveSideKeepsMiningNoJoystick()
        {
            // Move side (lower-left): drift must not move.
            var pos = new Vector2(W * 0.15f, H * 0.40f);
            EngageMining(pos);
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(0, 47)));
            Assert.IsTrue(TouchState.Mining);
            Assert.IsFalse(_touch.MoveActive,
                "47px drift does not become joystick");
            Assert.AreEqual(Vector2.zero, TouchState.MoveAxes);
            // Deliberate larger drag becomes the joystick.
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(0, 70)));
            Assert.IsFalse(TouchState.Mining);
            Assert.IsTrue(_touch.MoveActive);
            Assert.Greater(TouchState.MoveAxes.y, 0.5f);
            Send(S(1, TouchSamplePhase.Ended, pos));
        }

        [Test]
        public void SecondFingerDriftProtectedWhileMoving()
        {
            var joy = new Vector2(W * 0.18f, H * 0.42f);
            var dig = new Vector2(W * 0.65f, H * 0.55f);
            Send(S(1, TouchSamplePhase.Began, joy));
            Send(S(1, TouchSamplePhase.Moved, joy + new Vector2(0, 60)));
            Assert.Greater(TouchState.MoveAxes.y, 0.5f);
            Send(S(1, TouchSamplePhase.Stationary, joy + new Vector2(0, 60)),
                 S(2, TouchSamplePhase.Began, dig));
            _now += TouchControls.MineHoldThreshold + 0.01f;
            Send(S(1, TouchSamplePhase.Stationary, joy + new Vector2(0, 60)),
                 S(2, TouchSamplePhase.Stationary, dig));
            Assert.IsTrue(TouchState.Mining, "second finger digs");
            TouchState.LookDelta = Vector2.zero;
            Send(S(1, TouchSamplePhase.Stationary, joy + new Vector2(0, 60)),
                 S(2, TouchSamplePhase.Moved, dig + new Vector2(30, 10)));
            Assert.IsTrue(TouchState.Mining,
                "second-finger drift keeps mining");
            Assert.AreEqual(Vector2.zero, TouchState.LookDelta,
                "drift does not pan while moving");
            Assert.Greater(TouchState.MoveAxes.y, 0.5f,
                "movement continues");
            Send(S(1, TouchSamplePhase.Ended, joy),
                 S(2, TouchSamplePhase.Ended, dig));
        }

        [Test]
        public void PreEngageDragStillClassifiesAt14Px()
        {
            // Drift protection only after mining engages: a drag
            // before the 0.12s threshold is still look/move.
            var pos = new Vector2(W * 0.65f, H * 0.55f);
            Send(S(1, TouchSamplePhase.Began, pos));
            _now += 0.05f;
            Send(S(1, TouchSamplePhase.Moved, pos + new Vector2(30, 0)));
            Assert.IsTrue(_touch.LookDragging);
            Assert.IsFalse(TouchState.Mining);
            Send(S(1, TouchSamplePhase.Ended, pos));
        }

        [Test]
        public void SlowPanStartDoesNotEngageMining()
        {
            // Finger creeping 5px every 40ms crosses the drag
            // threshold at ~0.16s: must become look, never mine
            // (instant break would otherwise eat a block).
            var pos = new Vector2(W * 0.65f, H * 0.55f);
            Send(S(1, TouchSamplePhase.Began, pos));
            for (int i = 1; i <= 4; i++)
            {
                _now += 0.04f;
                Send(S(1, TouchSamplePhase.Moved,
                       pos + new Vector2(i * 5, 0)));
                Assert.IsFalse(TouchState.Mining,
                    $"slow pan step {i} must not mine");
            }
            Assert.IsTrue(_touch.LookDragging);
            Send(S(1, TouchSamplePhase.Ended, pos));
            // Drift a little then hold still: engages after the
            // stillness threshold.
            Send(S(2, TouchSamplePhase.Began, pos));
            _now += 0.05f;
            Send(S(2, TouchSamplePhase.Moved, pos + new Vector2(10, 0)));
            _now += 0.08f;
            Send(S(2, TouchSamplePhase.Stationary,
                   pos + new Vector2(10, 0)));
            Assert.IsFalse(TouchState.Mining,
                "not yet still long enough");
            _now += 0.06f;
            Send(S(2, TouchSamplePhase.Stationary,
                   pos + new Vector2(10, 0)));
            Assert.IsTrue(TouchState.Mining,
                "engages once finger is still");
            Send(S(2, TouchSamplePhase.Ended, pos));
        }

        [Test]
        public void InstantBreakAnyBlockAtThreshold()
        {
            // Stone/cobble old bare-hand times were 7.5s/10s;
            // creative instant break ignores them entirely.
            Assert.Greater(Blocks.BreakSeconds(Blocks.Stone), 5f);
            Assert.Greater(Blocks.BreakSeconds(Blocks.Cobble), 5f);
            Assert.IsTrue(BlockInteractor.ShouldInstantBreak(
                mineHeld: true, hasTarget: true, blockY: 10,
                cooldownSeconds: 0f, padGate: true),
                "stone breaks the frame hold engages");
            // Cooldown gates sweep rate (0.05s = max 20/s).
            Assert.AreEqual(0.05f,
                BlockInteractor.InstantBreakCooldownSeconds, 0.001f);
            Assert.IsFalse(BlockInteractor.ShouldInstantBreak(
                true, true, 10, 0.03f, true), "cooldown not elapsed");
            Assert.IsFalse(BlockInteractor.ShouldInstantBreak(
                false, true, 10, 0f, true), "not held");
            Assert.IsFalse(BlockInteractor.ShouldInstantBreak(
                true, false, 10, 0f, true), "no target");
            Assert.IsFalse(BlockInteractor.ShouldInstantBreak(
                true, true, 0, 0f, true), "bedrock layer safe");
            Assert.IsFalse(BlockInteractor.ShouldInstantBreak(
                true, true, 10, 0f, false),
                "pad one-press gate");
        }

        [Test]
        public void TapPlacesNotBreaks()
        {
            var pos = new Vector2(W * 0.65f, H * 0.55f);
            int places = TouchState.PlaceTapCount;
            Send(S(1, TouchSamplePhase.Began, pos));
            _now += 0.05f; // inside tap window, before dig threshold
            Assert.IsFalse(TouchState.Mining,
                "tap never engages mining");
            Send(S(1, TouchSamplePhase.Ended, pos));
            _now += 0.10f;
            Send();
            Assert.AreEqual(places + 1, TouchState.PlaceTapCount,
                "tap places after 0.10s buffer");
            Assert.AreEqual(0.10f, TouchControls.PlaceBufferSeconds,
                0.001f);
            Assert.AreEqual(0.12f, TouchControls.MineHoldThreshold,
                0.001f, "Wade-confirmed threshold, adjustable later");
        }

        [Test]
        public void SweepWithinDriftRadiusKeepsBreaking()
        {
            // Hold + sweep: mining stays engaged across new
            // target positions inside the drift radius, and the
            // instant-break decision fires per block once the
            // cooldown elapses.
            var pos = new Vector2(W * 0.60f, H * 0.55f);
            EngageMining(pos);
            int breaks = 0;
            float cooldown = 0f;
            foreach (float dx in new[] { 0f, 15f, 30f, 45f })
            {
                Send(S(1, TouchSamplePhase.Moved,
                       pos + new Vector2(dx, 0)));
                Assert.IsTrue(TouchState.Mining,
                    $"sweep dx={dx} still mining");
                Assert.AreEqual(pos + new Vector2(dx, 0),
                    TouchState.MineScreenPos,
                    "target follows finger within radius");
                if (BlockInteractor.ShouldInstantBreak(
                        TouchState.Mining, true, 10, cooldown, true))
                {
                    breaks++;
                    cooldown =
                        BlockInteractor.InstantBreakCooldownSeconds;
                }
                cooldown -= 0.06f; // time passes between blocks
            }
            Assert.AreEqual(4, breaks, "sweep breaks multiple blocks");
            Send(S(1, TouchSamplePhase.Ended, pos));
        }

        [Test]
        public void TouchSensitivityDefaultMigrationClamp()
        {
            var fresh = new GameSettings();
            Assert.AreEqual(0.06f, fresh.touchSensitivity, 0.0001f);
            // Old save (no flag, any stored value) -> new default.
            var old = new GameSettings { touchSensitivity = 0.09f };
            old.Validate();
            Assert.AreEqual(0.06f, old.touchSensitivity, 0.0001f);
            // Slider-set value kept, clamped to slider range.
            var user = new GameSettings
            {
                touchSensitivity = 0.12f,
                touchSensitivitySet = true,
            };
            user.Validate();
            Assert.AreEqual(0.12f, user.touchSensitivity, 0.0001f);
            var wild = new GameSettings
            {
                touchSensitivity = 99f,
                touchSensitivitySet = true,
            };
            wild.Validate();
            Assert.AreEqual(0.3f, wild.touchSensitivity, 0.0001f);
            var nan = new GameSettings
            {
                touchSensitivity = float.NaN,
                touchSensitivitySet = true,
            };
            nan.Validate();
            Assert.AreEqual(0.06f, nan.touchSensitivity, 0.0001f);
        }
    }
}
