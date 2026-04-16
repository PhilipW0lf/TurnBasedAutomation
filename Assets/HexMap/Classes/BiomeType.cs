using System.Collections.Generic;
using UnityEngine;

namespace HexMap.Classes
{
    [CreateAssetMenu(menuName = "Automation/Biome Type")]
    public class BiomeType : ScriptableObject
    {
        public string biomeName;
        public Sprite icon;
        public Color biomeColor;

        public bool buildable = true;

        public List<string> allowedBuildingTags;

        [Header("Environmental Modifiers")]
        public List<BiomeModifier> biomeModifiers;

        [Header("Weather Patterns")]
        public List<WeatherPattern> weatherPatterns;
    }
}