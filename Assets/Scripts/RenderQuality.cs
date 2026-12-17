using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 4 (Visuals): runtime render-quality tiers + post volume.
    /// One pipeline asset serves every platform (WebGL/Android use the
    /// Mobile quality level), so tiers are applied at runtime per
    /// form factor instead of editing pipeline assets per platform:
    /// phone = balanced (1024 shadow map, 2 cascades, SSAO on,
    /// renderScale 0.80, no bloom),
    /// desktop = high (2048, 4 cascades), low = shadows small, no
    /// SSAO/bloom. Wade can override in Settings > Gameplay.
    /// </summary>
    public static class RenderQuality
    {
        /// <summary>One tier's full cost profile (pure, unit-tested).
        /// Heat round 2026-12-15 (Wade: phone hot in Safari and
        /// Chrome): balanced trims pixel count, shadow distance,
        /// bloom, streaming budget and particle counts; 60 fps cap
        /// kept for the smoothness Wade asked for in Loop 4.</summary>
        public struct TierProfile
        {
            public int ShadowmapResolution;
            public int ShadowCascades;
            public float ShadowDistance;
            public int Msaa;
            public float RenderScale;
            public bool Ssao;
            public bool SsaoDownsample;
            public bool Bloom;
            public bool FlashlightShadow;
            public int FlashlightShadowResolution;
            public float StreamingBudgetMs;
            public int StreamingMaxBuilds;
            public float ParticleScale;
        }

        public static TierProfile ProfileFor(string tier)
        {
            switch (tier)
            {
                case "high":
                    return new TierProfile
                    {
                        ShadowmapResolution = 2048, ShadowCascades = 4,
                        ShadowDistance = 110f, Msaa = 4,
                        RenderScale = 1f, Ssao = true,
                        SsaoDownsample = false, Bloom = true,
                        FlashlightShadow = true,
                        FlashlightShadowResolution = 1024,
                        StreamingBudgetMs = 4f, StreamingMaxBuilds = 4,
                        ParticleScale = 1f,
                    };
                case "low":
                    return new TierProfile
                    {
                        ShadowmapResolution = 512, ShadowCascades = 1,
                        ShadowDistance = 55f, Msaa = 1,
                        RenderScale = 0.75f, Ssao = false,
                        SsaoDownsample = true, Bloom = false,
                        FlashlightShadow = false,
                        FlashlightShadowResolution = 256,
                        StreamingBudgetMs = 2f, StreamingMaxBuilds = 1,
                        ParticleScale = 0.4f,
                    };
                default: // balanced (phone)
                    return new TierProfile
                    {
                        ShadowmapResolution = 1024, ShadowCascades = 2,
                        ShadowDistance = 60f, Msaa = 1,
                        RenderScale = 0.80f, Ssao = true,
                        SsaoDownsample = true, Bloom = false,
                        FlashlightShadow = true,
                        FlashlightShadowResolution = 512,
                        StreamingBudgetMs = 2.5f,
                        StreamingMaxBuilds = 2, ParticleScale = 0.6f,
                    };
            }
        }

        /// <summary>Phone form factor, pure for tests. BUG fixed
        /// 2026-12-15: the old check (touch + portrait, or min
        /// dimension &lt; 600) classified a landscape iPhone in
        /// WebGL as desktop — device-pixel resolution (e.g.
        /// 2556x1179) fails both clauses — so auto ran the HIGH
        /// tier (renderScale 1, MSAA 4, 2048 shadows x4) on the
        /// phone. Physical short side via dpi separates phones
        /// (~2.6 in) from tablets (~5+ in) and touch desktops
        /// (dpi ~96, short side 8+ in).</summary>
        public static bool IsPhoneFormFactor(bool isMobilePlatform,
            bool touchSupported, int width, int height, float dpi)
        {
            if (isMobilePlatform) return true;
            if (!touchSupported) return false;
            int minDim = Mathf.Min(width, height);
            if (minDim < 600) return true; // CSS-pixel canvases
            if (dpi >= 150f && minDim / dpi < 3.4f) return true;
            return false;
        }

        public static string TierFor(GameSettings settings,
            bool isMobilePlatform, bool touchSupported,
            int width, int height, float dpi)
        {
            string q = settings != null ? settings.graphicsQuality
                                        : "auto";
            if (q == "high" || q == "balanced" || q == "low")
                return q;
            return IsPhoneFormFactor(isMobilePlatform, touchSupported,
                                     width, height, dpi)
                ? "balanced" : "high";
        }

        public static string EffectiveTier(GameSettings settings) =>
            TierFor(settings, Application.isMobilePlatform,
                    Input.touchSupported, Screen.width, Screen.height,
                    Screen.dpi);

        /// <summary>Flashlight shadow gate for the current tier
        /// (low = off, phone-heat protection).</summary>
        public static bool FlashlightShadowsEnabled { get; private set; }
            = true;

        public static void Apply(GameSettings settings, Light sun)
        {
            string tier = EffectiveTier(settings);
            TierProfile profile = ProfileFor(tier);
            bool shadows = settings == null || settings.shadowsEnabled;
            var asset = GraphicsSettings.currentRenderPipeline
                as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                asset.mainLightShadowmapResolution =
                    profile.ShadowmapResolution;
                asset.shadowCascadeCount = profile.ShadowCascades;
                asset.shadowDistance = profile.ShadowDistance;
                asset.msaaSampleCount = profile.Msaa;
                asset.renderScale = profile.RenderScale;
                // supportsAdditionalLightShadows setter is
                // internal in URP 17; set the serialized fields.
                SetPrivate(asset, "m_AdditionalLightShadowsSupported",
                           profile.FlashlightShadow && shadows);
                SetPrivate(asset, "m_AnyShadowsSupported", shadows);
                asset.additionalLightsShadowmapResolution =
                    profile.FlashlightShadowResolution;
                SetSsao(asset, profile.Ssao, profile.SsaoDownsample);
            }
            FlashlightShadowsEnabled =
                profile.FlashlightShadow && shadows;
            VoxelWorld.ConfigureStreaming(profile.StreamingBudgetMs,
                                          profile.StreamingMaxBuilds);
            JuiceFx.ParticleScale = profile.ParticleScale;
            if (sun != null)
            {
                sun.shadows = shadows ? LightShadows.Soft
                                      : LightShadows.None;
                sun.shadowBias = 0.03f;
                sun.shadowNormalBias = 0.6f;
                sun.shadowNearPlane = 0.5f;
                sun.shadowStrength = 0.85f;
            }
            EnsurePostVolume(profile.Bloom);
            Debug.Log("GEC-RENDER tier=" + tier + " shadows=" +
                      shadows + " renderScale=" + profile.RenderScale +
                      " shadowRes=" + profile.ShadowmapResolution +
                      " cascades=" + profile.ShadowCascades +
                      " shadowDist=" + profile.ShadowDistance +
                      " msaa=" + profile.Msaa + " ssao=" +
                      profile.Ssao + " bloom=" + profile.Bloom +
                      " streamMs=" + profile.StreamingBudgetMs +
                      " particleScale=" + profile.ParticleScale +
                      " screen=" + Screen.width + "x" + Screen.height +
                      " dpi=" + Screen.dpi.ToString("F0") +
                      " touch=" + Input.touchSupported);
        }

        private static void SetPrivate(object target, string field,
                                       object value)
        {
            FieldInfo fi = target.GetType().GetField(field,
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (fi != null) fi.SetValue(target, value);
        }

        private static void SetSsao(UniversalRenderPipelineAsset asset,
                                    bool on, bool downsample)
        {
            if (asset.rendererDataList == null) return;
            foreach (ScriptableRendererData data in asset.rendererDataList)
            {
                if (data == null) continue;
                ScreenSpaceAmbientOcclusion ssao = null;
                foreach (ScriptableRendererFeature f in data.rendererFeatures)
                    if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
                if (ssao == null && on)
                {
                    ssao = ScriptableObject.CreateInstance<
                        ScreenSpaceAmbientOcclusion>();
                    ssao.name = "ScreenSpaceAmbientOcclusion";
                    data.rendererFeatures.Add(ssao);
                    ssao.Create();
                }
                if (ssao == null) continue;
                // Tune via the serialized settings struct (no public
                // setter in URP 17): subtle intensity, voxel-scale radius.
                FieldInfo field = typeof(ScreenSpaceAmbientOcclusion)
                    .GetField("m_Settings",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    object boxed = field.GetValue(ssao);
                    var t = boxed.GetType();
                    void Set(string name, object value)
                    {
                        FieldInfo fi = t.GetField(name);
                        if (fi != null) fi.SetValue(boxed, value);
                    }
                    Set("Intensity", 0.55f);
                    Set("Radius", 0.35f);
                    Set("DirectLightingStrength", 0.35f);
                    Set("Downsample", downsample);
                    field.SetValue(ssao, boxed);
                }
                ssao.SetActive(on);
                data.SetDirty();
            }
        }

        private static Volume _volume;

        /// <summary>ACES tonemapping + gentle grade + subtle bloom.
        /// Created in code so no scene/volume asset edits are needed.</summary>
        public static void EnsurePostVolume(bool bloomOn)
        {
            if (_volume == null)
            {
                var go = new GameObject("GecPostVolume");
                Object.DontDestroyOnLoad(go);
                _volume = go.AddComponent<Volume>();
                _volume.isGlobal = true;
                _volume.priority = 10f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var tonemap = profile.Add<Tonemapping>(true);
                tonemap.mode.overrideState = true;
                tonemap.mode.value = TonemappingMode.ACES;
                var grade = profile.Add<ColorAdjustments>(true);
                grade.postExposure.overrideState = true;
                grade.postExposure.value = -0.05f;
                grade.contrast.overrideState = true;
                grade.contrast.value = 4f;
                grade.saturation.overrideState = true;
                grade.saturation.value = 6f;
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 1.05f;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.18f;
                bloom.scatter.overrideState = true;
                bloom.scatter.value = 0.6f;
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.overrideState = true;
                vignette.intensity.value = 0.10f;
                vignette.smoothness.overrideState = true;
                vignette.smoothness.value = 0.55f;
                _volume.profile = profile;
            }
            if (_volume.profile != null &&
                _volume.profile.TryGet<Bloom>(out Bloom b))
                b.active = bloomOn;
        }

        public static void ConfigureCamera(Camera cam)
        {
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null)
                data = cam.gameObject.AddComponent<
                    UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
        }
    }
}
