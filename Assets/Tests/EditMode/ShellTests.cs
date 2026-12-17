using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    public sealed class ShellTests
    {
        private string _root;
        private ProfileStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(),
                                 "gec-tests-" + Guid.NewGuid().ToString("N"));
            _store = new ProfileStore(_root);
            TerrainGenerator.WorldSeed = TerrainGenerator.Seed;
        }

        [TearDown]
        public void TearDown()
        {
            TerrainGenerator.WorldSeed = TerrainGenerator.Seed;
            try { Directory.Delete(_root, true); } catch { }
        }

        [Test]
        public void ProfileWorldSlotCrud()
        {
            ProfileInfo profile = _store.CreateProfile("  Wade  ");
            Assert.AreEqual("Wade", profile.name);
            Assert.IsTrue(ProfileStore.IsSafeId(profile.id));

            WorldInfo world = _store.CreateWorld(profile.id, "Home", "12345");
            Assert.AreEqual(12345, world.seed);
            WorldInfo textWorld = _store.CreateWorld(profile.id, "Text", "hello");
            Assert.AreEqual(
                ProfileStore.ParseSeed("hello", out _), textWorld.seed);
            Assert.AreNotEqual(world.id, textWorld.id);

            string slot = _store.EnsureSlot(profile.id, world.id, "my slot!");
            Assert.AreEqual("my_slot", slot);
            Assert.Contains(slot, _store.ListSlots(profile.id, world.id));

            Assert.IsTrue(_store.RenameProfile(profile.id, "Wade F"));
            Assert.AreEqual("Wade F", _store.FindProfile(profile.id).name);

            _store.DeleteSlot(profile.id, world.id, slot);
            Assert.IsEmpty(_store.ListSlots(profile.id, world.id));

            _store.DeleteWorld(profile.id, world.id);
            Assert.AreEqual(1, _store.ListWorlds(profile.id).Count);

            _store.DeleteProfile(profile.id);
            Assert.IsEmpty(_store.ListProfiles());
            Assert.IsFalse(Directory.Exists(_store.UserDir(profile.id)));
        }

        [Test]
        public void NamesAndIdsAreSanitized()
        {
            ProfileInfo profile = _store.CreateProfile(
                "../../etc/passwd\0" + new string('a', 100));
            Assert.LessOrEqual(profile.name.Length, ProfileStore.MaxNameLength);
            Assert.IsFalse(profile.name.Contains("\0"));
            Assert.AreEqual("slot", ProfileStore.SanitizeSlotName("../.."));
            Assert.AreEqual("a_b", ProfileStore.SanitizeSlotName("a b"));
            Assert.IsFalse(ProfileStore.IsSafeId("../evil"));
            Assert.IsFalse(ProfileStore.IsSafeId("UPPER"));
            Assert.IsTrue(ProfileStore.IsSafeId(profile.id));
        }

        [Test]
        public void SaveLoadRoundTripPreservesEditsAndPlayer()
        {
            ProfileInfo profile = _store.CreateProfile("Saver");
            WorldInfo world = _store.CreateWorld(profile.id, "W", "777");
            string slot = _store.EnsureSlot(profile.id, world.id, "slot1");

            var data = new SlotSaveData
            {
                Edits = new List<BlockEdit>
                {
                    new BlockEdit { x = 3, y = 30, z = -2, id = Blocks.Brick },
                    new BlockEdit { x = 4, y = 30, z = -2, id = Blocks.Air },
                },
                Player = new PlayerState
                {
                    x = 10.5f, y = 33f, z = -4.5f, yaw = 123f, pitch = -20f,
                    selectedSlot = 4, timeOfDay = 0.8f,
                    flashlight = true, flying = true, hasState = true,
                },
            };
            Assert.IsTrue(_store.SaveSlot(profile.id, world, slot,
                                          profile.name, data));
            Assert.IsTrue(File.Exists(Path.Combine(
                _store.SlotDir(profile.id, world.id, slot), "manifest.json")));

            SlotSaveData loaded = _store.LoadSlot(profile.id, world.id, slot);
            Assert.AreEqual(2, loaded.Edits.Count);
            Assert.AreEqual(Blocks.Brick, loaded.Edits[0].id);
            Assert.AreEqual(10.5f, loaded.Player.x);
            Assert.AreEqual(123f, loaded.Player.yaw);
            Assert.AreEqual(4, loaded.Player.selectedSlot);
            Assert.AreEqual(0.8f, loaded.Player.timeOfDay, 0.001f);
            Assert.IsTrue(loaded.Player.flashlight);
            Assert.IsTrue(loaded.Player.flying);
            Assert.IsTrue(loaded.Player.hasState);

            // Edits apply to a fresh world (the resume path).
            TerrainGenerator.WorldSeed = world.seed;
            var worldData = new WorldData();
            worldData.ImportEdits(loaded.Edits);
            worldData.EnsureChunk(WorldData.ChunkCoordOf(3, -2));
            Assert.AreEqual(Blocks.Brick, worldData.GetBlock(3, 30, -2));
        }

        [Test]
        public void CorruptSaveDegradesWithErrorNotCrash()
        {
            ProfileInfo profile = _store.CreateProfile("Corrupt");
            WorldInfo world = _store.CreateWorld(profile.id, "W", "1");
            string slot = _store.EnsureSlot(profile.id, world.id, "slot1");
            string dir = _store.SlotDir(profile.id, world.id, slot);
            File.WriteAllText(Path.Combine(dir, "edits.json"), "{not json!!");
            File.WriteAllText(Path.Combine(dir, "player.json"), "][");
            SlotSaveData loaded = _store.LoadSlot(profile.id, world.id, slot);
            Assert.IsNotNull(loaded);
            Assert.IsEmpty(loaded.Edits);
            Assert.IsFalse(loaded.Player.hasState);
            Assert.IsNotEmpty(_store.LastError);

            File.WriteAllText(Path.Combine(_root, "profiles.json"), "garbage");
            Assert.IsEmpty(_store.ListProfiles());
        }

        [Test]
        public void SettingsPersistPerProfile()
        {
            ProfileInfo a = _store.CreateProfile("A");
            ProfileInfo b = _store.CreateProfile("B");
            GameSettings settings = _store.LoadSettings(a.id);
            settings.dayNightCycle = true;
            settings.leftHanded = true;
            settings.menuTextScale = 1.3f;
            Assert.IsTrue(_store.SaveSettings(a.id, settings));

            GameSettings reloaded = _store.LoadSettings(a.id);
            Assert.IsTrue(reloaded.dayNightCycle);
            Assert.IsTrue(reloaded.leftHanded);
            Assert.AreEqual(1.3f, reloaded.menuTextScale, 0.001f);
            Assert.IsFalse(_store.LoadSettings(b.id).dayNightCycle);
        }

        [Test]
        public void RemapPersistsAndStripProtectionRepairs()
        {
            var settings = new GameSettings();
            // Rebind jump to a keyboard key only: gamepad default returns.
            Bindings.Rebind(settings, "jump", "key:J");
            List<string> effective = Bindings.EffectiveSpecs(settings, "jump");
            Assert.Contains("key:J", effective);
            Assert.Contains("pad:South", effective);

            // Rebind mine to pad only: mouse default returns.
            Bindings.Rebind(settings, "mine", "pad:RightTrigger");
            effective = Bindings.EffectiveSpecs(settings, "mine");
            Assert.Contains("mouse:Left", effective);
            Assert.Contains("pad:RightTrigger", effective);

            // Invalid specs are rejected; defaults stay.
            Bindings.Rebind(settings, "place", "key:NotAKey");
            Assert.Contains("mouse:Right",
                            Bindings.EffectiveSpecs(settings, "place"));

            // Round-trip through profile settings storage.
            ProfileInfo profile = _store.CreateProfile("Binder");
            Assert.IsTrue(_store.SaveSettings(profile.id, settings));
            GameSettings loaded = _store.LoadSettings(profile.id);
            Assert.Contains("key:J", Bindings.EffectiveSpecs(loaded, "jump"));

            Bindings.ResetAll(loaded);
            Assert.Contains("key:Space",
                            Bindings.EffectiveSpecs(loaded, "jump"));
        }

        [Test]
        public void ExportImportRoundTripLandsAsNewProfile()
        {
            ProfileInfo profile = _store.CreateProfile("Exporter");
            WorldInfo world = _store.CreateWorld(profile.id, "Home", "4242");
            string slot = _store.EnsureSlot(profile.id, world.id, "slot1");
            _store.SaveSlot(profile.id, world, slot, profile.name,
                new SlotSaveData
                {
                    Edits = new List<BlockEdit>
                    {
                        new BlockEdit { x = 1, y = 31, z = 1, id = Blocks.Glass },
                    },
                    Player = new PlayerState { hasState = true, x = 1, y = 32, z = 1 },
                });

            byte[] zip = _store.ExportProfileBytes(profile.id);
            Assert.IsNotNull(zip);
            ProfileInfo imported = _store.ImportProfileBytes(zip);
            Assert.IsNotNull(imported, _store.LastError);
            Assert.AreNotEqual(profile.id, imported.id);
            Assert.AreEqual("Exporter (imported)", imported.name);
            List<WorldInfo> worlds = _store.ListWorlds(imported.id);
            Assert.AreEqual(1, worlds.Count);
            Assert.AreEqual(4242, worlds[0].seed);
            SlotSaveData loaded = _store.LoadSlot(imported.id, worlds[0].id, "slot1");
            Assert.AreEqual(1, loaded.Edits.Count);
            Assert.AreEqual(Blocks.Glass, loaded.Edits[0].id);
            // Original untouched.
            Assert.AreEqual(2, _store.ListProfiles().Count);
        }

        [Test]
        public void ImportRejectsTraversalAndForeignZips()
        {
            byte[] evil = MakeZip(new Dictionary<string, string>
            {
                ["manifest.json"] =
                    "{\"format\":\"goodenoughcraft-profile\",\"userName\":\"Evil\"}",
                ["../escape.json"] = "{}",
            });
            Assert.IsNull(_store.ImportProfileBytes(evil));
            Assert.IsEmpty(_store.ListProfiles());
            Assert.IsFalse(File.Exists(Path.Combine(_root, "escape.json")));

            byte[] foreign = MakeZip(new Dictionary<string, string>
            {
                ["hello.txt"] = "hi",
            });
            Assert.IsNull(_store.ImportProfileBytes(foreign));
            Assert.IsEmpty(_store.ListProfiles());
        }

        private static byte[] MakeZip(Dictionary<string, string> entries)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                    foreach (KeyValuePair<string, string> pair in entries)
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(pair.Key);
                        using (Stream s = entry.Open())
                        {
                            byte[] bytes = Encoding.UTF8.GetBytes(pair.Value);
                            s.Write(bytes, 0, bytes.Length);
                        }
                    }
                return stream.ToArray();
            }
        }

        [Test]
        public void CavesActuallyExistUnderground()
        {
            // Godot lesson: sample many underground cells; a threshold
            // near the noise peak would carve almost nothing.
            int caveCells = 0;
            int stoneCells = 0;
            for (int chunkX = -2; chunkX <= 2; chunkX++)
            for (int chunkZ = -2; chunkZ <= 2; chunkZ++)
            {
                byte[] blocks = TerrainGenerator.GenerateChunk(chunkX, chunkZ);
                for (int lx = 0; lx < TerrainGenerator.ChunkSize; lx++)
                for (int lz = 0; lz < TerrainGenerator.ChunkSize; lz++)
                {
                    int x = chunkX * TerrainGenerator.ChunkSize + lx;
                    int z = chunkZ * TerrainGenerator.ChunkSize + lz;
                    int surface = TerrainGenerator.SurfaceHeight(x, z);
                    for (int y = 3; y < surface - 3; y++)
                    {
                        byte id = blocks[TerrainGenerator.Index(lx, y, lz)];
                        if (id == Blocks.Air) caveCells++;
                        else stoneCells++;
                    }
                }
            }
            Assert.Greater(stoneCells, 10000);
            Assert.Greater(caveCells, 200,
                $"Only {caveCells} cave cells carved; threshold too high?");
            Assert.Less(caveCells, stoneCells); // not hollow either
        }

        [Test]
        public void BlockTableDigTimesOptionB()
        {
            // 16 block types + air; dig times are Wade's
            // intentional Option B values (2026-12-17).
            var expected = new Dictionary<byte, float>
            {
                [Blocks.Grass] = 0.25f, [Blocks.Stone] = 0.8f,
                [Blocks.Dirt] = 0.25f, [Blocks.Cobble] = 0.8f,
                [Blocks.Log] = 0.4f, [Blocks.Planks] = 0.4f,
                [Blocks.Leaves] = 0.25f, [Blocks.Sand] = 0.25f,
                [Blocks.Brick] = 0.8f, [Blocks.CoalOre] = 0.8f,
                [Blocks.IronOre] = 0.8f, [Blocks.GoldOre] = 0.8f,
                [Blocks.SnowGrass] = 0.25f, [Blocks.Glass] = 0.15f,
                [Blocks.Cactus] = 0.25f,
            };
            Assert.AreEqual(15, expected.Count);
            foreach (KeyValuePair<byte, float> pair in expected)
            {
                Assert.AreEqual(pair.Value, Blocks.DigSeconds(pair.Key),
                                Blocks.Name(pair.Key));
                Assert.AreNotEqual("Air", Blocks.Name(pair.Key));
            }
            Assert.AreEqual("Water", Blocks.Name(Blocks.Water));
            Assert.IsTrue(float.IsPositiveInfinity(
                Blocks.DigSeconds(Blocks.Water)));
            Assert.AreEqual(10, Blocks.Hotbar.Length);
            Assert.AreEqual(Blocks.Grass, Blocks.Hotbar[0]);
            Assert.AreEqual(Blocks.Glass, Blocks.Hotbar[9]);
        }

        [Test]
        public void SeedChangesTerrain()
        {
            TerrainGenerator.WorldSeed = 111;
            byte[] a = TerrainGenerator.GenerateChunk(0, 0);
            TerrainGenerator.WorldSeed = 222;
            byte[] b = TerrainGenerator.GenerateChunk(0, 0);
            CollectionAssert.AreNotEqual(a, b);
            TerrainGenerator.WorldSeed = TerrainGenerator.Seed;
        }

        [Test]
        public void CorruptIndexIsQuarantinedNotOverwritten()
        {
            ProfileInfo profile = _store.CreateProfile("Keeper");
            string profilesPath = Path.Combine(_root, "profiles.json");
            File.WriteAllText(profilesPath, "{corrupt!!");
            Assert.IsEmpty(_store.ListProfiles());
            // Creating a profile must preserve the corrupt index as a
            // .corrupt backup instead of overwriting it (which would
            // orphan every existing user directory).
            ProfileInfo created = _store.CreateProfile("New");
            Assert.IsNotNull(created);
            string[] backups = Directory.GetFiles(
                _root, "profiles.json.corrupt-*");
            Assert.AreEqual(1, backups.Length);
            Assert.AreEqual("{corrupt!!", File.ReadAllText(backups[0]));
            Assert.AreEqual(1, _store.ListProfiles().Count);
            Assert.IsTrue(Directory.Exists(_store.UserDir(profile.id)));
        }

        [Test]
        public void CorruptSlotFilesAreQuarantinedBeforeSave()
        {
            ProfileInfo profile = _store.CreateProfile("Slotty");
            WorldInfo world = _store.CreateWorld(profile.id, "W", "9");
            string slot = _store.EnsureSlot(profile.id, world.id, "slot1");
            string dir = _store.SlotDir(profile.id, world.id, slot);
            File.WriteAllText(Path.Combine(dir, "edits.json"), "broken");
            SlotSaveData loaded = _store.LoadSlot(profile.id, world.id, slot);
            Assert.IsTrue(loaded.LoadFailed);
            Assert.IsTrue(_store.QuarantineSlotFiles(
                profile.id, world.id, slot));
            Assert.AreEqual(1, Directory.GetFiles(
                dir, "edits.json.corrupt-*").Length);
            // Fresh save now writes clean files; backup survives.
            Assert.IsTrue(_store.SaveSlot(profile.id, world, slot,
                profile.name, new SlotSaveData()));
            Assert.IsFalse(_store.LoadSlot(
                profile.id, world.id, slot).LoadFailed);
            Assert.AreEqual(1, Directory.GetFiles(
                dir, "edits.json.corrupt-*").Length);
        }

        [Test]
        public void NumericBindingSpecsAreRejected()
        {
            // Enum.TryParse accepts these; they must never reach the
            // keyboard/gamepad indexers.
            Assert.IsFalse(Bindings.IsValidSpec("key:999"));
            Assert.IsFalse(Bindings.IsValidSpec("pad:999"));
            Assert.IsFalse(Bindings.IsValidSpec("key:0"));
            Assert.IsTrue(Bindings.IsValidSpec("key:W"));
            Assert.IsTrue(Bindings.IsValidSpec("pad:South"));
            var settings = new GameSettings();
            Bindings.Rebind(settings, "jump", "key:999");
            Assert.Contains("key:Space",
                            Bindings.EffectiveSpecs(settings, "jump"));
        }

        [Test]
        public void EveryDefaultBindingSpecIsValid()
        {
            // Guards against enum-name drift (e.g. pad:ButtonSouth
            // vs the real GamepadButton.South) silently killing a
            // default control.
            var settings = new GameSettings();
            foreach ((string id, string _) in Bindings.Actions)
                foreach (string spec in
                         Bindings.EffectiveSpecs(settings, id))
                    Assert.IsTrue(Bindings.IsValidSpec(spec),
                                  id + " default spec invalid: " + spec);
        }

        [Test]
        public void ImportClearsSyncFolder()
        {
            ProfileInfo profile = _store.CreateProfile("Syncer");
            GameSettings settings = _store.LoadSettings(profile.id);
            settings.syncFolder = "/some/other/machine/path";
            Assert.IsTrue(_store.SaveSettings(profile.id, settings));
            byte[] zip = _store.ExportProfileBytes(profile.id);
            ProfileInfo imported = _store.ImportProfileBytes(zip);
            Assert.IsNotNull(imported, _store.LastError);
            Assert.AreEqual("",
                _store.LoadSettings(imported.id).syncFolder);
            // Source profile keeps its sync folder.
            Assert.AreEqual("/some/other/machine/path",
                _store.LoadSettings(profile.id).syncFolder);
        }

        [Test]
        public void SlotNamesHandleReservedAndCaseVariants()
        {
            Assert.AreEqual("CON-slot",
                            ProfileStore.SanitizeSlotName("CON"));
            Assert.AreEqual("com1-slot",
                            ProfileStore.SanitizeSlotName("com1"));
            ProfileInfo profile = _store.CreateProfile("Casey");
            WorldInfo world = _store.CreateWorld(profile.id, "W", "3");
            string slot = _store.EnsureSlot(profile.id, world.id, "Slot1");
            Assert.AreEqual(slot,
                _store.EnsureSlot(profile.id, world.id, "slot1"));
            Assert.AreEqual(1, _store.ListSlots(profile.id, world.id).Count);
        }

        [Test]
        public void OversizeManifestImportIsRejected()
        {
            byte[] evil = MakeZip(new Dictionary<string, string>
            {
                ["manifest.json"] =
                    "{\"format\":\"goodenoughcraft-profile\"," +
                    "\"userName\":\"" + new string('a', 200000) + "\"}",
            });
            Assert.IsNull(_store.ImportProfileBytes(evil));
            Assert.IsEmpty(_store.ListProfiles());
        }

        [Test]
        public void LastContextValidates()
        {
            ProfileInfo profile = _store.CreateProfile("Ctx");
            WorldInfo world = _store.CreateWorld(profile.id, "W", "5");
            string slot = _store.EnsureSlot(profile.id, world.id, "slot1");
            _store.SaveLastContext(new LastContext
            {
                userId = profile.id, worldId = world.id, slot = slot,
            });
            Assert.IsTrue(_store.TryGetLastContext(
                out ProfileInfo p, out WorldInfo w, out string s));
            Assert.AreEqual(profile.id, p.id);
            Assert.AreEqual(world.id, w.id);
            Assert.AreEqual(slot, s);
            _store.DeleteWorld(profile.id, world.id);
            Assert.IsFalse(_store.TryGetLastContext(out _, out _, out _));
        }
    }
}
