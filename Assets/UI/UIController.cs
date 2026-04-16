using Automation.Classes;
using HexMap.UnityScripts;
using UI.Scripts;
using UnityEngine;
using UnityEngine.Serialization;

namespace UI
{
    public class UIController : MonoBehaviour
    { 
        [SerializeField] private TimeController timeController;
        [SerializeField] private HexGrid hexGrid;

        [Header("UI Elements")]
        [SerializeField] private GameObject roundEndedPanel;
        [SerializeField] private GameObject buildPanel;

        [Header("Controllers")]
        [SerializeField] private BuildPanelController buildPanelController;

        private void Awake()
        {
            roundEndedPanel.SetActive(false);

            // Ensure we reference the controller on the scene instance (not a prefab reference).
            if (buildPanelController == null && buildPanel != null)
                buildPanelController = buildPanel.GetComponentInChildren<BuildPanelController>(true);
        }

        private void OnEnable()
        {
            timeController.RoundEnded += OnRoundEnded;
            timeController.RoundStarted += OnRoundStarted;

            hexGrid.OpenBuildPanel += OnOpenBuildPanel;
        }

        private void OnDisable()
        {
            timeController.RoundEnded -= OnRoundEnded;
            timeController.RoundStarted -= OnRoundStarted;

            hexGrid.OpenBuildPanel -= OnOpenBuildPanel;
        }

        private void OnRoundEnded()
        {
            roundEndedPanel.SetActive(true);
        }

        private void OnRoundStarted()
        {
            roundEndedPanel.SetActive(false);
        }

        private void OnOpenBuildPanel(HexCell cell)
        {
            buildPanel.SetActive(true);

            // Re-resolve in case buildPanel was swapped or controller added later.
            if (buildPanelController == null && buildPanel != null)
                buildPanelController = buildPanel.GetComponentInChildren<BuildPanelController>(true);

            if (buildPanelController != null)
            {
                buildPanelController.SetSelectedCell(cell);
                Debug.Log($"UIController: SetSelectedCell called with {(cell == null ? "NULL" : cell.coordinates.ToString())}");
            }
            else
            {
                Debug.LogWarning("UIController: buildPanelController is not assigned and could not be found under buildPanel.");
            }
        }

        private void OnCloseBuildPanel()
        {
            buildPanel.SetActive(false);
        }

        public void CloseBuildPanel()
        {
            OnCloseBuildPanel();
        }
    }
}