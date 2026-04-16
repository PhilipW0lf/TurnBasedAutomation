using HexMap.UnityScripts;
using UnityEngine;

namespace UI
{
    [RequireComponent(typeof(HexGrid))]
    public class PlanetPoleMarkers : MonoBehaviour
    {
        [Header("Visibility")]
        [Tooltip("Markers become visible when the camera is at least this far from the planet center.")]
        public float showWhenCameraDistanceAtLeast = 120f;

        [Tooltip("If no camera is assigned, Camera.main will be used.")]
        public Camera targetCamera;

        [Header("Marker Look")]
        public float markerDistanceFromCenter = 80f;
        public float markerScale = 3f;

        [Tooltip("Optional: draw a pole axis line between north and south.")]
        public bool drawAxisLine = true;
        public float axisLineWidth = 0.5f;

        [Header("Colors")]
        public Color northColor = Color.cyan;
        public Color southColor = Color.magenta;

        private HexGrid _grid;

        private Transform _northMarker;
        private Transform _southMarker;
        private LineRenderer _axisLine;

        private void Awake()
        {
            _grid = GetComponent<HexGrid>();

            if (targetCamera == null)
                targetCamera = Camera.main;

            _northMarker = CreateMarker("NorthPoleMarker", northColor).transform;
            _southMarker = CreateMarker("SouthPoleMarker", southColor).transform;

            if (drawAxisLine)
            {
                var go = new GameObject("PoleAxisLine");
                go.transform.SetParent(transform, false);

                _axisLine = go.AddComponent<LineRenderer>();
                _axisLine.positionCount = 2;
                _axisLine.startWidth = axisLineWidth;
                _axisLine.endWidth = axisLineWidth;

                // Simple built-in unlit-ish material
                _axisLine.material = new Material(Shader.Find("Sprites/Default"));
                _axisLine.startColor = Color.white;
                _axisLine.endColor = Color.white;
                _axisLine.useWorldSpace = true;
            }
        }

        private GameObject CreateMarker(string name, Color color)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = name;
            marker.transform.SetParent(transform, false);
            marker.transform.localScale = Vector3.one * markerScale;

            // Remove collider (marker is visual only)
            var col = marker.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var renderer = marker.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            renderer.material.color = color;

            return marker;
        }

        private void LateUpdate()
        {
            if (targetCamera == null || _grid == null) return;

            // Convert the configured axis to WORLD
            Vector3 axisLocal = _grid.localNorthPole.sqrMagnitude > 0.0001f ? _grid.localNorthPole.normalized : Vector3.up;
            Vector3 axisWorld = transform.TransformDirection(axisLocal).normalized;

            Vector3 center = transform.position;
            Vector3 northPos = center + axisWorld * markerDistanceFromCenter;
            Vector3 southPos = center - axisWorld * markerDistanceFromCenter;

            _northMarker.position = northPos;
            _southMarker.position = southPos;

            if (_axisLine != null)
            {
                _axisLine.SetPosition(0, northPos);
                _axisLine.SetPosition(1, southPos);
            }

            float camDist = Vector3.Distance(targetCamera.transform.position, center);
            bool shouldShow = camDist >= showWhenCameraDistanceAtLeast;

            if (_northMarker.gameObject.activeSelf != shouldShow)
            {
                _northMarker.gameObject.SetActive(shouldShow);
                _southMarker.gameObject.SetActive(shouldShow);
                if (_axisLine != null) _axisLine.gameObject.SetActive(shouldShow);
            }
        }
    }
}