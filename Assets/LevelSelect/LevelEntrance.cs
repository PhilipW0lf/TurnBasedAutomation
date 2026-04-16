using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelSelect
{
    public class LevelEntrance : MonoBehaviour
    {
        public string levelSeed;
        public HexMap.Classes.GridType gridType;
        public HexMap.Classes.PlanetGenerationPreset generationPreset;
        public GameObject confirmMenu; // UI Panel to show

        private bool _playerInRange;

        private void OnTriggerEnter(Collider other)
        {
            Debug.Log($"[LevelEntrance] Object entered trigger: {other.name} (Tag: {other.tag})");
            if (other.CompareTag("Player"))
            {
                _playerInRange = true;
                ShowConfirmMenu();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _playerInRange = false;
                HideConfirmMenu();
            }
        }

        private void ShowConfirmMenu()
        {
            if (confirmMenu != null)
            {
                confirmMenu.SetActive(true);
                // We need a way to tell the UI which seed we are proposing.
                // For simplicity, we can set it on the manager immediately or via a UI controller.
                if (GameSessionManager.Instance != null)
                {
                    GameSessionManager.Instance.selectedSeed = levelSeed;
                    GameSessionManager.Instance.selectedGridType = gridType;
                    GameSessionManager.Instance.selectedPreset = generationPreset;
                }
            }
        }

        private void HideConfirmMenu()
        {
            if (confirmMenu != null)
            {
                confirmMenu.SetActive(false);
            }
        }
    }
}
