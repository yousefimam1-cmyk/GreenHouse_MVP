// The farm games, throwing, tumbles and the day's titles. MAZRAA_ONLY=Party runs just this.
using System;
using System.Linq;
using UnityEngine;

static class PartyTests
{
    public static void Run()
    {
        Console.WriteLine("Party games");
        Program.BuildWorld();
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(6f, 0.1f);
        var party = Party.Instance;
        T.Check("Party system running with its board and props", party != null && GameObject.Find("Farm games board") != null && party.PropCount > Party.Melons + Party.Hens);
        var player = GameObject.Find("PlayerCapsule").transform;
        Vector3 home = player.position;
        Action<Vector3> put = p => { var cc = player.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; player.position = p; if (cc != null) cc.enabled = true; };
        put(party.Arena);
        int money = EconomyManager.Instance.Money;
        for (int g = 0; g < Party.GameNames.Length; g++)
        {
            put(party.Arena + new Vector3(-13f, 0f, 0f));
            var truckWas = FarmTruck.Instance.transform.position;
            party.StartGame(g);
            FakeEngine.Run(0.1f, 0.05f);
            T.Check(Party.GameNames[g] + ": counts down", party.State == Party.Phase.Count && (int)party.Now == g);
            FakeEngine.Run(3.5f, 0.1f);
            T.Check(Party.GameNames[g] + ": playing", party.State == Party.Phase.Play);
            T.Check(Party.GameNames[g] + ": score panel on screen", party.HudScore.Length > 0);
            if (party.Now == Party.Game.Chickens) for (int i = 0; i < 20 && party.State == Party.Phase.Play; i++) { put(party.Points[0]); FakeEngine.Run(0.1f, 0.05f); }
            if (party.Now == Party.Game.Delivery)
            {
                T.Check("Delivery: you are in the truck at the start line", Vehicle.Current == FarmTruck.Instance && FarmTruck.Instance.transform.position.x < party.Arena.x - 10f);
                FakeEngine.Run(0.2f, 0.05f); FarmTruck.Instance.RescueTo(party.Arena + new Vector3(Party.Finish_, 0f, 0f), 90f); FakeEngine.Run(0.3f, 0.05f);
                if (Vehicle.Current != null) Vehicle.Current.Exit(); FakeEngine.Run(1f, 0.1f);
                T.Check("Delivery: the load arrives", party.Score > 0, "" + party.Score);
            }
            if (party.Now == Party.Game.Toss)
            {
                put(party.Arena + new Vector3(9.5f, 0f, -12f)); player.rotation = Quaternion.identity; FakeEngine.Run(0.2f, 0.05f);
                T.Check("Toss: picks up a melon", party.TryGrabOrDrop()); FakeEngine.Run(0.2f, 0.05f);
                T.Check("Toss: hands full", party.HandsFull);
                T.Check("Toss: throws it", party.ThrowNow()); FakeEngine.Run(2f, 0.02f);
                T.Check("Toss: hands empty, it flew", !party.HandsFull && party.LastThrow > 3f, "" + party.LastThrow);
            }
            if (party.Now == Party.Game.Football)
                for (int i = 0; i < 200 && party.Score == 0; i++) { var b = party.Points[0]; if (b.x - party.Arena.x < 13f) put(b + new Vector3(-1.2f, 0f, 0f)); else put(party.Arena + new Vector3(-13f, 0f, 8f)); FakeEngine.Run(0.2f, 0.05f); }
            if (party.Now == Party.Game.Race) for (int i = 1; i <= Party.Flags; i++) { put(party.FlagAt(i % Party.Flags)); FakeEngine.Run(0.2f, 0.05f); }
            for (int i = 0; i < 400 && party.State == Party.Phase.Play; i++) FakeEngine.Run(0.25f, 0.25f);
            T.Check(Party.GameNames[g] + ": ends with a result", party.State == Party.Phase.Result, party.State + " " + party.Score);
            T.Check(Party.GameNames[g] + ": the sync text reads back", RoundTrip(party));
            FakeEngine.Run(0.2f, 0.05f); party.CloseMenu();
            var by = GameObject.Find("Farm games board").transform.position;
            T.Check(Party.GameNames[g] + ": you stand by the board afterwards", Vehicle.Current == null && Vector3.Distance(player.position, by) < 4f, "" + Vector3.Distance(player.position, by));
            if (g == 1) T.Check("Delivery: the pickup is back where it was parked", Vector3.Distance(FarmTruck.Instance.transform.position, truckWas) < 2f, "" + (FarmTruck.Instance.transform.position - truckWas));
            FakeEngine.Run(16f, 0.25f);
            T.Check(Party.GameNames[g] + ": gone afterwards", party.State == Party.Phase.None && !party.Running);
        }
        // two players: a guest picks up and throws, the host keeps the state
        party.StartGame(2); FakeEngine.Run(3.5f, 0.1f);
        var guest = new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(1) };
        NetActions.Run(guest, "party", new[] { "grab", "p1" });
        T.Check("Co-op: the host gives the guest the melon", party.Capture().Contains("|1:7/|"), party.Capture());
        NetActions.Run(guest, "party", new[] { "grab", "p2" });
        T.Check("Co-op: one thing per pair of hands", !party.Capture().Contains("2:7/"));
        var from = guest.Position + Vector3.up; NetActions.Run(guest, "party", new[] { "throw", from.x + "," + from.y + "," + from.z, "0,3,9" });
        FakeEngine.Run(2f, 0.02f);
        T.Check("Co-op: thrown and let go", !party.Capture().Contains("1:7/"));
        NetActions.Run(guest, "party", new[] { "stop" }); T.Check("Co-op: a guest can stop the game", !party.Running);
        T.Check("Prizes stop at the daily limit", EconomyManager.Instance.Money > money && SaveData.GetInt("mazraa.party.paid", 0) <= Party.DailyCap, SaveData.GetInt("mazraa.party.paid", 0) + " of " + Party.DailyCap);
        party.StartGame(0); FakeEngine.Run(4f, 0.1f); party.StopGame();
        T.Check("A round can be left at any moment", !party.Running && party.State == Party.Phase.None);
        put(party.Arena); FakeEngine.Run(5f, 0.1f);
        int waited = 0; for (; waited < 600 && Party.Busy; waited++) FakeEngine.Run(0.1f, 0.05f);   // a neighbour finishes the line about the melon
        T.Check("The neighbour stops talking", waited < 100, (waited * 0.1f) + " s");
        bool fell = party.Tumble();
        T.Check("Tumble: over", fell && Party.Down);
        FakeEngine.Run(Party.TumbleSeconds + 0.3f, 0.05f);
        T.Check("Tumble: up again", !Party.Down && PlayerLife.SpeedFactor > 0f);
        GameSettings.Tumble = false; FakeEngine.Run(4f, 0.1f);
        T.Check("Tumble: off in the settings", !party.Tumble());
        GameSettings.Tumble = true;
        party.OpenWheel(); T.Check("Emote wheel opens with seven moves", party.MenuOpen && party.MenuItems.Count == Party.EmoteNames.Length);
        T.Check("No tumble while a menu is open", !party.Tumble()); party.CloseMenu(); party.Emote(6); FakeEngine.Run(0.5f, 0.1f);
        WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.5f, Weather.Sunny);
        typeof(Party).GetMethod("OnDay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(party, new object[] { 2 });
        T.Check("The day has funny titles", party.Titles.Count > 0 && party.Titles.Count <= 3, string.Join(" | ", party.Titles));
        SmashTests.Run(party, put);
        put(home);
    }

    static bool RoundTrip(Party p) { string a = p.Capture(); p.Apply(a); return p.Capture() == a; }
}
