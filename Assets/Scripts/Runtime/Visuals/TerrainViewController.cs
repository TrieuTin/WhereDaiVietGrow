using UnityEngine;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Runtime.Visuals
{
    /// <summary>
    /// Renders the procedural valley mesh, live GPU Desire Path + Brick Road + Fertility control map,
    /// seasonal snow/autumn transitions, and animated river/pond water surface.
    /// </summary>
    public class TerrainViewController : MonoBehaviour
    {
        private MeshFilter _terrainFilter;
        private MeshCollider _terrainCollider;
        private Material _terrainMat;
        private Texture2D _controlTex;
        private Color[] _controlPixels;
        private GameObject _waterPlane;

        public void Initialize()
        {
            if (_terrainFilter != null) return;

            var terrainGo = new GameObject("ValleyTerrain");
            terrainGo.transform.SetParent(transform, false);
            terrainGo.layer = 0;

            _terrainFilter = terrainGo.AddComponent<MeshFilter>();
            var mr = terrainGo.AddComponent<MeshRenderer>();
            _terrainCollider = terrainGo.AddComponent<MeshCollider>();

            Shader terrainShader = Shader.Find("WhereKingdomsGrow/URP/TerrainDesirePath")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            _terrainMat = new Material(terrainShader) { name = "WKG_TerrainMat" };

            int sz = WorldGrid.GridSize;
            _controlTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "DesirePathControlMap",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _controlPixels = new Color[sz * sz];
            _terrainMat.SetTexture("_ControlMap", _controlTex);
            mr.sharedMaterial = _terrainMat;

            BuildWaterPlane();
        }

        private void BuildWaterPlane()
        {
            _waterPlane = new GameObject("ValleyRiverAndPondWater");
            _waterPlane.transform.SetParent(transform, false);

            var mf = _waterPlane.AddComponent<MeshFilter>();
            var mr = _waterPlane.AddComponent<MeshRenderer>();

            int seg = 48;
            float size = WorldGrid.WorldSize;
            var verts = new Vector3[(seg + 1) * (seg + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * seg * 6];

            for (int z = 0; z <= seg; z++)
            {
                for (int x = 0; x <= seg; x++)
                {
                    int i = z * (seg + 1) + x;
                    verts[i] = new Vector3((x / (float)seg) * size, WorldGrid.WaterLevel, (z / (float)seg) * size);
                    uvs[i] = new Vector2(x / (float)seg, z / (float)seg);
                }
            }
            int t = 0;
            for (int z = 0; z < seg; z++)
            {
                for (int x = 0; x < seg; x++)
                {
                    int i = z * (seg + 1) + x;
                    tris[t++] = i;
                    tris[t++] = i + seg + 1;
                    tris[t++] = i + 1;
                    tris[t++] = i + 1;
                    tris[t++] = i + seg + 1;
                    tris[t++] = i + seg + 2;
                }
            }

            var mesh = new Mesh { name = "ValleyWaterMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mf.sharedMesh = mesh;

            Shader waterShader = Shader.Find("WhereKingdomsGrow/URP/StylizedWater") ?? Shader.Find("Universal Render Pipeline/Lit");
            mr.sharedMaterial = new Material(waterShader) { name = "WKG_ValleyWaterMat" };
        }

        public void SyncWithGrid(WorldGrid grid, float autumnBlend, float winterBlend, bool showFertilityOverlay)
        {
            if (_terrainFilter == null) Initialize();

            if (grid.TerrainDirty)
            {
                RebuildTerrainMesh(grid);
                grid.TerrainDirty = false;
            }

            if (grid.WearMapDirty)
            {
                UpdateControlMap(grid);
                grid.WearMapDirty = false;
            }

            if (_terrainMat != null)
            {
                if (_terrainMat.HasProperty("_SeasonAutumn")) _terrainMat.SetFloat("_SeasonAutumn", autumnBlend);
                if (_terrainMat.HasProperty("_SeasonWinter")) _terrainMat.SetFloat("_SeasonWinter", winterBlend);
                if (_terrainMat.HasProperty("_ShowFertilityOverlay")) _terrainMat.SetFloat("_ShowFertilityOverlay", showFertilityOverlay ? 1f : 0f);
            }
        }

        private void RebuildTerrainMesh(WorldGrid grid)
        {
            int sz = WorldGrid.GridSize;
            var verts = new Vector3[sz * sz];
            var uvs = new Vector2[sz * sz];
            var tris = new int[(sz - 1) * (sz - 1) * 6];

            for (int z = 0; z < sz; z++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int idx = z * sz + x;
                    verts[idx] = new Vector3((x + 0.5f) * WorldGrid.CellSize, grid.Heights[x, z], (z + 0.5f) * WorldGrid.CellSize);
                    uvs[idx] = new Vector2((x + 0.5f) / sz, (z + 0.5f) / sz);
                }
            }

            int ti = 0;
            for (int z = 0; z < sz - 1; z++)
            {
                for (int x = 0; x < sz - 1; x++)
                {
                    int i = z * sz + x;
                    tris[ti++] = i;
                    tris[ti++] = i + sz;
                    tris[ti++] = i + 1;
                    tris[ti++] = i + 1;
                    tris[ti++] = i + sz;
                    tris[ti++] = i + sz + 1;
                }
            }

            Mesh mesh = _terrainFilter.sharedMesh;
            if (mesh == null)
            {
                mesh = new Mesh { name = "ValleyTerrainMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                _terrainFilter.sharedMesh = mesh;
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            _terrainCollider.sharedMesh = null;
            _terrainCollider.sharedMesh = mesh;
        }

        private void UpdateControlMap(WorldGrid grid)
        {
            int sz = WorldGrid.GridSize;
            for (int z = 0; z < sz; z++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float wear = grid.DesireWear[x, z];
                    float road = grid.Roads[x, z] == RoadType.BrickStone ? 1f : 0f;
                    float fert = grid.Fertility[x, z];
                    float h = grid.Heights[x, z];
                    float shore = Mathf.Clamp01(1f - (h - WorldGrid.WaterLevel) / 1.35f);
                    _controlPixels[z * sz + x] = new Color(wear, road, fert, shore);
                }
            }
            _controlTex.SetPixels(_controlPixels);
            _controlTex.Apply(false);
        }
    }
}
