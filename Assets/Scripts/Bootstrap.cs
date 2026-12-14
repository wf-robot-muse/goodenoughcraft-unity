using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Builds the game in code at startup: materials, sun, fog, and
    /// the GameApp shell coordinator. No hand-edited scene YAML; the
    /// template SampleScene objects are disabled and replaced.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            // Frame pacing (Loop 4 fix: smoother movement /
            // phone performance): cap at 60 with vsync so frame
            // times are even instead of bursty; WebGL follows the
            // browser refresh.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                root.SetActive(false);

            // Resources/ so the shader is always included in player builds;
            // Shader.Find alone would be stripped (nothing references it).
            Shader shader = Resources.Load<Shader>("GrayboxVertexColor");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            // Procedural texture atlas (tools/make_atlas.py), in
            // Resources so it is never stripped from player builds.
            Texture2D atlas = Resources.Load<Texture2D>("atlas");
            if (atlas != null)
            {
                atlas.filterMode = FilterMode.Point;
                atlas.anisoLevel = 4;
            }
            // Shader globals default to zero; seed daylight before
            // the first frame (GameApp.ApplyDayNight takes over).
            Shader.SetGlobalColor("_GecAmbientSky",
                new Color(0.34f, 0.40f, 0.49f, 0f));
            Shader.SetGlobalColor("_GecAmbientGround",
                new Color(0.30f, 0.27f, 0.22f, 1f));
            Shader.SetGlobalColor("_GecSkyTop",
                new Color(0.20f, 0.42f, 0.78f, 0f));
            Shader.SetGlobalColor("_GecSkyHorizon",
                new Color(0.72f, 0.83f, 0.94f, 1f));
            Shader.SetGlobalVector("_GecSunDir",
                new Vector4(0.45f, 0.78f, -0.43f, 1f));
            Shader.SetGlobalColor("_GecSunColor", Color.white);
            Shader.SetGlobalColor("_GecFlashColor",
                new Color(1f, 0.95f, 0.85f, 0f));
            Shader.SetGlobalVector("_GecFlashPos", new Vector4(0, 0, 0, 30f));
            Shader.SetGlobalVector("_GecFlashDir", new Vector4(0, 0, 1, 0.82f));

            var opaqueMaterial = new Material(shader) { name = "GrayboxOpaque" };
            var waterMaterial = new Material(shader) { name = "GrayboxWater" };
            if (atlas != null)
            {
                opaqueMaterial.mainTexture = atlas;
                waterMaterial.mainTexture = atlas;
            }
            // Loop 4 materials: opaque = alpha-cutout leaves +
            // faint specular; water = transparent, double-sided
            // (visible from below), sun-glint specular, no shadow cast.
            opaqueMaterial.SetFloat("_Cutoff", 0.5f);
            opaqueMaterial.SetFloat("_Specular", 0.05f);
            waterMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            waterMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            waterMaterial.SetFloat("_ZWrite", 0f);
            waterMaterial.SetFloat("_Cull", 0f);
            waterMaterial.SetFloat("_Specular", 1f);
            waterMaterial.SetFloat("_CastShadow", 0f);
            waterMaterial.renderQueue = 3000;

            // Gradient sky + sun disc (Loop 4).
            Shader skyShader = Resources.Load<Shader>("GecSky");
            if (skyShader != null)
                RenderSettings.skybox = new Material(skyShader)
                    { name = "GecSky" };
            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Flat;

            Shader spriteShader = Shader.Find("Sprites/Default");
            var outlineMaterial = new Material(
                spriteShader != null ? spriteShader : shader) { color = Color.black };
            var crackMaterial = new Material(
                spriteShader != null ? spriteShader : shader)
            {
                color = new Color(0f, 0f, 0f, 0.45f),
            };
            crackMaterial.renderQueue = 3001;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.78f, 0.90f);
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 135f;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            // Named GameApp: the WebGL import bridge SendMessages here.
            var appGo = new GameObject("GameApp");
            var app = appGo.AddComponent<GameApp>();
            RenderQuality.Apply(null, sun);
            app.Init(opaqueMaterial, waterMaterial, outlineMaterial,
                     crackMaterial, sun);
            if (ScreenshotHarness.Requested(out string shotDir))
                appGo.AddComponent<ScreenshotHarness>().Init(app, shotDir);
        }
    }
}
