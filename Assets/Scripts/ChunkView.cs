using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>Scene object for one chunk: render mesh + collider mesh.</summary>
    public sealed class ChunkView : MonoBehaviour
    {
        private MeshFilter _filter;
        private MeshCollider _collider;
        private Mesh _mesh;
        private Mesh _colliderMesh;

        public Vector2Int Coord { get; private set; }

        public void Init(Vector2Int coord, Material opaqueMaterial, Material waterMaterial)
        {
            Coord = coord;
            name = $"Chunk {coord.x},{coord.y}";
            transform.position = new Vector3(
                coord.x * TerrainGenerator.ChunkSize, 0,
                coord.y * TerrainGenerator.ChunkSize);
            _filter = gameObject.AddComponent<MeshFilter>();
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { opaqueMaterial, waterMaterial };
            // Loop 4: terrain/trees cast + receive sun shadows.
            // Water/glass submesh is excluded in the shader's
            // ShadowCaster pass (_CastShadow=0 on water material).
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            _collider = gameObject.AddComponent<MeshCollider>();
        }

        public void Apply(MeshData data)
        {
            Mesh oldMesh = _mesh;
            Mesh oldCollider = _colliderMesh;
            _mesh = data.ToMesh();
            _colliderMesh = data.ToColliderMesh();
            _filter.sharedMesh = _mesh;
            _collider.sharedMesh = _colliderMesh;
            if (oldMesh != null) Destroy(oldMesh);
            if (oldCollider != null) Destroy(oldCollider);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_colliderMesh != null) Destroy(_colliderMesh);
        }
    }
}
