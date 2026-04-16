using System.Collections.Generic;
using UnityEngine;

namespace HexMap.UnityScripts
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RiverBandMesh : MonoBehaviour
    {
        [Header("Shape")]
        [SerializeField] private float width = 0.35f;
        [SerializeField] private float surfaceOffset = 0.01f;

        [Header("Color (used only if your material reads vertex colors)")]
        [SerializeField] private Color vertexColor = new Color(0.05f, 0.35f, 0.95f, 1f);

        public void SetVertexColor(Color c)
        {
            vertexColor = c;
        }
        
        private Mesh _mesh;
        private readonly List<Vector3> _verts = new();
        private readonly List<int> _tris = new();
        private readonly List<Color> _colors = new();

        private void Awake()
        {
            var mf = GetComponent<MeshFilter>();
            _mesh = new Mesh { name = "River Bands" };
            _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mf.sharedMesh = _mesh;
        }

        public void Clear()
        {
            if (_mesh == null) return;
            _mesh.Clear();
        }

        public void Build(IReadOnlyList<List<Vector3>> polylines)
        {
            if (_mesh == null) return;

            _mesh.Clear();
            _verts.Clear();
            _tris.Clear();
            _colors.Clear();

            if (polylines == null || polylines.Count == 0)
            {
                Apply();
                return;
            }

            for (int r = 0; r < polylines.Count; r++)
            {
                var pts = polylines[r];
                if (pts == null || pts.Count < 2) continue;

                AddRibbon(pts);
            }

            Apply();
        }

        private void AddRibbon(List<Vector3> pts)
        {
            int baseVert = _verts.Count;
            int ptsCount = pts.Count;

            for (int i = 0; i < ptsCount; i++)
            {
                Vector3 p = pts[i];
                Vector3 n = p.sqrMagnitude > 0.0001f ? p.normalized : Vector3.up;

                Vector3 t;
                if (i == 0) t = pts[1] - pts[0];
                else if (i == ptsCount - 1) t = pts[i] - pts[i - 1];
                else t = pts[i + 1] - pts[i - 1];

                t = Vector3.ProjectOnPlane(t, n);
                if (t.sqrMagnitude < 0.000001f) t = Vector3.ProjectOnPlane(Vector3.forward, n);
                t.Normalize();

                Vector3 side = Vector3.Cross(n, t).normalized;
                Vector3 offset = side * (width * 0.5f);
                Vector3 lift = n * surfaceOffset;
                
                _verts.Add(p + lift + offset);
                _verts.Add(p + lift - offset);

                _colors.Add(vertexColor);
                _colors.Add(vertexColor);
            }

            for (int i = 0; i < ptsCount - 1; i++)
            {
                int i0 = baseVert + i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;

                // Counter-clockwise winding (standard)
                _tris.Add(i0);
                _tris.Add(i2);
                _tris.Add(i1);

                _tris.Add(i1);
                _tris.Add(i2);
                _tris.Add(i3);

                // Clockwise winding (reversed winding)
                _tris.Add(i0);
                _tris.Add(i1);
                _tris.Add(i2);

                _tris.Add(i1);
                _tris.Add(i3);
                _tris.Add(i2);
            }
        }

        private void Apply()
        {
            _mesh.SetVertices(_verts);
            _mesh.SetTriangles(_tris, 0);
            _mesh.SetColors(_colors);

            _mesh.RecalculateNormals();
            _mesh.RecalculateTangents();
            _mesh.RecalculateBounds();
        }
    }
}