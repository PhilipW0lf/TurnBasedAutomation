using UnityEngine;

namespace Prefabs.Scripts
{
    public sealed class HoverMenuContainerView : MonoBehaviour
    {
        [SerializeField] private RectTransform contentRoot;

        public RectTransform ContentRoot => contentRoot != null ? contentRoot : (RectTransform)transform;
    }
}