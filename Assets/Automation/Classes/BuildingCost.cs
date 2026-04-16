using System.Collections.Generic;
using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Building Cost")]
    public class BuildingCost : ScriptableObject
    {
        public Item[] materialCost;
        public List<ItemStack> resources;
    }
}