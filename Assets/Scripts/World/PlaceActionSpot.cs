using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An activity at a place of the 4 x 4 km map: E does it (buy, sell at the place's price, pay for a ride, rest, open the
/// map from the tower...), answers in the region's dialect and raises WorldEvents.PlaceUsed(place, action). Actions whose
/// result belongs to another system (building materials) are only offered when that system has hooked in (GiveMaterial),
/// so the player never pays for nothing.
/// </summary>
public class PlaceActionSpot : Interactable
{
    public PlaceAction Def { get; private set; }
    public int Uses { get; private set; }
    /// <summary>Crafting / building hooks this up: (item, amount) -> taken into the player's store.</summary>
    public static System.Func<string, float, bool> GiveMaterial;
    /// <summary>The dam or barrage gate was opened (irrigation can listen; the arguments are place id and hours of water).</summary>
    public static event System.Action<string, float> GateOpened;
    /// <summary>Is the watchtower's beacon burning tonight?</summary>
    public static bool BeaconLit { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { GiveMaterial = null; GateOpened = null; BeaconLit = false; }

    public static PlaceActionSpot Create(Transform place, PlaceAction a, Vector3 pos)
    {
        var go = new GameObject("Action " + a.action);
        go.layer = 7;   // Interactable (InteractionController's mask)
        go.transform.SetParent(place, false);
        go.transform.position = pos;
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.1f, 0f); col.size = new Vector3(1.8f, 2.2f, 1.8f); col.isTrigger = true;
        var s = go.AddComponent<PlaceActionSpot>();
        s.Def = a;
        return s;
    }

    /// <summary>What it costs (or pays, below 0) on this map.</summary>
    public int Money => CostOf(Def);
    public static int CostOf(PlaceAction a)
    {
        if (a.what == PlaceAction.Do.Animal) return Prices.Int("animal." + a.good, a.money);
        // goods, feed and seed sold on the spot: a little dearer than the farm gate, so selling them again never pays
        if (a.what == PlaceAction.Do.Buy && !string.IsNullOrEmpty(a.good)) return Mathf.Max(1, Prices.Nice(Prices.Of("good." + a.good, 10f) * a.amount * 1.4f));
        if (a.what == PlaceAction.Do.Feed) return Prices.Nice(Prices.Of("feed", 66f) * a.amount / 10f * 1.1f);
        if (a.what == PlaceAction.Do.Seeds) return Prices.Nice(Prices.Of("seed." + a.good, 100f) * a.amount * 1.1f);
        return a.money > 0 ? Prices.Cost(a.money) : Prices.Reward(a.money);
    }

    private static float Hour => WorldClock.Instance != null ? (6f + WorldClock.Instance.DayProgress * 24f) % 24f : 12f;
    private string DayKey => "mazraa.world.use." + Def.place + "." + Def.action;
    public static bool OpenAt(PlaceAction a, float hour) => a.from == a.to || (a.from < a.to ? hour >= a.from && hour < a.to : hour >= a.from || hour < a.to);
    public bool DoneToday => Def.daily && WorldClock.Instance != null && SaveData.GetInt(DayKey, 0) == WorldClock.Instance.Day;
    public bool Offered => Def.what != PlaceAction.Do.Material || GiveMaterial != null;
    public override bool CanInteract => Offered;

    public override string InteractionPrompt
    {
        get
        {
            if (!Offered) return "";
            string s = "[E] " + Loc.Raw(Def.en);
            if (Money > 0) s += " - " + Money.ToString("N0") + " " + Loc.Raw("SAR");
            if (!OpenAt(Def, Hour)) s += " (" + Loc.Raw("closed now") + ")"; else if (DoneToday) s += " (" + Loc.Raw("again tomorrow") + ")";
            return Loc.Display(s);
        }
    }

    public override void Interact()
    {
        base.Interact();
        string msg = Use();
        if (!string.IsNullOrEmpty(msg) && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg);
    }

    /// <summary>Do it. Returns what to tell the player.</summary>
    public string Use()
    {
        if (!Offered) return "";
        if (!OpenAt(Def, Hour)) return Loc.T("Closed now - open {0}:00 to {1}:00", Mathf.RoundToInt(Def.from), Mathf.RoundToInt(Def.to));
        if (DoneToday) return Loc.T("That was enough for today - come back tomorrow");
        var eco = EconomyManager.Instance;
        if (eco == null) return "";
        if (Money > 0 && eco.Money < Money) return Loc.T("Not enough money");
        string extra = "";
        switch (Def.what)
        {
            case PlaceAction.Do.Sell:
                extra = Sell(eco); if (extra == null) return Loc.T("You have nothing for them in your store");
                break;
            case PlaceAction.Do.Material: if (!GiveMaterial(Def.good, Def.amount)) return Loc.T("No room for that"); break;
            case PlaceAction.Do.Buy: eco.AddGood(Def.good, Def.amount); break;
            case PlaceAction.Do.Seeds: eco.AddSeeds(Def.good, Mathf.RoundToInt(Def.amount)); break;
            case PlaceAction.Do.Feed: eco.AddFeed(Def.amount); break;
            case PlaceAction.Do.Animal:
                { var d = eco.Animal(Def.good); if (d == null) return Loc.T("Not available"); if (eco.Owned(Def.good) >= d.max) return Loc.T("Your pen is full"); eco.AddAnimal(Def.good); break; }
            case PlaceAction.Do.Rest:
                if (Def.amount > 0f && WorldClock.Instance != null && !WorldClock.Instance.Sleep()) return Loc.T("Come back in the evening");
                if (PlayerLife.Instance != null) PlayerLife.Instance.Model.Drink();
                break;
            case PlaceAction.Do.Reveal: { var w = OpenWorld.Instance; if (w != null) extra = Loc.T("{0} places marked on your map", w.RevealAll()); break; }
            case PlaceAction.Do.Pay: if (!string.IsNullOrEmpty(Def.good)) Ride(Def.good); break;
            case PlaceAction.Do.Gate: GateOpened?.Invoke(Def.place, Def.amount); break;
            case PlaceAction.Do.Beacon: BeaconLit = true; break;
        }
        if (Money > 0) using (Ledger.As(Ledger.Purchases)) eco.AddMoney(-Money);
        else if (Money < 0) using (Ledger.As(Ledger.Sales)) eco.AddMoney(-Money);
        if (Def.daily && WorldClock.Instance != null) SaveData.SetInt(DayKey, WorldClock.Instance.Day);
        Uses++;
        WorldEvents.RaiseUsed(Def.place, Def.action);
        string say = Loc.IsArabic ? ArabicSay(Loc.Of(Def.replyAr)) : Def.reply;
        return string.IsNullOrEmpty(extra) ? say : say + "\n" + extra;
    }

    // The raft: you and the vehicle you came in are set down at the other landing.
    private static void Ride(string to)
    {
        var w = OpenWorld.Instance; var p = w?.Layout?.Poi(to); var player = GameObject.FindGameObjectWithTag("Player");
        if (p == null || player == null) return;
        Vector3 at = w.OnGround(p.pos + (p.gate - p.pos) * 0.8f, 0.1f);
        w.StreamNow(at);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = at;
        if (cc != null) cc.enabled = true;
    }

    private static string ArabicSay(string s) => Loc.Display(s);

    // Everything in the store that they take, at 1.x the farm's price, up to amount kg a visit.
    private string Sell(EconomyManager eco)
    {
        float left = Def.amount; int earned = 0; float kg = 0f;
        foreach (var id in Def.good.Split(','))
        {
            var g = eco.Good(id); if (g == null) continue;
            float n = Mathf.Min(left, Mathf.Floor(eco.Stored(id)));
            if (n < 1f || !eco.TakeGood(id, n)) continue;
            earned += Mathf.RoundToInt(n * g.price * PremiumFor(Def.place)); left -= n; kg += n;
        }
        if (kg <= 0f) return null;
        using (Ledger.As(Ledger.Sales)) eco.AddMoney(earned);
        return Loc.T("Sold {0} for {1} SAR", kg.ToString("N0"), earned.ToString("N0"));
    }
    /// <summary>What a place pays above the list price for bringing the goods all the way there.</summary>
    public static float PremiumFor(string place) => place == "old_village" ? 1.25f : place == "station" ? 1.08f : place == "moulid" ? 1.3f : 1.12f;
}
