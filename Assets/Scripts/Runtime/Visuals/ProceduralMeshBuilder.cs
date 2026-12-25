using System.Collections.Generic;
using UnityEngine;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Flat-shaded vertex-colored Low-Poly mesh builder tuned for stylized ancient Vietnamese architecture:
    /// curved tiled roofs (mái đao cong), thatch huts, bamboo culms, banyan canopies, conical hats (nón lá).
    /// </summary>
    public sealed class ProceduralMeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>(512);
        private readonly List<Vector3> _norms = new List<Vector3>(512);
        private readonly List<Color> _cols = new List<Color>(512);
        private readonly List<int> _tris = new List<int>(768);

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-8f) return;
            normal.Normalize();

            int idx = _verts.Count;
            _verts.Add(a);
            _verts.Add(b);
            _verts.Add(c);
            _norms.Add(normal);
            _norms.Add(normal);
            _norms.Add(normal);
            _cols.Add(color);
            _cols.Add(color);
            _cols.Add(color);
            _tris.Add(idx);
            _tris.Add(idx + 1);
            _tris.Add(idx + 2);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            AddTriangle(a, b, c, color);
            AddTriangle(a, c, d, color);
        }

        public void AddBox(Vector3 center, Vector3 size, Color color, float rotYDeg = 0f, float rotXDeg = 0f)
        {
            Quaternion rot = Quaternion.Euler(rotXDeg, rotYDeg, 0f);
            Vector3 h = size * 0.5f;

            Vector3 p000 = center + rot * new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + rot * new Vector3(h.x, -h.y, -h.z);
            Vector3 p110 = center + rot * new Vector3(h.x, h.y, -h.z);
            Vector3 p010 = center + rot * new Vector3(-h.x, h.y, -h.z);

            Vector3 p001 = center + rot * new Vector3(-h.x, -h.y, h.z);
            Vector3 p101 = center + rot * new Vector3(h.x, -h.y, h.z);
            Vector3 p111 = center + rot * new Vector3(h.x, h.y, h.z);
            Vector3 p011 = center + rot * new Vector3(-h.x, h.y, h.z);

            // Top & Bottom
            AddQuad(p010, p011, p111, p110, color * 1.04f);
            AddQuad(p000, p100, p101, p001, color * 0.85f);
            // Front & Back
            AddQuad(p000, p010, p110, p100, color);
            AddQuad(p101, p111, p011, p001, color * 0.96f);
            // Left & Right
            AddQuad(p001, p011, p010, p000, color * 0.93f);
            AddQuad(p100, p110, p111, p101, color * 0.93f);
        }

        public void AddCylinder(Vector3 bottomCenter, float bottomRadius, float topRadius, float height, int sides, Color color, float leanX = 0f, float leanZ = 0f)
        {
            Vector3 topCenter = bottomCenter + new Vector3(leanX, height, leanZ);
            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                Vector3 b0 = bottomCenter + new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = bottomCenter + new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = topCenter + new Vector3(Mathf.Cos(a0) * topRadius, 0f, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = topCenter + new Vector3(Mathf.Cos(a1) * topRadius, 0f, Mathf.Sin(a1) * topRadius);

                AddQuad(b0, t0, t1, b1, color);
                if (topRadius > 0.005f)
                    AddTriangle(topCenter, t1, t0, color * 1.05f);
            }
        }

        public void AddCone(Vector3 baseCenter, float radius, float height, int sides, Color color)
        {
            Vector3 tip = baseCenter + new Vector3(0f, height, 0f);
            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 p0 = baseCenter + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = baseCenter + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                AddTriangle(p0, tip, p1, color);
                AddTriangle(baseCenter, p0, p1, color * 0.8f);
            }
        }

        /// <summary>
        /// Traditional Vietnamese hip-and-gable roof with gentle curved eaves (mái đao cong)!
        /// </summary>
        public void AddCurvedVietnameseRoof(Vector3 baseCenter, float widthX, float depthZ, float ridgeHeight, float eaveLift, Color roofColor, Color ridgeTrimColor)
        {
            float hx = widthX * 0.5f;
            float hz = depthZ * 0.5f;
            float rx = hx * 0.56f; // Ridge shorter than full width for traditional hipped profile
            float midX = hx * 0.80f;
            float midZ = hz * 0.62f;
            float midY = ridgeHeight * 0.42f;

            // Corner eaves slightly upturned for authentic Vietnamese architecture
            Vector3 cFL = baseCenter + new Vector3(-hx, eaveLift, -hz);
            Vector3 cFR = baseCenter + new Vector3(hx, eaveLift, -hz);
            Vector3 cBR = baseCenter + new Vector3(hx, eaveLift, hz);
            Vector3 cBL = baseCenter + new Vector3(-hx, eaveLift, hz);

            Vector3 eF = baseCenter + new Vector3(0f, 0f, -hz * 1.04f);
            Vector3 eB = baseCenter + new Vector3(0f, 0f, hz * 1.04f);
            Vector3 eL = baseCenter + new Vector3(-hx * 1.04f, 0f, 0f);
            Vector3 eR = baseCenter + new Vector3(hx * 1.04f, 0f, 0f);

            Vector3 mFL = baseCenter + new Vector3(-midX, midY, -midZ);
            Vector3 mFR = baseCenter + new Vector3(midX, midY, -midZ);
            Vector3 mBR = baseCenter + new Vector3(midX, midY, midZ);
            Vector3 mBL = baseCenter + new Vector3(-midX, midY, midZ);

            Vector3 rL = baseCenter + new Vector3(-rx, ridgeHeight, 0f);
            Vector3 rR = baseCenter + new Vector3(rx, ridgeHeight, 0f);

            Color lowerCol = roofColor * 0.94f;

            // Front slope (lower curved skirt + upper slope)
            AddTriangle(cFL, mFL, eF, lowerCol);
            AddTriangle(eF, mFL, mFR, lowerCol);
            AddTriangle(eF, mFR, cFR, lowerCol);
            AddQuad(mFL, rL, rR, mFR, roofColor);

            // Back slope
            AddTriangle(cBR, mBR, eB, lowerCol);
            AddTriangle(eB, mBR, mBL, lowerCol);
            AddTriangle(eB, mBL, cBL, lowerCol);
            AddQuad(mBR, rR, rL, mBL, roofColor);

            // Left hip
            AddTriangle(cBL, mBL, eL, lowerCol * 0.96f);
            AddTriangle(eL, mBL, mFL, lowerCol * 0.96f);
            AddTriangle(eL, mFL, cFL, lowerCol * 0.96f);
            AddTriangle(mBL, rL, mFL, roofColor * 0.97f);

            // Right hip
            AddTriangle(cFR, mFR, eR, lowerCol * 0.96f);
            AddTriangle(eR, mFR, mBR, lowerCol * 0.96f);
            AddTriangle(eR, mBR, cBR, lowerCol * 0.96f);
            AddTriangle(mFR, rR, mBR, roofColor * 0.97f);

            // Underside ceiling
            AddQuad(cFL, cFR, cBR, cBL, roofColor * 0.45f);

            // Ornamental ridge beam (nóc mái)
            AddBox(baseCenter + new Vector3(0f, ridgeHeight + 0.09f, 0f), new Vector3(rx * 2.15f, 0.22f, 0.24f), ridgeTrimColor);
        }

        public void AddPolyBlob(Vector3 center, Vector3 radii, Color color, int rings = 3, int segs = 6, int seed = 1)
        {
            var ringPts = new Vector3[rings + 1][];
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                float y = Mathf.Cos(phi);
                float sinP = Mathf.Sin(phi);
                ringPts[r] = new Vector3[segs];
                for (int s = 0; s < segs; s++)
                {
                    float theta = Mathf.PI * 2f * s / segs;
                    float jitter = 0.86f + 0.28f * Mathf.Abs(Mathf.Sin(seed * 13.7f + r * 5.3f + s * 7.1f));
                    Vector3 v = new Vector3(
                        Mathf.Cos(theta) * sinP * radii.x * jitter,
                        y * radii.y * jitter,
                        Mathf.Sin(theta) * sinP * radii.z * jitter);
                    ringPts[r][s] = center + v;
                }
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int ns = (s + 1) % segs;
                    Color shade = color * (0.90f + 0.14f * (1f - (float)r / rings));
                    if (r == 0)
                        AddTriangle(ringPts[0][0], ringPts[1][ns], ringPts[1][s], shade);
                    else if (r == rings - 1)
                        AddTriangle(ringPts[r][s], ringPts[r][ns], ringPts[rings][0], shade);
                    else
                        AddQuad(ringPts[r][s], ringPts[r][ns], ringPts[r + 1][ns], ringPts[r + 1][s], shade);
                }
            }
        }

        public Mesh Build(string meshName = "ProceduralVietnameseMesh")
        {
            var mesh = new Mesh { name = meshName };
            if (_verts.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_verts);
            mesh.SetNormals(_norms);
            mesh.SetColors(_cols);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
