using UnityEngine;

namespace HexMap.Classes
{
    
    [CreateAssetMenu(menuName = "HexMap/Disadvantage types")]
    public class DisadvantageType : ScriptableObject
    {
        public string disadvantageName;
        public float decreasedMovement;
        public float decreasedVision;
        public float decreasedCriticalChance;
        public float decreasedAttack;
        public float decreasedArmorPierce;
        public float decreasedDefense;
        public float decreasedHealth;
        public float decreasedProduction;
        public float passiveDamageChance;
        public float passiveDamageAmount;
    }
}