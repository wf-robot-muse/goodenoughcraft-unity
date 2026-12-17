using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Minecraft-style world border (Wade decision (d) 2026-12-17):
    /// striped translucent wall at +/-30,000 blocks, movement
    /// blocked, dig/place beyond rejected. Scaled down from
    /// Minecraft's +/-29,999,984 because float precision degrades
    /// far sooner here; 30,000 is still hours of sprint-flying.
    /// Pure clamp/inside math is unit-tested; the visual is four
    /// striped quads shown only near the border, following the
    /// player along each axis (Minecraft border look).
    /// </summary>
    public static class WorldBorder
    {
        public const float Limit = 30000f;
        /// <summary>Wall quads appear within this distance.</summary>
        public const float VisibleRange = 160f;

        public static Vector3 ClampPosition(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -Limit + 0.4f, Limit - 0.4f);
            p.z = Mathf.Clamp(p.z, -Limit + 0.4f, Limit - 0.4f);
            return p;
        }

        public static bool IsCellAllowed(int x, int z) =>
            x >= -Limit && x < Limit && z >= -Limit && z < Limit;

        public static bool NearBorder(Vector3 p) =>
            Mathf.Abs(p.x) > Limit - VisibleRange ||
            Mathf.Abs(p.z) > Limit - VisibleRange;
    }

    /// <summary>Striped border wall visual; follows the player.</summary>
    public sealed class WorldBorderVisual : MonoBehaviour
    {
        private Transform _focus;
        private readonly GameObject[] _walls = new GameObject[4];

        public void Init(Transform focus)
        {
            _focus = focus;
            Material mat = MakeStripeMaterial();
            for (int i = 0; i < 4; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "WorldBorderWall" + i;
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.transform.SetParent(transform, false);
                go.SetActive(false);
                _walls[i] = go;
            }
        }

        private static Material MakeStripeMaterial()
        {
            // Diagonal cyan stripes, Minecraft border style.
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                bool stripe = ((x + y) % 32) < 16;
                tex.SetPixel(x, y, stripe
                    ? new Color(0.25f, 0.75f, 0.95f, 0.55f)
                    : new Color(0.1f, 0.45f, 0.75f, 0.25f));
            }
            tex.Apply();
            // Resources shader: always included in builds
            // (URP/Unlit via Shader.Find was stripped -> null).
            Shader shader = Resources.Load<Shader>("GecBorder");
            var mat = new Material(shader)
            {
                mainTexture = tex,
                mainTextureScale = new Vector2(64f, 16f),
            };
            mat.renderQueue = 3005;
            return mat;
        }

        private void LateUpdate()
        {
            if (_focus == null || _walls[0] == null) return;
            Vector3 p = _focus.position;
            float L = WorldBorder.Limit;
            float range = WorldBorder.VisibleRange;
            // East/west walls (x = +/-L), segment follows player z.
            Place(_walls[0], p.x > L - range,
                  new Vector3(L, 64f, p.z), Quaternion.Euler(0, 90, 0));
            Place(_walls[1], p.x < -L + range,
                  new Vector3(-L, 64f, p.z), Quaternion.Euler(0, 90, 0));
            // North/south walls (z = +/-L), segment follows player x.
            Place(_walls[2], p.z > L - range,
                  new Vector3(p.x, 64f, L), Quaternion.identity);
            Place(_walls[3], p.z < -L + range,
                  new Vector3(p.x, 64f, -L), Quaternion.identity);
        }

        private static void Place(GameObject wall, bool show,
                                  Vector3 pos, Quaternion rot)
        {
            if (wall.activeSelf != show) wall.SetActive(show);
            if (!show) return;
            wall.transform.position = pos;
            wall.transform.rotation = rot;
            wall.transform.localScale = new Vector3(512f, 160f, 1f);
        }

        public bool AnyWallVisible
        {
            get
            {
                foreach (GameObject w in _walls)
                    if (w != null && w.activeSelf) return true;
                return false;
            }
        }
    }
}
