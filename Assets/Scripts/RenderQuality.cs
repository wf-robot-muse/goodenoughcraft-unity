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
    /// phone = balanced (1024 shadow map, 2 cascades, SSAO on),
    /// desktop = high (2048, 4 cascades), low = shadows small, no
    /// SSAO/bloom. Wade can override in Settings > Gameplay.
    /// </summary>
    public static class RenderQuality
    {
        public static string EffectiveTier(GameSettings settings)
        {
            string q = settings != null ? settings.graphicsQuality : "auto";
            if (q == "high" || q == "balanced" || q == "low") return q;
            bool phone = Application.isMobilePlatform ||
                         Input.touchSupported && Screen.height > Screen.width ||
                         Mathf.Min(Screen.width, Screen.height) < 600;
            return phone ? "balanced" : "high";
        }

        public static void Apply(GameSettings settings, Light sun)
        {
            string tier = EffectiveTier(settings);
            bool shadows = settings == null || settings.shadowsEnabled;
            var asset = GraphicsSettings.currentRenderPipeline
                as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                switch (tier)
                {
                    case "high":
                        asset.mainLightShadowmapResolution = 2048;
                        asset.shadowCascadeCount = 4;
                        asset.shadowDistance = 110f;
                        asset.msaaSampleCount = 4;
                        asset.renderScale = 1f;
                        break;
                    case "low":
                        asset.mainLightShadowmapResolution = 512;
                        asset.shadowCascadeCount = 1;
                        asset.shadowDistance = 55f;
                        asset.msaaSampleCount = 1;
                        asset.renderScale = 0.75f;
                        break;
                    default: // balanced (phone; Loop 4 fix perf:
                             // render scale + MSAA are the big
                             // phone costs, shadows/SSAO kept)
                        asset.mainLightShadowmapResolution = 1024;
                        asset.shadowCascadeCount = 2;
                        asset.shadowDistance = 70f;
                        asset.msaaSampleCount = 1;
                        asset.renderScale = 0.85f;
                        break;
                }
                SetSsao(asset, tier != "low", tier == "balanced");
            }
            if (sun != null)
            {
                sun.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                sun.shadowBias = 0.03f;
                sun.shadowNormalBias = 0.6f;
                sun.shadowNearPlane = 0.5f;
                sun.shadowStrength = 0.85f;
            }
            EnsurePostVolume(tier != "low");
            Debug.Log("GEC-RENDER tier=" + tier + " shadows=" + shadows);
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
