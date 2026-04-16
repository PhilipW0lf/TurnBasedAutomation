using System.Collections.Generic;
using Automation;
using Automation.Classes;
using Automation.Datasets;
using Prefabs.Scripts;
using UnityEngine;
using HexMap.UnityScripts;

namespace UI.Scripts
{
    public class BuildPanelController : MonoBehaviour
    {
        private enum Tab
        {
            Connect,
            Buildings,
            Info
        }

        [Header("Data")]
        [SerializeField] private ConstructTypeDataset constructDataset;

        [Header("World")]
        [SerializeField] private HexGrid hexGrid;

        [Header("UI")]
        [SerializeField] private UnityEngine.UI.ScrollRect scrollRect;        // Parent ScrollRect
        [SerializeField] private RectTransform contentRoot;                   // Scroll View/Viewport/Content
        [SerializeField] private BuildableItemView buildablePrefab;           // Buildable.prefab
        [SerializeField] private ConnectableItemView connectablePrefab;       // Connectable.prefab
        [SerializeField] private InfoItemView infoPrefab;                     // InfoItem.prefab

        [Header("Connect Hover UI")]
        [SerializeField] private RectTransform hoverUiRoot;
        [SerializeField] private HoverMenuContainerView hoverMenuContainerPrefab;      // NEW: HoverMenuContainer.prefab
        [SerializeField] private HoverMenuSelectionButtonView hoverButtonPrefab;
        [SerializeField] private float hoverScreenOffsetY = 40f;
        
        [Header("Tab State (Read Only)")]
        [SerializeField] private Tab activeTab = Tab.Buildings;

        private HexCell _selectedCell;
        private readonly List<GameObject> _spawned = new();

        // Connect-mode state
        private ConstructInstance _pendingConnectSource;
        private readonly List<GameObject> _spawnedHoverUi = new();

        private void OnDisable()
        {
            CancelConnectMode();
        }

        private void OnEnable()
        {
            RebuildList();
        }

        public void SetSelectedCell(HexCell cell)
        {
            if (_selectedCell == cell) return; // Optimization: Don't rebuild if same cell
            
            _selectedCell = cell;
            CancelConnectMode();
            
            // When switching cells, we probably DO want to reset the scroll position
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
            
            RebuildListInternal(true);
        }

        public void ShowConnectTab()
        {
            if (activeTab == Tab.Connect) return;
            activeTab = Tab.Connect;
            CancelConnectMode();
            RebuildListInternal(true);
        }

        public void ShowBuildingsTab()
        {
            if (activeTab == Tab.Buildings) return;
            activeTab = Tab.Buildings;
            CancelConnectMode();
            RebuildListInternal(true);
        }

        public void ShowInfoTab()
        {
            if (activeTab == Tab.Info) return;
            activeTab = Tab.Info;
            CancelConnectMode();
            RebuildListInternal(true);
        }

        public void ShowBuiltTab()
        {
            ShowConnectTab();
        }

        public void RebuildList()
        {
            // If the user is currently dragging the scrollview, don't rebuild the list 
            // as it will definitely cause snapping/jumping.
            if (scrollRect != null && scrollRect.velocity.magnitude > 0.1f)
            {
                Debug.Log("[BuildPanel] Skipping RebuildList because user is scrolling.");
                return;
            }

            RebuildListInternal(false);
        }

        private void RebuildListInternal(bool resetScroll)
        {
            Debug.Log($"[BuildPanel] RebuildList called. Active Tab: {activeTab}");
            
            float scrollPos = -1;
            if (!resetScroll && scrollRect != null) 
                scrollPos = scrollRect.verticalNormalizedPosition;

            ClearList();

            if (contentRoot == null)
            {
                Debug.LogWarning("BuildPanelController: Missing contentRoot.");
                return;
            }

            switch (activeTab)
            {
                case Tab.Buildings:
                    BuildBuildingsList();
                    break;

                case Tab.Connect:
                    BuildConnectList();
                    break;

                case Tab.Info:
                    BuildInfoList();
                    break;
            }
            
            // Force layout update to ensure scroll position is applied correctly to new content
            if (resetScroll)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);
                if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
            }
            else if (scrollPos >= 0)
            {
                // If we're restoring position, we must rebuild so the ScrollRect knows the new bounds
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);
                if (scrollRect != null) scrollRect.verticalNormalizedPosition = scrollPos;
            }
            
            Debug.Log($"[BuildPanel] RebuildList finished. Spawned items: {_spawned.Count} | Restored Scroll: {(resetScroll ? 1f : scrollPos)}");
        }

        private void BuildBuildingsList()
        {
            if (buildablePrefab == null || constructDataset == null || constructDataset.constructs == null)
            {
                Debug.LogWarning("BuildPanelController: Missing building data or prefab.");
                return;
            }

            if (_selectedCell == null || _selectedCell.type == null) return;

            // 1. Get available buildings for this cell
            List<ConstructType> available = _selectedCell.type.allowedBuildings;
            if (available == null || available.Count == 0)
            {
                return;
            }

            // 2. Identify available slots
            List<int> emptyOreSlots = new List<int>();
            List<int> emptyNonOreSlots = new List<int>();

            for (int slotIdx = 0; slotIdx < _selectedCell.type.buildingSlots; slotIdx++)
            {
                if (_selectedCell.constructs.ContainsKey(slotIdx) && _selectedCell.constructs[slotIdx] != null)
                    continue;

                if (_selectedCell.oreVeins.ContainsKey(slotIdx))
                    emptyOreSlots.Add(slotIdx);
                else
                    emptyNonOreSlots.Add(slotIdx);
            }

            // 3. Show Miners for each Ore slot
            foreach (int slotIdx in emptyOreSlots)
            {
                OreVein vein = _selectedCell.oreVeins[slotIdx];
                foreach (var construct in available)
                {
                    if (construct == null) continue;
                    
                    // Miners can only be built on ore slots
                    bool isMiner = construct.tags != null && construct.tags.Contains("Miner");
                    if (!isMiner) continue;

                    var item = Instantiate(buildablePrefab, contentRoot);
                    int currentSlot = slotIdx;
                    string desc = $"Ore: {vein.item.itemName} ({vein.amount})";
                    item.Bind(construct, (c) => OnBuildClicked(c, currentSlot), desc);
                    _spawned.Add(item.gameObject);
                }
            }

            // 4. Show "Other Buildings" ONCE if there's at least one non-ore slot
            if (emptyNonOreSlots.Count > 0)
            {
                int targetSlot = emptyNonOreSlots[0]; // Build in the first available non-ore slot
                foreach (var construct in available)
                {
                    if (construct == null) continue;
                    
                    // Only show buildings that are NOT miners in the standard slots
                    bool isMiner = construct.tags != null && construct.tags.Contains("Miner");
                    if (isMiner) continue;

                    var item = Instantiate(buildablePrefab, contentRoot);
                    item.Bind(construct, (c) => OnBuildClicked(c, targetSlot));
                    _spawned.Add(item.gameObject);
                }
            }
            
            // Note: If you see gaps in the UI, check the 'Vertical Layout Group' component on the Content object.
            // Ensure 'Child Force Expand' Height is UNCHECKED to prevent items from spreading out.
        }

        private void BuildConnectList()
        {
            if (connectablePrefab == null)
            {
                Debug.LogWarning("BuildPanelController: Missing connectablePrefab (Connectable.prefab).");
                return;
            }

            if (_selectedCell == null || _selectedCell.constructs == null || _selectedCell.type == null)
                return;

            for (int i = 0; i < _selectedCell.type.buildingSlots; i++)
            {
                if (_selectedCell.constructs.TryGetValue(i, out var go) && go != null && go.TryGetComponent<ConstructInstance>(out var instance))
                {
                    var item = Instantiate(connectablePrefab, contentRoot);
                    item.Bind(instance, OnConnectClicked);
                    _spawned.Add(item.gameObject);
                }
            }
        }

        private void BuildInfoList()
        {
            Debug.Log($"[BuildPanel] Building Info List. Selected Cell: {(_selectedCell != null ? _selectedCell.coordinates.ToString() : "NULL")}");

            if (infoPrefab == null)
            {
                Debug.LogWarning("BuildPanelController: Missing infoPrefab (InfoItem.prefab).");
                return;
            }

            if (_selectedCell == null || _selectedCell.constructs == null || _selectedCell.type == null)
            {
                Debug.LogWarning($"[BuildPanel] Cannot build info list: Cell={_selectedCell != null}, Constructs={(_selectedCell?.constructs != null)}, Type={(_selectedCell?.type != null)}");
                return;
            }

            Debug.Log($"[BuildPanel] Selected Cell has {_selectedCell.constructs.Count} constructs.");

            foreach (var entry in _selectedCell.constructs)
            {
                var go = entry.Value;
                if (go != null && go.TryGetComponent<ConstructInstance>(out var instance))
                {
                    Debug.Log($"[BuildPanel] Spawning InfoItem for {instance.name} on slot {entry.Key}");
                    var item = Instantiate(infoPrefab, contentRoot);
                    if (item == null)
                    {
                        Debug.LogError("[BuildPanel] Failed to instantiate infoPrefab!");
                        continue;
                    }
                    item.Bind(instance);
                    _spawned.Add(item.gameObject);
                }
                else
                {
                    Debug.LogWarning($"[BuildPanel] Construct at slot {entry.Key} is null or missing ConstructInstance component.");
                }
            }
        }

        private void ClearList()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null)
                    Destroy(_spawned[i]);
            }
            _spawned.Clear();
        }

        private void OnBuildClicked(ConstructType construct, int slotIndex)
        {
            if (hexGrid == null || _selectedCell == null)
            {
                Debug.LogWarning("BuildPanelController: Cannot build, grid or cell is missing.");
                return;
            }

            if (hexGrid.TryCreateConstruct(_selectedCell, construct, slotIndex))
            {
                RebuildList();
            }
        }

        private void OnConnectClicked(ConstructInstance source)
        {
            if (source == null || hexGrid == null || hoverUiRoot == null || hoverButtonPrefab == null)
            {
                Debug.LogWarning("[CONNECT] Missing required references for connect mode.");
                return;
            }

            _pendingConnectSource = source;
            SpawnHoverMenusForAllConstructCells();
        }

        private void SpawnHoverMenusForAllConstructCells()
        {
            ClearHoverUi();

            Camera cam = Camera.main;
            if (cam == null || hoverUiRoot == null || hoverMenuContainerPrefab == null || hoverButtonPrefab == null)
            {
                Debug.LogWarning("BuildPanelController: Missing camera or hover UI references.");
                return;
            }

            foreach (var cell in hexGrid.Cells)
            {
                if (cell == null || cell.constructs == null || cell.type == null) continue;

                int count = cell.constructs.Count;
                if (count == 0) continue;

                Vector3 world = hexGrid.transform.TransformPoint(cell.PositionWithElevation);
                Vector3 screen = cam.WorldToScreenPoint(world);
                if (screen.z < 0.01f) continue;

                var container = Instantiate(hoverMenuContainerPrefab, hoverUiRoot);
                var rt = (RectTransform)container.transform;

                // Use RectTransformUtility to properly handle different screen resolutions/scales
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hoverUiRoot, (Vector2)screen, cam, out Vector2 localPoint))
                {
                    rt.anchorMin = rt.anchorMax = Vector2.zero;
                    rt.pivot = new Vector2(0.5f, 0.0f);
                    rt.anchoredPosition = localPoint + new Vector2(0f, hoverScreenOffsetY);
                }
                else
                {
                    // Fallback
                    rt.anchorMin = rt.anchorMax = Vector2.zero;
                    rt.pivot = new Vector2(0.5f, 0.0f);
                    rt.anchoredPosition = (Vector2)screen + new Vector2(0f, hoverScreenOffsetY);
                }

                RectTransform buttonParent = container.ContentRoot;

                foreach (var entry in cell.constructs)
                {
                    var go = entry.Value;
                    if (go != null && go.TryGetComponent<ConstructInstance>(out var target))
                    {
                        // Exclude the source building itself and any already connected building (current destination)
                        if (target == _pendingConnectSource) continue;
                        if (_pendingConnectSource.Destination == target) continue;

                        var btn = Instantiate(hoverButtonPrefab, buttonParent);

                        btn.Bind(null, () =>
                        {
                            TryConnect(_pendingConnectSource, target);
                            CancelConnectMode();
                            RebuildList();
                        });

                        _spawnedHoverUi.Add(btn.gameObject);
                    }
                }

                _spawnedHoverUi.Add(container.gameObject);
            }
        }

        private void TryConnect(ConstructInstance a, ConstructInstance b)
        {
            if (a == null || b == null) return;
            if (a == b) return;

            // One-way connection:
            // a outputs to b
            // b can have many sources (handled inside ConstructInstance)
            a.Destination = b;
        }

        private void CancelConnectMode()
        {
            _pendingConnectSource = null;
            ClearHoverUi();
        }

        private void ClearHoverUi()
        {
            for (int i = 0; i < _spawnedHoverUi.Count; i++)
            {
                if (_spawnedHoverUi[i] != null)
                    Destroy(_spawnedHoverUi[i]);
            }
            _spawnedHoverUi.Clear();
        }
    }
}