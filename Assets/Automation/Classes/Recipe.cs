using System.Collections.Generic;
using Units.Classes;
using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Recipe")]
    public class Recipe : ScriptableObject
    {
        public string recipeName;
        public List<ItemStack> inputs;
        public List<ItemStack> outputs;
        public int cycleTime; // turns per craft
        public int minutesNeeded; // game minutes per craft

        [Header("Unit Production")]
        public UnitType unitToSpawn;
    }
}