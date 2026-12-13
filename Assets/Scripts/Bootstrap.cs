using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Builds the whole graybox in code at startup: world, player,
    /// interaction, HUD, sun, fog. No hand-edited scene YAML; the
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

            var opaqueMaterial = new Material(shader) { name = "GrayboxOpaque" };
            var waterMaterial = new Material(shader) { name = "GrayboxWater" };
            waterMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            waterMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            waterMaterial.SetFloat("_ZWrite", 0f);
            waterMaterial.renderQueue = 3000;

            var outlineMaterial = new Material(shader) { name = "GrayboxOutline" };
            // Outline/crack cubes carry no vertex colours; tint via _Alpha
            // plus a dark colour baked by the primitive's default white
            // vertex colour scaled in the shader is not available, so use
            // unlit black through Sprites/Default when present.
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                outlineMaterial = new Material(spriteShader) { color = Color.black };
            }
            var crackMaterial = new Material(spriteShader != null ? spriteShader : shader)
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

            var worldGo = new GameObject("VoxelWorld");
            var world = worldGo.AddComponent<VoxelWorld>();
            world.Init(opaqueMaterial, waterMaterial);

            int spawnSurface = TerrainGenerator.SurfaceHeight(
                TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
            var spawn = new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                    spawnSurface + 2.05f,
                                    TerrainGenerator.SpawnZ + 0.5f);
            world.BuildImmediate(spawn, 2);

            var playerGo = new GameObject("Player");
            var player = playerGo.AddComponent<PlayerController>();
            player.Init(world, spawn);
            world.Focus = playerGo.transform;

            var interactor = playerGo.AddComponent<BlockInteractor>();
            interactor.Init(world, player, outlineMaterial, crackMaterial);

            var hudGo = new GameObject("GrayboxHud");
            var hud = hudGo.AddComponent<GrayboxHud>();
            hud.Init(player, interactor);

            Debug.Log($"GoodEnoughCraft graybox ready. Spawn {spawn}, " +
                      $"chunks loaded {world.Data.LoadedChunkCount}.");
        }
    }
}
