using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Profile/world/slot persistence under a root directory
    /// (Application.persistentDataPath in game, a temp dir in tests).
    /// Every name/id/path from disk or UI is treated as untrusted:
    /// display names are capped and stripped of control characters,
    /// ids must match a safe alphabet, slot names are sanitized, zip
    /// import rejects traversal/oversize entries, and corrupt JSON
    /// degrades to a reported error instead of a crash.
    /// </summary>
    public sealed class ProfileStore
    {
        public const int SaveFormatVersion = 1;
        public const string GameVersion = "0.2.0";
        public const int MaxNameLength = 40;
        private const int MaxZipEntries = 10000;
        private const long MaxZipEntryBytes = 64L * 1024 * 1024;
        public const long MaxImportBytes = 256L * 1024 * 1024;
        private const long MaxZipTotalBytes = MaxImportBytes;
        // Aligned with the load cap below: compact-JSON edits are
        // ~35 bytes each, so 500k edits ≈ 18 MB, safely under the
        // 32 MB per-file load cap. (Was 2M pretty-printed, which hit
        // the load cap at ~600k and then loaded as empty.)
        private const int MaxEdits = 500000;
        private const long MaxJsonBytes = 32L * 1024 * 1024;
        private const long MaxManifestBytes = 64L * 1024;

        public string Root { get; }
        public string LastError { get; private set; } = "";

        // Files that exist but failed to parse. A later save over one
        // of these quarantines it to "<name>.corrupt-<timestamp>"
        // first, so corrupt-but-recoverable data is never silently
        // overwritten (orphaning profiles/worlds/slots).
        private readonly HashSet<string> _corruptPaths =
            new HashSet<string>(StringComparer.Ordinal);

        public ProfileStore(string root)
        {
            Root = root;
            Directory.CreateDirectory(Root);
        }

        // ---------------------------------------------------------- names/ids

        public static string CleanDisplayName(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var sb = new StringBuilder();
            foreach (char c in raw.Trim())
            {
                if (char.IsControl(c)) continue;
                // Never split a surrogate pair at the cap.
                if (sb.Length >= MaxNameLength - 1 &&
                    char.IsHighSurrogate(c)) break;
                sb.Append(c);
                if (sb.Length >= MaxNameLength) break;
            }
            string name = sb.ToString().Trim();
            return name.Length == 0 ? fallback : name;
        }

        /// <summary>Cap text without splitting a surrogate pair.</summary>
        public static string CapText(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            int len = max;
            if (char.IsHighSurrogate(s[len - 1])) len--;
            return s.Substring(0, len);
        }

        public static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '-')
                    return false;
            return true;
        }

        private static string NewId(string prefix) =>
            prefix + Guid.NewGuid().ToString("N").Substring(0, 16);

        /// <summary>Godot parity slot sanitization, plus uniqueness.</summary>
        public static string SanitizeSlotName(string raw)
        {
            var sb = new StringBuilder();
            if (raw != null)
                foreach (char c in raw)
                {
                    if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                        (c >= '0' && c <= '9') || c == '-' || c == '_')
                        sb.Append(c);
                    else if (c == ' ')
                        sb.Append('_');
                    if (sb.Length >= 48) break;
                }
            string name = sb.ToString().Trim('_', '-', '.');
            if (name.Length == 0) return "slot";
            // Reserved Windows device names cannot be directories.
            string upper = name.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" ||
                upper == "NUL" ||
                (upper.Length == 4 &&
                 (upper.StartsWith("COM") || upper.StartsWith("LPT")) &&
                 upper[3] >= '1' && upper[3] <= '9'))
                name += "-slot";
            return name;
        }

        /// <summary>Numeric seed parses as-is; text seed hashes (FNV-1a).</summary>
        public static int ParseSeed(string raw, out string seedText)
        {
            seedText = (raw ?? "").Trim();
            seedText = CapText(seedText, 64);
            if (seedText.Length == 0)
            {
                seedText = TerrainGenerator.Seed.ToString();
                return TerrainGenerator.Seed;
            }
            if (int.TryParse(seedText, out int numeric)) return numeric;
            unchecked
            {
                uint hash = 2166136261u;
                foreach (char c in seedText)
                {
                    hash ^= c;
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7fffffff);
            }
        }

        // ------------------------------------------------------------- paths

        private string ProfilesPath => Path.Combine(Root, "profiles.json");
        private string LastPath => Path.Combine(Root, "last.json");
        public string UserDir(string userId) =>
            Path.Combine(Root, "users", userId);
        public string WorldDir(string userId, string worldId) =>
            Path.Combine(UserDir(userId), "worlds", worldId);
        public string SlotDir(string userId, string worldId, string slot) =>
            Path.Combine(WorldDir(userId, worldId), "slots", slot);

        private bool UnderRoot(string path)
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(Root);
            return full.StartsWith(root + Path.DirectorySeparatorChar,
                                   StringComparison.Ordinal);
        }

        private void DeleteDirSafe(string path)
        {
            try
            {
                if (UnderRoot(path) && Directory.Exists(path))
                    Directory.Delete(path, true);
            }
            catch (Exception e) { LastError = e.Message; }
        }

        // -------------------------------------------------------------- json

        private T LoadJson<T>(string path) where T : class, new()
        {
            try
            {
                if (!File.Exists(path)) return null;
                if (new FileInfo(path).Length > MaxJsonBytes)
                {
                    LastError = "Save file too large: " + Path.GetFileName(path);
                    _corruptPaths.Add(path);
                    return null;
                }
                string text = File.ReadAllText(path);
                T value = JsonUtility.FromJson<T>(text);
                if (value == null)
                {
                    LastError = "Corrupt save file: " + Path.GetFileName(path);
                    _corruptPaths.Add(path);
                }
                else _corruptPaths.Remove(path);
                return value;
            }
            catch (Exception e)
            {
                LastError = "Could not read " + Path.GetFileName(path) + ": " + e.Message;
                _corruptPaths.Add(path);
                return null;
            }
        }

        /// <summary>
        /// Preserve a corrupt file as "<name>.corrupt-<timestamp>"
        /// instead of overwriting it. Returns the backup path or "".
        /// </summary>
        public string QuarantineCorrupt(string path)
        {
            if (path == null || !_corruptPaths.Contains(path) ||
                !File.Exists(path))
                return "";
            try
            {
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                string backup = path + ".corrupt-" + stamp;
                int n = 2;
                while (File.Exists(backup))
                    backup = path + ".corrupt-" + stamp + "-" + n++;
                File.Move(path, backup);
                _corruptPaths.Remove(path);
                return backup;
            }
            catch (Exception e)
            {
                LastError = "Could not preserve corrupt file " +
                            Path.GetFileName(path) + ": " + e.Message;
                return "";
            }
        }

        public void LastErrorClear() => LastError = "";

        public bool IsCorrupt(string path) =>
            path != null && _corruptPaths.Contains(path);

        private bool SaveJson(string path, object value, bool pretty = true)
        {
            try
            {
                // Never silently overwrite a file that failed to load.
                QuarantineCorrupt(path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(value, pretty));
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch
                    {
                        // Some filesystems (WebGL) lack Replace.
                        File.Delete(path);
                        File.Move(tmp, path);
                    }
                }
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                LastError = "Could not save " + Path.GetFileName(path) + ": " + e.Message;
                return false;
            }
        }

        // ----------------------------------------------------------- profiles

        public List<ProfileInfo> ListProfiles()
        {
            ProfileList list = LoadJson<ProfileList>(ProfilesPath);
            var result = new List<ProfileInfo>();
            if (list?.profiles == null) return result;
            var seen = new HashSet<string>();
            foreach (ProfileInfo p in list.profiles)
            {
                if (p == null || !IsSafeId(p.id) || !seen.Add(p.id))
                    continue;
                p.name = CleanDisplayName(p.name, "Profile");
                result.Add(p);
                if (result.Count >= 1000) break;
            }
            return result;
        }

        private bool SaveProfiles(List<ProfileInfo> profiles) =>
            SaveJson(ProfilesPath, new ProfileList { profiles = profiles });

        public ProfileInfo CreateProfile(string name)
        {
            var profile = new ProfileInfo
            {
                id = NewId("u"),
                name = CleanDisplayName(name, "Player"),
            };
            List<ProfileInfo> profiles = ListProfiles();
            profiles.Add(profile);
            Directory.CreateDirectory(UserDir(profile.id));
            SaveProfiles(profiles);
            SaveSettings(profile.id, new GameSettings());
            return profile;
        }

        public ProfileInfo FindProfile(string userId)
        {
            if (!IsSafeId(userId)) return null;
            foreach (ProfileInfo p in ListProfiles())
                if (p.id == userId) return p;
            return null;
        }

        public bool RenameProfile(string userId, string newName)
        {
            List<ProfileInfo> profiles = ListProfiles();
            foreach (ProfileInfo p in profiles)
                if (p.id == userId)
                {
                    p.name = CleanDisplayName(newName, p.name);
                    return SaveProfiles(profiles);
                }
            return false;
        }

        public void DeleteProfile(string userId)
        {
            if (!IsSafeId(userId)) return;
            List<ProfileInfo> profiles = ListProfiles();
            profiles.RemoveAll(p => p.id == userId);
            SaveProfiles(profiles);
            DeleteDirSafe(UserDir(userId));
            LastContext last = LoadLastContextRaw();
            if (last != null && last.userId == userId) SaveLastContext(new LastContext());
        }

        // ------------------------------------------------------------- worlds

        public List<WorldInfo> ListWorlds(string userId)
        {
            var result = new List<WorldInfo>();
            if (!IsSafeId(userId)) return result;
            WorldList list = LoadJson<WorldList>(
                Path.Combine(UserDir(userId), "worlds.json"));
            if (list?.worlds == null) return result;
            var seen = new HashSet<string>();
            foreach (WorldInfo w in list.worlds)
            {
                if (w == null || !IsSafeId(w.id) || !seen.Add(w.id))
                    continue;
                w.name = CleanDisplayName(w.name, "World");
                w.seedText = CapText(w.seedText ?? "", 64);
                result.Add(w);
                if (result.Count >= 1000) break;
            }
            return result;
        }

        private bool SaveWorlds(string userId, List<WorldInfo> worlds) =>
            SaveJson(Path.Combine(UserDir(userId), "worlds.json"),
                     new WorldList { worlds = worlds });

        public WorldInfo CreateWorld(string userId, string name, string seedRaw)
        {
            if (!IsSafeId(userId)) return null;
            int seed = ParseSeed(seedRaw, out string seedText);
            var world = new WorldInfo
            {
                id = NewId("w"),
                name = CleanDisplayName(name, "World"),
                seed = seed,
                seedText = seedText,
                created = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            };
            List<WorldInfo> worlds = ListWorlds(userId);
            worlds.Add(world);
            SaveWorlds(userId, worlds);
            return world;
        }

        public WorldInfo FindWorld(string userId, string worldId)
        {
            if (!IsSafeId(worldId)) return null;
            foreach (WorldInfo w in ListWorlds(userId))
                if (w.id == worldId) return w;
            return null;
        }

        public void DeleteWorld(string userId, string worldId)
        {
            if (!IsSafeId(userId) || !IsSafeId(worldId)) return;
            List<WorldInfo> worlds = ListWorlds(userId);
            worlds.RemoveAll(w => w.id == worldId);
            SaveWorlds(userId, worlds);
            DeleteDirSafe(WorldDir(userId, worldId));
        }

        // -------------------------------------------------------------- slots

        public List<string> ListSlots(string userId, string worldId)
        {
            var result = new List<string>();
            if (!IsSafeId(userId) || !IsSafeId(worldId)) return result;
            string dir = Path.Combine(WorldDir(userId, worldId), "slots");
            try
            {
                if (!Directory.Exists(dir)) return result;
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (name.StartsWith(".")) continue;
                    if (SanitizeSlotName(name) != name) continue;
                    result.Add(name);
                }
            }
            catch (Exception e) { LastError = e.Message; }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>
        /// Create (or return existing) slot; returns safe name. A name
        /// differing only by case returns the existing slot (same
        /// directory on case-insensitive filesystems). Names that
        /// sanitize to the same string intentionally resume the same
        /// slot — stable and predictable.
        /// </summary>
        public string EnsureSlot(string userId, string worldId, string rawName)
        {
            string name = SanitizeSlotName(rawName);
            foreach (string existing in ListSlots(userId, worldId))
                if (string.Equals(existing, name,
                                  StringComparison.OrdinalIgnoreCase))
                    return existing;
            Directory.CreateDirectory(SlotDir(userId, worldId, name));
            return name;
        }

        public void DeleteSlot(string userId, string worldId, string slot)
        {
            if (!IsSafeId(userId) || !IsSafeId(worldId)) return;
            if (SanitizeSlotName(slot) != slot) return;
            DeleteDirSafe(SlotDir(userId, worldId, slot));
        }

        // ----------------------------------------------------------- settings

        public GameSettings LoadSettings(string userId)
        {
            var settings = new GameSettings();
            if (IsSafeId(userId))
            {
                GameSettings loaded = LoadJson<GameSettings>(
                    Path.Combine(UserDir(userId), "settings.json"));
                if (loaded != null) settings = loaded;
            }
            settings.Validate();
            return settings;
        }

        public bool SaveSettings(string userId, GameSettings settings)
        {
            if (!IsSafeId(userId) || settings == null) return false;
            settings.Validate();
            return SaveJson(Path.Combine(UserDir(userId), "settings.json"), settings);
        }

        // -------------------------------------------------------- last context

        private LastContext LoadLastContextRaw() => LoadJson<LastContext>(LastPath);

        public void SaveLastContext(LastContext context) =>
            SaveJson(LastPath, context ?? new LastContext());

        /// <summary>Validated last-played context, or null.</summary>
        public bool TryGetLastContext(out ProfileInfo profile,
                                      out WorldInfo world, out string slot)
        {
            profile = null; world = null; slot = "";
            LastContext last = LoadLastContextRaw();
            if (last == null) return false;
            profile = FindProfile(last.userId);
            if (profile == null) return false;
            world = FindWorld(profile.id, last.worldId);
            if (world == null) return false;
            if (!ListSlots(profile.id, world.id).Contains(last.slot)) return false;
            slot = last.slot;
            return true;
        }

        /// <summary>Slot a world's Play button uses (Godot preferred_slot).</summary>
        public string PreferredSlot(string userId, string worldId)
        {
            LastContext last = LoadLastContextRaw();
            List<string> slots = ListSlots(userId, worldId);
            if (last != null && last.userId == userId && last.worldId == worldId &&
                slots.Contains(last.slot))
                return last.slot;
            return slots.Count > 0 ? slots[0] : "";
        }

        // ---------------------------------------------------------- slot save

        public bool SaveSlot(string userId, WorldInfo world, string slot,
                             string userName, SlotSaveData data,
                             bool writeEdits = true)
        {
            if (!IsSafeId(userId) || world == null || !IsSafeId(world.id) ||
                SanitizeSlotName(slot) != slot || data == null)
            {
                LastError = "Invalid save target.";
                return false;
            }
            string dir = SlotDir(userId, world.id, slot);
            Directory.CreateDirectory(dir);
            var edits = new EditList();
            bool truncated = false;
            if (data.Edits != null)
                foreach (BlockEdit e in data.Edits)
                {
                    if (e == null || e.y < 0 || e.y >= TerrainGenerator.WorldHeight)
                        continue;
                    if (e.id < 0 || e.id > Blocks.Cactus) continue;
                    if (edits.edits.Count >= MaxEdits) { truncated = true; break; }
                    edits.edits.Add(e);
                }
            if (truncated)
                LastError = "Edit list capped at " + MaxEdits +
                            " edits; the oldest build state beyond that " +
                            "was not saved.";
            PlayerState player = data.Player ?? new PlayerState();
            player.selectedSlot = Math.Max(0, Math.Min(9, player.selectedSlot));
            player.timeOfDay = float.IsNaN(player.timeOfDay)
                ? 0.5f : Math.Max(0f, Math.Min(1f, player.timeOfDay));
            // Autosave with no block changes skips rewriting the
            // (potentially large) edits file entirely.
            string editsPath = Path.Combine(dir, "edits.json");
            bool ok = true;
            if (writeEdits || !File.Exists(editsPath))
                ok = SaveJson(editsPath, edits, pretty: false);
            ok &= SaveJson(Path.Combine(dir, "player.json"), player);
            ok &= SaveJson(Path.Combine(dir, "manifest.json"), new SlotManifest
            {
                savedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                userName = CleanDisplayName(userName, "Player"),
                worldName = world.name,
                slot = slot,
                seed = world.seed,
            });
            return ok;
        }

        /// <summary>Manifest savedAt (ISO UTC) for a slot, or "".</summary>
        public string SlotSavedAt(string userId, string worldId, string slot)
        {
            try
            {
                if (!IsSafeId(userId) || !IsSafeId(worldId) ||
                    SanitizeSlotName(slot) != slot)
                    return "";
                string path = Path.Combine(
                    SlotDir(userId, worldId, slot), "manifest.json");
                if (!File.Exists(path)) return "";
                var manifest = JsonUtility.FromJson<SlotManifest>(
                    File.ReadAllText(path));
                return manifest != null && manifest.savedAt != null
                    ? manifest.savedAt : "";
            }
            catch { return ""; }
        }

        /// <summary>
        /// Load a slot. Missing files = fresh slot (empty data, no
        /// error). Corrupt files = empty data + LastError set; never throws.
        /// </summary>
        private static bool Finite(float v) =>
            !float.IsNaN(v) && !float.IsInfinity(v);

        public SlotSaveData LoadSlot(string userId, string worldId, string slot)
        {
            var data = new SlotSaveData();
            LastError = "";
            if (!IsSafeId(userId) || !IsSafeId(worldId) ||
                SanitizeSlotName(slot) != slot)
            {
                LastError = "Invalid save slot.";
                return data;
            }
            string dir = SlotDir(userId, worldId, slot);
            EditList edits = LoadJson<EditList>(Path.Combine(dir, "edits.json"));
            if (edits == null &&
                IsCorrupt(Path.Combine(dir, "edits.json")))
                data.LoadFailed = true;
            if (edits?.edits != null)
                foreach (BlockEdit e in edits.edits)
                {
                    if (e == null || e.y < 0 || e.y >= TerrainGenerator.WorldHeight)
                        continue;
                    if (e.id < 0 || e.id > Blocks.Cactus) continue;
                    if (Math.Abs(e.x) > 1000000 || Math.Abs(e.z) > 1000000) continue;
                    data.Edits.Add(e);
                    if (data.Edits.Count >= MaxEdits) break;
                }
            PlayerState player = LoadJson<PlayerState>(
                Path.Combine(dir, "player.json"));
            if (player == null &&
                IsCorrupt(Path.Combine(dir, "player.json")))
                data.LoadFailed = true;
            if (player != null)
            {
                player.selectedSlot = Math.Max(0, Math.Min(9, player.selectedSlot));
                if (float.IsNaN(player.x) || float.IsNaN(player.y) ||
                    float.IsNaN(player.z) || Math.Abs(player.x) > 1000000 ||
                    Math.Abs(player.z) > 1000000 || player.y < -64 ||
                    player.y > TerrainGenerator.WorldHeight + 64)
                    player.hasState = false;
                // World border clamp on save-load (untrusted save).
                player.x = Finite(player.x)
                    ? Math.Max(-WorldBorder.Limit + 0.4f,
                               Math.Min(WorldBorder.Limit - 0.4f,
                                        player.x)) : 0f;
                player.z = Finite(player.z)
                    ? Math.Max(-WorldBorder.Limit + 0.4f,
                               Math.Min(WorldBorder.Limit - 0.4f,
                                        player.z)) : 0f;
                player.yaw = Finite(player.yaw) ? player.yaw % 360f : 0f;
                player.pitch = Finite(player.pitch)
                    ? Math.Max(-89f, Math.Min(89f, player.pitch)) : 0f;
                player.timeOfDay = Finite(player.timeOfDay)
                    ? Math.Max(0f, Math.Min(1f, player.timeOfDay)) : 0.5f;
                data.Player = player;
            }
            return data;
        }

        /// <summary>
        /// Preserve corrupt edits/player files of a slot before the
        /// next save writes fresh ones. Returns true if any file was
        /// quarantined.
        /// </summary>
        public bool QuarantineSlotFiles(string userId, string worldId,
                                        string slot)
        {
            string dir = SlotDir(userId, worldId, slot);
            bool any = false;
            any |= QuarantineCorrupt(Path.Combine(dir, "edits.json")).Length > 0;
            any |= QuarantineCorrupt(Path.Combine(dir, "player.json")).Length > 0;
            return any;
        }

        // ------------------------------------------------------ export/import

        [Serializable]
        private sealed class ExportManifest
        {
            public string format = "goodenoughcraft-profile";
            public int version = SaveFormatVersion;
            public string gameVersion = GameVersion;
            public string userName = "";
            public string exportedAt = "";
        }

        public byte[] ExportProfileBytes(string userId)
        {
            ProfileInfo profile = FindProfile(userId);
            if (profile == null) { LastError = "Profile not found."; return null; }
            try
            {
                using (var stream = new MemoryStream())
                {
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                    {
                        WriteEntry(zip, "manifest.json", Encoding.UTF8.GetBytes(
                            JsonUtility.ToJson(new ExportManifest
                            {
                                userName = profile.name,
                                exportedAt = DateTime.UtcNow.ToString(
                                    "yyyy-MM-ddTHH:mm:ssZ"),
                            }, true)));
                        string baseDir = UserDir(userId);
                        if (Directory.Exists(baseDir))
                            foreach (string file in Directory.GetFiles(
                                         baseDir, "*", SearchOption.AllDirectories))
                            {
                                string rel = file.Substring(baseDir.Length + 1)
                                                 .Replace('\\', '/');
                                // Only files import accepts: a
                                // quarantined .corrupt-* file in the
                                // zip made our own export unimportable.
                                if (!IsAllowedImportPath(rel)) continue;
                                WriteEntry(zip, rel, File.ReadAllBytes(file));
                            }
                    }
                    return stream.ToArray();
                }
            }
            catch (Exception e)
            {
                LastError = "Export failed: " + e.Message;
                return null;
            }
        }

        private static void WriteEntry(ZipArchive zip, string name, byte[] bytes)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (Stream s = entry.Open()) s.Write(bytes, 0, bytes.Length);
        }

        public bool ExportProfile(string userId, string destPath)
        {
            byte[] bytes = ExportProfileBytes(userId);
            if (bytes == null) return false;
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(destPath));
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(destPath, bytes);
                return true;
            }
            catch (Exception e)
            {
                LastError = "Export failed: " + e.Message;
                return false;
            }
        }

        /// <summary>Refresh GoodEnoughCraft-&lt;name&gt;.zip in a sync folder.</summary>
        public bool SyncExport(string userId, string folder)
        {
            ProfileInfo profile = FindProfile(userId);
            if (profile == null || string.IsNullOrWhiteSpace(folder)) return false;
            try
            {
                if (!Directory.Exists(folder)) return false;
                string safe = SanitizeSlotName(profile.name);
                return ExportProfile(userId,
                    Path.Combine(folder, "GoodEnoughCraft-" + safe + ".zip"));
            }
            catch (Exception e)
            {
                LastError = "Sync export failed: " + e.Message;
                return false;
            }
        }

        /// <summary>
        /// Import a profile zip as a NEW profile (never overwrites).
        /// Rejects traversal paths, unknown top-level entries, and
        /// oversize archives. Returns null + LastError on failure,
        /// leaving no partial profile behind.
        /// </summary>
        public ProfileInfo ImportProfileBytes(byte[] bytes)
        {
            LastError = "";
            if (bytes == null || bytes.Length == 0 ||
                bytes.Length > MaxZipTotalBytes)
            {
                LastError = "Import file missing or too large.";
                return null;
            }
            string newId = NewId("u");
            string destBase = UserDir(newId);
            try
            {
                using (var stream = new MemoryStream(bytes))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    if (zip.Entries.Count > MaxZipEntries)
                    {
                        LastError = "Import archive has too many files.";
                        return null;
                    }
                    ZipArchiveEntry manifestEntry = zip.GetEntry("manifest.json");
                    if (manifestEntry == null)
                    {
                        LastError = "Not a GoodEnoughCraft profile export (no manifest).";
                        return null;
                    }
                    if (manifestEntry.Length > MaxManifestBytes)
                    {
                        LastError = "Import manifest too large.";
                        return null;
                    }
                    byte[] manifestBytes = ReadEntryCapped(
                        manifestEntry, MaxManifestBytes);
                    if (manifestBytes == null)
                    {
                        LastError = "Import manifest too large.";
                        return null;
                    }
                    ExportManifest manifest = JsonUtility.FromJson<ExportManifest>(
                        Encoding.UTF8.GetString(manifestBytes));
                    if (manifest != null &&
                        manifest.version > SaveFormatVersion)
                    {
                        LastError = "Import was made by a newer version " +
                                    "of GoodEnoughCraft.";
                        return null;
                    }
                    if (manifest == null ||
                        manifest.format != "goodenoughcraft-profile")
                    {
                        LastError = "Not a GoodEnoughCraft profile export.";
                        return null;
                    }
                    string name = CleanDisplayName(manifest.userName, "Imported profile");
                    List<ProfileInfo> profiles = ListProfiles();
                    bool clash = profiles.Exists(p => p.name == name);
                    if (clash) name = CleanDisplayName(name + " (imported)", name);

                    long total = 0;
                    Directory.CreateDirectory(destBase);
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string rel = entry.FullName.Replace('\\', '/');
                        if (rel == "manifest.json" || rel.EndsWith("/")) continue;
                        if (!IsAllowedImportPath(rel) ||
                            entry.Length > MaxZipEntryBytes)
                        {
                            LastError = "Import archive contains an unsafe entry: " + rel;
                            DeleteDirSafe(destBase);
                            return null;
                        }
                        string dest = Path.GetFullPath(
                            Path.Combine(destBase, rel.Replace('/', Path.DirectorySeparatorChar)));
                        if (!dest.StartsWith(Path.GetFullPath(destBase) +
                                Path.DirectorySeparatorChar, StringComparison.Ordinal))
                        {
                            LastError = "Import archive contains a traversal path.";
                            DeleteDirSafe(destBase);
                            return null;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        // Count actual decompressed bytes; the header
                        // length alone is untrusted.
                        bool oversize = false;
                        using (Stream input = entry.Open())
                        using (var output = new FileStream(dest, FileMode.Create))
                        {
                            var buffer = new byte[81920];
                            long entryBytes = 0;
                            int read;
                            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                entryBytes += read;
                                total += read;
                                if (entryBytes > MaxZipEntryBytes ||
                                    total > MaxZipTotalBytes)
                                {
                                    oversize = true;
                                    break;
                                }
                                output.Write(buffer, 0, read);
                            }
                        }
                        if (oversize)
                        {
                            LastError = "Import archive too large.";
                            DeleteDirSafe(destBase);
                            return null;
                        }
                    }
                    var profile = new ProfileInfo { id = newId, name = name };
                    profiles.Add(profile);
                    if (!SaveProfiles(profiles))
                    {
                        DeleteDirSafe(destBase);
                        return null;
                    }
                    // Ensure a valid settings file exists for the import,
                    // and never inherit the source machine's sync
                    // folder (first save would write a zip there).
                    GameSettings importedSettings = LoadSettings(newId);
                    importedSettings.syncFolder = "";
                    SaveSettings(newId, importedSettings);
                    return profile;
                }
            }
            catch (Exception e)
            {
                LastError = "Import failed: " + e.Message;
                DeleteDirSafe(destBase);
                return null;
            }
        }

        /// <summary>Read a zip entry, aborting past the byte cap.</summary>
        private static byte[] ReadEntryCapped(ZipArchiveEntry entry, long cap)
        {
            using (Stream input = entry.Open())
            using (var output = new MemoryStream())
            {
                var buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > cap) return null;
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }

        private static bool IsAllowedImportPath(string rel)
        {
            if (rel.Contains("..") || rel.StartsWith("/") || rel.Contains(":"))
                return false;
            if (rel == "settings.json" || rel == "worlds.json") return true;
            // worlds/<id>/slots/<slot>/<file>.json
            string[] parts = rel.Split('/');
            if (parts.Length != 5 || parts[0] != "worlds" || parts[2] != "slots")
                return false;
            if (!IsSafeId(parts[1])) return false;
            if (SanitizeSlotName(parts[3]) != parts[3]) return false;
            return parts[4] == "manifest.json" || parts[4] == "player.json" ||
                   parts[4] == "edits.json";
        }

        public ProfileInfo ImportProfile(string zipPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                {
                    LastError = "Import file not found.";
                    return null;
                }
                if (new FileInfo(zipPath).Length > MaxZipTotalBytes)
                {
                    LastError = "Import file too large.";
                    return null;
                }
                return ImportProfileBytes(File.ReadAllBytes(zipPath));
            }
            catch (Exception e)
            {
                LastError = "Import failed: " + e.Message;
                return null;
            }
        }
    }
}
