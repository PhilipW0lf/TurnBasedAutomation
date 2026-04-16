using System.Collections.Generic;
using Automation.Classes;
using UnityEngine;

namespace HexMap.Classes
{
    [CreateAssetMenu(menuName = "HexMap/Planet Generation Preset")]
    public class PlanetGenerationPreset : ScriptableObject
    {
        [Header("Identity (Seed Stability)")]
        [Tooltip("Do NOT change this after shipping if you want seeds to stay stable for this preset.")]
        public string presetId = "DefaultPreset";

        [Header("Plates / Continents")]
        public Vector2Int plateCountRange = new Vector2Int(6, 14);

        [Tooltip("0 = no ocean, 1 = all ocean")]
        [Range(0f, 1f)]
        public float oceanCoverageMin = 0.35f;

        [Range(0f, 1f)]
        public float oceanCoverageMax = 0.70f;
        
        [Header("Land Connectivity")]
        [Tooltip("0 = many disconnected landmasses (islands/archipelago), 1 = one/few connected landmasses (big continents).")]
        [Range(0f, 1f)] public float landConnectivityMin = 0.25f;
        [Range(0f, 1f)] public float landConnectivityMax = 0.80f;

        [Header("Continent Shape")]
        [Tooltip("0 = few big continents, 1 = many fragmented continents/islands.")]
        [Range(0f, 1f)]
        public float continentFragmentationMin = 0.20f;

        [Range(0f, 1f)]
        public float continentFragmentationMax = 0.75f;

        [Header("Detail / Noise")]
        [Tooltip("0 = smooth large-scale shapes, 1 = noisy/rugged small-scale detail.")]
        [Range(0f, 1f)]
        public float roughnessMin = 0.25f;

        [Range(0f, 1f)]
        public float roughnessMax = 0.70f;

        [Header("Ore Generation")]
        public List<OreSpawnData> ores;

        [System.Serializable]
        public class OreSpawnData
        {
            public Item item;
            public GameObject visualPrefab;
            public float visualScale = 1f;
            public int minAmount = 100;
            public int maxAmount = 1000;
            public int minExtraction = 1;
            public int maxExtraction = 5;
            [Range(0f, 1f)] public float probability = 0.1f;
        }
    }
}