using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Loop 6 deferral decisions (Wade 2026-12-17):
    /// world border, file-picker validation, flashlight shadow
    /// tiers. Signing is CI-verified (fingerprint checks).</summary>
    public sealed class Loop6DecisionsTests
    {
        [Test]
        public void BorderClampsBothAxes()
        {
            Vector3 p = WorldBorder.ClampPosition(
                new Vector3(45000f, 40f, -45000f));
            Assert.AreEqual(WorldBorder.Limit - 0.4f, p.x, 0.001f);
            Assert.AreEqual(-WorldBorder.Limit + 0.4f, p.z, 0.001f);
            Assert.AreEqual(40f, p.y, 0.001f);
            Vector3 inside = new Vector3(100f, 40f, -100f);
            Assert.AreEqual(inside, WorldBorder.ClampPosition(inside));
        }

        [Test]
        public void BorderCellAllowance()
        {
            Assert.IsTrue(WorldBorder.IsCellAllowed(29999, -30000));
            Assert.IsTrue(WorldBorder.IsCellAllowed(0, 0));
            Assert.IsFalse(WorldBorder.IsCellAllowed(30000, 0));
            Assert.IsFalse(WorldBorder.IsCellAllowed(0, -30001));
            Assert.IsFalse(WorldBorder.IsCellAllowed(-30001, 0));
        }

        [Test]
        public void BorderVisibilityRange()
        {
            Assert.IsFalse(WorldBorder.NearBorder(Vector3.zero));
            Assert.IsTrue(WorldBorder.NearBorder(
                new Vector3(WorldBorder.Limit - 10f, 40f, 0f)));
            Assert.IsTrue(WorldBorder.NearBorder(
                new Vector3(0f, 40f, -WorldBorder.Limit + 10f)));
        }

        [Test]
        public void PickerValidationRejectsBadExtensionAndMissing()
        {
            string dir = Path.Combine(Path.GetTempPath(),
                "gec-picker-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string zip = Path.Combine(dir, "profile.zip");
                File.WriteAllBytes(zip, new byte[16]);
                Assert.IsNull(FilePicker.ValidatePickedFile(
                    zip, new[] { ".zip" }, 1024));
                Assert.IsNotNull(FilePicker.ValidatePickedFile(
                    zip, new[] { ".mp3" }, 1024));
                Assert.IsNotNull(FilePicker.ValidatePickedFile(
                    Path.Combine(dir, "nope.zip"),
                    new[] { ".zip" }, 1024));
                Assert.IsNotNull(FilePicker.ValidatePickedFile(
                    zip, new[] { ".zip" }, 8)); // over size cap
                Assert.IsNotNull(FilePicker.ValidatePickedFile(
                    "", new[] { ".zip" }, 1024));
                Assert.IsNotNull(FilePicker.ValidatePickedFile(
                    new string('a', 2000) + ".zip",
                    new[] { ".zip" }, 1024));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void FlashlightShadowTierGate()
        {
            Assert.IsTrue(
                RenderQuality.ProfileFor("high").FlashlightShadow);
            Assert.IsTrue(
                RenderQuality.ProfileFor("balanced").FlashlightShadow);
            Assert.IsFalse(
                RenderQuality.ProfileFor("low").FlashlightShadow);
            Assert.Greater(
                RenderQuality.ProfileFor("high")
                    .FlashlightShadowResolution,
                RenderQuality.ProfileFor("balanced")
                    .FlashlightShadowResolution);
        }
    }
}
