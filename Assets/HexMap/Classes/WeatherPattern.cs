using UnityEngine;

namespace HexMap.Classes
{
    [System.Serializable]
    public class WeatherPattern
    {
        public string weatherName;
        public float durationMin;
        public float durationMax;
        
        public float windSpeed;
        public float rainChance;
        public float stormChance;
        public float fogDensity;
        public float heatIncrease;
        public float coldIncrease;

        // general effects
        public float efficiencyModifier;
        public float powerConsumptionModifier;
        public float movementModifier;

        // environmental visuals
        public ParticleSystem weatherEffectPrefab;
    }
}