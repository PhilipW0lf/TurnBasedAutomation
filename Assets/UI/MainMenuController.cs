using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Menu Panels")]
        public GameObject menuPanel;
        
        public void OnPlayClicked()
        {
            SceneManager.LoadScene("Scenes/LevelSelect");
            // In the future: SceneManager.LoadScene("HexScene");
        }

        public void OnSettingsClicked()
        {
            Debug.Log("Settings Opened");
        }

        public void OnCreditsClicked()
        {
            Debug.Log("Credits: Created by Me!");
        }

        public void QuitGame()
        {
            Debug.Log("Quitting Game...");
            Application.Quit();
        }
    }
}