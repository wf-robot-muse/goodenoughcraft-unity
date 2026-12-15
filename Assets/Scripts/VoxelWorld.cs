using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Streaming chunk manager: keeps a radius of chunks meshed around
    /// the player, builds a few per frame nearest-first, unloads far
    /// chunks (edits persist in WorldData). Remeshes on edit.
    /// </summary>
    public sealed class VoxelWorld : MonoBehaviour
    {
        public const int ViewRadius = 6;
        // Tier-tuned by RenderQuality (heat round 2026-12-15):
        // phone balanced builds fewer chunks per frame so
        // streaming CPU spreads out instead of spiking.
        private static float BuildBudgetMs = 4f;
        private static int MaxBuildsPerFrame = 4;
        public static void ConfigureStreaming(float budgetMs,
                                              int maxBuilds)
        {
            BuildBudgetMs = Mathf.Max(0.5f, budgetMs);
            MaxBuildsPerFrame = Mathf.Max(1, maxBuilds);
        }
        public static float StreamingBudgetMs => BuildBudgetMs;
        public static int StreamingMaxBuilds => MaxBuildsPerFrame;
        // Reused work lists: no per-frame allocation while
        // streaming (GC spikes read as hitches / heat).
        private readonly List<Vector2Int> _pending =
            new List<Vector2Int>();
        private readonly List<Vector2Int> _far =
            new List<Vector2Int>();
        private Vector2Int _sortCenter;
        private readonly System.Comparison<Vector2Int> _byDistance;
        public VoxelWorld()
        {
            _byDistance = (a, b) =>
                (a - _sortCenter).sqrMagnitude.CompareTo(
                    (b - _sortCenter).sqrMagnitude);
        }

        public WorldData Data { get; } = new WorldData();
        public Transform Focus { get; set; }

        private Material _opaqueMaterial;
        private Material _waterMaterial;
        private readonly Dictionary<Vector2Int, ChunkView> _views =
            new Dictionary<Vector2Int, ChunkView>();
        private readonly HashSet<Vector2Int> _dirty = new HashSet<Vector2Int>();
        private Vector2Int _focusChunk = new Vector2Int(int.MaxValue, int.MaxValue);
        private float _rescanTimer;

        public void Init(Material opaqueMaterial, Material waterMaterial)
        {
            _opaqueMaterial = opaqueMaterial;
            _waterMaterial = waterMaterial;
        }

        public byte GetBlock(int x, int y, int z) => Data.GetBlock(x, y, z);

        public bool IsLoadedAt(Vector3 worldPos)
        {
            var coord = WorldData.ChunkCoordOf(
                Mathf.FloorToInt(worldPos.x), Mathf.FloorToInt(worldPos.z));
            return _views.ContainsKey(coord);
        }

        /// <summary>Synchronously build a small radius (spawn safety).</summary>
        public void BuildImmediate(Vector3 around, int radius)
        {
            var center = WorldData.ChunkCoordOf(
                Mathf.FloorToInt(around.x), Mathf.FloorToInt(around.z));
            for (int dx = -radius; dx <= radius; dx++)
            for (int dz = -radius; dz <= radius; dz++)
                BuildChunk(center + new Vector2Int(dx, dz));
            _focusChunk = center;
        }

        public void SetBlockAndRemesh(int x, int y, int z, byte id)
        {
            foreach (Vector2Int coord in Data.SetBlock(x, y, z, id))
            {
                if (_views.ContainsKey(coord)) BuildChunk(coord);
                else _dirty.Add(coord);
            }
        }

        private void BuildChunk(Vector2Int coord)
        {
            // Neighbour data must exist or border faces cull wrong.
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                Data.EnsureChunk(coord + new Vector2Int(dx, dz));

            if (!_views.TryGetValue(coord, out ChunkView view))
            {
                var go = new GameObject();
                go.transform.SetParent(transform, false);
                view = go.AddComponent<ChunkView>();
                view.Init(coord, _opaqueMaterial, _waterMaterial);
                _views[coord] = view;
            }
            view.Apply(ChunkMesher.Build(Data.GetBlock, coord));
            _dirty.Remove(coord);
        }

        private void Update()
        {
            if (Focus == null) return;
            _rescanTimer -= Time.deltaTime;
            var center = WorldData.ChunkCoordOf(
                Mathf.FloorToInt(Focus.position.x), Mathf.FloorToInt(Focus.position.z));
            if (center != _focusChunk || _rescanTimer <= 0f)
            {
                _focusChunk = center;
                _rescanTimer = 1f;
                Rescan(center);
            }

            if (_dirty.Count == 0) return;
            _pending.Clear();
            _pending.AddRange(_dirty);
            _sortCenter = center;
            _pending.Sort(_byDistance);
            var pending = _pending;
            // Time-budgeted: always build at least the nearest chunk,
            // then keep going while this frame has budget. Fixed
            // 2/frame both starved streaming and spiked frames when
            // a chunk was expensive (reads as clunky physics).
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int built = 0;
            foreach (Vector2Int coord in pending)
            {
                if (built >= MaxBuildsPerFrame) break;
                if (built > 0 && watch.ElapsedMilliseconds > BuildBudgetMs)
                    break;
                BuildChunk(coord);
                built++;
            }
        }

        private void Rescan(Vector2Int center)
        {
            for (int dx = -ViewRadius; dx <= ViewRadius; dx++)
            for (int dz = -ViewRadius; dz <= ViewRadius; dz++)
            {
                if (dx * dx + dz * dz > (ViewRadius + 0.5f) * (ViewRadius + 0.5f)) continue;
                var coord = center + new Vector2Int(dx, dz);
                if (!_views.ContainsKey(coord)) _dirty.Add(coord);
            }
            _far.Clear();
            var far = _far;
            foreach (KeyValuePair<Vector2Int, ChunkView> pair in _views)
            {
                Vector2Int d = pair.Key - center;
                if (Mathf.Abs(d.x) > ViewRadius + 1 || Mathf.Abs(d.y) > ViewRadius + 1)
                    far.Add(pair.Key);
            }
            foreach (Vector2Int coord in far)
            {
                Destroy(_views[coord].gameObject);
                _views.Remove(coord);
                _dirty.Remove(coord);
                Data.UnloadChunk(coord);
            }
            // Neighbour data ensured for meshing must not accumulate.
            foreach (Vector2Int coord in Data.LoadedCoords())
            {
                Vector2Int d = coord - center;
                if (Mathf.Abs(d.x) > ViewRadius + 2 || Mathf.Abs(d.y) > ViewRadius + 2)
                    Data.UnloadChunk(coord);
            }
        }
    }
}
