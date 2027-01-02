using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small things to do where the map had nothing: beside the roads and in the quiet corners of the settlements somebody sits at a
/// tea fire, a car is stuck, a fence is down, a cat waits, somebody wants a lift. Places are found once the map is built (every
/// stretch with no door, shop or activity within Gap metres gets one), objects exist only near a player. Each spot pays once a
/// day; on a shared farm the host pays (action "road.use") and the day marks travel in their own section.
/// Lines: Data/Voices/roadside.json (the recorded versions are used once they are in the voice lines, categories road_*).
/// Saved: mazraa.road.{region}.d{index} = day used, mazraa.road.lift = "region|index|place".
/// </summary>
[MazraaSystem(86)]
public class Roadside : MonoBehaviour
{
    public static Roadside Instance { get; private set; }
    public const float Gap = 75f;
    private const string Root = "mazraa.road.", LiftKey = "mazraa.lift.road";   // each player's own passenger: outside what the host syncs
    public static readonly string[] Kinds = { "tea", "car", "well", "bell", "fruit", "fence", "cat", "radio", "lift", "peddler", "stranger" };
    private static readonly string[] RoadKinds = { "car", "lift", "fruit", "fence", "tea", "peddler", "well", "stranger" };
    private static readonly string[] TownKinds = { "cat", "radio", "tea", "peddler", "well", "stranger", "fence" };
    [Serializable] private class Line { public string id, region, cat, voice, ar, en; }
    [Serializable] private class Lines { public Line[] lines; }

    public class Spot { public int index; public string kind; public Vector3 pos; public float yaw; public GameObject go, person, thing; public int presses; }
    public readonly List<Spot> Spots = new List<Spot>();
    /// <summary>What was there before: house doors, place activities, shops, land signs.</summary>
    public readonly List<Vector3> Sources = new List<Vector3>();
    public CozyPanel Panel { get; private set; }
    private Lines text;
    private string built;
    private float timer;
    private Spot asking;
    private GameObject beacon;

    private static string K => Root + Regions.CurrentId + ".d";

    private void Awake()
    {
        Instance = this;
        var json = Resources.Load<TextAsset>("Data/Voices/roadside");
        text = json != null ? JsonUtility.FromJson<Lines>(json.text) : new Lines { lines = new Line[0] };
        Panel = new CozyPanel(transform, "Roadside UI", 860f);
        NetActions.Register("road.use", NetPermission.Helper, OnUse, 4f);
        NetWorld.Register(new SaveKeysSection("road", 2f, () => { }, Root));
        if (!HudLines.Status.Contains(HudLine)) HudLines.Status.Add(HudLine);
        GameEvents.NewGameStarted += OnNewGame;
    }
    private void OnDestroy()
    {
        GameEvents.NewGameStarted -= OnNewGame; HudLines.Status.Remove(HudLine);
        if (Instance == this) Instance = null;
    }
    private void OnNewGame() { SaveData.DeletePrefix(Root); built = null; }

    // ------------------------------------------------------------------ where

    public static bool Covered(Vector3 p, List<Vector3> things, float r)
    {
        foreach (var t in things) { float x = t.x - p.x, z = t.z - p.z; if (x * x + z * z < r * r) return true; }
        return false;
    }

    /// <summary>The walk over the map that is judged: every 25 m of every road beyond the farm, and rings around every settlement and landmark.</summary>
    public static List<(Vector3 pos, Vector3 side, bool town)> Samples(OpenWorld w)
    {
        var l = new List<(Vector3, Vector3, bool)>();
        foreach (var p in w.Layout.Pois)
        {
            if (p.kind == PoiKind.Farm || p.kind == PoiKind.Land) continue;
            l.Add((p.arrival, Vector3.forward, true));
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                l.Add((p.pos + d * Mathf.Max(12f, p.radius * 0.7f), d, true));
            }
        }
        foreach (var r in w.Layout.Roads)
        {
            if (r.ferry || r.inCore) continue;
            float walked = 25f;
            for (int i = 1; i < r.path.Count; i++)
            {
                Vector3 a = r.path[i - 1], b = r.path[i], d = b - a; d.y = 0f; float len = d.magnitude;
                if (len < 0.01f) continue;
                d /= len;
                for (; walked <= len; walked += 25f) l.Add((a + d * walked, new Vector3(d.z, 0f, -d.x) * (r.width * 0.5f + 3.5f), false));
                walked -= len;
            }
        }
        return l;
    }

    /// <summary>Find the quiet places of the built map. The same map always gives the same spots.</summary>
    public void Plan()
    {
        var w = OpenWorld.Instance; if (w == null || !w.IsBuilt) return;
        ClearAll(); built = w.BuiltRegion;
        Sources.Clear();
        foreach (var h in w.Homes) Sources.Add(h.door);
        foreach (var a in w.Actions) if (a != null) Sources.Add(a.transform.position);
        foreach (var s in FindObjectsByType<TownShop>(FindObjectsSortMode.None)) Sources.Add(s.transform.position);
        foreach (var s in FindObjectsByType<WorldLandSign>(FindObjectsSortMode.None)) Sources.Add(s.transform.position);
        var have = new List<Vector3>(Sources);
        int road = 0, town = 0;
        // every settlement and landmark has one of its own, whether or not doors stand there
        foreach (var p in w.Layout.Pois)
        {
            if (p.kind == PoiKind.Farm || p.kind == PoiKind.Land) continue;
            Vector3 at;
            if (!Free(w, p.pos + Quaternion.Euler(0f, 30f + Spots.Count * 70f, 0f) * Vector3.forward * Mathf.Max(12f, p.radius * 0.6f), Vector3.forward, true, out at) || Covered(at, have, 12f)) continue;
            Add(Spots.Count == 0 ? "bell" : TownKinds[town++ % TownKinds.Length], at, p.pos, have);
        }
        foreach (var s in Samples(w))
        {
            if (Covered(s.pos, have, Gap)) continue;
            Vector3 at;
            if (!Free(w, s.pos, s.side, s.town, out at)) continue;
            Add(s.town ? TownKinds[town++ % TownKinds.Length] : RoadKinds[road++ % RoadKinds.Length], at, s.pos, have);
        }
    }

    private void Add(string kind, Vector3 at, Vector3 towards, List<Vector3> have)
    {
        Vector3 face = towards - at; face.y = 0f;
        Spots.Add(new Spot { index = Spots.Count, kind = kind, pos = at, yaw = face.sqrMagnitude > 0.1f ? Quaternion.LookRotation(face).eulerAngles.y : 0f });
        have.Add(at);
    }

    private bool Free(OpenWorld w, Vector3 near, Vector3 side, bool town, out Vector3 at)
    {
        Vector3 d = town ? side : side.normalized, out_ = town ? Vector3.zero : side;
        for (int i = 0; i < 48; i++)
        {
            at = i < 2 && !town ? near + out_ * (i == 0 ? 1f : -1f)
                : near + Quaternion.Euler(0f, i * 61f, 0f) * d * (3f + i * 0.9f % 30f);
            if (!w.HasGroundAt(at) || w.RoadNear(at, 1.2f) || !w.DryOpenGround(at, 1.6f) || Covered(at, Sources, 6f)) continue;
            at = w.OnGround(at);
            return true;
        }
        at = near;
        return false;
    }

    // ------------------------------------------------------------------ the spot

    public static bool UsedToday(int index) => SaveData.GetInt(K + index, -1) == CozyFx.Today;

    private static string Prompt(string kind)
    {
        switch (kind)
        {
            case "tea": return "[E] Sit and drink tea";
            case "car": return "[E] Push the car";
            case "well": return "[E] Drink from the well";
            case "bell": return "[E] Ring the school bell";
            case "fruit": return "[E] Pick fruit";
            case "fence": return "[E] Fix the fence";
            case "cat": return "[E] Feed the cat";
            case "radio": return "[E] Listen to the radio";
            case "lift": return "[E] Offer a lift";
            case "peddler": return "[E] Help the seller";
            default: return "[E] Ask what happened";
        }
    }

    public static string VoiceFor(string kind) => kind == "tea" || kind == "fruit" || kind == "radio" ? "elder" : kind == "well" || kind == "peddler" ? "woman"
        : kind == "bell" || kind == "cat" ? "kid" : kind == "lift" ? "youth" : "man";

    /// <summary>The person of a spot says its line: the recording when there is one, else the words over their head.</summary>
    private void Speak(Spot s, bool done)
    {
        if (s.person == null) return;
        string cat = "road_" + s.kind + (done ? "_done" : ""), region = Regions.IsEgypt ? "eg" : "sa";
        PersonFace.Speak(s.person, 3f);
        if (VoiceLines.Say(cat, s.person, VoiceFor(s.kind)) != null) return;
        var line = Array.Find(text.lines, x => x.cat == cat && x.region == region);
        if (line == null) return;
        var label = CozyFx.DataLabel(null, s.person.transform.position + Vector3.up * 2.35f, () => VoiceLines.Broken(Loc.Pick(line.en, line.ar)), 2.2f, Color.white);
        Destroy(label.gameObject, 5f);
    }

    public void Make(Spot s)
    {
        s.go = new GameObject("Roadside " + s.kind + " " + s.index);
        s.go.transform.SetParent(transform, false);
        s.pos = Clear(s.pos);
        s.go.transform.SetPositionAndRotation(s.pos, Quaternion.Euler(0f, s.yaw, 0f));
        var t = s.go.transform; s.presses = 0;
        switch (s.kind)
        {
            case "tea": s.thing = Prop("fire", t, 0f, 0.6f); Place("Props/TeaSet", Prop("mat", t, 1.4f, 0f).transform, 0f, 0.06f, 0f); break;
            case "car": s.thing = StuckCar(t, s.index); break;
            case "well": s.thing = Prop("v_well", t, 0f, -0.6f); break;
            case "bell":   // a frame with the bell hanging in it
                var wood = Build.Mat(new Color(0.35f, 0.25f, 0.18f), 0.2f); var brass = Build.Mat(new Color(0.75f, 0.58f, 0.22f), 0.7f, 0.9f);
                foreach (float x in new[] { -0.55f, 0.55f })
                {
                    Build.Part(PrimitiveType.Cube, t, new Vector3(x, 1.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), wood);
                    var post = new GameObject("Bell post"); post.transform.SetParent(t, false); Solid(post, x, 1.1f, 0f, 0.2f, 2.2f, 0.2f);
                }
                Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 2.2f, 0f), new Vector3(1.35f, 0.14f, 0.16f), wood);
                s.thing = Place("Props/Bell", t, 0f, 1.69f, 0f);
                if (s.thing != null) break;
                s.thing = Build.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.88f, 0f), new Vector3(0.34f, 0.18f, 0.34f), brass);
                Build.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.69f, 0f), new Vector3(0.48f, 0.04f, 0.48f), brass); break;
            case "fruit": Prop("palm", t, 0f, -1.2f); s.thing = Prop("sack", t, 0.6f, 0.2f); break;
            case "fence": s.thing = Prop("fence", t, 0f, -0.3f); if (s.thing != null && !UsedToday(s.index)) { s.thing.transform.localRotation = Quaternion.Euler(-55f, 0f, 0f); FenceDown(s, true); } break;
            case "cat":
                var cat = Actor.Spawn("cat", 0.5f, true, ActorMode.Stand, s.pos, t);
                s.thing = cat != null ? cat.gameObject : null; break;
            case "radio":
                var drum = Place("Props/DrumRed", t, 0f, 0f, -0.4f);
                if (drum != null) { Solid(drum, 0f, 0.45f, 0f, 0.65f, 0.9f, 0.65f); s.thing = Place("Props/Radio", t, 0f, 0.9f, -0.4f); if (s.thing != null) break; }
                Prop("crates", t, 0f, -0.4f); s.thing = Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 1.05f, -0.4f), new Vector3(0.5f, 0.3f, 0.2f), Build.Mat(new Color(0.45f, 0.16f, 0.12f), 0.4f)); break;
            case "peddler": s.thing = Prop("crates", t, 0.9f, 0.3f); break;
            case "stranger": s.thing = Prop("sack", t, 0.6f, 0.4f); break;
            case "lift": Prop("sack", t, -1.9f, 0.5f); break;   // the traveller's bag
        }
        s.person = Person(s, new Vector3(-1.1f, 0f, 0.2f), s.kind == "well" || s.kind == "peddler");
        CozyFx.MakeInteractable(s.go, new Vector3(0f, 0.9f, 0f), new Vector3(3f, 1.8f, 2.4f),
            () => UsedToday(s.index) ? Loc.T("Done for today") : Loc.T(Prompt(s.kind)), () => Use(s));
        s.go.GetComponent<BoxCollider>().isTrigger = true;
    }

    // a wall, a tree or a stall may stand where the map walk only saw open ground: step beside it
    private static Vector3 Clear(Vector3 at)
    {
        var w = OpenWorld.Instance;
        for (int i = 0; i < 24; i++)
        {
            Vector3 p = i == 0 ? at : w.OnGround(at + Quaternion.Euler(0f, i * 61f, 0f) * Vector3.forward * (1.5f + i * 0.4f));
            if (!w.RoadNear(p, 1.2f) && !Physics.CheckCapsule(p + Vector3.up * 1.8f, p + Vector3.up * 2.2f, 1.3f, ~0, QueryTriggerInteraction.Ignore)) return p;
        }
        return at;
    }

    private static GameObject Place(string model, Transform parent, float x, float y, float z)
    {
        var go = MazraaModels.Spawn(model, parent);
        if (go != null) go.transform.localPosition = new Vector3(x, y, z);
        return go;
    }

    private static GameObject Prop(string id, Transform parent, float x, float z)
    {
        var go = new GameObject("Farm prop " + id);
        go.transform.SetParent(parent, false);
        Vector3 at = parent.TransformPoint(new Vector3(x, 0f, z));
        go.transform.position = Build.OnGround(at);
        FarmProps.Make(id, go.transform);
        // nobody walks or drives through it (flat things like the mat stay open)
        switch (id)
        {
            case "v_well": Solid(go, 0f, 0.9f, 0f, 2.2f, 1.8f, 2.2f); break;   // up over the posts
            case "fire": Solid(go, 0f, 0.25f, 0f, 1.1f, 0.5f, 1.1f); break;
            case "palm": Solid(go, 0f, 1.5f, 0f, 0.5f, 3f, 0.5f); break;
            case "crates": Solid(go, 0.5f, 0.6f, 0.05f, 1.9f, 1.2f, 0.7f); break;
            case "sack": Solid(go, 0f, 0.4f, 0f, 0.7f, 0.8f, 0.7f); break;
            case "fence": Solid(go, 0f, 0.75f, 0f, 2.75f, 2f, 0.24f); break;   // taller than the posts: the ground rises and falls along it
        }
        return go;
    }

    // a real car off the road, the same one for the same spot on every machine
    private static GameObject StuckCar(Transform parent, int seed)
    {
        VehicleDef d = null;
        for (int i = 0; i < 32 && (d == null || (d.kind != "car" && d.kind != "pickup")); i++) d = VehicleCatalogue.TrafficPick(Regions.CurrentId, seed + i * 31);
        var go = new GameObject("Stuck car");
        go.transform.SetParent(parent, false);
        go.transform.position = Build.OnGround(parent.TransformPoint(new Vector3(0f, 0f, -0.4f)));
        if (d == null) return go;
        VehicleModel.ApplyManifest(d);
        VehicleModel.Build(d, go.transform, 0f, false);
        Solid(go, 0f, d.height * 0.5f, 0f, d.width, d.height, d.length);
        return go;
    }

    /// <summary>A leaning fence is a ramp one walks up: while it is down an upright box stands over the whole of it.</summary>
    private static void FenceDown(Spot s, bool down)
    {
        var own = s.thing.GetComponent<BoxCollider>(); if (own != null) own.enabled = !down;
        var had = s.go.transform.Find("Down fence"); if (had != null) Destroy(had.gameObject);
        if (!down) return;
        var g = new GameObject("Down fence"); g.transform.SetParent(s.go.transform, false); g.transform.localPosition = s.thing.transform.localPosition;
        Solid(g, 0f, 0.75f, -0.45f, 2.75f, 2f, 1.25f);
    }

    private static void Solid(GameObject go, float x, float y, float z, float w, float h, float d)
    {
        var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(x, y, z); c.size = new Vector3(w, h, d);
    }

    private GameObject Person(Spot s, Vector3 local, bool woman)
    {
        var pos = Build.OnGround(s.go.transform.TransformPoint(local));
        string voice = VoiceFor(s.kind);
        var a = Actor.Spawn("Characters/character-" + (woman ? "female-b" : "male-" + (voice == "kid" ? "a" : "c")), voice == "kid" ? 1.15f : 1.65f, true, ActorMode.Stand, pos, s.go.transform);
        if (a == null) return null;
        if (voice == "kid") NpcWardrobe.DressRegional(a.gameObject, false, s.index);
        else AppearancePanel.DressNpc(a.gameObject, woman, s.index * 13 + 5);
        a.transform.rotation = s.go.transform.rotation;
        return a.gameObject;
    }

    // ------------------------------------------------------------------ doing it

    /// <summary>E on a spot.</summary>
    public void Use(Spot s)
    {
        if (s == null || s.go == null) return;
        if (UsedToday(s.index)) { Speak(s, true); return; }
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        var needs = PlayerNeeds.Instance;
        switch (s.kind)
        {
            case "car":
                if (++s.presses < 3) { if (s.thing != null) s.thing.transform.position += s.go.transform.forward * 0.7f; if (s.presses == 1) Speak(s, false); else CozyFx.Alert(Loc.T("Push once more")); return; }
                break;
            case "fence":
                if (++s.presses < 3) { if (s.thing != null) s.thing.transform.localRotation = Quaternion.Euler(-55f + s.presses * 25f, 0f, 0f); if (s.presses == 1) Speak(s, false); else CozyFx.Alert(Loc.T("One more post")); return; }
                if (s.thing != null) { s.thing.transform.localRotation = Quaternion.identity; FenceDown(s, false); }
                break;
            case "lift": Offer(s); return;
            case "peddler": Ask(s, "Gather the crates with them", "Buy a crate from them"); return;
            case "stranger": Ask(s, "Take it to the owner", "Leave it at the shop nearby"); return;
            case "tea": if (needs != null) needs.Refresh(0.2f, 0.1f); break;
            case "well":
                if (needs != null) needs.Refresh(0f, 0.3f);
                if (PlayerLife.Instance != null) { var m = PlayerLife.Instance.Model; m.hydration = Mathf.Clamp01(m.hydration + 0.5f); }
                break;
            case "cat": CozyFx.Hearts(s.pos + Vector3.up * 0.8f); break;
            case "bell":
                for (int i = 0; i < 3; i++)
                {
                    var kid = Actor.Spawn("Characters/character-male-a", 1.15f, true, ActorMode.Wander, s.pos + s.go.transform.forward * (2f + i), s.go.transform);
                    if (kid == null) break;
                    kid.home = s.pos; kid.radius = 4f; kid.speed = 1.6f; NpcWardrobe.DressRegional(kid.gameObject, false, i + 1);
                }
                break;
        }
        Speak(s, s.kind == "car" || s.kind == "fence");
        NetActions.Do("road.use", s.index.ToString(), "0");
    }

    /// <summary>What a spot pays. choice: the answer of an encounter, or 2 for a lift that arrived.</summary>
    public static int Pay(string kind, int choice) => kind == "car" ? Prices.Reward(60) : kind == "fence" ? Prices.Reward(45) : kind == "bell" ? 0
        : kind == "lift" ? Prices.Reward(90) : kind == "peddler" ? (choice == 1 ? Prices.Reward(35) : -Prices.Cost(15)) : kind == "stranger" ? (choice == 1 ? Prices.Reward(50) : Prices.Reward(15)) : 0;

    private string OnUse(NetActor who, string[] a)
    {
        int i, choice;
        if (a.Length < 2 || !int.TryParse(a[0], out i) || !int.TryParse(a[1], out choice)) return null;
        var w = OpenWorld.Instance;
        if (built == null && w != null && w.IsBuilt) Plan();
        if (i < 0 || i >= Spots.Count || UsedToday(i)) return null;
        string kind = Spots[i].kind; int money = Pay(kind, choice);
        var eco = EconomyManager.Instance;
        if (eco != null)
        {
            if (money < 0 && !eco.Spend(-money)) return "Not enough money";
            if (money > 0) using (Ledger.As(Ledger.Rewards)) eco.AddMoney(money);
            if (kind == "fruit" || (kind == "peddler" && choice == 2)) eco.AddGood(Regions.IsEgypt ? "orange" : "dates", kind == "fruit" ? 3f : 6f);
        }
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(6f);
        SaveData.SetInt(K + i, CozyFx.Today);
        SaveData.Save();
        NetWorld.MarkDirty("road");
        if (money > 0) CozyFx.Alert(Loc.Display(Loc.Raw("On the road") + "  +" + money.ToString("N0") + " " + Loc.Raw("SAR")));
        GameEvents.RaiseCustom("roadside", 1f);
        return null;
    }

    // ------------------------------------------------------------------ a choice

    private void Ask(Spot s, string a, string b)
    {
        asking = s; Speak(s, false);
        Panel.Open();
        var lines = new List<string> { "[1] " + Loc.Raw(a), "[2] " + Loc.Raw(b) };
        var line = Array.Find(text.lines, x => x.cat == "road_" + s.kind && x.region == (Regions.IsEgypt ? "eg" : "sa"));
        if (line != null) { lines.Insert(0, ""); lines.Insert(0, Loc.Pick(line.en, line.ar)); }
        Panel.Show(Loc.Raw("On the road"), lines, "[1] " + Loc.Raw(a) + "   [2] " + Loc.Raw(b) + "   " + Loc.Raw("[Esc] Not now"));   // each key with its words: the phone makes a button of each
    }
    public bool Asking => asking != null;

    public void Choose(int n)
    {
        var s = asking; if (s == null || n < 1 || n > 2) return;
        asking = null; Panel.Close();
        int money = Pay(s.kind, n);
        if (money < 0 && (EconomyManager.Instance == null || EconomyManager.Instance.Money < -money)) { CozyFx.Alert(Loc.T("Not enough money")); return; }
        Speak(s, true);
        NetActions.Do("road.use", s.index.ToString(), n.ToString());
    }

    // ------------------------------------------------------------------ a lift

    public static string Lift => SaveData.GetString(LiftKey, "");
    private static WorldPoi LiftTarget(out int spot)
    {
        spot = -1;
        var p = Lift.Split('|'); var w = OpenWorld.Instance;
        if (p.Length < 3 || w == null || !w.IsBuilt || p[0] != Regions.CurrentId || !int.TryParse(p[1], out spot)) return null;
        return w.Layout.Pois.Find(x => x.id == p[2]);
    }

    private void Offer(Spot s)
    {
        var w = OpenWorld.Instance; if (w == null) return;
        var far = w.Layout.Pois.FindAll(p => p.kind != PoiKind.Farm && p.kind != PoiKind.Land && (p.arrival - s.pos).magnitude > 250f);
        if (far.Count == 0) return;
        far.Sort((a, b) => (a.arrival - s.pos).sqrMagnitude.CompareTo((b.arrival - s.pos).sqrMagnitude));
        var to = far[(s.index + CozyFx.Today) % Mathf.Min(4, far.Count)];
        SaveData.SetString(LiftKey, Regions.CurrentId + "|" + s.index + "|" + to.id); SaveData.Save();
        Speak(s, false);
        if (s.person != null) s.person.SetActive(false);
        CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("Drop them at {0}"), Loc.Pick(to.nameEn, to.nameAr)) + " - " + Loc.Raw(Vehicle.Current != null ? "Drive there - they sit in the back" : "Take a vehicle to give the lift")));
    }

    private string hud;
    private string HudLine() => hud;

    private void LiftStep()
    {
        int spot; var to = LiftTarget(out spot);
        if (to == null) { hud = null; if (beacon != null) Destroy(beacon); return; }
        Vector3 me = Vehicle.Current != null ? Vehicle.Current.transform.position : CozyFx.Player.position, left = to.arrival - me; left.y = 0f;
        hud = Loc.Display(string.Format(Loc.Raw("Drop them at {0}"), Loc.Pick(to.nameEn, to.nameAr)) + "  " + Mathf.RoundToInt(left.magnitude / 5f) * 5 + " " + Loc.Raw("m"));
        if (beacon == null)
        {
            beacon = new GameObject("Lift beacon"); beacon.transform.SetParent(transform, false);
            Build.Part(PrimitiveType.Cylinder, beacon.transform, new Vector3(0f, 9f, 0f), new Vector3(0.12f, 6f, 0.12f), Build.Mat(new Color(0.4f, 0.8f, 1f), 0.2f, 0f, new Color(0.4f, 1f, 1.8f)), "Light");
            MinimapIcon.Add(beacon, MinimapIconKind.Custom, new Color(0.4f, 0.8f, 1f), "!", 22f);
        }
        beacon.transform.position = Build.OnGround(to.arrival);
        if (Vehicle.Current == null || left.magnitude > 20f) return;
        SaveData.DeleteKey(LiftKey); Destroy(beacon); hud = null;
        if (spot >= 0 && spot < Spots.Count)
        {
            var line = Array.Find(text.lines, x => x.cat == "road_lift_done" && x.region == (Regions.IsEgypt ? "eg" : "sa"));
            if (line != null) CozyFx.Alert(Loc.Display(Loc.Pick(line.en, line.ar)));
            NetActions.Do("road.use", spot.ToString(), "2");
        }
    }

    // ------------------------------------------------------------------ each frame

    private void ClearAll()
    {
        foreach (var s in Spots) if (s.go != null) Destroy(s.go);
        Spots.Clear(); asking = null; hud = null;
    }

    private void Update()
    {
        if (asking != null)
        {
            if (!Panel.IsOpen || Panel.CloseRequested) { asking = null; Panel.Close(); }
            else if (Time.frameCount != Panel.OpenedFrame) { int d = CozyKeys.Digit(); if (d > 0) Choose(d); }
        }
        timer -= Time.deltaTime; if (timer > 0f) return; timer = 0.5f;
        var w = OpenWorld.Instance; if (w == null || !w.IsBuilt || CozyFx.Player == null) return;
        if (built != w.BuiltRegion) Plan();
        LiftStep();
        Vector3 me = Vehicle.Current != null ? Vehicle.Current.transform.position : CozyFx.Player.position;
        int made = 0;
        foreach (var s in Spots)
        {
            float x = s.pos.x - me.x, z = s.pos.z - me.z, far = x * x + z * z;
            if (s.go != null) { if (far > 140f * 140f) { Destroy(s.go); s.go = null; } }
            else if (far < 100f * 100f && made == 0) { Make(s); made++; }   // one a tick: no hitch
        }
    }
}
