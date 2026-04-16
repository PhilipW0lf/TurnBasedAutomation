using UnityEngine;

namespace HexMap.Classes
{
    
    [CreateAssetMenu(menuName = "HexMap/Combat Strategies")]
    public class CombatStrategy : ScriptableObject
    {
        public WeatherPattern weather;
        public AdvantageType advantage;
        public DisadvantageType disadvantage;
    }
}