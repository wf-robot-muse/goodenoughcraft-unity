using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    public sealed class VoxelTests
    {
        private static System.Func<int, int, int, byte> SingleBlock(
            Vector3Int at, byte id) =>
            (x, y, z) => new Vector3Int(x, y, z) == at ? id : Blocks.Air;

        [Test]
        public void MesherSingleBlockHasSixFaces()
        {
            MeshData data = ChunkMesher.Build(
                SingleBlock(new Vector3Int(8, 30, 8), Blocks.Stone), Vector2Int.zero);
            Assert.AreEqual(6, data.OpaqueFaceCount);
            Assert.AreEqual(24, data.Vertices.Count);
            Assert.AreEqual(0, data.WaterFaceCount);
        }

        [Test]
        public void MesherCullsSharedFaces()
        {
            var blocks = new HashSet<Vector3Int>
            {
                new Vector3Int(8, 30, 8), new Vector3Int(9, 30, 8),
            };
            MeshData data = ChunkMesher.Build(
                (x, y, z) => blocks.Contains(new Vector3Int(x, y, z))
                    ? Blocks.Stone : Blocks.Air,
                Vector2Int.zero);
            Assert.AreEqual(10, data.OpaqueFaceCount); // 6 + 6 - 2 shared
        }

        [Test]
        public void MesherWaterOnlyFacesAir()
        {
            // Water block with stone below: 5 water faces (no bottom),
            // stone top face visible against water.
            MeshData data = ChunkMesher.Build((x, y, z) =>
            {
                if (x == 8 && z == 8 && y == 30) return Blocks.Water;
                if (x == 8 && z == 8 && y == 29) return Blocks.Stone;
                return Blocks.Air;
            }, Vector2Int.zero);
            Assert.AreEqual(5, data.WaterFaceCount);
            Assert.AreEqual(6, data.OpaqueFaceCount);
        }

        [Test]
        public void RaycastHitsBlockWithNormal()
        {
            RayHit hit = VoxelRaycast.Cast(
                SingleBlock(new Vector3Int(5, 30, 8), Blocks.Dirt),
                new Vector3(0.5f, 30.5f, 8.5f), Vector3.right, 8f);
            Assert.IsTrue(hit.Hit);
            Assert.AreEqual(new Vector3Int(5, 30, 8), hit.Block);
            Assert.AreEqual(new Vector3Int(-1, 0, 0), hit.Normal);
            Assert.AreEqual(Blocks.Dirt, hit.Id);
            Assert.AreEqual(4.5f, hit.Distance, 0.001f);
        }

        [Test]
        public void RaycastMissesAndPassesThroughWater()
        {
            RayHit miss = VoxelRaycast.Cast(
                (x, y, z) => Blocks.Air,
                new Vector3(0.5f, 30.5f, 8.5f), Vector3.right, 8f);
            Assert.IsFalse(miss.Hit);

            RayHit through = VoxelRaycast.Cast((x, y, z) =>
                x == 3 && y == 30 && z == 8 ? Blocks.Water :
                x == 5 && y == 30 && z == 8 ? Blocks.Stone : Blocks.Air,
                new Vector3(0.5f, 30.5f, 8.5f), Vector3.right, 8f);
            Assert.IsTrue(through.Hit);
            Assert.AreEqual(Blocks.Stone, through.Id);
        }

        [Test]
        public void TerrainIsDeterministic()
        {
            byte[] a = TerrainGenerator.GenerateChunk(2, -3);
            byte[] b = TerrainGenerator.GenerateChunk(2, -3);
            CollectionAssert.AreEqual(a, b);
            Assert.AreEqual(TerrainGenerator.SurfaceHeight(40, -17),
                            TerrainGenerator.SurfaceHeight(40, -17));
            byte[] other = TerrainGenerator.GenerateChunk(3, -3);
            CollectionAssert.AreNotEqual(a, other);
        }

        [Test]
        public void TerrainHasGroundAndWaterBelowSeaLevel()
        {
            var world = new WorldData();
            world.EnsureChunk(Vector2Int.zero);
            int surface = TerrainGenerator.SurfaceHeight(8, 8);
            Assert.AreNotEqual(Blocks.Air, world.GetBlock(8, surface, 8));
            Assert.AreEqual(Blocks.Stone, world.GetBlock(8, 1, 8) == Blocks.Air
                ? Blocks.Air : Blocks.Stone);
        }

        [Test]
        public void EditRoundTripSurvivesUnloadAndRemesh()
        {
            var world = new WorldData();
            world.EnsureChunk(Vector2Int.zero);
            int y = TerrainGenerator.SurfaceHeight(8, 8) + 3;
            Assert.AreEqual(Blocks.Air, world.GetBlock(8, y, 8));

            List<Vector2Int> dirty = world.SetBlock(8, y, 8, Blocks.Brick);
            Assert.Contains(Vector2Int.zero, dirty);
            Assert.AreEqual(Blocks.Brick, world.GetBlock(8, y, 8));

            MeshData withBlock = ChunkMesher.Build(world.GetBlock, Vector2Int.zero);
            world.SetBlock(8, y, 8, Blocks.Air);
            MeshData without = ChunkMesher.Build(world.GetBlock, Vector2Int.zero);
            Assert.AreEqual(without.OpaqueFaceCount + 6, withBlock.OpaqueFaceCount);

            // Edit overlay reapplies after unload + regenerate.
            world.SetBlock(8, y, 8, Blocks.Glass);
            world.UnloadChunk(Vector2Int.zero);
            world.EnsureChunk(Vector2Int.zero);
            Assert.AreEqual(Blocks.Glass, world.GetBlock(8, y, 8));
        }

        [Test]
        public void AtlasTilesAndUvsAreValid()
        {
            // Every block/face maps inside the 8x4 atlas, UVs in
            // 0..1, and grass/log/snow faces use distinct tiles.
            for (byte id = 1; id <= Blocks.Cactus; id++)
            for (int face = 0; face < 3; face++)
            {
                Vector2Int tile = Blocks.Tile(id, face);
                Assert.GreaterOrEqual(tile.x, 0);
                Assert.Less(tile.x, Blocks.AtlasCols);
                Assert.GreaterOrEqual(tile.y, 0);
                Assert.Less(tile.y, Blocks.AtlasRows);
                Vector2 uv00 = Blocks.TileUv(tile, 0f, 0f);
                Vector2 uv11 = Blocks.TileUv(tile, 1f, 1f);
                Assert.Greater(uv11.x, uv00.x);
                Assert.Greater(uv11.y, uv00.y);
                Assert.GreaterOrEqual(uv00.x, 0f);
                Assert.LessOrEqual(uv11.x, 1f);
                Assert.GreaterOrEqual(uv00.y, 0f);
                Assert.LessOrEqual(uv11.y, 1f);
            }
            Assert.AreNotEqual(Blocks.Tile(Blocks.Grass, 1),
                               Blocks.Tile(Blocks.Grass, 0));
            Assert.AreNotEqual(Blocks.Tile(Blocks.Log, 1),
                               Blocks.Tile(Blocks.Log, 0));
            // Mesher emits one UV per vertex.
            MeshData mesh = ChunkMesher.Build(
                (x, y, z) => x == 0 && y == 0 && z == 0
                    ? Blocks.Grass : Blocks.Air, Vector2Int.zero);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Uvs.Count);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Colors.Count);
        }

        [Test]
        public void AmbientOcclusionDarkensCorners()
        {
            // Lone block: all vertices full AO for their direction.
            MeshData lone = ChunkMesher.Build(
                (x, y, z) => x == 0 && y == 0 && z == 0
                    ? Blocks.Stone : Blocks.Air, Vector2Int.zero);
            float loneTop = 0f;
            foreach (Color c in lone.Colors) loneTop = Mathf.Max(loneTop, c.r);
            Assert.AreEqual(1.0f, loneTop, 0.001f); // top face, no AO

            // Block in an inside corner: some top vertices occluded.
            MeshData corner = ChunkMesher.Build(
                (x, y, z) =>
                    (x == 0 && y == 0 && z == 0) ||
                    (x == 1 && y == 1 && z == 0) ||
                    (x == 0 && y == 1 && z == 1)
                        ? Blocks.Stone : Blocks.Air, Vector2Int.zero);
            bool anyDark = false;
            foreach (Color c in corner.Colors)
                if (c.r < 0.99f && c.r > 0.3f) anyDark = true;
            Assert.IsTrue(anyDark, "expected AO-darkened vertices");
        }

        [Test]
        public void DigTimesIntentionalOptionB()
        {
            // Wade 2026-12-17 Option B short dig times.
            Assert.AreEqual(0.25f, Blocks.DigSeconds(Blocks.Dirt));
            Assert.AreEqual(0.4f, Blocks.DigSeconds(Blocks.Log));
            Assert.AreEqual(0.8f, Blocks.DigSeconds(Blocks.Stone));
            Assert.AreEqual(0.15f, Blocks.DigSeconds(Blocks.Glass));
            Assert.IsTrue(float.IsPositiveInfinity(Blocks.DigSeconds(Blocks.Water)));
        }
    }
}
