using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everybody on the map can be talked to with [E], and always answers: a greeting, then something about what they do, the hour,
/// the weather, what you ride or carry, what you did lately, your crops and the families (TalkTopics). They stop, turn to you and
/// move their hands and mouth. People who have an [E] of their own (villagers, story, homes) keep it and use Answer().
/// The lines: Tools/voice/talk.txt, chosen by VoicePicker, spoken by VoiceLines.
/// </summary>
[MazraaSystem(84)]
public class PeopleTalk : MonoBehaviour
{
    public static PeopleTalk Instance { get; private set; }
    public const float Reach = 12f;             // people this near get their [E]
    public const float Lately = 240f;           // seconds that something counts as news
    public const int FameKnown = 5, FameStar = 12;

    private readonly Dictionary<string, float> news = new Dictionary<string, float>();
    private float scan; private Weather weather = Weather.Sunny; private float clearUntil;

    private void Awake() { Instance = this; VoiceLines.Fill = FillNames; }
    private void OnDestroy() { if (Instance == this) { Instance = null; VoiceLines.Fill = null; } }
    private void OnEnable() { GameEvents.Harvested += OnHarvest; GameEvents.Delivered += OnSold; GameEvents.Custom += OnCustom; GameEvents.MissionCompleted += OnMission; WorldClock.WeatherChanged += OnWeather; }
    private void OnDisable() { GameEvents.Harvested -= OnHarvest; GameEvents.Delivered -= OnSold; GameEvents.Custom -= OnCustom; GameEvents.MissionCompleted -= OnMission; WorldClock.WeatherChanged -= OnWeather; }
    private void OnHarvest(Cropbed b, float kg) => News("harvest");
    private void OnSold(float kg, int money) => News("sold");
    private void OnMission(MissionDef m) => News("helped");
    private void OnCustom(string type, float amount) { if (type.StartsWith("harvest_")) News("harvest"); else if (type == "homeMission") News("helped"); }
    private void OnWeather(Weather w) { if (w == Weather.Sunny && weather == Weather.Rain) clearUntil = Time.unscaledTime + Lately; weather = w; }
    public void News(string what) => news[what] = Time.unscaledTime;

    // ------------------------------------------------------------------ everybody has an [E]

    private int bumps;
    private void Update()
    {
        if ((scan -= Time.deltaTime) > 0f) return; scan = 0.5f;
        var nb = NpcBump.Instance; var me = CozyFx.Player; if (nb == null || me == null) return;
        if (nb.Bumps != bumps) { bumps = nb.Bumps; if (nb.LastBumped != null && !NpcBump.IsAnimal(nb.LastBumped)) News("bumped"); }
        foreach (var t in nb.Targets) if (t != null && (t.position - me.position).sqrMagnitude < Reach * Reach) Equip(t.gameObject);
    }

    /// <summary>Give a person their [E] unless they have one. Null: an animal, or somebody with an [E] of their own.</summary>
    public TalkPerson Equip(GameObject who)
    {
        if (who == null || NpcBump.IsAnimal(who)) return null;
        var have = who.GetComponent<Interactable>(); if (have != null) return have as TalkPerson;
        var a = who.GetComponent<Actor>(); if (a == null || a.mode == ActorMode.Driver || a.mode == ActorMode.Remote || who.GetComponent<Collider>() != null) return null;
        var col = who.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = new Vector3(0f, 0.9f, 0f); col.size = new Vector3(0.9f, 1.8f, 0.9f);   // a trigger: nobody becomes a wall
        CozyFx.SetLayer(who, 7);
        var p = who.AddComponent<TalkPerson>(); var w = who.GetComponent<TownWalker>();
        p.prompt = () => RandomMeets.WaitsFor(who) ? Loc.T("[E] Answer") : Loc.T("[E] Talk");
        p.available = () => who.activeInHierarchy && (w == null || w.Visible);
        p.use = () => { if (RandomMeets.WaitsFor(who)) RandomMeets.Instance.Open(); else Answer(who); };
        return p;
    }

    // ------------------------------------------------------------------ talking

    /// <summary>[E]: they answer. The first time a greeting and a topic, then topic after topic; after five they say goodbye.</summary>
    public VoiceLine Answer(GameObject who)
    {
        var v = VoiceLines.Instance; if (v == null || who == null) return null;
        var p = who.GetComponent<TalkPerson>(); bool fresh = p == null || Time.unscaledTime - p.lastTalk > 60f;
        if (p != null) { p.inRow = fresh ? 1 : p.inRow + 1; p.lastTalk = Time.unscaledTime; }
        v.MarkGreeted(who); Face(who, 7f); VoiceLine line;
        if (p != null && p.inRow > 5) { line = v.Ask(who, TalkTopics.Just(p.inRow % 2 == 0 ? "again" : "bye", "bye")); if (line != null) return line; }
        if (!fresh) return v.Ask(who, TalkTopics.For(Around(who))) ?? v.Ask(who, TalkTopics.Just("chat", "hello"));
        line = v.Ask(who, TalkTopics.Just("hello", "greet")); v.Ask(who, TalkTopics.For(Around(who)), true);
        return line;
    }

    /// <summary>A family opens the door: a greeting, then why you are here (they need you), what you did for them, or the news of the village. The missions are HomeMissions' own.</summary>
    public void Welcome(GameObject who, bool helped, bool asks)
    {
        var v = VoiceLines.Instance; if (v == null) return; v.Ask(who, TalkTopics.Just("hello", "greet"));
        if (asks) v.Ask(who, TalkTopics.Just("mission"), true); else if (helped) v.Ask(who, TalkTopics.Just("helped", "helped", "chat"), true); else v.Ask(who, TalkTopics.Just("chat", "fact"), true);
    }

    /// <summary>They speak first: a greeting, or right away what they think of your horse, your load, the storm.</summary>
    public VoiceLine Hail(GameObject who)
    {
        var v = VoiceLines.Instance; if (v == null) return null; var s = Around(who);
        bool topic = s.ride != "" || s.storm || s.lately.Count > 0 || Random.value < 0.35f; Face(who, 4f);
        return topic ? v.Ask(who, TalkTopics.For(s)) : v.Ask(who, TalkTopics.Just("hello", "greet"));
    }

    /// <summary>Stop, turn to somebody (you, when left out) and gesture.</summary>
    public static void Face(GameObject who, float seconds, Transform to = null)
    {
        if (who == null) return; to = to != null ? to : Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player; var w = who.GetComponent<TownWalker>();
        if (w != null) { w.Hold(seconds, to); return; }
        var a = who.GetComponent<Actor>(); if (a == null) return; a.React("talk", seconds);
        if (a.Person == null) a.React("emote-yes", seconds);
        if (to != null) { var t = who.GetComponent<TurnTo>(); if (t == null) t = who.AddComponent<TurnTo>(); t.to = to; t.left = Mathf.Min(seconds, 4f); }
    }

    // ------------------------------------------------------------------ what is going on

    /// <summary>What somebody does, from where they are and how they move.</summary>
    public static string TradeOf(GameObject who)
    {
        var a = who.GetComponent<Actor>(); string voice = VoiceLines.VoiceOf(who); if (voice == "kid") return "";
        if (a != null && a.name.StartsWith("Worker ")) return "worker";
        foreach (var s in Stalls()) if (s != null && (s.transform.position - who.transform.position).sqrMagnitude < 49f) return "keeper";
        var w = who.GetComponent<TownWalker>(); if (w != null && w.citizen != null && w.citizen.act == NpcSim.Act.Work) return "keeper";
        string trade = TradeAt(PlaceAt(who.transform.position)); if (trade != "") return trade;
        return a != null && a.mode == ActorMode.Worker ? "labour" : "farmer";
    }
    private static ShopStall[] stalls = new ShopStall[0]; private static float stallsAt = -99f;
    private static ShopStall[] Stalls() { if (Time.unscaledTime - stallsAt > 20f) { stallsAt = Time.unscaledTime; stalls = FindObjectsByType<ShopStall>(FindObjectsSortMode.None); } return stalls; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() { stalls = new ShopStall[0]; stallsAt = -99f; }

    public static WorldPoi PlaceAt(Vector3 p)
    {
        var w = OpenWorld.Instance; if (w == null || !w.IsBuilt) return null; WorldPoi best = null; float d = float.MaxValue;
        foreach (var q in w.Layout.Pois) { float dx = q.pos.x - p.x, dz = q.pos.z - p.z, x = dx * dx + dz * dz, r = Mathf.Max(q.radius, 50f) + 15f; if (x < r * r && x < d) { d = x; best = q; } }
        return best;
    }
    private static string TradeAt(WorldPoi p)
    {
        if (p == null) return "";
        switch (p.kind)
        {
            case PoiKind.Fuel: case PoiKind.RestStop: case PoiKind.Station: case PoiKind.Dealer: case PoiKind.Ferry: return "driver";
            case PoiKind.Barrage: case PoiKind.WadiDam: case PoiKind.Marqab: case PoiKind.Port: return "guard";
            case PoiKind.RedDunes: case PoiKind.Oasis: case PoiKind.CamelMarket: return "bedouin";
            case PoiKind.Silo: case PoiKind.Dairy: case PoiKind.Fodder: case PoiKind.Gin: case PoiKind.RiceMill: case PoiKind.DateFactory: case PoiKind.SugarFactory: case PoiKind.BrickKiln: case PoiKind.Quarry: return "labour";
            case PoiKind.VillageSouq: case PoiKind.Moulid: case PoiKind.BridgeCafe: return "keeper";
            default: return "";
        }
    }

    public static string RideNow()
    {
        if (AnimalRide.Riding) { string c = AnimalRide.Code; return c == "h" ? "horse" : c == "d" ? "donkey" : c == "c" ? "camel" : ""; }
        var v = Vehicle.Current; if (v == null) return "";
        return v is Tractor ? "tractor" : v.Id.Contains("bike") ? "bike" : "car";
    }

    private static readonly string[][] CropLines = { new[] { "wheat", "wheat" }, new[] { "tomato", "tomato" }, new[] { "potato", "potato" }, new[] { "onion", "onion" }, new[] { "watermelon", "watermelon" }, new[] { "alfalfa", "fodder" }, new[] { "berseem", "fodder" } };
    public TalkScene Around(GameObject who)
    {
        var c = WorldClock.Instance; float now = Time.unscaledTime;
        var s = new TalkScene { trade = TradeOf(who), hour = VoiceLines.Hour, ride = RideNow(), clear = now < clearUntil, storm = EventDirector.Instance != null && EventDirector.Instance.StormSoon, carrying = PlayerLife.Instance != null && PlayerLife.Instance.Carried != null };
        if (c != null) { s.season = c.Season; s.rain = c.Weather == Weather.Rain; s.heat = c.Weather == Weather.Heatwave; }
        foreach (var n in news) if (now - n.Value < Lately) s.lately.Add(n.Key);
        int fame = Fame; s.fame = fame >= FameStar ? "star" : fame >= FameKnown ? "known" : CozyFx.Today <= 3 ? "newcomer" : "";
        var ff = FarmFields.Instance; if (ff != null) foreach (var f in ff.Fields) foreach (var m in CropLines) if (f.plantedCrop == m[0] && !s.crops.Contains(m[1])) s.crops.Add(m[1]);
        s.homesAsk = HomeMissions.Instance != null && HomeMissions.Instance.offers.Count > 0;
        return s;
    }
    /// <summary>How well people know you: the farm's level, families helped, small kindnesses.</summary>
    public static int Fame => (FarmLevel.Instance != null ? FarmLevel.Instance.Level : 1) - 1 + (HomeMissions.Instance != null ? HomeMissions.Instance.HelpedCount : 0) + RandomMeets.Kindness / 4;

    /// <summary>{home}, {place}, {good}: a family that asks for help first, else any; a place that is not this one; a crop of the map. ar and en, one line each.</summary>
    private static string FillNames(string both)
    {
        int cut = both.IndexOf('\n'); string ar = both.Substring(0, cut), en = both.Substring(cut + 1); var h = HomeMissions.Instance;
        if (ar.Contains("{home}") && h != null && h.File != null && h.File.homes.Length > 0)
        {
            var d = h.File.homes[Random.Range(0, h.File.homes.Length)]; if (en.Contains("needs a hand") && h.offers.Count > 0) { int n = Random.Range(0, h.offers.Count); foreach (var o in h.offers) if (n-- == 0) { d = h.Def(o.Key) ?? d; break; } }
            ar = ar.Replace("{home}", Loc.Of(d.nameAr)); en = en.Replace("{home}", d.nameEn);
        }
        var w = OpenWorld.Instance;
        if (ar.Contains("{place}") && w != null && w.IsBuilt && w.Layout.Pois.Count > 0) { var p = w.Layout.Pois[Random.Range(0, w.Layout.Pois.Count)]; for (int i = 0; i < 8 && (p.kind == PoiKind.Farm || p.kind == PoiKind.Land); i++) p = w.Layout.Pois[Random.Range(0, w.Layout.Pois.Count)]; ar = ar.Replace("{place}", Loc.Of(p.nameAr)); en = en.Replace("{place}", p.nameEn); }
        var eco = EconomyManager.Instance; var crops = eco != null ? eco.AvailableFieldCrops() : null;
        if (ar.Contains("{good}") && crops != null && crops.Count > 0) { var c = crops[Random.Range(0, crops.Count)]; ar = ar.Replace("{good}", Bare(Loc.Of(c.nameAr))); en = en.Replace("{good}", c.nameEn.ToLowerInvariant()); }
        // no world yet: still a whole sentence
        ar = ar.Replace("{home}", "الجيران").Replace("{place}", "السوق").Replace("{good}", "القمح"); en = en.Replace("{home}", "The neighbours").Replace("{place}", "the market").Replace("{good}", "wheat");
        return ar + "\n" + en;
    }
    /// <summary>The bare name of a crop: without brackets, its second word and an article.</summary>
    private static string Bare(string n) { int k = n.IndexOf('('); if (k > 0) n = n.Substring(0, k); n = n.Trim(); k = n.IndexOf(' '); if (k > 0) n = n.Substring(0, k); return n.Length > 3 && n[0] == (char)0x627 && n[1] == (char)0x644 ? n.Substring(2) : n; }
}
