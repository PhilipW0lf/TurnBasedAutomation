using Automation.Classes;
using TMPro;
using UnityEngine;
using System.Text;
using UnityEngine.UI;

namespace Prefabs.Scripts
{
    [RequireComponent(typeof(LayoutElement))]
    public class InfoItemView : MonoBehaviour
    {
        [Header("UI Refs")]
        [SerializeField] private TMP_Text buildingNameText;
        [SerializeField] private TMP_Text recipeInfoText;
        [SerializeField] private TMP_Text inventoryText;

        [Header("Layout Settings")]
        [SerializeField] private float minHeight = 120f;
        [SerializeField] private float bottomPadding = 10f;

        private ConstructInstance _instance;

        public void Bind(ConstructInstance instance)
        {
            _instance = instance;
            Refresh();
        }

        public void Refresh()
        {
            if (_instance == null)
            {
                if (buildingNameText != null)
                    buildingNameText.text = "Waiting for Data...";
                return;
            }

            if (buildingNameText != null)
            {
                buildingNameText.text = _instance.type != null ? _instance.type.constructName : "Unknown Building";
            }
            else
            {
                Debug.LogError($"[InfoItemView] buildingNameText is NULL on {gameObject.name}!", this);
            }

            if (recipeInfoText != null)
            {
                StringBuilder sb = new StringBuilder();

                // Miner specific UI
                if (_instance.type != null && _instance.type.tags != null && _instance.type.tags.Contains("Miner"))
                {
                    if (_instance.assignedVein != null && _instance.assignedVein.item != null)
                    {
                        sb.AppendLine($"Extracting: {_instance.assignedVein.item.itemName}");
                        sb.AppendLine($"Extraction Rate: {_instance.type.extractionSpeed} / hour");
                        sb.AppendLine($"Vein Remaining: {_instance.assignedVein.amount}");
                    }
                    else
                    {
                        sb.AppendLine("No Ore Vein found below.");
                    }
                }
                else if (_instance.activeRecipe != null)
                {
                    sb.Append("Inputs: ");
                    if (_instance.activeRecipe.inputs != null && _instance.activeRecipe.inputs.Count > 0)
                    {
                        for (int i = 0; i < _instance.activeRecipe.inputs.Count; i++)
                        {
                            var stack = _instance.activeRecipe.inputs[i];
                            if (stack != null && stack.item != null)
                            {
                                sb.Append($"{stack.item.itemName} x{stack.amount}");
                            }
                            else
                            {
                                sb.Append("<Invalid Stack>");
                            }

                            if (i < _instance.activeRecipe.inputs.Count - 1) sb.Append(", ");
                        }
                    }
                    else
                    {
                        sb.Append("None");
                    }

                    sb.AppendLine();
                    sb.Append("Outputs: ");
                    if (_instance.activeRecipe.outputs != null && _instance.activeRecipe.outputs.Count > 0)
                    {
                        for (int i = 0; i < _instance.activeRecipe.outputs.Count; i++)
                        {
                            var stack = _instance.activeRecipe.outputs[i];
                            if (stack != null && stack.item != null)
                            {
                                sb.Append($"{stack.item.itemName} x{stack.amount}");
                            }
                            else
                            {
                                sb.Append("<Invalid Stack>");
                            }

                            if (i < _instance.activeRecipe.outputs.Count - 1) sb.Append(", ");
                        }
                    }
                    else
                    {
                        sb.Append("None");
                    }
                    
                    // Added cycle progress info
                    sb.AppendLine();
                    sb.Append($"Progress: {_instance.currentCycleProgressMinutes:0} / {_instance.activeRecipe.minutesNeeded}");
                }
                else
                {
                    sb.Append("No Active Recipe");
                }

                recipeInfoText.text = sb.ToString();
            }
            else
            {
                Debug.LogError($"[InfoItemView] recipeInfoText is NULL on {gameObject.name}!", this);
            }

            if (inventoryText != null)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Inventory:");
                if (_instance.inventory != null && _instance.inventory.items != null && _instance.inventory.items.Count > 0)
                {
                    foreach (var kvp in _instance.inventory.items)
                    {
                        if (kvp.Key != null)
                            sb.AppendLine($"- {kvp.Key.itemName}: {kvp.Value}");
                    }
                }
                else
                {
                    sb.AppendLine("Empty");
                }
                inventoryText.text = sb.ToString();
            }
            else
            {
                // The user is seeing this error. 
                Debug.LogError($"[InfoItemView] CRITICAL: 'inventoryText' is not assigned in the Inspector on the prefab '{gameObject.name}'! Please drag a TMP_Text component into the 'Inventory Text' slot of the InfoItemView script.", this);
            }

            if (TryGetComponent<LayoutElement>(out var le))
            {
                // To get accurate height from ContentSizeFitter, we DO need a rebuild if we want to read the height,
                // but we should avoid ForceRebuildLayoutImmediate if possible as it triggers parent ScrollRect updates.
                
                // By setting preferredHeight to -1, we tell the Layout system to use the preferred size (from ContentSizeFitter).
                le.preferredHeight = -1; 
                le.minHeight = minHeight;
                
                // We add a tiny delay or just let the natural layout pass handle it.
                // If we absolutely need a rebuild of JUST this item without affecting ScrollRect bounds immediately:
                // UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
            }
        }
        
        private void OnEnable()
        {
            TimeController.OnGameMinutesPassed += OnGameTimePassed;
        }

        private void OnDisable()
        {
            TimeController.OnGameMinutesPassed -= OnGameTimePassed;
        }

        private float _timeSinceLastRefresh;
        private void OnGameTimePassed(float minutes)
        {
            // Refresh UI once every some interval or just every call?
            // Usually we want to see the progress move.
            Refresh();
        }
    }
}
