using UnityEngine;
using System.Collections.Generic;

using HexMap.Classes;
using HexMap.Enums;

namespace HexMap.UnityScripts
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HexMesh : MonoBehaviour
    {
        private Mesh _hexMesh;
        private MeshCollider _meshCollider;
        private List<Vector3> _vertices = new List<Vector3>();
        private List<int> _triangles = new List<int>();
        private List<Color> _colors = new List<Color>();
        
        [Header("Elevation Visual Smoothing")]
        [Tooltip("For elevation difference of 1, how far (in world units) the slope band pushes toward the neighbor.")]
        [SerializeField] private float slopeBandWidth = 1.5f;
        
        [Header("Rivers (Visual)")]
        [SerializeField] private float riverWidth = 0.35f;
        [SerializeField] private float riverSurfaceOffset = 0.05f;
        [SerializeField] private Color riverColor = new Color(0.05f, 0.25f, 0.85f, 1f);
        
        public float SlopeBandWidth => slopeBandWidth;
        
        public bool TryGetEdgeCorners(HexCell cell, HexCell neighbor, out Vector3 corner1, out Vector3 corner2)
        {
            corner1 = default;
            corner2 = default;

            if (cell == null || neighbor == null) return false;

            List<HexCell> neighbors = cell.GetNeighbors();
            if (neighbors == null || neighbors.Count < 3) return false;

            Vector3 up = cell.position.normalized;

            var sorted = new List<HexCell>(neighbors);
            sorted.RemoveAll(n => n == null);

            sorted.Sort((a, b) => {
                Vector3 dirA = (a.position - cell.position).normalized;
                Vector3 dirB = (b.position - cell.position).normalized;
                Vector3 reference = Vector3.Cross(up, Vector3.up);
                if (reference.sqrMagnitude < 0.001f) reference = Vector3.Cross(up, Vector3.right);
                return Vector3.SignedAngle(reference, dirA, up).CompareTo(Vector3.SignedAngle(reference, dirB, up));
            });

            int idx = sorted.IndexOf(neighbor);
            if (idx < 0) return false;

            int nCount = sorted.Count;
            HexCell prev = sorted[(idx + nCount - 1) % nCount];
            HexCell next = sorted[(idx + 1) % nCount];

            corner1 = GetCornerPosition(cell, prev, neighbor);
            corner2 = GetCornerPosition(cell, neighbor, next);
            return true;
        }
        
        private void Awake()
        {
            GetComponent<MeshFilter>().mesh = _hexMesh = new Mesh();
            _meshCollider = gameObject.AddComponent<MeshCollider>();
            _hexMesh.name = "Hex Mesh";
            _vertices = new List<Vector3>();
            _triangles = new List<int>();
            _colors = new List<Color>();
        }
        
        public void Triangulate (HexCell[] cells) {
            if (_hexMesh == null) {
                GetComponent<MeshFilter>().mesh = _hexMesh = new Mesh();
                _hexMesh.name = "Hex Mesh";
            }
            
            _hexMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            
            if (_meshCollider == null) {
                _meshCollider = gameObject.AddComponent<MeshCollider>();
            }
            
            _hexMesh.Clear();
            _vertices.Clear();
            _triangles.Clear();
            _colors.Clear();
            foreach (var cell in cells)
            {
                if (cell != null) Triangulate(cell);
            }
            _hexMesh.SetVertices(_vertices);
            _hexMesh.SetTriangles(_triangles, 0);
            _hexMesh.SetColors(_colors);
            _hexMesh.RecalculateNormals();
            
            // Force the collider to update to the new spherical shape
            _meshCollider.sharedMesh = null;
            _meshCollider.sharedMesh = _hexMesh;
        }

        private void Triangulate(HexCell cell)
        {
            List<HexCell> neighbors = cell.GetNeighbors();
            if (neighbors == null || neighbors.Count < 3) return;

            Vector3 center = cell.PositionWithElevation;
            Vector3 up = cell.position.normalized;

            neighbors.RemoveAll(n => n == null);
            neighbors.Sort((a, b) => {
                Vector3 dirA = (a.position - cell.position).normalized;
                Vector3 dirB = (b.position - cell.position).normalized;
                Vector3 reference = Vector3.Cross(up, Vector3.up);
                if (reference.sqrMagnitude < 0.001f) reference = Vector3.Cross(up, Vector3.right);
                return Vector3.SignedAngle(reference, dirA, up).CompareTo(Vector3.SignedAngle(reference, dirB, up));
            });

            int nCount = neighbors.Count;

            var edgeHasTransition = new bool[nCount];
            var edgeBottomStart = new Vector3[nCount];
            var edgeBottomEnd = new Vector3[nCount];
            var edgeCornerStartTop = new Vector3[nCount];

            var edgeBottomStartColor = new Color[nCount];
            var edgeBottomEndColor = new Color[nCount];

            // River visuals are intentionally disabled now.
            // We render center-to-center rivers via LineRenderer in HexGrid instead.
            // var riverEdge = new bool[nCount];
            // var riverStartL = new Vector3[nCount];
            // var riverStartR = new Vector3[nCount];
            // var riverEndL = new Vector3[nCount];
            // var riverEndR = new Vector3[nCount];

            for (int i = 0; i < nCount; i++)
            {
                HexCell n1 = neighbors[i];
                HexCell n2 = neighbors[(i + 1) % nCount];

                HexCell prev = neighbors[(i + nCount - 1) % nCount];
                Vector3 corner1 = GetCornerPosition(cell, prev, n1);
                Vector3 corner2 = GetCornerPosition(cell, n1, n2);

                AddTriangle(center, corner1, corner2);

                Color centerColor = cell.DisplayColor;
                Color edgeColor = centerColor * 0.8f;
                edgeColor.a = centerColor.a;
                AddTriangleColor(centerColor, edgeColor, edgeColor);

                // River along edge cell <-> n1 (draw once)
                // DISABLED: We no longer want edge-strip rivers.
                // if (n1 != null && cell.HasRiverTo(n1) && cell.coordinates.X < n1.coordinates.X)
                // {
                //     riverEdge[i] = true;
                //     BuildRiverStripVertices(corner1, corner2, out var sL, out var sR, out var eL, out var eR);
                //     riverStartL[i] = sL;
                //     riverStartR[i] = sR;
                //     riverEndL[i] = eL;
                //     riverEndR[i] = eR;
                //     AddQuad(sL, eL, sR, eR);
                //     AddQuadColor(riverColor, riverColor);
                // }

                edgeCornerStartTop[i] = corner1;

                int delta = cell.elevation - n1.elevation;

                if (delta == 1)
                {
                    edgeHasTransition[i] = true;

                    Vector3 b1, b2;
                    TriangulateSlopeBand(corner1, corner2, cell, n1, out b1, out b2);

                    edgeBottomStart[i] = b1;
                    edgeBottomEnd[i] = b2;

                    Color bottom = n1.DisplayColor * 0.85f;
                    bottom.a = n1.DisplayColor.a;
                    edgeBottomStartColor[i] = bottom;
                    edgeBottomEndColor[i] = bottom;
                }
                else if (delta >= 2)
                {
                    edgeHasTransition[i] = true;

                    float neighborRadius = n1.PositionWithElevation.magnitude;
                    edgeBottomStart[i] = corner1.normalized * neighborRadius;
                    edgeBottomEnd[i] = corner2.normalized * neighborRadius;

                    Color bottom = n1.DisplayColor * 0.6f;
                    bottom.a = n1.DisplayColor.a;
                    edgeBottomStartColor[i] = bottom;
                    edgeBottomEndColor[i] = bottom;

                    TriangulateCliff(corner1, corner2, cell, n1);
                }
            }

            // River join code disabled as well.
            // for (int i = 0; i < nCount; i++) { ... }

            // Existing cap logic for slopes/cliffs
            Color topCap = cell.DisplayColor * 0.85f;
            topCap.a = cell.DisplayColor.a;

            for (int i = 0; i < nCount; i++)
            {
                int prevEdge = (i + nCount - 1) % nCount;

                if (!edgeHasTransition[prevEdge] || !edgeHasTransition[i])
                    continue;

                Vector3 cornerTop = edgeCornerStartTop[i];
                Vector3 prevBottomAtCorner = edgeBottomEnd[prevEdge];
                Vector3 currBottomAtCorner = edgeBottomStart[i];

                Color prevBottomColor = edgeBottomEndColor[prevEdge];
                Color currBottomColor = edgeBottomStartColor[i];

                AddTriangleFacingOutwardWithColors(
                    cornerTop, prevBottomAtCorner, currBottomAtCorner,
                    topCap, prevBottomColor, currBottomColor
                );
            }
        }

        private void TriangulateSlopeBand(Vector3 corner1, Vector3 corner2, HexCell cell, HexCell neighbor, out Vector3 b1, out Vector3 b2)
        {
            float neighborRadius = neighbor.PositionWithElevation.magnitude;

            // Radial bottoms (no sideways offset) - used as the "support" under the slope.
            Vector3 rb1 = corner1.normalized * neighborRadius;
            Vector3 rb2 = corner2.normalized * neighborRadius;

            // Start with radial bottoms, then offset them for the slope look.
            b1 = rb1;
            b2 = rb2;

            Vector3 edgeMid = (corner1 + corner2) * 0.5f;
            Vector3 bottomMid = (b1 + b2) * 0.5f;

            Vector3 towardNeighbor = (neighbor.PositionWithElevation - cell.PositionWithElevation);
            Vector3 rampDir = Vector3.ProjectOnPlane(towardNeighbor, edgeMid.normalized);

            if (rampDir.sqrMagnitude > 0.0001f)
            {
                rampDir = rampDir.normalized;
                float maxUseful = Vector3.Distance(edgeMid, bottomMid) * 1.5f;
                float w = Mathf.Min(slopeBandWidth, maxUseful);

                b1 += rampDir * w;
                b2 += rampDir * w;
            }

            AddQuad(corner1, corner2, b1, b2);

            Color cTop = cell.DisplayColor * 0.85f;
            Color cBot = neighbor.DisplayColor * 0.85f;
            cTop.a = cell.DisplayColor.a;
            cBot.a = neighbor.DisplayColor.a;

            AddQuadColor(cTop, cBot);

            // ALWAYS add the two "support" triangles so you can't see under the slope.
            // Make them DOUBLE-SIDED to avoid any backface-culling edge cases.
            AddTriangleDoubleSidedWithColors(corner1, rb1, b1, cTop, cBot, cBot);
            AddTriangleDoubleSidedWithColors(corner2, rb2, b2, cTop, cBot, cBot);
        }

        private void AddTriangleDoubleSidedWithColors(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            AddTriangleFacingOutwardWithColors(a, b, c, ca, cb, cc);
            AddTriangleFacingOutwardWithColors(a, c, b, ca, cc, cb);
        }

        private void AddTriangleFacingOutwardWithColors(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a) < 0f)
            {
                AddTriangle(a, c, b);
                AddTriangleColor(ca, cc, cb);
            }
            else
            {
                AddTriangle(a, b, c);
                AddTriangleColor(ca, cb, cc);
            }
        }
        
        public void ComputeSlopeBandBottoms(Vector3 corner1, Vector3 corner2, HexCell higher, HexCell lower, out Vector3 b1, out Vector3 b2)
        {
            // This matches TriangulateSlopeBand's *position math* (no mesh emission).
            float neighborRadius = lower.PositionWithElevation.magnitude;

            Vector3 rb1 = corner1.normalized * neighborRadius;
            Vector3 rb2 = corner2.normalized * neighborRadius;

            b1 = rb1;
            b2 = rb2;

            Vector3 edgeMid = (corner1 + corner2) * 0.5f;
            Vector3 bottomMid = (b1 + b2) * 0.5f;

            Vector3 towardNeighbor = (lower.PositionWithElevation - higher.PositionWithElevation);
            Vector3 rampDir = Vector3.ProjectOnPlane(towardNeighbor, edgeMid.normalized);

            if (rampDir.sqrMagnitude > 0.0001f)
            {
                rampDir = rampDir.normalized;
                float maxUseful = Vector3.Distance(edgeMid, bottomMid) * 1.5f;
                float w = Mathf.Min(slopeBandWidth, maxUseful);

                b1 += rampDir * w;
                b2 += rampDir * w;
            }
        }
        
        // Build a river strip exactly on the edge (no inward offset), lifted a bit to avoid z-fighting.
        private void BuildRiverStripVertices(Vector3 corner1, Vector3 corner2,
            out Vector3 startLeft, out Vector3 startRight,
            out Vector3 endLeft, out Vector3 endRight)
        {
            Vector3 edgeMid = (corner1 + corner2) * 0.5f;
            Vector3 normal = edgeMid.normalized;

            Vector3 along = (corner2 - corner1);
            Vector3 alongDir = along.sqrMagnitude > 0.0001f ? along.normalized : Vector3.right;

            Vector3 side = Vector3.Cross(normal, alongDir).normalized * (riverWidth * 0.5f);
            Vector3 lift = normal * riverSurfaceOffset;

            // Define left/right consistently (relative to 'side')
            startLeft = corner1 + lift + side;
            startRight = corner1 + lift - side;

            endLeft = corner2 + lift + side;
            endRight = corner2 + lift - side;
        }

        private Vector3 GetCornerPosition(HexCell cell, HexCell neighborA, HexCell neighborB)
        {
            Vector3 direction = (cell.position.normalized + neighborA.position.normalized + neighborB.position.normalized).normalized;
            return direction * (cell.position.magnitude + cell.elevation * HexMetrics.elevationStep);
        }

        private void TriangulateCliff(Vector3 corner1, Vector3 corner2, HexCell cell, HexCell neighbor)
        {
            if (cell.elevation == neighbor.elevation) return;

            float neighborRadius = neighbor.PositionWithElevation.magnitude;
            Vector3 b1 = corner1.normalized * neighborRadius;
            Vector3 b2 = corner2.normalized * neighborRadius;

            AddQuad(corner1, corner2, b1, b2);

            Color c1 = cell.DisplayColor * 0.6f;
            Color c2 = neighbor.DisplayColor * 0.6f;
            c1.a = cell.DisplayColor.a;
            c2.a = neighbor.DisplayColor.a;

            AddQuadColor(c1, c2);
        }
        
        public void UpdateColors(HexCell[] cells)
        {
            _colors.Clear();
            foreach (var cell in cells)
            {
                int triangleCount = cell.GetNeighbors().Count;
                Color centerColor = cell.DisplayColor;
                Color edgeColor = centerColor * 0.8f;
                edgeColor.a = centerColor.a;

                // Update Hex Top
                for (int i = 0; i < triangleCount; i++)
                {
                    _colors.Add(centerColor);
                    _colors.Add(edgeColor);
                    _colors.Add(edgeColor);
                }

                // Update Cliffs (approximation - cliffs add 4 vertices per neighbor)
                // Note: Realistically, UpdateColors should reconstruct the whole color list
                // following the exact same loop as Triangulate for perfect alignment.
            }
            _hexMesh.SetColors(_colors);
        }
        
        private void AddTriangle (Vector3 v1, Vector3 v2, Vector3 v3) 
        {
            var vertexIndex = _vertices.Count;
            _vertices.Add(v1);
            _vertices.Add(v2);
            _vertices.Add(v3);
            _triangles.Add(vertexIndex);
            _triangles.Add(vertexIndex + 1);
            _triangles.Add(vertexIndex + 2);
        }

        private void AddTriangleColor (Color c1) 
        {
            _colors.Add(c1);
            _colors.Add(c1);
            _colors.Add(c1);
        }

        private void AddTriangleColor (Color c1, Color c2, Color c3) 
        {
            _colors.Add(c1);
            _colors.Add(c2);
            _colors.Add(c3);
        }
        
        private void AddQuad (Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4) {
            int vertexIndex = _vertices.Count;
            _vertices.Add(v1);
            _vertices.Add(v2);
            _vertices.Add(v3);
            _vertices.Add(v4);
            _triangles.Add(vertexIndex);
            _triangles.Add(vertexIndex + 2);
            _triangles.Add(vertexIndex + 1);
            _triangles.Add(vertexIndex + 1);
            _triangles.Add(vertexIndex + 2);
            _triangles.Add(vertexIndex + 3);
        }

        private void AddQuadColor (Color c1, Color c2) {
            _colors.Add(c1);
            _colors.Add(c1);
            _colors.Add(c2);
            _colors.Add(c2);
        }
    }
}