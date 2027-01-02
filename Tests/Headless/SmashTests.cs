// Fracture and soft body: limits, what may never break, save/load, co-op, leaks and cost.
using System;
using UnityEngine;

static class SmashTests
{
    static int Find(Party p, Party.Thing kind, int skip = 0)
    {
        for (int i = 0; i < p.PropCount; i++) if (p.PropKind(i) == kind && skip-- == 0) return i;
        return -1;
    }

    static void Throw(Party party, Action<Vector3> put, int i, Vector3 v)
    {
        put(party.PropPosition(i) + new Vector3(0f, 0f, -0.8f)); FakeEngine.Run(0.1f, 0.05f);
        var who = new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(i) };
        NetActions.Run(who, "party", new[] { "grab", "p" + i });
        var f = who.Position + Vector3.up;
        NetActions.Run(who, "party", new[] { "throw", f.x + "," + f.y + "," + f.z, v.x + "," + v.y + "," + v.z });
        FakeEngine.Run(2.5f, 0.02f);
    }

    public static void Run(Party party, Action<Vector3> put)
    {
        Console.WriteLine("Smash and squash");
        party.StopGame(); party.CloseMenu();
        var hard = new Vector3(0f, 3f, 9f);
        foreach (var k in (Smash.Kind[])Enum.GetValues(typeof(Smash.Kind)))
            T.Check(k + ": 6 to 12 pieces", Smash.PieceCount(k) >= 6 && Smash.PieceCount(k) <= 12, "" + Smash.PieceCount(k));
        T.Check("Animals and people never break", !Party.Breakable(Party.Thing.Hen) && !Party.Breakable(Party.Thing.Friend) && !Party.Breakable(Party.Thing.Sack) && !Party.Breakable(Party.Thing.Tyre));
        // sprinklers left running by earlier sections keep billing water: hold the fields while the money is watched
        var fields = FarmFields.Instance; bool ran = fields.enabled; fields.enabled = false;
        int goods = Carriable.All.Count, money = EconomyManager.Instance.Money;

        int jar = Find(party, Party.Thing.Jar), jar2 = Find(party, Party.Thing.Jar, 1);
        Throw(party, put, jar2, Vector3.zero);
        T.Check("Put down gently: the jar stays whole", !party.PropBroken(jar2));
        Throw(party, put, jar, hard);
        T.Check("Thrown hard: the jar breaks", party.PropBroken(jar));
        T.Check("Pieces fly", Smash.Alive > 0, "" + Smash.Alive);
        int hen = Find(party, Party.Thing.Hen); var body = party.PropBody(hen); float tall = body.localScale.y, low = tall;
        Throw(party, put, hen, Vector3.zero); FakeEngine.Run(2f, 0.02f);
        put(party.PropPosition(hen) + new Vector3(0f, 0f, -0.8f)); FakeEngine.Run(0.1f, 0.05f);
        NetActions.Run(new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(hen) }, "party", new[] { "grab", "p" + hen });
        for (int i = 0; i < 5; i++) { FakeEngine.Run(0.02f, 0.02f); low = Mathf.Min(low, body.localScale.y); }
        T.Check("A caught hen squashes", low < tall * 0.9f, low + " of " + tall);
        NetActions.Run(new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(hen) }, "party", new[] { "throw", "0,0,0", "0,0,0" }); FakeEngine.Run(2f, 0.02f);
        Throw(party, put, hen, hard);
        T.Check("A thrown hen is fine and squashes back", !party.PropBroken(hen));
        FakeEngine.Run(9f, 0.05f);
        T.Check("Pieces are gone after 8 s", Smash.Alive == 0, "" + Smash.Alive);
        T.Check("Springs settle", Smash.Squashing == 0, "" + Smash.Squashing);

        int melon = Find(party, Party.Thing.Melon); Throw(party, put, melon, hard);
        T.Check("A thrown melon smashes", party.PropBroken(melon));
        FakeEngine.Run(6f, 0.1f);
        T.Check("The melon is back on the pile", !party.PropBroken(melon));

        SaveData.Save(); SaveData.Reload();
        T.Check("Save: the broken jar is remembered", SaveData.GetString("mazraa.smash", "").Contains(";" + jar + ","), SaveData.GetString("mazraa.smash", ""));
        party.RestoreLocal();
        T.Check("Load: still broken today", party.PropBroken(jar));
        string sent = party.Capture();
        typeof(Party).GetMethod("OnDay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(party, new object[] { WorldClock.Instance.Day + 1 });
        T.Check("Next day: the jar is back", !party.PropBroken(jar));
        party.Apply(sent);
        T.Check("Co-op: a guest sees what the host broke", party.PropBroken(jar) && !party.PropBroken(jar2));
        party.OnEvent("smash;" + jar2 + ";0,0,0;0,0,0");
        T.Check("Co-op: the host ignores its own smash news", !party.PropBroken(jar2));
        party.Apply(sent.Substring(0, sent.LastIndexOf('|') + 1));

        // catch a friend's throw
        party.StartGame(2); FakeEngine.Run(3.5f, 0.1f);
        int m2 = Find(party, Party.Thing.Melon, 2);
        var sara = new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(m2) };
        NetActions.Run(sara, "party", new[] { "grab", "p" + m2 });
        var from = sara.Position + Vector3.up; NetActions.Run(sara, "party", new[] { "throw", from.x + "," + from.y + "," + from.z, "0,3,9" });
        put(from + new Vector3(0f, -1f, 2.5f)); FakeEngine.Run(0.3f, 0.02f);
        int had = party.Score;
        T.Check("Catch: F takes it out of the air", party.TryGrabOrDrop() && party.HandsFull && !party.PropBroken(m2));
        T.Check("Catch: two points", party.Score == had + 2, had + " " + party.Score);
        party.TryGrabOrDrop(); party.StopGame(); FakeEngine.Run(1f, 0.05f);

        // a vehicle through the weak fence
        int fence = Find(party, Party.Thing.Fence);
        var truck = FarmTruck.Instance; var at = party.PropPosition(fence);
        truck.RescueTo(at + new Vector3(0f, 0f, -8f), 0f); truck.Interact(); FakeEngine.Run(0.2f, 0.05f);
        for (int i = 0; i < 30 && Vehicle.Current != null; i++) { truck.transform.position = at + new Vector3(0f, 0f, -6f + i * 0.4f); FakeEngine.Run(0.05f, 0.05f); }
        T.Check("A vehicle breaks the weak fence", party.PropBroken(fence));
        if (Vehicle.Current != null) Vehicle.Current.Exit(); FakeEngine.Run(9f, 0.1f);

        // the scenery of villages and roads
        var things = new GameObject("scenery");
        var spot = party.Arena + new Vector3(0f, 0f, 30f);
        new PlaceModel { id = "s:Fence", x = spot.x, z = spot.z, size = 2f, y = 1.2f }.Spawn(things.transform);
        var rail = WorldBreak.All.Find(x => x != null && x.transform.IsChildOf(things.transform));
        T.Check("A weak fence can break and stands solid", rail != null && rail.GetComponent<Collider>().enabled);
        int cash = EconomyManager.Instance.Money;
        truck.RescueTo(spot + new Vector3(0f, 0f, -8f), 0f); truck.Interact(); FakeEngine.Run(0.2f, 0.05f);
        for (int i = 0; i < 30 && Vehicle.Current != null; i++) { truck.transform.position = spot + new Vector3(0f, 0f, -6f + i * 0.4f); FakeEngine.Run(0.05f, 0.05f); }
        T.Check("A vehicle breaks a village fence", rail.broken && !rail.GetComponent<Collider>().enabled);
        T.Check("A small fee for the fence, once", cash - EconomyManager.Instance.Money == Prices.Reward(Party.FenceFee), cash + " " + EconomyManager.Instance.Money);
        if (Vehicle.Current != null) Vehicle.Current.Exit(); FakeEngine.Run(9f, 0.1f);
        var jarGo = new GameObject("zir"); jarGo.transform.SetParent(things.transform); jarGo.transform.position = spot + new Vector3(8f, 0f, 0f); new GameObject("model").transform.SetParent(jarGo.transform, false);
        WorldBreak.Add(jarGo, Smash.Kind.Jar); var zir = jarGo.GetComponent<WorldBreak>();
        int rock = Find(party, Party.Thing.Pumpkin); put(jarGo.transform.position + new Vector3(0f, 0f, -3f)); FakeEngine.Run(0.1f, 0.05f);
        var tom = new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Visitor, Position = party.PropPosition(rock) };
        NetActions.Run(tom, "party", new[] { "grab", "p" + rock });
        tom.Position = jarGo.transform.position + new Vector3(0f, 0f, -3f);
        NetActions.Run(tom, "party", new[] { "throw", tom.Position.x + "," + (tom.Position.y + 0.7f) + "," + tom.Position.z, "0,2,9" });
        cash = EconomyManager.Instance.Money; FakeEngine.Run(2f, 0.02f);
        T.Check("A thrown thing breaks a village jar, free of charge", zir.broken && EconomyManager.Instance.Money == cash);
        string world = party.Capture(); SaveData.Save(); SaveData.Reload(); party.RestoreLocal();
        T.Check("Scenery stays broken through save and load", zir.broken && rail.broken);
        typeof(Party).GetMethod("OnDay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(party, new object[] { WorldClock.Instance.Day + 1 });
        T.Check("Scenery is back next day", !zir.broken && !rail.broken && rail.GetComponent<Collider>().enabled);
        party.Apply(world);
        T.Check("Co-op: a guest sees the broken scenery", zir.broken && rail.broken);
        party.Apply(world.Substring(0, world.LastIndexOf('|') + 1));
        UnityEngine.Object.Destroy(things); FakeEngine.Run(1f, 0.1f);

        // limits, leaks and cost
        foreach (int cap in new[] { 60, 20 })
        {
            Smash.Cap = cap;
            int most = 0;
            for (int i = 0; i < 200; i++)
            {
                Smash.Burst((Smash.Kind)(i % 7), party.Arena + Vector3.up, Quaternion.identity, Vector3.forward * 8f);
                FakeEngine.Run(0.05f, 0.05f);
                most = Mathf.Max(most, Smash.Alive);
            }
            T.Check("200 breaks: never more than " + cap + " pieces", most <= cap && most > cap / 2, "" + most);
            T.Check("200 breaks: the pool does not grow", Smash.Pooled <= 60 && Smash.Bits <= 48, Smash.Pooled + " " + Smash.Bits);
            if (cap == 60)
            {
                var tick = typeof(Smash).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var one = (Action)Delegate.CreateDelegate(typeof(Action), UnityEngine.Object.FindAnyObjectByType<Smash>(), tick);
                var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 1000; i++) one();
                double ms = w.Elapsed.TotalMilliseconds / 1000.0;
                T.Check("Cost under 0.1 ms a frame", ms < 0.1, ms.ToString("0.####"));
            }
            FakeEngine.Run(9f, 0.1f);
        }
        Smash.Cap = null;
        T.Check("Nothing left over", Smash.Alive == 0 && Smash.Bits == 0, Smash.Alive + " " + Smash.Bits);
        T.Check("Goods and money untouched", Carriable.All.Count == goods && EconomyManager.Instance.Money >= money - Prices.Reward(Party.FenceFee), Carriable.All.Count + "/" + goods);
        fields.enabled = ran;

        var probe = new GameObject("probe").transform; var solid = new GameObject("solid").transform; solid.SetParent(probe, false); solid.gameObject.AddComponent<BoxCollider>();
        var skin = new GameObject("skin").transform; skin.SetParent(probe, false);
        Smash.Squash(probe, 0.4f); FakeEngine.Run(0.05f, 0.05f);
        T.Check("Squash never scales a collider", solid.localScale == Vector3.one && probe.localScale == Vector3.one && skin.localScale != Vector3.one);
        FakeEngine.Run(3f, 0.05f);
        T.Check("Squash ends at the true shape", skin.localScale == Vector3.one);
        UnityEngine.Object.Destroy(probe.gameObject);
    }
}
