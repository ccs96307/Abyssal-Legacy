using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AbyssalLegacy;

internal static class DeathMessages
{
    internal readonly record struct Entry(string Id, string English, string Chinese)
    {
        public string Text(bool chinese) => chinese ? Chinese : English;
    }

    internal static IEnumerable<Entry> TextEntries => Lines.Values;
    internal static IEnumerable<Entry> CauseEntries => Causes.Values;

    private static readonly Dictionary<string, Entry> Lines = new Entry[]
    {
        new("death.title", "{0} has fallen", "{0} 已殞落"),
        new("death.floor", "Floor {0} · {1}", "第 {0} 層 · {1}"),
        new("death.cause", "Cause of death  {0}", "死因　{0}"),
        new("death.continuity", "Your grave remains in this world. The next wanderer begins at the entrance.", "你的墓碑留在這個世界。下一位旅人將從入口啟程。"),
        new("death.resume", "This life ended in your last save.", "上一次存檔時，這段旅程已經結束。"),
        new("death.new_life", "BEGIN A NEW LIFE", "開始新的旅程"),
        new("death.grave", "{0}'s Grave", "{0} 的墓碑"),
        new("death.grave_detail", "Fell on Floor {0}. Cause of death  {1}.", "殞落於第 {0} 層。死因　{1}。"),
        new("death.chronicle", "{0} fell on Floor {1}. Cause of death  {2}.", "{0} 殞落於第 {1} 層。死因　{2}。"),
        new("death.new_wanderer", "{0} arrived at the entrance and began a new life.", "{0} 抵達入口，開始了新的旅程。"),
        new("death.grave_claimed", "You recovered {0} keepsakes from {1}’s grave.", "從 {1} 的墓碑取回了 {0} 件遺物。"),
        new("death.grave_empty", "The grave has already been recovered.", "這座墓碑的遺物已被取回。"),
        new("death.return", "Your predecessor’s grave remains below. Unfinished floors reform on re-entry.", "前一位旅人的墓碑仍在地下。再次進入未完成的樓層時，地城會重新生成。"),
    }.ToDictionary(x => x.Id, StringComparer.Ordinal);

    private static readonly Dictionary<string, Entry> Causes = new Entry[]
    {
        new("unknown", "Unknown danger", "未知威脅"),
        new("giant_rat", "Giant Rat", "巨鼠"),
        new("cave_spider", "Cave Spider", "洞穴蜘蛛"),
        new("cave_bat", "Cave Bat", "洞穴蝙蝠"),
        new("elder_bat", "Elder Bat", "精英巨蝠"),
        new("mimic", "Mimic", "擬態寶箱"),
        new("amber_slime", "Amber Slime", "琥珀史萊姆"),
        new("stone_gargoyle", "Stone Gargoyle", "石像鬼"),
        new("basilisk", "Basilisk", "石化蜥蜴"),
        new("cave_troll", "Cave Troll", "洞穴巨魔"),
        new("will_o_wisp", "Will-o'-the-wisp", "引魂鬼火"),
        new("harpy", "Harpy", "鷹身女妖"),
        new("giant_burrower", "Giant Burrower", "穴居巨蟲"),
        new("goblin_captain", "Goblin Captain", "哥布林隊長"),
        new("goblin_archer", "Goblin Archer", "哥布林弓手"),
        new("skeleton_warrior", "Skeleton Warrior", "骷髏戰士"),
        new("skeleton_archer", "Skeleton Archer", "骷髏弓手"),
        new("tomb_guardian", "Tomb Guardian", "墓室守衛"),
        new("jade_colossus", "Abyssal Guardian", "深淵守衛者"),
        new("raider", "Camp Raider", "營地掠奪者"),
        new("foe", "Dungeon Enemy", "地城魔物"),
    }.ToDictionary(x => x.Id, StringComparer.Ordinal);

    internal static string Say(string id, bool chinese, params object[] values) =>
        string.Format(Lines[id].Text(chinese), values);

    internal static string Example(Entry entry, bool chinese)
    {
        object[] fields = entry.Id switch
        {
            "death.floor" => [1, chinese ? "廢棄地城" : "Abandoned Dungeon"],
            "death.cause" => [Cause("giant_rat", chinese)],
            "death.grave_detail" => [1, Cause("giant_rat", chinese)],
            "death.chronicle" => ["Mira", 1, Cause("giant_rat", chinese)],
            "death.grave_claimed" => [3, "Mira"],
            _ => ["Mira"],
        };
        return string.Format(entry.Text(chinese), fields);
    }

    internal static string CauseId(string? asset, string? nodeName)
    {
        if (nodeName?.StartsWith("raid-", StringComparison.OrdinalIgnoreCase) == true) return "raider";
        if (!string.IsNullOrEmpty(asset) && Causes.ContainsKey(asset)) return asset;
        if (!string.IsNullOrEmpty(nodeName)) return Causes.Values
            .FirstOrDefault(x => x.English.Equals(nodeName, StringComparison.OrdinalIgnoreCase)).Id ?? "foe";
        return "unknown";
    }

    internal static string Cause(string? saved, bool chinese)
    {
        if (string.IsNullOrEmpty(saved)) return Causes["unknown"].Text(chinese);
        if (Causes.TryGetValue(saved, out var known)) return known.Text(chinese);
        return Causes[CauseId(null, saved)].Text(chinese);
    }

    // The chronicle persisted English sentences before death UI gained stable bilingual entries.
    internal static string Chronicle(string text, bool chinese)
    {
        if (!chinese) return text;
        var fell = Regex.Match(text, @"^(.+) fell on Floor (\d+)(?:; (.+) left a grave behind\.|\. Cause of death  (.+)\.)$");
        if (fell.Success)
            return Say("death.chronicle", true, fell.Groups[1].Value, fell.Groups[2].Value,
                Cause(fell.Groups[3].Success ? fell.Groups[3].Value : fell.Groups[4].Value, true));
        var reborn = Regex.Match(text, @"^(.+) arrived at the entrance(?:\. No former strength passed to them\.| and began a new life\.)$");
        return reborn.Success ? Say("death.new_wanderer", true, reborn.Groups[1].Value) : text;
    }
}
