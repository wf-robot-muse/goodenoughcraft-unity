using System;
using System.Collections.Generic;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Serializable save DTOs (JsonUtility). Layout mirrors the Godot
    /// original: profiles.json, users/&lt;id&gt;/settings.json,
    /// users/&lt;id&gt;/worlds.json,
    /// users/&lt;id&gt;/worlds/&lt;world&gt;/slots/&lt;slot&gt;/
    /// {manifest,player,edits}.json. All loaded values are untrusted
    /// and re-validated in ProfileStore / GameSettings.Validate.
    /// </summary>
    [Serializable]
    public sealed class ProfileInfo
    {
        public string id = "";
        public string name = "";
    }

    [Serializable]
    public sealed class ProfileList
    {
        public List<ProfileInfo> profiles = new List<ProfileInfo>();
    }

    [Serializable]
    public sealed class WorldInfo
    {
        public string id = "";
        public string name = "";
        public int seed;
        public string seedText = "";
        public string created = "";
    }

    [Serializable]
    public sealed class WorldList
    {
        public List<WorldInfo> worlds = new List<WorldInfo>();
    }

    [Serializable]
    public sealed class LastContext
    {
        public string userId = "";
        public string worldId = "";
        public string slot = "";
    }

    [Serializable]
    public sealed class SlotManifest
    {
        public string format = "goodenoughcraft-slot";
        public int saveFormatVersion = ProfileStore.SaveFormatVersion;
        public string gameVersion = ProfileStore.GameVersion;
        public string savedAt = "";
        public string userName = "";
        public string worldName = "";
        public string slot = "";
        public int seed;
    }

    [Serializable]
    public sealed class PlayerState
    {
        public float x, y, z;
        public float yaw, pitch;
        public int selectedSlot;
        public float timeOfDay = 0.5f; // 0..1, 0.5 = noon
        public bool flashlight;
        public bool flying;
        public bool hasState;
    }

    [Serializable]
    public sealed class BlockEdit
    {
        public int x, y, z;
        public int id;
    }

    [Serializable]
    public sealed class EditList
    {
        public List<BlockEdit> edits = new List<BlockEdit>();
    }

    /// <summary>Everything needed to resume a slot.</summary>
    public sealed class SlotSaveData
    {
        public PlayerState Player = new PlayerState();
        public List<BlockEdit> Edits = new List<BlockEdit>();
        /// <summary>
        /// True when an existing edits/player file failed to parse.
        /// The caller quarantines the corrupt files before saving so
        /// recoverable data is never overwritten. Not serialized.
        /// </summary>
        public bool LoadFailed;
    }

    [Serializable]
    public sealed class BindingEntry
    {
        public string action = "";
        public List<string> specs = new List<string>();
    }

    /// <summary>
    /// Per-profile settings. Audio playback wired in Loop 5
    /// (procedural synthesis, GameAudio).
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.9f;
        public bool musicMuted;
        public bool sfxMuted;
        public string musicStyle = "meadow"; // meadow|pines|shore|custom|off
        public List<string> musicFiles = new List<string>();
        public string syncFolder = "";
        public float menuTextScale = 1f;
        public float hotbarScale = 1f;
        public float hotbarTextScale = 1f;
        public bool leftHanded;
        public bool showCoordinates = true; // Round A HUD toggle
        public List<int> hotbarBlocks = new List<int>(); // per profile, 10 slots
        public int bindingsVersion; // 2 = Round A Minecraft defaults
        public bool dayNightCycle; // OFF default: permanent noon (issue #11)
        public string graphicsQuality = "auto"; // auto|high|balanced|low (Loop 4)
        public bool shadowsEnabled = true; // Loop 4 sun shadows
        public bool autoJumpSet;
        public bool autoJump;
        public string targetMarking = "auto"; // auto|outline|highlight|off
        public const float DefaultMouseSensitivity = 0.09f;
        public bool mouseSensitivitySet;
        public float mouseSensitivity = DefaultMouseSensitivity; // degrees per pixel
        // Touch pan sensitivity (Wade 2026-12-17: panning still
        // too sensitive at 0.09; default lowered to 0.06 and a
        // Settings slider added so he can tune it).
        public const float DefaultTouchSensitivity = 0.06f;
        public bool touchSensitivitySet;
        public float touchSensitivity = DefaultTouchSensitivity; // degrees per pixel
        public List<BindingEntry> bindings = new List<BindingEntry>();

        public bool AutoJumpEffective(bool touchAvailable) =>
            autoJumpSet ? autoJump : touchAvailable;

        private static float Clamp(float v, float lo, float hi, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return fallback;
            return v < lo ? lo : v > hi ? hi : v;
        }

        private static string Cap(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s ?? "";
            int len = max;
            if (char.IsHighSurrogate(s[len - 1])) len--;
            return s.Substring(0, len);
        }

        /// <summary>Clamp/whitelist every field; loaded data is untrusted.</summary>
        public void Validate()
        {
            musicVolume = Clamp(musicVolume, 0f, 1f, 0.7f);
            sfxVolume = Clamp(sfxVolume, 0f, 1f, 0.9f);
            menuTextScale = Clamp(menuTextScale, 0.7f, 1.6f, 1f);
            hotbarScale = Clamp(hotbarScale, 0.7f, 1.6f, 1f);
            hotbarTextScale = Clamp(hotbarTextScale, 0.7f, 1.6f, 1f);
            // Migration (2026-12-16): saves predating the flag
            // carry the old 0.12 default; adopt the new lower
            // default unless the user set it via the slider.
            if (!mouseSensitivitySet)
                mouseSensitivity = DefaultMouseSensitivity;
            mouseSensitivity = Clamp(mouseSensitivity, 0.03f, 0.4f,
                                     DefaultMouseSensitivity);
            // Migration: saves predating the touch slider adopt
            // the new 0.06 default unless the user set it.
            if (!touchSensitivitySet)
                touchSensitivity = DefaultTouchSensitivity;
            touchSensitivity = Clamp(touchSensitivity, 0.02f, 0.3f,
                                     DefaultTouchSensitivity);
            syncFolder = Cap(syncFolder, 1024);
            if (musicStyle != "meadow" && musicStyle != "pines" &&
                musicStyle != "shore" && musicStyle != "custom" &&
                musicStyle != "off")
                musicStyle = "meadow";
            if (graphicsQuality != "auto" && graphicsQuality != "high" &&
                graphicsQuality != "balanced" && graphicsQuality != "low")
                graphicsQuality = "auto";
            if (targetMarking != "auto" && targetMarking != "outline" &&
                targetMarking != "highlight" && targetMarking != "off")
                targetMarking = "auto";
            if (musicFiles == null) musicFiles = new List<string>();
            if (musicFiles.Count > 100)
                musicFiles.RemoveRange(100, musicFiles.Count - 100);
            for (int i = 0; i < musicFiles.Count; i++)
                musicFiles[i] = Cap(musicFiles[i], 1024);
            // Round A: per-profile hotbar, re-validated on load.
            if (hotbarBlocks == null) hotbarBlocks = new List<int>();
            if (hotbarBlocks.Count > Blocks.HotbarSlots)
                hotbarBlocks.RemoveRange(Blocks.HotbarSlots,
                    hotbarBlocks.Count - Blocks.HotbarSlots);
            while (hotbarBlocks.Count < Blocks.HotbarSlots)
                hotbarBlocks.Add(Blocks.Hotbar[hotbarBlocks.Count]);
            for (int i = 0; i < hotbarBlocks.Count; i++)
                if (hotbarBlocks[i] < Blocks.Grass ||
                    hotbarBlocks[i] > Blocks.Cactus)
                    hotbarBlocks[i] = Blocks.Hotbar[i];
            if (bindings == null) bindings = new List<BindingEntry>();
            if (bindings.Count > 64)
                bindings.RemoveRange(64, bindings.Count - 64);
            foreach (BindingEntry entry in bindings)
            {
                if (entry == null) continue;
                entry.action = Cap(entry.action, 64);
                if (entry.specs == null) entry.specs = new List<string>();
                if (entry.specs.Count > 8)
                    entry.specs.RemoveRange(8, entry.specs.Count - 8);
                for (int i = 0; i < entry.specs.Count; i++)
                    entry.specs[i] = Cap(entry.specs[i], 64);
            }
            // Round A binding migration: Shift was sprint before
            // v0.2.0; Minecraft defaults make Shift sneak and
            // Ctrl/double-tap-W sprint. Strip legacy Shift from a
            // saved sprint entry once (only when no sneak entry
            // exists — sneak did not exist pre-Round-A), so the
            // new defaults take over instead of both firing.
            if (bindingsVersion < 2)
            {
                bool hasSneak = bindings.Exists(
                    e => e != null && e.action == "sneak");
                if (!hasSneak)
                    foreach (BindingEntry entry in bindings)
                    {
                        if (entry == null || entry.action != "sprint")
                            continue;
                        entry.specs.RemoveAll(spec =>
                            spec == "key:LeftShift" ||
                            spec == "key:RightShift");
                    }
                bindings.RemoveAll(e => e != null &&
                    e.action == "sprint" &&
                    (e.specs == null || e.specs.Count == 0));
                bindingsVersion = 2;
            }
        }
    }
}
