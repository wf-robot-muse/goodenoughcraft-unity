using System;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Culled-face chunk meshing: a face is emitted only where the
    /// neighbouring block does not hide it. UVs sample the procedural
    /// texture atlas; vertex colours carry per-vertex AO.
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

        // Loop 4: real NdotL lighting does directional shading;
        // vertex colour is AO only (bottom faces keep a slight
        // baked dim so cave ceilings read). 
        private static readonly float[] Shades = { 1.0f, 1.0f, 1.0f, 0.82f, 1.0f, 1.0f };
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

        private static void AddQuad(System.Collections.Generic.List<int> indices,
                                    int baseIndex, bool flip)
        {
            if (!flip)
            {
                indices.Add(baseIndex + 0);
                indices.Add(baseIndex + 1);
                indices.Add(baseIndex + 2);
                indices.Add(baseIndex + 0);
                indices.Add(baseIndex + 2);
                indices.Add(baseIndex + 3);
            }
            else
            {
                indices.Add(baseIndex + 1);
                indices.Add(baseIndex + 2);
                indices.Add(baseIndex + 3);
                indices.Add(baseIndex + 1);
                indices.Add(baseIndex + 3);
                indices.Add(baseIndex + 0);
            }
        }

        // Softened (fix round 3): 0.42 corners read as weird dark
        // highlighting on placed blocks against neighbours.
        private static readonly float[] AoLevels = { 0.55f, 0.72f, 0.86f, 1.0f };

        /// <summary>
        /// Classic voxel per-vertex AO: occlusion from the two edge
        /// neighbours and the corner neighbour in the face plane.
        /// </summary>
        private static float AmbientOcclusion(
            Func<int, int, int, byte> getBlock,
            int x, int y, int z, int face, Vector3 corner)
        {
            Vector3Int dir = Dirs[face];
            int bx = x + dir.x, by = y + dir.y, bz = z + dir.z;
            // Tangent axes for this face.
            int axisA = face < 2 ? 2 : 0;       // z for +-X, x otherwise
            int axisB = face >= 2 && face < 4 ? 2 : 1; // z for +-Y, y else
            int[] baseCell = { bx, by, bz };
            float[] cornerArr = { corner.x, corner.y, corner.z };
            int offA = cornerArr[axisA] > 0.5f ? 1 : -1;
            int offB = cornerArr[axisB] > 0.5f ? 1 : -1;

            bool Solid(int[] cell) =>
                Blocks.IsOpaque(getBlock(cell[0], cell[1], cell[2]));

            int[] sideA = (int[])baseCell.Clone(); sideA[axisA] += offA;
            int[] sideB = (int[])baseCell.Clone(); sideB[axisB] += offB;
            int[] cornerCell = (int[])baseCell.Clone();
            cornerCell[axisA] += offA;
            cornerCell[axisB] += offB;
            bool s1 = Solid(sideA), s2 = Solid(sideB), sc = Solid(cornerCell);
            int level = s1 && s2 ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) +
                                            (sc ? 1 : 0));
            return AoLevels[level];
        }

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

                    // Vertex colour is now shading only (texture
                    // carries the albedo): directional shade x
                    // per-vertex ambient occlusion.
                    float shade = Shades[d];
                    float alpha = Blocks.FaceColor(id, FaceKinds[d]).a;
                    Vector2Int tile = Blocks.Tile(id, FaceKinds[d]);
                    int baseIndex = data.Vertices.Count;
                    var origin = new Vector3(lx, y, lz);
                    var ao = new float[4];
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 corner = Corners[d, c];
                        data.Vertices.Add(origin + corner);
                        data.Normals.Add(new Vector3(dir.x, dir.y, dir.z));
                        ao[c] = id == Blocks.Water || id == Blocks.Glass
                            ? 1f
                            : AmbientOcclusion(getBlock, x, y, z, d, corner);
                        float light = shade * ao[c];
                        data.Colors.Add(new Color(light, light, light, alpha));
                        float u, v;
                        if (d < 2) { u = corner.z; v = corner.y; }
                        else if (d < 4) { u = corner.x; v = corner.z; }
                        else { u = corner.x; v = corner.y; }
                        data.Uvs.Add(Blocks.TileUv(tile, u, v));
                    }
                    // Flip the quad diagonal when AO is anisotropic,
                    // so interpolation doesn't smear across the face.
                    bool flip = ao[0] + ao[2] < ao[1] + ao[3];
                    var indices = id == Blocks.Water || id == Blocks.Glass
                        ? data.WaterIndices : data.OpaqueIndices;
                    AddQuad(indices, baseIndex, flip);
                    if (Blocks.IsSolid(id))
                        AddQuad(data.ColliderIndices, baseIndex, flip);
                }
            }
            return data;
        }
    }
}
