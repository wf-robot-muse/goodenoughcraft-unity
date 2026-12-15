using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 5 juice: pooled block-colored burst particles, block
    /// pop-out on break, place settle ghost, splash droplets.
    /// One ParticleSystem with manual Emit (no per-frame
    /// allocation), a fixed ring pool of pop cubes. Counts are
    /// exposed for harness proof.
    /// </summary>
    public sealed class JuiceFx : MonoBehaviour
    {
        /// <summary>Fixed ring pool index (unit-tested).</summary>
        public struct RingPool
        {
            private int _cursor;
            public int Capacity { get; }
            public RingPool(int capacity) { Capacity = capacity; _cursor = 0; }
            public int Next()
            {
                int index = _cursor;
                _cursor = (_cursor + 1) % Capacity;
                return index;
            }
        }

        private const int PopPoolSize = 8;
        private ParticleSystem _particles;
        private Material _particleMaterial;
        private Texture2D _particleTexture;
        private readonly GameObject[] _pops = new GameObject[PopPoolSize];
        private readonly float[] _popAge = new float[PopPoolSize];
        private readonly Vector3[] _popVelocity =
            new Vector3[PopPoolSize];
        private RingPool _popRing = new RingPool(PopPoolSize);
        private GameObject _settle;
        private float _settleAge = 1f;
        private Material _cubeMaterial;
        private readonly System.Random _rng = new System.Random(20261215);
        private readonly ParticleSystem.Particle[] _particleBuffer =
            new ParticleSystem.Particle[512];

        public int BurstCount { get; private set; }
        /// <summary>Tier particle density (RenderQuality):
        /// phone balanced 0.6, low 0.4 (heat round 2026-12-15).</summary>
        public static float ParticleScale = 1f;
        private static int ScaledCount(int count) =>
            Mathf.Max(1, Mathf.RoundToInt(count * ParticleScale));
        public int ParticlesEmitted { get; private set; }
        public int PopCount { get; private set; }
        public int SettleCount { get; private set; }
        /// <summary>Particle gravity multiplier (harness lowers
        /// it so a burst survives the screenshot wait at
        /// software-render frame rates).</summary>
        public float GravityScale = 1f;
        /// <summary>Harness: freeze ageing so pop/settle/particles
        /// survive the screenshot wait at software-render rates.</summary>
        public bool DebugFreeze;
        public int ActiveParticles =>
            _particles != null ? _particles.particleCount : 0;

        public void Init()
        {
            // Soft square sprite, generated (no asset).
            _particleTexture = new Texture2D(16, 16);
            var pixels = new Color32[256];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float d = Mathf.Max(Mathf.Abs(x - 7.5f),
                                    Mathf.Abs(y - 7.5f)) / 7.5f;
                byte a = (byte)(255f * Mathf.Clamp01(1.15f - d));
                pixels[y * 16 + x] = new Color32(255, 255, 255, a);
            }
            _particleTexture.SetPixels32(pixels);
            _particleTexture.Apply();
            Shader sprite = Shader.Find("Sprites/Default");
            _particleMaterial = new Material(sprite)
            {
                mainTexture = _particleTexture,
            };

            var go = new GameObject("JuiceParticles");
            go.transform.SetParent(transform, false);
            _particles = go.AddComponent<ParticleSystem>();
            var main = _particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 384;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _particles.emission;
            emission.enabled = false; // manual Emit only
            var shape = _particles.shape;
            shape.enabled = false;
            // Manual Emit on a stopped system never renders:
            // keep it playing (emission module disabled, so
            // only explicit Emit spawns).
            _particles.Play();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = _particleMaterial;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _cubeMaterial = new Material(sprite) { color = Color.white };
            for (int i = 0; i < PopPoolSize; i++)
            {
                _pops[i] = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _pops[i].name = "PopBlock" + i;
                DestroyObj(_pops[i].GetComponent<Collider>());
                _pops[i].transform.SetParent(transform, false);
                var r = _pops[i].GetComponent<MeshRenderer>();
                r.sharedMaterial = _cubeMaterial;
                r.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                _pops[i].SetActive(false);
                _popAge[i] = 1f;
            }
            _settle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _settle.name = "PlaceSettle";
            DestroyObj(_settle.GetComponent<Collider>());
            _settle.transform.SetParent(transform, false);
            var sr = _settle.GetComponent<MeshRenderer>();
            sr.sharedMaterial = _cubeMaterial;
            sr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            _settle.SetActive(false);
        }

        private static void DestroyObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            DestroyObj(_particleMaterial);
            DestroyObj(_particleTexture);
            DestroyObj(_cubeMaterial);
        }

        private float Rand(float lo, float hi) =>
            lo + (float)_rng.NextDouble() * (hi - lo);

        /// <summary>Block-colored burst (break / mine hits).</summary>
        public void Burst(Vector3 pos, byte blockId, int count,
                          float speed = 2.6f, float lifetimeScale = 1f)
        {
            BurstCount++;
            if (_particles == null) return;
            Color baseColor = Blocks.FaceColor(blockId, 0);
            int scaled = ScaledCount(count);
            for (int i = 0; i < scaled; i++)
            {
                float shade = Rand(0.75f, 1.15f);
                var emit = new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(Rand(-0.35f, 0.35f),
                                                 Rand(-0.35f, 0.35f),
                                                 Rand(-0.35f, 0.35f)),
                    velocity = new Vector3(Rand(-1f, 1f),
                                           Rand(0.2f, 1.4f),
                                           Rand(-1f, 1f)) * speed,
                    startLifetime = Rand(0.35f, 0.7f) * lifetimeScale,
                    startSize = Rand(0.05f, 0.11f),
                    startColor = new Color(
                        Mathf.Clamp01(baseColor.r * shade),
                        Mathf.Clamp01(baseColor.g * shade),
                        Mathf.Clamp01(baseColor.b * shade), 1f),
                };
                _particles.Emit(emit, 1);
                ParticlesEmitted++;
            }
        }

        /// <summary>Water splash droplets.</summary>
        public void Splash(Vector3 pos)
        {
            BurstCount++;
            if (_particles == null) return;
            for (int i = 0; i < ScaledCount(26); i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(Rand(-0.3f, 0.3f), 0f,
                                                 Rand(-0.3f, 0.3f)),
                    velocity = new Vector3(Rand(-0.8f, 0.8f),
                                           Rand(1.6f, 3.2f),
                                           Rand(-0.8f, 0.8f)),
                    startLifetime = Rand(0.3f, 0.55f),
                    startSize = Rand(0.04f, 0.08f),
                    startColor = new Color(0.65f, 0.82f, 0.98f, 0.9f),
                };
                _particles.Emit(emit, 1);
                ParticlesEmitted++;
            }
        }

        /// <summary>Mini block pops out and shrinks on break
        /// (Minecraft/Godot pop-out).</summary>
        public void PopOut(Vector3 pos, byte blockId)
        {
            PopCount++;
            int i = _popRing.Next();
            GameObject pop = _pops[i];
            if (pop == null) return;
            pop.SetActive(true);
            pop.transform.position = pos;
            pop.transform.rotation = Quaternion.Euler(
                Rand(0f, 40f), Rand(0f, 360f), 0f);
            pop.transform.localScale = Vector3.one * 0.32f;
            var r = pop.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", Blocks.FaceColor(blockId, 1));
            r.SetPropertyBlock(block);
            _popVelocity[i] = new Vector3(Rand(-0.7f, 0.7f),
                                          Rand(2.2f, 3.0f),
                                          Rand(-0.7f, 0.7f));
            _popAge[i] = 0f;
        }

        /// <summary>Placed block settle: ghost cube eases from
        /// 1.12 to 1.0 scale over 0.16s (place feedback).</summary>
        public void PlaceSettle(Vector3 pos, byte blockId)
        {
            SettleCount++;
            if (_settle == null) return;
            _settle.SetActive(true);
            _settle.transform.position = pos;
            _settle.transform.rotation = Quaternion.identity;
            var r = _settle.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            Color c = Blocks.FaceColor(blockId, 0);
            c.a = 0.22f;
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
            _settleAge = 0f;
        }

        private void Update()
        {
            if (DebugFreeze) return;
            float dt = Time.deltaTime;
            // Particle gravity (manual, cheap).
            if (_particles != null && _particles.particleCount > 0)
            {
                // Reused buffer: no per-frame allocation.
                int alive = _particles.GetParticles(_particleBuffer);
                var list = _particleBuffer;
                for (int i = 0; i < alive; i++)
                {
                    Vector3 v = list[i].velocity;
                    v.y -= 9.5f * GravityScale * dt;
                    list[i].velocity = v;
                }
                _particles.SetParticles(list, alive);
            }
            for (int i = 0; i < PopPoolSize; i++)
            {
                if (_popAge[i] >= 1f || _pops[i] == null ||
                    !_pops[i].activeSelf) continue;
                _popAge[i] += dt / 0.55f;
                _popVelocity[i].y -= 12f * dt;
                _pops[i].transform.position += _popVelocity[i] * dt;
                _pops[i].transform.Rotate(220f * dt, 300f * dt, 0f);
                float s = 0.32f * Mathf.Clamp01(1f - _popAge[i]);
                _pops[i].transform.localScale = Vector3.one *
                    Mathf.Max(0.001f, s);
                if (_popAge[i] >= 1f) _pops[i].SetActive(false);
            }
            if (_settle != null && _settle.activeSelf)
            {
                _settleAge += dt / 0.16f;
                float t = Mathf.Clamp01(_settleAge);
                float ease = 1f - (1f - t) * (1f - t);
                float s = Mathf.Lerp(1.12f, 1.0f, ease);
                _settle.transform.localScale = Vector3.one * s;
                if (t >= 1f) _settle.SetActive(false);
            }
        }
    }
}
