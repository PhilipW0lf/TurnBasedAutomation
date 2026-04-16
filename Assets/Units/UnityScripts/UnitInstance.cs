using System.Collections.Generic;
using HexMap.UnityScripts;
using Units.Classes;
using UnityEngine;

namespace Units.UnityScripts
{
    public class UnitInstance : MonoBehaviour
    {
        public UnitType type;
        public HexCell currentCell;
        public HexCell targetCell;

        private List<HexCell> _path = new List<HexCell>();
        private int _pathIndex = 0;
        private bool _isMoving = false;

        private HexGrid _grid;

        public void Initialize(UnitType unitType, HexCell startCell, HexGrid grid)
        {
            type = unitType;
            currentCell = startCell;
            _grid = grid;
            
            // Set localPosition relative to the grid
            Vector3 localPos = currentCell.PositionWithElevation + currentCell.position.normalized * 0.2f; // Slight lift
            transform.localPosition = localPos;
            
            OrientToPlanet();

            if (UnitManager.Instance != null)
                UnitManager.Instance.RegisterUnit(this);
        }

        private void OnDestroy()
        {
            if (UnitManager.Instance != null)
                UnitManager.Instance.UnregisterUnit(this);
        }

        private void OrientToPlanet()
        {
            if (_grid != null)
            {
                // Use local position for orientation calculation
                Vector3 up = transform.localPosition.normalized;
                transform.localRotation = Quaternion.LookRotation(transform.forward, up);
            }
        }

        public void SetDestination(HexCell target)
        {
            if (target == null || target == currentCell) return;
            targetCell = target;
            _path = FindPath(currentCell, targetCell);
            if (_path != null && _path.Count > 1)
            {
                _pathIndex = 1; // 0 is current cell
                _isMoving = true;
            }
        }

        private void Update()
        {
            if (_isMoving && _path != null && _pathIndex < _path.Count)
            {
                MoveAlongPath();
            }
        }

        private void MoveAlongPath()
        {
            HexCell next = _path[_pathIndex];
            Vector3 targetPosLocal = next.PositionWithElevation + next.position.normalized * 0.2f;
            
            float step = type.movementSpeed * Time.deltaTime;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, targetPosLocal, step);

            // Rotate towards direction of movement on the sphere
            Vector3 moveDirLocal = (targetPosLocal - transform.localPosition).normalized;
            if (moveDirLocal.sqrMagnitude > 0.001f)
            {
                Vector3 up = transform.localPosition.normalized;
                transform.localRotation = Quaternion.LookRotation(moveDirLocal, up);
            }

            if (Vector3.Distance(transform.localPosition, targetPosLocal) < 0.05f)
            {
                currentCell = next;
                _pathIndex++;
                if (_pathIndex >= _path.Count)
                {
                    _isMoving = false;
                }
            }
        }

        private List<HexCell> FindPath(HexCell start, HexCell goal)
        {
            if (start == null || goal == null) return null;

            var open = new List<HexCell> { start };
            var cameFrom = new Dictionary<HexCell, HexCell>();
            var gScore = new Dictionary<HexCell, float> { [start] = 0 };
            var fScore = new Dictionary<HexCell, float> { [start] = Vector3.Distance(start.position, goal.position) };

            while (open.Count > 0)
            {
                HexCell current = open[0];
                float minF = fScore[current];
                for (int i = 1; i < open.Count; i++)
                {
                    if (fScore[open[i]] < minF)
                    {
                        current = open[i];
                        minF = fScore[current];
                    }
                }

                if (current == goal)
                {
                    return ReconstructPath(cameFrom, current);
                }

                open.Remove(current);

                foreach (var neighbor in current.GetNeighbors())
                {
                    if (neighbor == null || !neighbor.type.isPassable) continue;
                    
                    // Water check
                    if (neighbor.type.typeName.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    float tentativeG = gScore[current] + Vector3.Distance(current.position, neighbor.position);
                    if (!gScore.ContainsKey(neighbor) || tentativeG < gScore[neighbor])
                    {
                        cameFrom[neighbor] = current;
                        gScore[neighbor] = tentativeG;
                        fScore[neighbor] = tentativeG + Vector3.Distance(neighbor.position, goal.position);
                        if (!open.Contains(neighbor)) open.Add(neighbor);
                    }
                }
            }

            return null;
        }

        private List<HexCell> ReconstructPath(Dictionary<HexCell, HexCell> cameFrom, HexCell current)
        {
            var path = new List<HexCell> { current };
            while (cameFrom.ContainsKey(current))
            {
                current = cameFrom[current];
                path.Add(current);
            }
            path.Reverse();
            return path;
        }
    }
}
