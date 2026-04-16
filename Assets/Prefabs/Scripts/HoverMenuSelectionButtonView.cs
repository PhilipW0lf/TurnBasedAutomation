using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Prefabs.Scripts
{
    public sealed class HoverMenuSelectionButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;

        public void Bind(Sprite image, Action onClicked)
        {
            if (button == null)
                return;

            if (image != null)
            {
                button.image.sprite = image;
            }
            
            button.onClick.RemoveAllListeners();

            if (onClicked == null)
            {
                button.interactable = false;
                return;
            }

            button.interactable = true;
            button.onClick.AddListener(() => onClicked.Invoke());
        }
    }
}