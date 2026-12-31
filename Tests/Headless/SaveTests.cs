// Save and load with every system holding something: every key written comes back, and the systems read it.
// MAZRAA_ONLY=Save runs it alone.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class SaveTests
{
    // these move on by themselves while the world runs
    static readonly string[] Moving = { "mazraa.me.", "mazraa.clock", "mazraa.weather", "mazraa.fl.seen" };

    static void World() { Program.BuildWorld(); FakeEngine.Run(6f, 0.1f); }

    public static void Run()
    {
        Console.WriteLine("Save: everything written is read back");
        World();
        FarmLevel.Instance.AddXp(3000f);
        GameEvents.RaiseHarvested(GameManager.Instance.Greenhouses.SelectMany(g => g.Cropbeds).First(), 500f);   // XP and mastery the way play gives them
        Friendship.Instance.Talk("vet");
        EconomyManager.Instance.AddMoney(5000);
        PetSystem.Instance.SetStayHome(true);
        var party = Party.Instance;
        party.StartGame(0); FakeEngine.Run(3.5f, 0.1f); party.Hurry(); FakeEngine.Run(3f, 0.1f); party.CloseMenu(); party.StopGame();
        SaveData.SetInt("mazraa.party.best0", 3);
        FakeEngine.Run(3f, 0.1f);
        int level = FarmLevel.Instance.Level, money = EconomyManager.Instance.Money; float xp = FarmLevel.Instance.Xp;
        SaveData.Flush(true);
        Func<string, bool> still = k => !Moving.Any(k.StartsWith);
        var before = Lines(SaveData.Export(still));
        World();
        var after = Lines(SaveData.Export(still));
        var lost = before.Where(kv => !after.ContainsKey(kv.Key)).Select(kv => kv.Key).ToList();
        T.Check("Save: no key is lost by loading", lost.Count == 0, string.Join(" ", lost.Take(8)));
        var progress = before.Keys.Where(k => k.StartsWith("mazraa.fl.") || k.StartsWith("mazraa.party.") || k.StartsWith("mazraa.cozy.pets")).ToList();
        var changed = progress.Where(k => after.ContainsKey(k) && after[k] != before[k]).ToList();
        T.Check("Save: farm life, party and pet values come back unchanged", progress.Count > 3 && changed.Count == 0, progress.Count + " keys; " + string.Join(" || ", changed.Take(3).Select(k => k + " " + before[k] + " -> " + after[k])));
        T.Check("Save: level, XP, money and the pets' choice are in the new world", FarmLevel.Instance.Level == level && Mathf.Abs(FarmLevel.Instance.Xp - xp) < 0.5f && EconomyManager.Instance.Money == money && PetSystem.Instance.StayHome,
            FarmLevel.Instance.Level + "/" + level + " " + FarmLevel.Instance.Xp + "/" + xp + " " + EconomyManager.Instance.Money + "/" + money);
        PetSystem.Instance.SetStayHome(false); SaveData.Flush(true);
    }

    static Dictionary<string, string> Lines(string export) => export.Split('\n').Where(l => l.Length > 0).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => p[2]);
}
