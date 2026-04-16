namespace Automation.Classes
{
    [System.Serializable]
    public class AdjacencyBonus
    {
        public string affectedTag;   // e.g. “Factory”, “Farm”, “Power”
        public float efficiencyBonus; // e.g. +0.1f or +10%
        public float radius;
    }
}