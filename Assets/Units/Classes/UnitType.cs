using UnityEngine;

namespace Units.Classes
{
    [CreateAssetMenu(menuName = "Units/Unit Type")]
    public class UnitType : ScriptableObject
    {
        public string unitName;
        public GameObject prefab;
        public float movementSpeed = 2f;
        public int health = 100;
        // Add more stats as needed (damage, range, etc.)
    }
}
