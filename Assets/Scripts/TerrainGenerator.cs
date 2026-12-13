using System;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Seeded deterministic terrain, mirroring the Godot generator's
    /// shape: rolling hills (amplitude 14), three biomes from a
    /// low-frequency temperature field, water filling lowlands to sea
    /// level, hash-scattered trees/cacti, ores in the stone layer.
    /// Godot heights are centred on 0; here they are offset by
    /// BaseHeight so the world fits y in [0, WorldHeight).
    /// </summary>
    public static class TerrainGenerator
    {
        public const int Seed = 20261107;
        /// <summary>Active world seed; GameApp sets it before building.</summary>
        public static int WorldSeed = Seed;
        // Godot cave lesson: threshold must sit well below the noise
        // peak or caves effectively do not exist. Fbm3D here is in
        // [0,1] centred near 0.5; 0.62 carves connected pockets.
        public const float CaveThreshold = 0.62f;
        public const int ChunkSize = 16;
        public const int WorldHeight = 64;
        public const int BaseHeight = 24;
        public const int SeaLevel = BaseHeight + 1;
        public const float Amplitude = 14f;

        public const int BiomePlains = 0;
        public const int BiomeDesert = 1;
        public const int BiomeSnow = 2;

        public const int SpawnX = 8;
        public const int SpawnZ = 8;

        public static int SurfaceHeight(int x, int z)
        {
            float n = VoxelNoise.Fbm2D(x * 0.012f, z * 0.012f, WorldSeed, 3);
            float hill = (n - 0.5f) * 2f;
            return BaseHeight + (int)Math.Round(hill * Amplitude);
        }

        public static int BiomeAt(int x, int z)
        {
            float n = VoxelNoise.Fbm2D(x * 0.004f, z * 0.004f, WorldSeed + 777, 2);
            float temp = (n - 0.5f) * 2f;
            if (temp < -0.22f) return BiomeSnow;
            if (temp > 0.28f) return BiomeDesert;
            return BiomePlains;
        }

        private static bool NearSpawn(int x, int z) =>
            Math.Abs(x - SpawnX) <= 2 && Math.Abs(z - SpawnZ) <= 2;

        public static bool IsTreeColumn(int x, int z)
        {
            if (SurfaceHeight(x, z) <= SeaLevel + 1) return false;
            if (NearSpawn(x, z)) return false;
            int biome = BiomeAt(x, z);
            if (biome == BiomeDesert) return false;
            float density = biome == BiomeSnow ? 0.006f * 0.4f : 0.006f;
            return VoxelNoise.Hash01(x, z, 7 + WorldSeed) < density;
        }

        public static bool IsCactusColumn(int x, int z)
        {
            if (BiomeAt(x, z) != BiomeDesert) return false;
            if (SurfaceHeight(x, z) <= SeaLevel) return false;
            if (NearSpawn(x, z)) return false;
            return VoxelNoise.Hash01(x, z, 31 + WorldSeed) < 0.005f;
        }

        /// <summary>Index into a chunk's block array.</summary>
        public static int Index(int lx, int y, int lz) =>
            (y * ChunkSize + lz) * ChunkSize + lx;

        /// <summary>
        /// Generate one chunk column of blocks. Pure function of the
        /// chunk coordinate: same input, same bytes, every run.
        /// </summary>
        public static byte[] GenerateChunk(int chunkX, int chunkZ)
        {
            var blocks = new byte[ChunkSize * WorldHeight * ChunkSize];
            int originX = chunkX * ChunkSize;
            int originZ = chunkZ * ChunkSize;

            for (int lx = 0; lx < ChunkSize; lx++)
            for (int lz = 0; lz < ChunkSize; lz++)
            {
                int x = originX + lx;
                int z = originZ + lz;
                int surface = SurfaceHeight(x, z);
                int biome = BiomeAt(x, z);
                bool beach = surface <= SeaLevel + 1;

                for (int y = 0; y < WorldHeight; y++)
                {
                    byte id = Blocks.Air;
                    if (y > surface)
                    {
                        if (y <= SeaLevel) id = Blocks.Water;
                    }
                    else if (y == surface)
                    {
                        id = beach || biome == BiomeDesert ? Blocks.Sand
                           : biome == BiomeSnow ? Blocks.SnowGrass
                           : Blocks.Grass;
                    }
                    else if (y >= surface - 3)
                    {
                        id = biome == BiomeDesert || beach ? Blocks.Sand : Blocks.Dirt;
                    }
                    else
                    {
                        id = Blocks.Stone;
                        // Caves carve the stone layer, never near the
                        // surface or the bedrock floor.
                        if (y < surface - 3 && y > 2 && IsCave(x, y, z))
                            id = Blocks.Air;
                        if (id == Blocks.Stone)
                        {
                            float ore = VoxelNoise.Hash01(x, y, z, 53 + WorldSeed);
                            if (ore < 0.0025f && y < BaseHeight - 6) id = Blocks.GoldOre;
                            else if (ore < 0.0085f) id = Blocks.IronOre;
                            else if (ore < 0.0205f) id = Blocks.CoalOre;
                        }
                    }
                    blocks[Index(lx, y, lz)] = id;
                }
            }

            // Trees/cacti from a 2-block apron so canopies crossing
            // chunk borders stamp correctly into this chunk.
            for (int lx = -2; lx < ChunkSize + 2; lx++)
            for (int lz = -2; lz < ChunkSize + 2; lz++)
            {
                int x = originX + lx;
                int z = originZ + lz;
                if (IsTreeColumn(x, z)) StampTree(blocks, originX, originZ, x, z);
                else if (IsCactusColumn(x, z)) StampCactus(blocks, originX, originZ, x, z);
            }

            return blocks;
        }

        /// <summary>3D-noise cave test (Godot: freq 0.045, 2 octaves).</summary>
        public static bool IsCave(int x, int y, int z) =>
            VoxelNoise.Fbm3D(x * 0.045f, y * 0.045f, z * 0.045f,
                             WorldSeed + 31337, 2) > CaveThreshold;

        private static void SetLocal(byte[] blocks, int originX, int originZ,
                                     int x, int y, int z, byte id, bool onlyAir)
        {
            int lx = x - originX;
            int lz = z - originZ;
            if (lx < 0 || lx >= ChunkSize || lz < 0 || lz >= ChunkSize) return;
            if (y < 0 || y >= WorldHeight) return;
            int i = Index(lx, y, lz);
            if (onlyAir && blocks[i] != Blocks.Air) return;
            blocks[i] = id;
        }

        private static void StampTree(byte[] blocks, int originX, int originZ, int x, int z)
        {
            int surface = SurfaceHeight(x, z);
            int trunk = 4 + (VoxelNoise.Hash01(x, z, 11 + WorldSeed) < 0.5f ? 0 : 1);
            for (int dy = 1; dy <= trunk; dy++)
                SetLocal(blocks, originX, originZ, x, surface + dy, z, Blocks.Log, false);
            for (int dy = trunk - 1; dy <= trunk + 1; dy++)
            {
                int r = dy == trunk + 1 ? 1 : 2;
                for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (dx == 0 && dz == 0 && dy <= trunk) continue;
                    if (Math.Abs(dx) == r && Math.Abs(dz) == r &&
                        VoxelNoise.Hash01(x + dx, z + dz, 17 + dy + WorldSeed) < 0.6f) continue;
                    SetLocal(blocks, originX, originZ, x + dx, surface + dy, z + dz,
                             Blocks.Leaves, true);
                }
            }
        }

        private static void StampCactus(byte[] blocks, int originX, int originZ, int x, int z)
        {
            int surface = SurfaceHeight(x, z);
            int height = 2 + (VoxelNoise.Hash01(x, z, 37 + WorldSeed) < 0.5f ? 0 : 1);
            for (int dy = 1; dy <= height; dy++)
                SetLocal(blocks, originX, originZ, x, surface + dy, z, Blocks.Cactus, false);
        }
    }
}
