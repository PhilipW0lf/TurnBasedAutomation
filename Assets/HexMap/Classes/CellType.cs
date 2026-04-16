using System.Collections.Generic;
using UnityEngine;
using HexMap.Enums;
using Automation.Classes;

namespace HexMap.Classes
{
    [CreateAssetMenu(menuName = "HexMap/Cell Type")]
    public class CellType : ScriptableObject
    {
        public string typeName;
        public Color color = Color.white;
        
        [Header("Terrain")]
        public int elevationRange = 6;
        public int descentRange = 6;
        public bool elevated;
        public bool descending;
        public bool isPassable = true;
        public int movementCost = 1;
        
        [Header("Construction")]
        public int buildingSlots = 0;
        public List<ConstructType> allowedBuildings;

        [Header("Environment")]
        public BiomeType biome;

        [Header("Combat")] 
        public CombatStrategy combatStrategy;
        // You can add more like: public GameObject decorationPrefab;
    }
}