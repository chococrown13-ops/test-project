// 저장: 브라우저(PlayerPrefs = IndexedDB)에 이야기 진행, 동료 레벨·기술, 파티, 인장, 본 장면을 JSON으로.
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
            public long dungeonDay = -1, shopDay = -1; public int dungeonRuns, shopBought;
        }

        public static void Save(Save s, HashSet<string> seen)
        {
            try
            {
                var d = new Dto { ver = 2, gold = s.Gold, gems = s.Gems, pity = s.Pity, idleSince = s.IdleSince, stage = s.Stage, shards = s.KingShards, hasSeal = s.Seal.HasValue, joined = s.Joined.ToList(), seen = seen.ToList(), party = s.Party.ToList() };
                if (s.Seal.HasValue) { d.sealKind = s.Seal.Value.Kind; d.sealValue = s.Seal.Value.Value; }
                if (s.Seal2.HasValue) { d.hasSeal2 = true; d.seal2Kind = s.Seal2.Value.Kind; d.seal2Value = s.Seal2.Value.Value; }
                foreach (var c in s.Roster)
                    d.mates.Add(new Mate { id = c.Def.Id, level = c.Level, xp = c.Xp, star = c.Star, memory = c.Memory, evolved = c.Evolved, chosen = c.Chosen ?? "", weaponRank = c.GearRank[0], weaponPlus = c.GearPlus[0], charmRank = c.GearRank[1], charmPlus = c.GearPlus[1], skills = c.Skills.ToList(), forgotten = c.Forgotten.ToList(), pending = c.Pending.ToList() });
                d.dungeonDay = s.DungeonDay; d.dungeonRuns = s.DungeonRuns; d.shopDay = s.ShopDay; d.shopBought = s.ShopBought;
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(d)); PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); }
        }

        /// <summary>Fills s and seen from the stored game; false when there is none (or it can't be read).</summary>
        public static bool Load(Save s, HashSet<string> seen)
        {
            try
            {
                var json = PlayerPrefs.GetString(Key, "");
                if (string.IsNullOrEmpty(json)) return false;
                var d = JsonUtility.FromJson<Dto>(json);
                s.Stage = d.ver >= 2 || d.stage <= Data.TutorialStages ? d.stage : Math.Min(Data.Stages.Length, Data.TutorialStages + (d.stage - Data.TutorialStages) * 5);   // 옛 저장(장마다 3스테이지) → 장마다 15 s.KingShards = d.shards; s.Gold = d.gold; s.Gems = d.gems; s.Pity = d.pity; s.IdleSince = d.idleSince;
                s.Seal = !d.hasSeal ? null : d.sealKind == 0 ? new Tag((Race)d.sealValue) : d.sealKind == 1 ? new Tag((Job)d.sealValue) : new Tag((Shard)d.sealValue);
                s.Seal2 = !d.hasSeal2 ? null : d.seal2Kind == 0 ? new Tag((Race)d.seal2Value) : d.seal2Kind == 1 ? new Tag((Job)d.seal2Value) : new Tag((Shard)d.seal2Value);
                s.Joined.Clear(); foreach (var j in d.joined) s.Joined.Add(j);
                for (int k = 0; k < Logic.Save.Slots; k++) s.Party[k] = k < d.party.Count && d.party[k] < s.Roster.Count ? d.party[k] : -1;
                foreach (var m in d.mates)
                {
                    var c = s.Roster.FirstOrDefault(x => x.Def.Id == m.id); if (c == null) continue;
                    c.Level = m.level; c.Xp = m.xp; c.Star = Math.Max(1, m.star); c.Memory = m.memory; c.Evolved = m.evolved; c.Chosen = string.IsNullOrEmpty(m.chosen) ? null : m.chosen; c.GearRank[0] = Math.Clamp(m.weaponRank, 0, Data.GearMaxRank); c.GearPlus[0] = m.weaponPlus; c.GearRank[1] = Math.Clamp(m.charmRank, 0, Data.GearMaxRank); c.GearPlus[1] = m.charmPlus;
                    c.Skills.Clear(); c.Skills.AddRange(m.skills.Where(Data.Skills.ContainsKey));
                    c.Forgotten.Clear(); foreach (var f in m.forgotten) c.Forgotten.Add(f);
                    if (!c.Skills.Contains(c.Def.Ultimate.Id) && !m.forgotten.Contains(c.Def.Ultimate.Id))
                    {   // 옛 저장: 고유 궁극기를 기술로. 칸이 넘치면 이제 표에 없는 Lv 1 기본 액티브를 서고로 보냄
                        c.Skills.Insert(0, c.Def.Ultimate.Id);
                        while (c.Skills.Count > Companion.Slots)
                        {
                            var old = c.Skills.LastOrDefault(id => !c.Def.Learnset.Any(l => l.skill == id)) ?? c.Skills[c.Skills.Count - 1];
                            c.Skills.Remove(old); if (!c.Forgotten.Contains(old)) c.Forgotten.Add(old);
                        }
                    }
                    c.Pending.Clear(); foreach (var p in m.pending) c.Pending.Enqueue(p);
                }
                s.DungeonDay = d.dungeonDay; s.DungeonRuns = d.dungeonRuns; s.ShopDay = d.shopDay; s.ShopBought = d.shopBought;
                seen.Clear(); foreach (var k in d.seen) seen.Add(k);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("load failed: " + e.Message); return false; }
        }

        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
    }
}
