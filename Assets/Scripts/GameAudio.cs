using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 5 audio runtime: SFX pool + music player. Clips are
    /// AudioSynth samples baked to WAV assets in Resources/Audio
    /// (AudioBake): runtime AudioClip.Create/SetData is only
    /// partially supported on WebGL and was silent in browser
    /// (gate failure 2026-12-15). Synth fallback only if an asset
    /// is missing. Music starts only after the first user
    /// interaction (WebGL/iOS autoplay policy), and the browser
    /// AudioContext is resumed inside real JS gesture handlers
    /// (WebFileBridge.InstallAudioUnlock). My Music loads user files
    /// (mp3/ogg/wav) as a playlist on desktop/Android; on WebGL
    /// local paths cannot be read, so it falls back to Meadow
    /// Light and says so in MusicState (honest limitation).
    /// Play calls are counted even headless/muted so the harness
    /// can prove hooks fire without hearing anything.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        // 8 voices: plenty for dig/place/UI overlap; fewer
        // always-on sources on phone (heat round 2026-12-15).
        private const int SfxVoices = 8;

        private readonly Dictionary<string, AudioClip> _clips =
            new Dictionary<string, AudioClip>();
        // Synth-fallback clips we own and must Destroy; Resources
        // clips are shared assets, never destroyed here.
        private readonly HashSet<AudioClip> _ownedClips =
            new HashSet<AudioClip>();
        private readonly AudioSource[] _voices = new AudioSource[SfxVoices];
        private int _voiceCursor;
        private AudioSource _music;
        private GameSettings _settings;
        private bool _unlocked;
        private string _appliedStyle = "";
        private string _appliedFilesKey = "";
        private int _customIndex;
        private bool _customLoading;
        private AudioClip _customClip;
        private readonly System.Random _pitchRng =
            new System.Random(20261215);

        // Harness/test diagnostics (headless cannot hear).
        public int SfxCallCount { get; private set; }
        public string LastSfx { get; private set; } = "";
        public int MusicStartCount { get; private set; }
        public bool Unlocked => _unlocked;
        public string MusicState { get; private set; } = "not started";
        public float MusicVolumeApplied =>
            _music != null ? _music.volume : -1f;
        public float SfxVolumeApplied { get; private set; } = -1f;
        // Output-path diagnostics: source actually playing with
        // a real clip (counters alone proved nothing, 2026-12-15).
        public bool MusicIsPlaying =>
            _music != null && _music.isPlaying && _music.clip != null;
        public string MusicClipName =>
            _music != null && _music.clip != null
                ? _music.clip.name : "";
        public int ActiveVoiceCount
        {
            get
            {
                int n = 0;
                foreach (AudioSource v in _voices)
                    if (v != null && v.isPlaying) n++;
                return n;
            }
        }

        public void Init()
        {
            WebFileBridge.InstallAudioUnlock();
            for (int i = 0; i < SfxVoices; i++)
            {
                var go = new GameObject("SfxVoice" + i);
                go.transform.SetParent(transform, false);
                _voices[i] = go.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }
            var musicGo = new GameObject("Music");
            musicGo.transform.SetParent(transform, false);
            _music = musicGo.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.spatialBlend = 0f;
            _music.loop = true;
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in _ownedClips)
                if (clip != null) Destroy(clip);
            if (_customClip != null) Destroy(_customClip);
        }

        /// <summary>Baked WAV asset first (WebGL-supported decode
        /// path); synth fallback only if asset missing.</summary>
        private AudioClip LoadClip(string key,
                                   System.Func<AudioClip> synth)
        {
            if (_clips.TryGetValue(key, out AudioClip clip))
                return clip;
            clip = Resources.Load<AudioClip>("Audio/" + key);
            if (clip == null)
            {
                Debug.LogWarning("GameAudio: baked clip missing " +
                                 "Audio/" + key +
                                 ", synth fallback (silent on WebGL)");
                clip = synth();
                _ownedClips.Add(clip);
            }
            _clips[key] = clip;
            return clip;
        }

        /// <summary>Apply volumes/mute/style live from Settings.</summary>
        public void ApplySettings(GameSettings settings)
        {
            _settings = settings;
            if (_music == null) return;
            _music.volume = settings.musicMuted
                ? 0f : Mathf.Clamp01(settings.musicVolume) * 0.9f;
            SfxVolumeApplied = settings.sfxMuted
                ? 0f : Mathf.Clamp01(settings.sfxVolume);
            string filesKey = string.Join("|", settings.musicFiles);
            if (settings.musicStyle != _appliedStyle ||
                filesKey != _appliedFilesKey)
            {
                _appliedStyle = settings.musicStyle;
                _appliedFilesKey = filesKey;
                _customIndex = 0;
                RefreshMusic();
            }
        }

        /// <summary>First interaction unlocks audio (autoplay
        /// policy); also called by UI clicks.</summary>
        public void Unlock()
        {
            WebFileBridge.ResumeAudio();
            if (_unlocked) return;
            _unlocked = true;
            RefreshMusic();
        }

        private void Update()
        {
            // Input System only (activeInputHandler=1): legacy
            // UnityEngine.Input polling here never fired.
            if (!_unlocked && AnyInputPressed())
                Unlock();
            // My Music playlist advance.
            if (_unlocked && _settings != null &&
                _settings.musicStyle == "custom" && !_customLoading &&
                _music != null && _music.clip != null &&
                !_music.isPlaying && _customClip != null &&
                _music.time >= _music.clip.length - 0.05f)
            {
                _customIndex++;
                LoadCustom();
            }
        }

        private static bool AnyInputPressed()
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed)
                return true;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.anyKey.isPressed;
        }

        private void OnApplicationPause(bool paused)
        {
            if (_music == null) return;
            if (paused) _music.Pause();
            else if (_unlocked && _music.clip != null)
            {
                WebFileBridge.ResumeAudio();
                _music.UnPause();
            }
        }

        private void RefreshMusic()
        {
            if (_music == null || _settings == null) return;
            if (!_unlocked)
            {
                MusicState = "waiting for first interaction";
                return;
            }
            switch (_settings.musicStyle)
            {
                case "off":
                    _music.Stop();
                    _music.clip = null;
                    MusicState = "off";
                    break;
                case "custom":
                    LoadCustom();
                    break;
                default:
                    PlayBuiltin(_settings.musicStyle);
                    break;
            }
        }

        private void PlayBuiltin(string style)
        {
            if (style != "meadow" && style != "pines" && style != "shore")
                style = "meadow";
            string key = "music_" + style;
            AudioClip clip = LoadClip(key,
                () => AudioSynth.MusicClip(style));
            WebFileBridge.ResumeAudio();
            if (_music.clip != clip || !_music.isPlaying)
            {
                _music.clip = clip;
                _music.loop = true;
                _music.Play();
                MusicStartCount++;
            }
            MusicState = AudioSynth.StyleLabel(style) + " playing";
        }

        private void LoadCustom()
        {
            if (_customLoading) return;
            List<string> files = _settings.musicFiles;
            if (files == null || files.Count == 0)
            {
                // Godot parity: built-in plays until files chosen.
                PlayBuiltin("meadow");
                MusicState = "My Music: no files chosen, " +
                             "Meadow Light playing";
                return;
            }
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                PlayBuiltin("meadow");
                MusicState = "My Music files can't be read in the " +
                             "web build; Meadow Light playing";
                return;
            }
            StartCoroutine(LoadCustomRoutine());
        }

        private IEnumerator LoadCustomRoutine()
        {
            _customLoading = true;
            List<string> files = _settings.musicFiles;
            for (int attempt = 0; attempt < files.Count; attempt++)
            {
                string path = files[_customIndex % files.Count];
                AudioType type = AudioTypeFor(path);
                // Cap size (a multi-GB "song" would OOM the
                // player) and build a proper file URI so paths
                // containing # or ? still load.
                if (type == AudioType.UNKNOWN || !File.Exists(path) ||
                    new FileInfo(path).Length > 200L * 1024 * 1024)
                {
                    _customIndex++;
                    continue;
                }
                string url;
                try { url = new System.Uri(
                          Path.GetFullPath(path)).AbsoluteUri; }
                catch { _customIndex++; continue; }
                using (UnityWebRequest req =
                       UnityWebRequestMultimedia.GetAudioClip(url, type))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        _customIndex++;
                        continue;
                    }
                    AudioClip clip =
                        DownloadHandlerAudioClip.GetContent(req);
                    if (clip == null || clip.length <= 0f)
                    {
                        _customIndex++;
                        continue;
                    }
                    if (_customClip != null) Destroy(_customClip);
                    _customClip = clip;
                    _music.clip = clip;
                    _music.loop = files.Count == 1;
                    _music.Play();
                    MusicStartCount++;
                    MusicState = "My Music: " +
                                 Path.GetFileName(path);
                    _customLoading = false;
                    yield break;
                }
            }
            _customLoading = false;
            PlayBuiltin("meadow");
            MusicState = "My Music files could not be loaded; " +
                         "Meadow Light playing";
        }

        public static AudioType AudioTypeFor(string path)
        {
            string ext = Path.GetExtension(path ?? "")
                             .ToLowerInvariant();
            switch (ext)
            {
                case ".mp3": return AudioType.MPEG;
                case ".ogg": return AudioType.OGGVORBIS;
                case ".wav": return AudioType.WAV;
                default: return AudioType.UNKNOWN;
            }
        }

        // ---------------------------------------------------------- sfx

        private AudioClip ClipFor(string kind, string family)
        {
            string key = kind + "_" + family;
            return LoadClip(key,
                () => AudioSynth.SfxClip(kind, family));
        }

        public void PlaySfx(string kind, string family = "earth",
                            float pitch = 1f)
        {
            SfxCallCount++;
            LastSfx = kind + "_" + family;
            if (!Application.isPlaying || _voices[0] == null) return;
            if (_settings != null && _settings.sfxMuted) return;
            AudioSource voice = _voices[_voiceCursor];
            _voiceCursor = (_voiceCursor + 1) % SfxVoices;
            voice.clip = ClipFor(kind, family);
            voice.volume = SfxVolumeApplied >= 0f
                ? SfxVolumeApplied : 0.9f;
            voice.pitch = pitch;
            WebFileBridge.ResumeAudio();
            voice.Play();
        }

        private float PitchJitter(float amount) =>
            1f + (float)(_pitchRng.NextDouble() * 2.0 - 1.0) * amount;

        /// <summary>Per-material block sound (Godot parity).</summary>
        public void PlayBlockSfx(string kind, byte blockId) =>
            PlaySfx(kind, Blocks.MaterialFamily(blockId),
                    PitchJitter(0.06f));

        public void PlayUiClick() => PlaySfx("ui_click", "earth",
                                             PitchJitter(0.03f));
        public void PlaySplash() => PlaySfx("splash", "earth",
                                            PitchJitter(0.08f));
        public void PlayPop() => PlaySfx("pop", "earth",
                                         PitchJitter(0.06f));
        // No PlayStep: walking footsteps removed (Wade
        // 2026-12-15). Landing thud still uses the step_earth
        // clip via PlaySfx from GameApp.OnLanded.
    }
}
