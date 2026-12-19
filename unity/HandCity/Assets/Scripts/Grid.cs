// 공간 칸 (32m): 도로·건물을 칸에 넣어 두고 가까운 것만 찾음. 10만 명 도시에서 "전부 돌기"를 없앰 (2026-12-18).
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public class Grid<T> where T : class
    {
        public const float Cell = 32;
        const int N = (int)(Rules.Size / Cell) + 2;
        readonly List<T>[] cells = new List<T>[N * N];
        readonly HashSet<T> seen = new();

        static int C(float v) => Mathf.Clamp(Mathf.FloorToInt((v + Rules.Half) / Cell) + 1, 0, N - 1);

        public void Clear() { foreach (var c in cells) c?.Clear(); }

        public void Insert(T t, Rect r)
        {
            int x0 = C(r.xMin), x1 = C(r.xMax), z0 = C(r.yMin), z1 = C(r.yMax);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { var l = cells[z * N + x] ??= new List<T>(); if (l.Count == 0 || l[^1] != t) l.Add(t); }
        }

        /// <summary>사각형에 걸친 칸의 것들 (겹침 없이). 돌려준 목록은 다음 Query까지 씀.</summary>
        public List<T> Query(Rect r, List<T> into)
        {
            into.Clear(); seen.Clear();
            int x0 = C(r.xMin), x1 = C(r.xMax), z0 = C(r.yMin), z1 = C(r.yMax);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    var l = cells[z * N + x]; if (l == null) continue;
                    foreach (var t in l) if (seen.Add(t)) into.Add(t);
                }
            return into;
        }

        public static Rect Around(Vector2 p, float r) => Rect.MinMaxRect(p.x - r, p.y - r, p.x + r, p.y + r);
        public static Rect Bounds(IList<Vector3> pts, float pad)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (var p in pts) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.z); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.z); }
            return Rect.MinMaxRect(x0 - pad, z0 - pad, x1 + pad, z1 + pad);
        }
        public static Rect Bounds(Bld b, float pad = 0) { float h = Mathf.Sqrt(b.w * b.w + b.d * b.d) / 2 + pad; return Around(b.c, h); }
    }
}
