using System.Collections.Generic;
using UnityEngine;

namespace HexMap.Classes
{
    [System.Serializable]
    public class WeightedCellType
    {
        public CellType type;

        [Header("Probability")]
        [Range(1, 100)]
        public int weight = 1;

        [Header("Generation / Clustering")]
        [Tooltip("0 = prefers being scattered, 1 = prefers forming clusters.")]
        [Range(0f, 1f)] public float clusterStrength = 0.6f;

        [Tooltip("How many same-type neighbors are 'good' before we start forcing variety. Hex has up to 6 neighbors.")]
        [Range(0, 6)] public int clusterCap = 3;

        [Tooltip("Penalty applied when same-type neighbors exceed clusterCap. Higher = stronger 'must diversify'.")]
        [Min(0f)] public float overCapPenalty = 1.0f;
    }
    
    [CreateAssetMenu(menuName = "HexMap/Grid Type")]
    public class GridType : ScriptableObject
    {
        [Header("Identity (Seed Stability)")]
        [Tooltip("Do NOT change this after shipping if you want seeds to stay stable for this world type.")]
        public string worldTypeId = "DefaultWorld";

        public string planetName;
        public List<WeightedCellType> cellDistribution;
        public int highestElevation = 12;
        public int lowestElevation = 0;
    }
}