using System.Collections.Generic;
using UnityEngine;

/// <summary>Names people here give their animals. Every animal has one from birth (by its number); the records board changes it.</summary>
public static class AnimalNames
{
    private static readonly string[,] names =
    {
        { "Lulu", "لولو" }, { "Warda", "وردة" }, { "Najma", "نجمة" }, { "Qamar", "قمر" }, { "Reem", "ريم" }, { "Ghazal", "غزال" }, { "Shahba", "شهباء" }, { "Sahaba", "سحابة" },
        { "Barq", "برق" }, { "Raad", "رعد" }, { "Antar", "عنتر" }, { "Dahab", "دهب" }, { "Simsim", "سمسم" }, { "Zaytouna", "زيتونة" }, { "Tamra", "تمرة" }, { "Bunduq", "بندق" },
        { "Mishmish", "مشمش" }, { "Karkadeh", "كركديه" }, { "Asal", "عسل" }, { "Sukkar", "سكر" }, { "Fulla", "فلة" }, { "Yasmina", "ياسمينة" }, { "Rimal", "رمال" }, { "Hail", "هيل" },
        { "Zaafaran", "زعفران" }, { "Khokha", "خوخة" }, { "Loza", "لوزة" }, { "Habhab", "حبحب" }, { "Nasma", "نسمة" }, { "Shams", "شمس" }, { "Naana", "نعناع" }, { "Rummana", "رمانة" },
    };
    public static int Count => names.GetLength(0);
    public static string At(int i) { i = ((i % Count) + Count) % Count; return Loc.Pick(names[i, 0], names[i, 1]); }
    public static int IndexOf(AnimalRecord a) => a == null ? 0 : int.TryParse(a.name, out int n) ? n : a.uid * 7 + 3;
    public static string For(AnimalRecord a) => At(IndexOf(a));
    /// <summary>Next or previous name on the list.</summary>
    public static void Change(AnimalRecord a, int d) { if (a != null) a.name = ((((IndexOf(a) + d) % Count) + Count) % Count).ToString(); }
}

/// <summary>
/// What you can do with an animal of yours by hand: [E] feeds it from the feed store when it is hungry (the same ration as
/// feeding the herd), else pets it (once a day it counts), else, on a grown camel or horse that trusts you, gets on.
/// Care raises trust: a trusting animal lets you close, looks at you and comes over.
/// </summary>
public static class AnimalCare
{
    public const float PetTrust = 0.10f, FeedTrust = 0.12f, RideTrust = 0.25f, PetHappiness = 0.08f;

    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 0;

    /// <summary>Make a pen animal reachable with [E].</summary>
    public static void Prepare(FarmAnimal a)
    {
        if (a == null || a.GetComponent<CozyProp>() != null) return;
        var sp = AnimalSpecies.Get(a.animalId); if (sp == null) return;
        float tall = sp.leg > 0f ? sp.leg * 1.35f : sp.halfLength;
        var p = CozyFx.MakeInteractable(a.gameObject, new Vector3(0f, tall * 0.55f, 0f), new Vector3(Mathf.Max(0.3f, sp.halfWidth * 1.7f), Mathf.Max(0.35f, tall * 1.1f), Mathf.Max(0.4f, sp.halfLength * 1.5f)), () => Prompt(a), () => CozyFx.Alert(Use(a)));
        p.available = () => !AnimalRide.IsMount(a.transform);
    }

    public enum Act { None, Feed, Pet, Ride, Stroke }

    public static Act Next(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null && a != null ? h.Find(a.uid) : null; if (r == null) return Act.None;
        var eco = EconomyManager.Instance;
        if (r.food < 0.75f && r.treatDay != Today && eco != null && eco.Feed >= SpeciesTraits.Get(r.species).ration) return Act.Feed;
        if (r.petDay != Today) return Act.Pet;
        return AnimalRide.Can(a, r) ? Act.Ride : Act.Stroke;
    }

    public static string Prompt(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null ? h.Find(a.uid) : null; if (r == null) return "";
        string key; switch (Next(a)) { case Act.Feed: key = "[E] Feed"; break; case Act.Ride: key = "[E] Ride"; break; default: key = "[E] Pet"; break; }
        return Loc.Display(Loc.Raw(key) + " " + AnimalNames.For(r));
    }

    /// <summary>Do it; returns the message (shaped).</summary>
    public static string Use(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null && a != null ? h.Find(a.uid) : null; if (r == null) return "";
        string name = AnimalNames.For(r); Vector3 above = a.transform.position + Vector3.up * (AnimalSpecies.Get(a.animalId)?.leg * 1.6f ?? 1f);
        switch (Next(a))
        {
            case Act.Feed:
                if (!EconomyManager.Instance.ConsumeFeed(SpeciesTraits.Get(r.species).ration)) return Loc.T("No feed - buy feed at the shop");
                r.food = 1f; r.treatDay = Today; r.trust = Mathf.Clamp01(r.trust + FeedTrust); Told(a, r, AnimalDoing.Come, 5f); CozyFx.Hearts(above);
                return Loc.Display(name + " " + Loc.Raw("eats from your hand"));
            case Act.Pet:
                r.petDay = Today; r.trust = Mathf.Clamp01(r.trust + PetTrust); r.happiness = Mathf.Clamp01(r.happiness + PetHappiness); Told(a, r, AnimalDoing.Idle, 4f); CozyFx.Hearts(above); GameEvents.RaiseCustom("petAnimal", 1f);
                return Loc.Display(name + " " + Loc.Raw(r.trust < 0.3f ? "is getting used to you" : r.trust < 0.7f ? "likes that" : "leans against you"));
            case Act.Ride: return AnimalRide.Mount(a) ? Loc.T("Move to ride, sprint to gallop, crouch to get off") : "";
            default: Told(a, r, AnimalDoing.Idle, 3f); CozyFx.Hearts(above); return Loc.Display(name + " " + Loc.Raw("likes that"));
        }
    }

    private static void Told(FarmAnimal a, AnimalRecord r, AnimalDoing doing, float seconds)
    {
        if (HerdManager.Instance != null) HerdManager.Instance.Save();
        var g = a.Agent; if (g == null) return;
        g.trust = r.trust; if (g.doing == AnimalDoing.Sleep || g.doing == AnimalDoing.Rest) return;      // stays lying down
        g.doing = doing; g.arrived = true; g.target = g.pos; g.timer = seconds; g.speed = 0f; g.watch = 20f;
    }
}
