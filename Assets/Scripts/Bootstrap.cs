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
            Shader.SetGlobalColor("_GecDayTint", Color.white);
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
            waterMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            waterMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            waterMaterial.SetFloat("_ZWrite", 0f);
            waterMaterial.renderQueue = 3000;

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
            sun.intensity = 1.15f;
            sunGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            // Named GameApp: the WebGL import bridge SendMessages here.
            var appGo = new GameObject("GameApp");
            var app = appGo.AddComponent<GameApp>();
            app.Init(opaqueMaterial, waterMaterial, outlineMaterial,
                     crackMaterial, sun);
            if (ScreenshotHarness.Requested(out string shotDir))
                appGo.AddComponent<ScreenshotHarness>().Init(app, shotDir);
        }
    }
}
