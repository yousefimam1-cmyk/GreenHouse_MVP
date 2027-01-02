using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Small things that happen with people: somebody waves and calls you over, offers tea or dates, asks a favour, bargains, jokes about
/// your driving, warns of a storm, wants a lift or a race, gives you something, has lost a goat, has an offer, complains about your
/// parking; and two people chat with each other. One at a time, minutes apart, longer when you walk past them. You answer with [E] and
/// one of two choices, or walk on: nothing bad comes of it. Each player meets people on their own screen; money, seeds and feed are
/// given and taken by the host (NetActions "meet"). Saved: mazraa.meets.good (kindness), mazraa.meets.owed (lent money coming back).
/// </summary>
[MazraaSystem(85)]
public class RandomMeets : MonoBehaviour
{
    public static RandomMeets Instance { get; private set; }

    public class Kind
    {
        public string id, voices, yes, no; public float weight, rest;   // rest: seconds before the same thing can happen again
        public Func<GameObject, bool> fits;
        public float last = -9999f;
    }
    private const string Root = "mazraa.meets.";
    public const float Near = 4.5f, Lost = 28f, Patience = 28f, Gap = 80f;
    public static bool Enabled = true;

    public enum Phase { None, Call, Choice, Task, Leave }
    public Phase State { get; private set; }
    public Kind Now { get; private set; }
    public GameObject Who { get; private set; }
    public GameObject Goat { get; private set; }
    public Vector3 Goal { get; private set; }
    public CozyPanel Panel { get; private set; }
    /// <summary>How the last one ended: yes, no, done, lost, ignored, gone, chat.</summary>
    public string Ended { get; private set; } = "";
    public string EndedKind { get; private set; } = "";
    public int Count { get; private set; }

    private float next = 45f, left, slow; private int passedBy; private GameObject mark, flag, second; private Vector3 from; private Vehicle car; private bool riding, asked; private float driven; private Vector3 lastCar; private int chat; private string crop = "";

    public static int Kindness => SaveData.GetInt(Root + "good", 0);
    public static bool WaitsFor(GameObject who) => Instance != null && Instance.State == Phase.Call && Instance.Who == who && Instance.Now.id != "pair";

    public readonly List<Kind> Kinds = new List<Kind>();

    private void Awake()
    {
        Instance = this; Panel = new CozyPanel(transform, "Meet UI", 760f);
        Add("tea", "emw", 3f, 500f, "Yes, with pleasure", "Another time, thank you", w => !Night);
        Add("dates", "emwk", 2.5f, 500f, "Taste one", "No, thank you", w => !Night);
        Add("favour", "emw", 1.5f, 900f, "Lend a little money", "Sorry, not today", w => Eco != null && Eco.Money > Prices.Reward(60));
        Add("bargain", "emw", 2f, 600f, "Buy the seeds at half price", "Not today", w => Crop() != "");
        Add("joke", "emy", 2f, 600f, "Teach me then", "I drive just fine", w => ParkedNear(w, 25f) != null || PeopleTalk.RideNow() != "");
        Add("warn", "emwy", 25f, 400f, "Yes, let's close up", "I can manage alone", w => EventDirector.Instance != null && EventDirector.Instance.StormSoon);
        Add("race", "yk", 6f, 500f, "Ready, go", "Not now", w => !Night && Vehicle.Current == null && FindGoal(w));
        Add("lift", "emwy", 2.5f, 700f, "Get in", "I'm going another way", w => ParkedNear(w, 18f) != null);
        Add("gift", "emwk", 1.2f, 1200f, "Thank you, that's kind", "Keep it for yourself", w => Kindness >= 2 && Crop() != "");
        Add("animal", "emwk", 2f, 900f, "I'll help you look", "I haven't seen it", w => !Night && Vehicle.Current == null);
        Add("deal", "emw", 5f, 600f, "Take the offer", "Let me think", w => Crop() != "" && PeopleTalk.TradeOf(w) == "keeper");
        Add("park", "emwy", 2f, 900f, "Sorry, I'll move it", "It's fine there", w => ParkedNear(w, 9f) != null);
        Add("wave", "emwyk", 4f, 120f, "", "", w => true);
        Add("pair", "emwyk", 7f, 120f, "", "", w => Partner(w) != null);
        NetActions.Register("meet", NetPermission.Helper, OnMeet, 2f);
        GameEvents.NewGameStarted += OnNewGame;
    }
    private void OnDestroy() { GameEvents.NewGameStarted -= OnNewGame; NetActions.Unregister("meet"); if (Instance == this) Instance = null; }
    private void OnNewGame() { End("gone"); SaveData.DeletePrefix(Root); passedBy = 0; next = 60f; foreach (var k in Kinds) k.last = -9999f; }
    private void Add(string id, string voices, float weight, float rest, string yes, string no, Func<GameObject, bool> fits) => Kinds.Add(new Kind { id = id, voices = voices, weight = weight, rest = rest, yes = yes, no = no, fits = fits });

    private static EconomyManager Eco => EconomyManager.Instance;
    private static bool Night { get { float h = VoiceLines.Hour; return h >= 22f || h < 5f; } }
    private static Transform Me => Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player;
    private static char Letter(GameObject who) { string v = VoiceLines.VoiceOf(who); return v == "youth" ? 'y' : v[0]; }
    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
    private string Crop() { var c = Eco != null ? Eco.AvailableFieldCrops() : null; return crop = c != null && c.Count > 0 ? c[Random.Range(0, c.Count)].id : ""; }
    /// <summary>Your vehicle standing near somebody, with nobody in it.</summary>
    private static Vehicle ParkedNear(GameObject who, float range)
    {
        Vehicle best = null; if (Vehicle.Current != null) return null;
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) { float d = Flat(v.transform.position, who.transform.position); if (!v.IsDriving && !v.RemoteDriven && Mathf.Abs(v.Speed) < 0.3f && d < range) { range = d; best = v; } }
        return best;
    }
    private bool FindGoal(GameObject who)
    {
        Vector3 a = who.transform.position + Vector3.up; float turn = Random.Range(0f, 360f);
        foreach (float far in new[] { 26f, 20f, 14f })   // a village street is seldom clear for the long run
        for (int i = 0; i < 24; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, turn + i * 15f, 0f) * Vector3.forward, g = Build.OnGround(who.transform.position + dir * far);
            if (Mathf.Abs(g.y - who.transform.position.y) > 2f || !StuckRescue.Clear(g, 0.8f) || !StuckRescue.Clear(Build.OnGround(who.transform.position + dir * (far * 0.5f)), 0.8f) || Physics.Linecast(a, g + Vector3.up, ~((1 << 8) | (1 << 7) | (1 << 6)), QueryTriggerInteraction.Ignore)) continue;
            Goal = g; return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ who

    /// <summary>Somebody without a job of their own right now: visible, standing on their feet, not part of a story.</summary>
    private static bool Free(GameObject who)
    {
        if (who == null || !who.activeInHierarchy || who.GetComponent<TalkPerson>() == null) return false;
        var w = who.GetComponent<TownWalker>(); if (w != null && (!w.Visible || w.Held)) return false;
        var b = who.GetComponent<BumpReaction>(); return b == null || !b.Busy;
    }
    private static GameObject Partner(GameObject who)
    {
        foreach (var t in NpcBump.Instance.Targets) if (t != null && t.gameObject != who && Free(t.gameObject) && Flat(t.position, who.transform.position) < 5f) return t.gameObject;
        return null;
    }

    /// <summary>Choose something that fits the people around and start it. kind: only this one (tests, robot).</summary>
    public bool TryStart(string kind = null, GameObject person = null)
    {
        var nb = NpcBump.Instance; var me = Me; if (nb == null || me == null || State != Phase.None) return false;
        var can = new List<KeyValuePair<Kind, GameObject>>(); float all = 0f;
        foreach (var t in nb.Targets)
        {
            if (t == null || (person != null && t.gameObject != person) || Flat(t.position, me.position) > 14f || !Free(t.gameObject)) continue;
            char v = Letter(t.gameObject);
            foreach (var k in Kinds) if (k.voices.IndexOf(v) >= 0 && (kind == null ? Time.unscaledTime - k.last > k.rest : k.id == kind) && (kind != null || CanBeHeard(k, t.gameObject)) && k.fits(t.gameObject)) { can.Add(new KeyValuePair<Kind, GameObject>(k, t.gameObject)); all += k.weight; }
        }
        if (can.Count == 0) return false;
        float r = Random.value * all; var pick = can[can.Count - 1]; foreach (var c in can) if ((r -= c.Key.weight) <= 0f) { pick = c; break; }
        Begin(pick.Key, pick.Value); return true;
    }

    /// <summary>People start only what they can say aloud (a kind with a recorded question for their voice).</summary>
    private static bool CanBeHeard(Kind k, GameObject who) { var v = VoiceLines.Instance; return k.yes == "" || v == null || v.Picker.Heard(Regions.IsEgypt, k.id, VoiceLines.VoiceOf(who)); }

    private void Begin(Kind k, GameObject who)
    {
        Now = k; Who = who; State = Phase.Call; left = Patience; asked = false; from = who.transform.position; k.last = Time.unscaledTime; Count++; second = null; chat = 0; riding = false; Ended = "";
        if (k.id == "race" && !FindGoal(who)) { End("gone"); return; }
        if (k.id == "pair") { second = Partner(who); if (second == null) { End("gone"); return; } PeopleTalk.Face(who, 14f, second.transform); PeopleTalk.Face(second, 14f, who.transform); return; }
        car = k.id == "park" ? ParkedNear(who, 9f) : null; if (car != null) lastCar = car.transform.position;
        Wave(who);
        if (k.id == "wave") { Say("hello", "greet"); PeopleTalk.Face(who, 4f); left = 5f; return; }
        mark = CozyFx.DataLabel(who.transform, new Vector3(0f, 2.95f, 0f), () => "...", 5f, new Color(1f, 0.85f, 0.3f)).gameObject;
        if (Flat(who.transform.position, Me.position) > Near) Say("call");
        PeopleTalk.Face(who, Patience);
    }
    private static void Wave(GameObject who) { var a = who.GetComponent<Actor>(); if (a != null) a.React("emote-yes", 2f); }
    private void Say(params string[] cat) { if (VoiceLines.Instance != null && Who != null) VoiceLines.Instance.Ask(Who, TalkTopics.Just(cat), false, true); }
    private string question = "";
    private void AskIt() { asked = true; Say(Now.id); question = VoiceLines.Instance != null ? VoiceLines.Instance.LastText : ""; }

    // ------------------------------------------------------------------ the two choices

    /// <summary>[E] on the one who called.</summary>
    public void Open()
    {
        if (State != Phase.Call || Who == null) return;
        if (!asked) AskIt();
        State = Phase.Choice; PeopleTalk.Face(Who, 60f); Panel.Open();
        Panel.Show(Title(Now.id), new List<string> { "\"" + question + "\"", "", "1)  " + Loc.Raw(Now.yes) + Price(), "2)  " + Loc.Raw(Now.no) }, "[1] " + Loc.Raw(Now.yes) + "   [2] " + Loc.Raw(Now.no));
    }
    private static string Title(string id)
    {
        switch (id)
        {
            case "tea": return Loc.Raw("A cup together"); case "dates": return Loc.Raw("Fresh dates"); case "favour": return Loc.Raw("A small favour"); case "bargain": return Loc.Raw("Half price"); case "joke": return Loc.Raw("Driving school");
            case "warn": return Loc.Raw("Storm on the way"); case "race": return Loc.Raw("A race"); case "lift": return Loc.Raw("A lift"); case "gift": return Loc.Raw("A present"); case "animal": return Loc.Raw("The lost goat"); case "deal": return Loc.Raw("A special offer"); default: return Loc.Raw("The parking spot");
        }
    }
    private string Price() { int p = Cost(Now.id, crop); return p > 0 ? "  (" + p.ToString("N0") + " " + Loc.Raw("SAR") + ")" : ""; }
    private static int Cost(string kind, string crop)
    {
        var c = Eco != null && crop != "" ? Eco.FieldCrop(crop) : null;
        return kind == "favour" ? Prices.Reward(20) : c == null ? 0 : kind == "bargain" ? Mathf.Max(1, c.seedPrice / 2) : kind == "deal" ? c.seedPrice : 0;
    }

    public void Choose(bool yes)
    {
        if (State != Phase.Choice) return; Panel.Close(); string id = Now.id;
        if (!yes) { Say(id + "_no"); Wave(Who); End("no"); return; }
        int cost = Cost(id, crop); if (cost > 0 && Eco != null && Eco.Money < cost) { CozyFx.Alert(Loc.T("Not enough money")); Say(id + "_no"); End("no"); return; }
        if (id == "race" || id == "lift" || id == "animal" || id == "park") { StartTask(); return; }
        Say(id + "_yes"); Wave(Who); NetActions.Do("meet", id, crop); Kinder(1);
        if (id == "tea" || id == "dates") { if (PlayerLife.Instance != null && id == "tea") PlayerLife.Instance.Model.Drink(); CozyFx.Hearts(Who.transform.position + Vector3.up * 2f); }
        End("yes");
    }
    private static void Kinder(int n) { SaveData.SetInt(Root + "good", Kindness + n); }

    // ------------------------------------------------------------------ tasks: race, lift, goat, parking

    private void StartTask()
    {
        State = Phase.Task; from = Who.transform.position; Say(Now.id == "animal" ? "bye" : Now.id + "_yes"); if (mark != null) Destroy(mark);
        switch (Now.id)
        {
            case "race": left = 40f; slow = 2.2f; Lead(true); Flag(Goal); CozyFx.Alert(Loc.T("Run to the flag!")); break;
            case "lift": left = 150f; driven = 0f; CozyFx.Alert(Loc.T("Drive on, they get out where you stop after 150 m")); break;
            case "park": left = 90f; CozyFx.Alert(Loc.T("Move your car a few metres")); break;
            case "animal":
                left = 200f; Vector3 at = from; bool ok = false;
                for (int i = 0; i < 24 && !ok; i++) { at = Build.OnGround(from + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(16f, 30f)); ok = Mathf.Abs(at.y - from.y) < 3f && StuckRescue.Clear(at, 0.7f); }
                var g = Actor.Spawn("goat", 1.1f, false, ActorMode.Stand, at); if (g == null) { End("gone"); return; }
                Goat = g.gameObject; Goat.name = "Lost goat"; CozyFx.MakeInteractable(Goat, new Vector3(0f, 0.5f, 0f), new Vector3(1.1f, 1.1f, 1.3f), () => Loc.T("[E] Call the goat"), () => { g.mode = ActorMode.FollowPlayer; g.followNear = 2f; Flag(null); }).available = () => g.mode != ActorMode.FollowPlayer;
                Goat.GetComponent<BoxCollider>().isTrigger = true; Flag(at); CozyFx.Alert(Loc.T("The goat is close by: call it and bring it back")); break;
        }
    }

    /// <summary>We move them by hand for a while (true), or give them back to their day.</summary>
    private void Lead(bool on)
    {
        if (Who == null) return; var a = Who.GetComponent<Actor>(); var w = Who.GetComponent<TownWalker>();
        if (w != null) { w.enabled = !on; if (!on) w.Resume(); } else if (a != null) a.enabled = !on;
    }
    private bool Step(Vector3 to, float speed)
    {
        var a = Who.GetComponent<Actor>(); Vector3 p = Who.transform.position, d = to - p; d.y = 0f; float m = d.magnitude; if (m < 0.4f) { if (a != null) a.Play("idle"); return true; }
        p += d / m * Mathf.Min(m, speed * Time.deltaTime); p.y = Mathf.MoveTowards(p.y, Build.GroundNear(p + Vector3.up).y, 4f * Time.deltaTime);
        Who.transform.SetPositionAndRotation(p, Quaternion.RotateTowards(Who.transform.rotation, Quaternion.LookRotation(d), 300f * Time.deltaTime));
        if (a != null) { a.Play(a.Person != null && a.Person.Gait(speed) == "walk" ? "walking" : "run", "walking", "walk"); if (a.Person != null) a.Person.Pace(speed); }
        return false;
    }
    private void Flag(Vector3? at)
    {
        if (flag != null) Destroy(flag); if (at == null) return;
        flag = new GameObject("Meet flag"); flag.transform.position = at.Value; string sign = Now.id == "race" ? "!" : "?";
        CozyFx.DataLabel(flag.transform, new Vector3(0f, 2.4f, 0f), () => sign, 9f, new Color(1f, 0.8f, 0.2f)); MinimapIcon.Add(flag, MinimapIconKind.Custom, new Color(1f, 0.8f, 0.2f), sign, 15f);
    }

    private void Task()
    {
        var me = Me; if (me == null) return;
        switch (Now.id)
        {
            case "race":
                if (slow > 0f) { slow -= Time.deltaTime; if (slow <= 0f) left = 40f; else return; }
                bool they = Step(Goal, 4.7f), i = Vehicle.Current == null && !AnimalRide.Riding && Flat(CozyFx.Player.position, Goal) < 2.5f;
                if (i) { Say("race_win"); NetActions.Do("meet", "race", ""); Kinder(1); Leave("done"); } else if (they) { Say("race_lose"); Leave("lost"); }
                break;
            case "lift":
                var v = Vehicle.Current;
                if (!riding) { if (v != null && Flat(v.transform.position, Who.transform.position) < 20f) { riding = true; car = v; lastCar = v.transform.position; Lead(true); Show(false); } return; }
                if (car == null) { GetOut(me.position); End("gone"); return; }
                driven += Flat(car.transform.position, lastCar); lastCar = car.transform.position; Who.transform.position = car.transform.position;
                if ((driven > 150f && Mathf.Abs(car.Speed) < 0.6f) || v == null) { bool far = driven > 150f; GetOut(car.transform.position + car.transform.right * 2.4f); Say(far ? "bye" : "lift_no"); if (far) { NetActions.Do("meet", "lift", ""); Kinder(1); } End(far ? "done" : "lost"); }
                else if (left < 5f) left = 30f;   // not thrown out of a driving car
                break;
            case "animal":
                if (Goat == null) { End("gone"); return; }
                if (Goat.GetComponent<Actor>().mode == ActorMode.FollowPlayer && Flat(Goat.transform.position, Who.transform.position) < 5f) { Say("animal_yes"); NetActions.Do("meet", "animal", ""); Kinder(2); End("done"); }
                break;
            case "park": if (car == null || Flat(car.transform.position, lastCar) > 7f) { CozyFx.Alert(Loc.T("They wave: all is well again")); Wave(Who); Kinder(1); End("done"); } break;
        }
    }
    private void Show(bool on) { var a = Who != null ? Who.GetComponent<Actor>() : null; if (a != null && a.Model != null) a.Model.SetActive(on); }
    private void GetOut(Vector3 at) { Who.transform.position = Build.OnGround(at); Show(true); Lead(false); }
    private void Leave(string how) { Ended = how; EndedKind = Now.id; Flag(null); State = Phase.Leave; left = 14f; slow = 2.5f; }

    // ------------------------------------------------------------------ host: money, seeds, feed

    private readonly Dictionary<string, float> given = new Dictionary<string, float>();
    private string OnMeet(NetActor who, string[] a)
    {
        string id = a.Length > 0 ? a[0] : "", crop = a.Length > 1 ? a[1] : ""; var eco = Eco; float t; string key = who.Id + id; if (eco == null) return null;
        if (!who.IsLocal && given.TryGetValue(key, out t) && Time.unscaledTime - t < 60f) return null;   // nobody meets the same thing twice a minute
        given[key] = Time.unscaledTime; var def = crop != "" ? eco.AvailableFieldCrops().Find(c => c.id == crop) : null; int cost = def != null || id == "favour" ? Cost(id, crop) : 0;
        if (cost > 0 && !eco.Spend(cost)) return "Not enough money";
        switch (id)
        {
            case "favour": SaveData.SetString(Root + "owed", SaveData.GetString(Root + "owed", "") + (CozyFx.Today + 1) + "|" + Prices.Reward(27) + ";"); break;
            case "bargain": if (def != null) { eco.AddSeeds(crop, 1); Told(who, Loc.Raw("Seeds") + ": " + FieldCropText.Name(def) + " +1"); } break;
            case "deal": if (def != null) { eco.AddSeeds(crop, 1); eco.AddFeed(4f); Told(who, Loc.Raw("Seeds") + ": " + FieldCropText.Name(def) + " +1   " + Loc.Raw("Feed") + " +4"); } break;
            case "gift": if (def != null) { eco.AddSeeds(crop, 1); Told(who, Loc.Raw("Seeds") + ": " + FieldCropText.Name(def) + " +1"); } break;
            case "race": Pay(who, 25); break; case "lift": Pay(who, 60); break; case "animal": Pay(who, 45); break;
        }
        SaveData.Save(); return null;
    }
    private static void Told(NetActor who, string s) { if (who.IsLocal) CozyFx.Alert(Loc.Display(s)); }
    private static void Pay(NetActor who, int sar) { int n = Prices.Reward(sar); using (Ledger.As(Ledger.Rewards)) Eco.AddMoney(n); Told(who, "+" + n.ToString("N0") + " " + Loc.Raw("SAR")); }
    private void PayBack()
    {
        string all = SaveData.GetString(Root + "owed", ""); if (all == "" || NetSession.IsClient || Eco == null) return; string keep = ""; int back = 0;
        foreach (var o in all.Split(';')) { var p = o.Split('|'); int day, n; if (p.Length < 2 || !int.TryParse(p[0], out day) || !int.TryParse(p[1], out n)) continue; if (CozyFx.Today >= day) back += n; else keep += o + ";"; }
        if (back == 0) return; SaveData.SetString(Root + "owed", keep); using (Ledger.As(Ledger.Rewards)) Eco.AddMoney(back); SaveData.Save();
        CozyFx.Alert(Loc.Display(Loc.Raw("The money you lent came back, with thanks") + ": +" + back.ToString("N0") + " " + Loc.Raw("SAR")));
    }

    // ------------------------------------------------------------------ each frame

    private void End(string how)
    {
        if (Panel != null && Panel.IsOpen) Panel.Close();
        if (State == Phase.None) return;
        if (Who != null) { if (riding && Who.transform != null) Show(true); if (State == Phase.Task || State == Phase.Leave) { var w = Who.GetComponent<TownWalker>(); var a = Who.GetComponent<Actor>(); if (w != null ? !w.enabled : a != null && !a.enabled) Lead(false); } PeopleTalk.Face(Who, 2.5f); var tw = Who.GetComponent<TownWalker>(); if (tw != null) tw.Hold(0.1f, null); }
        if (mark != null) Destroy(mark); Flag(null);
        if (Goat != null) { var g = Goat.GetComponent<Actor>(); var call = Goat.GetComponent<CozyProp>(); if (g != null) g.mode = ActorMode.Stand; if (call != null) call.available = () => false; Destroy(Goat, how == "done" ? 12f : 0.1f); }
        Goat = null; Ended = how; EndedKind = Now.id; passedBy = how == "ignored" ? passedBy + 1 : 0; next = Gap * Random.Range(0.8f, 1.7f) * (1f + Mathf.Min(3, passedBy) * 0.7f);
        State = Phase.None; Who = null; second = null; car = null; riding = false;
    }

    /// <summary>Is this a moment for it: outside a page, a film, a talk, a mission step that needs you.</summary>
    private static bool Quiet => Enabled && !CutsceneDirector.Busy && CozyKeys.Free && (StoryManager.Instance == null || !StoryManager.Instance.Talking) && (Vehicle.Current == null || Mathf.Abs(Vehicle.Current.Speed) < 3f);
    private float payBackIn;
    private void Update()
    {
        if ((payBackIn -= Time.deltaTime) <= 0f) { payBackIn = 5f; PayBack(); }
        if (State == Phase.None)
        {
            if (!Enabled || (next -= Time.deltaTime) > 0f) return; next = 4f;   // nobody around: look again soon
            if (Quiet && (VoiceLines.Instance == null || !VoiceLines.Instance.Talking)) TryStart();
            return;
        }
        if (Who == null || (!Who.activeInHierarchy && !riding)) { Who = null; End("gone"); return; }
        left -= Time.deltaTime; var me = Me; if (me == null) return; float d = Flat(me.position, Who.transform.position);
        switch (State)
        {
            case Phase.Call:
                if (Now.id == "pair") { Chat(d); return; }
                if (left <= 0f || d > Lost) { End(Now.id == "wave" ? "chat" : "ignored"); return; }
                if (Now.id != "wave" && !asked && d < Near && VoiceLines.Instance != null && !VoiceLines.Instance.Talking) { AskIt(); left = Mathf.Max(left, 18f); }
                break;
            case Phase.Choice:
                if (!Panel.IsOpen) { State = Phase.Choice; Say(Now.id + "_no"); End("no"); return; }
                if (Panel.CloseRequested) { Choose(false); return; }
                if (Time.frameCount != Panel.OpenedFrame) { int n = CozyKeys.Digit(); if (n == 1) Choose(true); else if (n == 2) Choose(false); }
                break;
            case Phase.Task:
                if (left <= 0f) { if (Now.id != "race") Say(Now.id + "_no"); End("lost"); return; }
                Task(); break;
            case Phase.Leave:
                if (slow > 0f) { slow -= Time.deltaTime; var a = Who.GetComponent<Actor>(); if (a != null) a.Play("idle"); return; }
                if (Step(from, 2.2f) || left <= 0f) { string how = Ended; End(how); } break;
        }
    }

    /// <summary>Two people talk with each other: a remark, an answer, and once more the other way round.</summary>
    private void Chat(float d)
    {
        var v = VoiceLines.Instance; if (second == null || d > Lost || left < -20f) { End("gone"); return; }
        if (v == null) { End("chat"); return; }
        if (v.Talking) return;
        if (chat >= 4) { End("chat"); return; }
        var who = chat % 3 == 0 ? Who : second; v.Ask(who, TalkTopics.Just(chat % 2 == 0 ? "pair_a" : "pair_b"));
        PeopleTalk.Face(Who, 8f, second.transform); PeopleTalk.Face(second, 8f, Who.transform); chat++;
    }
}
