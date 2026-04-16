using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/UnitStats")]
    public class UnitStats : ScriptableObject
    {
        public float health;
        public float damage;
        public float attackSpeed;
        public float criticalChance;
        public int armor;
        public int attackRange;
        public int movementPoints;
    }
}