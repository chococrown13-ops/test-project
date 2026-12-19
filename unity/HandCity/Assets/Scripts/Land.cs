// 땅 그리기: 1km 판 하나(4m 간격 꼭짓점) + 1m 칠 무늬. 물로 칠한 곳은 땅이 내려가 바다·호수가 됨.
using UnityEngine;
using UnityEngine.Rendering;

namespace HandCity
{
    public class Land
    {
        const int V = Rules.Size / 4 + 1;   // 꼭짓점 한 줄 수
        public const float WaterY = -.7f;
        readonly World w;
        readonly Texture2D tex;
        readonly Color32[] px;
        readonly Mesh mesh;
        readonly Vector3[] verts;

        public Land(World world, Transform parent)
        {
            w = world;
            tex = new Texture2D(Rules.Size, Rules.Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            px = new Color32[Rules.Size * Rules.Size];
            for (int j = 0; j < Rules.Size; j++) for (int i = 0; i < Rules.Size; i++) px[j * Rules.Size + i] = Look.GroundColor((Ground)w.Paint[j * Rules.Size + i], i, j);
            tex.SetPixels32(px); tex.Apply(true);

            mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "land" };
            verts = new Vector3[V * V]; var uv = new Vector2[V * V]; var tris = new int[(V - 1) * (V - 1) * 6];
            for (int j = 0; j < V; j++) for (int i = 0; i < V; i++) { verts[j * V + i] = new Vector3(i * 4 - Rules.Half, 0, j * 4 - Rules.Half); uv[j * V + i] = new Vector2(i / (V - 1f), j / (V - 1f)); }
            int t = 0;
            for (int j = 0; j < V - 1; j++) for (int i = 0; i < V - 1; i++)
                {
                    int a = j * V + i; tris[t++] = a; tris[t++] = a + V; tris[t++] = a + 1; tris[t++] = a + 1; tris[t++] = a + V; tris[t++] = a + V + 1;
                }
            for (int k = 0; k < verts.Length; k++) verts[k].y = HeightAt(verts[k].x, verts[k].z);
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Land", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = Look.Textured(tex, Color.white, .05f); mr.shadowCastingMode = ShadowCastingMode.Off;

            var sea = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer));   // CreatePrimitive는 웹 빌드에 없는 MeshCollider를 붙이려 해 경고
            sea.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            sea.transform.SetParent(parent, false); sea.transform.position = new Vector3(0, WaterY, 0); sea.transform.rotation = Quaternion.Euler(90, 0, 0);
            sea.transform.localScale = new Vector3(Rules.Size * 3, Rules.Size * 3, 1);
            var sm = sea.GetComponent<MeshRenderer>(); sm.sharedMaterial = Look.WaterMat; sm.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>물 칠이 많을수록 낮음: 바닷가가 비스듬히 내려감.</summary>
        float HeightAt(float x, float z)
        {
            int n = 0, wet = 0;
            for (int dz = -6; dz <= 6; dz += 3) for (int dx = -6; dx <= 6; dx += 3) { n++; if (w.At(x + dx, z + dz) == Ground.Water) wet++; }
            float f = wet / (float)n; f = f * f * (3 - 2 * f);
            bool edge = Mathf.Abs(x) >= Rules.Half - 1 || Mathf.Abs(z) >= Rules.Half - 1;
            return -2.6f * f - (edge ? 1.5f : 0);
        }

        /// <summary>붓으로 칠함. 바뀐 점 수를 돌려줌.</summary>
        public int Brush(Vector2 c, float r, Ground g)
        {
            int changed = 0;
            int i0 = World.Px(c.x - r), i1 = World.Px(c.x + r), j0 = World.Px(c.y - r), j1 = World.Px(c.y + r);
            var rng = new System.Random((int)(c.x * 31 + c.y * 17));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float dx = i - Rules.Half + .5f - c.x, dz = j - Rules.Half + .5f - c.y; float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > r) continue;
                    if (d > r * .8f && rng.NextDouble() < (d - r * .8f) / (r * .2f)) continue;   // 가장자리는 들쭉날쭉: 붓 자국이 동그랗지 않게
                    int k = j * Rules.Size + i;
                    if (w.Paint[k] == (byte)g) continue;
                    w.Paint[k] = (byte)g; px[k] = Look.GroundColor(g, i, j); changed++;
                }
            if (changed == 0) return 0;
            int w0 = i1 - i0 + 1, h0 = j1 - j0 + 1; var block = new Color32[w0 * h0];
            for (int j = 0; j < h0; j++) System.Array.Copy(px, (j0 + j) * Rules.Size + i0, block, j * w0, w0);
            tex.SetPixels32(i0, j0, w0, h0, block); tex.Apply(true);
            RefreshHeights(c, r + 10);
            return changed;
        }

        public void RefreshAll() { for (int k = 0; k < px.Length; k++) px[k] = Look.GroundColor((Ground)w.Paint[k], k % Rules.Size, k / Rules.Size); tex.SetPixels32(px); tex.Apply(true); RefreshHeights(Vector2.zero, Rules.Size); }

        void RefreshHeights(Vector2 c, float r)
        {
            int i0 = Mathf.Clamp(Mathf.FloorToInt((c.x - r + Rules.Half) / 4), 0, V - 1), i1 = Mathf.Clamp(Mathf.CeilToInt((c.x + r + Rules.Half) / 4), 0, V - 1);
            int j0 = Mathf.Clamp(Mathf.FloorToInt((c.y - r + Rules.Half) / 4), 0, V - 1), j1 = Mathf.Clamp(Mathf.CeilToInt((c.y + r + Rules.Half) / 4), 0, V - 1);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { int k = j * V + i; verts[k].y = HeightAt(verts[k].x, verts[k].z); }
            mesh.vertices = verts; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        }
    }
}
