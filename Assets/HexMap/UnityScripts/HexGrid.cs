using System;
using System.Collections.Generic;
using Automation.Classes;
using Units.UnityScripts;
using UnityEngine;

using HexMap.Classes;
using HexMap.Structs;
using UI.Scripts;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HexMap.UnityScripts
{
    public class HexGrid : MonoBehaviour
    {
        public GridType gridType;
        public event Action<HexCell> OpenBuildPanel;
        public event Action<HexCell> CellSelected;
        
        [Header("Generation / Preset")]
        [SerializeField] private PlanetGenerationPreset generationPreset;

        [Header("Generation / Seeding")]
        [Tooltip("If true, ignores User Seed and generates a new random seed each run.")]
        [SerializeField] private bool randomizeSeedOnPlay;
        
        [Header("Generation Debug")]
        [SerializeField] private bool logPlateStats = true;

        [SerializeField] private bool debugShowPlates;

        [Tooltip("Use a big number like 12312348882, or any string. Same (WorldTypeId + Seed) => same planet.")]
        [SerializeField] private string userSeed = "123";

        [SerializeField] private ulong resolvedSeed;

        [Header("Generation / Recipe (Read Only)")]
        [SerializeField] private PlanetRecipe recipe;
        
        private DeterministicRng _rng;
        
        [Header("Rivers (Bands)")]
        [SerializeField] private Material riverBandMaterialOverride;
        [SerializeField] private Color riverVertexColor = new Color(0.05f, 0.35f, 0.95f, 1f);

        private RiverBandMesh _riverBandMesh;
        
        [Header("Rivers (LineRenderer)")]
        [SerializeField] private Material riverLineMaterial;
        [SerializeField] private float riverLineSurfaceOffset = 0.01f;
        
        private Transform _riverRoot;

        [Tooltip("More = smoother descent on delta==1 slopes, but more vertices.")]
        [SerializeField] private int riverSlopeSubdivisions = 6;
        
        [Header("Orbital Mechanics")]
        public bool useOrbitalMechanics = true;
        public float orbitDistance = 200f;
        public float orbitSpeed = 5f;

        [Header("Spin Axis / Poles")]
        public bool useAutoRotation = true;
        [Tooltip("Planet's north pole direction in LOCAL space. Example: (0,1,0) means local up is north.")]
        public Vector3 localNorthPole = Vector3.up;

        [Header("Camera Control")]
        public bool autoSetupCameraPivot = true;
        [SerializeField] private float rotationSpeed = 0.5f;
        [SerializeField] private float zoomSpeed = 20.0f;
        [SerializeField] private float minCameraDistance = 60f;
        [SerializeField] private float maxCameraDistance = 200f;

        [Header("Orbit Runtime (Read Only)")]
        [SerializeField] private float orbitSpeedMultiplier = 1f;

        private float _orbitAngleDegrees;
        private Vector2 _lastPointerPosition;
        private Vector2 _pointerDownPosition;
        private bool _isRotating;
        private bool _hasDragged;
        [SerializeField] private float dragThreshold = 10f; // pixels
        
        // Pivot for camera rotation around the planet
        private Transform _cameraPivot;
        private float _currentCameraDistance = 100f;
        
        [Header("Debug")]
        public bool drawPoleGizmos = true;
        public float poleGizmoLength = 75f;
        public float poleGizmoSphereRadius = 2f;

        [Header("Buildings: Auto Scale by Field Size")]
        [Tooltip("Field size at which buildingScaleMultiplier = 1. Use your 'normal' planet value.")]
        public float buildingScaleReferenceFieldSize = 10f;

        [Tooltip("Clamp to avoid tiny/huge buildings.")]
        public Vector2 buildingScaleMultiplierClamp = new Vector2(0.2f, 3.0f);
        
        public ConstructType testBuilding;
        
        private HexMesh _hexMesh;
        private HexCell[] _cells;
        private HexCell _lastTouchedCell;
        
        private int _seaLevelElevation = 6;
        
        public HexMesh HexMesh => _hexMesh;
        
        public IEnumerable<HexCell> Cells
        {
            get
            {
                if (_cells == null) yield break;
                for (int i = 0; i < _cells.Length; i++)
                    yield return _cells[i];
            }
        }
        
        private Camera _mainCamera;
        public float radius = 50f;
        public float targetFieldSize = 10f;
        
        private int _subdivisions;
        
        private List<Vector3> _points;
        private Dictionary<long, int> _middlePointIndexCache;
        private HexHighlighter _highlighter;

        private struct TriangleInstance
        {
            public int v1, v2, v3;
            public TriangleInstance(int v1, int v2, int v3) { this.v1 = v1; this.v2 = v2; this.v3 = v3; }
        }
        
        private Quaternion _baseLocalRotation;
        
        
        void Awake()
        {
            _mainCamera = Camera.main;
            _baseLocalRotation = transform.localRotation;

            if (GameSessionManager.Instance != null)
            {
                if (GameSessionManager.Instance.selectedGridType != null)
                {
                    gridType = GameSessionManager.Instance.selectedGridType;
                    Debug.Log($"[HexGrid] Using GridType from GameSessionManager: {gridType.worldTypeId}");
                }
                if (GameSessionManager.Instance.selectedPreset != null)
                {
                    generationPreset = GameSessionManager.Instance.selectedPreset;
                    Debug.Log($"[HexGrid] Using GenerationPreset from GameSessionManager: {generationPreset.presetId}");
                }
            }

            string gridTypeId = (gridType != null && !string.IsNullOrWhiteSpace(gridType.worldTypeId))
                ? gridType.worldTypeId
                : "DefaultWorld";

            string presetId = (generationPreset != null && !string.IsNullOrWhiteSpace(generationPreset.presetId))
                ? generationPreset.presetId
                : "DefaultPreset";

            if (randomizeSeedOnPlay)
            {
                string timeSeed = DateTime.UtcNow.Ticks.ToString();
                resolvedSeed = SeedUtility.ResolveSeed(gridTypeId, presetId, timeSeed);
            }
            else
            {
                string seedToUse = userSeed;
                if (GameSessionManager.Instance != null && !string.IsNullOrEmpty(GameSessionManager.Instance.selectedSeed))
                {
                    seedToUse = GameSessionManager.Instance.selectedSeed;
                    Debug.Log($"[HexGrid] Using seed from GameSessionManager: {seedToUse}");
                }
                resolvedSeed = SeedUtility.ResolveSeed(gridTypeId, presetId, seedToUse);
            }

            _rng = new DeterministicRng(resolvedSeed);

            Debug.Log($"Seed Identity: GridTypeId={gridTypeId}, PresetId={presetId}, UserSeed='{userSeed}', ResolvedSeed={resolvedSeed}");

            // Generate recipe from resolvedSeed + preset (domain separated)
            recipe = BuildRecipe(resolvedSeed, generationPreset);

            float initialEdgeLength = radius * 1.05f;
            _subdivisions = Mathf.CeilToInt(Mathf.Log(initialEdgeLength / targetFieldSize, 2));
            _subdivisions = Mathf.Clamp(_subdivisions, 0, 6);

            int totalCells = 10 * (int)Mathf.Pow(4, _subdivisions) + 2;

            Debug.Log($"Generating Planet: Radius {radius}, Target Size {targetFieldSize}");
            Debug.Log($"Subdivisions: {_subdivisions} | Total Fields: {totalCells}");
            Debug.Log($"Recipe: {recipe}");

            _hexMesh = GetComponentInChildren<HexMesh>();
            if (_hexMesh == null)
            {
                Debug.LogError("HexGrid: Could not find HexMesh component in children!");
                return;
            }

            GameObject go = new GameObject("Cell Highlighter");
            go.transform.SetParent(transform, false);
            _highlighter = go.AddComponent<HexHighlighter>();
            
            // Mobile fix: Shader.Find can fail if shader is not in Always Included list.
            // Using a simple built-in shader that is almost always available or can be swapped safely.
            Shader highlighterShader = Shader.Find("Unlit/Color");
            if (highlighterShader == null)
            {
                Debug.LogWarning("HexGrid: 'Unlit/Color' shader not found, falling back to 'Standard' or 'Universal Render Pipeline/Unlit'.");
                highlighterShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (highlighterShader == null) highlighterShader = Shader.Find("Hidden/InternalErrorShader");
            }
            
            go.GetComponent<MeshRenderer>().material = new Material(highlighterShader) { color = Color.black };
            go.SetActive(false);

            HexCell.DebugShowPlates = debugShowPlates;
            
            Debug.Log("[HexGrid] Starting GenerateSphere...");
            GenerateSphere();
            Debug.Log("[HexGrid] GenerateSphere finished.");

            if (autoSetupCameraPivot)
            {
                SetupCameraPivot();
            }
        }

        private void SetupCameraPivot()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null)
                {
                    Debug.LogError("[HexGrid] SetupCameraPivot failed: MainCamera is still NULL!");
                    return;
                }
            }

            // Create a pivot at the planet's center (HexGrid's position)
            GameObject pivotGO = new GameObject("CameraPivot");
            _cameraPivot = pivotGO.transform;
            _cameraPivot.SetParent(transform, false);
            _cameraPivot.localPosition = Vector3.zero;
            _cameraPivot.localRotation = Quaternion.identity;

            // Make the camera a child of the pivot
            _mainCamera.transform.SetParent(_cameraPivot, true);
            
            // Calculate initial distance
            _currentCameraDistance = Vector3.Distance(_mainCamera.transform.position, transform.position);
            _currentCameraDistance = Mathf.Clamp(_currentCameraDistance, minCameraDistance, maxCameraDistance);
            
            // Look at the planet center
            _mainCamera.transform.LookAt(transform.position);
        }
        
        private static PlanetRecipe BuildRecipe(ulong baseSeed, PlanetGenerationPreset preset)
        {
            if (preset == null)
            {
                return new PlanetRecipe
                {
                    plateCount = 10,
                    oceanCoverage = 0.55f,
                    landConnectivity = 0.55f,
                    continentFragmentation = 0.45f,
                    roughness = 0.45f
                };
            }

            ulong recipeSeed = SeedUtility.Combine(baseSeed, SeedUtility.Hash64("recipe"));
            var rng = new DeterministicRng(recipeSeed);

            int plateMin = Mathf.Max(1, preset.plateCountRange.x);
            int plateMax = Mathf.Max(plateMin, preset.plateCountRange.y);

            float CenterBias01()
            {
                float a = rng.RangeFloat(0f, 1f);
                float b = rng.RangeFloat(0f, 1f);
                float c = rng.RangeFloat(0f, 1f);
                return (a + b + c) / 3f;
            }

            float oceanT = CenterBias01();
            float landConnT = CenterBias01();
            float fragmentT = CenterBias01();
            float roughT = CenterBias01();

            return new PlanetRecipe
            {
                plateCount = rng.RangeInt(plateMin, plateMax + 1),
                oceanCoverage = Mathf.Lerp(preset.oceanCoverageMin, preset.oceanCoverageMax, oceanT),
                landConnectivity = Mathf.Lerp(preset.landConnectivityMin, preset.landConnectivityMax, landConnT),
                continentFragmentation = Mathf.Lerp(preset.continentFragmentationMin, preset.continentFragmentationMax, fragmentT),
                roughness = Mathf.Lerp(preset.roughnessMin, preset.roughnessMax, roughT),
            };
        }

        void Start () {
            Debug.Log($"[HexGrid] Start: Triangulating {_cells?.Length ?? 0} cells.");
            if (_hexMesh != null && _cells != null)
            {
                _hexMesh.Triangulate(_cells);
                Debug.Log("[HexGrid] Triangulation finished.");
            }
            else
            {
                Debug.LogError($"[HexGrid] Cannot triangulate: hexMesh={_hexMesh != null}, cells={_cells != null}");
            }
        }
        
        void Update()
        {
            HandleCameraInput();

            if (useOrbitalMechanics)
            {
                _orbitAngleDegrees += orbitSpeed * orbitSpeedMultiplier * Time.deltaTime;

                float angleRad = _orbitAngleDegrees * Mathf.Deg2Rad;
                Vector3 targetPosition = new Vector3(
                    Mathf.Cos(angleRad) * orbitDistance,
                    0,
                    Mathf.Sin(angleRad) * orbitDistance
                );
                transform.position = targetPosition;
            }

            if (Pointer.current != null)
            {
                if (Pointer.current.press.wasPressedThisFrame)
                {
                    _pointerDownPosition = Pointer.current.position.ReadValue();
                    _hasDragged = false;
                }
                
                if (Pointer.current.press.wasReleasedThisFrame)
                {
                    if (!IsPointerOverUI() && !_hasDragged)
                    {
                        HandleInput();
                    }
                }
            }
        }

        private void HandleCameraInput()
        {
            if (_cameraPivot == null) return;

            // Use Touchscreen.current directly for mobile to avoid Pointer issues
            bool isSingleTouch = false;
            Vector2 currentPointerPos = Vector2.zero;
            bool isRotatingInputActive = false;

            if (Touchscreen.current != null && Touchscreen.current.touches.Count == 1)
            {
                var touch = Touchscreen.current.touches[0];
                if (touch.isInProgress)
                {
                    isSingleTouch = true;
                    currentPointerPos = touch.position.ReadValue();
                    isRotatingInputActive = true;
                }
            }
            else if (Mouse.current != null)
            {
                if (Mouse.current.rightButton.isPressed)
                {
                    currentPointerPos = Mouse.current.position.ReadValue();
                    isRotatingInputActive = true;
                }
            }

            if (isRotatingInputActive && !IsPointerOverUI(currentPointerPos))
            {
                if (!_isRotating)
                {
                    _isRotating = true;
                    _lastPointerPosition = currentPointerPos;
                    // Note: we don't set _hasDragged to true immediately, 
                    // we wait until they move beyond the threshold.
                }

                Vector2 delta = currentPointerPos - _lastPointerPosition;
                _lastPointerPosition = currentPointerPos;

                // Check if we've moved enough to be considered a drag instead of a click
                if (!_hasDragged)
                {
                    float totalDist = Vector2.Distance(_pointerDownPosition, currentPointerPos);
                    if (totalDist > dragThreshold)
                    {
                        _hasDragged = true;
                    }
                }

                if (delta.sqrMagnitude > 0.001f)
                {
                    // Rotate the pivot
                    _cameraPivot.Rotate(Vector3.up, delta.x * rotationSpeed, Space.World);
                    _cameraPivot.Rotate(_cameraPivot.right, -delta.y * rotationSpeed, Space.World);
                    
                    if (isSingleTouch && Time.frameCount % 30 == 0) 
                    {
                         Debug.Log($"[HexGrid] Mobile Rotation: Delta({delta.x:0.0}, {delta.y:0.0}) | Pivot Rot: {_cameraPivot.localEulerAngles}");
                    }
                }
            }
            else
            {
                _isRotating = false;
            }

            // --- Zoom ---
            float zoomDelta = 0;
            if (Mouse.current != null)
            {
                Vector2 mousePos = Mouse.current.position.ReadValue();
                if (!IsPointerOverUI(mousePos))
                {
                    zoomDelta = Mouse.current.scroll.ReadValue().y * 0.01f;
                }
            }

            if (Touchscreen.current != null && Touchscreen.current.touches.Count >= 2)
            {
                var touch0 = Touchscreen.current.touches[0];
                var touch1 = Touchscreen.current.touches[1];

                if (touch0.isInProgress && touch1.isInProgress)
                {
                    if (!IsPointerOverUI(touch0.position.ReadValue()) && 
                        !IsPointerOverUI(touch1.position.ReadValue()))
                    {
                        Vector2 pos0 = touch0.position.ReadValue();
                        Vector2 pos1 = touch1.position.ReadValue();
                        Vector2 prevPos0 = pos0 - touch0.delta.ReadValue();
                        Vector2 prevPos1 = pos1 - touch1.delta.ReadValue();

                        float prevDist = Vector2.Distance(prevPos0, prevPos1);
                        float currDist = Vector2.Distance(pos0, pos1);

                        zoomDelta = (currDist - prevDist) * 0.01f; // Adjusted sensitivity
                    }
                }
            }

            if (Mathf.Abs(zoomDelta) > 0.001f)
            {
                _currentCameraDistance = Mathf.Clamp(_currentCameraDistance - zoomDelta * zoomSpeed, minCameraDistance, maxCameraDistance);
                
                // Update camera local position relative to pivot
                Vector3 zoomDir = _mainCamera.transform.localPosition.normalized;
                if (zoomDir == Vector3.zero) zoomDir = -Vector3.forward; // Fallback
                _mainCamera.transform.localPosition = zoomDir * _currentCameraDistance;
            }
        }
        
        private static bool IsPointerOverUI()
        {
            if (Pointer.current == null) return false;
            return IsPointerOverUI(Pointer.current.position.ReadValue());
        }

        private static bool IsPointerOverUI(Vector2 screenPosition)
        {
            if (EventSystem.current == null)
                return false;

            var eventData = new PointerEventData(EventSystem.current)
            {
                position = screenPosition
            };

            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);

            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go != null && ShouldBlockWorldInput(go))
                {
                    // Log only once per frame on mobile to see what's blocking
                    if (Touchscreen.current != null && Time.frameCount % 120 == 0)
                    {
                        Debug.Log($"[HexGrid] UI Blocked by: {go.name} at {screenPosition}");
                    }
                    return true;
                }
            }

            return false;
        }

        private static bool ShouldBlockWorldInput(GameObject hitObject)
        {
            if (hitObject.GetComponentInParent<UIPassthroughWorldInput>() != null)
                return false;

            var canvasGroups = hitObject.GetComponentsInParent<CanvasGroup>(false);
            for (int i = 0; i < canvasGroups.Length; i++)
            {
                if (!canvasGroups[i].blocksRaycasts)
                    return false;
            }

            return true;
        }

        public void SetOrbitSpeedMultiplier(float multiplier)
        {
            orbitSpeedMultiplier = Mathf.Clamp(multiplier, 0f, 100f);
        }

        public void SetTimeOfDay(float time01)
        {
            if (!useAutoRotation) return;
            
            time01 = Mathf.Repeat(time01, 1f);

            Vector3 axis = localNorthPole.sqrMagnitude > 0.0001f ? localNorthPole.normalized : Vector3.up;
            float degrees = time01 * 360f;

            transform.localRotation = _baseLocalRotation * Quaternion.AngleAxis(degrees, axis);
        }

        private void OnDrawGizmos()
        {
            if (!drawPoleGizmos) return;

            Vector3 axisLocal = localNorthPole.sqrMagnitude > 0.0001f ? localNorthPole.normalized : Vector3.up;
            Vector3 axisWorld = transform.TransformDirection(axisLocal).normalized;

            Vector3 origin = transform.position;
            float len = poleGizmoLength > 0 ? poleGizmoLength : 1f;

            Vector3 north = origin + axisWorld * len;
            Vector3 south = origin - axisWorld * len;

            Gizmos.color = Color.cyan; // north
            Gizmos.DrawLine(origin, north);
            Gizmos.DrawSphere(north, poleGizmoSphereRadius);

            Gizmos.color = Color.magenta; // south
            Gizmos.DrawLine(origin, south);
            Gizmos.DrawSphere(south, poleGizmoSphereRadius);
        }

        public void RebindBaseRotationToCurrent()
        {
            // If the user manually rotated the camera via the pivot, 
            // we might want the planet's internal "north" to align with something.
            // But since the request was to ONLY rotate the camera, the planet rotation stays fixed.
            // We just keep this for compatibility if other scripts call it.
        }
        
        void HandleInput()
        {
            Vector2 inputPosition = Pointer.current.position.ReadValue();
            var inputRay = _mainCamera.ScreenPointToRay(inputPosition);
            
            if (Physics.Raycast(inputRay, out var hit, 1000f))
            {
                // Convert hit point to local space once
                Vector3 localHitDirection = transform.InverseTransformPoint(hit.point).normalized;
                
                HexCell closestCell = null;
                float maxDot = -1f;

                for (int i = 0; i < _cells.Length; i++)
                {
                    float dot = Vector3.Dot(localHitDirection, _cells[i].position.normalized);
                    if (dot > maxDot)
                    {
                        maxDot = dot;
                        closestCell = _cells[i];
                    }
                }

                if (closestCell != null)
                {
                    TouchCell(closestCell);
                }
            }
        }

        void TouchCell(HexCell cell)
        {
            _highlighter.SetTarget(cell);

            // Command units to move to the clicked cell
            if (UnitManager.Instance != null)
            {
                UnitManager.Instance.CommandAllUnits(cell);
            }

            // If we clicked the same cell, unselect it
            if (_lastTouchedCell != cell)
            {
                _lastTouchedCell = cell;
                Debug.Log($"Touched cell at {cell.coordinates}");
                
                OpenBuildPanel?.Invoke(cell);
            }
        }
        
        void GenerateSphere()
        {
            _points = new List<Vector3>();
            _middlePointIndexCache = new Dictionary<long, int>();

            // 1. Create the 12 base vertices
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            AddVertex(new Vector3(-1,  t,  0)); AddVertex(new Vector3( 1,  t,  0));
            AddVertex(new Vector3(-1, -t,  0)); AddVertex(new Vector3( 1, -t,  0));
            AddVertex(new Vector3( 0, -1,  t)); AddVertex(new Vector3( 0,  1,  t));
            AddVertex(new Vector3( 0, -1, -t)); AddVertex(new Vector3( 0,  1, -t));
            AddVertex(new Vector3( t,  0, -1)); AddVertex(new Vector3( t,  0,  1));
            AddVertex(new Vector3(-t,  0, -1)); AddVertex(new Vector3(-t,  0,  1));

            // 2. Define the 20 initial triangles
            var faces = new List<TriangleInstance>();
            faces.Add(new TriangleInstance(0, 11, 5));  faces.Add(new TriangleInstance(0, 5, 1));
            faces.Add(new TriangleInstance(0, 1, 7));   faces.Add(new TriangleInstance(0, 7, 10));
            faces.Add(new TriangleInstance(0, 10, 11)); faces.Add(new TriangleInstance(1, 5, 9));
            faces.Add(new TriangleInstance(5, 11, 4));  faces.Add(new TriangleInstance(11, 10, 2));
            faces.Add(new TriangleInstance(10, 7, 6));  faces.Add(new TriangleInstance(7, 1, 8));
            faces.Add(new TriangleInstance(3, 9, 4));   faces.Add(new TriangleInstance(3, 4, 2));
            faces.Add(new TriangleInstance(3, 2, 6));   faces.Add(new TriangleInstance(3, 6, 8));
            faces.Add(new TriangleInstance(3, 8, 9));   faces.Add(new TriangleInstance(4, 9, 5));
            faces.Add(new TriangleInstance(2, 4, 11));  faces.Add(new TriangleInstance(6, 2, 10));
            faces.Add(new TriangleInstance(8, 6, 7));   faces.Add(new TriangleInstance(9, 8, 1));

            // 3. Subdivide
            for (int i = 0; i < _subdivisions; i++)
            {
                var faces2 = new List<TriangleInstance>();
                foreach (var tri in faces)
                {
                    int a = GetMiddlePoint(tri.v1, tri.v2);
                    int b = GetMiddlePoint(tri.v2, tri.v3);
                    int c = GetMiddlePoint(tri.v3, tri.v1);

                    faces2.Add(new TriangleInstance(tri.v1, a, c));
                    faces2.Add(new TriangleInstance(tri.v2, b, a));
                    faces2.Add(new TriangleInstance(tri.v3, c, b));
                    faces2.Add(new TriangleInstance(a, b, c));
                }
                faces = faces2;
            }

            // 4. Spawn Cells at vertices
            _cells = new HexCell[_points.Count];
            int totalWeight = GetTotalWeight(gridType.cellDistribution);

            for (int i = 0; i < _points.Count; i++)
            {
                _cells[i] = new HexCell();
                _cells[i].position = _points[i] * radius;
                _cells[i].coordinates = new HexCoordinates(i, 0);

                _cells[i].type = GetRandomCellType(gridType.cellDistribution, totalWeight, ref _rng);
                _cells[i].elevated = _cells[i].type.elevated;
                _cells[i].descending = _cells[i].type.descending;
                _cells[i].spawnPoints = new Vector3[_cells[i].type.buildingSlots];
                _cells[i].constructs = new Dictionary<int, GameObject>();
                _cells[i].oreVeins = new Dictionary<int, OreVein>();

                if (_cells[i].elevated)
                {
                    var maxElevation = _seaLevelElevation + _cells[i].type.elevationRange;
                    int maxExclusive = (maxElevation >= gridType.highestElevation)
                        ? (gridType.highestElevation + 1)
                        : (maxElevation + 1);

                    _cells[i].elevation = _rng.RangeInt(_seaLevelElevation, maxExclusive);
                }
                else if (_cells[i].descending)
                {
                    var minElevation = _seaLevelElevation - _cells[i].type.descentRange;
                    int minInclusive = (minElevation <= gridType.lowestElevation)
                        ? gridType.lowestElevation
                        : minElevation;

                    _cells[i].elevation = _rng.RangeInt(minInclusive, _seaLevelElevation + 1);
                }
            }

            // 5. Link Neighbors based on final face edges
            foreach (var tri in faces)
            {
                _cells[tri.v1].AddNeighbor(_cells[tri.v2]);
                _cells[tri.v2].AddNeighbor(_cells[tri.v3]);
                _cells[tri.v3].AddNeighbor(_cells[tri.v1]);
            }
            
            foreach (var cell in _cells)
            {
                CalculateSpawnPoints(cell);
            }

            // 1) plates
            AssignPlates(recipe.plateCount);

            // 2) ocean/land plates + base CellTypes
            AssignLandAndOceanByConnectivity(recipe.oceanCoverage, recipe.landConnectivity);
            ApplyPlateBaseCellTypes();

            // Multi-pass refinement (does NOT change Water vs Land)
            RefineCellTypesByNeighborScoring(
                passes: 12,
                lockWaterVsLand: true
            );
            
            // 2.75) NOW that CellTypes are final, pick elevations from CellType rules
            ReassignElevationsFromCellTypes();

            // 2.85) Smooth elevations a bit to reduce harsh cliffs
            SmoothElevations(passes: 4, maxStepPerPass: 1);
            
            // Rivers: generated AFTER elevations are finalized/smoothed
            GenerateRivers(recipe.continentFragmentation);
            
            // NOW rebuild construction slots/spawn points using the FINAL CellType
            RefreshConstructionForAllCells();
            
            // 3) now that types are set, these systems make sense
            EnsureWalkablePaths();
            CalculateWaterDepths();

            // 4) Ore Generation
            GenerateOres();

            // Finalize
            _hexMesh.Triangulate(_cells);
            
            // Note: Neighbor logic and HexMesh triangulation will need spherical updates
        }
        
        public bool TryGetClosestCell(Vector3 worldPoint, out HexCell cell)
        {
            cell = null;
            if (_cells == null || _cells.Length == 0) return false;

            // Convert to local direction (same trick as HandleInput)
            Vector3 localDir = transform.InverseTransformPoint(worldPoint).normalized;

            HexCell closest = null;
            float bestDot = -1f;

            for (int i = 0; i < _cells.Length; i++)
            {
                var c = _cells[i];
                if (c == null) continue;

                float dot = Vector3.Dot(localDir, c.position.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    closest = c;
                }
            }

            cell = closest;
            return cell != null;
        }
        
        private void RefreshConstructionForAllCells()
        {
            if (_cells == null) return;

            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = _cells[i];
                if (cell?.type == null) continue;

                int slots = Mathf.Max(0, cell.type.buildingSlots);

                // Resize arrays to match the FINAL type
                cell.spawnPoints = new Vector3[slots];
                // Note: constructs dictionary is already initialized or we can reset it if type changed drastically
                // But usually we want to keep buildings if possible. 
                // For generation phase, we just ensure it's there.
                if (cell.constructs == null) cell.constructs = new Dictionary<int, GameObject>();
                if (cell.oreVeins == null) cell.oreVeins = new Dictionary<int, OreVein>();

                if (slots > 0)
                    CalculateSpawnPoints(cell);
            }
        }
        
        private void AssignPlates(int plateCount)
        {
            if (_cells == null || _cells.Length == 0) return;

            plateCount = Mathf.Clamp(plateCount, 1, _cells.Length);

            // Reset
            for (int i = 0; i < _cells.Length; i++)
                _cells[i].plateId = -1;

            // Domain-separated RNG for plates so later changes won't reshuffle everything else.
            ulong platesSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("plates"));
            var rng = new DeterministicRng(platesSeed);

            // Pick unique seed indices
            var chosen = new HashSet<int>();
            var frontier = new Queue<int>();

            for (int p = 0; p < plateCount; p++)
            {
                int idx;
                do
                {
                    idx = rng.RangeInt(0, _cells.Length);
                } while (!chosen.Add(idx));

                _cells[idx].plateId = p;
                frontier.Enqueue(idx);
            }

            // Multi-source BFS to flood-fill plates across the neighbor graph
            while (frontier.Count > 0)
            {
                int currentIndex = frontier.Dequeue();
                HexCell current = _cells[currentIndex];
                int pid = current.plateId;

                var neighbors = current.GetNeighbors();
                for (int i = 0; i < neighbors.Count; i++)
                {
                    var n = neighbors[i];
                    if (n == null) continue;
                    if (n.plateId != -1) continue;

                    n.plateId = pid;

                    // We need to enqueue by index. Since cells are stored by index in coordinates.x in your setup,
                    // we can use that (your HexCoordinates uses (i,0) at creation time).
                    frontier.Enqueue(n.coordinates.X);
                }
            }

            if (logPlateStats)
            {
                var counts = new int[plateCount];
                for (int i = 0; i < _cells.Length; i++)
                {
                    int pid = _cells[i].plateId;
                    if (pid >= 0 && pid < counts.Length) counts[pid]++;
                }

                int min = int.MaxValue, max = 0, sum = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    min = Mathf.Min(min, counts[i]);
                    max = Mathf.Max(max, counts[i]);
                    sum += counts[i];
                }

                Debug.Log($"Plates: count={plateCount}, cells={sum}, minSize={min}, maxSize={max}");
            }
        }
        
        private void AssignLandAndOceanByConnectivity(float oceanCoverage01, float landConnectivity01)
        {
            if (_cells == null || _cells.Length == 0)
                return;

            int plateCount = recipe.plateCount;
            if (plateCount <= 0) return;

            oceanCoverage01 = Mathf.Clamp01(oceanCoverage01);
            landConnectivity01 = Mathf.Clamp01(landConnectivity01);

            // Reset
            for (int i = 0; i < _cells.Length; i++)
                _cells[i].isOceanPlate = false;

            // Plate sizes
            var plateSizes = new int[plateCount];
            for (int i = 0; i < _cells.Length; i++)
            {
                int pid = _cells[i].plateId;
                if (pid >= 0 && pid < plateSizes.Length)
                    plateSizes[pid]++;
            }

            int targetLandCells = Mathf.RoundToInt((1f - oceanCoverage01) * _cells.Length);
            targetLandCells = Mathf.Clamp(targetLandCells, 0, _cells.Length);

            // Plate adjacency graph
            var adjacency = BuildPlateAdjacency(plateCount);

            // Deterministic RNG
            ulong selSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("landPlateSelection"));
            var rng = new DeterministicRng(selSeed);

            var isLandPlate = new bool[plateCount];
            int landCellsSoFar = 0;

            // Frontier holds plates adjacent to any selected land plate (candidate for "connected growth")
            var inFrontier = new bool[plateCount];
            var frontier = new List<int>(plateCount);

            void AddFrontierNeighbors(int p)
            {
                var neigh = adjacency[p];
                for (int i = 0; i < neigh.Count; i++)
                {
                    int n = neigh[i];
                    if (n < 0 || n >= plateCount) continue;
                    if (isLandPlate[n]) continue;
                    if (inFrontier[n]) continue;

                    inFrontier[n] = true;
                    frontier.Add(n);
                }
            }

            // Remaining plates for random picks (islands / extra continents)
            var remaining = new List<int>(plateCount);
            for (int p = 0; p < plateCount; p++)
                remaining.Add(p);

            // Seed with one starting land plate (if any land is desired)
            if (targetLandCells > 0 && remaining.Count > 0)
            {
                int startIndex = rng.RangeInt(0, remaining.Count);
                int startPlate = remaining[startIndex];

                remaining[startIndex] = remaining[remaining.Count - 1];
                remaining.RemoveAt(remaining.Count - 1);

                isLandPlate[startPlate] = true;
                landCellsSoFar += plateSizes[startPlate];
                AddFrontierNeighbors(startPlate);
            }

            int safety = plateCount * 20;
            while (landCellsSoFar < targetLandCells && remaining.Count > 0 && safety-- > 0)
            {
                bool pickConnected = frontier.Count > 0 && rng.Chance(landConnectivity01);

                int chosenPlate;

                if (pickConnected)
                {
                    int fi = rng.RangeInt(0, frontier.Count);
                    chosenPlate = frontier[fi];

                    // remove from frontier
                    frontier[fi] = frontier[frontier.Count - 1];
                    frontier.RemoveAt(frontier.Count - 1);
                    inFrontier[chosenPlate] = false;
                }
                else
                {
                    int ri = rng.RangeInt(0, remaining.Count);
                    chosenPlate = remaining[ri];

                    // remove from remaining
                    remaining[ri] = remaining[remaining.Count - 1];
                    remaining.RemoveAt(remaining.Count - 1);
                }

                if (chosenPlate < 0 || chosenPlate >= plateCount) continue;
                if (isLandPlate[chosenPlate]) continue;

                isLandPlate[chosenPlate] = true;
                landCellsSoFar += plateSizes[chosenPlate];

                AddFrontierNeighbors(chosenPlate);

                // If we picked from frontier, it might still be sitting inside remaining; remove it once.
                for (int i = 0; i < remaining.Count; i++)
                {
                    if (remaining[i] != chosenPlate) continue;
                    remaining[i] = remaining[remaining.Count - 1];
                    remaining.RemoveAt(remaining.Count - 1);
                    break;
                }
            }

            // Apply to cells: non-land plates become ocean plates
            for (int i = 0; i < _cells.Length; i++)
            {
                int pid = _cells[i].plateId;
                if (pid < 0 || pid >= plateCount) continue;
                _cells[i].isOceanPlate = !isLandPlate[pid];
            }

            Debug.Log($"Land/Ocean: targetLandCells={targetLandCells}, actualLandCells={landCellsSoFar}, oceanCoverage={oceanCoverage01:0.00}, landConnectivity={landConnectivity01:0.00}");
        }
        
        private void RefineCellTypesByNeighborScoring(int passes, bool lockWaterVsLand)
        {
            if (_cells == null || _cells.Length == 0) return;
            if (gridType == null || gridType.cellDistribution == null || gridType.cellDistribution.Count == 0) return;

            passes = Mathf.Clamp(passes, 1, 100);

            bool IsWaterType(CellType t) =>
                t != null &&
                !string.IsNullOrWhiteSpace(t.typeName) &&
                t.typeName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;

            // Map CellType -> generation settings (from GridType)
            var settingsByType = new Dictionary<CellType, WeightedCellType>();
            for (int i = 0; i < gridType.cellDistribution.Count; i++)
            {
                var w = gridType.cellDistribution[i];
                if (w?.type == null) continue;

                // If duplicates exist, first wins (or change this to "last wins" if you prefer)
                if (!settingsByType.ContainsKey(w.type))
                    settingsByType.Add(w.type, w);
            }

            // Candidate lists per group
            var landTypes = new List<CellType>();
            var waterTypes = new List<CellType>();

            for (int i = 0; i < gridType.cellDistribution.Count; i++)
            {
                var w = gridType.cellDistribution[i];
                if (w?.type == null) continue;

                if (IsWaterType(w.type)) waterTypes.Add(w.type);
                else landTypes.Add(w.type);
            }

            if (landTypes.Count == 0 || waterTypes.Count == 0) return;

            // Group counts + targets (based on GridType weights)
            int landCellCount = 0, waterCellCount = 0;
            var landCurrent = new Dictionary<CellType, int>();
            var waterCurrent = new Dictionary<CellType, int>();

            for (int i = 0; i < _cells.Length; i++)
            {
                var c = _cells[i];
                if (c?.type == null) continue;

                if (IsWaterType(c.type))
                {
                    waterCellCount++;
                    waterCurrent[c.type] = waterCurrent.TryGetValue(c.type, out var v) ? v + 1 : 1;
                }
                else
                {
                    landCellCount++;
                    landCurrent[c.type] = landCurrent.TryGetValue(c.type, out var v) ? v + 1 : 1;
                }
            }

            Dictionary<CellType, int> BuildTargets(List<CellType> types, int groupCount)
            {
                var targets = new Dictionary<CellType, int>();

                int sumW = 0;
                for (int i = 0; i < types.Count; i++)
                {
                    var t = types[i];
                    int w = settingsByType.TryGetValue(t, out var s) ? Mathf.Max(1, s.weight) : 1;
                    sumW += w;
                }

                int assigned = 0;
                for (int i = 0; i < types.Count; i++)
                {
                    var t = types[i];
                    int w = settingsByType.TryGetValue(t, out var s) ? Mathf.Max(1, s.weight) : 1;

                    int tgt = Mathf.FloorToInt(groupCount * (w / (float)sumW));
                    targets[t] = tgt;
                    assigned += tgt;
                }

                return targets;
            }

            var landTarget = BuildTargets(landTypes, landCellCount);
            var waterTarget = BuildTargets(waterTypes, waterCellCount);

            // Global quota pressure (keeps distribution near weights)
            const float quotaPenaltyStrength = 1.25f;

            // Temperature schedule (high -> low)
            float tempStart = 1.15f;
            float tempEnd = 0.25f;

            ulong stageSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("neighborScoringRefine"));
            var indices = new int[_cells.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;

            void Shuffle(int[] arr, ref DeterministicRng rng)
            {
                for (int i = arr.Length - 1; i > 0; i--)
                {
                    int j = rng.RangeInt(0, i + 1);
                    (arr[i], arr[j]) = (arr[j], arr[i]);
                }
            }

            CellType Sample(List<CellType> candidates, float[] scores, float temperature, ref DeterministicRng rng)
            {
                float max = float.NegativeInfinity;
                for (int i = 0; i < candidates.Count; i++) if (scores[i] > max) max = scores[i];

                float sum = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float x = (scores[i] - max) / Mathf.Max(0.0001f, temperature);
                    sum += Mathf.Exp(x);
                }

                float r = rng.RangeFloat(0f, sum);
                float acc = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float x = (scores[i] - max) / Mathf.Max(0.0001f, temperature);
                    acc += Mathf.Exp(x);
                    if (r <= acc) return candidates[i];
                }

                return candidates[0];
            }

            var scoreBuf = new float[Mathf.Max(landTypes.Count, waterTypes.Count)];

            for (int pass = 0; pass < passes; pass++)
            {
                float t01 = passes <= 1 ? 1f : pass / (float)(passes - 1);
                float temperature = Mathf.Lerp(tempStart, tempEnd, t01);

                ulong passSeed = SeedUtility.Combine(stageSeed, (ulong)pass);
                var passRng = new DeterministicRng(passSeed);

                Shuffle(indices, ref passRng);

                int changesThisPass = 0;

                for (int ii = 0; ii < indices.Length; ii++)
                {
                    int idx = indices[ii];
                    var cell = _cells[idx];
                    if (cell?.type == null) continue;

                    bool isWaterCell = IsWaterType(cell.type);

                    var candidates = isWaterCell ? waterTypes : landTypes;
                    var currentCounts = isWaterCell ? waterCurrent : landCurrent;
                    var targets = isWaterCell ? waterTarget : landTarget;

                    var neigh = cell.GetNeighbors();

                    for (int c = 0; c < candidates.Count; c++)
                    {
                        CellType cand = candidates[c];

                        settingsByType.TryGetValue(cand, out var s);
                        int weight = s != null ? Mathf.Max(1, s.weight) : 1;
                        float candClusterStrength = s != null ? Mathf.Clamp01(s.clusterStrength) : 0.5f;
                        int candCap = s != null ? Mathf.Clamp(s.clusterCap, 0, 6) : 3;
                        float candOverPenalty = s != null ? Mathf.Max(0f, s.overCapPenalty) : 1.0f;

                        int same = 0;
                        for (int n = 0; n < neigh.Count; n++)
                        {
                            var nb = neigh[n];
                            if (nb?.type == null) continue;

                            if (lockWaterVsLand && IsWaterType(nb.type) != isWaterCell)
                                continue;

                            if (nb.type == cand) same++;
                        }

                        float score = Mathf.Log(weight);

                        // Per-type clustering, optionally scaled by a global knob (clustering01)
                        float attraction = Mathf.Lerp(0.1f, 2.4f, candClusterStrength);

                        int capped = Mathf.Min(same, candCap);
                        int over = Mathf.Max(0, same - candCap);

                        score += attraction * capped;
                        score -= candOverPenalty * (over * over);

                        // Keep totals near weights
                        int cur = currentCounts.TryGetValue(cand, out var cv) ? cv : 0;
                        int tgt = targets.TryGetValue(cand, out var tv) ? tv : 0;

                        if (tgt > 0 && cur > tgt)
                        {
                            float overFrac = (cur - tgt) / (float)tgt;
                            score -= quotaPenaltyStrength * overFrac;
                        }

                        // Jitter to avoid tie artifacts
                        score += passRng.RangeFloat(-0.02f, 0.02f);

                        scoreBuf[c] = score;
                    }

                    CellType oldType = cell.type;
                    CellType newType = Sample(candidates, scoreBuf, temperature, ref passRng);

                    if (newType != oldType)
                    {
                        if (currentCounts.ContainsKey(oldType)) currentCounts[oldType]--;
                        currentCounts[newType] = currentCounts.TryGetValue(newType, out var v) ? v + 1 : 1;

                        cell.type = newType;
                        changesThisPass++;
                    }
                }

                if (changesThisPass == 0)
                    break;
            }
        }
        
        private void ReassignElevationsFromCellTypes()
        {
            if (_cells == null || _cells.Length == 0) return;
            if (gridType == null) return;

            // Domain-separated RNG so elevation rolls stay stable if you tweak other passes.
            ulong elevSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("elevationFromCellType"));
            var rng = new DeterministicRng(elevSeed);

            for (int i = 0; i < _cells.Length; i++)
            {
                var c = _cells[i];
                if (c?.type == null) continue;

                int min, maxExclusive;
                GetAllowedElevationRange(c, out min, out maxExclusive);

                c.elevation = rng.RangeInt(min, maxExclusive);
            }
        }

        private void GetAllowedElevationRange(HexCell c, out int minInclusive, out int maxExclusive)
        {
            // Rule:
            // - NOT descending => always >= seaLevel + 1
            // - descending => allowed <= seaLevel (and below)
            int sea = _seaLevelElevation;

            if (c.type.descending)
            {
                int min = sea - Mathf.Max(0, c.type.descentRange);
                minInclusive = Mathf.Max(gridType.lowestElevation, min);

                int maxInc = Mathf.Min(gridType.highestElevation, sea);
                maxExclusive = maxInc + 1;
                return;
            }

            // Non-descending => always above sea
            int aboveSeaMin = sea + 1;

            if (c.type.elevated)
            {
                int maxInc = sea + Mathf.Max(0, c.type.elevationRange);
                minInclusive = Mathf.Clamp(aboveSeaMin, gridType.lowestElevation, gridType.highestElevation);

                maxInc = Mathf.Clamp(maxInc, gridType.lowestElevation, gridType.highestElevation);
                maxExclusive = maxInc + 1;

                // Safety: if range collapses, make it a single value
                if (maxExclusive <= minInclusive) maxExclusive = minInclusive + 1;
                return;
            }

            // Flat land type: exactly sea + 1
            int flat = Mathf.Clamp(aboveSeaMin, gridType.lowestElevation, gridType.highestElevation);
            minInclusive = flat;
            maxExclusive = flat + 1;
        }

        private void SmoothElevations(int passes, int maxStepPerPass)
        {
            if (_cells == null || _cells.Length == 0) return;
            if (gridType == null) return;

            passes = Mathf.Clamp(passes, 0, 50);
            maxStepPerPass = Mathf.Clamp(maxStepPerPass, 1, 5);
            if (passes == 0) return;

            var next = new int[_cells.Length];

            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < _cells.Length; i++)
                {
                    var c = _cells[i];
                    if (c?.type == null)
                    {
                        next[i] = 0;
                        continue;
                    }

                    var neigh = c.GetNeighbors();
                    if (neigh == null || neigh.Count == 0)
                    {
                        next[i] = c.elevation;
                        continue;
                    }

                    int sum = 0;
                    int count = 0;

                    for (int n = 0; n < neigh.Count; n++)
                    {
                        var nb = neigh[n];
                        if (nb == null) continue;

                        sum += nb.elevation;
                        count++;
                    }

                    if (count == 0)
                    {
                        next[i] = c.elevation;
                        continue;
                    }

                    // Target: neighbor average, slightly biased toward current value to avoid over-flattening
                    float avg = sum / (float)count;
                    float targetF = Mathf.Lerp(c.elevation, avg, 0.65f);
                    int target = Mathf.RoundToInt(targetF);

                    // Move only a limited step per pass
                    int delta = target - c.elevation;
                    delta = Mathf.Clamp(delta, -maxStepPerPass, maxStepPerPass);

                    int proposed = c.elevation + delta;

                    // Clamp to what this cell type allows
                    int min, maxEx;
                    GetAllowedElevationRange(c, out min, out maxEx);
                    int maxInc = maxEx - 1;

                    proposed = Mathf.Clamp(proposed, min, maxInc);
                    next[i] = proposed;
                }

                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i] == null) continue;
                    _cells[i].elevation = next[i];
                }
            }
        }

        private List<int>[] BuildPlateAdjacency(int plateCount)
        {
            var adjacency = new List<int>[plateCount];
            for (int i = 0; i < plateCount; i++)
                adjacency[i] = new List<int>();

            // Use a hashset per plate to avoid duplicates
            var seen = new HashSet<int>[plateCount];
            for (int i = 0; i < plateCount; i++)
                seen[i] = new HashSet<int>();

            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = _cells[i];
                int p = cell.plateId;
                if (p < 0 || p >= plateCount) continue;

                var neigh = cell.GetNeighbors();
                for (int n = 0; n < neigh.Count; n++)
                {
                    var other = neigh[n];
                    if (other == null) continue;

                    int q = other.plateId;
                    if (q < 0 || q >= plateCount) continue;
                    if (q == p) continue;

                    if (seen[p].Add(q)) adjacency[p].Add(q);
                    if (seen[q].Add(p)) adjacency[q].Add(p);
                }
            }

            return adjacency;
        }

        private void ApplyPlateBaseCellTypes()
        {
            if (gridType == null || gridType.cellDistribution == null || gridType.cellDistribution.Count == 0)
            {
                Debug.LogWarning("ApplyPlateBaseCellTypes: gridType/cellDistribution missing.");
                return;
            }

            var water = new List<WeightedCellType>();
            var land = new List<WeightedCellType>();

            foreach (var w in gridType.cellDistribution)
            {
                if (w == null || w.type == null) continue;

                if (!string.IsNullOrEmpty(w.type.typeName) && w.type.typeName.Contains("Water"))
                    water.Add(w);
                else
                    land.Add(w);
            }

            if (water.Count == 0 || land.Count == 0)
            {
                Debug.LogWarning("ApplyPlateBaseCellTypes: Need at least one Water-type and one non-Water type in GridType.cellDistribution (typeName contains 'Water').");
                return;
            }

            int plateCount = recipe.plateCount;
            if (plateCount <= 0) return;

            // Domain-separated RNG so this doesn't affect other stages.
            ulong typeSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("plateBaseTypes"));
            var rng = new DeterministicRng(typeSeed);

            // Pick one base type per plate so plates look coherent.
            var plateBase = new CellType[plateCount];

            for (int p = 0; p < plateCount; p++)
            {
                bool ocean = false;
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i].plateId == p)
                    {
                        ocean = _cells[i].isOceanPlate;
                        break;
                    }
                }

                plateBase[p] = ocean
                    ? PickWeightedType(water, ref rng)
                    : PickWeightedType(land, ref rng);
            }

            for (int i = 0; i < _cells.Length; i++)
            {
                int pid = _cells[i].plateId;
                if (pid < 0 || pid >= plateBase.Length) continue;
                _cells[i].type = plateBase[pid];
            }
        }
        
        private static CellType PickWeightedType(List<WeightedCellType> list, ref DeterministicRng rng)
        {
            int total = 0;
            for (int i = 0; i < list.Count; i++)
                total += Mathf.Max(0, list[i].weight);

            int r = rng.RangeInt(0, total);
            int cur = 0;

            for (int i = 0; i < list.Count; i++)
            {
                cur += Mathf.Max(0, list[i].weight);
                if (r < cur) return list[i].type;
            }

            return list[0].type;
        }

        int GetTotalWeight(List<WeightedCellType> list)
        {
            int total = 0;
            foreach (var item in list) total += item.weight;
            return total;
        }

        CellType GetRandomCellType(List<WeightedCellType> list, int totalWeight, ref DeterministicRng rng)
        {
            int r = rng.RangeInt(0, totalWeight);
            int currentWeight = 0;

            foreach (var item in list)
            {
                currentWeight += item.weight;
                if (r < currentWeight) return item.type;
            }
            return list[0].type;
        }
        
        private int AddVertex(Vector3 p)
        {
            _points.Add(p.normalized);
            return _points.Count - 1;
        }

        private int GetMiddlePoint(int p1, int p2)
        {
            long smallerIndex = Mathf.Min(p1, p2);
            long greaterIndex = Mathf.Max(p1, p2);
            long key = (smallerIndex << 32) + greaterIndex;

            if (_middlePointIndexCache.TryGetValue(key, out int ret)) return ret;

            Vector3 point1 = _points[p1];
            Vector3 point2 = _points[p2];
            Vector3 middle = (point1 + point2) / 2f;

            int i = AddVertex(middle);
            _middlePointIndexCache.Add(key, i);
            return i;
        }
        
        void CalculateWaterDepths()
        {
            Queue<HexCell> searchFrontier = new Queue<HexCell>();

            bool IsWater(HexCell c) =>
                c?.type != null &&
                !string.IsNullOrWhiteSpace(c.type.typeName) &&
                c.type.typeName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;

            foreach (var cell in _cells)
            {
                if (IsWater(cell))
                {
                    cell.waterDepth = 999;

                    // "Enclosed" should mean: this water tile is surrounded by LAND (a lake),
                    // not surrounded by water (open ocean).
                    bool isEnclosedByLand = true;
                    foreach (var n in cell.GetNeighbors())
                    {
                        if (IsWater(n))
                        {
                            isEnclosedByLand = false;
                            break;
                        }
                    }

                    if (isEnclosedByLand && _rng.Chance(0.2f))
                        cell.waterDepth = 3;
                }
                else
                {
                    cell.waterDepth = 0;
                    searchFrontier.Enqueue(cell);
                }
            }

            while (searchFrontier.Count > 0)
            {
                HexCell current = searchFrontier.Dequeue();

                foreach (var neighbor in current.GetNeighbors())
                {
                    if (IsWater(neighbor) && neighbor.waterDepth > current.waterDepth + 1)
                    {
                        neighbor.waterDepth = current.waterDepth + 1;
                        searchFrontier.Enqueue(neighbor);
                    }
                }
            }
        }
        
        private void EnsureRiverBandRenderer()
        {
            if (_riverBandMesh != null) return;

            var go = new GameObject("Rivers (Bands)");
            go.transform.SetParent(transform, false);

            _riverBandMesh = go.AddComponent<RiverBandMesh>();

            var mr = go.GetComponent<MeshRenderer>();

            Material mat;
            if (riverBandMaterialOverride != null)
            {
                mat = riverBandMaterialOverride;
            }
            else
            {
                var sh = Shader.Find("Custom/HexPlanet_DynamicRotation");
                if (sh == null)
                {
                    Debug.LogError("River bands: could not find shader 'Custom/HexPlanet_DynamicRotation'. Assign riverBandMaterialOverride.");
                    sh = Shader.Find("Standard");
                }
                mat = new Material(sh);
            }

            mat.renderQueue = 2450;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // IMPORTANT: match the shallowest (depth=0) water color
            _riverBandMesh.SetVertexColor(GetShallowWaterColorFallback());
        }

        // Build a list of LOCAL-space polylines that follow the exact slope band when delta==1
        private List<List<Vector3>> BuildRiverBandPolylines(List<List<int>> paths)
        {
            var result = new List<List<Vector3>>();
            if (_hexMesh == null || _cells == null) return result;

            for (int i = 0; i < paths.Count; i++)
            {
                var path = paths[i];
                if (path == null || path.Count < 2) continue;

                var pts = new List<Vector3>(path.Count * (riverSlopeSubdivisions + 4));

                for (int p = 0; p < path.Count - 1; p++)
                {
                    var a = _cells[path[p]];
                    var b = _cells[path[p + 1]];
                    if (a == null || b == null) continue;

                    // Reuse your exact sampling, but DO NOT apply any extra lift here beyond the tiny z-fight offset.
                    // (RiverBandMesh also applies its own surfaceOffset; if you want only one offset, set one to 0.)
                    AppendRiverSegmentPointsExact(pts, a, b);
                }

                if (pts.Count >= 2)
                    result.Add(pts);
            }

            return result;
        }
        
        private void GenerateRivers(float fragmentation01)
        {
            if (_cells == null || _cells.Length == 0) return;
            fragmentation01 = Mathf.Clamp01(fragmentation01);

            bool IsWater(HexCell c) =>
                c != null &&
                c.type != null &&
                !string.IsNullOrWhiteSpace(c.type.typeName) &&
                c.type.typeName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;

            for (int i = 0; i < _cells.Length; i++)
                _cells[i]?.ClearRivers();

            ulong riverSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("rivers"));
            var rng = new DeterministicRng(riverSeed);

            var landIndices = new List<int>(_cells.Length);
            for (int i = 0; i < _cells.Length; i++)
            {
                var c = _cells[i];
                if (c == null || c.type == null || IsWater(c)) continue;
                landIndices.Add(i);
            }

            landIndices.Sort((a, b) => _cells[b].elevation.CompareTo(_cells[a].elevation));

            int maxRivers = Mathf.Clamp(_cells.Length / 250, 3, 120);
            int riverCount = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1, maxRivers, fragmentation01)), 1, maxRivers);
            int maxLength = Mathf.RoundToInt(Mathf.Lerp(12, 80, fragmentation01));

            int springPool = Mathf.Clamp(_cells.Length / 40, 20, Mathf.Min(landIndices.Count, 400));
            springPool = Mathf.Min(springPool, landIndices.Count);

            var nextByCell = new int[_cells.Length];
            for (int i = 0; i < nextByCell.Length; i++) nextByCell[i] = -1;

            var sources = new List<int>();
            int spawned = 0;

            for (int attempt = 0; attempt < springPool && spawned < riverCount; attempt++)
            {
                int startIndex = landIndices[attempt];
                var start = _cells[startIndex];
                if (start == null || start.riverToNeighbors.Count > 0) continue;

                sources.Add(startIndex);

                int currentIndex = startIndex;
                var visited = new HashSet<int>();

                for (int step = 0; step < maxLength; step++)
                {
                    if (!visited.Add(currentIndex)) break;

                    var current = _cells[currentIndex];
                    if (current == null || IsWater(current)) break;

                    HexCell best = null;
                    int bestElevation = int.MaxValue;

                    var neighbors = current.GetNeighbors();
                    for (int n = 0; n < neighbors.Count; n++)
                    {
                        var nb = neighbors[n];
                        if (nb == null) continue;

                        if (nb.elevation < bestElevation)
                        {
                            bestElevation = nb.elevation;
                            best = nb;
                        }
                    }

                    if (best == null || best.elevation > current.elevation) break;

                    current.AddRiverTo(best);
                    nextByCell[currentIndex] = best.coordinates.X;

                    if (IsWater(best)) break;

                    currentIndex = best.coordinates.X;
                }
                spawned++;
            }

            var paths = BuildRiverPathsFromNext(nextByCell, sources, IsWater);

            EnsureRiverBandRenderer();
            var polylines = BuildRiverBandPolylines(paths);
            _riverBandMesh.SetVertexColor(riverVertexColor);
            _riverBandMesh.Build(polylines);

            Debug.Log($"Rivers: fragmentation={fragmentation01:0.00}, requested={riverCount}, spawned={spawned}, paths={paths.Count}, maxLen={maxLength}");
        }
        
        private List<List<int>> BuildRiverPathsFromNext(int[] nextByCell, List<int> sources, Func<HexCell, bool> isWater)
        {
            var result = new List<List<int>>();
            if (_cells == null || nextByCell == null) return result;

            for (int s = 0; s < sources.Count; s++)
            {
                int start = sources[s];
                if (start < 0 || start >= _cells.Length) continue;
                if (nextByCell[start] < 0) continue;

                var path = new List<int>();
                var visited = new HashSet<int>();

                int cur = start;
                while (cur >= 0 && cur < _cells.Length)
                {
                    if (!visited.Add(cur)) break;

                    path.Add(cur);

                    int next = nextByCell[cur];
                    if (next < 0 || next >= _cells.Length) break;

                    if (isWater(_cells[next]))
                    {
                        path.Add(next);
                        break;
                    }

                    cur = next;
                }

                if (path.Count >= 2)
                    result.Add(path);
            }

            return result;
        }

        private void AppendRiverSegmentPointsExact(List<Vector3> pts, HexCell a, HexCell b)
        {
            if (a == null || b == null || _hexMesh == null) return;

            Vector3 aCenter = a.PositionWithElevation;
            Vector3 bCenter = b.PositionWithElevation;
            Vector3 Lift(Vector3 p) => p + p.normalized * riverLineSurfaceOffset;

            if (pts.Count == 0)
                pts.Add(Lift(aCenter));

            if (!_hexMesh.TryGetEdgeCorners(a, b, out var c1, out var c2))
            {
                pts.Add(Lift(bCenter));
                return;
            }

            Vector3 edgeTopMid = (c1 + c2) * 0.5f;
            pts.Add(Lift(edgeTopMid));

            int delta = a.elevation - b.elevation;

            if (delta == 1)
            {
                // Exact slope band bottoms using your HexMesh logic
                _hexMesh.ComputeSlopeBandBottoms(c1, c2, a, b, out var b1, out var b2);

                Vector3 slopeBottomMid = (b1 + b2) * 0.5f;

                float lowerR = b.PositionWithElevation.magnitude;
                Vector3 rbMid = ((c1.normalized * lowerR) + (c2.normalized * lowerR)) * 0.5f;

                int steps = Mathf.Clamp(riverSlopeSubdivisions, 1, 24);

                // Smoothly walk down the slope band (this is the main “choppy” fix)
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)(steps + 1);
                    Vector3 p = Vector3.Lerp(edgeTopMid, slopeBottomMid, t);
                    pts.Add(Lift(p));
                }

                pts.Add(Lift(slopeBottomMid));

                // Optional: also ease toward the radial bottom mid (helps if your slope band is offset)
                for (int s = 1; s <= Mathf.Max(1, steps / 2); s++)
                {
                    float t = s / (float)(Mathf.Max(1, steps / 2) + 1);
                    Vector3 p = Vector3.Lerp(slopeBottomMid, rbMid, t);
                    pts.Add(Lift(p));
                }

                pts.Add(Lift(rbMid));
            }
            else if (delta >= 2)
            {
                // Cliff: no slope band in your mesh, so a sharp drop is expected
                float lowerR = b.PositionWithElevation.magnitude;
                Vector3 rbMid = ((c1.normalized * lowerR) + (c2.normalized * lowerR)) * 0.5f;
                pts.Add(Lift(rbMid));
            }

            pts.Add(Lift(bCenter));
        }

        void EnsureWalkablePaths()
        {
            foreach (var cell in _cells)
            {
                bool hasPath = false;
                List<HexCell> neighbors = cell.GetNeighbors();

                foreach (var neighbor in neighbors)
                {
                    if (neighbor == null) continue;

                    // Rivers are HARD blockers (C): can't cross this edge
                    if (cell.HasRiverTo(neighbor))
                        continue;

                    if (Mathf.Abs(cell.elevation - neighbor.elevation) <= 1)
                    {
                        hasPath = true;
                        break;
                    }
                }

                if (!hasPath && neighbors.Count > 0)
                {
                    foreach (var neighbor in neighbors)
                    {
                        if (neighbor == null) continue;

                        // Don't "fix" across rivers (still blocked)
                        if (cell.HasRiverTo(neighbor))
                            continue;

                        if (neighbor.type.typeName != "Water")
                        {
                            if (neighbor.elevation > cell.elevation)
                                neighbor.elevation = cell.elevation + 1;
                            else
                                neighbor.elevation = cell.elevation - 1;

                            Debug.Log($"Forced walkable path for cell {cell.coordinates}");
                        }
                    }
                }
            }
        }
        
        private void CalculateSpawnPoints(HexCell cell)
        {
            if (cell == null || cell.type == null || cell.type.buildingSlots <= 0) return;

            Vector3 center = cell.PositionWithElevation;
            List<HexCell> neighbors = cell.GetNeighbors();

            if (neighbors.Count < 3) return;

            // Sort neighbors clockwise/counter-clockwise to match HexMesh logic
            Vector3 up = cell.position.normalized;
            neighbors.Sort((a, b) => {
                Vector3 dirA = (a.position - cell.position).normalized;
                Vector3 dirB = (b.position - cell.position).normalized;
                Vector3 reference = Vector3.Cross(up, Vector3.up);
                if (reference.sqrMagnitude < 0.001f) reference = Vector3.Cross(up, Vector3.right);
                return Vector3.SignedAngle(reference, dirA, up).CompareTo(Vector3.SignedAngle(reference, dirB, up));
            });

            int nCount = neighbors.Count;
            // A hexagon has as many corners as neighbors.
            // We want to place spawn points at the corners of the cell.
            // The corners are calculated by averaging the cell center direction with two adjacent neighbors.
            
            float elevationOffset = 0.05f; // Slight lift to avoid z-fighting with the ground

            for (int i = 0; i < cell.type.buildingSlots; i++)
            {
                // We use the same corner calculation as in HexMesh.Triangulate
                int idx1 = i % nCount;
                int idx2 = (i + 1) % nCount;
                
                HexCell n1 = neighbors[idx1];
                HexCell n2 = neighbors[idx2];
                
                // GetCornerPosition logic:
                Vector3 cornerDir = (cell.position.normalized + n1.position.normalized + n2.position.normalized).normalized;
                float radiusAtCorner = cell.position.magnitude + cell.elevation * HexMetrics.elevationStep + elevationOffset;
                Vector3 cornerPos = cornerDir * radiusAtCorner;

                // Move halfway to center
                cell.spawnPoints[i] = Vector3.Lerp(cornerPos, center + center.normalized * elevationOffset, 0.5f);
            }
        }
        
        public bool TryCreateConstruct(HexCell cell, ConstructType type, int slotIndex)
        {
            if (cell == null || cell.type == null || type == null || type.prefab == null)
                return false;

            if (slotIndex < 0 || slotIndex >= cell.type.buildingSlots)
                return false;

            // Hard rule: no building on non-passable tiles (optional but recommended)
            if (!cell.type.isPassable)
                return false;

            // Hard rule: no building on water tiles (based on naming convention used elsewhere)
            if (IsWaterCell(cell))
                return false;

            if (cell.spawnPoints == null || cell.constructs == null)
                return false;

            if (cell.constructs.ContainsKey(slotIndex) && cell.constructs[slotIndex] != null)
            {
                Debug.Log($"Slot {slotIndex} is already occupied!");
                return false;
            }

            // Enforce Miner/Ore rules
            bool isMiner = type.tags != null && type.tags.Contains("Miner");
            bool hasOre = cell.oreVeins.ContainsKey(slotIndex);

            if (hasOre && !isMiner)
            {
                Debug.LogWarning($"[Build] Cannot build {type.constructName} on an ore vein. Only Miners allowed.");
                return false;
            }
            if (!hasOre && isMiner)
            {
                Debug.LogWarning($"[Build] Cannot build {type.constructName} here. Miners require an ore vein.");
                return false;
            }

            GameObject building = Instantiate(type.prefab, transform);

            var instance = building.GetComponent<ConstructInstance>();
            if (instance == null)
                instance = building.AddComponent<ConstructInstance>();
            
            instance.Initialize(type, cell, slotIndex);

            // Force registration in case Start hasn't run or missed it
            if (AutomationManager.Instance != null)
            {
                AutomationManager.Instance.RegisterBuilding(instance);
            }

            building.transform.localPosition = cell.spawnPoints[slotIndex];

            float reference = Mathf.Max(0.0001f, buildingScaleReferenceFieldSize);
            float scaleMultiplier = targetFieldSize / reference;
            scaleMultiplier = Mathf.Clamp(scaleMultiplier, buildingScaleMultiplierClamp.x, buildingScaleMultiplierClamp.y);

            building.transform.localScale = Vector3.one * (type.scale * scaleMultiplier);

            building.transform.LookAt(transform.TransformPoint(cell.spawnPoints[slotIndex] * 2f));

            cell.constructs[slotIndex] = building;
            
            if (debugShowPlates) Debug.Log($"[Build] Created {type.constructName} on cell {cell.coordinates} at slot {slotIndex}");

            // Check if this slot has an ore vein and add it to the building's inventory
            if (cell.oreVeins.TryGetValue(slotIndex, out var vein))
            {
                instance.assignedVein = vein;
                
                // Hide or destroy the visual representation of the ore vein when a building is placed
                if (vein.visualObject != null)
                {
                    vein.visualObject.SetActive(false);
                }

                if (instance != null && instance.inventory != null)
                {
                    Debug.Log($"[Mine] {instance.name} assigned to ore vein {vein.item.itemName} ({vein.amount}).");
                }
            }

            return true;
        }
        
        private void GenerateOres()
        {
            if (generationPreset == null || generationPreset.ores == null || generationPreset.ores.Count == 0) return;

            // Domain-separated RNG for ores
            ulong oreSeed = SeedUtility.Combine(resolvedSeed, SeedUtility.Hash64("ores"));
            var rng = new DeterministicRng(oreSeed);

            foreach (var cell in _cells)
            {
                if (cell.type == null || cell.type.buildingSlots <= 0) continue;
                if (IsWaterCell(cell)) continue;

                for (int i = 0; i < cell.type.buildingSlots; i++)
                {
                    foreach (var oreData in generationPreset.ores)
                    {
                        if (rng.Chance(oreData.probability))
                        {
                            var vein = new OreVein
                            {
                                item = oreData.item,
                                amount = rng.RangeInt(oreData.minAmount, oreData.maxAmount + 1)
                            };

                            if (oreData.visualPrefab != null)
                            {
                                GameObject visual = Instantiate(oreData.visualPrefab, transform);
                                visual.transform.localPosition = cell.spawnPoints[i];
                                
                                // Random rotation for variety
                                visual.transform.localRotation = Quaternion.Euler(0, rng.RangeFloat(0, 360), 0);
                                
                                // Match scale to half of the building scale
                                float reference = Mathf.Max(0.0001f, buildingScaleReferenceFieldSize);
                                float scaleMultiplier = targetFieldSize / reference;
                                scaleMultiplier = Mathf.Clamp(scaleMultiplier, buildingScaleMultiplierClamp.x, buildingScaleMultiplierClamp.y);
                                visual.transform.localScale = Vector3.one * (oreData.visualScale * scaleMultiplier * 0.5f);

                                // Alignment: Ores should point away from planet center just like buildings
                                visual.transform.LookAt(transform.TransformPoint(cell.spawnPoints[i] * 2f));

                                vein.visualObject = visual;
                            }

                            cell.oreVeins[i] = vein;
                            break; // One vein per slot
                        }
                    }
                }
            }
        }

        private static bool IsWaterCell(HexCell c)
        {
            return c?.type != null &&
                   !string.IsNullOrWhiteSpace(c.type.typeName) &&
                   c.type.typeName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private Color GetShallowWaterColorFallback()
        {
            if (_cells != null)
            {
                for (int i = 0; i < _cells.Length; i++)
                {
                    var c = _cells[i];
                    if (IsWaterCell(c))
                    {
                        var col = c.type.color;
                        col.a = 1f;
                        return col;
                    }
                }
            }

            if (gridType != null && gridType.cellDistribution != null)
            {
                for (int i = 0; i < gridType.cellDistribution.Count; i++)
                {
                    var w = gridType.cellDistribution[i];
                    if (w?.type != null && w.type.typeName?.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var col = w.type.color;
                        col.a = 1f;
                        return col;
                    }
                }
            }

            return new Color(0.05f, 0.35f, 0.95f, 1f);
        }
    }
}