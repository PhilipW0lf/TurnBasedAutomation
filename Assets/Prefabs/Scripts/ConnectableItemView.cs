using System;
using Automation.Classes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prefabs.Scripts
{
    [RequireComponent(typeof(LayoutElement))]
    public sealed class ConnectableItemView : MonoBehaviour
    {
        [Header("UI Refs")]
        [SerializeField] private TMP_Text sourceName;
        [SerializeField] private Image sourceImage;

        [Header("Destination UI")]
        [SerializeField] private TMP_Text destinationNameText;
        [SerializeField] private Image destinationImage;

        [Header("Actions")]
        [SerializeField] private Button connectButton;

        [Header("Layout Settings")]
        [SerializeField] private float minHeight = 80f;

        private ConstructInstance _instance;

        public void Bind(ConstructInstance instance, Action<ConstructInstance> onConnectClicked)
        {
            // Ensure LayoutElement is set
            if (TryGetComponent<LayoutElement>(out var le))
            {
                le.preferredHeight = minHeight;
                le.minHeight = minHeight;
            }

            if (_instance != null)
                _instance.DestinationChanged -= OnDestinationChanged;

            _instance = instance;

            if (_instance != null)
            {
                _instance.DestinationChanged += OnDestinationChanged;
                
                if (sourceName != null)
                {
                    sourceName.text = _instance.type != null ? _instance.type.constructName : "<null>";
                }
            }
            else
            {
                if (sourceName != null) sourceName.text = "<null>";
            }

            RefreshDestinationUI();

            if (connectButton != null)
            {
                connectButton.onClick.RemoveAllListeners();
                connectButton.interactable = _instance != null && onConnectClicked != null;
                
                if (connectButton.interactable)
                {
                    connectButton.onClick.AddListener(() => onConnectClicked.Invoke(_instance));
                }
            }
        }

        private void OnDestroy()
        {
            if (_instance != null)
                _instance.DestinationChanged -= OnDestinationChanged;
        }

        private void OnDestinationChanged(ConstructInstance _)
        {
            RefreshDestinationUI();
        }

        private void RefreshDestinationUI()
        {
            if (destinationNameText != null)
            {
                if (_instance == null || _instance.Destination == null || _instance.Destination.type == null)
                    destinationNameText.text = "Not connected";
                else
                    destinationNameText.text = _instance.Destination.type.constructName;
            }

            // You don't currently have icons in ConstructType, so keep this disabled for now.
            if (destinationImage != null)
                destinationImage.enabled = false;
        }
    }
}