using Automation.Classes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prefabs.Scripts
{
    [RequireComponent(typeof(LayoutElement))]
    public class BuildableItemView : MonoBehaviour
    {
        [Header("UI Refs")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button buildButton;

        [Header("Layout Settings")]
        [SerializeField] private float minHeight = 80f;

        private ConstructType _construct;

        public void Bind(ConstructType construct, System.Action<ConstructType> onBuildClicked, string customDescription = null)
        {
            _construct = construct;

            // Ensure LayoutElement is set
            if (TryGetComponent<LayoutElement>(out var le))
            {
                le.preferredHeight = minHeight;
             le.minHeight = minHeight;
            }

            if (nameText != null)
                nameText.text = construct != null ? construct.constructName : "<null>";

            if (descriptionText != null)
            {
                if (!string.IsNullOrEmpty(customDescription))
                    descriptionText.text = customDescription;
                else
                    descriptionText.text = construct != null ? $"Scale: {construct.scale:0.##}" : "";
            }

            if (iconImage != null)
                iconImage.enabled = false; // until you add an icon field

            if (buildButton == null)
                return;

            buildButton.onClick.RemoveAllListeners();

            if (onBuildClicked == null || construct == null)
            {
                buildButton.interactable = false;
                return;
            }

            buildButton.interactable = true;
            buildButton.onClick.AddListener(() => onBuildClicked.Invoke(_construct));
        }
    }
}