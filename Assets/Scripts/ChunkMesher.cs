using System;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Culled-face chunk meshing: a face is emitted only where the
    /// neighbouring block does not hide it. Vertex colours carry the
    /// graybox palette with a fixed per-direction shade.
    /// </summary>
    public static class ChunkMesher
    {
        // direction, shade, face-kind (0 side, 1 top, 2 bottom), 4 corners (CCW from outside)
        private static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        private static readonly float[] Shades = { 0.80f, 0.80f, 1.0f, 0.55f, 0.68f, 0.68f };
        private static readonly int[] FaceKinds = { 0, 0, 1, 2, 0, 0 };

        private static readonly Vector3[,] Corners =
        {
            // +X
            { new Vector3(1,0,1), new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(1,1,1) },
            // -X
            { new Vector3(0,0,0), new Vector3(0,0,1), new Vector3(0,1,1), new Vector3(0,1,0) },
            // +Y
            { new Vector3(0,1,1), new Vector3(1,1,1), new Vector3(1,1,0), new Vector3(0,1,0) },
            // -Y
            { new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(0,0,1) },
            // +Z
            { new Vector3(0,0,1), new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(0,1,1) },
            // -Z
            { new Vector3(1,0,0), new Vector3(0,0,0), new Vector3(0,1,0), new Vector3(1,1,0) },
        };

        private static bool FaceVisible(byte id, byte neighbour)
        {
            if (id == Blocks.Water) return neighbour == Blocks.Air;
            if (Blocks.IsOpaque(neighbour)) return false;
            if (neighbour == id) return false; // glass-glass, leaves handled by opaque
            return true;
        }

        /// <param name="getBlock">World-space block lookup.</param>
        public static MeshData Build(Func<int, int, int, byte> getBlock, Vector2Int chunkCoord)
        {
            var data = new MeshData();
            int originX = chunkCoord.x * TerrainGenerator.ChunkSize;
            int originZ = chunkCoord.y * TerrainGenerator.ChunkSize;

            for (int y = 0; y < TerrainGenerator.WorldHeight; y++)
            for (int lz = 0; lz < TerrainGenerator.ChunkSize; lz++)
            for (int lx = 0; lx < TerrainGenerator.ChunkSize; lx++)
            {
                int x = originX + lx;
                int z = originZ + lz;
                byte id = getBlock(x, y, z);
                if (id == Blocks.Air) continue;

                for (int d = 0; d < 6; d++)
                {
                    Vector3Int dir = Dirs[d];
                    byte neighbour = getBlock(x + dir.x, y + dir.y, z + dir.z);
                    if (!FaceVisible(id, neighbour)) continue;

                    Color color = Blocks.FaceColor(id, FaceKinds[d]);
                    float shade = Shades[d];
                    color = new Color(color.r * shade, color.g * shade,
                                      color.b * shade, color.a);
                    int baseIndex = data.Vertices.Count;
                    var origin = new Vector3(lx, y, lz);
                    for (int c = 0; c < 4; c++)
                    {
                        data.Vertices.Add(origin + Corners[d, c]);
                        data.Normals.Add(new Vector3(dir.x, dir.y, dir.z));
                        data.Colors.Add(color);
                    }
                    var indices = id == Blocks.Water || id == Blocks.Glass
                        ? data.WaterIndices : data.OpaqueIndices;
                    indices.Add(baseIndex + 0);
                    indices.Add(baseIndex + 1);
                    indices.Add(baseIndex + 2);
                    indices.Add(baseIndex + 0);
                    indices.Add(baseIndex + 2);
                    indices.Add(baseIndex + 3);
                    if (Blocks.IsSolid(id))
                    {
                        data.ColliderIndices.Add(baseIndex + 0);
                        data.ColliderIndices.Add(baseIndex + 1);
                        data.ColliderIndices.Add(baseIndex + 2);
                        data.ColliderIndices.Add(baseIndex + 0);
                        data.ColliderIndices.Add(baseIndex + 2);
                        data.ColliderIndices.Add(baseIndex + 3);
                    }
                }
            }
            return data;
        }
    }
}
