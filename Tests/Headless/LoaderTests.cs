// Vehicle leasing, and pallets on the tractor's forks: stack, lift, load, set down, save.
using System;
using System.Linq;
using UnityEngine;

static class LoaderTests
{
    public static void Run()
    {
        Console.WriteLine("Leasing and pallets");
        var events = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        PlaythroughTests.Boot(); PlaythroughTests.NewFarm("najd", Career.Start.NewFarmer, 3);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(3f, 0.1f); Loc.SetLanguage(Language.English); int e0 = FakeEngine.Errors.Count;
        Lease(); Pallets();
        T.Check("Leasing and pallets: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        EventDirector.RandomEventsEnabled = events;
    }

    static void Lease()
    {
        var eco = EconomyManager.Instance; var g = VehicleGarage.Instance; var d = VehicleCatalogue.Find("pickup_double");
        eco.AddMoney(100000); object lv = T.Get(FarmLevel.Instance, "state"); lv.GetType().GetField("level").SetValue(lv, 10);
        var shop = ShopCatalog.Find("lease_vehicle_" + d.id);
        int m0 = eco.Money, owned0 = g.OwnedList.Count;
        bool took = shop != null && shop.blockReason() == null && eco.TryBuy("lease_vehicle_" + d.id);
        var o = VehicleGarage.LeasedOf(d.id);
        T.Check("Lease: a start fee, not the price, and the vehicle is there", took && o != null && o.vehicle != null && m0 - eco.Money == VehicleGarage.StartFee(d) && VehicleGarage.StartFee(d) < d.price / 5, took + " paid " + (m0 - eco.Money) + " " + shop?.blockReason());
        if (o == null) return;
        T.Check("Lease: it cannot be sold", g.SellBlock(o.vehicle) != null && g.Sell(o) == 0);
        int m1 = eco.Money; g.PayLeases();
        T.Check("Lease: the daily fee is paid", m1 - eco.Money == VehicleGarage.DayFee(d) && VehicleGarage.LeasedOf(d.id) != null, (m1 - eco.Money) + "");
        g.Save(); string state = g.StateString(); g.ApplyState(state);
        T.Check("Lease: saved and sent as leased", state.Contains("|L") && VehicleGarage.LeasedOf(d.id) != null, state);
        o = VehicleGarage.LeasedOf(d.id); o.vehicle.Cargo["wheat"] = 100f; float had = eco.Stored("wheat");
        T.Check("Lease: loaded, it asks to unload before going back", g.ReturnBlock(o) == "Unload first");
        eco.Spend(eco.Money); g.PayLeases();
        T.Check("Lease: with no money it goes back, the load to the store, no debt", VehicleGarage.LeasedOf(d.id) == null && g.OwnedList.Count == owned0 && eco.Stored("wheat") - had == 100f && eco.Money == 0, eco.Money + " " + (eco.Stored("wheat") - had));
        T.Check("Lease: the farm's truck and tractor are still there", FarmTruck.Instance != null && Tractor.Instance != null);
        eco.AddMoney(50000);
        eco.TryBuy("lease_vehicle_" + d.id); int m2 = eco.Money; bool back = eco.TryBuy("lease_vehicle_" + d.id);
        T.Check("Lease: give it back in the shop at any time, for nothing", back && eco.Money == m2 && VehicleGarage.LeasedOf(d.id) == null);
    }

    static void Pallets()
    {
        var eco = EconomyManager.Instance; var yard = PalletYard.Instance; var t = Tractor.Instance; var truck = FarmTruck.Instance;
        foreach (var x in eco.Data.goods) eco.TakeGood(x.id, eco.Stored(x.id));
        T.Check("Pallets: an empty store stacks nothing", yard != null && yard.Stack() != null && yard.All.Count == 0);
        eco.AddGood("wheat", 400f);
        string why = yard.Stack();
        T.Check("Pallets: the stand takes 250 kg from the store", why == null && yard.All.Count == 1 && yard.All[0].kg == 250f && eco.Stored("wheat") == 150f, why + "");
        var p = yard.All[0];
        t.Attach(Implement.Forks); t.SetLowered(true); FakeEngine.Run(0.5f, 0.05f);
        T.Check("Forks: hitched like any implement, never folded by speed, never a field tool", t.ActiveImplement == Implement.Forks && FarmTools.ImplementOf(FieldTool.None) == Implement.None && t.Visual(Implement.Forks) != null);
        // reverse the forks under it
        t.RescueTo(t.transform.position + (p.pos - PalletYard.ForkPoint(t)), t.transform.eulerAngles.y);
        t.transform.position += Flat(p.pos - PalletYard.ForkPoint(t));
        FakeEngine.Run(0.2f, 0.05f); t.SetLowered(false); FakeEngine.Run(0.3f, 0.05f);
        T.Check("Forks: raised under a pallet they lift it", yard.Carried == p && p.go.transform.parent == t.Visual(Implement.Forks).transform, (yard.Carried != null) + " " + Vector3.Distance(p.pos, PalletYard.ForkPoint(t)));
        t.transform.position += t.transform.forward * 12f; yard.Save();
        T.Check("Forks: it goes with the tractor and is saved where it is", Vector3.Distance(p.go.transform.position, t.transform.position) < 5f && SaveData.GetString("mazraa.pallets", "").Contains("wheat|250"), Vector3.Distance(p.go.transform.position, t.transform.position) + "");
        t.SetLowered(true); FakeEngine.Run(0.3f, 0.05f);
        T.Check("Forks: lowered in the open it stands there", yard.Carried == null && p.go.transform.parent == null && yard.All.Count == 1 && Flat(p.pos - PalletYard.ForkPoint(t)).magnitude < 0.3f);
        t.SetLowered(false); FakeEngine.Run(0.3f, 0.05f);
        truck.ClearCargo();
        t.transform.position += Flat(truck.cargoRoot.position - PalletYard.ForkPoint(t)) + new Vector3(1.6f, 0f, 0f);
        t.SetLowered(true); FakeEngine.Run(0.3f, 0.05f);
        float kg; truck.Cargo.TryGetValue("wheat", out kg);
        T.Check("Forks: lowered beside the truck it is loaded", yard.All.Count == 0 && kg == 250f, yard.All.Count + " " + kg);
        int money = eco.Money; int paid = MarketManager.Instance.Sell(new System.Collections.Generic.Dictionary<string, float>(truck.Cargo), new System.Collections.Generic.List<string>()); truck.ClearCargo();
        T.Check("Forks: what the pallet brought sells", paid > 0 || eco.Money > money, paid + "");
        eco.AddGood("wheat", 300f); yard.Stack(); yard.Save(); var saved = SaveData.GetString("mazraa.pallets", ""); yard.Apply(saved);
        T.Check("Pallets: a saved pallet stands again after loading", yard.All.Count == 1 && yard.All[0].go != null && !yard.All[0].carried);
        float before = eco.Stored("wheat"); float on = yard.All[0].kg; yard.Store(0);
        T.Check("Pallets: back into the store, nothing lost", yard.All.Count == 0 && eco.Stored("wheat") == before + on);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
