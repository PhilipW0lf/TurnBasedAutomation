using System.Collections.Generic;
using UnityEngine;

namespace Automation.Classes
{
    public class AutomationManager : MonoBehaviour
    {
        public static AutomationManager Instance;

        private List<ConstructInstance> activeBuildings = new();

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            TimeController.OnGameMinutesPassed += ProcessTime;
        }

        private void OnDisable()
        {
            TimeController.OnGameMinutesPassed -= ProcessTime;
        }
        
        public void RegisterBuilding(ConstructInstance b)
        {
            if (activeBuildings.Contains(b))
            {
                // Debug log removed
                return;
            }
            activeBuildings.Add(b);
            // Debug log removed
        }

        public void UnregisterBuilding(ConstructInstance b)
        {
            activeBuildings.Remove(b);
        }

        public void ProcessTime(float elapsedMinutes)
        {
            foreach (var b in activeBuildings)
            {
                if (b == null) continue;
                b.ProcessAutomationTime(elapsedMinutes);
            }
        }
    }
}