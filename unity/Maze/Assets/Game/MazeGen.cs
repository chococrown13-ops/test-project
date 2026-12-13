// 미로 만들기: 칸 격자(홀수 크기)에 길을 파는 방식(되돌아가며 파기). 벽 = true.
// 출구는 시작점에서 가장 먼 칸, 보물 상자와 몬스터는 막다른 길이나 빈 칸에 놓음.
using System;
using System.Collections.Generic;

namespace MazeProto
{
    public sealed class MazeGen
    {
        public readonly int W, H;
        public readonly bool[,] Wall;
        public (int x, int y) Start, Exit;
        public readonly List<(int x, int y)> Chests = new(), Monsters = new();
        readonly Random rng;

        public static readonly (int dx, int dy)[] Dirs = { (0, 1), (1, 0), (0, -1), (-1, 0) };   // 북, 동, 남, 서 (y가 북쪽으로 +)

        public MazeGen(int cells, int seed, int chests, int monsters)
        {
            W = H = cells * 2 + 1; Wall = new bool[W, H]; rng = new Random(seed);
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) Wall[x, y] = true;
            Carve(1, 1);
            // 막다른 길만 있으면 답답하니 벽 몇 개를 더 뚫어 고리를 만듦 (도망갈 길)
            for (int k = 0; k < cells; k++)
            {
                int x = 1 + rng.Next(W - 2), y = 1 + rng.Next(H - 2);
                if (Wall[x, y] && ((x % 2 == 0 && y % 2 == 1) || (x % 2 == 1 && y % 2 == 0))) Wall[x, y] = false;
            }
            Start = (1, 1);
            var dist = Bfs(Start);
            int best = -1;
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (dist[x, y] > best) { best = dist[x, y]; Exit = (x, y); }
            // 막다른 길에 상자, 시작에서 적당히 떨어진 칸에 몬스터
            var ends = new List<(int, int)>(); var open = new List<(int, int)>();
            for (int x = 1; x < W - 1; x++) for (int y = 1; y < H - 1; y++)
            {
                if (Wall[x, y] || (x, y) == Start || (x, y) == Exit) continue;
                int n = 0; foreach (var d in Dirs) if (!Wall[x + d.dx, y + d.dy]) n++;
                if (n == 1) ends.Add((x, y));
                if (dist[x, y] >= 6) open.Add((x, y));
            }
            Shuffle(ends); Shuffle(open);
            for (int i = 0; i < Math.Min(chests, ends.Count); i++) Chests.Add(ends[i]);
            foreach (var c in open) { if (Monsters.Count >= monsters) break; if (!Chests.Contains(c) && Monsters.TrueForAll(m => Math.Abs(m.x - c.Item1) + Math.Abs(m.y - c.Item2) > 4)) Monsters.Add(c); }
        }

        void Carve(int sx, int sy)
        {
            var stack = new Stack<(int x, int y)>(); stack.Push((sx, sy)); Wall[sx, sy] = false;
            while (stack.Count > 0)
            {
                var (x, y) = stack.Peek();
                var opts = new List<(int, int)>();
                foreach (var d in Dirs) { int nx = x + d.dx * 2, ny = y + d.dy * 2; if (nx > 0 && ny > 0 && nx < W - 1 && ny < H - 1 && Wall[nx, ny]) opts.Add((d.dx, d.dy)); }
                if (opts.Count == 0) { stack.Pop(); continue; }
                var (ox, oy) = opts[rng.Next(opts.Count)];
                Wall[x + ox, y + oy] = false; Wall[x + ox * 2, y + oy * 2] = false; stack.Push((x + ox * 2, y + oy * 2));
            }
        }

        public int[,] Bfs((int x, int y) from)
        {
            var d = new int[W, H]; for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) d[x, y] = -1;
            var q = new Queue<(int x, int y)>(); q.Enqueue(from); d[from.x, from.y] = 0;
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var dd in Dirs) { int nx = x + dd.dx, ny = y + dd.dy; if (!Wall[nx, ny] && d[nx, ny] < 0) { d[nx, ny] = d[x, y] + 1; q.Enqueue((nx, ny)); } }
            }
            return d;
        }

        /// <summary>from에서 to로 가는 첫 한 칸 (길이 없으면 제자리).</summary>
        public (int x, int y) StepToward((int x, int y) from, (int x, int y) to)
        {
            var d = Bfs(to); var best = from; int bd = d[from.x, from.y];
            foreach (var dd in Dirs) { int nx = from.x + dd.dx, ny = from.y + dd.dy; if (!Wall[nx, ny] && d[nx, ny] >= 0 && d[nx, ny] < bd) { bd = d[nx, ny]; best = (nx, ny); } }
            return best;
        }

        void Shuffle<T>(List<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
    }
}
