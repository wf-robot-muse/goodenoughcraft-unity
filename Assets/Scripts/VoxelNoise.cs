using System;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Deterministic seeded value noise (no UnityEngine.Random, no
    /// Perlin state): same seed + coordinates always give the same
    /// value on every platform, which terrain determinism tests rely on.
    /// </summary>
    public static class VoxelNoise
    {
        public static float Hash01(int x, int z, int salt)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263 + salt * 974711;
                h = (h ^ (h >> 13)) * 1274126177;
                h = h ^ (h >> 16);
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        public static float Hash01(int x, int y, int z, int salt)
        {
            unchecked
            {
                int h = x * 374761393 + y * (int)2246822519u + z * 668265263 + salt * 974711;
                h = (h ^ (h >> 13)) * 1274126177;
                h = h ^ (h >> 16);
                return (h & 0xffffff) / (float)0xffffff;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise in [0,1] at continuous coordinates.</summary>
        public static float Value2D(float x, float z, int salt)
        {
            int ix = (int)Math.Floor(x);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fz = z - iz;
            float a = Hash01(ix, iz, salt);
            float b = Hash01(ix + 1, iz, salt);
            float c = Hash01(ix, iz + 1, salt);
            float d = Hash01(ix + 1, iz + 1, salt);
            float u = Smooth(fx);
            float v = Smooth(fz);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        /// <summary>3D value noise in [0,1] (cave carving).</summary>
        public static float Value3D(float x, float y, float z, int salt)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            int iz = (int)Math.Floor(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            float u = Smooth(fx), v = Smooth(fy), w = Smooth(fz);
            float L(float a, float b, float s) => a + (b - a) * s;
            float x00 = L(Hash01(ix, iy, iz, salt), Hash01(ix + 1, iy, iz, salt), u);
            float x10 = L(Hash01(ix, iy + 1, iz, salt), Hash01(ix + 1, iy + 1, iz, salt), u);
            float x01 = L(Hash01(ix, iy, iz + 1, salt), Hash01(ix + 1, iy, iz + 1, salt), u);
            float x11 = L(Hash01(ix, iy + 1, iz + 1, salt), Hash01(ix + 1, iy + 1, iz + 1, salt), u);
            return L(L(x00, x10, v), L(x01, x11, v), w);
        }

        /// <summary>Fractal 3D value noise in [0,1].</summary>
        public static float Fbm3D(float x, float y, float z, int salt, int octaves)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Value3D(x, y, z, salt + i * 101);
                total += amp;
                x *= 2.03f; y *= 2.03f; z *= 2.03f;
                amp *= 0.5f;
            }
            return sum / total;
        }

        /// <summary>Fractal value noise in [0,1].</summary>
        public static float Fbm2D(float x, float z, int salt, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Value2D(x, z, salt + i * 101);
                total += amp;
                x *= 2.03f;
                z *= 2.03f;
                amp *= 0.5f;
            }
            return sum / total;
        }
    }
}
