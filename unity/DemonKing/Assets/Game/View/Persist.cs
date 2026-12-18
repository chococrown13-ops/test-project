// 저장: 브라우저(PlayerPrefs = IndexedDB, CrazyGames에서는 SDK Data: Portal)에 이야기 진행, 동료 레벨·기술, 파티, 인장, 본 장면을 JSON으로.
using System;
using System.Collections.Generic;
using System.Linq;
using DemonKing.Logic;
using UnityEngine;

namespace DemonKing.View
{
    public static class Persist
    {
        const string Key = "demonking.save.v1";

        [Serializable] class Mate { public string id; public int level, xp, star = 1, memory, weaponRank, weaponPlus, charmRank, charmPlus; public bool evolved; public string chosen = ""; public List<string> skills = new(), forgotten = new(), pending = new(); }
        [Serializable] class Dto
        {
            public int ver, stage, shards; public bool hasSeal, hasSeal2; public int sealKind, sealValue, seal2Kind, seal2Value;
            public long gold; public int gems = 300, pity; public double idleSince = -1;
            public List<string> joined = new(), seen = new(); public List<int> party = new(); public List<Mate> mates = new();
            public long dungeonDay = -1, shopDay = -1; public int dungeonRuns, shopBought, potions; public int[] caveRuns = new int[3];
            public List<string> shardIds = new(); public List<int> shardCounts = new(); public int[] facility = new int[4]; public int[] cells; public int tower;
        }

        public static void Save(Save s, HashSet<string> seen)
        {
            try
            {
                var d = new Dto { ver = 3, gold = s.Gold, gems = s.Gems, pity = s.Pity, idleSince = s.IdleSince, stage = s.Stage, shards = s.KingShards, hasSeal = s.Seal.HasValue, joined = s.Joined.ToList(), seen = seen.ToList(), party = s.Party.ToList() };
                if (s.Seal.HasValue) { d.sealKind = s.Seal.Value.Kind; d.sealValue = s.Seal.Value.Value; }
                if (s.Seal2.HasValue) { d.hasSeal2 = true; d.seal2Kind = s.Seal2.Value.Kind; d.seal2Value = s.Seal2.Value.Value; }
                foreach (var c in s.Roster)
                    d.mates.Add(new Mate { id = c.Def.Id, level = c.Level, xp = c.Xp, star = c.Star, memory = c.Memory, evolved = c.Evolved, chosen = c.Chosen ?? "", weaponRank = c.GearRank[0], weaponPlus = c.GearPlus[0], charmRank = c.GearRank[1], charmPlus = c.GearPlus[1], skills = c.Skills.ToList(), forgotten = c.Forgotten.ToList(), pending = c.Pending.ToList() });
                d.dungeonDay = s.DungeonDay; d.caveRuns = s.DungeonRuns.ToArray(); d.shopDay = s.ShopDay; d.shopBought = s.ShopBought; d.potions = s.XpPotions; d.facility = s.Facility.ToArray(); d.cells = s.Cell.ToArray(); d.tower = s.Tower;
                foreach (var kv in s.GearShards) { d.shardIds.Add(kv.Key); d.shardCounts.Add(kv.Value); }
                Portal.SetString(Key, JsonUtility.ToJson(d));
            }
            catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); }
        }

        /// <summary>Fills s and seen from the stored game; false when there is none (or it can't be read).</summary>
        public static bool Load(Save s, HashSet<string> seen)
        {
            try
            {
                var json = Portal.GetString(Key);
                if (string.IsNullOrEmpty(json)) return false;
                var d = JsonUtility.FromJson<Dto>(json);
                s.Stage = d.ver >= 2 || d.stage <= Data.TutorialStages ? d.stage : Math.Min(Data.Stages.Length, Data.TutorialStages + (d.stage - Data.TutorialStages) * 5);   // 옛 저장(장마다 3스테이지) → 장마다 15
                s.KingShards = d.shards; s.Gold = d.gold; s.Gems = d.gems; s.Pity = d.pity; s.IdleSince = d.idleSince;
                s.Seal = !d.hasSeal ? null : d.sealKind == 0 ? new Tag((Race)d.sealValue) : d.sealKind == 1 ? new Tag((Job)d.sealValue) : new Tag((Shard)d.sealValue);
                s.Seal2 = !d.hasSeal2 ? null : d.seal2Kind == 0 ? new Tag((Race)d.seal2Value) : d.seal2Kind == 1 ? new Tag((Job)d.seal2Value) : new Tag((Shard)d.seal2Value);
                s.FixSeal();   // 인장은 한 칸, 되찾은 조각만
                s.Joined.Clear(); foreach (var j in d.joined) s.Joined.Add(j);
                for (int k = 0; k < Logic.Save.Slots; k++) s.Party[k] = k < d.party.Count && d.party[k] < s.Roster.Count ? d.party[k] : -1;
                if (d.cells != null && d.cells.Length == Logic.Save.Slots && d.cells.Where((c, k) => s.Party[k] >= 0).Distinct().Count() == s.PartyCount && d.cells.All(c => c >= 0 && c < Logic.Save.Cells)) for (int k = 0; k < Logic.Save.Slots; k++) s.Cell[k] = d.cells[k];   // 옛 저장은 기본 칸 (앞 2, 뒤 3)
                foreach (var m in d.mates)
                {
                    var c = s.Roster.FirstOrDefault(x => x.Def.Id == m.id); if (c == null) continue;
                    c.Level = m.level; c.Xp = m.xp; c.Star = Math.Max(1, m.star); c.Memory = m.memory; c.Evolved = m.evolved; c.Chosen = string.IsNullOrEmpty(m.chosen) ? null : m.chosen; c.GearRank[0] = Math.Clamp(m.weaponRank, 0, Data.GearMaxRank); c.GearPlus[0] = m.weaponPlus; c.GearRank[1] = Math.Clamp(m.charmRank, 0, Data.GearMaxRank); c.GearPlus[1] = m.charmPlus;
                    c.Skills.Clear(); c.Skills.AddRange(m.skills.Where(Data.Skills.ContainsKey));
                    c.Forgotten.Clear(); foreach (var f in m.forgotten) c.Forgotten.Add(f);
                    if (d.ver < 3)
                    {   // 고유 궁극기는 이제 기술 칸이 아니라 전용 무기로 열림: 칸에서 빼고, 비면 Lv 1 기본 기술을 돌려줌
                        c.Skills.Remove(c.Def.Ultimate.Id); c.Forgotten.Remove(c.Def.Ultimate.Id);
                        foreach (var (lv, id) in c.Def.Learnset)
                            if (lv <= c.Level && c.Skills.Count < Companion.Slots && !c.Skills.Contains(id)) { c.Skills.Add(id); c.Forgotten.Remove(id); }
                    }
                    c.Pending.Clear(); foreach (var p in m.pending) c.Pending.Enqueue(p);
                    var trait = "t_" + c.Def.Id;   // 고유 특성 전 저장: Lv 1 패시브 → 고유 특성
                    if (Data.Skills.ContainsKey(trait) && !c.Skills.Contains(trait))
                    {
                        int at = Data.OldFirstPassive.TryGetValue(c.Def.Id, out var old) ? c.Skills.IndexOf(old) : -1;
                        if (at >= 0) { c.Skills[at] = trait; if (c.Chosen == old) c.Chosen = null; }
                        else if (c.Skills.Count < Companion.Slots) c.Skills.Add(trait);
                        else c.Forgotten.Add(trait);   // 칸이 꽉 찼으면 서고에서 다시 배움
                    }
                    // Lv 1 광역기로 바뀐 동료(2026-12-18, 10명): 옛 저장에 없으면 빈 칸에 넣음 (가득 차면 상세에서 골드로 다시 배움)
                    if (Data.WideStart.TryGetValue(c.Def.Id, out var wide) && !c.Skills.Contains(wide) && !c.Forgotten.Contains(wide) && !c.Pending.Contains(wide) && c.Skills.Count < Companion.Slots) c.Skills.Add(wide);
                }
                s.DungeonDay = d.dungeonDay; for (int k = 0; k < 3; k++) s.DungeonRuns[k] = d.caveRuns != null && k < d.caveRuns.Length ? d.caveRuns[k] : 0;
                s.ShopDay = d.ver >= 3 ? d.shopDay : -1; s.ShopBought = d.shopBought; s.XpPotions = d.potions; for (int k = 0; k < 4; k++) s.Facility[k] = d.facility != null && k < d.facility.Length ? Math.Clamp(d.facility[k], 0, Data.FacilityMax) : 0;
                s.Tower = Math.Max(0, d.tower);   // 무한 탑 (옛 저장은 0층)
                s.GearShards.Clear(); for (int k = 0; k < d.shardIds.Count && k < d.shardCounts.Count; k++) s.GearShards[d.shardIds[k]] = d.shardCounts[k];
                seen.Clear(); foreach (var k in d.seen) seen.Add(k);
                s.CatchUpJoins();   // 나중에 더한 이야기 동료: 이미 지나간 합류 스테이지면 바로 함께함
                return true;
            }
            catch (Exception e) { Debug.LogWarning("load failed: " + e.Message); return false; }
        }

        public static void Clear() => Portal.DeleteKey(Key);
    }
}
