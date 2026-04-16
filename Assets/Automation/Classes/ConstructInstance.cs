using System;
using System.Collections.Generic;
using HexMap.UnityScripts;
using Units.UnityScripts;
using UnityEngine;

namespace Automation.Classes
{
    public sealed class ConstructInstance : MonoBehaviour
    {
        public ConstructType type;
        public HexCell parentCell;

        [Header("Automation / Connections")]
        [SerializeField] private ConstructInstance destination;
        public SimpleStorage inventory = new SimpleStorage();
        [SerializeField] public Recipe activeRecipe;
        public int currentCycleProgress;
        public float currentCycleProgressMinutes; // minutes towards completion

        [Tooltip("Incoming connections (read-only at runtime).")]
        [SerializeField] private List<ConstructInstance> sources = new List<ConstructInstance>();

        public event Action<ConstructInstance> DestinationChanged;
        public event Action SourcesChanged;

        [Header("Debug")]
        [SerializeField] private bool debugConnections = false;

        public IReadOnlyList<ConstructInstance> Sources => sources;

        public ConstructInstance Destination
        {
            get => destination;
            set
            {
                if (destination == value) return;

                if (destination != null)
                    destination.RemoveSource(this);

                destination = value;

                if (destination != null)
                    destination.AddSource(this);

                if (debugConnections)
                    Debug.Log($"[Connect] {name} output -> {(destination != null ? destination.name : "<null>")}", this);

                DestinationChanged?.Invoke(destination);
                RefreshConveyorBeltObject();
            }
        }

        public bool CanAcceptItem(Item item)
        {
            if (item == null || type == null) return false;

            // Storage buildings can accept anything? 
            // The prompt says "Buildings should only ever except the input items from their recipe"
            // Let's check if it's a "Storage" building first if that's a thing.
            bool isStorage = type.tags != null && type.tags.Contains("Storage");
            if (isStorage)
            {
                return inventory.GetAmount(item) < type.storageCapacity;
            }

            // Miners don't accept inputs
            bool isMiner = type.tags != null && type.tags.Contains("Miner");
            if (isMiner) return false;

            if (activeRecipe == null || activeRecipe.inputs == null) return false;

            foreach (var input in activeRecipe.inputs)
            {
                if (input.item == item)
                {
                    return inventory.GetAmount(item) < type.storageCapacity;
                }
            }

            return false;
        }

        private void AddSource(ConstructInstance source)
        {
            if (source == null) return;
            if (sources.Contains(source)) return;

            sources.Add(source);
            SourcesChanged?.Invoke();
        }

        private void RemoveSource(ConstructInstance source)
        {
            if (source == null) return;

            if (sources.Remove(source))
                SourcesChanged?.Invoke();
        }

        [Header("Automation / Conveyor Belt (Object)")]
        [SerializeField] private bool spawnConveyorBelt = true;

        [Tooltip("Prefab with ConveyorBelt + mesh/animator/etc.")]
        [SerializeField] private ConveyorBelt conveyorBeltPrefab;

        [SerializeField] private ConveyorBelt _spawnedBelt;

        public void Initialize(ConstructType constructType, HexCell cell, int slotIdx)
        {
            type = constructType;
            parentCell = cell;
            slotIndex = slotIdx;
            
            // Auto-select recipe if not already set, to ensure units can spawn even if no tick logic has run yet
            if (activeRecipe == null && type != null && type.allowedRecipes != null)
            {
                activeRecipe = type.allowedRecipes.Find(r => r != null);
            }
            
            // If the activeRecipe's properties are NULL but the source asset in ConstructType has them, 
            // it means the reference was lost or serialized incorrectly.
            if (activeRecipe != null && type != null && type.allowedRecipes != null)
            {
                var sourceRecipe = type.allowedRecipes.Find(r => r != null && r.recipeName == activeRecipe.recipeName);
                if (sourceRecipe != null)
                {
                    // Healing logic: if the serialized activeRecipe is missing data that the template has, re-assign
                    if (activeRecipe.unitToSpawn == null && sourceRecipe.unitToSpawn != null)
                    {
                        Debug.LogWarning($"[Init] {name} activeRecipe had NULL unitToSpawn, but the template in ConstructType had one. Re-assigning reference to template.");
                        activeRecipe = sourceRecipe;
                    }
                }
            }

            string recipeStatus = "None";
            if (activeRecipe != null)
            {
                recipeStatus = $"{activeRecipe.recipeName} (Unit: {(activeRecipe.unitToSpawn != null ? activeRecipe.unitToSpawn.unitName : "NULL")})";
            }

            Debug.Log($"[Init] {name} initialized for cell {cell.coordinates} at slot {slotIdx}. Recipe: {recipeStatus}", this);
        }

        void Start()
        {
            if (type != null && type.startingStorage != null)
            {
                foreach (var stack in type.startingStorage)
                {
                    inventory.Add(stack.item, stack.amount);
                }
            }

            if (activeRecipe == null && type != null && type.allowedRecipes != null)
            {
                activeRecipe = type.allowedRecipes.Find(r => r != null);
                if (activeRecipe != null && debugConnections)
                {
                    string inputStatus = (activeRecipe.inputs != null && activeRecipe.inputs.Count > 0) ? activeRecipe.inputs.Count.ToString() : "0";
                    string outputStatus = (activeRecipe.outputs != null && activeRecipe.outputs.Count > 0) ? activeRecipe.outputs.Count.ToString() : "0";
                    string unitStatus = (activeRecipe.unitToSpawn != null) ? activeRecipe.unitToSpawn.unitName : "None";
                    Debug.Log($"[Start] {name} auto-selected recipe: {activeRecipe.recipeName}. Inputs: {inputStatus}, Outputs: {outputStatus}, Unit: {unitStatus}", this);
                }
            }
            else if (activeRecipe != null)
            {
                 // Re-verify references on Start as well, just in case
                 if (activeRecipe.unitToSpawn == null && type != null && type.allowedRecipes != null)
                 {
                     var sourceRecipe = type.allowedRecipes.Find(r => r != null && r.recipeName == activeRecipe.recipeName);
                     if (sourceRecipe != null && sourceRecipe.unitToSpawn != null)
                     {
                         activeRecipe = sourceRecipe;
                     }
                 }

                 if (debugConnections)
                 {
                    string unitStatus = (activeRecipe.unitToSpawn != null) ? activeRecipe.unitToSpawn.unitName : "None";
                    Debug.Log($"[Start] {name} starting with active recipe: {activeRecipe.recipeName}. Unit: {unitStatus}", this);
                 }
            }

            if (AutomationManager.Instance != null)
            {
                AutomationManager.Instance.RegisterBuilding(this);
            }
            else
            {
                Debug.LogError($"[Start] {name} could not find AutomationManager instance!", this);
            }
        }

        private void OnEnable()
        {
            RefreshConveyorBeltObject();
        }

        public int slotIndex = -1;
        public OreVein assignedVein;

        public void ProcessAutomationTime(float elapsedMinutes)
        {
            if (type == null)
            {
                return;
            }

            // Ensure we have an active recipe if we can operate and need one
            if (activeRecipe == null && type.allowedRecipes != null && type.allowedRecipes.Count > 0)
            {
                var fallback = type.allowedRecipes.Find(r => r != null);
                if (fallback != null)
                {
                    activeRecipe = fallback;
                }
            }

            if (!type.canOperate)
            {
                return;
            }

            // Special case for Miner
            if (type.tags != null && type.tags.Contains("Miner"))
            {
                ProcessMiningTime(elapsedMinutes);
            }

            // 1. Output items to belt
            PushItemsToBelt(elapsedMinutes);

            // 2. Process Recipe
            if (activeRecipe != null && type.canOperate)
            {
                UpdateRecipeProgressTime(elapsedMinutes);
            }
        }

        private void ProcessMiningTime(float elapsedMinutes)
        {
            if (assignedVein == null || assignedVein.item == null || assignedVein.amount <= 0 || type == null)
            {
                return;
            }

            // Check if inventory is full before even calculating progress
            int stackLimit = type != null ? type.storageCapacity : 99;
            if (inventory.GetAmount(assignedVein.item) >= stackLimit)
            {
                return;
            }

            // extractionSpeed is items per hour.
            // extraction per minute = extractionSpeed / 60f.
            float extractionPerMinute = type.extractionSpeed / 60f;
            float potentialToExtract = extractionPerMinute * elapsedMinutes;
            
            // accumulate fractional extraction
            _miningProgress += potentialToExtract;
            int toExtract = Mathf.FloorToInt(_miningProgress);
            
            if (toExtract <= 0) return;

            int added = inventory.AddWithLimit(assignedVein.item, toExtract, stackLimit);
            
            if (added > 0)
            {
                assignedVein.amount -= added;
                _miningProgress -= added;
            }
        }

        private float _miningProgress;

        private float _timeSinceLastPush;
        private void PushItemsToBelt(float elapsedMinutes)
        {
            if (destination == null || _spawnedBelt == null) return;

            // belt.itemsPerHour defines how many items per hour.
            // interval in minutes = 60 / itemsPerHour.
            float pushIntervalMinutes = 60f / Mathf.Max(1, _spawnedBelt.itemsPerHour);
            
            _timeSinceLastPush += elapsedMinutes;

            if (_timeSinceLastPush < pushIntervalMinutes) return;

            // Check if belt can take an item
            if (!_spawnedBelt.CanTakeItem()) return;

            // Find an item in inventory that is an output
            Item itemToPush = null;
            
            bool isMiner = type != null && type.tags != null && type.tags.Contains("Miner");
            
            if (isMiner)
            {
                if (assignedVein != null && assignedVein.item != null && inventory.Has(assignedVein.item, 1))
                {
                    itemToPush = assignedVein.item;
                }
            }
            else if (activeRecipe != null && activeRecipe.outputs != null)
            {
                foreach (var output in activeRecipe.outputs)
                {
                    if (inventory.Has(output.item, 1))
                    {
                        itemToPush = output.item;
                        break;
                    }
                }
            }

            if (itemToPush != null)
            {
                if (_spawnedBelt.TryAddItem(itemToPush))
                {
                    inventory.Remove(itemToPush, 1);
                    _timeSinceLastPush = 0; // Reset
                }
            }
        }

        private void UpdateRecipeProgressTime(float elapsedMinutes)
        {
            if (activeRecipe == null) return;

            // If we are starting a new cycle, check if we have enough inputs
            if (currentCycleProgressMinutes <= 0)
            {
                if (HasRequiredInputs(activeRecipe))
                {
                    ConsumeInputs(activeRecipe);
                    currentCycleProgressMinutes = 0.001f; // Mark as started
                }
            }

            if (currentCycleProgressMinutes > 0)
            {
                currentCycleProgressMinutes += elapsedMinutes;

                // Check for completion
                if (currentCycleProgressMinutes >= activeRecipe.minutesNeeded)
                {
                    if (CanFitOutputs(activeRecipe))
                    {
                        ProduceOutputs(activeRecipe);
                        currentCycleProgressMinutes = 0; // Reset
                    }
                    else
                    {
                        // Stalled: hold at max progress
                        currentCycleProgressMinutes = activeRecipe.minutesNeeded;
                    }
                }
            }
            
            // Backwards compatibility for UI
            currentCycleProgress = Mathf.FloorToInt(currentCycleProgressMinutes);
        }

        private bool CanFitOutputs(Recipe recipe)
        {
            if (recipe == null) return false;
            if (recipe.outputs == null) return true;
            int stackLimit = type != null ? type.storageCapacity : 99;

            foreach (var output in recipe.outputs)
            {
                int current = inventory.GetAmount(output.item);
                if (current + output.amount > stackLimit)
                    return false;
            }
            return true;
        }

        private bool HasRequiredInputs(Recipe recipe)
        {
            if (recipe == null) return false;
            if (recipe.inputs == null || recipe.inputs.Count == 0) return true;

            foreach (var input in recipe.inputs)
            {
                if (!inventory.Has(input.item, input.amount))
                    return false;
            }
            return true;
        }

        private void ConsumeInputs(Recipe recipe)
        {
            if (recipe == null || recipe.inputs == null) return;
            foreach (var input in recipe.inputs)
            {
                inventory.Remove(input.item, input.amount);
            }
        }

        private void ProduceOutputs(Recipe recipe)
        {
            if (recipe == null)
            {
                Debug.LogError($"[Recipe] {name} ProduceOutputs called with NULL recipe!");
                return;
            }
            Debug.Log($"[Recipe-TRACE] {name} ProduceOutputs started for {recipe.recipeName}. UnitToSpawn: {(recipe.unitToSpawn != null ? recipe.unitToSpawn.unitName : "NULL")}");
            if (recipe.outputs != null)
            {
                int stackLimit = type != null ? type.storageCapacity : 99;
                foreach (var output in recipe.outputs)
                {
                    inventory.AddWithLimit(output.item, output.amount, stackLimit);
                }
            }

            if (recipe.unitToSpawn != null)
            {
                Debug.Log($"[Recipe-TRACE] {name} attempting to spawn unit {recipe.unitToSpawn.unitName}");
                if (recipe.unitToSpawn.prefab != null && parentCell != null)
                {
                    // Use local position relative to the planet (transform.parent)
                    Vector3 spawnPosLocal = transform.localPosition + transform.localRotation * Vector3.up * 0.2f; 
                    GameObject unitGo = Instantiate(recipe.unitToSpawn.prefab, transform.parent);
                    unitGo.transform.localPosition = spawnPosLocal;
                    unitGo.transform.localRotation = transform.localRotation;
                    
                    var unitInstance = unitGo.GetComponent<UnitInstance>();
                    if (unitInstance == null) unitInstance = unitGo.AddComponent<UnitInstance>();
                    
                    HexGrid grid = GetComponentInParent<HexGrid>();
                    unitInstance.Initialize(recipe.unitToSpawn, parentCell, grid);
                    
                    // Force log this so user sees it even without Debug flag
                    Debug.Log($"[Recipe] {name} SUCCESSFULLY spawned unit: {recipe.unitToSpawn.unitName} at {parentCell.coordinates}. Instance: {unitGo.name}", unitGo);
                }
                else
                {
                    // Mandatory error logs if unit production fails
                    if (recipe.unitToSpawn.prefab == null) 
                        Debug.LogError($"[Recipe] {name} FAILED to spawn unit: Prefab is NULL on UnitType '{recipe.unitToSpawn.name}'");
                    
                    if (parentCell == null) 
                        Debug.LogError($"[Recipe] {name} FAILED to spawn unit: parentCell is NULL! This building was not properly initialized during construction.");
                }
            }
            else
            {
                Debug.Log($"[Recipe-TRACE] {name} recipe {recipe.recipeName} has no unitToSpawn.");
                
                // Extra check: maybe it's in the allowedRecipes but not correctly assigned to activeRecipe?
                if (type != null && type.allowedRecipes != null)
                {
                    foreach (var r in type.allowedRecipes)
                    {
                        if (r.recipeName == recipe.recipeName && r.unitToSpawn != null)
                        {
                            Debug.LogWarning($"[Recipe-TRACE] {name}: Found another recipe with same name '{recipe.recipeName}' that HAS a unitToSpawn. This suggests a recipe data mismatch or cloning issue.");
                        }
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (AutomationManager.Instance != null)
                AutomationManager.Instance.UnregisterBuilding(this);

            if (destination != null)
                destination.RemoveSource(this);

            DestroySpawnedBelt();
        }

        private void RefreshConveyorBeltObject()
        {
            if (!spawnConveyorBelt)
            {
                if (debugConnections) Debug.Log($"[Belt] Not spawning: spawnConveyorBelt=false on {name}", this);
                DestroySpawnedBelt();
                return;
            }

            if (conveyorBeltPrefab == null)
            {
                if (debugConnections) Debug.LogWarning($"[Belt] Not spawning: conveyorBeltPrefab is NULL on {name}", this);
                DestroySpawnedBelt();
                return;
            }

            if (destination == null)
            {
                if (debugConnections) Debug.Log($"[Belt] Not spawning: {name} has no Destination.", this);
                DestroySpawnedBelt();
                return;
            }

            if (_spawnedBelt == null)
            {
                Transform parent = transform.parent != null ? transform.parent : null;
                _spawnedBelt = Instantiate(conveyorBeltPrefab, parent);
                _spawnedBelt.name = $"ConveyorBelt {name} -> {destination.name}";

                if (debugConnections)
                    Debug.Log($"[Belt] Spawned belt object: {_spawnedBelt.name}", _spawnedBelt);
            }

            _spawnedBelt.Bind(transform, destination.transform);
        }

        private void DestroySpawnedBelt()
        {
            if (_spawnedBelt == null) return;

            if (debugConnections)
                Debug.Log($"[Belt] Destroy belt object: {_spawnedBelt.name}", _spawnedBelt);

            Destroy(_spawnedBelt.gameObject);
            _spawnedBelt = null;
        }
    }
}