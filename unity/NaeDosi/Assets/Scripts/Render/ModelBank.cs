using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NaeDosi.Render
{
    /// <summary>
    /// Models made in Blender (tools/blender/models), stored as Resources/Models/&lt;name&gt;.bytes: corners with position,
    /// normal and colour in web space (y up, z towards the viewer), counter-clockwise from outside. Read once, then kept.
    /// </summary>
    public static class ModelBank
    {
        public sealed class Model { public Vector3[] pos, nrm; public Color[] col; }
        static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();

        public static Model Get(string name)
        {
            if (cache.TryGetValue(name, out var m)) return m;
            var ta = Resources.Load<TextAsset>("Models/" + name);
            if (ta == null) { Debug.LogWarning("ModelBank: no model " + name); cache[name] = null; return null; }
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                if (new string(r.ReadChars(4)) != "NDM1") { cache[name] = null; return null; }
                int n = r.ReadInt32();
                m = new Model { pos = new Vector3[n], nrm = new Vector3[n], col = new Color[n] };
                for (int i = 0; i < n; i++)
                {
                    m.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    m.nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    m.col[i] = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                }
            }
            cache[name] = m;
            return m;
        }

        /// <summary>As a Unity mesh (z mirrored, so each triangle's corners are swapped to keep facing out).</summary>
        public static Mesh ToMesh(string name)
        {
            var m = Get(name);
            if (m == null) return null;
            int n = m.pos.Length;
            var v = new Vector3[n]; var nr = new Vector3[n]; var c = new Color[n]; var idx = new int[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(m.pos[i].x, m.pos[i].y, -m.pos[i].z);
                nr[i] = new Vector3(m.nrm[i].x, m.nrm[i].y, -m.nrm[i].z);
                c[i] = m.col[i];
            }
            for (int k = 0; k + 2 < n; k += 3) { idx[k] = k; idx[k + 1] = k + 2; idx[k + 2] = k + 1; }
            var mesh = new Mesh { name = name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = v; mesh.normals = nr; mesh.colors = c; mesh.triangles = idx;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
