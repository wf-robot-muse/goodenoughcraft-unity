using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Plain (non-MonoBehaviour) voxel storage: generated chunks plus
    /// an edit overlay. Edits survive chunk unload/reload and are
    /// exported to / imported from the slot save (Loop 3). Kept Unity-object
    /// free so EditMode tests can exercise it directly.
    /// </summary>
    public sealed class WorldData
    {
        private readonly Dictionary<Vector2Int, byte[]> _chunks =
            new Dictionary<Vector2Int, byte[]>();
        private readonly Dictionary<Vector3Int, byte> _edits =
            new Dictionary<Vector3Int, byte>();
        private readonly Dictionary<Vector2Int, List<Vector3Int>> _editsByChunk =
            new Dictionary<Vector2Int, List<Vector3Int>>();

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

        /// <summary>All session edits, for slot saving.</summary>
        public List<BlockEdit> ExportEdits()
        {
            var list = new List<BlockEdit>(_edits.Count);
            foreach (KeyValuePair<Vector3Int, byte> pair in _edits)
                list.Add(new BlockEdit
                {
                    x = pair.Key.x, y = pair.Key.y, z = pair.Key.z,
                    id = pair.Value,
                });
            return list;
        }

        /// <summary>Replace the edit overlay from a loaded slot save.</summary>
        public void ImportEdits(List<BlockEdit> edits)
        {
            _edits.Clear();
            _editsByChunk.Clear();
            _chunks.Clear();
            if (edits == null) return;
            foreach (BlockEdit e in edits)
            {
                if (e == null || e.y < 0 || e.y >= TerrainGenerator.WorldHeight)
                    continue;
                if (e.id < 0 || e.id > Blocks.Cactus) continue;
                var cell = new Vector3Int(e.x, e.y, e.z);
                if (!_edits.ContainsKey(cell))
                {
                    Vector2Int chunk = ChunkCoordOf(e.x, e.z);
                    if (!_editsByChunk.TryGetValue(chunk, out List<Vector3Int> cells))
                        _editsByChunk[chunk] = cells = new List<Vector3Int>();
                    cells.Add(cell);
                }
                _edits[cell] = (byte)e.id;
            }
        }

        public byte[] EnsureChunk(Vector2Int coord)
        {
            if (_chunks.TryGetValue(coord, out byte[] existing)) return existing;
            byte[] blocks = TerrainGenerator.GenerateChunk(coord.x, coord.y);
            // Re-apply session edits that fall in this chunk.
            if (_editsByChunk.TryGetValue(coord, out List<Vector3Int> cells))
            {
                foreach (Vector3Int cell in cells)
                {
                    int lx = cell.x - coord.x * TerrainGenerator.ChunkSize;
                    int lz = cell.z - coord.y * TerrainGenerator.ChunkSize;
                    blocks[TerrainGenerator.Index(lx, cell.y, lz)] = _edits[cell];
                }
            }
            _chunks[coord] = blocks;
            return blocks;
        }

        public void UnloadChunk(Vector2Int coord)
        {
            _chunks.Remove(coord);
            if (_cacheCoord == coord) _cacheBlocks = null;
        }

        public List<Vector2Int> LoadedCoords() => new List<Vector2Int>(_chunks.Keys);

        private Vector2Int _cacheCoord = new Vector2Int(int.MaxValue, 0);
        private byte[] _cacheBlocks;

        public byte GetBlock(int x, int y, int z)
        {
            if (y < 0) return Blocks.Stone;
            if (y >= TerrainGenerator.WorldHeight) return Blocks.Air;
            Vector2Int coord = ChunkCoordOf(x, z);
            byte[] blocks;
            if (coord == _cacheCoord && _cacheBlocks != null)
                blocks = _cacheBlocks;
            else
            {
                if (!_chunks.TryGetValue(coord, out blocks))
                {
                    _cacheCoord = coord;
                    _cacheBlocks = null;
                    return Blocks.Air;
                }
                _cacheCoord = coord;
                _cacheBlocks = blocks;
            }
            int lx = x - coord.x * TerrainGenerator.ChunkSize;
            int lz = z - coord.y * TerrainGenerator.ChunkSize;
            return blocks[TerrainGenerator.Index(lx, y, lz)];
        }

        /// <summary>Set a block; returns chunk coords whose meshes are now stale.</summary>
        public List<Vector2Int> SetBlock(int x, int y, int z, byte id)
        {
            var dirty = new List<Vector2Int>();
            if (y < 0 || y >= TerrainGenerator.WorldHeight) return dirty;
            var cell = new Vector3Int(x, y, z);
            if (!_edits.ContainsKey(cell))
            {
                Vector2Int cellChunk = ChunkCoordOf(x, z);
                if (!_editsByChunk.TryGetValue(cellChunk, out List<Vector3Int> list))
                    _editsByChunk[cellChunk] = list = new List<Vector3Int>();
                list.Add(cell);
            }
            _edits[cell] = id;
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
