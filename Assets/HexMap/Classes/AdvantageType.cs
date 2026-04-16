using UnityEngine;

namespace HexMap.Classes
{
    
    [CreateAssetMenu(menuName = "HexMap/Advantage types")]
    public class AdvantageType : ScriptableObject
    {
        public string advantageName;
        public float increasedMovement;
        public float increasedVision;
        public float increasedCriticalChance;
        public float increasedAttack;
        public float increasedArmorPierce;
        public float increasedDefense;
        public float increasedHealth;
        public float increasedProduction;
        public float passiveHealingChance;
        public float passiveHealingAmount;
    }
}