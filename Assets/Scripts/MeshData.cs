using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>CPU-side mesh buffers: opaque submesh + water submesh.</summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> OpaqueIndices = new List<int>();
        public readonly List<int> WaterIndices = new List<int>();
        public readonly List<int> ColliderIndices = new List<int>();

        public int OpaqueFaceCount => OpaqueIndices.Count / 6;
        public int WaterFaceCount => WaterIndices.Count / 6;

        public Mesh ToMesh()
        {
            var mesh = new Mesh { name = "Chunk" };
            if (Vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colors);
            mesh.SetUVs(0, Uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(OpaqueIndices, 0);
            mesh.SetTriangles(WaterIndices, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Opaque-only mesh for the MeshCollider.</summary>
        public Mesh ToColliderMesh()
        {
            var mesh = new Mesh { name = "ChunkCollider" };
            if (Vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetTriangles(ColliderIndices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
