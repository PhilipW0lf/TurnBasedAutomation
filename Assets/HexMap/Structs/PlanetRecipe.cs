using System;
using UnityEngine;

namespace HexMap.Structs
{
    [Serializable]
    public struct PlanetRecipe
    {
        public int plateCount;

        [Range(0f, 1f)] public float oceanCoverage;
        [Range(0f, 1f)] public float landConnectivity;

        [Range(0f, 1f)] public float continentFragmentation;
        [Range(0f, 1f)] public float roughness;

        public override string ToString() =>
            $"plates={plateCount}, ocean={oceanCoverage:0.00}, landConn={landConnectivity:0.00}, fragmentation={continentFragmentation:0.00}, roughness={roughness:0.00}";
    }
}