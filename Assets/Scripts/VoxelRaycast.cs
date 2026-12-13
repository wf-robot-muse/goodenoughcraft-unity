using System;
using UnityEngine;

namespace GoodEnoughCraft
{
    public struct RayHit
    {
        public bool Hit;
        public Vector3Int Block;
        public Vector3Int Normal;
        public byte Id;
        public float Distance;
    }

    /// <summary>Amanatides &amp; Woo voxel traversal. Water/air are passed through.</summary>
    public static class VoxelRaycast
    {
        public static RayHit Cast(Func<int, int, int, byte> getBlock,
                                  Vector3 origin, Vector3 direction, float maxDistance)
        {
            var result = new RayHit { Hit = false };
            if (direction.sqrMagnitude < 1e-8f) return result;
            direction = direction.normalized;

            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);

            int stepX = direction.x > 0 ? 1 : -1;
            int stepY = direction.y > 0 ? 1 : -1;
            int stepZ = direction.z > 0 ? 1 : -1;

            float tDeltaX = Mathf.Abs(1f / direction.x);
            float tDeltaY = Mathf.Abs(1f / direction.y);
            float tDeltaZ = Mathf.Abs(1f / direction.z);

            float fracX = origin.x - x;
            float fracY = origin.y - y;
            float fracZ = origin.z - z;
            float tMaxX = direction.x != 0f
                ? (direction.x > 0 ? (1f - fracX) : fracX) * tDeltaX : float.PositiveInfinity;
            float tMaxY = direction.y != 0f
                ? (direction.y > 0 ? (1f - fracY) : fracY) * tDeltaY : float.PositiveInfinity;
            float tMaxZ = direction.z != 0f
                ? (direction.z > 0 ? (1f - fracZ) : fracZ) * tDeltaZ : float.PositiveInfinity;

            var normal = Vector3Int.zero;
            float t = 0f;
            for (int i = 0; i < 256; i++)
            {
                byte id = getBlock(x, y, z);
                if (Blocks.IsSolid(id))
                {
                    result.Hit = true;
                    result.Block = new Vector3Int(x, y, z);
                    result.Normal = normal;
                    result.Id = id;
                    result.Distance = t;
                    return result;
                }
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    x += stepX; t = tMaxX; tMaxX += tDeltaX;
                    normal = new Vector3Int(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    y += stepY; t = tMaxY; tMaxY += tDeltaY;
                    normal = new Vector3Int(0, -stepY, 0);
                }
                else
                {
                    z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ;
                    normal = new Vector3Int(0, 0, -stepZ);
                }
                if (t > maxDistance) return result;
            }
            return result;
        }
    }
}
