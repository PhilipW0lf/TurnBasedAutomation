using System.Collections.Generic;
using UnityEngine;

namespace Units.UnityScripts
{
    public class UnitManager : MonoBehaviour
    {
        public static UnitManager Instance;

        private List<UnitInstance> _activeUnits = new List<UnitInstance>();

        private void Awake()
        {
            Instance = this;
        }

        public void RegisterUnit(UnitInstance unit)
        {
            if (!_activeUnits.Contains(unit))
                _activeUnits.Add(unit);
        }

        public void UnregisterUnit(UnitInstance unit)
        {
            _activeUnits.Remove(unit);
        }

        public void CommandAllUnits(HexMap.UnityScripts.HexCell target)
        {
            foreach (var unit in _activeUnits)
            {
                if (unit != null)
                {
                    unit.SetDestination(target);
                }
            }
        }
    }
}
