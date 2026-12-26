using System.Collections.Generic;

/// <summary>What is going on around somebody who starts to talk. Plain data: PeopleTalk fills it from the game, tests by hand.</summary>
public class TalkScene
{
    /// <summary>farmer, driver, guard, bedouin, labour, keeper, worker (your own) or "" (anybody).</summary>
    public string trade = "";
    public Season season; public float hour = 12f;
    public bool rain, heat, storm, clear, carrying, homesAsk;
    /// <summary>horse, donkey, camel, car, tractor, bike or "".</summary>
    public string ride = "";
    /// <summary>What happened in the last minutes: harvest, sold, bumped, helped.</summary>
    public readonly List<string> lately = new List<string>();
    /// <summary>newcomer, known, star or "".</summary>
    public string fame = "";
    /// <summary>Kinds of lines about crops you have: wheat, tomato, potato, onion, watermelon, fodder.</summary>
    public readonly List<string> crops = new List<string>();
}

/// <summary>Which kinds of lines fit, and how likely each is. The nearer a topic is to what you just did, the more they talk about it.</summary>
public static class TalkTopics
{
    public static readonly string[] Trades = { "farmer", "driver", "guard", "bedouin", "labour", "keeper", "worker" };
    public static List<KeyValuePair<string, float>> For(TalkScene s)
    {
        var a = new List<KeyValuePair<string, float>>(); System.Action<string, float> add = (k, w) => { if (!string.IsNullOrEmpty(k)) a.Add(new KeyValuePair<string, float>(k, w)); };
        add("chat", 4f); add("fact", 1f); add(s.trade, s.trade == "worker" ? 8f : 5f);
        add(s.season == Season.Spring ? "spring" : s.season == Season.Summer ? "summer" : s.season == Season.Autumn ? "autumn" : "winter", 1.5f);
        if (s.storm) add("storm", 12f); if (s.rain) add("rain", 5f); if (s.heat) add("heat", 5f); if (s.clear) add("clear", 3f);
        if (s.hour >= 20f || s.hour < 4f) add("night", 4f);
        add(s.ride, 12f); if (s.carrying) add("carry", 8f);
        foreach (var e in s.lately) add(e, 7f);
        add(s.fame, 2.5f); foreach (var c in s.crops) add(c, 1.5f); if (s.homesAsk) add("asks", 1.5f);
        return a;
    }
    public static List<KeyValuePair<string, float>> Just(params string[] kinds) { var a = new List<KeyValuePair<string, float>>(); foreach (var k in kinds) a.Add(new KeyValuePair<string, float>(k, 1f)); return a; }
}
