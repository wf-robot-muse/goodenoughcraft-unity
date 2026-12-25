using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 3 coordinator: title/home/manage/settings/pause shell,
    /// profile/world/slot sessions, autosave, day/night, export/
    /// import/sync. States: Title (preview world behind menus),
    /// Playing, Paused. A failed save surfaces a dismissible toast
    /// and never traps the user in a menu.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        private enum State { Title, Playing, Paused }

        public ProfileStore Store { get; private set; }
        public ShellUi Ui => _ui;
        public GameSettings Settings { get; private set; } = new GameSettings();
        public string SelectedProfileId { get; private set; } = "";
        public ProfileInfo SelectedProfile =>
            Store != null ? Store.FindProfile(SelectedProfileId) : null;
        // Harness/test accessors (interaction proof suite).
        public PlayerController Player => _player;
        public BlockInteractor Interactor => _interactor;
        public TouchControls Touch => _touch;
        public GameAudio Audio => _audio;
        public JuiceFx Juice => _juice;
        private GameAudio _audio;
        private JuiceFx _juice;
        public string SessionLabel => _sessionProfile != null
            ? $"{_sessionProfile.name} / {_sessionWorld.name} / {_sessionSlot}"
            : "";

        private Material _opaqueMaterial;
        private Material _waterMaterial;
        private Material _outlineMaterial;
        private Material _crackMaterial;
        private Light _sun;
        public Light Sun => _sun;
        private ShellUi _ui;
        private State _state = State.Title;

        // Title preview
        private GameObject _previewRoot;
        private Camera _previewCamera;
        private float _previewAngle;

        // Play session
        private GameObject _sessionRoot;
        private VoxelWorld _world;
        private PlayerController _player;
        private BlockInteractor _interactor;
        private GrayboxHud _hud;
        private TouchControls _touch;
        private WorldBorderVisual _border;
        public WorldBorderVisual Border => _border;
        private ProfileInfo _sessionProfile;
        private WorldInfo _sessionWorld;
        private string _sessionSlot = "";
        private float _timeOfDay = 0.5f;
        private float _autosaveTimer;
        private int _pausePressSeen;
        private int _inventoryPressSeen;
        public float TimeOfDay => _timeOfDay;
        public int SessionSeed => _sessionWorld != null
            ? _sessionWorld.seed : TerrainGenerator.Seed;
        public string SessionSeedText => _sessionWorld != null
            ? _sessionWorld.seedText : TerrainGenerator.Seed.ToString();
        public bool InventoryOpen =>
            _ui != null && _ui.Current == ShellUi.Screen.Inventory;
        private bool _dirty;

        public void Init(Material opaque, Material water, Material outline,
                         Material crack, Light sun)
        {
            _opaqueMaterial = opaque;
            _waterMaterial = water;
            _outlineMaterial = outline;
            _crackMaterial = crack;
            _sun = sun;

            Store = new ProfileStore(Application.persistentDataPath);
            EnsureDefaults();
            if (Store.TryGetLastContext(out ProfileInfo lp, out _, out _))
                SelectedProfileId = lp.id;
            else if (Store.ListProfiles().Count > 0)
                SelectedProfileId = Store.ListProfiles()[0].id;
            LoadSelectedSettings();

            var audioGo = new GameObject("GameAudio");
            audioGo.transform.SetParent(transform, false);
            _audio = audioGo.AddComponent<GameAudio>();
            _audio.Init();
            _audio.ApplySettings(Settings);

            _ui = gameObject.AddComponent<ShellUi>();
            _ui.Init(this);

            BuildPreview();
            _ui.Show(ShellUi.Screen.Front);
            ApplyDayNight();
            Debug.Log("GoodEnoughCraft shell ready (Loop 3). " +
                      $"Profiles {Store.ListProfiles().Count}, " +
                      $"data {Application.persistentDataPath}");
        }

        private void EnsureDefaults()
        {
            if (Store.ListProfiles().Count == 0)
            {
                ProfileInfo profile = Store.CreateProfile("Player");
                WorldInfo world = Store.CreateWorld(profile.id, "World", "");
                if (world != null)
                {
                    string slot = Store.EnsureSlot(profile.id, world.id, "slot1");
                    Store.SaveLastContext(new LastContext
                    {
                        userId = profile.id, worldId = world.id, slot = slot,
                    });
                }
                WebFileBridge.Sync();
            }
        }

        // ------------------------------------------------------------- profile

        public void SelectProfile(string profileId)
        {
            FlushSettings(); // never lose edits to a profile switch
            SelectedProfileId = profileId;
            LoadSelectedSettings();
        }

        private void LoadSelectedSettings()
        {
            Settings = Store.LoadSettings(SelectedProfileId);
            RenderQuality.Apply(Settings, _sun);
            InputPoller.Settings = Settings;
            InputPoller.InvalidateCache();
            if (_audio != null) _audio.ApplySettings(Settings);
        }

        /// <summary>Settings UI live-applies audio edits.</summary>
        public void ApplyAudioSettings()
        {
            if (_audio != null) _audio.ApplySettings(Settings);
        }

        private float _settingsFlushAt = -1f;
        private string _pendingSettingsProfile = "";
        private GameSettings _pendingSettings;

        /// <summary>
        /// Debounced settings save (slider drags). Captures the
        /// profile + settings object at edit time, so switching
        /// profile or pressing Play inside the debounce window
        /// cannot write the edit to the wrong profile or lose it.
        /// </summary>
        public void SaveSettings()
        {
            _pendingSettingsProfile = SelectedProfileId;
            _pendingSettings = Settings;
            _settingsFlushAt = Time.time + 0.5f;
        }

        public void FlushSettings()
        {
            _settingsFlushAt = -1f;
            if (_pendingSettings != null &&
                _pendingSettingsProfile.Length > 0 &&
                Store.FindProfile(_pendingSettingsProfile) != null)
                Store.SaveSettings(_pendingSettingsProfile, _pendingSettings);
            _pendingSettings = null;
            _pendingSettingsProfile = "";
            WebFileBridge.Sync();
        }

        /// <summary>After CRUD/import: fix selection, persist, sync.</summary>
        public void AfterDataChange()
        {
            if (SelectedProfile == null)
            {
                var profiles = Store.ListProfiles();
                SelectedProfileId = profiles.Count > 0 ? profiles[0].id : "";
                LoadSelectedSettings();
            }
            WebFileBridge.Sync();
        }

        // -------------------------------------------------------------- preview

        private void BuildPreview()
        {
            DestroyPreview();
            TerrainGenerator.WorldSeed = TerrainGenerator.Seed;
            _previewRoot = new GameObject("TitlePreview");
            var worldGo = new GameObject("PreviewWorld");
            worldGo.transform.SetParent(_previewRoot.transform, false);
            var world = worldGo.AddComponent<VoxelWorld>();
            world.Init(_opaqueMaterial, _waterMaterial);
            int surface = TerrainGenerator.SurfaceHeight(
                TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
            var focus = new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                    surface + 2f,
                                    TerrainGenerator.SpawnZ + 0.5f);
            world.BuildImmediate(focus, 3);
            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(_previewRoot.transform, false);
            _previewCamera = camGo.AddComponent<Camera>();
            _previewCamera.fieldOfView = 60f;
            _previewCamera.farClipPlane = 260f;
            RenderQuality.ConfigureCamera(_previewCamera);
            camGo.AddComponent<AudioListener>();
            world.Focus = camGo.transform;
            _previewAngle = 0f;
            UpdatePreviewCamera(focus);
        }

        private void DestroyPreview()
        {
            if (_previewRoot != null)
            {
                _previewRoot.SetActive(false); // no double camera frame
                Destroy(_previewRoot);
            }
            _previewRoot = null;
            _previewCamera = null;
        }

        private void UpdatePreviewCamera(Vector3 focus)
        {
            if (_previewCamera == null) return;
            float r = 26f;
            var pos = focus + new Vector3(Mathf.Sin(_previewAngle) * r, 12f,
                                          Mathf.Cos(_previewAngle) * r);
            _previewCamera.transform.position = pos;
            _previewCamera.transform.LookAt(focus + Vector3.up * 2f);
        }

        // -------------------------------------------------------------- session

        public void Play(ProfileInfo profile, WorldInfo world, string slot)
        {
            if (profile == null || world == null) return;
            SelectProfile(profile.id);
            _sessionProfile = profile;
            _sessionWorld = world;
            _sessionSlot = Store.EnsureSlot(profile.id, world.id, slot);
            Store.SaveLastContext(new LastContext
            {
                userId = profile.id, worldId = world.id, slot = _sessionSlot,
            });

            SlotSaveData data = Store.LoadSlot(profile.id, world.id, _sessionSlot);
            string loadError = Store.LastError;
            if (data.LoadFailed)
            {
                // Preserve corrupt files before any autosave can
                // overwrite them with the fallback state.
                bool preserved = Store.QuarantineSlotFiles(
                    profile.id, world.id, _sessionSlot);
                if (preserved)
                    loadError += " Corrupt file preserved as .corrupt backup.";
            }

            DestroyPreview();
            DestroySession();
            TerrainGenerator.WorldSeed = world.seed;

            _sessionRoot = new GameObject("Session");
            var worldGo = new GameObject("VoxelWorld");
            worldGo.transform.SetParent(_sessionRoot.transform, false);
            _world = worldGo.AddComponent<VoxelWorld>();
            _world.Init(_opaqueMaterial, _waterMaterial);
            _world.Data.ImportEdits(data.Edits);

            Vector3 spawn;
            int surface = TerrainGenerator.SurfaceHeight(
                TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
            spawn = new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                surface + 2.05f,
                                TerrainGenerator.SpawnZ + 0.5f);
            Vector3 startPos = data.Player.hasState
                ? new Vector3(data.Player.x, data.Player.y, data.Player.z)
                : spawn;
            _world.BuildImmediate(startPos, 2);

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(_sessionRoot.transform, false);
            _player = playerGo.AddComponent<PlayerController>();
            _player.Init(_world, spawn);
            _world.Focus = playerGo.transform;
            _player.RestoreState(startPos, data.Player.yaw, data.Player.pitch,
                                 data.Player.flying, data.Player.flashlight);

            var borderGo = new GameObject("WorldBorder");
            borderGo.transform.SetParent(_sessionRoot.transform, false);
            _border = borderGo.AddComponent<WorldBorderVisual>();
            _border.Init(playerGo.transform);

            _interactor = playerGo.AddComponent<BlockInteractor>();
            _interactor.Init(_world, _player, _outlineMaterial, _crackMaterial);
            _interactor.SetSelectedSlot(data.Player.selectedSlot);
            _interactor.OnEdit = () => { _dirty = true; };

            // Loop 5 juice + audio wiring.
            var juiceGo = new GameObject("JuiceFx");
            juiceGo.transform.SetParent(_sessionRoot.transform, false);
            _juice = juiceGo.AddComponent<JuiceFx>();
            _juice.Init();
            _interactor.OnMineHit = (id, pos) =>
            {
                _audio.PlayBlockSfx("hit", id);
                _juice.Burst(pos, id, 4, 1.6f);
            };
            _interactor.OnBlockBroken = (id, pos) =>
            {
                _audio.PlayBlockSfx("break", id);
                _audio.PlayPop();
                _juice.Burst(pos, id, 26, 3.0f);
                _juice.PopOut(pos, id);
            };
            _interactor.OnBlockPlaced = (id, pos) =>
            {
                _audio.PlayBlockSfx("place", id);
                _juice.PlaceSettle(pos, id);
                _juice.Burst(pos, id, 5, 1.2f);
            };
            _player.OnLanded = fallSpeed =>
            {
                _audio.PlaySfx("step", "earth",
                               Mathf.Clamp(0.8f + fallSpeed * 0.02f,
                                           0.8f, 1.2f));
                _juice.Burst(_player.transform.position +
                             Vector3.up * 0.1f, Blocks.Dirt, 8, 1.4f);
            };
            _player.OnSplash = () =>
            {
                _audio.PlaySplash();
                _juice.Splash(_player.transform.position +
                              Vector3.up * 0.3f);
            };

            var hudGo = new GameObject("Hud");
            hudGo.transform.SetParent(_sessionRoot.transform, false);
            _hud = hudGo.AddComponent<GrayboxHud>();
            _hud.Init(_player, _interactor);
            _hud.InfoProvider = () => _player != null
                ? GrayboxHud.FormatCoordinates(
                    _player.transform.position, SessionSeed)
                : "";

            var touchGo = new GameObject("TouchControls");
            touchGo.transform.SetParent(_sessionRoot.transform, false);
            _touch = touchGo.AddComponent<TouchControls>();
            _touch.IsFlying = () => _player != null && _player.Flying;
            _touch.IsLampOn = () => _player != null && _player.FlashlightOn;
            _touch.MineProgressProvider = () =>
                _interactor != null ? _interactor.MineProgress : 0f;

            if (_ui != null) _ui.FlashFade();
            _timeOfDay = data.Player.timeOfDay;
            _autosaveTimer = 30f;
            _dirty = false;
            _state = State.Playing;
            _wasPointerLocked = false;
            _ui.HideAll();
            SetControlEnabled(true);
            ApplyDayNight();
            WebFileBridge.Sync();
            if (!string.IsNullOrEmpty(loadError))
                _ui.Toast("Save data problem: " + loadError +
                          " Started with what could be read.");
            Debug.Log($"Playing {SessionLabel} seed {world.seed} " +
                      $"edits {data.Edits.Count}");
        }

        /// <summary>Screenshot harness: play the last/default context.</summary>
        public void PlayDefaultForShot()
        {
            if (Store.TryGetLastContext(out ProfileInfo lp,
                    out WorldInfo lw, out string ls))
                Play(lp, lw, ls);
        }

        /// <summary>
        /// Screenshot harness: frame a deterministic in-game view.
        /// Settings/time overrides are in-memory only.
        /// </summary>
        public void PrepareShotView(bool night, bool flashlight)
        {
            if (_player == null) return;
            Settings.dayNightCycle = night;
            _timeOfDay = night ? 0.0f : 0.5f;
            int surface = TerrainGenerator.SurfaceHeight(
                TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
            Vector3 pos = new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                      surface + 4.5f,
                                      TerrainGenerator.SpawnZ + 8f);
            _player.RestoreState(pos, 180f, 35f, true, flashlight);
            if (_hud != null) _hud.SuppressClickOverlay = true;
            ApplyDayNight();
        }

        /// <summary>Screenshot harness: world-border wall view.</summary>
        public void PrepareShotBorder()
        {
            if (_player == null) return;
            Settings.dayNightCycle = false;
            _timeOfDay = 0.5f;
            int surface = TerrainGenerator.SurfaceHeight(
                (int)WorldBorder.Limit - 24, 0);
            Vector3 pos = new Vector3(WorldBorder.Limit - 24f,
                                      surface + 6f, 0.5f);
            _world.BuildImmediate(pos, 2);
            _player.RestoreState(pos, 90f, 10f, true, false);
            if (_hud != null) _hud.SuppressClickOverlay = true;
            ApplyDayNight();
            Debug.Log("GEC-BORDER pos=" + _player.transform.position +
                      " near=" + WorldBorder.NearBorder(pos));
        }

        /// <summary>Screenshot harness: deterministic target pad
        /// (persisted harness edits can hole the spawn terrain,
        /// leaving the dig/place ray with no target).</summary>
        public void DebugSetBlock(int x, int y, int z, byte id)
        {
            if (_world != null) _world.SetBlockAndRemesh(x, y, z, id);
        }

        /// <summary>Screenshot harness: arbitrary time of day.</summary>
        public void PrepareShotTime(float timeOfDay, bool flashlight)
        {
            if (_player == null) return;
            Settings.dayNightCycle = true;
            _timeOfDay = timeOfDay;
            int surface = TerrainGenerator.SurfaceHeight(
                TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
            Vector3 pos = new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                      surface + 4.5f,
                                      TerrainGenerator.SpawnZ + 8f);
            _player.RestoreState(pos, 180f, 35f, true, flashlight);
            if (_hud != null) _hud.SuppressClickOverlay = true;
            ApplyDayNight();
        }

        private void DestroySession()
        {
            PlayerController.ClearFlashlightGlobals();
            if (_sessionRoot != null)
            {
                _sessionRoot.SetActive(false);
                Destroy(_sessionRoot);
            }
            _sessionRoot = null;
            _world = null;
            _player = null;
            _interactor = null;
            _hud = null;
            _touch = null;
            _juice = null;
            TouchState.Reset();
        }

        private void SetControlEnabled(bool enabled)
        {
            if (_player != null) _player.ControlEnabled = enabled;
            if (_interactor != null) _interactor.ControlEnabled = enabled;
            if (_hud != null) _hud.HudEnabled = enabled || _state == State.Paused;
            if (_touch != null) _touch.LayerEnabled = enabled;
            if (!enabled)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void PauseGame()
        {
            if (_state != State.Playing) return;
            _state = State.Paused;
            if (_ui != null) _ui.FlashFade();
            SaveSession(showToast: false);
            SetControlEnabled(false);
            if (_hud != null) _hud.HudEnabled = false;
            _ui.Show(ShellUi.Screen.Pause);
        }

        public void ResumeGame()
        {
            if (_state != State.Paused) return;
            _state = State.Playing;
            _wasPointerLocked = false;
            _ui.HideAll();
            SetControlEnabled(true);
        }

        /// <summary>Creative inventory (Round A): pauses play
        /// like the pause menu; assignments persist per profile.</summary>
        public void OpenInventory()
        {
            if (_state != State.Playing) return;
            _state = State.Paused;
            SetControlEnabled(false);
            if (_hud != null) _hud.HudEnabled = false;
            _ui.OpenInventory();
        }

        public void CloseInventory()
        {
            if (_state != State.Paused || !InventoryOpen) return;
            FlushSettings(); // hotbar assignments are per profile
            ResumeGame();
        }

        /// <summary>Pause-menu time buttons. Setting a time
        /// enables the day/night cycle so the choice is visible
        /// (cycle off would force permanent noon).</summary>
        public void SetTimeOfDay(float t)
        {
            _timeOfDay = Mathf.Repeat(t, 1f);
            Settings.dayNightCycle = true;
            SaveSettings();
            ApplyDayNight();
        }

        public void QuitToTitle()
        {
            SaveSession(showToast: false);
            if (_ui != null) _ui.FlashFade();
            _state = State.Title;
            DestroySession();
            _sessionProfile = null;
            _sessionWorld = null;
            _sessionSlot = "";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            BuildPreview();
            _ui.Show(ShellUi.Screen.Home);
            ApplyDayNight();
        }

        /// <summary>
        /// Save edits + player state; sync folder; WebGL sync.
        /// The edits file and sync-folder zip are only rewritten
        /// when blocks actually changed (or force is set), so the
        /// 30s autosave stays cheap in large builds.
        /// </summary>
        public bool SaveSession(bool showToast, bool force = false)
        {
            if (_sessionProfile == null || _world == null || _player == null)
                return false;
            var data = new SlotSaveData
            {
                Edits = _world.Data.ExportEdits(),
                Player = new PlayerState
                {
                    x = _player.transform.position.x,
                    y = _player.transform.position.y,
                    z = _player.transform.position.z,
                    yaw = _player.Yaw,
                    pitch = _player.Pitch,
                    selectedSlot = _interactor.SelectedSlot,
                    timeOfDay = _timeOfDay,
                    flashlight = _player.FlashlightOn,
                    flying = _player.Flying,
                    hasState = true,
                },
            };
            bool editsChanged = _dirty || force;
            Store.LastErrorClear();
            bool ok = Store.SaveSlot(_sessionProfile.id, _sessionWorld,
                                     _sessionSlot, _sessionProfile.name, data,
                                     writeEdits: editsChanged);
            if (ok)
            {
                _dirty = false;
                if (editsChanged && !WebFileBridge.IsWebGl &&
                    !string.IsNullOrWhiteSpace(Settings.syncFolder))
                    Store.SyncExport(_sessionProfile.id, Settings.syncFolder);
                if (Store.LastError.Length > 0)
                    _ui.Toast(Store.LastError); // e.g. edit-cap truncation
            }
            else if (showToast || _state != State.Playing)
            {
                _ui.Toast("Save failed: " + Store.LastError);
            }
            WebFileBridge.Sync();
            return ok;
        }

        // --------------------------------------------------------- day / night

        /// <summary>
        /// timeOfDay 0..1 (0.5 = noon). Cycle off = permanent noon
        /// visuals, saved time preserved for when it is turned on.
        /// </summary>
        public void ApplyDayNight()
        {
            float t = Settings != null && Settings.dayNightCycle
                ? _timeOfDay : 0.5f;
            float elevation = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp01(elevation * 1.8f + 0.25f);
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elevation) * 1.9f)
                         * (elevation > -0.25f ? 1f : 0f);
            float night = 1f - day;
            Vector3 sunDir = Vector3.up;
            if (_sun != null)
            {
                float pitch = -12f + 68f * Mathf.Clamp01(elevation);
                float yaw = Mathf.Lerp(-75f, 75f,
                    Mathf.Clamp01((t - 0.25f) * 2f));
                _sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                // Loop 4: real URP sun. Noon 2.4 (ACES rolloff keeps
                // snow textured, not blown); dusk warm + dim; night
                // faint blue moonlight so caves/silhouettes read.
                float sunAmt = Mathf.Clamp01(elevation * 1.7f);
                _sun.intensity = 0.06f + sunAmt * 0.99f; // noon ~1.05, natural
                _sun.color = Color.Lerp(
                    new Color(0.45f, 0.58f, 0.95f),
                    Color.Lerp(new Color(1f, 0.62f, 0.40f),
                               new Color(1f, 0.97f, 0.92f),
                               Mathf.Clamp01(elevation * 2.2f)),
                    Mathf.Clamp01(elevation * 3f + 0.25f));
                sunDir = -_sun.transform.forward;
            }
            // Hemisphere ambient + sky globals (Loop 4 shader).
            Color ambientSky = Color.Lerp(
                new Color(0.10f, 0.13f, 0.24f),
                new Color(0.42f, 0.47f, 0.54f), day);
            ambientSky = Color.Lerp(ambientSky,
                new Color(0.62f, 0.42f, 0.34f), dusk * 0.55f);
            Color ambientGround = Color.Lerp(
                new Color(0.05f, 0.05f, 0.08f),
                new Color(0.32f, 0.30f, 0.26f), day);
            Shader.SetGlobalColor("_GecAmbientSky",
                new Color(ambientSky.r, ambientSky.g, ambientSky.b, night));
            Shader.SetGlobalColor("_GecAmbientGround", ambientGround);
            Color skyTop = Color.Lerp(new Color(0.015f, 0.03f, 0.09f),
                new Color(0.25f, 0.47f, 0.80f), day);
            skyTop = Color.Lerp(skyTop, new Color(0.24f, 0.30f, 0.55f),
                                dusk * 0.6f);
            Color horizon = Color.Lerp(new Color(0.05f, 0.07f, 0.14f),
                new Color(0.76f, 0.85f, 0.92f), day);
            horizon = Color.Lerp(horizon, new Color(0.95f, 0.62f, 0.40f),
                                 dusk * 0.8f);
            Shader.SetGlobalColor("_GecSkyTop",
                new Color(skyTop.r, skyTop.g, skyTop.b, night));
            Shader.SetGlobalColor("_GecSkyHorizon", horizon);
            Shader.SetGlobalVector("_GecSunDir", new Vector4(
                sunDir.x, sunDir.y, sunDir.z,
                Mathf.Clamp01(elevation * 2f + 0.15f)));
            Shader.SetGlobalColor("_GecSunColor",
                _sun != null ? _sun.color : Color.white);
            RenderSettings.fogColor = horizon;
            RenderSettings.ambientLight = ambientSky;
            // Swim fog: dense blue while the eye is underwater.
            bool inWater = _player != null && _player.InWaterNow;
            RenderSettings.fogStartDistance = inWater ? 1f : 55f;
            RenderSettings.fogEndDistance = inWater ? 26f : 135f;
            if (inWater)
                RenderSettings.fogColor = new Color(0.05f, 0.22f, 0.45f);
            if (_player != null && _player.Eye != null)
                _player.Eye.backgroundColor = horizon;
            if (_previewCamera != null)
                _previewCamera.backgroundColor = horizon;
        }

        // ------------------------------------------------------- export/import

        public void ExportProfile(ProfileInfo profile)
        {
            if (profile == null) return;
            if (WebFileBridge.IsWebGl)
            {
                byte[] bytes = Store.ExportProfileBytes(profile.id);
                if (bytes == null)
                {
                    _ui.ShowMessage("Export failed", Store.LastError);
                    return;
                }
                WebFileBridge.DownloadZip(
                    "GoodEnoughCraft-" +
                    ProfileStore.SanitizeSlotName(profile.name) + ".zip", bytes);
                _ui.Toast("Profile export downloaded.");
                return;
            }
            string dir = Path.Combine(Application.persistentDataPath, "exports");
            string dest = Path.Combine(dir,
                "GoodEnoughCraft-" +
                ProfileStore.SanitizeSlotName(profile.name) + ".zip");
            if (Store.ExportProfile(profile.id, dest))
                _ui.ShowMessage("Profile exported",
                    "Saved to:\n" + dest +
                    "\n\nCopy it anywhere; Import reads it back as a new profile.");
            else
                _ui.ShowMessage("Export failed", Store.LastError);
        }

        public void ImportProfile()
        {
            if (WebFileBridge.IsWebGl)
            {
                WebFileBridge.PickImportFile();
                return;
            }
            // Native picker first (Wade (e)); cancel/unavailable
            // falls back to typed-path entry.
            FilePicker.Pick("Import profile (.zip)",
                new[] { ".zip" }, picked =>
            {
                if (picked != null)
                {
                    string error = FilePicker.ValidatePickedFile(
                        picked, new[] { ".zip" },
                        ProfileStore.MaxImportBytes);
                    if (error != null)
                    {
                        _ui.ShowMessage("Import failed", error);
                        return;
                    }
                    ProfileInfo imported = Store.ImportProfile(picked);
                    if (imported == null)
                    {
                        _ui.ShowMessage("Import failed", Store.LastError);
                        return;
                    }
                    AfterImport(imported);
                    if (_state == State.Title)
                        _ui.Show(ShellUi.Screen.Manage);
                    return;
                }
                string hint = Path.Combine(
                    Application.persistentDataPath, "exports");
                _ui.ShowPrompt("Import profile zip path", hint + "/",
                    path =>
                {
                    ProfileInfo imported =
                        Store.ImportProfile((path ?? "").Trim());
                    if (imported == null)
                    {
                        _ui.ShowMessage("Import failed", Store.LastError);
                        return;
                    }
                    AfterImport(imported);
                    if (_state == State.Title)
                        _ui.Show(ShellUi.Screen.Manage);
                });
            });
        }

        /// <summary>
        /// After an import: select the new profile only at the title
        /// screen — never swap settings under a running/paused
        /// session.
        /// </summary>
        private void AfterImport(ProfileInfo imported)
        {
            if (_state == State.Title) SelectProfile(imported.id);
            AfterDataChange();
            _ui.Toast(_state == State.Title
                ? "Imported profile '" + imported.name + "'."
                : "Imported profile '" + imported.name +
                  "' (select it from the title screen).");
        }

        /// <summary>WebGL file-input callback (jslib SendMessage).</summary>
        public void OnWebImportBase64(string base64)
        {
            try
            {
                // ~36 MB zip ceiling for the base64 bridge; larger
                // archives must use a desktop build to import.
                if (base64 != null && base64.Length > 48 * 1024 * 1024)
                {
                    _ui.ShowMessage("Import failed",
                        "File too large for browser import (36 MB max).");
                    return;
                }
                byte[] bytes = Convert.FromBase64String(base64 ?? "");
                ProfileInfo imported = Store.ImportProfileBytes(bytes);
                if (imported == null)
                {
                    _ui.ShowMessage("Import failed", Store.LastError);
                    return;
                }
                AfterImport(imported);
                if (_state == State.Title)
                    _ui.Show(ShellUi.Screen.Manage);
            }
            catch (Exception e)
            {
                _ui.ShowMessage("Import failed", e.Message);
            }
        }

        /// <summary>Android SAF picker callback (Java plugin
        /// UnitySendMessage to this GameObject, named GameApp).</summary>
        public void OnNativeFilePicked(string path) =>
            FilePicker.OnAndroidPicked(path);

        /// <summary>My Music native picker (ShellUi Browse button).
        /// Callback receives a validated path or null.</summary>
        public void PickMusicFile(Action<string> callback)
        {
            FilePicker.Pick("Choose music file",
                new[] { ".mp3", ".ogg", ".wav" }, picked =>
            {
                if (picked == null) { callback(null); return; }
                string error = FilePicker.ValidatePickedFile(picked,
                    new[] { ".mp3", ".ogg", ".wav" },
                    200L * 1024 * 1024);
                if (error != null)
                {
                    _ui.ShowMessage("Music file", error);
                    callback(null);
                    return;
                }
                callback(picked);
            });
        }

        /// <summary>WebGL file-picker error callback (jslib).</summary>
        public void OnWebImportError(string message)
        {
            _ui.ShowMessage("Import failed",
                string.IsNullOrEmpty(message) ? "Unknown error." : message);
        }

        // -------------------------------------------------------------- update

        private bool _wasPointerLocked;
        private bool _wasInWater;
        private float _lockedSince = -100f;

        private void Update()
        {
            FilePicker.Poll();
            if (_settingsFlushAt > 0f && Time.time >= _settingsFlushAt)
                FlushSettings();
            if (_state == State.Title && _previewCamera != null)
            {
                _previewAngle += Time.deltaTime * 0.03f;
                int surface = TerrainGenerator.SurfaceHeight(
                    TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
                UpdatePreviewCamera(new Vector3(
                    TerrainGenerator.SpawnX + 0.5f, surface + 2f,
                    TerrainGenerator.SpawnZ + 0.5f));
            }

            if (_state == State.Playing)
            {
                if (Settings.dayNightCycle)
                {
                    _timeOfDay = (_timeOfDay + Time.deltaTime / 600f) % 1f;
                    ApplyDayNight();
                }
                bool inWaterNow = _player != null && _player.InWaterNow;
                if (inWaterNow != _wasInWater)
                {
                    _wasInWater = inWaterNow;
                    ApplyDayNight(); // swim fog in/out
                }
                _autosaveTimer -= Time.deltaTime;
                if (_autosaveTimer <= 0f)
                {
                    _autosaveTimer = 30f;
                    SaveSession(showToast: false);
                }
                bool inventoryPressed =
                    InputPoller.Pressed("inventory") ||
                    ConsumeTouchInventory();
                if (inventoryPressed) { OpenInventory(); return; }
                bool pausePressed = ConsumeTouchPause() ||
                    (InputPoller.Pressed("pause") &&
                     !_ui.RebindCapturing);
                // Esc exits pointer lock in the browser and the key
                // press itself may never reach the page; treat lock
                // loss during mouse play as pause.
                bool locked = _player != null && _player.PointerLocked;
                if (locked && !_wasPointerLocked) _lockedSince = Time.time;
                // Lock loss = Esc in the browser. Grace period: a
                // rejected relock request (Chrome cooldown after Esc)
                // flips locked->unlocked immediately and must not
                // instantly re-pause.
                if (_wasPointerLocked && !locked &&
                    Time.time - _lockedSince > 0.75f)
                    pausePressed = true;
                _wasPointerLocked = locked;
                if (pausePressed) PauseGame();
            }
            else if (_state == State.Paused)
            {
                if (InventoryOpen && !_ui.DialogOpen &&
                    (InputPoller.Pressed("inventory") ||
                     InputPoller.Pressed("pause") ||
                     ConsumeTouchInventory() || ConsumeTouchPause()))
                    CloseInventory();
                else if (_ui.Current == ShellUi.Screen.Pause &&
                    !_ui.DialogOpen &&
                    (InputPoller.Pressed("pause") || ConsumeTouchPause()))
                    ResumeGame();
            }
        }

        private bool ConsumeTouchInventory()
        {
            if (TouchState.InventoryPressCount == _inventoryPressSeen)
                return false;
            _inventoryPressSeen = TouchState.InventoryPressCount;
            return true;
        }

        private bool ConsumeTouchPause()
        {
            if (TouchState.PausePressCount == _pausePressSeen)
                return false;
            _pausePressSeen = TouchState.PausePressCount;
            return true;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            FlushSettings();
            if (_state == State.Playing) SaveSession(false);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) FlushSettings();
        }

        private void OnApplicationQuit()
        {
            if (_state == State.Playing || _state == State.Paused)
                SaveSession(false);
            FlushSettings();
            WebFileBridge.Sync();
        }
    }
}
