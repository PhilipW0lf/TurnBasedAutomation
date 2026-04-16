using System.Collections.Generic;
using HexMap.Classes;
using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Construct Type")]
    public class ConstructType : ScriptableObject
    {
        [Header("Identity")]
        public string constructName;
        public Sprite icon;
        public GameObject prefab;

        [Header("Build Rules")]
        public BuildingCost buildCost;
        public BuildingTime buildTime;
        public float footprintSize = 1f;
        public float scale = 1f;
        public List<BiomeType> allowedBiomes;

        [Header("Stats & Requirements")]
        public int workerRequirement;
        public float powerConsumption;        // negative = production
        public float maintenanceCostPerTurn;

        [Header("Operation")]
        public bool canOperate = true;
        public bool requiresRecipe = false;
        public List<Recipe> allowedRecipes;
        public float baseEfficiency = 1f;    
        public int extractionSpeed; // items per in-game hour

        [Header("Storage")]
        public bool hasStorage = false;
        public int storageCapacity;           
        public List<ItemStack> startingStorage;

        [Header("Modifiers & Effects")]
        public List<AdjacencyBonus> adjacencyBonuses;
        public List<StatusEffect> passiveEffects;
        public float influenceRange;          

        [Header("Upgrade System")]
        public ConstructType upgradeTo;
        public List<BuildingCost> upgradeCosts;

        [Header("Tags")]
        public List<string> tags;             
    }
}