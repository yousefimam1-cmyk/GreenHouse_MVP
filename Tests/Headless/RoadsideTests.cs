// Something to do everywhere: every road stretch, settlement and landmark of both maps has something within Roadside.Gap,
// and every kind of roadside thing can be done and pays once a day. MAZRAA_ONLY=Roadside.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

static class RoadsideTests
{
    static Roadside R => Roadside.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static readonly System.Reflection.PropertyInfo Cur = typeof(Vehicle).GetProperty("Current");

    static void Map(string region)
    {
        StoryTests.Farm(region);
        var w = OpenWorld.Instance;
        R.enabled = true; R.Plan();
        var samples = Roadside.Samples(w);
        int before = samples.Count(s => !Roadside.Covered(s.pos, R.Sources, Roadside.Gap * 1.25f));
        var all = R.Sources.Concat(R.Spots.Select(s => s.pos)).ToList();
        var dead = samples.Where(s => !Roadside.Covered(s.pos, all, Roadside.Gap * 1.25f)).ToList();
        Console.WriteLine($"  {region}: {samples.Count} places judged, things before {R.Sources.Count}, dead {before} -> {dead.Count}; spots {R.Spots.Count}: " + string.Join(", ", R.Spots.GroupBy(s => s.kind).Select(g => g.Key + " " + g.Count())));
        T.Check($"Roadside {region}: nothing is dead within {Roadside.Gap * 1.25f} m (was {before})", dead.Count == 0, dead.Count + ": " + string.Join(" ", dead.Take(6).Select(d => d.pos.x.ToString("0") + "," + d.pos.z.ToString("0"))));
        T.Check($"Roadside {region}: every kind is on the map", Roadside.Kinds.All(k => R.Spots.Any(s => s.kind == k)), string.Join(",", Roadside.Kinds.Where(k => !R.Spots.Any(s => s.kind == k))));
        T.Check($"Roadside {region}: no spot on a road", R.Spots.All(s => !w.RoadNear(s.pos, 1f)), "");
        var again = R.Spots.Select(s => s.kind + s.pos.ToString()).ToList(); R.Plan();
        T.Check($"Roadside {region}: the same map gives the same spots", again.SequenceEqual(R.Spots.Select(s => s.kind + s.pos.ToString())));
        string bad = ""; Eco.AddMoney(1000);
        foreach (var kind in Roadside.Kinds)
        {
            var s = R.Spots.FirstOrDefault(x => x.kind == kind); if (s == null) continue;
            if (Vehicle.Current != null) Cur.SetValue(null, null);
            CozyFx.Player.position = s.pos; FakeEngine.Run(3f, 0.25f);
            if (s.go == null) { bad += kind + " not built; "; continue; }
            var prop = s.go.GetComponent<CozyProp>();
            if (!s.go.GetComponentsInChildren<BoxCollider>().Any(c => !c.isTrigger) && kind != "cat") bad += kind + " can be walked through; ";
            if (s.person == null) bad += kind + " nobody there; ";
            if (string.IsNullOrEmpty(prop.InteractionPrompt)) bad += kind + " no prompt; ";
            int money = Eco.Money;
            for (int i = 0; i < 3 && !Roadside.UsedToday(s.index) && !R.Asking && Roadside.Lift == ""; i++) prop.Interact();
            if (R.Asking) R.Choose(1);
            if (kind == "lift")
            {
                if (Roadside.Lift == "") { bad += "lift not taken; "; continue; }
                SaveData.Flush(true); SaveData.Reload(); FakeEngine.Run(1f, 0.25f);
                if (Roadside.Lift == "" || GameObject.Find("Lift beacon") == null) bad += "lift lost on load or unmarked; ";
                var to = w.Layout.Pois.Find(p => p.id == Roadside.Lift.Split('|')[2]);
                var truck = UnityEngine.Object.FindAnyObjectByType<FarmTruck>(); Cur.SetValue(null, truck); truck.transform.position = to.arrival; FakeEngine.Run(1.5f, 0.25f); Cur.SetValue(null, null);
                if (Roadside.Lift != "") bad += "lift does not end; ";
            }
            if (!Roadside.UsedToday(s.index)) bad += kind + " not done; ";
            int pay = Roadside.Pay(kind, kind == "lift" ? 2 : 1);
            if (Eco.Money != money + pay) bad += kind + " paid " + (Eco.Money - money) + " of " + pay + "; ";
            money = Eco.Money; prop.Interact(); if (R.Asking) R.Choose(1);
            if (Eco.Money != money) bad += kind + " pays twice; ";
        }
        T.Check($"Roadside {region}: every kind can be done, pays once a day and survives a load", bad == "", bad);
        var lines = JsonUtility.FromJson<LineFile>(Resources.Load<TextAsset>("Data/Voices/roadside").text).lines;
        T.Check($"Roadside {region}: a line for every kind, both languages", Roadside.Kinds.All(k => new[] { "", "_done" }.All(x => lines.Any(l => l.cat == "road_" + k + x && l.region == (region == "najd" ? "sa" : "eg") && ArabicShaper.HasArabic(l.ar) && !ArabicShaper.HasArabic(l.en) && l.voice == Roadside.VoiceFor(k)))), "");
        T.Check($"Roadside {region}: no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }
    [Serializable] class Line { public string region, cat, voice, ar, en; }
    [Serializable] class LineFile { public Line[] lines; }

    public static void Run()
    {
        Console.WriteLine("Roadside (something to do everywhere)");
        FakeEngine.Errors.Clear(); PlaythroughTests.Boot(); Map("najd"); Map("nile_delta");
        Devices("nile_delta"); Guest("nile_delta");
    }

    // ------------------------------------------------------------------ controller, phone, co-op guest

    static Roadside.Spot Stand(string region, string kind)
    {
        var s = R.Spots.First(x => x.kind == kind);
        SaveData.DeleteKey("mazraa.road." + region + ".d" + s.index); SaveData.DeleteKey("mazraa.lift.road");
        if (s.go != null) { UnityEngine.Object.Destroy(s.go); s.go = null; }
        if (Vehicle.Current != null) Cur.SetValue(null, null);
        CozyFx.Player.position = s.pos + Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward * 1.8f;
        FakeEngine.Run(2f, 0.25f);
        return s;
    }

    // The fake engine casts no rays at colliders, so the thing looked at is handed to the game's own InteractionController;
    // reading the button and pressing the thing is its own code.
    class Hand : MonoBehaviour
    {
        public InteractionController look;
        void Update() => typeof(InteractionController).GetMethod("DetectInteractInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(look, null);
    }
    static Hand hand;
    static void Eyes()
    {
        var go = new GameObject("Test hand"); var look = go.AddComponent<InteractionController>(); look.enabled = false;
        hand = go.AddComponent<Hand>(); hand.look = look;
    }

    static void Aim(Roadside.Spot s)
    {
        var prop = s.go.GetComponent<CozyProp>();
        T.Set(hand.look, "currentInteractable", prop);
        typeof(InteractionController).GetProperty("CurrentPrompt").SetValue(null, prop.InteractionPrompt);
    }

    static void Push(ButtonControl b)
    {
        b.wasPressedThisFrame = true; b.isPressed = true; FakeEngine.Tick(0.02f);
        b.wasPressedThisFrame = false; b.isPressed = false; FakeEngine.Tick(0.02f);
    }

    static string Open() => "ext " + T.Get(UIManager.Instance, "externalCount") + " " + string.Join(",", UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.gameObject.activeInHierarchy && c.sortingOrder > 45).Select(c => c.name));

    static void Devices(string region)
    {
        var was = UnityEngine.InputSystem.Gamepad.current;
        var pad = UnityEngine.InputSystem.Gamepad.current = new UnityEngine.InputSystem.Gamepad();
        Time.timeScale = 1f; Eyes();
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();   // a new farm opens with its story
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(1f, 0.1f);
        T.Check("Roadside: no screen is in the way", !UIManager.Instance.IsUIOpened, Open());
        string bad = "";
        foreach (var kind in Roadside.Kinds)
        {
            var s = Stand(region, kind); Aim(s); FakeEngine.Tick(0.02f);
            for (int i = 0; i < 3 && !Roadside.UsedToday(s.index) && !R.Asking && Roadside.Lift == ""; i++) { Aim(s); Push(pad.buttonSouth); }
            if (R.Asking) Push(pad.dpad.up);
            if (kind == "lift" ? Roadside.Lift == "" : !Roadside.UsedToday(s.index)) bad += kind + (R.Asking ? " choice not taken; " : " not done; ");
        }
        UnityEngine.InputSystem.Gamepad.current = was;
        T.Check("Roadside: all 11 with the controller's A button (D-pad for a choice)", bad == "", bad);

        var old = TouchControls.Instance; var kb = UnityEngine.InputSystem.Keyboard.current; int w = Screen.width, h = Screen.height; float dpi = Screen.dpi;
        Screen.width = 2400; Screen.height = 1080; Screen.dpi = 420; Screen.FakeSafe = new Rect(96f, 48f, 2304f, 1032f);
        TouchControls.ForceShow = true;
        var tc = TouchTests.tc = new GameObject("TouchRoadside").AddComponent<TouchControls>();
        tc.TestFingers = new List<Finger>();
        bad = "";
        try
        {
            TouchTests.Settle(1f);
            foreach (var kind in Roadside.Kinds)
            {
                var s = Stand(region, kind);
                for (int i = 0; i < 12 && tc.Mode != TouchMode.Walk; i++) { TouchTests.TapOn(TouchButton.Close); TouchTests.Settle(0.3f); }
                Aim(s); TouchTests.Settle(0.4f);
                if (tc.Actions.Count == 0 || tc.Actions[0].token != "E") { bad += kind + " no action button (" + tc.Mode + " " + string.Join(",", tc.Actions.Select(a => a.token)) + "); "; continue; }
                for (int i = 0; i < 3 && !Roadside.UsedToday(s.index) && !R.Asking && Roadside.Lift == ""; i++) { Aim(s); TouchTests.Settle(0.15f); TouchTests.TapOn(TouchButton.Context); }
                if (R.Asking)
                {
                    TouchTests.Settle(0.5f);
                    int one = tc.Actions.FindIndex(a => a.token == "1"), two = tc.Actions.FindIndex(a => a.token == "2");
                    if (one < 0 || two < 0) bad += kind + " buttons for the choice: " + string.Join(",", tc.Actions.Select(a => a.token)) + "; ";
                    else { TouchTests.TapOn(TouchButton.Chip0 + one); TouchTests.Settle(0.2f); }
                }
                if (kind == "lift" ? Roadside.Lift == "" : !Roadside.UsedToday(s.index)) bad += kind + " not done; ";
            }
        }
        finally
        {
            R.Panel.Close(); TouchUi.RestoreHud(); UnityEngine.Object.Destroy(hand.gameObject); typeof(InteractionController).GetProperty("CurrentPrompt").SetValue(null, null);
            TouchControls.ForceShow = false; UnityEngine.Object.Destroy(tc.gameObject); TouchInput.Begin(false);
            Screen.width = w; Screen.height = h; Screen.dpi = dpi; Screen.FakeSafe = null; UnityEngine.InputSystem.Keyboard.current = kb;
            typeof(TouchControls).GetProperty("Instance").SetValue(null, old);
            FakeEngine.Tick(0.02f);
        }
        T.Check("Roadside: all 11 with the phone's action button (a button for each choice)", bad == "", bad);
    }

    static void Guest(string region)
    {
        var s = Stand(region, "fruit");
        var net = new NetPair { mode = NetMode.Client };
        NetSession.Register(net);
        int money = Eco.Money;
        s.go.GetComponent<CozyProp>().Interact();
        bool asked = net.ToHost.Count == 1 && net.ToHost[0].Contains("road.use") && Eco.Money == money && !Roadside.UsedToday(s.index);
        NetSession.Register(null);
        T.Check("Roadside co-op: a guest only asks the host, nothing is paid or marked on the guest", asked, net.ToHost.Count + " " + (Eco.Money - money));
        var args = new[] { s.index.ToString(), "1" };
        var visitor = new NetActor { Id = 8, Name = "Ali", Level = NetPermission.Visitor };
        NetActor sara = new NetActor { Id = 7, Name = "Sara", Level = NetPermission.Helper }, omar = new NetActor { Id = 9, Name = "Omar", Level = NetPermission.Helper };
        string no = NetActions.Run(visitor, "road.use", args);
        bool refused = no != null && Eco.Money == money;
        NetActions.Run(sara, "road.use", args);
        int first = Eco.Money - money;
        NetActions.Run(omar, "road.use", args); NetActions.Do("road.use", args);
        T.Check("Roadside co-op: the host pays once whoever asks again, visitors are refused", refused && first == Roadside.Pay("fruit", 1) && Eco.Money - money == first && Roadside.UsedToday(s.index), refused + " " + first + " " + (Eco.Money - money));
        SaveData.SetString("mazraa.lift.road", region + "|0|x");
        var sync = new SaveKeysSection("t", 1f, null, "mazraa.road.").Capture();
        T.Check("Roadside co-op: the day's marks are shared, each player's passenger is their own", sync.Contains(".d" + s.index) && !sync.Contains("lift"), sync);
        SaveData.DeleteKey("mazraa.lift.road");
    }
}
