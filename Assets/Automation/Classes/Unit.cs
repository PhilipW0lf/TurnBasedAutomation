using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Unit")]
    public class Unit : ScriptableObject
    {
        public string unitName;
        public BuildingCost buildCost;
        public BuildingTime buildTime;
        public UnitStats stats;
        public int currentCap;
    }
}