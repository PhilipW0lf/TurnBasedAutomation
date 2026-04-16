using UnityEngine;

namespace Automation.Classes
{
    [CreateAssetMenu(menuName = "Automation/Building time")]
    public class BuildingTime : ScriptableObject
    {
        public float uninterruptedTimeNeeded;
        public float progressInterval;
        public float startupTime;
        public float cleanupTime;
    }
}