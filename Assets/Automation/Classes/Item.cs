using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Item")]
    public class Item : ScriptableObject
    {
        public string itemName;
        public int count;
        public GameObject prefab;
    }
}