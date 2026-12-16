using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NaeDosi.Render
{
    /// <summary>
    /// 블록 look (a trial, ?blocks): any small model remade from cubes. The model's surface is sampled into a grid n cells
    /// across its longest side, the inside filled, and the faces that touch the outside merged into as few rectangles as
    /// their colours allow. Each cell keeps the colour (and second UV set, which cars use for their lights) that most of
    /// its samples had, so the flat colours stay crisp instead of blending.
    /// </summary>
    public static class Voxel
    {
        /// <summary>?blocks: draw the city in the 블록 look (set before the city is built).</summary>
        public static bool On;

        static readonly Dictionary<(Mesh, int), Mesh> cache = new Dictionary<(Mesh, int), Mesh>();

        public static Mesh Of(Mesh src, int n)
        {
            if (src == null) return null;
            if (cache.TryGetValue((src, n), out var m)) return m;
            m = Make(src, n);
            cache[(src, n)] = m;
            return m;
        }

        struct Vote { public int count; public Color col; public Vector4 uv1; }

        public static Mesh Make(Mesh src, int n)
        {
            var v = src.vertices; var c = src.colors; var tris = src.triangles;
            var uv1 = new List<Vector4>(); src.GetUVs(1, uv1);
            bool hasC = c != null && c.Length == v.Length, hasU = uv1.Count == v.Length;
            var b = src.bounds;
            float cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / Mathf.Max(1, n);
            if (cell <= 0) return src;
            int nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / cell - 0.01f)), ny = Mathf.Max(1, Mathf.CeilToInt(b.size.y / cell - 0.01f)), nz = Mathf.Max(1, Mathf.CeilToInt(b.size.z / cell - 0.01f));
            // One empty cell of padding all round, so the outside is one connected space to flood. Centred on x and z,
            // standing on the model's lowest point.
            int X = nx + 2, Y = ny + 2, Z = nz + 2;
            var org = new Vector3(b.center.x - nx * cell / 2, b.min.y, b.center.z - nz * cell / 2) - Vector3.one * cell;
            int Idx(int x, int y, int z) => (z * Y + y) * X + x;
            var votes = new Dictionary<int, Dictionary<long, Vote>>();

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                Vector3 a = v[i0], e1 = v[i1] - a, e2 = v[i2] - a;
                float len = Mathf.Max(e1.magnitude, Mathf.Max(e2.magnitude, (v[i2] - v[i1]).magnitude));
                int steps = Mathf.Clamp(Mathf.CeilToInt(len / (cell * 0.35f)), 1, 200);
                for (int i = 0; i <= steps; i++)
                    for (int j = 0; i + j <= steps; j++)
                    {
                        float u = (float)i / steps, w = (float)j / steps;
                        var p = a + e1 * u + e2 * w - org;
                        int x = Mathf.Clamp(Mathf.FloorToInt(p.x / cell), 1, nx), y = Mathf.Clamp(Mathf.FloorToInt(p.y / cell), 1, ny), z = Mathf.Clamp(Mathf.FloorToInt(p.z / cell), 1, nz);
                        // The corner nearest the sample lends its colour (flat-coloured models: no blending across a seam).
                        int k = (1 - u - w) >= u && (1 - u - w) >= w ? i0 : u >= w ? i1 : i2;
                        var col = hasC ? c[k] : Color.white; var q = hasU ? uv1[k] : default;
                        Color32 c32 = col;
                        long key = ((long)c32.r << 24 | (long)c32.g << 16 | (long)c32.b << 8) ^ ((long)Mathf.RoundToInt(q.x * 97 + q.y * 13 + q.z * 7 + q.w * 3) << 32);
                        int id = Idx(x, y, z);
                        if (!votes.TryGetValue(id, out var vs)) votes[id] = vs = new Dictionary<long, Vote>();
                        vs.TryGetValue(key, out var vo); vo.count++; vo.col = col; vo.uv1 = q; vs[key] = vo;
                    }
            }

            // Flood the outside from a padding corner; whatever it can't reach (the shell and what it encloses) is solid.
            var outside = new bool[X * Y * Z];
            var stack = new Stack<int>(); stack.Push(0); outside[0] = true;
            while (stack.Count > 0)
            {
                int id = stack.Pop(); int x = id % X, y = id / X % Y, z = id / (X * Y);
                for (int d = 0; d < 6; d++)
                {
                    int ax = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ay = y + (d == 2 ? 1 : d == 3 ? -1 : 0), az = z + (d == 4 ? 1 : d == 5 ? -1 : 0);
                    if (ax < 0 || ay < 0 || az < 0 || ax >= X || ay >= Y || az >= Z) continue;
                    int nid = Idx(ax, ay, az);
                    if (outside[nid] || votes.ContainsKey(nid)) continue;
                    outside[nid] = true; stack.Push(nid);
                }
            }
            var colOf = new Color[X * Y * Z]; var uvOf = new Vector4[X * Y * Z]; var key2 = new long[X * Y * Z];
            foreach (var kv in votes)
            {
                Vote best = default; long bk = 0;
                foreach (var e in kv.Value) if (e.Value.count > best.count) { best = e.Value; bk = e.Key; }
                colOf[kv.Key] = best.col; uvOf[kv.Key] = best.uv1; key2[kv.Key] = bk;
            }

            var vv = new List<Vector3>(); var nn = new List<Vector3>(); var cc = new List<Color>(); var uu = new List<Vector4>(); var ii = new List<int>();
            int[] dims = { X, Y, Z };
            // Greedy faces: for each of the six directions and each slice, join neighbouring exposed faces of one key into rectangles.
            for (int axis = 0; axis < 3; axis++)
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    int U = dims[ua], V = dims[va];
                    var mask = new int[U * V];
                    var normal = Vector3.zero; normal[axis] = sgn;
                    for (int s = 1; s < dims[axis] - 1; s++)
                    {
                        for (int a2 = 0; a2 < U; a2++)
                            for (int b2 = 0; b2 < V; b2++)
                            {
                                var p = new int[3]; p[axis] = s; p[ua] = a2; p[va] = b2;
                                int id = Idx(p[0], p[1], p[2]);
                                var q = (int[])p.Clone(); q[axis] += sgn;
                                int nid = Idx(q[0], q[1], q[2]);
                                mask[a2 * V + b2] = !outside[id] && outside[nid] ? id : -1;
                            }
                        for (int a2 = 0; a2 < U; a2++)
                            for (int b2 = 0; b2 < V; b2++)
                            {
                                int id = mask[a2 * V + b2];
                                if (id < 0) continue;
                                long k = key2[id];
                                int w = 1; while (b2 + w < V && mask[a2 * V + b2 + w] >= 0 && key2[mask[a2 * V + b2 + w]] == k) w++;
                                int h = 1;
                                for (bool ok = true; a2 + h < U && ok; )
                                {
                                    for (int r = 0; r < w; r++) { int m2 = mask[(a2 + h) * V + b2 + r]; if (m2 < 0 || key2[m2] != k) { ok = false; break; } }
                                    if (ok) h++;
                                }
                                for (int dh = 0; dh < h; dh++) for (int r = 0; r < w; r++) mask[(a2 + dh) * V + b2 + r] = -1;
                                // The face lies on the cell's side towards the normal.
                                float plane = (s + (sgn > 0 ? 1 : 0)) * cell;
                                Vector3 Corner(float du, float dv) { var o = Vector3.zero; o[axis] = plane; o[ua] = du * cell; o[va] = dv * cell; return org + o; }
                                Vector3 c0 = Corner(a2, b2), c1 = Corner(a2 + h, b2), c2 = Corner(a2 + h, b2 + w), c3 = Corner(a2, b2 + w);
                                int baseI = vv.Count;
                                vv.Add(c0); vv.Add(c1); vv.Add(c2); vv.Add(c3);
                                for (int r = 0; r < 4; r++) { nn.Add(normal); cc.Add(colOf[id]); uu.Add(uvOf[id]); }
                                // Front faces: Cross(b - a, c - a) points out (as Geo.Add builds them).
                                bool flip = Vector3.Dot(Vector3.Cross(c1 - c0, c2 - c0), normal) < 0;
                                if (flip) { ii.Add(baseI); ii.Add(baseI + 2); ii.Add(baseI + 1); ii.Add(baseI); ii.Add(baseI + 3); ii.Add(baseI + 2); }
                                else { ii.Add(baseI); ii.Add(baseI + 1); ii.Add(baseI + 2); ii.Add(baseI); ii.Add(baseI + 2); ii.Add(baseI + 3); }
                            }
                    }
                }
            var mesh = new Mesh { name = src.name + "-blocks", indexFormat = vv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vv); mesh.SetNormals(nn); mesh.SetColors(cc);
            if (hasU) mesh.SetUVs(1, uu);
            mesh.SetTriangles(ii, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
