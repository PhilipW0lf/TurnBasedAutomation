using System;
using System.Text;

namespace HexMap.UnityScripts
{
    /// <summary>
    /// Stable 64-bit hashing + deterministic RNG for procedural generation.
    /// Does not use UnityEngine.Random (so it won't be affected by other random calls).
    /// </summary>
    public static class SeedUtility
    {
        // FNV-1a 64-bit
        public static ulong Hash64(string s)
        {
            if (s == null) s = string.Empty;

            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;

            ulong hash = offset;
            var bytes = Encoding.UTF8.GetBytes(s);
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= prime;
            }
            return hash;
        }

        public static ulong Combine(ulong a, ulong b)
        {
            // A simple stable mixing step (good enough for sub-seeds)
            ulong x = a ^ (b + 0x9E3779B97F4A7C15UL + (a << 6) + (a >> 2));
            return x;
        }

        public static ulong ResolveSeed(string gridTypeId, string presetId, string userSeed)
        {
            // Build a stable identity string. Changing any of these changes the world deterministically.
            string key = $"{gridTypeId ?? "DefaultWorld"}|{presetId ?? "DefaultPreset"}|{userSeed ?? "0"}";
            return Hash64(key);
        }

        public static ulong ResolveSeed(string worldTypeId, ulong numericSeed)
        {
            ulong worldHash = Hash64(worldTypeId ?? "DefaultWorld");
            return Combine(worldHash, numericSeed);
        }
    }

    /// <summary>
    /// SplitMix64: great "seed expander" and small deterministic PRNG.
    /// </summary>
    public struct DeterministicRng
    {
        private ulong _state;

        public DeterministicRng(ulong seed)
        {
            _state = seed;
        }

        public ulong NextULong()
        {
            ulong z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public int RangeInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong r = NextULong();
            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(r % span);
        }

        public float RangeFloat(float minInclusive, float maxInclusive)
        {
            // 24-bit float mantissa friendly
            uint r = (uint)(NextULong() >> 40);
            float t = r / (float)(1 << 24);
            return minInclusive + (maxInclusive - minInclusive) * t;
        }

        public bool Chance(float probability01)
        {
            if (probability01 <= 0f) return false;
            if (probability01 >= 1f) return true;
            return RangeFloat(0f, 1f) < probability01;
        }
    }
}