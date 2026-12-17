using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Wade 2026-12-17: (1) hold-to-dig finger drift
    /// registered as move/pan and cancelled digging;
    /// (2) instant break overshot — "Digging is way too fast
    /// and way too aggressive... I want it to be more
    /// intentional" — Option B: short per-material dig times,
    /// crack progress, ONE block per hold, no sweep;
    /// (3) touch pan default 0.06 + slider, joystick curve.</summary>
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
            // (digging would otherwise eat a block).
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

        // --- Intentional digging (Option B) ---

        private static DigSession.Event Step(DigSession dig,
            float dt, bool held, Vector3Int target, byte id,
            bool lockTarget = true) =>
            dig.Update(dt, held, true, target, id, lockTarget);

        [Test]
        public void DigTimesPerMaterialClass()
        {
            foreach (byte id in new[] { Blocks.Grass, Blocks.Dirt,
                     Blocks.Sand, Blocks.Leaves, Blocks.SnowGrass,
                     Blocks.Cactus })
                Assert.AreEqual(0.25f, Blocks.DigSeconds(id),
                    Blocks.Name(id));
            Assert.AreEqual(0.4f, Blocks.DigSeconds(Blocks.Log));
            Assert.AreEqual(0.4f, Blocks.DigSeconds(Blocks.Planks));
            foreach (byte id in new[] { Blocks.Stone, Blocks.Cobble,
                     Blocks.Brick, Blocks.CoalOre, Blocks.IronOre,
                     Blocks.GoldOre })
                Assert.AreEqual(0.8f, Blocks.DigSeconds(id),
                    Blocks.Name(id));
            Assert.AreEqual(0.15f, Blocks.DigSeconds(Blocks.Glass));
            Assert.IsTrue(float.IsPositiveInfinity(
                Blocks.DigSeconds(Blocks.Water)));
            Assert.IsTrue(float.IsPositiveInfinity(
                Blocks.DigSeconds(Blocks.Air)));
        }

        [Test]
        public void StoneDigProgressesWithCracksThenBreaks()
        {
            var dig = new DigSession();
            var cell = new Vector3Int(3, 10, 3);
            // Not instant: engage frame is a hit tick, no break.
            Assert.AreEqual(DigSession.Event.Hit,
                Step(dig, 0.016f, true, cell, Blocks.Stone));
            Assert.IsTrue(dig.Digging);
            Assert.Less(dig.Progress, 0.1f);
            Assert.AreEqual(0, DigSession.CrackStage(dig.Progress));
            // Half-way: crack stage mid, still not broken.
            Assert.AreEqual(DigSession.Event.Hit,
                Step(dig, 0.384f, true, cell, Blocks.Stone));
            Assert.AreEqual(0.5f, dig.Progress, 0.01f);
            Assert.AreEqual(5, DigSession.CrackStage(dig.Progress));
            // Just before 0.8s: stage 9, intact.
            Step(dig, 0.384f, true, cell, Blocks.Stone);
            Assert.AreEqual(9, DigSession.CrackStage(dig.Progress));
            // Cross 0.8s: breaks exactly once.
            Assert.AreEqual(DigSession.Event.Broke,
                Step(dig, 0.05f, true, cell, Blocks.Stone));
            Assert.IsTrue(dig.Spent);
            Assert.AreEqual(0f, dig.Progress);
        }

        [Test]
        public void CrackStageProgression()
        {
            Assert.AreEqual(-1, DigSession.CrackStage(0f));
            Assert.AreEqual(0, DigSession.CrackStage(0.01f));
            Assert.AreEqual(2, DigSession.CrackStage(0.25f));
            Assert.AreEqual(5, DigSession.CrackStage(0.55f));
            Assert.AreEqual(9, DigSession.CrackStage(0.99f));
            Assert.AreEqual(9, DigSession.CrackStage(1f));
        }

        [Test]
        public void OneBlockPerHoldSweepBreaksNothingMore()
        {
            var dig = new DigSession();
            var a = new Vector3Int(0, 10, 0);
            // Soft block breaks after its 0.25s dig.
            Step(dig, 0.1f, true, a, Blocks.Dirt);
            Assert.AreEqual(DigSession.Event.Broke,
                Step(dig, 0.2f, true, a, Blocks.Dirt));
            // Keep holding and sweep across neighbours (touch
            // locked or desktop retarget): zero extra breaks.
            int extra = 0;
            for (int i = 1; i <= 5; i++)
            {
                var cell = new Vector3Int(i, 10, 0);
                if (Step(dig, 1f, true, cell, Blocks.Dirt,
                         lockTarget: true) == DigSession.Event.Broke)
                    extra++;
                if (Step(dig, 1f, true, cell, Blocks.Dirt,
                         lockTarget: false) == DigSession.Event.Broke)
                    extra++;
            }
            Assert.AreEqual(0, extra,
                "sweep after break digs nothing until re-hold");
            // Release + re-hold digs the next block.
            Step(dig, 0.016f, false, a, Blocks.Dirt);
            Assert.IsFalse(dig.Spent);
            Step(dig, 0.1f, true, a, Blocks.Dirt);
            Assert.AreEqual(DigSession.Event.Broke,
                Step(dig, 0.2f, true, a, Blocks.Dirt));
        }

        [Test]
        public void ReleaseCancelsDigProgressResets()
        {
            var dig = new DigSession();
            var cell = new Vector3Int(1, 10, 1);
            Step(dig, 0.4f, true, cell, Blocks.Stone);
            Assert.AreEqual(0.5f, dig.Progress, 0.01f);
            Step(dig, 0.016f, false, cell, Blocks.Stone);
            Assert.IsFalse(dig.Digging);
            Assert.AreEqual(0f, dig.Progress);
            // Re-hold starts from zero, not where it left off.
            Step(dig, 0.016f, true, cell, Blocks.Stone);
            Assert.Less(dig.Progress, 0.1f);
        }

        [Test]
        public void DriftKeepsDiggingLockedTarget()
        {
            // Touch lock: ray target wandering to neighbours
            // (finger drift) keeps progress on the locked cell.
            var dig = new DigSession();
            var locked = new Vector3Int(5, 10, 5);
            Step(dig, 0.2f, true, locked, Blocks.Cobble);
            float before = dig.Progress;
            Step(dig, 0.2f, true, new Vector3Int(6, 10, 5),
                 Blocks.Dirt, lockTarget: true);
            Assert.AreEqual(locked, dig.Target);
            Assert.AreEqual(Blocks.Cobble, dig.BlockId);
            Assert.Greater(dig.Progress, before,
                "drift does not reset progress");
            Assert.AreEqual(DigSession.Event.Broke,
                Step(dig, 0.5f, true, new Vector3Int(4, 10, 5),
                     Blocks.Dirt, lockTarget: true));
            Assert.AreEqual(locked, dig.Target,
                "the locked block is the one that breaks");
        }

        [Test]
        public void DesktopRetargetRestartsProgress()
        {
            var dig = new DigSession();
            Step(dig, 0.4f, true, new Vector3Int(0, 10, 0),
                 Blocks.Stone, lockTarget: false);
            Assert.AreEqual(0.5f, dig.Progress, 0.01f);
            Step(dig, 0.016f, true, new Vector3Int(1, 10, 0),
                 Blocks.Stone, lockTarget: false);
            Assert.Less(dig.Progress, 0.1f,
                "aiming at a new block restarts the dig");
        }

        [Test]
        public void BedrockLayerNeverBreaksAndConsumesHold()
        {
            var dig = new DigSession();
            var bedrock = new Vector3Int(0, 0, 0);
            Assert.AreEqual(DigSession.Event.None,
                Step(dig, 5f, true, bedrock, Blocks.Stone));
            Assert.IsFalse(dig.Digging);
            Assert.IsTrue(dig.Spent, "hold consumed by bedrock");
            // Sweeping up to a real block in same hold: nothing.
            Assert.AreEqual(DigSession.Event.None,
                Step(dig, 5f, true, new Vector3Int(0, 1, 0),
                     Blocks.Dirt, lockTarget: false));
            Step(dig, 0.016f, false, bedrock, Blocks.Stone);
            Step(dig, 0.1f, true, new Vector3Int(0, 1, 0),
                 Blocks.Dirt);
            Assert.IsTrue(dig.Digging, "re-hold digs normally");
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
        public void SweepWithinDriftRadiusStaysMiningOneTarget()
        {
            // Hold + drift/sweep inside the radius: mining
            // stays engaged (drift protection) — but the dig
            // session stays locked on its one block; sweeping
            // cannot chain-break (Option B).
            var pos = new Vector2(W * 0.60f, H * 0.55f);
            EngageMining(pos);
            foreach (float dx in new[] { 15f, 30f, 45f })
            {
                Send(S(1, TouchSamplePhase.Moved,
                       pos + new Vector2(dx, 0)));
                Assert.IsTrue(TouchState.Mining,
                    $"drift dx={dx} still mining");
            }
            Send(S(1, TouchSamplePhase.Ended, pos));
            Assert.IsFalse(TouchState.Mining);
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
