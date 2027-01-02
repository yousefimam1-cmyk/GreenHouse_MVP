#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios water, water_delta (the greenhouse water played from the dry house to the green one, every part looked at) and signs, signs_delta (every painted sign measured and photographed).</summary>
public partial class SladePlaytest
{
    /// <summary>The greenhouse screen is open: do every missing care with the keys (water has a page of its own).</summary>
    private IEnumerator TuneRows()
    {
        for (int i = 0; i < 6; i++)
        {
            var st = UIManager.Instance.Station; if (st == null || !st.IsOpen) yield break;
            int need = -1; var house = st.House; for (int c = 1; c < CareSim.Count && need < 0; c++) if (!house.Good((Care)c)) need = c;
            if (need < 0) yield break;
            for (int n = 0; n < 5 && st.Selected != need; n++) yield return Tap(Loc.IsArabic ? Key.LeftArrow : Key.RightArrow, 0.15f);
            yield return Tap(Key.Enter, 0.2f); yield return Real(5.4f);
        }
    }

    /// <summary>The smart greenhouse in pictures: untouched on a hot noon, the screen, after every care, and at night.</summary>
    private IEnumerator CareBody(bool delta)
    {
        yield return CloseAll(); var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.27f, Weather.Sunny); yield return Game(2f);
        foreach (var well in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (!well.IsRunning) well.StartWell();
        GreenhouseManager house = null; foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) if (g.randomizeModules) house = g; Need(house != null, "no second greenhouse");
        house.Do(Care.Water, false); yield return Game(2f); var t = GreenhouseHouse.Of(house);
        yield return Views(t, "care_before");
        yield return Use(house.GetComponentInChildren<ControllStation>(), "greenhouse screen", "care_post"); Need(UiOpen, "the screen did not open"); yield return Real(0.5f); yield return Shot("care_screen_sad");
        var st = UIManager.Instance.Station; st.Press((int)Care.Air); yield return Real(1.2f); yield return Shot("care_screen_busy"); yield return Real(4f);
        yield return TuneRows(); yield return Shot("care_screen_five"); Expect(house.Stars == 5, "five stars expected, got " + house.Stars); yield return CloseAll();
        yield return Game(4f); yield return Views(t, "care_after");
        clock.ApplyRemote(clock.Day, 0.62f, Weather.Sunny); yield return Game(3f); yield return Views(t, "care_night");
    }

    private IEnumerator Views(Transform t, string n)
    {
        Pace(0.05f, 2); yield return Tour(n + "_inside", t.TransformPoint(new Vector3(-0.1f, 1.7f, 7.6f)), t.TransformPoint(new Vector3(0.2f, 1.7f, -6f)));
        yield return Tour(n + "_beebox", t.TransformPoint(new Vector3(1.4f, 1.8f, -5f)), t.TransformPoint(new Vector3(3.3f, 1.1f, -7.35f)));
        yield return Tour(n + "_outside", t.TransformPoint(new Vector3(-9f, 6.5f, 13f)), t.TransformPoint(new Vector3(0f, 3.5f, 0f)));
    }

    private IEnumerator WaterRow(int row) { var l = UIManager.Instance.WaterPage.List; for (int n = 0; n < 30 && l.Selected != row; n++) yield return Press(l.Selected < row ? Key.DownArrow : Key.UpArrow); Need(l.Selected == row, "arrow keys do not reach water row " + row + " (at " + l.Selected + ")"); }

    /// <summary>The water page is open: fill, open the dry beds, close them in the green - with arrow keys and Enter only.</summary>
    private IEnumerator WaterByHand(string shots)
    {
        var page = UIManager.Instance.WaterPage; Need(page != null && page.IsOpen, "the water page is not open"); var w = page.Water; var s = w.Sim; float t0 = Time.time; bool filmed = false; Fast();
        if (s.clog > 0.5f) { int r = 1 + s.beds.Length + (s.mode == WaterMode.Timer ? 3 : 1); yield return WaterRow(r); yield return Tap(Key.Enter, 0.2f); Expect(s.clog < 0.1f, "the filter is not clean after Enter"); }
        if (s.tank < 4f && !s.filling) { yield return WaterRow(0); yield return Tap(Key.Enter, 0.2f); Expect(s.filling, "Enter on the tank row does not fill it"); if (shots != null) yield return Shot(shots + "_fill"); }
        while (s.tank < 4f && Time.time - t0 < 120f) yield return Game(2f);
        for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].moist < 0.5f) { yield return WaterRow(1 + i); yield return Tap(Key.Enter, 0.1f); Expect(s.beds[i].open, "Enter does not open the valve of bed " + (i + 1)); }
        t0 = Time.time; Pace(0.05f, 60);
        while (s.AnyOpen && Time.time - t0 < 120f)
        {
            yield return Game(1f); if (!filmed && shots != null && s.Average > 0.3f) { filmed = true; yield return Shot(shots + "_running"); }
            for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].open && s.beds[i].moist >= WaterSim.Target) { yield return WaterRow(1 + i); yield return Tap(Key.Enter, 0.05f); }
        }
        Fast(); Expect(s.AllAlive && !s.AnyOpen, "beds after watering: " + s.Write());
    }

    private IEnumerator WaterBody(bool delta)
    {
        yield return CloseAll(); var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.2f, Weather.Sunny); yield return Game(2f);
        foreach (var well in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (!well.IsRunning) well.StartWell();
        GreenhouseManager dry = null, green = null; foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) if (g.randomizeModules) dry = g; else green = g; Need(dry != null && green != null, "two greenhouses expected");
        foreach (var g in new[] { green, dry }) { var v = g.GetComponent<GreenhouseWaterView>(); Need(v != null && v.Drippers > 100, g.name + ": no drip lines"); Note(g.name + ": " + v.Drippers + " drippers, " + g.Water.Sim.Write()); }
        yield return Panorama(dry, "dry"); yield return Step2Water(dry);
        // everything bought and running: mist, sensors
        var eco = EconomyManager.Instance; eco.AddMoney(60000); Note("robot help: money for the upgrades"); var t = GreenhouseHouse.Of(dry);
        yield return Use(SpotOf(dry, WaterPart.Panel, -1), "water panel"); yield return Real(0.4f); var page = UIManager.Instance.WaterPage; int last = page.List.Rows.Count - 1;
        yield return WaterRow(last); yield return Tap(Key.Enter, 0.3f); Expect(dry.Water.Sim.kit == WaterKit.Timer, "the timer was not bought"); yield return Shot("water_page_timer");
        yield return WaterRow(page.List.Rows.Count - 1); yield return Tap(Key.Enter, 0.3f); Expect(dry.Water.Sim.kit == WaterKit.Sensor, "the sensors were not bought"); if (delta) { yield return WaterRow(0); yield return Tap(Key.RightArrow, 0.3f); Expect(dry.Water.Sim.source == WaterSource.Canal, "the canal cannot be chosen"); }
        yield return WaterRow(page.List.Rows.Count - 1); yield return Tap(Key.Enter, 0.3f); Expect(dry.Water.Sim.hasMist, "the mist was not bought"); yield return Shot("water_page_sensor"); yield return CloseAll();
        clock.ApplyRemote(clock.Day, 0.3f, Weather.Heatwave); foreach (var b in dry.Water.Sim.beds) b.moist = 0.4f; dry.Water.Sim.tank = 1.6f; yield return Game(4f); Note("misting " + dry.Water.Sim.Misting + ", " + dry.Water.Sim.Write());
        Pace(0.05f, 2); yield return Tour("water_mist_inside", t.TransformPoint(new Vector3(-0.1f, 1.75f, -4.4f)), t.TransformPoint(new Vector3(0.4f, 1.2f, 6f)));
        yield return Tour("water_beds_running_close", t.TransformPoint(new Vector3(0.2f, 1.0f, 0f)), t.TransformPoint(new Vector3(1.3f, 0.25f, 1.6f)));
        yield return Tour("water_tank_filling", t.TransformPoint(new Vector3(0.7f, 1.9f, -5.6f)), t.TransformPoint(new Vector3(2.75f, 1.3f, -7.7f)));
        clock.ApplyRemote(clock.Day, 0.3f, Weather.Sunny); yield return Panorama(green, "green"); Expect(green.HealthyCount == green.Cropbeds.Count, "the starter house is not healthy");
    }

    private static WaterSpot SpotOf(GreenhouseManager g, WaterPart part, int bed) { foreach (var s in g.GetComponentsInChildren<WaterSpot>(true)) if (s.part == part && (bed < 0 || s.bed == bed)) return s; return null; }

    private IEnumerator Step2Water(GreenhouseManager dry)
    {
        var s = dry.Water.Sim; s.tank = 0f;
        // by hand at the things themselves: fill at the tank, turn one tap, clean the filter
        yield return Use(SpotOf(dry, WaterPart.Tank, -1), "water tank", "water_at_tank"); Expect(s.filling, "E at the tank does not fill it"); yield return Game(8f); yield return Shot("water_tank_fills"); Expect(s.tank > 0.3f, "no water came into the tank: " + s.tank);
        yield return Use(SpotOf(dry, WaterPart.Valve, 1), "bed valve", "water_at_valve"); Expect(s.beds[1].open, "E at the valve does not open it"); yield return Game(20f); yield return Shot("water_valve_open"); Expect(s.beds[1].moist > 0.2f, "the bed did not get wet: " + s.beds[1].moist);
        yield return Use(SpotOf(dry, WaterPart.Valve, 1), "bed valve"); Expect(!s.beds[1].open, "E does not close the valve"); s.clog = 0.8f; yield return Use(SpotOf(dry, WaterPart.Filter, -1), "filter", "water_at_filter"); Expect(s.clog < 0.05f, "the filter is still clogged");
        // the page, with its guide
        yield return Use(SpotOf(dry, WaterPart.Panel, -1), "water panel", "water_at_panel"); Need(UiOpen && UIManager.Instance.WaterPage != null && UIManager.Instance.WaterPage.IsOpen, "the water page did not open"); yield return Real(0.5f); yield return Shot("water_page_guide");
        yield return WaterByHand("water_page"); yield return Real(0.4f); yield return Shot("water_page_done"); yield return CloseAll();
        yield return Use(dry.GetComponentInChildren<ControllStation>(), "control station"); if (UiOpen) { yield return Real(0.3f); yield return Shot("station_with_water"); yield return TuneRows(); yield return CloseAll(); } yield return Game(1f);
        Expect(dry.HealthyCount == dry.Cropbeds.Count, dry.HealthyCount + " healthy beds after watering and tuning"); yield return Panorama(dry, "watered");
    }

    private IEnumerator Panorama(GreenhouseManager g, string n)
    {
        var t = GreenhouseHouse.Of(g); System.Func<float, float, float, Vector3> P = (x, y, z) => t.TransformPoint(new Vector3(x, y, z)); Pace(0.05f, 2);
        yield return Tour("w_" + n + "_from_door", P(-0.3f, 1.75f, -8.4f), P(1.6f, 0.9f, -3f)); yield return Tour("w_" + n + "_unit", P(-0.4f, 1.7f, -5.4f), P(3f, 0.8f, -6.4f));
        yield return Tour("w_" + n + "_panel", P(1.6f, 1.6f, -4.1f), P(3.5f, 1.4f, -3.75f)); yield return Tour("w_" + n + "_heads", P(-0.1f, 1.5f, -4.6f), P(-0.1f, 0.4f, -1.6f)); yield return Tour("w_" + n + "_valve", P(1.05f, 1.15f, -3.9f), P(1.15f, 0.7f, -2.5f));
        yield return Tour("w_" + n + "_beds", P(-0.1f, 1.7f, -1.4f), P(1.6f, 0.3f, 2.5f)); yield return Tour("w_" + n + "_drippers", P(0.35f, 0.75f, 0.6f), P(1.1f, 0.2f, 1.5f));
    }

    // ------------------------------------------------------------------ signs

    private static string SignName(SignBoard s) { string a = s.transform.parent != null ? s.transform.parent.name : ""; if (s.transform.parent != null && s.transform.parent.parent != null) a = s.transform.parent.parent.name + " " + a; var b = new System.Text.StringBuilder(); foreach (char c in a) b.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : '_'); string r = b.ToString(); while (r.Contains("__")) r = r.Replace("__", "_"); r = r.Trim('_'); return r.Length > 34 ? r.Substring(r.Length - 34) : r; }

    private IEnumerator SignsBody()
    {
        yield return CloseAll(); var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.22f, Weather.Sunny); yield return Game(1f); var ow = OpenWorld.Instance;
        SignBoard.All.RemoveAll(x => x == null); var all = new List<SignBoard>(SignBoard.All); Note(all.Count + " signs"); int n = 0; var seen = new Dictionary<string, int>();
        foreach (var s in all)
        {
            if (s == null) continue; string name = SignName(s); int k; seen.TryGetValue(name, out k); seen[name] = k + 1; if (k > 0) name += "_" + (k + 1); n++;
            if (ow != null) ow.StreamNow(s.transform.position); for (var p = s.transform; p != null; p = p.parent) if (!p.gameObject.activeSelf) p.gameObject.SetActive(true); yield return Frames(3);
            // the real letters: inside the board and in its middle
            foreach (var t in s.Shown())
            {
                t.ForceMeshUpdate(true, true); var inf = t.textInfo; Vector2 lo = Vector2.one * 99f, hi = Vector2.one * -99f; for (int q = 0; q < inf.characterCount; q++) if (inf.characterInfo[q].isVisible) { lo = Vector2.Min(lo, inf.characterInfo[q].bottomLeft); hi = Vector2.Max(hi, inf.characterInfo[q].topRight); }   // the letters' own edges
                Vector3 c = t.transform.localPosition + t.transform.localRotation * (Vector3)((lo + hi) * 0.5f); float w = hi.x - lo.x, h = hi.y - lo.y; string at = name + " \"" + Snip(t.text) + "\": ";
                Expect(t.fontSize * 0.1f * t.transform.lossyScale.y >= 0.115f, at + "letters too small for 12 m: " + (t.fontSize * 0.1f).ToString("0.00") + " m");
                Expect(w > 0.02f && h > 0.02f, at + "no letters"); Expect(Mathf.Abs(c.x) + w * 0.5f <= s.width * 0.5f + 0.005f && Mathf.Abs(c.y) + h * 0.5f <= s.height * 0.5f + 0.005f, at + "leaves the board: " + w.ToString("0.00") + " x " + h.ToString("0.00") + " at " + c.x.ToString("0.00") + "," + c.y.ToString("0.00") + " on " + s.width + " x " + s.height);
                bool sided = t.alignment != TMPro.TextAlignmentOptions.Midline;   // two languages side by side: each starts at its own margin
                Expect((sided ? Mathf.Abs(Mathf.Abs(c.x) + w * 0.5f - s.width * SignBoard.FillX * 0.5f) < s.width * 0.04f : Mathf.Abs(c.x) < s.width * 0.04f) && Mathf.Abs(c.y - t.transform.localPosition.y) < s.height * 0.08f, at + "not in the middle: " + c.x.ToString("0.000") + "," + (c.y - t.transform.localPosition.y).ToString("0.000"));
            }
            Expect(Vector3.Dot(s.transform.up, Vector3.up) > 0.9995f, name + ": not level");
            float d = Mathf.Max(1.5f, Mathf.Max(s.width * s.transform.lossyScale.x * 1.05f, s.height * 2.2f)); Vector3 mid = s.transform.position, face = s.Out(0) * s.thickness * 0.5f;
            yield return Tour("s" + n.ToString("00") + "_" + name, mid + face + s.Out(0) * d + s.transform.right * d * 0.22f + Vector3.up * 0.12f * d, mid + face);
        }
    }
}
#endif
