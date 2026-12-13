using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Plain (non-MonoBehaviour) voxel storage: generated chunks plus
    /// an in-memory edit overlay. Edits survive chunk unload/reload
    /// for the session; disk persistence is Loop 3. Kept Unity-object
    /// free so EditMode tests can exercise it directly.
    /// </summary>
    public sealed class WorldData
    {
        private readonly Dictionary<Vector2Int, byte[]> _chunks =
            new Dictionary<Vector2Int, byte[]>();
        private readonly Dictionary<Vector3Int, byte> _edits =
            new Dictionary<Vector3Int, byte>();

        public int LoadedChunkCount => _chunks.Count;
        public int EditCount => _edits.Count;

        public static int FloorDiv(int a, int b)
        {
            int q = a / b;
            if (a % b != 0 && (a < 0) != (b < 0)) q--;
            return q;
        }

        public static Vector2Int ChunkCoordOf(int x, int z) => new Vector2Int(
            FloorDiv(x, TerrainGenerator.ChunkSize),
            FloorDiv(z, TerrainGenerator.ChunkSize));

        public bool IsChunkLoaded(Vector2Int coord) => _chunks.ContainsKey(coord);

        public byte[] EnsureChunk(Vector2Int coord)
        {
            if (_chunks.TryGetValue(coord, out byte[] existing)) return existing;
            byte[] blocks = TerrainGenerator.GenerateChunk(coord.x, coord.y);
            // Re-apply session edits that fall in this chunk.
            foreach (KeyValuePair<Vector3Int, byte> edit in _edits)
            {
                if (ChunkCoordOf(edit.Key.x, edit.Key.z) != coord) continue;
                int lx = edit.Key.x - coord.x * TerrainGenerator.ChunkSize;
                int lz = edit.Key.z - coord.y * TerrainGenerator.ChunkSize;
                if (edit.Key.y < 0 || edit.Key.y >= TerrainGenerator.WorldHeight) continue;
                blocks[TerrainGenerator.Index(lx, edit.Key.y, lz)] = edit.Value;
            }
            _chunks[coord] = blocks;
            return blocks;
        }

        public void UnloadChunk(Vector2Int coord) => _chunks.Remove(coord);

        public byte GetBlock(int x, int y, int z)
        {
            if (y < 0) return Blocks.Stone;
            if (y >= TerrainGenerator.WorldHeight) return Blocks.Air;
            Vector2Int coord = ChunkCoordOf(x, z);
            if (!_chunks.TryGetValue(coord, out byte[] blocks)) return Blocks.Air;
            int lx = x - coord.x * TerrainGenerator.ChunkSize;
            int lz = z - coord.y * TerrainGenerator.ChunkSize;
            return blocks[TerrainGenerator.Index(lx, y, lz)];
        }

        /// <summary>Set a block; returns chunk coords whose meshes are now stale.</summary>
        public List<Vector2Int> SetBlock(int x, int y, int z, byte id)
        {
            var dirty = new List<Vector2Int>();
            if (y < 0 || y >= TerrainGenerator.WorldHeight) return dirty;
            _edits[new Vector3Int(x, y, z)] = id;
            Vector2Int coord = ChunkCoordOf(x, z);
            byte[] blocks = EnsureChunk(coord);
            int lx = x - coord.x * TerrainGenerator.ChunkSize;
            int lz = z - coord.y * TerrainGenerator.ChunkSize;
            blocks[TerrainGenerator.Index(lx, y, lz)] = id;
            dirty.Add(coord);
            if (lx == 0) dirty.Add(coord + Vector2Int.left);
            if (lx == TerrainGenerator.ChunkSize - 1) dirty.Add(coord + Vector2Int.right);
            if (lz == 0) dirty.Add(coord + Vector2Int.down);
            if (lz == TerrainGenerator.ChunkSize - 1) dirty.Add(coord + Vector2Int.up);
            return dirty;
        }
    }
}
