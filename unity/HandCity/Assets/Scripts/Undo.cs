// 되돌리기: 행동 전 세상을 JSON으로 찍어 둠. 되돌려도 지난 달 결산(세금·유지비)은 그대로 남음
// (2026-12-18 검토: 결산 뒤 되돌리면 돈만 옛값으로 가서 유지비를 지울 수 있었음).
using System.Collections.Generic;

namespace HandCity
{
    public class UndoStack
    {
        readonly List<(string json, long settled)> list = new();
        public long Settled;          // 지금까지 결산으로 들고 난 돈 합
        public int Count => list.Count;

        public void Push(World w) { list.Add((w.ToJson(), Settled)); if (list.Count > 25) list.RemoveAt(0); }

        /// <summary>마지막 찍어 둔 때로 되돌림 (날짜는 그대로, 그 뒤 결산은 돈에 남김).</summary>
        public bool Pop(World w)
        {
            if (list.Count == 0) return false;
            var (json, settled) = list[^1]; list.RemoveAt(list.Count - 1);
            var o = World.FromJson(json);
            w.Roads = o.Roads; w.Blds = o.Blds; w.Trees = o.Trees; System.Array.Copy(o.Paint, w.Paint, w.Paint.Length);
            w.Money = o.Money + (Settled - settled); w.NextId = o.NextId;
            return true;
        }
    }
}
