using System.Collections.Generic;
using UnityEngine;

namespace HexMap.UnityScripts
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HexHighlighter : MonoBehaviour
    {
        private Mesh _mesh;
        private List<Vector3> _vertices = new List<Vector3>();
        private List<int> _triangles = new List<int>();
        
        private HexCell _targetCell;
        private Vector3 _velocity; // Used for SmoothDamp
        private bool _isVanishing;
        
        public float smoothTime = 0.1f; // Adjust for "snappiness"
        public float borderThickness = 0.15f; // Horizontal thickness
        public float borderHeight = 0.2f; 
        public float vanishSpeed = 5f;

        public void SetTarget(HexCell cell)
        {
            _isVanishing = false;
            _targetCell = cell;
            gameObject.SetActive(true);
            GenerateLocalMesh(cell);
        }
        
        private void Update()
        {
            if (_isVanishing)
            {
                // Hover upward away from planet center and scale down
                transform.localPosition += transform.localPosition.normalized * (vanishSpeed * Time.deltaTime);
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.zero, vanishSpeed * Time.deltaTime);
                
                if (transform.localScale.x < 0.05f)
                {
                    gameObject.SetActive(false);
                    _isVanishing = false;
                }
                return;
            }

            if (_targetCell == null) return;

            // 1. SPHERICAL MOVEMENT
            // We use Slerp to follow the planet's curve, then adjust for target elevation
            Vector3 targetDirection = _targetCell.PositionWithElevation.normalized;
            float targetRadius = _targetCell.PositionWithElevation.magnitude;

            // Move the direction and radius separately for a smooth "climb" effect
            Vector3 currentDir = Vector3.Slerp(transform.localPosition.normalized, targetDirection, 1f - Mathf.Pow(0.001f, Time.deltaTime / smoothTime));
            float currentRadius = Mathf.SmoothDamp(transform.localPosition.magnitude, targetRadius, ref _velocity.x, smoothTime);

            transform.localPosition = currentDir * currentRadius;
            transform.localScale = Vector3.one; // Reset scale after vanish

            // 2. Rotate to face "Up" relative to planet center
            transform.LookAt(transform.parent.TransformPoint(transform.localPosition * 2f));
        }

        private void GenerateLocalMesh(HexCell cell)
        {
            if (_mesh == null) GetComponent<MeshFilter>().mesh = _mesh = new Mesh();
            _mesh.Clear(); _vertices.Clear(); _triangles.Clear();

            List<HexCell> neighbors = cell.GetNeighbors();
            // We need a local coordinate system for this hex
            Vector3 center = cell.PositionWithElevation;
            Quaternion toLocal = Quaternion.Inverse(Quaternion.LookRotation(center.normalized));

            for (int i = 0; i < neighbors.Count; i++)
            {
                HexCell n1 = neighbors[i];
                HexCell n2 = neighbors[(i + 1) % neighbors.Count];
                HexCell prev = neighbors[(i + neighbors.Count - 1) % neighbors.Count];

                // Get global corner positions
                Vector3 c1 = GetCornerGlobal(cell, prev, n1);
                Vector3 c2 = GetCornerGlobal(cell, n1, n2);

                // Convert to LOCAL space relative to cell center
                Vector3 localC1 = toLocal * (c1 - center);
                Vector3 localC2 = toLocal * (c2 - center);

                float floatOffset = +0.5f; // Tiny offset to prevent z-fighting
                
                Vector3 innerBase1 = localC1 * (1f - borderThickness); innerBase1.z = floatOffset;
                Vector3 innerBase2 = localC2 * (1f - borderThickness); innerBase2.z = floatOffset;
                Vector3 outerBase1 = localC1 * 1.02f; outerBase1.z = floatOffset;
                Vector3 outerBase2 = localC2 * 1.02f; outerBase2.z = floatOffset;

                // Calculate the 4 vertices for the "Top" (Raised level)
                Vector3 innerTop1 = innerBase1; innerTop1.z -= borderHeight;
                Vector3 innerTop2 = innerBase2; innerTop2.z -= borderHeight;
                Vector3 outerTop1 = outerBase1; outerTop1.z -= borderHeight;
                Vector3 outerTop2 = outerBase2; outerTop2.z -= borderHeight;

                // 1. TOP SURFACE (The part looking at the camera)
                AddQuad(innerTop1, innerTop2, outerTop1, outerTop2);
                
                // 2. INNER SIDE WALL
                AddQuad(innerBase1, innerBase2, innerTop1, innerTop2);
                
                // 3. OUTER SIDE WALL
                AddQuad(outerTop1, outerTop2, outerBase1, outerBase2);
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateNormals();
        }

        private void AddQuad(Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4)
        {
            int idx = _vertices.Count;
            _vertices.AddRange(new[] { v1, v2, v3, v4 });
            _triangles.AddRange(new[] { idx, idx + 2, idx + 1, idx + 1, idx + 2, idx + 3 });
        }
        
        private Vector3 GetCornerGlobal(HexCell cell, HexCell n1, HexCell n2)
        {
            Vector3 direction = (cell.position.normalized + n1.position.normalized + n2.position.normalized).normalized;
            return direction * (cell.position.magnitude + cell.elevation * Classes.HexMetrics.elevationStep);
        }
    }
}