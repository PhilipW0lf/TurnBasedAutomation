using System.Collections.Generic;
using Automation.Classes;
using HexMap.Classes;
using HexMap.Enums;
using UnityEngine;

using HexMap.Structs;

namespace HexMap.UnityScripts
{
    [System.Serializable]
    public class OreVein
    {
        public Item item;
        public int amount;
        public GameObject visualObject;
    }

    public class HexCell
    {
        public HexCoordinates coordinates;
        public Vector3 position;
        public int elevation;
        public int waterDepth;

        [Header("Generation (Runtime)")]
        public int plateId = -1;
        public bool isOceanPlate = false;

        public static bool DebugShowPlates = false;

        public bool elevated;
        public bool descending;

        [Header("Construction")]
        public Vector3[] spawnPoints;
        public Dictionary<int, GameObject> constructs = new Dictionary<int, GameObject>();
        public Dictionary<int, OreVein> oreVeins = new Dictionary<int, OreVein>();

        [Header("Automation")]
        public Item[] ressourceInput;
        public Item[] ressourceOutput;

        [Header("Belts (Runtime)")]
        public readonly List<ConveyorBelt> belts = new List<ConveyorBelt>();

        public void AddBelt(ConveyorBelt belt)
        {
            if (belt == null) return;
            if (!belts.Contains(belt))
                belts.Add(belt);
        }

        public void RemoveBelt(ConveyorBelt belt)
        {
            if (belt == null) return;
            belts.Remove(belt);
        }

        [Header("Rivers (Runtime)")]
        public HashSet<int> riverToNeighbors = new HashSet<int>();

        public int riverNextIndex = -1;     // directed river: this cell flows to this neighbor index
        public bool isRiverSource = false;  // directed river start marker

        public bool HasRiverTo(HexCell other)
        {
            return other != null && riverToNeighbors.Contains(other.coordinates.X);
        }

        public void AddRiverTo(HexCell other)
        {
            if (other == null) return;

            riverToNeighbors.Add(other.coordinates.X);
            other.riverToNeighbors.Add(coordinates.X);
        }

        public void ClearRivers()
        {
            riverToNeighbors?.Clear();
            riverNextIndex = -1;
            isRiverSource = false;
        }

        public Vector3 PositionWithElevation {
            get {
                Vector3 direction = position.normalized;
                return direction * (position.magnitude + elevation * HexMetrics.elevationStep);
            }
        }

        public CellType type;
        public bool isHighlighted = false;

        public Color DisplayColor {
            get {
                if (type == null) return Color.magenta;

                Color baseColor = type.color;

                if (type.typeName.Contains("Water")) {
                    const float depthDarkenPerStep = 0.10f;
                    const float minWaterBrightness = 0.15f;

                    float darkenFactor = Mathf.Max(minWaterBrightness, 1f - (waterDepth * depthDarkenPerStep));

                    baseColor.r *= darkenFactor;
                    baseColor.g *= darkenFactor;
                    baseColor.b *= darkenFactor;
                }

                return baseColor;
            }
        }

        [SerializeField]
        private List<HexCell> neighbors = new List<HexCell>();

        public int NeighborCount => neighbors.Count;

        public HexCell GetNeighbor (int index) {
            return neighbors[index];
        }

        public List<HexCell> GetNeighbors () {
            return neighbors;
        }

        public void AddNeighbor (HexCell cell) {
            if (!neighbors.Contains(cell)) {
                neighbors.Add(cell);
                cell.AddNeighbor(this);
            }
        }
    }
}