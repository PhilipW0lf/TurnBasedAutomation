using System.Collections.Generic;
using Automation.Classes;
using UnityEngine;

namespace Automation.Datasets
{
    [CreateAssetMenu(menuName = "Automation/Datasets/Construct Type Dataset")]
    public class ConstructTypeDataset : ScriptableObject
    {
        public List<ConstructType> constructs = new List<ConstructType>();
    }
}