using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class MobileInputDebugger : MonoBehaviour
{
    void Start()
    {
        Debug.Log("[MobileDebug] Initializing UI Monitor...");
        
        // Find all buttons in the scene and add a global listener
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsSortMode.None);
        foreach (var btn in allButtons)
        {
            btn.onClick.AddListener(() => {
                Debug.Log($"[MobileDebug] BUTTON CLICKED: {btn.name} on object {btn.gameObject.name}", btn.gameObject);
            });
        }

        // Check EventSystem
        if (EventSystem.current == null)
        {
            Debug.LogError("[MobileDebug] NO EVENTSYSTEM FOUND IN SCENE!");
        }
        else
        {
            var module = EventSystem.current.GetComponent<BaseInputModule>();
            Debug.Log($"[MobileDebug] EventSystem found. Module: {(module != null ? module.GetType().Name : "NONE")}");
        }
    }
}
