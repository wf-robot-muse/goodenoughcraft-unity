using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Round A Minecraft feel (Wade 2026-12-24):
    /// creative inventory, pick-block, sneak, third person,
    /// hold-repeat placing, coordinates/time. Digging and
    /// reach stay locked.</summary>
    public sealed class RoundATests
    {
        [Test]
        public void InventoryCategoriesCoverAllPlaceable()
        {
            foreach (byte id in Blocks.AllPlaceable)
            {
                Assert.IsTrue(Blocks.IsPlaceable(id), Blocks.Name(id));
                Assert.Contains(Blocks.Category(id),
                    new List<string>(Blocks.Categories));
            }
            Assert.AreEqual(Blocks.AllPlaceable.Length,
                Blocks.Filter("All", "").Count);
            Assert.IsTrue(Blocks.Filter("Ores", "")
                .Contains(Blocks.GoldOre));
            Assert.IsFalse(Blocks.Filter("Ores", "")
                .Contains(Blocks.Grass));
        }

        [Test]
        public void InventorySearchFiltersAndCaps()
        {
            Assert.IsTrue(Blocks.Filter("All", "cobble")
                .Contains(Blocks.Cobble));
            Assert.IsTrue(Blocks.Filter("All", "ORE").Count >= 3);
            Assert.AreEqual(0, Blocks.Filter("All", "zzzz").Count);
            // Oversized search input is capped, never throws.
            Assert.DoesNotThrow(() =>
                Blocks.Filter("All", new string('x', 5000)));
            Assert.DoesNotThrow(() => Blocks.Filter(null, null));
        }

        [Test]
        public void HotbarAssignmentPersistsPerProfileSettings()
        {
            var s = new GameSettings();
            s.Validate();
            Assert.AreEqual(10, s.hotbarBlocks.Count);
            s.hotbarBlocks[3] = Blocks.GoldOre;
            s.Validate();
            Assert.AreEqual(Blocks.GoldOre, Blocks.HotbarBlock(s, 3));
            // Other slots keep defaults; slot count stays 10.
            Assert.AreEqual(Blocks.Grass, Blocks.HotbarBlock(s, 0));
            Assert.AreEqual(10, Blocks.HotbarSlots);
        }

        [Test]
        public void HotbarValidationRepairsGarbage()
        {
            var s = new GameSettings
            {
                hotbarBlocks = new List<int> { 999, -5, 0 },
            };
            s.Validate();
            Assert.AreEqual(10, s.hotbarBlocks.Count);
            for (int i = 0; i < 10; i++)
                Assert.IsTrue(Blocks.IsPlaceable(
                    Blocks.HotbarBlock(s, i)), "slot " + i);
            var huge = new GameSettings
            {
                hotbarBlocks = new List<int>(new int[500]),
            };
            huge.Validate();
            Assert.AreEqual(10, huge.hotbarBlocks.Count);
        }

        [Test]
        public void NewActionsHaveMinecraftDefaults()
        {
            var s = new GameSettings();
            s.Validate();
            Assert.Contains("key:LeftShift",
                Bindings.EffectiveSpecs(s, "sneak"));
            Assert.Contains("key:LeftCtrl",
                Bindings.EffectiveSpecs(s, "sprint"));
            Assert.IsFalse(Bindings.EffectiveSpecs(s, "sprint")
                .Contains("key:LeftShift"));
            Assert.Contains("key:E",
                Bindings.EffectiveSpecs(s, "inventory"));
            Assert.Contains("mouse:Middle",
                Bindings.EffectiveSpecs(s, "pick_block"));
            Assert.Contains("key:F5",
                Bindings.EffectiveSpecs(s, "camera_toggle"));
        }

        [Test]
        public void LegacyShiftSprintMigratesToSneak()
        {
            var s = new GameSettings
            {
                bindingsVersion = 0,
                bindings = new List<BindingEntry>
                {
                    new BindingEntry
                    {
                        action = "sprint",
                        specs = new List<string>
                            { "key:LeftShift", "pad:LeftStick" },
                    },
                },
            };
            s.Validate();
            Assert.AreEqual(2, s.bindingsVersion);
            Assert.IsFalse(Bindings.EffectiveSpecs(s, "sprint")
                .Contains("key:LeftShift"));
            Assert.Contains("key:LeftShift",
                Bindings.EffectiveSpecs(s, "sneak"));
            // Pad sprint survives the migration.
            Assert.Contains("pad:LeftStick",
                Bindings.EffectiveSpecs(s, "sprint"));
            // Idempotent: a second validate changes nothing.
            s.Validate();
            Assert.Contains("key:LeftShift",
                Bindings.EffectiveSpecs(s, "sneak"));
        }

        [Test]
        public void SneakFlyDownSharingIsNotAConflict()
        {
            var s = new GameSettings();
            s.Validate();
            Assert.IsNull(Bindings.ConflictingAction(
                s, "sneak", "key:LeftShift"));
            Assert.IsNotNull(Bindings.ConflictingAction(
                s, "sneak", "key:W"));
        }

        [Test]
        public void SneakConstantsMinecraftLike()
        {
            Assert.Less(PlayerController.SneakSpeed,
                        PlayerController.WalkSpeed);
            Assert.AreEqual(1.31f, PlayerController.SneakSpeed, 0.05f);
            Assert.Less(PlayerController.SneakEyeHeight,
                        PlayerController.EyeHeight);
        }

        [Test]
        public void EdgeGuardCancelsMovementOffLedge()
        {
            // Ground supports x < 5 only.
            bool Supported(Vector3 c) => c.x < 5f;
            Vector3 pos = new Vector3(4.8f, 10f, 0f);
            Vector3 v = PlayerController.EdgeGuardCore(
                pos, new Vector3(2f, 0f, 0f), 0.1f, Supported);
            Assert.AreEqual(0f, v.x, 0.001f,
                "sneak must not walk off the edge");
            // Movement along the edge still works.
            Vector3 v2 = PlayerController.EdgeGuardCore(
                pos, new Vector3(0f, 0f, 2f), 0.1f, Supported);
            Assert.AreEqual(2f, v2.z, 0.001f);
            // Fully supported: untouched.
            Vector3 v3 = PlayerController.EdgeGuardCore(
                new Vector3(0f, 10f, 0f),
                new Vector3(2f, 0f, 2f), 0.1f, Supported);
            Assert.AreEqual(2f, v3.x, 0.001f);
        }

        [Test]
        public void CameraModeCyclesFirstBackFront()
        {
            var m = PlayerController.CameraMode.First;
            m = PlayerController.NextCameraMode(m);
            Assert.AreEqual(PlayerController.CameraMode.ThirdBack, m);
            m = PlayerController.NextCameraMode(m);
            Assert.AreEqual(PlayerController.CameraMode.ThirdFront, m);
            m = PlayerController.NextCameraMode(m);
            Assert.AreEqual(PlayerController.CameraMode.First, m);
        }

        [Test]
        public void CameraPullInAvoidsClipping()
        {
            Assert.AreEqual(4f,
                PlayerController.CameraDistance(4f, -1f), 0.001f);
            Assert.AreEqual(1.7f,
                PlayerController.CameraDistance(4f, 2f), 0.001f);
            Assert.AreEqual(0.3f,
                PlayerController.CameraDistance(4f, 0.4f), 0.001f);
        }

        [Test]
        public void PlaceRepeatIsMinecraftRateDiggingUnchanged()
        {
            Assert.LessOrEqual(BlockInteractor.PlaceRepeatSeconds, 0.20f);
            Assert.GreaterOrEqual(BlockInteractor.PlaceRepeatSeconds, 0.15f);
            // Locked: intentional dig times + reach.
            Assert.AreEqual(0.8f, Blocks.DigSeconds(Blocks.Stone), 0.001f);
            Assert.AreEqual(0.25f, Blocks.DigSeconds(Blocks.Grass), 0.001f);
            Assert.AreEqual(8f, PlayerController.Reach, 0.001f);
            Assert.AreEqual(0.06f,
                GameSettings.DefaultTouchSensitivity, 0.001f);
        }

        [Test]
        public void CoordinatesFormatShowsXyzAndSeed()
        {
            string text = GrayboxHud.FormatCoordinates(
                new Vector3(12.7f, 64.2f, -3.1f), 20261107);
            StringAssert.Contains("12 / 64 / -4", text);
            StringAssert.Contains("20261107", text);
        }

        [Test]
        public void TouchButtonsMirrorLeftHanded()
        {
            foreach (string name in new[]
                     { "sneak", "pick", "camera", "inventory" })
            {
                Rect right = TouchControls.ButtonRect(
                    name, 844, 390, false);
                Rect left = TouchControls.ButtonRect(
                    name, 844, 390, true);
                Assert.Greater(right.width, 40f, name);
                Assert.AreNotEqual(right.x, left.x, name +
                    " must mirror for left-handed");
                // On screen at phone landscape.
                Assert.GreaterOrEqual(right.x, 0f, name);
                Assert.LessOrEqual(right.xMax, 844f, name);
                Assert.GreaterOrEqual(right.y, 0f, name);
                Assert.LessOrEqual(right.yMax, 390f, name);
            }
        }

        [Test]
        public void VersionIs020()
        {
            Assert.AreEqual("0.2.0", ProfileStore.GameVersion);
        }
    }
}
