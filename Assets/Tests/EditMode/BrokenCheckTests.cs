using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>Loop 6 adversarial broken-check regressions.</summary>
    public sealed class BrokenCheckTests
    {
        private string _root;
        private ProfileStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(),
                                 "gec-broken-" + Guid.NewGuid().ToString("N"));
            _store = new ProfileStore(_root);
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(_root, true); } catch { }
        }

        [Test]
        public void ExportWithQuarantinedFileStillImports()
        {
            ProfileInfo p = _store.CreateProfile("Wade");
            WorldInfo w = _store.CreateWorld(p.id, "Home", "1");
            string slot = _store.EnsureSlot(p.id, w.id, "slot1");
            _store.SaveSlot(p.id, w, slot, p.name, new SlotSaveData());
            // Stray quarantined file inside the profile tree.
            File.WriteAllText(Path.Combine(_store.UserDir(p.id),
                "settings.json.corrupt-20260101000000"), "junk");
            byte[] zip = _store.ExportProfileBytes(p.id);
            Assert.IsNotNull(zip);
            ProfileInfo imported = _store.ImportProfileBytes(zip);
            Assert.IsNotNull(imported, _store.LastError);
        }

        [Test]
        public void NonFinitePlayerStateIsSanitized()
        {
            ProfileInfo p = _store.CreateProfile("Wade");
            WorldInfo w = _store.CreateWorld(p.id, "Home", "1");
            string slot = _store.EnsureSlot(p.id, w.id, "slot1");
            string dir = _store.SlotDir(p.id, w.id, slot);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "player.json"),
                "{\"x\":1,\"y\":40,\"z\":1,\"yaw\":1e999,\"pitch\":-1e999," +
                "\"selectedSlot\":99,\"timeOfDay\":1e999,\"hasState\":true}");
            SlotSaveData data = _store.LoadSlot(p.id, w.id, slot);
            Assert.IsFalse(float.IsNaN(data.Player.yaw) ||
                           float.IsInfinity(data.Player.yaw));
            Assert.GreaterOrEqual(data.Player.pitch, -89f);
            Assert.LessOrEqual(data.Player.timeOfDay, 1f);
            Assert.LessOrEqual(data.Player.selectedSlot, 9);
        }

        [Test]
        public void DuplicateIdsInIndexAreDeduped()
        {
            ProfileInfo p = _store.CreateProfile("Wade");
            string path = Path.Combine(_root, "profiles.json");
            File.WriteAllText(path,
                "{\"profiles\":[{\"id\":\"" + p.id + "\",\"name\":\"A\"}," +
                "{\"id\":\"" + p.id + "\",\"name\":\"B\"}]}");
            Assert.AreEqual(1, _store.ListProfiles().Count);
        }

        [Test]
        public void RebindConflictIsRejected()
        {
            var settings = new GameSettings();
            // Default forward spec conflicts with jump rebind.
            string forward = Bindings.EffectiveSpecs(settings, "move_forward")[0];
            Assert.IsFalse(Bindings.Rebind(settings, "jump", forward));
            Assert.AreEqual("move_forward",
                Bindings.ConflictingAction(settings, "jump", forward));
            Assert.IsTrue(Bindings.Rebind(settings, "jump", "key:F13"));
        }

        [Test]
        public void NameCapDoesNotSplitSurrogatePair()
        {
            string raw = new string('a', 39) + "\U0001F600" + "tail";
            string name = ProfileStore.CleanDisplayName(raw, "Player");
            Assert.IsFalse(char.IsHighSurrogate(name[name.Length - 1]));
            string capped = ProfileStore.CapText(
                new string('b', 63) + "\U0001F600", 64);
            Assert.IsFalse(char.IsHighSurrogate(capped[capped.Length - 1]));
        }

        [Test]
        public void FutureVersionImportIsRejected()
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream,
                           ZipArchiveMode.Create, true))
                {
                    ZipArchiveEntry e = zip.CreateEntry("manifest.json");
                    using (Stream s = e.Open())
                    {
                        byte[] b = Encoding.UTF8.GetBytes(
                            "{\"format\":\"goodenoughcraft-profile\"," +
                            "\"version\":999,\"userName\":\"Future\"}");
                        s.Write(b, 0, b.Length);
                    }
                }
                Assert.IsNull(_store.ImportProfileBytes(stream.ToArray()));
                StringAssert.Contains("newer version", _store.LastError);
            }
        }

        [Test]
        public void SettingsValidateNonFiniteAndHuge()
        {
            var s = new GameSettings
            {
                musicVolume = float.NaN,
                sfxVolume = float.PositiveInfinity,
                mouseSensitivity = 1e30f,
                mouseSensitivitySet = true,
                touchSensitivity = -5f,
                touchSensitivitySet = true,
                syncFolder = new string('x', 5000),
            };
            s.Validate();
            Assert.AreEqual(0.7f, s.musicVolume);
            Assert.AreEqual(0.9f, s.sfxVolume);
            Assert.LessOrEqual(s.mouseSensitivity, 0.4f);
            Assert.GreaterOrEqual(s.touchSensitivity, 0.02f);
            Assert.LessOrEqual(s.syncFolder.Length, 1024);
        }

        [Test]
        public void EmptyAndHugeNamesFallBackOrCap()
        {
            Assert.AreEqual("Player",
                ProfileStore.CleanDisplayName("   ", "Player"));
            Assert.AreEqual("Player",
                ProfileStore.CleanDisplayName(null, "Player"));
            string huge = ProfileStore.CleanDisplayName(
                new string('x', 10000), "Player");
            Assert.LessOrEqual(huge.Length, ProfileStore.MaxNameLength);
            Assert.AreEqual("etc", ProfileStore.SanitizeSlotName("../../etc"));
            Assert.AreEqual("slot", ProfileStore.SanitizeSlotName(""));
        }

        [Test]
        public void FlyCeilingIsAboveWorldHeight()
        {
            Assert.Greater(PlayerController.MaxFlyHeight,
                           TerrainGenerator.WorldHeight);
            Assert.Less(PlayerController.MaxFlyHeight,
                        TerrainGenerator.WorldHeight + 64f);
        }
    }
}
