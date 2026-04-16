using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSessionManager : MonoBehaviour
{
    public static GameSessionManager Instance { get; private set; }

    public string selectedSeed;
    public HexMap.Classes.GridType selectedGridType;
    public HexMap.Classes.PlanetGenerationPreset selectedPreset;

    // A static method that UI buttons can call without needing a direct reference to the specific instance in the scene
    public void UI_LoadSelectedLevel()
    {
        Debug.Log("[GameSessionManager] UI_LoadSelectedLevel button pressed.");
        if (Instance != null)
        {
            Instance.LoadSelectedLevel();
        }
        else
        {
            Debug.LogError("[GameSessionManager] CRITICAL: No instance found when button was pressed!");
            // Try to find any instance as a fallback
            var found = FindFirstObjectByType<GameSessionManager>();
            if (found != null)
            {
                Instance = found;
                found.LoadSelectedLevel();
            }
        }
    }

    public void LoadSelectedLevel()
    {
        Debug.Log($"[GameSessionManager] LoadSelectedLevel called. Seed: {selectedSeed}, Grid: {(selectedGridType != null ? selectedGridType.worldTypeId : "NULL")}");

        if (string.IsNullOrEmpty(selectedSeed))
        {
            Debug.LogError("[GameSessionManager] Cannot load level: No seed selected!");
            return;
        }

        string scenePath = "Scenes/GameScene";
        Debug.Log($"[GameSessionManager] Attempting to load scene: {scenePath}");
        
        try 
        {
            SceneManager.LoadScene(scenePath);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[GameSessionManager] CRITICAL ERROR during LoadScene: {e.Message}");
        }
    }

    private void Awake()
    {
        Debug.Log($"[GameSessionManager] Awake called on object: {gameObject.name} (Instance ID: {GetInstanceID()})");
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("[GameSessionManager] Instance assigned as Master.");
        }
        else
        {
            Debug.Log($"[GameSessionManager] Another instance exists. Destroying this one: {gameObject.name}");
            Destroy(gameObject);
        }
    }
}
