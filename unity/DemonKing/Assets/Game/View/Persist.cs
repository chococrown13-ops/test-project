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

        [Serializable] class Mate { public string id; public int level, xp, star = 1, memory, weapon = -1, charm = -1; public bool evolved; public List<string> skills = new(), forgotten = new(), pending = new(); }
        [Serializable] class Gear { public int uid, slot, grade = 1, plus; }
        [Serializable] class Dto
        {
            public int stage, shards; public bool hasSeal; public int sealKind, sealValue;
            public long gold; public int gems = 300, pity; public double idleSince = -1;
            public List<string> joined = new(), seen = new(); public List<int> party = new(); public List<Mate> mates = new();
            public List<Gear> bag = new(); public int nextUid = 1;
        }

        public static void Save(Save s, HashSet<string> seen)
        {
            try
            {
                var d = new Dto { gold = s.Gold, gems = s.Gems, pity = s.Pity, idleSince = s.IdleSince, stage = s.Stage, shards = s.KingShards, hasSeal = s.Seal.HasValue, joined = s.Joined.ToList(), seen = seen.ToList(), party = s.Party.ToList() };
                if (s.Seal.HasValue) { d.sealKind = s.Seal.Value.Kind; d.sealValue = s.Seal.Value.Value; }
                foreach (var c in s.Roster)
                    d.mates.Add(new Mate { id = c.Def.Id, level = c.Level, xp = c.Xp, star = c.Star, memory = c.Memory, evolved = c.Evolved, weapon = c.Gear[0], charm = c.Gear[1], skills = c.Skills.ToList(), forgotten = c.Forgotten.ToList(), pending = c.Pending.ToList() });
                d.nextUid = s.NextUid; foreach (var it in s.Bag) d.bag.Add(new Gear { uid = it.Uid, slot = (int)it.Slot, grade = it.Grade, plus = it.Plus });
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
                s.Stage = d.stage; s.KingShards = d.shards; s.Gold = d.gold; s.Gems = d.gems; s.Pity = d.pity; s.IdleSince = d.idleSince;
                s.Seal = !d.hasSeal ? null : d.sealKind == 0 ? new Tag((Race)d.sealValue) : d.sealKind == 1 ? new Tag((Job)d.sealValue) : new Tag((Shard)d.sealValue);
                s.Joined.Clear(); foreach (var j in d.joined) s.Joined.Add(j);
                for (int k = 0; k < Logic.Save.Slots; k++) s.Party[k] = k < d.party.Count && d.party[k] < s.Roster.Count ? d.party[k] : -1;
                foreach (var m in d.mates)
                {
                    var c = s.Roster.FirstOrDefault(x => x.Def.Id == m.id); if (c == null) continue;
                    c.Level = m.level; c.Xp = m.xp; c.Star = Math.Max(1, m.star); c.Memory = m.memory; c.Evolved = m.evolved; c.Gear[0] = m.weapon; c.Gear[1] = m.charm;
                    c.Skills.Clear(); c.Skills.AddRange(m.skills.Where(Data.Skills.ContainsKey));
                    c.Forgotten.Clear(); foreach (var f in m.forgotten) c.Forgotten.Add(f);
                    c.Pending.Clear(); foreach (var p in m.pending) c.Pending.Enqueue(p);
                }
                s.Bag.Clear(); foreach (var g in d.bag) s.Bag.Add(new Item { Uid = g.uid, Slot = (GearSlot)g.slot, Grade = Math.Clamp(g.grade, 1, 3), Plus = g.plus });
                s.NextUid = Math.Max(d.nextUid, s.Bag.Select(i => i.Uid + 1).DefaultIfEmpty(1).Max());
                foreach (var c in s.Roster) for (int k = 0; k < 2; k++) if (c.Gear[k] >= 0 && s.ItemOf(c.Gear[k]) == null) c.Gear[k] = -1;
                seen.Clear(); foreach (var k in d.seen) seen.Add(k);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("load failed: " + e.Message); return false; }
        }

        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
    }
}
