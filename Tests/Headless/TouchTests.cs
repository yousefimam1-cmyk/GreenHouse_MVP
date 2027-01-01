// Phone and tablet layer: layout on five screens, gestures with made-up fingers, prompts to buttons, the key bridge
// (all pure: MAZRAA_ONLY=Touch), and the live overlay in the running world (Scene, called from GameTests).
// What this cannot say: whether it feels right under a real thumb.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

static class TouchTests
{
    struct Dev { public string name; public TouchScreenInfo i; }
    static Dev D(string n, float w, float h, float dpi, float l, float b, float r, float t) => new Dev { name = n, i = new TouchScreenInfo(w, h, dpi, new TouchRect(l, b, w - l - r, h - b - t)) };
    static readonly Dev[] Screens =
    {
        D("small phone 640x360 dp", 1280, 720, 320, 0, 0, 0, 0),
        D("phone 914x411 dp, notch and gesture bar", 2400, 1080, 420, 96, 48, 0, 0),
        D("big phone 914x411 dp, both corners cut", 3200, 1440, 560, 140, 60, 140, 0),
        D("foldable 829x690 dp", 2176, 1812, 420, 0, 60, 0, 90),
        D("tablet 1280x800 dp", 2560, 1600, 320, 0, 48, 0, 48),
    };
    static readonly TouchMode[] Modes = { TouchMode.Walk, TouchMode.Drive, TouchMode.Panel, TouchMode.Menu, TouchMode.Map, TouchMode.Ring };

    static TouchPrefs P(bool left = false, bool rtl = false, int size = 100, int steer = 0, int chips = 0, int ring = 0, bool chat = false)
        => new TouchPrefs { leftHanded = left, rtl = rtl, size = size, steer = steer, chips = chips, ring = ring, chat = chat };

    static Vector2 V(float x, float y) => new Vector2(x, y);
    static bool Near(float a, float b, float e = 0.01f) => Math.Abs(a - b) <= e;

    public static void Run()
    {
        LayoutChecks();
        TextChecks();
        Gestures();
        Prompts();
        Keys();
        Rest();
    }

    // ------------------------------------------------------------------ layout

    static void LayoutChecks()
    {
        Console.WriteLine("Touch: layout on five screens");
        foreach (var s in Screens)
        {
            var bad = new List<string>(); int layouts = 0;
            var safe = s.i.safe; float d = s.i.Density;
            foreach (var mode in Modes)
            foreach (bool left in new[] { false, true })
            foreach (bool rtl in new[] { false, true })
            foreach (int size in GameSettings.TouchSizes)
            foreach (int steer in mode == TouchMode.Drive ? new[] { 0, 1, 2 } : new[] { 0 })
            foreach (int chips in new[] { 0, 2, 4 })
            {
                var l = new TouchLayout(s.i, mode, P(left, rtl, size, steer, chips, 8, true));
                layouts++;
                string who = mode + (left ? " left" : "") + (rtl ? " rtl" : "") + " " + size + "% steer" + steer + " chips" + chips + ": ";
                for (int a = 0; a < l.Buttons.Count; a++)
                {
                    var r = l.Get(l.Buttons[a]);
                    if (r.w / d < 47.9f || r.h / d < 47.9f) bad.Add(who + l.Buttons[a] + " " + r.w / d + "x" + r.h / d + " dp");
                    if (!r.Inside(safe)) bad.Add(who + l.Buttons[a] + " outside the safe area");
                    for (int b = a + 1; b < l.Buttons.Count; b++) if (r.Overlaps(l.Get(l.Buttons[b]))) bad.Add(who + l.Buttons[a] + " over " + l.Buttons[b]);
                    if (l.HasStick && r.Overlaps(l.StickRest)) bad.Add(who + l.Buttons[a] + " over the stick");
                    if (l.HasSlider && r.Overlaps(l.SliderRest)) bad.Add(who + l.Buttons[a] + " over the steering");
                }
                if (l.HasStick && !l.StickRest.Inside(safe)) bad.Add(who + "stick outside");
                if (mode == TouchMode.Drive) { float f, w; l.DialGap(out f, out w); if (w / d < 100f) bad.Add(who + "no room for the speed dial (" + (int)(w / d) + " dp)"); }
            }
            T.Check(s.name + ": " + layouts + " layouts, 48 dp, inside the safe area, nothing overlaps", bad.Count == 0, bad.Count + " problems: " + string.Join(" | ", bad.Take(4)));

            // the clock and the goal card (three lines) hang down on one side: the thumb cluster stays under them
            float unit = TouchUi.Unit(s.i) * TouchUi.ScaleFor(s.i, 100);
            var under = new List<string>();
            foreach (bool rtl in new[] { false, true })
            foreach (bool left in new[] { false, true })
            foreach (var mode in new[] { TouchMode.Walk, TouchMode.Drive })
            {
                var l = new TouchLayout(s.i, mode, P(left, rtl, 100, 0, 2));
                float w = GameHUD.ColumnWidth * unit, h = 300f * unit;
                var col = new TouchRect(rtl ? safe.x : safe.Right - w, safe.Top - h, w, h);
                foreach (var b in l.Buttons) if (l.Get(b).Overlaps(col)) under.Add(mode + (rtl ? " rtl " : " ") + (left ? "left " : "") + b);
                if (l.MiniRect.Overlaps(col)) under.Add("minimap");
            }
            T.Check(s.name + ": clock and goal card stay clear of the buttons", under.Count == 0, string.Join(", ", under));
        }

        var phone = Screens[1].i;
        var right = new TouchLayout(phone, TouchMode.Walk, P());
        var leftL = new TouchLayout(phone, TouchMode.Walk, P(left: true));
        T.Check("Right-handed: action button right, stick left; left-handed: mirrored", right.Get(TouchButton.Context).x > phone.width * 0.7f && right.StickZone.Right < phone.width * 0.5f
            && leftL.Get(TouchButton.Context).Right < phone.width * 0.3f && leftL.StickZone.x > phone.width * 0.5f);
        var ltr = new TouchLayout(phone, TouchMode.Drive, P(left: true, steer: 1));
        T.Check("Mirrored steering: the left arrow is still on the left", ltr.Get(TouchButton.SteerLeft).x < ltr.Get(TouchButton.SteerRight).x);
        T.Check("The action button is the biggest one and in thumb reach (150 dp from the corner)", right.Buttons.Where(b => b != TouchButton.Map).All(b => right.Get(b).h <= right.Get(TouchButton.Context).h)
            && right.Get(TouchButton.Context).Top - phone.safe.y < right.Dp(150f));
        T.Check("A missing or wrong dpi still gives usable buttons", new[] { 0f, 1f, 40f, 2000f }.All(q => { var i = new TouchScreenInfo(2400, 1080, q, new TouchRect(0, 0, 2400, 1080)); return i.ShortDp >= 319f && i.ShortDp <= 1001f && new TouchLayout(i, TouchMode.Walk, P()).Get(TouchButton.Context).Inside(i.safe); }));
        Dump();
    }

    static void TextChecks()
    {
        Console.WriteLine("Touch: text and rows");
        foreach (var s in Screens)
        {
            float cap = TouchUi.Sp(s.i, UiTheme.Caption), row = TouchUi.RowHeightFor(s.i, 52f) * TouchUi.Unit(s.i) * TouchUi.ScaleFor(s.i, 100) / s.i.Density;
            var c = TouchUi.CanvasSize(s.i);
            int rows = TouchUi.MenuRowsFor(s.i, MenuList.MaxVisible);
            T.Check(s.name + ": smallest menu text " + cap.ToString("0.0") + " sp, rows " + (int)Math.Round(row) + " dp, " + rows + " rows fit", cap >= 13.95f && row >= 47.9f && rows >= 3 && rows * (TouchUi.RowHeightFor(s.i, 52f) + 6f) + 190f <= c.y + 0.5f, c.x + "x" + c.y);
            var big = TouchUi.CanvasSize(s.i, 150);
            T.Check(s.name + ": text size 150% keeps a usable canvas", big.x >= TouchUi.MinCanvasW - 1f && big.y >= TouchUi.MinCanvasH - 1f, big.x + "x" + big.y);
        }
        T.Check("On a PC nothing changes", !TouchInput.Available && TouchUi.MenuRows(12) == 12 && TouchUi.RowHeight(52f) == 52f && TouchUi.Reference("x", V(1, 2)).x == 1f && !TouchUi.Narrow && TouchUi.ImGui == 1f);
    }

    // ------------------------------------------------------------------ gestures

    static List<Finger> F(int id, float x, float y, FingerPhase p) => new List<Finger> { new Finger(id, V(x, y), p) };

    static void Gestures()
    {
        Console.WriteLine("Touch: gestures");
        var st = new FloatingStick { radius = 100f };
        st.Down(V(300, 200));
        T.Check("Stick: starts where the thumb lands, at rest", st.Origin.x == 300 && st.Value.x == 0f && st.Value.y == 0f);
        st.Move(V(305, 203));
        T.Check("Stick: a trembling thumb does not walk", st.Value.x == 0f && st.Value.y == 0f);
        st.Move(V(300, 250)); float half = st.Value.y;
        st.Move(V(300, 300));
        T.Check("Stick: half way walks slowly, the rim is full speed", half > 0.3f && half < 0.6f && Near(st.Value.y, 1f) && !st.Run);
        st.Move(V(300, 340));
        T.Check("Stick: pushed past the rim forwards runs", st.Run && Near(st.Value.y, 1f) && Near(st.Knob.y, 300f));
        st.Move(V(300, 295)); bool still = st.Run; st.Move(V(300, 270));
        T.Check("Stick: eases back to a walk without flicker at the rim", still && !st.Run);
        st.Move(V(700, 200));
        T.Check("Stick: follows a long drag, sideways never runs", !st.Run && st.Origin.x > 500f && Near(st.Value.x, 1f));
        st.Move(V(640, 200));
        T.Check("Stick: turning back answers at once", st.Value.x < 1f || st.Origin.x > 500f);
        st.Up();
        T.Check("Stick: letting go stops", !st.Held && st.Value.x == 0f);

        var hp = new HoldPress();
        hp.Down(1f); var early = hp.Tick(1.2f); var tap = hp.Up(true);
        hp.Down(2f); var hold = hp.Tick(2.5f); var twice = hp.Tick(3f); var after = hp.Up(true);
        hp.Down(4f); var off = hp.Up(false);
        T.Check("Press: short = tap, long = hold once, sliding off cancels", early == HoldPress.Result.None && tap == HoldPress.Result.Tap && hold == HoldPress.Result.Hold && twice == HoldPress.Result.None && after == HoldPress.Result.None && off == HoldPress.Result.None);

        var pz = new PinchZoom(); float z; Vector2 pan;
        pz.Step(V(100, 100), V(200, 100), out z, out pan); bool first = z == 1f && pan.x == 0f;
        pz.Step(V(60, 100), V(260, 100), out z, out pan);
        T.Check("Pinch: spreading zooms in, the middle moves the map", first && Near(z, 2f) && Near(pan.x, 10f));

        T.Check("Steering slider: fine in the middle, full lock at the edge, both ways", TouchSteer.Slider(20, 100) < 0.2f && TouchSteer.Slider(100, 100) == 1f && TouchSteer.Slider(-300, 100) == -1f);
        T.Check("Steering by tilt: level is straight, a quarter turn is full", TouchSteer.Tilt(0.02f) == 0f && TouchSteer.Tilt(0.5f) == 1f && TouchSteer.Tilt(-0.2f) < -0.2f);
        var ts = new TouchSteer(); for (int i = 0; i < 5; i++) ts.Step(1f, 0.02f, false); float ramp = ts.Value; for (int i = 0; i < 20; i++) ts.Step(0f, 0.02f, false);
        T.Check("Steering buttons ramp up and spring back", ramp > 0.2f && ramp < 0.7f && ts.Value == 0f);

        var pr = new PanelReader(); pr.Open(V(1000, 900), V(880, 500), false);
        bool start = Near(pr.Offset.x, 60f) && Near(pr.Offset.y, -200f) && pr.Bigger;
        pr.Pan(V(-500, 900)); bool stop = Near(pr.Offset.x, -60f) && Near(pr.Offset.y, 200f);
        pr.Pinch(0.1f);
        T.Check("Big page: opens on its first words, drags to its edges, pinches to the whole page", start && stop && Near(pr.Zoom, 500f / 900f) && !pr.Bigger);
        pr.Open(V(1000, 900), V(880, 500), true);
        T.Check("Big page in Arabic: opens on the right", Near(pr.Offset.x, -60f));

        // two thumbs and a third finger at once
        var phone = Screens[1].i;
        var core = new TouchCore { Layout = new TouchLayout(phone, TouchMode.Walk, P(chips: 2)) };
        var ev = new List<string>();
        core.OnButton = (b, e) => ev.Add(b + " " + e);
        core.HasHold = b => b == TouchButton.Context;
        float zx = core.Layout.StickRest.Center.x, zy = core.Layout.StickRest.Center.y;
        core.Process(F(1, zx, zy, FingerPhase.Down), 0f);
        core.Process(F(2, 1500, 700, FingerPhase.Down), 0.02f);
        core.Process(new List<Finger> { new Finger(1, V(zx, zy + 300), FingerPhase.Move), new Finger(2, V(1540, 690), FingerPhase.Move) }, 0.04f);
        bool both = core.Stick.Value.y > 0.99f && Near(core.LookPixels.x, 40f) && Near(core.LookPixels.y, -10f);
        var j = core.Layout.Get(TouchButton.Jump).Center;
        core.Process(F(3, j.x, j.y, FingerPhase.Down), 0.06f);
        bool jump = ev.Contains("Jump Down") && core.Stick.Value.y > 0.99f && core.LookPixels.x == 0f;
        T.Check("Walk, look and jump with three fingers at once", both && jump, string.Join(",", ev));
        core.Process(F(1, 1500, 900, FingerPhase.Move), 0.08f);
        T.Check("A stick finger that wanders over to the look side stays the stick", core.LookPixels.x == 0f && core.Stick.Held);
        core.Process(F(1, 1500, 900, FingerPhase.Up), 0.1f);
        core.Process(F(3, j.x + 900, j.y, FingerPhase.Up), 0.1f);
        T.Check("Lifting off the button sends Up but no tap", ev.Contains("Jump Up") && !ev.Contains("Jump Tap") && !core.Stick.Held);
        ev.Clear();
        var c = core.Layout.Get(TouchButton.Context).Center;
        core.Process(F(5, c.x, c.y, FingerPhase.Down), 1f); core.Process(new List<Finger>(), 1.6f); core.Process(F(5, c.x, c.y, FingerPhase.Up), 1.7f);
        T.Check("Long press: hold once, then no tap", ev.SequenceEqual(new[] { "Context Down", "Context Hold", "Context Up" }), string.Join(",", ev));
        core.Process(F(2, 1540, 690, FingerPhase.Up), 1.9f); ev.Clear(); core.Process(F(6, c.x, c.y, FingerPhase.Down), 2f); core.Release(); core.Process(F(6, c.x, c.y, FingerPhase.Up), 2.1f);
        T.Check("Leaving the app lets go of every button, and the old finger does nothing more", ev.SequenceEqual(new[] { "Context Down", "Context Up" }) && core.Count == 0, string.Join(",", ev));

        var car = new TouchCore { Layout = new TouchLayout(phone, TouchMode.Drive, P()) };
        var g = car.Layout.Get(TouchButton.Gas);
        car.Process(F(1, g.Center.x, g.y + 5, FingerPhase.Down), 0f); float low = car.Gas;
        car.Process(F(1, g.Center.x, g.Top - 2, FingerPhase.Move), 0.1f);
        var sl = car.Layout.SliderRest.Center;
        car.Process(F(2, sl.x, sl.y, FingerPhase.Down), 0.2f); car.Process(F(2, sl.x + car.Layout.Dp(80f), sl.y, FingerPhase.Move), 0.3f);
        T.Check("Driving: the pedal gives more higher up, steering with the other thumb", low >= 0.4f && low < 0.5f && Near(car.Gas, 1f) && Near(car.SteerTarget, 1f) && car.Reverse == 0f, low + " " + car.Gas + " " + car.SteerTarget);

        var map = new TouchCore { Layout = new TouchLayout(phone, TouchMode.Map, P()) }; int taps = 0; map.OnTap = p => taps++;
        map.Process(F(1, 900, 500, FingerPhase.Down), 0f); map.Process(F(1, 902, 500, FingerPhase.Up), 0.1f);
        map.Process(F(1, 900, 500, FingerPhase.Down), 1f); map.Process(F(1, 1000, 500, FingerPhase.Move), 1.1f); float drag = map.DragPixels.x; map.Process(F(1, 1000, 500, FingerPhase.Up), 1.2f);
        T.Check("Map: a tap marks, a drag moves and is not a tap", taps == 1 && Near(drag, 100f) && map.Swiped);
        map.Process(new List<Finger> { new Finger(1, V(800, 500), FingerPhase.Down), new Finger(2, V(1000, 500), FingerPhase.Down) }, 2f);
        map.Process(new List<Finger> { new Finger(1, V(700, 500), FingerPhase.Move), new Finger(2, V(1100, 500), FingerPhase.Move) }, 2.1f);
        T.Check("Map: two fingers zoom", Near(map.Pinch, 2f));

        var deg = TouchInput.LookDegrees(V(262.5f, 262.5f), 2.625f, 1f, false);
        T.Check("Look: 100 dp turns 30 degrees on every screen, up looks up", Near(deg.x, 30f, 0.1f) && Near(deg.y, -30f, 0.1f) && Near(TouchInput.LookDegrees(V(200, 0), 2f, 1f, false).x, 30f, 0.1f) && TouchInput.LookDegrees(V(0, 10), 2f, 1f, true).y > 0f);
    }

    // ------------------------------------------------------------------ prompts -> buttons

    static string Show(string text, bool rtl) { var l = new List<TouchAction>(); TouchPrompt.Parse(text, rtl, l); return string.Join("|", l.Select(a => a.token + "=" + a.label)); }

    static void Prompts()
    {
        Console.WriteLine("Touch: prompts become buttons");
        T.Check("One action", Show("[E] Harvest", false) == "E=Harvest", Show("[E] Harvest", false));
        T.Check("Building: place, rotate, next, stop", Show("[E] Place   [R] Rotate   [Q] Next piece   [Esc] Stop", false) == "E=Place|R=Rotate|Q=Next piece|Esc=Stop", Show("[E] Place   [R] Rotate   [Q] Next piece   [Esc] Stop", false));
        T.Check("Text that is no key is left alone", Show("Barley [ready] 40%", false) == "" && Show("", false) == "" && Show(null, false) == "");
        T.Check("Keys named by words", TouchKeys.Parse("Esc") == Key.Escape && TouchKeys.Parse("Ctrl") == Key.LeftCtrl && TouchKeys.Parse("<Keyboard>/slash") == Key.Slash && TouchKeys.Parse("1") == Key.Digit1 && TouchKeys.Parse("F8") == Key.F8 && TouchKeys.Parse("W/S") == Key.None && TouchKeys.Parse("ready") == Key.None);
        var lang = Loc.Current;
        Loc.SetLanguage(Language.English);
        T.Check("Prompt text without keys", TouchPrompt.Strip("[E] Harvest") == "Harvest" && TouchPrompt.Strip("Ripe\n[W/S] choose  [Enter] waypoint") == "Ripe" && TouchPrompt.Strip("no keys") == "no keys", TouchPrompt.Strip("[E] Harvest"));
        T.Check("A key inside a sentence becomes the button's name", TouchPrompt.Strip("Reverse up and press [Q]").Contains("Attach") && !TouchPrompt.Strip("Reverse up and press [Q]").Contains("["));
        Loc.SetLanguage(Language.Arabic);
        string ar = Loc.Display("[E] حصاد"), two = Loc.Display("[E] حصاد   [Q] الحقل");
        var l2 = new List<TouchAction>(); TouchPrompt.Parse(two, true, l2);
        T.Check("Arabic: the word goes with its own key, first action first", Show(ar, true) == "E=" + Loc.Display("حصاد") && l2.Count == 2 && l2[0].token == "E" && l2[0].label == Loc.Display("حصاد") && l2[1].label == Loc.Display("الحقل"), two + " -> " + Show(two, true));
        T.Check("Arabic: stripped prompt keeps only the words", TouchPrompt.Strip(ar) == Loc.Display("حصاد"), TouchPrompt.Strip(ar));
        Loc.SetLanguage(lang);
        T.Check("A typed address", TouchTyping.Address(" 192.168.1.20 ") != null && TouchTyping.Address("192.168.1.20")[3] == 20 && TouchTyping.Address("1.2.3") == null && TouchTyping.Address("1.2.3.999") == null);
        Func<string> build = () => "[E] Place   [R] Rotate";
        TouchPrompt.Add(build); TouchPrompt.Add(build);
        bool there = TouchPrompt.FromSources() == build(); TouchPrompt.Remove(build);
        T.Check("A mode can hand in its own prompt and take it back", there && TouchPrompt.FromSources() == null);
        T.Check("A friend's message is read as a join code", TouchTyping.Code("ab3 9kf") == "AB39KF" && TouchTyping.Code("Join: ab3 9kf") == "AB39KF" && TouchTyping.Code("code is QWE123") == "QWE123" && TouchTyping.Code("hi") == null, TouchTyping.Code("Join: ab3 9kf"));
    }

    // ------------------------------------------------------------------ key bridge

    static void Keys()
    {
        Console.WriteLine("Touch: buttons press the game's own keys");
        var before = Keyboard.current;
        int f = 100; int presses = 0;
        Action step = () => { TouchKeys.Tick(++f); InputSystem.FakeUpdate(TouchKeys.Device); if (TouchKeys.Device != null && TouchKeys.Device.eKey.wasPressedThisFrame) presses++; };
        TouchKeys.EnsureDevice();
        TouchKeys.Tap(Key.E); step(); bool down = TouchKeys.Device.eKey.isPressed; step(); step();
        T.Check("A tap is one press and lets go by itself", down && presses == 1 && !TouchKeys.Device.eKey.isPressed, presses + "");
        TouchKeys.Down(Key.E); TouchKeys.Up(Key.E); step(); step(); step();
        T.Check("Down and up inside one frame still arrive as a press", presses == 2 && !TouchKeys.Device.eKey.isPressed, presses + "");
        TouchKeys.Down(Key.V); step(); step(); step(); bool held = TouchKeys.Device.vKey.isPressed; TouchKeys.Tap(Key.E); step(); bool with = TouchKeys.Device.vKey.isPressed && TouchKeys.Device.eKey.isPressed;
        TouchKeys.ReleaseAll(); step(); step();
        T.Check("A held button keeps the key down beside others, ReleaseAll lets go", held && with && !TouchKeys.Device.vKey.isPressed && !TouchKeys.Device.eKey.isPressed);
        GameInput.SetKey(GameAction.Interact, "<Keyboard>/g");
        T.Check("A rebound key moves the button with it", TouchKeys.OfToken("E") == Key.G);
        GameInput.ResetBindings();
        T.Check("Default key again", TouchKeys.OfToken("E") == Key.E && TouchKeys.OfToken("Backspace") == Key.Backspace);
        Keyboard.current = before;
    }

    static void Rest()
    {
        Console.WriteLine("Touch: device switch, battery, words");
        TouchInput.Begin(false);
        T.Check("PC: a touch-less machine never switches", !TouchInput.Track(true, false, false) && !TouchInput.Active);
        TouchInput.Begin(true);
        bool start = TouchInput.Active, toPad = TouchInput.Track(false, true, false) && !TouchInput.Active, stay = !TouchInput.Track(false, false, false), back = TouchInput.Track(true, true, false) && TouchInput.Active;
        TouchInput.Throttle = 1f; TouchInput.Track(false, false, true);
        T.Check("Phone starts on touch; a controller or mouse takes over, a finger brings it back; pedals drop to zero", start && toPad && stay && back && TouchInput.Throttle == 0f);
        T.Check("Battery saver: auto under 20% without a charger", MobileLifecycle.WantSaver(0, 0.15f, true) && !MobileLifecycle.WantSaver(0, 0.15f, false) && !MobileLifecycle.WantSaver(0, 0.5f, true) && !MobileLifecycle.WantSaver(0, -1f, true) && MobileLifecycle.WantSaver(2, 1f, false) && !MobileLifecycle.WantSaver(1, 0.01f, true));
        T.Check("Phone frame rate: 60 unless the player asked for less", MobileLifecycle.FrameRate(0) == 60 && MobileLifecycle.FrameRate(30) == 30);
        TouchInput.Begin(false);
        T.Check("PC frame rate untouched", MobileLifecycle.FrameRate(0) == -1 && MobileLifecycle.FrameRate(120) == 120);
        var words = TouchControls.RingLabels().Concat(GameSettings.TouchSteerNames).Concat(GameSettings.BatterySaverNames).Concat(new[] { "Left-handed layout", "Button size", "Button strength", "Look speed", "Steer with", "Battery saver", "Type or paste the code",
            "That is not a join code", "Tap to start", "Type the address", "That is not an address", "Ready to harvest: {0} beds", "The animals need water", "Next", "[F12] Take photo", "[F] Filter", "[Esc] Close", "[Backspace] Remove", "[Enter] Continue", "[V] Raise", "[V] Lower", "[Q] Detach", "[Shift] Gear up", "[Ctrl] Gear down", "Fast travel", "Chat",
            "Get out", "the big button", "Reset", "Attach", "Lower", "Camera", "Engine", "Pick up", "OK", "Close", "Map", "Menu" }).Distinct();
        var missing = words.Where(w => !Loc.HasTranslation(w)).ToList();
        T.Check("Every touch word has Arabic", missing.Count == 0, string.Join(", ", missing));
    }

    // ------------------------------------------------------------------ in the running world

    internal static TouchControls tc; static int id = 50;
    internal static void Frame(params Finger[] f)
    {
        tc.TestFingers.AddRange(f);
        InputSystem.FakeUpdate(TouchKeys.Device);
        FakeEngine.Tick(0.02f);
    }
    internal static void Settle(float s = 0.3f) { for (float t = 0; t < s; t += 0.02f) Frame(); }
    internal static void TapOn(TouchButton b) { var c = tc.Layout.Get(b).Center; int i = ++id; Frame(new Finger(i, c, FingerPhase.Down)); Frame(); Frame(new Finger(i, c, FingerPhase.Up)); Settle(0.12f); }

    // names of the screens over the game, for the failure line
    static string OpenNow() => string.Join(", ", UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.gameObject.activeInHierarchy && c.sortingOrder > 45 && c.name != "Touch Controls").Select(c => c.name + " " + c.sortingOrder));

    /// <summary>Called by GameTests with the farm running.</summary>
    public static void Scene()
    {
        Console.WriteLine("Touch controls in the game");
        T.Check("No touch UI on desktop", !TouchControls.Instance.Active && !TouchInput.Available);
        var old = TouchControls.Instance; var kb = Keyboard.current; int w = Screen.width, h = Screen.height; float dpi = Screen.dpi; var lang = Loc.Current;
        Loc.SetLanguage(Language.English);
        // leftovers of the suites before
        if (GameMenu.IsOpen) GameMenu.Instance.Close();
        if (Vehicle.Current != null) Vehicle.Current.Exit();
        Time.timeScale = 1f; NetSession.Typing = false;
        Screen.width = 2400; Screen.height = 1080; Screen.dpi = 420; Screen.FakeSafe = new Rect(96f, 48f, 2304f, 1032f);
        TouchControls.ForceShow = true;
        tc = new GameObject("TouchTest").AddComponent<TouchControls>();
        tc.TestFingers = new List<Finger>();
        try
        {
            Settle(1.5f);
            // a fresh farm opens with its story: a phone player must get past it with the thumb alone
            bool story = GameObject.Find("Story Intro") != null;
            for (int n = 0; n < 12 && tc.Mode != TouchMode.Walk; n++)
            {
                if (tc.Mode == TouchMode.Panel) TapOn(TouchButton.Ok);
                else if (tc.Mode == TouchMode.Cinematic) { int m = ++id; Frame(new Finger(m, V(1200, 500), FingerPhase.Down)); Frame(new Finger(m, V(1200, 500), FingerPhase.Up)); }
                Settle(0.6f);
            }
            if (story) T.Check("The opening story closes with a tap on OK", GameObject.Find("Story Intro") == null);
            T.Check("Phone: the overlay is up, on foot", tc.Active && tc.Mode == TouchMode.Walk, tc.Mode + "");
            var inp = UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
            Settle(1.2f);
            var rest = tc.Layout.StickRest.Center; int s = ++id;
            Frame(new Finger(s, rest, FingerPhase.Down)); Frame(new Finger(s, V(rest.x, rest.y + 400), FingerPhase.Move));
            bool run = inp.move.y > 0.99f && inp.sprint;
            Frame(new Finger(s, rest, FingerPhase.Up)); Frame();
            T.Check("Stick walks and runs the player, letting go stops", run && inp.move.y == 0f && !inp.sprint, inp.move.y + "");
            int k = ++id; Frame(new Finger(k, V(1600, 600), FingerPhase.Down)); Frame(new Finger(k, V(1700, 600), FingerPhase.Move)); float look = inp.look.x; Frame(new Finger(k, V(1700, 600), FingerPhase.Up)); Frame();
            T.Check("Dragging looks around, and stops with the finger", look > 5f && inp.look.x == 0f, look + "");

            // the same action system as E: a mode's prompt fills the big button and the small ones
            string prompt = "[E] Place   [V] Rotate   [Q] Next piece";
            Func<string> build = () => prompt; TouchPrompt.Add(build);
            Settle(0.3f);
            T.Check("Building: the big button places, two small ones rotate and change", tc.Actions.Count >= 3 && tc.Actions[0].label == "Place" && tc.Actions[1].token == "V" && tc.Actions[2].token == "Q" && tc.Layout.Buttons.Contains(TouchButton.Chip1), string.Join(",", tc.Actions.Select(a => a.token)));
            bool r = false; var rc = tc.Layout.Get(TouchButton.Chip0).Center; int rf = ++id;
            Frame(new Finger(rf, rc, FingerPhase.Down)); Frame(); r = GameInput.Held(GameAction.View); Frame(new Finger(rf, rc, FingerPhase.Up)); Settle(0.1f);
            T.Check("The small button presses the action's own key while held", r && !GameInput.Held(GameAction.View));
            TouchPrompt.Remove(build); Settle(0.3f);

            // free building with the thumb alone
            var bm = BuildMode.Instance;
            bm.Open(); Settle(0.4f);
            T.Check("Free building: do it, next, turn, undo, close", BuildMode.IsOpen && tc.Mode == TouchMode.Walk && string.Join(",", tc.Actions.Select(a => a.token)) == "Enter,RightArrow,R,Backspace,Esc", string.Join(",", tc.Actions.Select(a => a.token)));
            string part = bm.Part.id; float turn = bm.Turn;
            TapOn(TouchButton.Chip0); TapOn(TouchButton.Chip1);
            T.Check("Next part and turn by touch, and turning does not open the crafting page", bm.Part.id != part && bm.Turn != turn && !CraftPage.IsOpen, bm.Part.id + " " + bm.Turn);
            TapOn(TouchButton.Tool); int mat = bm.Material; TapOn(TouchButton.Ring2);
            T.Check("The ring holds the rest (material)", bm.Material != mat && tc.Mode == TouchMode.Walk, bm.Material + " " + tc.Mode);
            TapOn(TouchButton.Chip3); Settle(0.3f);
            T.Check("Closed by touch", !BuildMode.IsOpen && !GameMenu.IsOpen);
            if (CraftPage.IsOpen) TapOn(TouchButton.Close);

            TapOn(TouchButton.Map);
            T.Check("Tapping the minimap opens the map", Minimap.Instance.FullOpen && tc.Mode == TouchMode.Map, tc.Mode + " " + OpenNow());
            float range = Minimap.Instance.FullRange;
            int p1 = ++id, p2 = ++id;
            Frame(new Finger(p1, V(1400, 500), FingerPhase.Down), new Finger(p2, V(1500, 500), FingerPhase.Down)); Frame(new Finger(p1, V(1375, 500), FingerPhase.Move), new Finger(p2, V(1525, 500), FingerPhase.Move));
            T.Check("Pinching zooms the map in", Minimap.Instance.FullRange < range * 0.8f || range <= 41f, range + " -> " + Minimap.Instance.FullRange);
            Frame(new Finger(p1, V(1375, 500), FingerPhase.Up), new Finger(p2, V(1525, 500), FingerPhase.Up));
            TapOn(TouchButton.Close);
            T.Check("The cross closes it", !Minimap.Instance.FullOpen && tc.Mode == TouchMode.Walk, tc.Mode + "");

            TapOn(TouchButton.Tool);
            T.Check("Tool button opens the ring", tc.Mode == TouchMode.Ring);
            TapOn(TouchButton.Ring1);
            T.Check("Picking the hoe takes it in the hand", tc.Mode == TouchMode.Walk && PlayerLife.Instance.Tool == HandTool.Hoe, PlayerLife.Instance.Tool + "");
            PlayerLife.Instance.SetTool(HandTool.Hands);

            // vehicle
            var v = UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None).FirstOrDefault(x => !x.RemoteDriven);
            if (v != null)
            {
                v.Interact(); Settle(0.4f);
                bool drive = tc.Mode == TouchMode.Drive;
                var gas = tc.Layout.Get(TouchButton.Gas); int gf = ++id;
                Frame(new Finger(gf, V(gas.Center.x, gas.Top - 4), FingerPhase.Down)); Frame(); float th = TouchInput.Throttle; Frame(new Finger(gf, gas.Center, FingerPhase.Up)); Frame();
                T.Check("In a vehicle: pedals and steering, gas works and springs back", drive && th > 0.95f && TouchInput.Throttle == 0f, tc.Mode + " " + th);
                v.Exit(); Settle(0.2f);
            }

            // leaving the app
            var life = new GameObject("LifecycleTest").AddComponent<MobileLifecycle>();
            int hold = ++id; Frame(new Finger(hold, rest, FingerPhase.Down)); Frame(new Finger(hold, V(rest.x, rest.y + 200), FingerPhase.Move));
            SaveData.SetInt("mazraa.test.touch", 7);
            life.Leave();
            bool written = System.IO.File.ReadAllText(SaveData.Path).Contains("mazraa.test.touch");
            T.Check("To the background: saved to disk, paused, stick let go", life.Saves == 1 && written && GameMenu.IsOpen && Time.timeScale == 0f && inp.move.y == 0f, life.Saves + " " + written + " " + GameMenu.IsOpen);
            Settle(0.1f);
            T.Check("Pause menu on a phone: lists and a cross", tc.Mode == TouchMode.Menu && tc.Layout.Buttons.Contains(TouchButton.Close));
            int visible = GameMenu.Instance.List.Rows.Count(x => x.rt.gameObject.activeSelf);
            T.Check("The pause menu shows every tile at once", visible == GameMenu.Instance.List.Rows.Count, visible + "");
            TapOn(TouchButton.Close); Settle(0.2f);
            T.Check("The cross resumes the game", !GameMenu.IsOpen && Time.timeScale > 0f);
            SaveData.DeleteKey("mazraa.test.touch");
            UnityEngine.Object.Destroy(life.gameObject);

            // Android back in the game = pause
            var real = new Keyboard(); foreach (var fi in typeof(Keyboard).GetFields()) if (fi.FieldType == typeof(KeyControl)) fi.SetValue(real, new KeyControl());
            Keyboard.current = real; real.escapeKey.wasPressedThisFrame = true; FakeEngine.Tick(0.02f); real.escapeKey.wasPressedThisFrame = false; 
            bool paused = GameMenu.IsOpen; Settle(0.1f); if (GameMenu.IsOpen) GameMenu.Instance.Close(); Settle(0.2f);
            T.Check("Back button in the game opens the menu", paused);

            // a page bigger than the screen
            FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Prices); Settle(1.2f);
            T.Check("Farm pages get page and close buttons and nothing over the table", tc.Mode == TouchMode.Panel && new[] { TouchButton.PageNext, TouchButton.Close }.All(b => tc.Layout.Buttons.Contains(b)) && !tc.Layout.Buttons.Contains(TouchButton.Up) && !tc.Layout.Buttons.Contains(TouchButton.Chip0));
            TapOn(TouchButton.PageNext);
            T.Check("Next page by touch", FarmInfoScreen.Instance.Open == FarmInfoScreen.Page.Inventory, FarmInfoScreen.Instance.Open + "");
            TapOn(TouchButton.Close);
            T.Check("Closed by touch", FarmInfoScreen.Instance.Open == FarmInfoScreen.Page.None);

            T.Check("Coming back to play names one thing to do", !string.IsNullOrEmpty(MobileLifecycle.NextThing()) || MissionManager.Instance.Current == null, MobileLifecycle.NextThing());

            // controller takes over
            TouchInput.Track(false, true, false); Settle(0.05f);
            T.Check("A controller hides the overlay", !tc.Active && !TouchInput.Active);
            TouchInput.Track(true, false, false); Settle(0.05f);
            T.Check("A finger brings it back", tc.Active);
        }
        finally
        {
            if (GameMenu.IsOpen) GameMenu.Instance.Close();
            TouchUi.RestoreHud();
            TouchControls.ForceShow = false; UnityEngine.Object.Destroy(tc.gameObject); TouchInput.Begin(false);
            Screen.width = w; Screen.height = h; Screen.dpi = dpi; Screen.FakeSafe = null; Keyboard.current = kb;
            typeof(TouchControls).GetProperty("Instance").SetValue(null, old);
            SettingsApplier.ApplyNow(); Loc.SetLanguage(lang);
            FakeEngine.Tick(0.02f);
        }
    }

    // MAZRAA_TOUCH_DUMP=file: the layouts as text, to draw them (Tools only, not a test)
    static void Dump()
    {
        string file = Environment.GetEnvironmentVariable("MAZRAA_TOUCH_DUMP");
        bool log = Environment.GetEnvironmentVariable("MAZRAA_DIFF") == "touch";   // on GitHub: -f only=Touch -f diff=touch prints them
        if (string.IsNullOrEmpty(file) && !log) return;
        var sb = new StringBuilder();
        foreach (var s in Screens) foreach (var mode in Modes) foreach (bool rtl in new[] { false, true })
        {
            var l = new TouchLayout(s.i, mode, P(rtl: rtl, chips: mode == TouchMode.Walk || mode == TouchMode.Drive ? 2 : 0, ring: 8));
            float u = TouchUi.Unit(s.i) * TouchUi.ScaleFor(s.i, 100);
            sb.Append("S|").Append(s.name).Append('|').Append(mode).Append('|').Append(rtl).Append('|').Append(s.i.width).Append('|').Append(s.i.height).Append('|').Append(u).Append('\n');
            Action<string, TouchRect> put = (n, r) => sb.Append("R|").Append(n).Append('|').Append(r.x).Append('|').Append(r.y).Append('|').Append(r.w).Append('|').Append(r.h).Append('\n');
            put("safe", s.i.safe);
            if (l.HasStick) { put("stickzone", l.StickZone); put("stick", l.StickRest); }
            if (l.HasSlider) put("slider", l.SliderRest);
            float f, wd; if (mode == TouchMode.Drive) { l.DialGap(out f, out wd); float want = wd / u >= 440f ? 440f * u : Math.Min(wd, 224f * u); put("dial", new TouchRect(f + wd * 0.5f - want * 0.5f, s.i.safe.y, want, 200f * u * Math.Min(1f, wd / u / 224f))); }
            foreach (var b in l.Buttons) put(b.ToString(), l.Get(b));
        }
        if (log) Console.Write(sb.ToString()); else System.IO.File.WriteAllText(file, sb.ToString());
    }
}

/// <summary>MAZRAA_ONLY=TouchScene: the live overlay alone, on a farm of its own.</summary>
static class TouchSceneTests { public static void Run() { Program.BuildWorld(); FakeEngine.Run(1f); TouchTests.Scene(); } }
