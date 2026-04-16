using System.Collections.Generic;
using HexMap.UnityScripts;
using UnityEngine;

namespace Automation.Classes
{
    public sealed class ConveyorBelt : MonoBehaviour
    {
        [Header("Endpoints")]
        [SerializeField] private Transform start;
        [SerializeField] private Transform end;

        [Header("Traversal Rules (Unlock-gated; currently locked)")]
        [SerializeField] private bool allowCliffWithLift = false;     // unlock later
        [SerializeField] private bool allowRiverWithBridge = false;   // unlock later

        [Header("Slope Following")]
        [Tooltip("More = smoother on delta==1 slopes, but more segments.")]
        [SerializeField] private int slopeSubdivisions = 6;

        [Header("Surface / Elevation")]
        [Tooltip("Base lift above surface to avoid z-fighting.")]
        [SerializeField] private float surfaceOffset = 0.06f;

        [Tooltip("Extra lift per overlapping belt 'lane' in the same cell.")]
        [SerializeField] private float laneHeightStep = 0.25f; // increased gap as requested

        [Header("Segment Rendering")]
        [Tooltip("Prefab that visually represents one belt segment. Model should be oriented along +Z.")]
        [SerializeField] private Transform segmentPrefab;

        [Tooltip("Approx length (in world units) that one segment visually covers at scale.z = 1.")]
        [SerializeField] private float segmentUnitLength = 1.0f;

        [Tooltip("Thickness scale applied to every segment (X/Y).")]
        [SerializeField] private Vector2 segmentThickness = new Vector2(0.2f, 0.2f);

        [Header("Runtime")]
        [SerializeField] private HexGrid grid;

        [Header("Construct Avoidance")]
        [Tooltip("If true, belts will not route through cells that already contain constructs (except the start/end cell).")]
        [SerializeField] private bool avoidConstructCells = true;
        
        [Header("Debug")]
        [SerializeField] private bool debugBelt = false;
        [SerializeField] private bool debugPathRejections = true;

        [Header("Items & Speed")]
        [Tooltip("How many items the conveyorBelt can deliver in 1 in game hour")]
        public int itemsPerHour = 60;
        
        [SerializeField] private List<MovingItem> _movingItems = new List<MovingItem>();
        private List<Vector3> _cachedPathPoints = new List<Vector3>();
        private float _pathLength = 0f;

        [System.Serializable]
        private class MovingItem
        {
            public Item item;
            public GameObject instance;
            public float progress; // 0..1 along the path
        }

        private readonly List<Transform> _segments = new List<Transform>();
        private readonly HashSet<HexCell> _occupiedCells = new HashSet<HexCell>();
        private readonly Dictionary<HexCell, int> _laneIndexByCell = new Dictionary<HexCell, int>();

        [SerializeField] private float _creationTime;
        public float CreationTime => _creationTime;

        public void Bind(Transform startTransform, Transform endTransform)
        {
            start = startTransform;
            end = endTransform;
            _creationTime = Time.time;

            if (grid == null)
                grid = start != null ? start.GetComponentInParent<HexGrid>() : null;

            Rebuild();
        }

        private void OnEnable()
        {
            TimeController.OnGameMinutesPassed += UpdateItems;
        }

        private void OnDisable()
        {
            TimeController.OnGameMinutesPassed -= UpdateItems;
            UnregisterFromCells();
        }

        private void UpdateItems(float elapsedMinutes)
        {
            if (_movingItems.Count == 0) return;
            if (_cachedPathPoints == null || _cachedPathPoints.Count < 2) return;

            // itemSpacing is the visual distance between items in world units.
            float itemSpacing = 0.5f;

            // itemsPerHour is the target throughput.
            // Speed (units per hour) = itemsPerHour * itemSpacing
            // Speed (units per minute) = (itemsPerHour / 60f) * itemSpacing
            float unitsPerMinute = (itemsPerHour / 60f) * itemSpacing;
            
            float distanceToMove = unitsPerMinute * elapsedMinutes;
            float progressDelta = distanceToMove / Mathf.Max(0.001f, _pathLength);

            ConstructInstance destBuilding = null;
            if (end != null) end.TryGetComponent(out destBuilding);

            for (int i = _movingItems.Count - 1; i >= 0; i--)
            {
                var moving = _movingItems[i];
                float nextProgress = moving.progress + progressDelta;

                // Check for blockage (item in front)
                bool blocked = false;
                if (i < _movingItems.Count - 1)
                {
                    var ahead = _movingItems[i + 1];
                    float progressGap = itemSpacing / _pathLength;
                    
                    // If moving forward would violate the gap, clamp it
                    if (nextProgress > ahead.progress - progressGap)
                    {
                        nextProgress = ahead.progress - progressGap;
                        blocked = true;
                    }
                }
                else if (nextProgress >= 1f)
                {
                    // Reached end. Check if destination can take it.
                    if (destBuilding != null)
                    {
                        if (destBuilding.CanAcceptItem(moving.item))
                        {
                            // Deliver!
                            destBuilding.inventory.Add(moving.item, 1);
                            if (moving.instance != null) Destroy(moving.instance);
                            _movingItems.RemoveAt(i);
                            continue;
                        }
                        else
                        {
                            blocked = true;
                            nextProgress = 1f;
                        }
                    }
                    else
                    {
                        // No destination? Just vanish for now or stay at end.
                        if (moving.instance != null) Destroy(moving.instance);
                        _movingItems.RemoveAt(i);
                        continue;
                    }
                }

                moving.progress = Mathf.Clamp(nextProgress, 0f, 1f);

                // Update visual position
                if (moving.instance != null)
                {
                    Vector3 pathPoint = GetPointOnPath(moving.progress);
                    moving.instance.transform.position = pathPoint;
                    
                    // Rotation following path
                    Vector3 forward = (GetPointOnPath(moving.progress + 0.01f) - pathPoint).normalized;
                    if (forward.sqrMagnitude > 0.001f)
                    {
                        moving.instance.transform.rotation = Quaternion.LookRotation(forward, pathPoint.normalized);
                    }
                }
            }
        }

        private Vector3 GetPointOnPath(float t)
        {
            if (_cachedPathPoints == null || _cachedPathPoints.Count < 2) return transform.position;
            if (t <= 0) return _cachedPathPoints[0];
            if (t >= 1) return _cachedPathPoints[_cachedPathPoints.Count - 1];

            float targetDist = t * _pathLength;
            float currentDist = 0;

            for (int i = 0; i < _cachedPathPoints.Count - 1; i++)
            {
                float segmentDist = Vector3.Distance(_cachedPathPoints[i], _cachedPathPoints[i + 1]);
                if (currentDist + segmentDist >= targetDist)
                {
                    float localT = (targetDist - currentDist) / segmentDist;
                    return Vector3.Lerp(_cachedPathPoints[i], _cachedPathPoints[i + 1], localT);
                }
                currentDist += segmentDist;
            }

            return _cachedPathPoints[_cachedPathPoints.Count - 1];
        }

        public bool CanTakeItem()
        {
            if (_cachedPathPoints == null || _cachedPathPoints.Count < 2) return false;
            if (_movingItems.Count == 0) return true;

            // Check if first item has moved enough to leave space at start
            float itemSpacing = 0.5f;
            float progressSpacing = itemSpacing / _pathLength;
            // _movingItems[0] is the most recently added item (at progress 0)
            return _movingItems[0].progress > progressSpacing;
        }

        public bool TryAddItem(Item item)
        {
            if (!CanTakeItem()) return false;
            if (item == null) return false;

            GameObject instance = null;
            if (item.prefab != null)
            {
                instance = Instantiate(item.prefab, transform);
                instance.transform.position = GetPointOnPath(0);
                
                // Adjust local scale and rotation relative to belt
                // Using a default scale of 0.3f as items are reported to be "way too big"
                instance.transform.localScale = Vector3.one * 0.3f;
            }

            _movingItems.Insert(0, new MovingItem { item = item, instance = instance, progress = 0 });
            return true;
        }

        private void OnDestroy()
        {
            UnregisterFromCells();
        }

        private void LateUpdate()
        {
            // Keep it updated if planet/buildings move
            if (start != null && end != null)
                Rebuild();
        }

        private void Rebuild()
        {
            if (start == null || end == null || segmentPrefab == null)
            {
                ClearSegments();
                UnregisterFromCells();
                return;
            }

            if (grid == null)
                grid = start.GetComponentInParent<HexGrid>();

            if (grid == null || grid.HexMesh == null)
            {
                ClearSegments();
                UnregisterFromCells();
                return;
            }

            if (!grid.TryGetClosestCell(start.position, out var startCell) || startCell == null ||
                !grid.TryGetClosestCell(end.position, out var endCell) || endCell == null)
            {
                ClearSegments();
                UnregisterFromCells();
                return;
            }

            var path = FindPath(startCell, endCell);
            if (path == null || path.Count < 1)
            {
                // "For now don't spawn at all" behavior: no visible belt if no route.
                ClearSegments();
                UnregisterFromCells();
                return;
            }

            RegisterInCells(path);

            var points = BuildPolylinePoints(path, start.position, end.position);
            if (points.Count < 2)
            {
                ClearSegments();
                return;
            }

            _cachedPathPoints = points;
            _pathLength = 0f;
            for (int i = 0; i < points.Count - 1; i++)
            {
                _pathLength += Vector3.Distance(points[i], points[i + 1]);
            }

            Vector3 center = grid.transform.position;
            BuildSegments(points, center);
        }

        private static bool CellHasAnyConstruct(HexCell cell)
        {
            if (cell?.constructs == null) return false;

            foreach (var kvp in cell.constructs)
            {
                if (kvp.Value != null)
                    return true;
            }

            return false;
        }

        private bool CanTraverseEdge(HexCell a, HexCell b, HexCell startCell, HexCell goalCell)
        {
            if (a == null || b == null) return false;

            // 1) Water never traversable
            if (IsWaterCell(a) || IsWaterCell(b))
                return false;

            // 3) Rivers only with a bridge (unlock later)
            if (a.HasRiverTo(b) && !allowRiverWithBridge)
                return false;

            int delta = Mathf.Abs(a.elevation - b.elevation);

            // 2) Cliffs only with lift (unlock later)
            if (delta >= 2 && !allowCliffWithLift)
                return false;

            return true;
        }

        private static bool IsWaterCell(HexCell cell)
        {
            if (cell?.type == null) return true;
            if (string.IsNullOrWhiteSpace(cell.type.typeName)) return false;

            return cell.type.typeName.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool CanTraverseEdge(HexCell a, HexCell b)
        {
            if (a == null || b == null) return false;

            // 1) Water never traversable
            if (IsWaterCell(a) || IsWaterCell(b))
                return false;

            // 3) Rivers only with a bridge (unlock later)
            if (a.HasRiverTo(b) && !allowRiverWithBridge)
                return false;

            int delta = Mathf.Abs(a.elevation - b.elevation);

            // 2) Cliffs only with lift (unlock later)
            if (delta >= 2 && !allowCliffWithLift)
                return false;

            return true;
        }

        private List<HexCell> FindPath(HexCell startCell, HexCell goalCell)
        {
            // A* on the neighbor graph
            var open = new List<HexCell>();
            var cameFrom = new Dictionary<HexCell, HexCell>();
            var gScore = new Dictionary<HexCell, float>();
            var fScore = new Dictionary<HexCell, float>();
            var closed = new HashSet<HexCell>();

            float Heuristic(HexCell a, HexCell b)
            {
                Vector3 da = a.position.normalized;
                Vector3 db = b.position.normalized;
                return 1f - Vector3.Dot(da, db);
            }

            open.Add(startCell);
            gScore[startCell] = 0f;
            fScore[startCell] = Heuristic(startCell, goalCell);

            int safety = 50000;

            while (open.Count > 0 && safety-- > 0)
            {
                int bestIndex = 0;
                float bestF = float.PositiveInfinity;
                for (int i = 0; i < open.Count; i++)
                {
                    var c = open[i];
                    float f = fScore.TryGetValue(c, out var v) ? v : float.PositiveInfinity;
                    if (f < bestF)
                    {
                        bestF = f;
                        bestIndex = i;
                    }
                }

                var current = open[bestIndex];
                open.RemoveAt(bestIndex);

                if (current == goalCell)
                    return ReconstructPath(cameFrom, current);

                closed.Add(current);

                var neighbors = current.GetNeighbors();
                for (int i = 0; i < neighbors.Count; i++)
                {
                    var nb = neighbors[i];
                    if (nb == null) continue;
                    if (closed.Contains(nb)) continue;

                    if (!CanTraverseEdge(current, nb, startCell, goalCell))
                        continue;

                    float stepCost = 1f + Mathf.Abs(current.elevation - nb.elevation) * 0.05f;

                    // Avoid buildings: add a high cost penalty if the cell is occupied
                    if (avoidConstructCells && nb != startCell && nb != goalCell && CellHasAnyConstruct(nb))
                    {
                        stepCost += 20f; // Prefer going around buildings
                    }

                    float tentativeG = (gScore.TryGetValue(current, out var g) ? g : float.PositiveInfinity) + stepCost;
                    float oldG = gScore.TryGetValue(nb, out var og) ? og : float.PositiveInfinity;
                    if (tentativeG >= oldG)
                        continue;

                    cameFrom[nb] = current;
                    gScore[nb] = tentativeG;
                    fScore[nb] = tentativeG + Heuristic(nb, goalCell);

                    if (!open.Contains(nb))
                        open.Add(nb);
                }
            }

            return null;
        }

        private static List<HexCell> ReconstructPath(Dictionary<HexCell, HexCell> cameFrom, HexCell current)
        {
            var path = new List<HexCell> { current };
            while (cameFrom.TryGetValue(current, out var prev) && prev != null)
            {
                current = prev;
                path.Add(current);
            }
            path.Reverse();
            return path;
        }

        private void RegisterInCells(List<HexCell> path)
        {
            UnregisterFromCells();
            _laneIndexByCell.Clear();

            for (int i = 0; i < path.Count; i++)
            {
                var cell = path[i];
                if (cell == null) continue;

                if (_occupiedCells.Add(cell))
                    cell.AddBelt(this);
            }

            // Compute per-cell lane indices (deterministic ordering)
            foreach (var cell in _occupiedCells)
            {
                if (cell == null) continue;

                var list = cell.belts;
                list.Sort((x, y) =>
                {
                    if (x == null && y == null) return 0;
                    if (x == null) return 1;
                    if (y == null) return -1;
                    
                    // Sort by creation time (older belts get lower lanes)
                    int res = x.CreationTime.CompareTo(y.CreationTime);
                    if (res != 0) return res;
                    
                    return x.GetInstanceID().CompareTo(y.GetInstanceID());
                });

                int idx = list.IndexOf(this);
                if (idx < 0) idx = 0;

                _laneIndexByCell[cell] = idx;
            }
        }

        private void UnregisterFromCells()
        {
            foreach (var cell in _occupiedCells)
            {
                cell?.RemoveBelt(this);
            }
            _occupiedCells.Clear();
            _laneIndexByCell.Clear();
        }

        private List<Vector3> BuildPolylinePoints(List<HexCell> path, Vector3 startWorld, Vector3 endWorld)
        {
            var pts = new List<Vector3>();
            if (grid == null || grid.HexMesh == null) return pts;
            if (path == null || path.Count == 0) return pts;

            Vector3 ToWorld(Vector3 local) => grid.transform.TransformPoint(local);

            Vector3 LiftWorld(Vector3 world, HexCell laneCell = null)
            {
                Vector3 center = grid.transform.position;
                Vector3 dir = (world - center);
                if (dir.sqrMagnitude < 0.0001f) return world;
                
                Vector3 up = dir.normalized;
                float lift = surfaceOffset;
                
                if (laneCell != null && _laneIndexByCell.TryGetValue(laneCell, out var laneIdx))
                {
                    lift += (laneIdx * laneHeightStep);
                }
                
                return world + up * lift;
            }

            // Start exactly at the construct (spawnpoint)
            pts.Add(LiftWorld(startWorld));

            // Then route onto the grid surface
            pts.Add(LiftWorld(ToWorld(path[0].PositionWithElevation), path[0]));

            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                if (a == null || b == null) continue;

                int delta = a.elevation - b.elevation;

                if (!grid.HexMesh.TryGetEdgeCorners(a, b, out var c1Local, out var c2Local))
                {
                    pts.Add(LiftWorld(ToWorld(b.PositionWithElevation), b));
                    continue;
                }

                Vector3 edgeTopMidLocal = (c1Local + c2Local) * 0.5f;
                pts.Add(LiftWorld(ToWorld(edgeTopMidLocal), a)); // edge uses lane of cell A

                if (Mathf.Abs(delta) == 1)
                {
                    HexCell higher = delta == 1 ? a : b;
                    HexCell lower = delta == 1 ? b : a;

                    grid.HexMesh.ComputeSlopeBandBottoms(c1Local, c2Local, higher, lower, out var b1Local, out var b2Local);
                    Vector3 slopeBottomMidLocal = (b1Local + b2Local) * 0.5f;

                    int steps = Mathf.Clamp(slopeSubdivisions, 1, 24);
                    for (int s = 1; s <= steps; s++)
                    {
                        float t = s / (float)(steps + 1);
                        Vector3 pLocal = Vector3.Lerp(edgeTopMidLocal, slopeBottomMidLocal, t);
                        pts.Add(LiftWorld(ToWorld(pLocal), a)); // slope uses lane of cell A
                    }

                    pts.Add(LiftWorld(ToWorld(slopeBottomMidLocal), a));
                }

                pts.Add(LiftWorld(ToWorld(b.PositionWithElevation), b));
            }

            // Finally snap exactly onto the destination construct (spawnpoint)
            pts.Add(LiftWorld(endWorld));

            return pts;
        }

        private void BuildSegments(List<Vector3> points, Vector3 center)
        {
            int needed = points.Count - 1;

            while (_segments.Count < needed)
            {
                var seg = Instantiate(segmentPrefab, transform);
                seg.name = $"BeltSegment {_segments.Count:000}";
                _segments.Add(seg);
            }

            while (_segments.Count > needed)
            {
                var last = _segments[_segments.Count - 1];
                _segments.RemoveAt(_segments.Count - 1);
                if (last != null) Destroy(last.gameObject);
            }

            for (int i = 0; i < needed; i++)
            {
                Vector3 p0 = points[i];
                Vector3 p1 = points[i + 1];

                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 forward = (p1 - p0);
                float len = forward.magnitude;

                if (len < 0.0001f)
                    continue;

                forward /= len;

                // Lane lift based on the cell under this segment midpoint
                int lane = 0;
                if (grid != null && grid.TryGetClosestCell(mid, out var cell) && cell != null)
                {
                    if (_laneIndexByCell.TryGetValue(cell, out var laneIdx))
                        lane = Mathf.Max(0, laneIdx);
                }

                Vector3 up = (mid - center).sqrMagnitude > 0.0001f ? (mid - center).normalized : Vector3.up;
                // mid += up * (lane * laneHeightStep); // Lift is already baked into points now

                var seg = _segments[i];
                seg.position = mid;
                seg.rotation = Quaternion.LookRotation(forward, up);

                float z = segmentUnitLength > 0.0001f ? (len / segmentUnitLength) : 1f;
                seg.localScale = new Vector3(segmentThickness.x, segmentThickness.y, z);
            }
        }

        private void ClearSegments()
        {
            for (int i = 0; i < _segments.Count; i++)
            {
                if (_segments[i] != null)
                    Destroy(_segments[i].gameObject);
            }
            _segments.Clear();
        }
    }
}