using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static NaeDosi.Defs;

namespace NaeDosi.Render
{
    /// <summary>
    /// Draws every building's parts (BuildingParts) as a few merged meshes: walls through the facade shader,
    /// roofs and tanks flat-shaded, the cooling tower smooth, neon crosses glowing (drawing half of render/buildings.ts).
    /// New buildings rise out of the ground over 1.4 s in a small mesh of their own.
    /// </summary>
    public sealed class BuildingView
    {
        public readonly GameObject root;
        public Func<double, double, float> heightAt = (x, z) => 0;
        readonly Material boxMat, plainMat, coneMat, vaultMat, neonMat;
        readonly Layer rising;
        // Settled buildings are drawn in square chunks of the map, so a building appearing or finishing rising rebuilds only
        // its own chunk (a whole-city rebuild took about 0.15 s and made play stutter as the city grew).
        const int CHUNK = 16;
        readonly Dictionary<int, Layer> chunks = new Dictionary<int, Layer>();
        readonly Dictionary<int, (int chunk, long sig)> drawn = new Dictionary<int, (int, long)>();
        readonly Dictionary<int, long> pocketSig = new Dictionary<int, long>();
        readonly Dictionary<int, List<Part>> pocketsBy = new Dictionary<int, List<Part>>();
        static int ChunkOf(double x, double z) => Math.Max(0, Math.Min(N / CHUNK - 1, (int)(z / CELL) / CHUNK)) * (N / CHUNK) + Math.Max(0, Math.Min(N / CHUNK - 1, (int)(x / CELL) / CHUNK));
        readonly Dictionary<int, double> born = new Dictionary<int, double>();
        readonly Dictionary<int, (string kind, int floors, int roads, List<Part> parts)> cache = new Dictionary<int, (string, int, int, List<Part>)>();
        // Reused every frame (the city is checked each frame; fresh lists here were garbage at 60 fps).
        readonly List<(Building b, List<Part> ps)> all = new List<(Building, List<Part>)>();
        readonly HashSet<int> live = new HashSet<int>();
        readonly Dictionary<int, List<(Building b, List<Part> ps)>> byChunk = new Dictionary<int, List<(Building, List<Part>)>>();
        readonly Stack<List<(Building b, List<Part> ps)>> listPool = new Stack<List<(Building, List<Part>)>>();
        readonly HashSet<int> seen = new HashSet<int>(), pending = new HashSet<int>(), inMesh = new HashSet<int>();
        readonly List<int> lost = new List<int>(), todo = new List<int>();
        readonly Dictionary<int, List<int>> chunkIds = new Dictionary<int, List<int>>();
        readonly Dictionary<int, string> names = new Dictionary<int, string>();
        List<Part> pocketsFor;
        bool risingLeft, pocketsReal;
        static readonly Building pocket = new Building { id = -1, kind = "park", size = 1, powered = true, watered = true };
        readonly Dictionary<List<Part>, List<Part>> roofed = new Dictionary<List<Part>, List<Part>>();
        static int[] seq = new int[0]; // 0, 1, 2, … shared by every batch's index buffer
        readonly List<int> gone = new List<int>();
        (int b, int r, int z, bool real) verNow = (-1, -1, -1, false);
        long infoNow = -1;
        bool first = true;
        string ver = "", pocketKey = "", infoKey = "";
        List<Part> pocketParts = new List<Part>();
        readonly Dictionary<int, List<Part>> pocketCache = new Dictionary<int, List<Part>>(); // a pocket park's parts depend only on its cell
        bool animating;
        public Action<Building> onBorn;
        // 실사 lot and pocket-park trees: one shared crown drawn many times, not copied into the batches (a city's worth of
        // copies took hundreds of megabytes, enough to run a browser page out of memory as a big city loaded).
        Instances lotTrees;
        float treeScaleY = -1;

        sealed class Layer
        {
            public readonly Dictionary<string, Batch> batches = new Dictionary<string, Batch>();
            public readonly List<Matrix4x4> treeM = new List<Matrix4x4>();
            public readonly List<Color> treeC = new List<Color>();
        }
        sealed class Batch
        {
            public GameObject go; public Mesh mesh;
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector4> u1 = new List<Vector4>(), u2 = new List<Vector4>(), u3 = new List<Vector4>();
            public void Clear() { v.Clear(); n.Clear(); c.Clear(); u1.Clear(); u2.Clear(); u3.Clear(); }
        }

        public BuildingView(Transform parent, Shader shader)
        {
            root = new GameObject("Buildings");
            root.transform.SetParent(parent, false);
            Material M(string name, int mode, float smooth, float metal = 0, int cull = 2)
            {
                var m = new Material(shader) { name = name };
                m.SetFloat("_Mode", mode); m.SetFloat("_Smooth", smooth); m.SetFloat("_Metal", metal); m.SetFloat("_Cull", cull);
                return m;
            }
            boxMat = M("walls", 2, 0.15f);
            plainMat = M("plain", 1, 0.2f); plainMat.enableInstancing = true;
            coneMat = M("cone", 1, 0.1f, 0, 0);
            vaultMat = M("vault", 1, 0.8f, 0.1f, 0);
            neonMat = M("neon", 1, 0.3f);
            rising = new Layer();
        }

        /// <summary>Draws the 실사 lot trees (after Update).</summary>
        public void Draw()
        {
            float sy = root.transform.lossyScale.y;
            if (sy != treeScaleY)
            {
                treeScaleY = sy;
                var m = root.transform.localToWorldMatrix;
                var list = new List<Matrix4x4>(); var cols = new List<Color>();
                foreach (var L in chunks.Values) { foreach (var t in L.treeM) list.Add(m * t); cols.AddRange(L.treeC); }
                if (list.Count == 0 && lotTrees == null) return;
                lotTrees ??= new Instances(Geo.ToMesh("treeR"), plainMat) { lod = Geo.ToMesh("tree"), lodDist = 380, blocks = 5 };
                lotTrees.Set(list, cols);
            }
            lotTrees?.Draw();
        }

        string MatKey(string shape) => shape == "box" ? "box" : shape == "cone" ? "cone" : shape == "vault" ? "vault" : shape == "neon" ? "neon" : "plain";
        Material MatOf(string key) => key == "box" ? boxMat : key == "cone" ? coneMat : key == "vault" ? vaultMat : key == "neon" ? neonMat : plainMat;

        static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>Rebuild the meshes when buildings change, and the rising ones every frame.</summary>
        /// <summary>실사 swaps the lot trees for lumpier crowns (rebuilds the batches when it changes).</summary>
        public static bool Real;

        public void Update(World w, float night)
        {
            neonMat.SetColor("_Emit", MeshKit.Lin("#ff2a1f") * (0.25f + night * 3f));
            double now = Now;
            var v = (w.ver.buildings, w.ver.roads, w.ver.zones, Real);
            // Power and abandonment light or darken windows without a version change.
            long ik = 17;
            foreach (var b in w.buildings.Values) ik = ik * 31 + (b.powered ? 1 : 0) * 2 + (b.abandoned ? 1 : 0) + b.id * 7;
            bool changed = v != verNow || ik != infoNow;
            if (!changed && !animating && pending.Count == 0 && !risingLeft) return;
            verNow = v; infoNow = ik;

            Prof.Begin("bld.scan");
            all.Clear(); live.Clear();
            foreach (var b in w.buildings.Values)
            {
                live.Add(b.id);
                if (!born.ContainsKey(b.id)) { born[b.id] = first ? -99 : now; if (!first) onBorn?.Invoke(b); }
                if (!cache.TryGetValue(b.id, out var e) || e.kind != b.kind || e.floors != b.floors || e.roads != w.ver.roads) { Prof.Begin("bld.parts"); e = (b.kind, b.floors, w.ver.roads, BuildingParts.parts(b, w)); cache[b.id] = e; Prof.End(); }
                all.Add((b, e.parts));
            }
            gone.Clear();
            foreach (var id in born.Keys) if (!live.Contains(id)) gone.Add(id);
            foreach (var id in gone) { born.Remove(id); cache.Remove(id); }
            string pk = $"{w.ver.roads}:{w.ver.zones}:{w.ver.buildings}";
            Prof.Begin("bld.pockets");
            if (pk != pocketKey)
            {
                pocketKey = pk;
                pocketParts = new List<Part>();
                foreach (int i in Pockets.pockets(w))
                {
                    if (!pocketCache.TryGetValue(i, out var pp)) pocketCache[i] = pp = BuildingParts.pocketParts(i);
                    pocketParts.AddRange(pp);
                }
            }
            Prof.End();
            first = false;
            Prof.End();

            bool wasAnimating = animating;
            animating = false;
            bool anySettled = false;
            foreach (var (b, _) in all) { double age = now - born[b.id]; if (age < 1.4) animating = true; else if (age < 1.4 + 0.5 && wasAnimating) anySettled = true; }
            // The still layer changes with the city, and whenever a building finishes rising: only the chunks where something did.
            Prof.Begin("bld.still");
            if (changed || anySettled || (wasAnimating && !animating))
            {
                // Which chunks need redrawing. Everything here is kept between frames and refilled.
                foreach (var l in byChunk.Values) { l.Clear(); listPool.Push(l); }
                byChunk.Clear(); seen.Clear(); lost.Clear();
                foreach (var (b, ps) in all)
                {
                    if (now - born[b.id] < 1.4) continue; // still rising: drawn in the rising layer
                    int c = ChunkOf(b.x * CELL + 1, b.y * CELL + 1);
                    long sig = ((((long)ps.GetHashCode() * 31 + (b.powered ? 1 : 0)) * 31 + (b.abandoned ? 1 : 0)) * 31 + (Real ? 1 : 0)) * 31 + (long)Math.Round(b.look * 1000);
                    seen.Add(b.id);
                    if (!drawn.TryGetValue(b.id, out var d) || d.sig != sig || d.chunk != c) { pending.Add(c); if (d.sig != 0 || d.chunk != 0) pending.Add(d.chunk); drawn[b.id] = (c, sig); }
                    if (!byChunk.TryGetValue(c, out var l)) byChunk[c] = l = listPool.Count > 0 ? listPool.Pop() : new List<(Building, List<Part>)>();
                    l.Add((b, ps));
                }
                foreach (var kv in drawn) if (!seen.Contains(kv.Key)) { lost.Add(kv.Key); pending.Add(kv.Value.chunk); }
                foreach (var id in lost) drawn.Remove(id);
                // Pocket parks, sorted into chunks; a chunk whose pockets changed is redrawn too.
                if (pocketsFor != pocketParts || pocketsReal != Real)
                {
                    pocketsFor = pocketParts; pocketsReal = Real;
                    var pb = new Dictionary<int, List<Part>>();
                    foreach (var p in pocketParts) { int c = ChunkOf(p.x, p.z); if (!pb.TryGetValue(c, out var l)) pb[c] = l = new List<Part>(); l.Add(p); }
                    var keys = new HashSet<int>(pb.Keys); keys.UnionWith(pocketSig.Keys);
                    foreach (int c in keys)
                    {
                        long sig = 17;
                        if (pb.TryGetValue(c, out var l)) foreach (var p in l) sig = sig * 31 + (long)(p.x * 7 + p.z * 13 + p.sy * 3) + p.shape.Length;
                        sig = sig * 31 + (Real ? 1 : 0);
                        if (!pocketSig.TryGetValue(c, out var old) || old != sig) { pending.Add(c); pocketSig[c] = sig; }
                    }
                    pocketsBy.Clear(); foreach (var kv in pb) pocketsBy[kv.Key] = kv.Value;
                }
            }
            // Redraw the waiting chunks a few at a time (about 3 ms a frame) instead of all at once: a big city changing
            // everywhere at once used to stall a frame for tens of ms. The very first fill is done whole.
            if (pending.Count > 0)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool whole = inMesh.Count == 0;
                todo.Clear(); todo.AddRange(pending);
                foreach (int c in todo)
                {
                    if (!whole && sw.Elapsed.TotalMilliseconds > 3) break;
                    pending.Remove(c);
                    if (!chunks.TryGetValue(c, out var L)) chunks[c] = L = new Layer();
                    foreach (var bt in L.batches.Values) bt.Clear();
                    L.treeM.Clear(); L.treeC.Clear();
                    if (chunkIds.TryGetValue(c, out var ids)) { foreach (int id in ids) inMesh.Remove(id); ids.Clear(); }
                    else chunkIds[c] = ids = new List<int>();
                    if (byChunk.TryGetValue(c, out var list)) foreach (var (b, ps) in list) { Emit(L, b, ps, 1, w, Real); ids.Add(b.id); inMesh.Add(b.id); }
                    if (pocketsBy.TryGetValue(c, out var pp)) Emit(L, pocket, pp, 1, w, Real);
                    if (!names.TryGetValue(c, out var nm)) names[c] = nm = "still-" + c;
                    Flush(L, nm);
                    treeScaleY = -1; // re-send the trees on the next draw
                }
            }
            Prof.End();
            Prof.Begin("bld.rising");
            foreach (var bt in rising.batches.Values) bt.Clear();
            // Rising buildings, plus any that finished rising but whose chunk hasn't been redrawn yet (so none blinks out).
            foreach (var (b, ps) in all)
            {
                double age = now - born[b.id];
                if (age >= 1.4 && inMesh.Contains(b.id)) continue;
                double g = age >= 1.4 ? 1 : Math.Max(0.02, 1 - Math.Pow(1 - age / 1.4, 3));
                Emit(rising, b, ps, g, w);
            }
            Prof.Begin("bld.flush"); Flush(rising, "rising"); Prof.End();
            risingLeft = pending.Count > 0;
            Prof.End();
        }

        void Emit(Layer L, Building b, List<Part> ps, double g, World w, bool treesApart = false)
        {
            double bas = b.kind == "tower" ? heightAt(b.x * CELL + CELL / 2.0, b.y * CELL + CELL / 2.0) : 0;
            if (b.id >= 0)
            {
                // Roof clamping and prop swaps depend only on the (cached) parts list: work them out once per list, not per frame.
                if (!roofed.TryGetValue(ps, out var r)) { if (roofed.Count > 4 * cache.Count + 64) roofed.Clear(); roofed[ps] = r = SwapRoofProps(b, ClampRoof(ps)); }
                ps = r;
            }
            if (Real && b.id >= 0) ps = WithLedges(WithRoofKit(b, ps));
            if (Voxel.On) ps = Blockify(ps, treesApart);
            foreach (var p in ps)
            {
                if (treesApart && p.shape == "tree")
                {
                    // Same placement as Geo.Add: three.js turn about +y by rot, then z mirrored (a turn of -rot in Unity).
                    L.treeM.Add(Matrix4x4.TRS(new Vector3((float)p.x, (float)(p.y * g + bas), -(float)p.z), Quaternion.Euler(0, -(float)(p.rot * Mathf.Rad2Deg), 0), new Vector3((float)p.sx, (float)(p.sy * g), (float)p.sz)));
                    L.treeC.Add(Geo.Colour(p.color));
                    continue;
                }
                string mk = MatKey(p.shape);
                if (!L.batches.TryGetValue(mk, out var bt)) { bt = new Batch(); L.batches[mk] = bt; }
                Geo.Add(bt, p, b, g, bas);
            }
        }

        /// <summary>
        /// 블록 look (?blocks, a trial): pitched roofs, domes and cones become stacked boxes that step in towards the
        /// ridge or tip, round towers become square ones, and lot trees two cubes. Walls (already boxes) stay, windows and all.
        /// </summary>
        static readonly Dictionary<List<Part>, List<Part>> blocked = new Dictionary<List<Part>, List<Part>>();
        static List<Part> Blockify(List<Part> ps, bool keepTrees)
        {
            if (blocked.TryGetValue(ps, out var done)) return done;
            if (blocked.Count > 4096) blocked.Clear();
            var o = new List<Part>(ps.Count + 8);
            foreach (var p in ps)
            {
                string sh = p.shape;
                if (sh == "box" || sh == "neon" || (sh == "tree" && keepTrees)) { o.Add(p); continue; }
                if (sh == "cyl") { var q = Copy(p); q.shape = "box"; q.style = BuildingParts.S_PLAIN; o.Add(q); continue; }
                if (sh == "tree")
                {
                    var lo = Copy(p); lo.shape = "box"; lo.style = BuildingParts.S_PLAIN; lo.sx *= 0.85; lo.sz *= 0.85; lo.sy *= 0.6; o.Add(lo);
                    var hi = Copy(p); hi.shape = "box"; hi.style = BuildingParts.S_PLAIN; hi.sx *= 0.5; hi.sz *= 0.5; hi.sy *= 0.4; hi.y = p.y + p.sy * 0.6; o.Add(hi);
                    continue;
                }
                // Steps: narrower across z (gable, vault, hanok: a ridge along x), on both axes (hip, cone), or towards
                // the high side at +z (prism, a lean-to).
                bool both = sh == "hip" || sh == "cone", lean = sh == "prism";
                int n = Mathf.Clamp(Mathf.RoundToInt((float)p.sy / 0.9f), 2, 5);
                for (int i = 0; i < n; i++)
                {
                    double f = 1 - (double)i / n; // this step's share of the full width
                    var q = Copy(p); q.shape = "box"; q.style = BuildingParts.S_PLAIN;
                    q.y = p.y + p.sy * i / n; q.sy = p.sy / n;
                    q.sz = p.sz * f;
                    if (both) q.sx = p.sx * (sh == "cone" ? f : 0.5 + 0.5 * f);
                    if (lean) { double lz = (p.sz - q.sz) / 2; q.x = p.x + lz * Math.Sin(p.rot); q.z = p.z + lz * Math.Cos(p.rot); }
                    o.Add(q);
                }
            }
            blocked[ps] = o;
            return o;
        }

        static Part Copy(Part p) => new Part { shape = p.shape, x = p.x, y = p.y, z = p.z, sx = p.sx, sy = p.sy, sz = p.sz, rot = p.rot, color = p.color, style = p.style, sign = p.sign };

        /// <summary>The tallest flat roof (the widest box with nothing pitched on it), or null.</summary>
        static Part FlatTop(List<Part> ps)
        {
            Part top = null;
            foreach (var p in ps) if (p.shape == "box" && p.sx >= 4 && p.sz >= 4 && (top == null || p.y + p.sy > top.y + top.sy)) top = p;
            if (top == null) return null;
            foreach (var p in ps) if (p != top && (p.shape == "gable" || p.shape == "hip" || p.shape == "hanok" || p.shape == "prism" || p.shape == "vault") && p.y + p.sy > top.y + top.sy - 0.1) return null;
            return top;
        }

        /// <summary>
        /// Things standing on a flat roof (tanks, jars, stair huts) are pulled back inside its edge, so none hangs over the side.
        /// Done on copies: the parts list is cached per building.
        /// </summary>
        static List<Part> ClampRoof(List<Part> ps)
        {
            var top = FlatTop(ps);
            if (top == null) return ps;
            double cs = Math.Cos(top.rot), ss = Math.Sin(top.rot), ry = top.y + top.sy, hx = top.sx / 2 - 0.3, hz = top.sz / 2 - 0.3;
            List<Part> o = null;
            for (int k = 0; k < ps.Count; k++)
            {
                var p = ps[k];
                if (p == top || p.shape == "tree" || p.shape == "neon" || p.y < ry - 0.15 || p.y > ry + 3) continue;
                double dx = p.x - top.x, dz = p.z - top.z, lx = dx * cs - dz * ss, lz = dx * ss + dz * cs;
                double ex = Math.Max(p.sx, p.sz) / 2, ez = ex;
                if (Math.Abs(Math.Sin(p.rot - top.rot)) < 0.01) { ex = p.sx / 2; ez = p.sz / 2; }
                double nx = ex >= hx ? 0 : Math.Max(-hx + ex, Math.Min(hx - ex, lx)), nz = ez >= hz ? 0 : Math.Max(-hz + ez, Math.Min(hz - ez, lz));
                if (Math.Abs(nx - lx) < 1e-3 && Math.Abs(nz - lz) < 1e-3) continue;
                o ??= new List<Part>(ps);
                var c = Copy(p); c.x = top.x + nx * cs + nz * ss; c.z = top.z - nx * ss + nz * cs;
                o[k] = c;
            }
            return o ?? ps;
        }

        /// <summary>
        /// The plain stand-ins buildings put on their flat roofs (a cylinder for a tank, a box for a stair hut or an outdoor
        /// unit) drawn as the detailed Blender models instead, same place, size and colour. Done on copies.
        /// </summary>
        static bool BlueIsh(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length < 7) return false;
            int r = Convert.ToInt32(hex.Substring(1, 2), 16), g = Convert.ToInt32(hex.Substring(3, 2), 16), bl = Convert.ToInt32(hex.Substring(5, 2), 16);
            return bl > r + 30 && bl > g;
        }

        static List<Part> SwapRoofProps(Building b, List<Part> ps)
        {
            var top = FlatTop(ps);
            if (top == null) return ps;
            double ry = top.y + top.sy;
            List<Part> o = null;
            for (int k = 0; k < ps.Count; k++)
            {
                var p = ps[k];
                if (p == top || p.y < ry - 0.4 || p.y > ry + 0.6) continue; // some stand a little into a thin roof slab
                string to = null;
                if (p.shape == "cyl" && p.sx >= 1.2 && p.sx <= 3.4 && p.sy <= 3.2) to = BlueIsh(p.color) ? "roof_tank" : "roof_drum"; // the blue ones are panel tanks
                else if (p.shape == "box" && p.sx * p.sz <= 1.3 && p.sy <= 1.2 && p.sy >= 0.4) to = "roof_ac";
                else if (p.shape == "box" && p.sx * p.sz >= 2.5 && p.sx * p.sz <= 12 && p.sy >= 1.8 && p.sy <= 3.4) to = "roof_hut";
                if (to == null || ModelBank.Get(to) == null) continue;
                o ??= new List<Part>(ps);
                var c = Copy(p); c.shape = to;
                if (to == "roof_tank") c.sy = Math.Max(c.sy, c.sx * 0.95); // panel tanks are about as tall as wide
                o[k] = c;
            }
            return o ?? ps;
        }

        /// <summary>
        /// 실사: the tallest flat roof gets what real roofs carry: a low parapet round the edge, air-conditioner units, a stair hut
        /// and a water tank on taller blocks unless it already has them. Nothing new goes where something already stands, nor
        /// over the edge. Placed the same way every time from the building's id.
        /// </summary>
        static List<Part> WithRoofKit(Building b, List<Part> ps)
        {
            var top = FlatTop(ps);
            if (top == null) return ps;
            var o = new List<Part>(ps);
            double cs = Math.Cos(top.rot), ss = Math.Sin(top.rot), y = top.y + top.sy;
            double hx = top.sx / 2, hz = top.sz / 2, t = 0.18;
            var rng = new System.Random(b.id * 7919 + 1);
            // What already stands on the roof, as rectangles in the roof's own frame.
            var taken = new List<(double x, double z, double ex, double ez)>();
            bool hasTank = false, hasHut = false;
            foreach (var p in ps)
            {
                if (p == top || p.shape == "tree" || p.y < y - 0.15 || p.y > y + 3) continue;
                double dx = p.x - top.x, dz = p.z - top.z;
                double e = Math.Max(p.sx, p.sz) / 2;
                taken.Add((dx * cs - dz * ss, dx * ss + dz * cs, e, e));
                if (p.shape == "cyl" || p.shape == "roof_tank" || p.shape == "roof_drum") hasTank = true;
                if ((p.shape == "box" && p.sx * p.sz >= 2.5) || p.shape == "roof_hut") hasHut = true;
            }
            bool Free(double lx, double lz, double ex, double ez)
            {
                if (Math.Abs(lx) + ex > hx - t - 0.25 || Math.Abs(lz) + ez > hz - t - 0.25) return false;
                foreach (var r in taken) if (Math.Abs(lx - r.x) < ex + r.ex + 0.25 && Math.Abs(lz - r.z) < ez + r.ez + 0.25) return false;
                return true;
            }
            void put(string shape, double lx, double lz, double sx, double sy, double sz, string colour)
            {
                o.Add(new Part { shape = shape, x = top.x + lx * cs + lz * ss, y = y, z = top.z - lx * ss + lz * cs, sx = sx, sy = sy, sz = sz, rot = top.rot, color = colour, style = 5 });
                taken.Add((lx, lz, sx / 2, sz / 2));
            }
            // Parapet (it runs along the edge, so it isn't checked against the rest).
            o.Add(new Part { shape = "box", x = top.x + (hz - t / 2) * ss, y = y, z = top.z + (hz - t / 2) * cs, sx = top.sx, sy = 0.5, sz = t, rot = top.rot, color = top.color, style = 5 });
            o.Add(new Part { shape = "box", x = top.x - (hz - t / 2) * ss, y = y, z = top.z - (hz - t / 2) * cs, sx = top.sx, sy = 0.5, sz = t, rot = top.rot, color = top.color, style = 5 });
            o.Add(new Part { shape = "box", x = top.x + (hx - t / 2) * cs, y = y, z = top.z - (hx - t / 2) * ss, sx = t, sy = 0.5, sz = top.sz - 2 * t, rot = top.rot, color = top.color, style = 5 });
            o.Add(new Part { shape = "box", x = top.x - (hx - t / 2) * cs, y = y, z = top.z + (hx - t / 2) * ss, sx = t, sy = 0.5, sz = top.sz - 2 * t, rot = top.rot, color = top.color, style = 5 });
            // The props are Blender models (tools/blender/models/roof.py); sizes are their real ones in metres.
            if (top.sy > 7 && !hasHut && Free(hx - 1.6, -hz + 1.5, 1.25, 1.3)) put("roof_hut", hx - 1.6, -hz + 1.5, 2.45, 2.47, 2.58, top.color);
            if (top.sy > 12 && !hasTank && Free(-hx + 1.6, hz - 1.6, 1.0, 1.0))
            {
                if (rng.NextDouble() < 0.6) put("roof_tank", -hx + 1.6, hz - 1.6, 1.9, 1.9, 1.95, "#4f86c6"); // FRP panel tanks, mostly blue
                else put("roof_drum", -hx + 1.6, hz - 1.6, 1.66, 2.0, 1.66, "#d4d7da");
            }
            if (top.sy > 24 && Free(hx - 1.2, hz - 1.2, 0.45, 0.45)) put("roof_antenna", hx - 1.2, hz - 1.2, 0.9, 3.0, 0.9, "#a7adb3");
            int units = Math.Min(6, 1 + (int)(top.sx * top.sz / 40));
            for (int i = 0, tries = 0; i < units && tries < 40; tries++)
            {
                double lx = (rng.NextDouble() - 0.5) * (top.sx - 2.4), lz = (rng.NextDouble() - 0.5) * (top.sz - 2.4);
                if (!Free(lx, lz, 0.5, 0.4)) continue;
                put("roof_ac", lx, lz, 1.02, 0.73, 0.8, "#c3c7cb");
                i++;
            }
            return o;
        }

        /// <summary>실사: apartment blocks get a real slab at every floor on their long faces, so balconies stand out in 3D.</summary>
        static List<Part> WithLedges(List<Part> ps)
        {
            List<Part> o = null;
            foreach (var p in ps)
            {
                if (p.shape != "box" || (p.style != BuildingParts.S_APT && p.style != BuildingParts.S_SLAB) || p.sy < 6 || p.sx < 4) continue;
                o ??= new List<Part>(ps);
                double cs = Math.Cos(p.rot), ss = Math.Sin(p.rot), d = p.style == BuildingParts.S_SLAB ? 0.55 : 0.35;
                foreach (int side in new[] { -1, 1 })
                {
                    double lz = side * (p.sz / 2 + d / 2);
                    for (double y = p.y + 3; y < p.y + p.sy - 1; y += 3)
                        o.Add(new Part { shape = "box", x = p.x + lz * ss, y = y - 0.12, z = p.z + lz * cs, sx = p.sx - 0.4, sy = 0.14, sz = d, rot = p.rot, color = "#d9d6cf", style = BuildingParts.S_PLAIN });
                }
            }
            return o ?? ps;
        }

        void Flush(Layer L, string name)
        {
            foreach (var kv in L.batches)
            {
                var bt = kv.Value;
                if (bt.mesh == null)
                {
                    bt.mesh = new Mesh { name = name + "-" + kv.Key, indexFormat = IndexFormat.UInt32 };
                    bt.mesh.MarkDynamic();
                    bt.go = new GameObject(name + "-" + kv.Key);
                    bt.go.transform.SetParent(root.transform, false);
                    bt.go.AddComponent<MeshFilter>().sharedMesh = bt.mesh;
                    var r = bt.go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = MatOf(kv.Key);
                    r.shadowCastingMode = kv.Key == "neon" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                var m = bt.mesh;
                m.Clear();
                m.SetVertices(bt.v); m.SetNormals(bt.n); m.SetColors(bt.c);
                if (kv.Key == "box") { m.SetUVs(1, bt.u1); m.SetUVs(2, bt.u2); m.SetUVs(3, bt.u3); }
                int nv = bt.v.Count;
                if (seq.Length < nv) { seq = new int[Math.Max(nv, seq.Length * 2)]; for (int i = 0; i < seq.Length; i++) seq[i] = i; }
                m.SetIndices(seq, 0, nv, MeshTopology.Triangles, 0);
                m.RecalculateBounds();
                bt.go.SetActive(bt.v.Count > 0);
            }
        }

        /// <summary>Unit shapes in the web's frame (three.js geometry), placed per part and mirrored into Unity.</summary>
        static class Geo
        {
            // Each shape: triangles as (a, b, c) web-space points on a unit footprint, base at y 0, counter-clockwise from outside.
            static readonly Dictionary<string, Vector3[]> SH = new Dictionary<string, Vector3[]>();
            static readonly Dictionary<string, Vector3[]> SN = new Dictionary<string, Vector3[]>(); // smooth normals, when the shape has them

            static Geo()
            {
                SH["box"] = Box(); SH["neon"] = SH["box"];
                SH["prism"] = Flat(new float[] {
                    -0.5f, 0, 0.5f, 0.5f, 0, 0.5f, 0.5f, 1, 0.5f, -0.5f, 0, 0.5f, 0.5f, 1, 0.5f, -0.5f, 1, 0.5f,
                    -0.5f, 0, -0.5f, -0.5f, 1, 0.5f, 0.5f, 1, 0.5f, -0.5f, 0, -0.5f, 0.5f, 1, 0.5f, 0.5f, 0, -0.5f,
                    0.5f, 0, -0.5f, 0.5f, 1, 0.5f, 0.5f, 0, 0.5f,
                    -0.5f, 0, -0.5f, -0.5f, 0, 0.5f, -0.5f, 1, 0.5f });
                SH["gable"] = Flat(new float[] {
                    -0.5f, 0, 0.5f, 0.5f, 0, 0.5f, 0.5f, 1, 0, -0.5f, 0, 0.5f, 0.5f, 1, 0, -0.5f, 1, 0,
                    0.5f, 0, -0.5f, -0.5f, 0, -0.5f, -0.5f, 1, 0, 0.5f, 0, -0.5f, -0.5f, 1, 0, 0.5f, 1, 0,
                    0.5f, 0, 0.5f, 0.5f, 0, -0.5f, 0.5f, 1, 0,
                    -0.5f, 0, -0.5f, -0.5f, 0, 0.5f, -0.5f, 1, 0 });
                SH["cyl"] = Cyl(0.5f, 0.5f, 12, true, 0, Mathf.PI * 2, out _);
                SH["cone"] = Cyl(0.32f, 0.5f, 14, false, 0, Mathf.PI * 2, out var cn);
                SN["cone"] = cn;
                // Half a cylinder lying along x, flat side down, twice as tall: rotateZ(π/2) then scale y 2.
                var vault = Cyl(0.5f, 0.5f, 14, true, 0, Mathf.PI, out _, -0.5f);
                for (int i = 0; i < vault.Length; i++) { var p = vault[i]; vault[i] = new Vector3(-p.y, p.x * 2, p.z); }
                SH["vault"] = vault;
                SH["hip"] = Hip();
                SH["tree"] = Ico();
                SH["treeR"] = LumpyTree();
                SH["hanok"] = Hanok();
                // Made in Blender (tools/blender/models/roof.py): unit footprint, with their own shading per corner.
                foreach (var name in new[] { "roof_tank", "roof_drum", "roof_ac", "roof_hut", "roof_antenna" })
                {
                    var m = ModelBank.Get(name);
                    if (m == null) continue;
                    SH[name] = m.pos; SHADE[name] = m.col;
                }
            }
            static readonly Dictionary<string, Color[]> SHADE = new Dictionary<string, Color[]>();

            static Vector3[] Flat(float[] a)
            {
                var o = new Vector3[a.Length / 3];
                for (int i = 0; i < o.Length; i++) o[i] = new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
                return o;
            }

            static Vector3[] Box()
            {
                var t = new List<Vector3>();
                void q(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
                Vector3 P(float x, float y, float z) => new Vector3(x * 0.5f, y, z * 0.5f);
                q(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));     // top (+y)
                q(P(-1, 0, -1), P(1, 0, -1), P(1, 0, 1), P(-1, 0, 1));     // bottom
                q(P(-1, 0, 1), P(1, 0, 1), P(1, 1, 1), P(-1, 1, 1));       // +z
                q(P(1, 0, -1), P(-1, 0, -1), P(-1, 1, -1), P(1, 1, -1));   // -z
                q(P(1, 0, 1), P(1, 0, -1), P(1, 1, -1), P(1, 1, 1));       // +x
                q(P(-1, 0, -1), P(-1, 0, 1), P(-1, 1, 1), P(-1, 1, -1));   // -x
                return Orient(t.ToArray(), new Vector3(0, 0.5f, 0));
            }

            /// <summary>three.js CylinderGeometry(rt, rb, 1, seg, 1, !caps, θ0, θlen), moved up half a unit (y0 = 0) or centred (y0 = -0.5).</summary>
            static Vector3[] Cyl(float rt, float rb, int seg, bool caps, float th0, float thl, out Vector3[] normals, float y0 = 0)
            {
                var t = new List<Vector3>(); var n = new List<Vector3>();
                float slope = rb - rt;
                Vector3 at(float r, float y, int i) { float a = th0 + i * thl / seg; return new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a)); }
                Vector3 nm(int i) { float a = th0 + i * thl / seg; return new Vector3(Mathf.Sin(a), slope, Mathf.Cos(a)).normalized; }
                float yt = y0 + 1, yb = y0;
                for (int i = 0; i < seg; i++)
                {
                    Vector3 a = at(rt, yt, i), b = at(rb, yb, i), c = at(rb, yb, i + 1), d = at(rt, yt, i + 1);
                    t.Add(a); t.Add(b); t.Add(d); n.Add(nm(i)); n.Add(nm(i)); n.Add(nm(i + 1));
                    t.Add(b); t.Add(c); t.Add(d); n.Add(nm(i)); n.Add(nm(i + 1)); n.Add(nm(i + 1));
                    if (caps)
                    {
                        t.Add(new Vector3(0, yt, 0)); t.Add(at(rt, yt, i)); t.Add(at(rt, yt, i + 1)); n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up);
                        t.Add(new Vector3(0, yb, 0)); t.Add(at(rb, yb, i + 1)); t.Add(at(rb, yb, i)); n.Add(Vector3.down); n.Add(Vector3.down); n.Add(Vector3.down);
                    }
                }
                normals = n.ToArray();
                return Orient(t.ToArray(), new Vector3(0, y0 + 0.5f, 0), normals);
            }

            static Vector3[] Hip()
            {
                // ConeGeometry(√½, 1, 4) turned 45°: a square pyramid on the unit footprint, with its base.
                float r = Mathf.Sqrt(0.5f);
                var t = new List<Vector3>();
                for (int i = 0; i < 4; i++)
                {
                    float a0 = Mathf.PI / 4 + i * Mathf.PI / 2, a1 = a0 + Mathf.PI / 2;
                    var p0 = new Vector3(r * Mathf.Sin(a0), 0, r * Mathf.Cos(a0)); var p1 = new Vector3(r * Mathf.Sin(a1), 0, r * Mathf.Cos(a1));
                    t.Add(new Vector3(0, 1, 0)); t.Add(p0); t.Add(p1);
                    t.Add(Vector3.zero); t.Add(p1); t.Add(p0);
                }
                return Orient(t.ToArray(), new Vector3(0, 0.3f, 0));
            }

            /// <summary>실사: a crown of several lumps in the same unit box as the plain ball.</summary>
            static Vector3[] LumpyTree()
            {
                var all = new List<Vector3>();
                var rng = new System.Random(11);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 2.4f, rad = i == 0 ? 0 : 0.2f;
                    var c = new Vector3(Mathf.Cos(a) * rad, i == 0 ? 0.52f : 0.42f + 0.22f * (float)rng.NextDouble(), Mathf.Sin(a) * rad);
                    var sh = new MeshKit.Shape().Blob(i == 0 ? 0.36f : 0.24f, c, Color.white, Vector3.one, i, 0.3f);
                    all.AddRange(Orient(sh.v.ToArray(), c));
                }
                return all.ToArray();
            }

            static Vector3[] Ico()
            {
                float s = (1 + Mathf.Sqrt(5)) / 2;
                var p = new[] { new Vector3(-1, s, 0), new Vector3(1, s, 0), new Vector3(-1, -s, 0), new Vector3(1, -s, 0), new Vector3(0, -1, s), new Vector3(0, 1, s), new Vector3(0, -1, -s), new Vector3(0, 1, -s), new Vector3(s, 0, -1), new Vector3(s, 0, 1), new Vector3(-s, 0, -1), new Vector3(-s, 0, 1) };
                int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                var t = new Vector3[f.Length];
                for (int i = 0; i < f.Length; i++) t[i] = p[f[i]].normalized * 0.5f + new Vector3(0, 0.5f, 0);
                return Orient(t, new Vector3(0, 0.5f, 0));
            }

            /// <summary>팔작지붕, simplified: sagging slopes, a ridge rising to its ends, eaves sweeping up at the corners.</summary>
            static Vector3[] Hanok()
            {
                const float RL = 0.34f;
                float lift(float u) => 0.22f * Mathf.Pow(Mathf.Min(1, Mathf.Abs(u) * 2), 3);
                Vector3 ridge(float x) => new Vector3(x, 1 + 0.07f * Mathf.Pow(Mathf.Abs(x) / RL, 2), 0);
                Vector3 slope(Vector3 a, Vector3 b, float t) { var p = Vector3.Lerp(a, b, t); p.y = a.y + (b.y - a.y) * Mathf.Pow(t, 1.5f); return p; }
                var tris = new List<Vector3>();
                void quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
                const int NS = 4, NT = 2, NE = 2;
                foreach (int sz in new[] { -1, 1 }) for (int i = 0; i < NS; i++) for (int j = 0; j < NT; j++)
                {
                    Vector3 P(int ii, int jj) { float u = -0.5f + (float)ii / NS; return slope(new Vector3(u, lift(u), sz * 0.5f), ridge(u * RL / 0.5f), (float)jj / NT); }
                    quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
                }
                foreach (int sx in new[] { -1, 1 }) for (int i = 0; i < NE; i++) for (int j = 0; j < NT; j++)
                {
                    Vector3 P(int ii, int jj) { float wv = -0.5f + (float)ii / NE; return slope(new Vector3(sx * 0.5f, lift(wv), wv), ridge(sx * RL), (float)jj / NT); }
                    quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
                }
                var o = new List<Vector3>();
                for (int k = 0; k < tris.Count; k += 3)
                {
                    Vector3 a = tris[k], b = tris[k + 1], c = tris[k + 2];
                    var nn = Vector3.Cross(b - a, c - a); // right-handed cross of web points
                    if (nn.sqrMagnitude < 1e-12f) continue;
                    if (nn.y < 0) { var tmp = b; b = c; c = tmp; }
                    o.Add(a); o.Add(b); o.Add(c);
                }
                return o.ToArray();
            }

            /// <summary>Turn each triangle so it winds counter-clockwise seen from outside (from the centre point).</summary>
            static Vector3[] Orient(Vector3[] t, Vector3 centre, Vector3[] normals = null)
            {
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    var nn = Vector3.Cross(t[k + 1] - t[k], t[k + 2] - t[k]);
                    var mid = (t[k] + t[k + 1] + t[k + 2]) / 3 - centre;
                    if (Vector3.Dot(nn, mid) < 0)
                    {
                        var tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp;
                        if (normals != null) { var tn = normals[k + 1]; normals[k + 1] = normals[k + 2]; normals[k + 2] = tn; }
                    }
                }
                return t;
            }

            public static Color Colour(string hex) => C(hex);

            /// <summary>A shape as a Unity mesh, white, flat-shaded: for drawing it many times with a tint.</summary>
            public static Mesh ToMesh(string shape)
            {
                var t = SH[shape];
                var v = new Vector3[t.Length]; var n = new Vector3[t.Length]; var c = new Color[t.Length]; var idx = new int[t.Length];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    // Mirror z, so swap two corners to keep each face looking out.
                    Vector3 a = M(t[k]), b2 = M(t[k + 2]), d = M(t[k + 1]);
                    Vector3 fn = Vector3.Cross(b2 - a, d - a).normalized;
                    v[k] = a; v[k + 1] = b2; v[k + 2] = d;
                    for (int j = 0; j < 3; j++) { n[k + j] = fn; c[k + j] = Color.white; idx[k + j] = k + j; }
                }
                var mesh = new Mesh { name = shape }; mesh.vertices = v; mesh.normals = n; mesh.colors = c; mesh.triangles = idx; mesh.RecalculateBounds();
                return mesh;
                static Vector3 M(Vector3 q) => new Vector3(q.x, q.y, -q.z);
            }

            static readonly Dictionary<string, Color> colours = new Dictionary<string, Color>();
            static Color C(string hex) { if (!colours.TryGetValue(hex, out var c)) { c = MeshKit.Lin(hex); colours[hex] = c; } return c; }

            public static void Add(Batch bt, Part p, Building b, double g, double bas)
            {
                var tri = SH[p.shape == "tree" && Real ? "treeR" : p.shape];
                SN.TryGetValue(p.shape, out var sn);
                SHADE.TryGetValue(p.shape, out var shade);
                float cs = (float)Math.Cos(p.rot), ss = (float)Math.Sin(p.rot);
                float sx = (float)p.sx, sy = (float)(p.sy * g), sz = (float)p.sz;
                float px = (float)p.x, py = (float)(p.y * g + bas), pz = (float)p.z;
                // three.js: rotation about +y, x' = x cos + z sin, z' = -x sin + z cos; then mirror z for Unity.
                Vector3 W(Vector3 q) { float x = q.x * sx, y = q.y * sy, z = q.z * sz; return new Vector3(px + x * cs + z * ss, py + y, -(pz - x * ss + z * cs)); }
                Vector3 WN(Vector3 q) { float x = q.x / sx, y = q.y / Mathf.Max(1e-4f, sy), z = q.z / sz; return new Vector3(x * cs + z * ss, y, -(-x * ss + z * cs)).normalized; }
                Color col = C(p.color);
                if (p.shape == "neon") col *= C("#c0392b");
                bool box = p.shape == "box";
                Vector4 u1 = default, u2 = default;
                if (box)
                {
                    u1 = new Vector4(p.style, (float)b.look, b.powered ? 1 : 0, b.abandoned ? 1 : 0);
                    var sc = C(p.sign ?? "#888888");
                    u2 = new Vector4(sc.r, sc.g, sc.b, 0);
                }
                float top = py + sy;
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    // Mirroring flips the winding: emit a, c, b.
                    Vector3 a = W(tri[k]), c2 = W(tri[k + 1]), d = W(tri[k + 2]);
                    Vector3 fn = Vector3.Cross(d - a, c2 - a).normalized;
                    Vector3 ln = box ? Vector3.Cross(tri[k + 1] - tri[k], tri[k + 2] - tri[k]).normalized : default;
                    for (int j = 0; j < 3; j++)
                    {
                        int o = j == 0 ? k : j == 1 ? k + 2 : k + 1; // corners a, d, c2 (no arrays: this runs for every triangle)
                        bt.v.Add(j == 0 ? a : j == 1 ? d : c2);
                        bt.n.Add(sn != null ? WN(sn[o]) : fn);
                        bt.c.Add(shade != null ? col * shade[o] : col);
                        if (box)
                        {
                            var lq = tri[o];
                            // ln: the local face normal; its x is ±1 on the end walls.
                            bt.u1.Add(u1); bt.u2.Add(new Vector4(u2.x, u2.y, u2.z, Mathf.Abs(ln.x) > 0.5f ? -Mathf.Sign(ln.x) * lq.z * sz : Mathf.Sign(ln.z) * lq.x * sx)); // w: metres across the wall from its middle
                            bt.u3.Add(new Vector4(lq.y, sy, ln.x, top));
                        }
                    }
                }
            }
        }
    }
}
