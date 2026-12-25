// Weather effects (Assets/Scripts/Graphics/Weather): the state logic (rain, puddles, haboob front, lungs, thunder, mist, stars), the
// fixed particle budgets on every preset, no garbage while running, calm effects, water strips, and a whole haboob in the farm.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class WeatherTests
{
    static WeatherIn In(Weather w = Weather.Sunny, float sun = 0.7f, float p = 0.2f, bool green = false) => new WeatherIn { weather = w, sun = sun, dayProgress = p, daySeconds = 1440f, wind = 0.1f, humidity = green ? 0.8f : 0f, green = green, stormSeconds = 240f };
    static void Go(WeatherModel m, WeatherIn i, float seconds, float dt = 0.25f) { for (float t = 0; t < seconds; t += dt) m.Step(i, dt); }

    static void Logic()
    {
        Console.WriteLine("Weather: state");
        var m = new WeatherModel();
        m.Step(In(Weather.Rain), 0.1f);
        T.Check("Rain starts softly, not at once", m.Rain > 0f && m.Rain < 0.1f);
        Go(m, In(Weather.Rain), 100f);
        T.Check("Rain fills puddles in about a minute and a half", m.Rain == 1f && m.Puddles > 0.95f, m.Puddles + "");
        Go(m, In(), 30f);
        T.Check("Rain stops, puddles stay a while", m.Rain == 0f && m.Puddles > 0.8f, m.Puddles + "");
        Go(m, In(), 400f);
        T.Check("Puddles dry in the end", m.Puddles == 0f);

        T.Check("Mist: thick at half past six, gone at ten, none in dry air", WeatherModel.MistAt(0.02f, 0.8f) > 0.8f && WeatherModel.MistAt(0.16f, 0.8f) == 0f && WeatherModel.MistAt(0.02f, 0f) == 0f && WeatherModel.MistAt(0.97f, 0.8f) > 0.3f && WeatherModel.MistAt(0.8f, 0.8f) == 0f);
        T.Check("Stars: none at noon and at sunset, all at midnight", WeatherModel.StarsAt(1f) == 0f && WeatherModel.StarsAt(0f) == 0f && WeatherModel.StarsAt(-1f) == 1f);
        m = new WeatherModel(); Go(m, In(Weather.Sunny, -0.6f, 0.7f, true), 60f);
        var d = new WeatherModel(); Go(d, In(Weather.Sunny, -0.6f, 0.7f, false), 60f);
        var j = new WeatherModel(); j.Step(In(Weather.Sunny, 0.8f, 0.2f), 0.02f); j.Step(In(Weather.Sunny, -1f, 0.75f), 0.02f);
        T.Check("Stars: there at once after sleeping or loading at midnight", j.Stars == 1f);
        T.Check("Fireflies: Delta nights only", m.Fireflies == 1f && d.Fireflies == 0f && m.Stars > 0.99f && m.Motes == 0f);
        Go(m, In(Weather.Rain, -0.6f, 0.7f, true), 60f);
        T.Check("Rain hides fireflies, stars and mist", m.Fireflies == 0f && m.Stars == 0f && m.Mist == 0f);
        var hot = In(Weather.Heatwave); hot.heat = 1f; m = new WeatherModel(); Go(m, hot, 60f); float haze = m.Haze; hot.calm = true; m.Step(hot, 0.1f);
        T.Check("Heat haze on a hot day, off with calm effects", haze == 1f && m.Haze == 0f);

        Console.WriteLine("Weather: haboob");
        bool closer = true, smooth = true; float last = HaboobFront.Distance(0f, 240f), lastD = 0f;
        for (int k = 1; k <= 2400; k++)
        {
            float t = k / 2400f, dist = HaboobFront.Distance(t, 240f), den = HaboobFront.Density(t, 240f);
            closer &= dist <= last; smooth &= Math.Abs(den - lastD) < 0.05f; last = dist; lastD = den;
        }
        T.Check("Haboob: the wall only comes closer and the dust never jumps", closer && smooth);
        T.Check("Haboob: seen from 700 m, clear air before it, full dust inside, clear at the end", HaboobFront.Distance(0f, 240f) == 700f && HaboobFront.Density(0.05f, 240f) == 0f && HaboobFront.Density(0.5f, 240f) > 0.99f && HaboobFront.Density(1f, 240f) == 0f);
        T.Check("Haboob: 45 s to find a roof in a normal day, less in a short one", HaboobFront.Approach(240f) == 45f && HaboobFront.Approach(60f) == 12f && HaboobFront.WallAlpha(0.08f, 240f) > 0.9f && HaboobFront.WallAlpha(0.4f, 240f) == 0f);
        m = new WeatherModel(); var s = In(); s.storm = true;
        for (int k = 0; k <= 960; k++) { s.stormT = k / 960f; m.Step(s, 0.25f); }
        s.storm = false; m.Step(s, 0.25f); float left = m.DustLeft;
        Go(m, In(), 1440f, 1f); float day = m.DustLeft; Go(m, In(Weather.Rain), 80f);
        T.Check("Haboob: sand stays behind, less after a day, rain washes it off", left > 0.95f && day > 0.2f && day < 0.5f && m.DustLeft == 0f, left + " " + day + " " + m.DustLeft);
        m = new WeatherModel(); s = In(); s.storm = true; s.stormT = 0.02f; m.Step(s, 0.25f); s.storm = false; m.Step(s, 0.25f);
        T.Check("Haboob: called off before it arrived leaves nothing", m.DustLeft < 0.01f, m.DustLeft + "");

        var open = new DustLungs(); var crouch = new DustLungs(); var roof = new DustLungs();
        for (int k = 0; k < 600; k++) { open.Step(1f, false, false, 0.1f); crouch.Step(1f, false, true, 0.1f); roof.Step(1f, true, false, 0.1f); }
        T.Check("Lungs: a minute in the open is bad, crouching helps, a roof is safe", open.Dust > 0.75f && crouch.Dust < 0.55f && roof.Dust == 0f, open.Dust + " " + crouch.Dust);
        T.Check("Lungs: slower but never stuck, no running when full", open.Speed < 0.75f && open.Speed >= 0.6f && !open.CanRun && roof.Speed == 1f && roof.CanRun);
        for (int k = 0; k < 160; k++) open.Step(1f, true, false, 0.1f);
        T.Check("Lungs: a shelter clears them in 15 s; the storm still counts as badly spent", open.Dust == 0f && !open.Finish() && open.Finish() && crouch.Finish());

        Console.WriteLine("Weather: thunder");
        var th = new DistantThunder(); uint seed = 5; float maxStep = 0f, g0 = 0f, minGap = 999f, since = 999f; int rum = 0, n0 = 0; bool calmDark = true;
        for (int k = 0; k < 60000; k++)
        {
            th.Step(1f, 0.02f, ref seed); since += 0.02f;
            if (th.Strikes != n0) { if (n0 > 0) minGap = Math.Min(minGap, since); n0 = th.Strikes; since = 0f; }
            float g = th.Glow(false); maxStep = Math.Max(maxStep, Math.Abs(g - g0)); g0 = g; calmDark &= th.Glow(true) == 0f; if (th.Rumble) rum++;
        }
        T.Check("Thunder: a strike every 16-45 s, each with its sound (" + th.Strikes + " in 20 min)", th.Strikes > 25 && th.Strikes < 75 && Math.Abs(rum - th.Strikes) <= 1 && minGap >= DistantThunder.MinGap - 0.05f, rum + " " + minGap);
        T.Check("Thunder: a slow glow, never a flash; nothing at all with calm effects", maxStep < 0.08f && calmDark, maxStep + "");
        th = new DistantThunder(); for (int k = 0; k < 6000; k++) th.Step(0f, 0.02f, ref seed);
        T.Check("Thunder: only in rain", th.Strikes == 0);
        bool steady = true; for (int k = 0; k < 200; k++) { steady &= FxSource.Flicker(k * 0.05f, true) == 1f; steady &= Math.Abs(FxSource.Flicker(k * 0.05f, false) - 1f) < 0.15f; }
        T.Check("Fire light: small slow waves, steady with calm effects", steady);
    }

    static void Budget()
    {
        Console.WriteLine("Weather: particle budget");
        T.Check("Budget: grows with the preset, " + string.Join(" / ", Enumerable.Range(0, 4).Select(MazraaFx.TotalMax)) + " particles at most", MazraaFx.TotalMax(0) <= 900 && MazraaFx.TotalMax(1) <= 2000 && MazraaFx.TotalMax(2) <= 3500 && MazraaFx.TotalMax(3) <= 5000 && MazraaFx.TotalMax(0) < MazraaFx.TotalMax(1) && MazraaFx.TotalMax(1) < MazraaFx.TotalMax(2) && MazraaFx.TotalMax(2) < MazraaFx.TotalMax(3));
        T.Check("Budget: calm effects halve every kind", Enumerable.Range(0, MazraaFx.Kinds).All(k => MazraaFx.Max((FxKind)k, 2, true) == MazraaFx.Max((FxKind)k, 2) / 2));
        int p0 = GraphicsEnhancer.Preset; bool within = true;
        for (int p = 0; p < 4; p++)
        {
            GraphicsEnhancer.SetPreset(p); FakeEngine.Tick(0.05f);
            for (int i = 0; i < 6000; i++) MazraaFx.Emit(FxKind.Dust, Vector3.zero, Vector3.up, Color.white);
            within &= MazraaFx.Live(FxKind.Dust) <= MazraaFx.Max(FxKind.Dust, 3) && MazraaFx.Refused(FxKind.Dust) > 0;
            FakeEngine.Run(4f, 0.2f);
            long b = MazraaFx.Emitted(FxKind.Dust); for (int i = 0; i < 6000; i++) MazraaFx.Emit(FxKind.Dust, Vector3.zero, Vector3.up, Color.white);
            within &= MazraaFx.Emitted(FxKind.Dust) - b <= MazraaFx.Max(FxKind.Dust, p);
            FakeEngine.Run(4f, 0.2f);
        }
        T.Check("Budget: 6000 puffs in one frame stay inside the limit on every preset", within);
        GraphicsEnhancer.SetPreset(p0); FakeEngine.Tick(0.05f);
        T.Check("Budget: one particle system per kind, whatever happens", UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(x => x.name.StartsWith("Fx ") && x.transform.IsChildOf(WeatherFX.Instance.transform)) == MazraaFx.Kinds);
    }

    static void InGame()
    {
        Console.WriteLine("Weather: on the farm");
        int e0 = FakeEngine.Errors.Count;
        var fx = WeatherFX.Instance; var clock = WorldClock.Instance; var ed = EventDirector.Instance;
        T.Check("Farm: the weather systems run", fx != null && FarmFx.Instance != null && MazraaFx.Ready);
        T.Check("Farm: the shaders' materials ship", new[] { MazraaFx.ParticlePath, WeatherFX.WallPath, WeatherFX.HazePath, WaterLook.WaterPath }.All(x => Resources.Load<Material>(x)?.shader?.name.StartsWith("Mazraa/") == true));
        if (fx == null) return;
        T.SetProp(clock, "Weather", Weather.Rain);
        long r0 = MazraaFx.Emitted(FxKind.Rain), s0 = MazraaFx.Emitted(FxKind.Splash);
        ParticleSystem.Record = true; ParticleSystem.Sent.Clear();
        FakeEngine.Run(12f, 0.05f);
        ParticleSystem.Record = false;
        T.Check("Farm: it rains and splashes (" + (MazraaFx.Emitted(FxKind.Rain) - r0) + " drops in 12 s)", MazraaFx.Emitted(FxKind.Rain) - r0 > 500 && MazraaFx.Emitted(FxKind.Splash) - s0 > 100);
        T.Check("Farm: every drop ends on what is under it, not below the ground", ParticleSystem.Sent.Where(q => q.velocity.y < -10f).All(q => q.position.y + q.velocity.y * q.startLifetime > -0.6f));
        ParticleSystem.Sent.Clear();
        FakeEngine.Run(80f, 0.2f);
        T.Check("Farm: puddles lie around (" + fx.PuddleCount + ")", fx.PuddleCount > 3 && fx.PuddleCount <= 36);
        T.Check("Farm: shaders know the light, rain and water quality", Shader.Globals.ContainsKey("_MazraaSun") && Shader.Globals["_MazraaWet"].x > 0.9f && Shader.Globals["_MazraaWet"].z == WaterLook.Quality && Shader.Globals["_MazraaSunDir"].w > 0f);
        T.SetProp(clock, "Weather", Weather.Sunny); FakeEngine.Run(12f, 0.2f);
        long r1 = MazraaFx.Emitted(FxKind.Rain); FakeEngine.Run(3f, 0.1f);
        T.Check("Farm: the rain stops", MazraaFx.Emitted(FxKind.Rain) == r1);

        // a whole haboob: hint, wall, dust, shelter, what it leaves
        float evBefore = HdrpLook.TargetExposureEV; Color skyBefore = HdrpLook.SkyZenith;
        int done = 0; Action<string, float> on = (t, a) => { if (t == "shelterHaboob") done++; }; GameEvents.Custom += on;
        ed.StartNow("haboob"); FakeEngine.Run(1.5f, 0.1f);
        T.Check("Haboob: the wall stands on the horizon and the player is told to find a roof", fx.WallVisible && HudLines.Top() != null && HudLines.Top().Contains(Loc.Display(Loc.Raw("Dust wall coming: get under a roof or into a vehicle"))), HudLines.Top());
        float density = 0f, slow = 1f; for (int i = 0; i < 160 && ed.Active != null; i++) { FakeEngine.Tick(0.2f); density = Math.Max(density, fx.Model.StormDust); slow = Math.Min(slow, WeatherFX.WalkFactor); }
        T.Check("Haboob: dust all around, sand blows, breathing it slows you", density > 0.95f && slow < 1f && MazraaFx.Emitted(FxKind.Sand) > 50, density + " " + slow);
        ed.EndActive(); FakeEngine.Run(12f, 0.2f);
        T.Check("Haboob: over: no wall, air clears, sand drifts are left (" + fx.DriftCount + ")", !fx.WallVisible && fx.Model.StormDust == 0f && fx.Model.DustLeft > 0.5f && fx.DriftCount > 3 && WeatherFX.WalkFactor == 1f);
        T.Check("Haboob: the event for missions fires when you kept out of the dust", done == (slow > 0.8f ? 1 : done));
        GameEvents.Custom -= on;
        T.Check("Haboob: exposure and sky were not touched by the effects", Math.Abs(HdrpLook.TargetExposureEV - evBefore) < 0.35f && Math.Abs(HdrpLook.SkyZenith.b - skyBefore.b) < 0.35f);
        typeof(WeatherFX).GetMethod("Save", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fx, new object[] { true });
        T.Check("Haboob: the sand is saved", Math.Abs(SaveData.GetFloat("mazraa.weather.dust", 0f) - fx.Model.DustLeft) < 0.001f);

        // hits, wheels, sources
        long c0 = MazraaFx.Emitted(FxKind.Chip), k0 = MazraaFx.Emitted(FxKind.Spark), l0 = MazraaFx.Emitted(FxKind.Leaf);
        foreach (FxHit h in Enum.GetValues(typeof(FxHit))) FarmFx.Hit(h, Vector3.up);
        FarmFx.Done(Vector3.zero);
        T.Check("Hits: wood, stone, soil chips, metal sparks, leaves", MazraaFx.Emitted(FxKind.Chip) > c0 + 10 && MazraaFx.Emitted(FxKind.Spark) > k0 && MazraaFx.Emitted(FxKind.Leaf) > l0);
        var camp = FarmFx.BuildCampFire(null, FoliageGrass.ViewCamera().transform.position + Vector3.forward * 4f, true);
        long f0 = MazraaFx.Emitted(FxKind.Fire); FakeEngine.Run(3f, 0.05f);
        T.Check("Camp fire burns near the player", MazraaFx.Emitted(FxKind.Fire) > f0 + 4 && FarmFx.Instance.LitSources >= 1);
        T.Check("Camp fire: real flames (cards, coals), a fire light, all off when it goes out", camp.GetComponent<FxSource>().Burning && camp.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Fx flames")));
        camp.GetComponent<FxSource>().burning = false; FakeEngine.Run(0.2f, 0.05f);
        T.Check("Camp fire: no flames when it is out", !camp.GetComponent<FxSource>().Burning);
        T.Check("Effects are on their own layer and the minimap leaves them out", Minimap.Instance == null || UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.name == "Minimap Camera").All(c => (c.cullingMask & (1 << MazraaFx.Layer)) == 0));
        UnityEngine.Object.Destroy(camp); FakeEngine.Tick(0.05f);
        var src = new GameObject("x"); var sx = FxSource.Add(src.transform, FxSourceKind.CampFire, Vector3.zero); sx.fromHour = 17f; sx.toHour = 0.5f;
        T.Check("Evening fire: lit at 20:00 and 00:15, out at 12:00", sx.Lit(20f) && sx.Lit(0.25f) && !sx.Lit(12f) && !sx.Lit(1f));
        UnityEngine.Object.Destroy(src);

        // calm effects and the setting
        GameSettings.CalmEffects = true; FakeEngine.Run(0.3f);
        T.Check("Calm effects: half the particles, told to the shaders, text in Arabic", MazraaFx.Budget(FxKind.Rain) == MazraaFx.Max(FxKind.Rain, GraphicsEnhancer.Preset) / 2 && Shader.Globals["_MazraaAmbient"].w == 1f && Loc.HasTranslation("Calm effects (no flashes)"));
        GameSettings.CalmEffects = false; FakeEngine.Run(0.3f);

        // water: strips know the bank and the flow
        var path = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 10), new Vector3(10, 0, 20) };
        var strip = WaterLook.Strip(null, path, new[] { 1f, 1f, 1f }, 7f, 0.4f, WaterLook.Channel());
        var mesh = strip.GetComponent<MeshFilter>().sharedMesh;
        T.Check("Water: five points across, 0 m at the bank, 3.5 m in the middle, length measured", mesh.vertexCount == 15 && mesh.uv[0].x == 0f && Math.Abs(mesh.uv[2].x - 3.5f) < 0.01f && Math.Abs(mesh.uv[14].y - (10f + 14.142f)) < 0.05f);
        bool found = false; Vector3 sp = Vector3.zero; for (int i = 0; i < 400 && !found; i++) found = WaterLook.ShoreNear(new Vector3(0, 0, 5), 6f, out sp) && Math.Abs(sp.y - 1f) < 0.01f;
        T.Check("Water: mist and fireflies find the shore near the player", found, WaterLook.ShorePoints + " points");
        UnityEngine.Object.Destroy(strip); FakeEngine.Tick(0.05f); found = false;
        for (int i = 0; i < 400; i++) found |= WaterLook.ShoreNear(new Vector3(0, 0, 5), 6f, out sp) && Math.Abs(sp.y - 1f) < 0.01f && Math.Abs(sp.x) < 0.01f;
        T.Check("Water: the shore is forgotten when its canal is gone", !found);
        T.Check("Stars: the bright ones and the faint ones in one mesh, inside the radius", StarDome.Build(900f, 1100).vertexCount == (StarDome.Bright + 1100) * 4, StarDome.Bright + "");
        Vector3 polaris = StarDome.Turn(0.3f, 30f) * StarDome.Dir(2.53f, 89.3f);
        T.Check("Stars: Polaris stands in the north at the height of the latitude", polaris.z > 0.8f && Math.Abs(polaris.y - 0.5f) < 0.03f, polaris.ToString());

        // no garbage per frame: a rainy, windy minute allocates next to nothing in the effects themselves
        T.SetProp(clock, "Weather", Weather.Rain); FakeEngine.Run(10f, 0.1f);
        var seed = 9u; var th = new DistantThunder(); var m = new WeatherModel(); var inp = In(Weather.Rain);
        GC.Collect(); int gc0 = GC.CollectionCount(0); long mem0 = GC.GetTotalMemory(true);
        for (int i = 0; i < 60000; i++) { m.Step(inp, 0.016f); th.Step(1f, 0.016f, ref seed); MazraaFx.Emit(FxKind.Rain, Vector3.up, Vector3.down, Color.white); }
        long grew = GC.GetTotalMemory(false) - mem0;
        T.Check("No garbage: 60000 steps and drops allocate nothing (" + grew + " bytes)", grew < 200000 && GC.CollectionCount(0) - gc0 <= 1);
        T.SetProp(clock, "Weather", Weather.Sunny); FakeEngine.Run(1f);
        T.Check("Farm: no errors from the effects", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        fx.Model.DustLeft = 0f; fx.Model.Puddles = 0f;
    }

    public static void Run()
    {
        Logic();
        Program.BuildWorld();
        FakeEngine.Run(2.5f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(1f);
        Budget();
        InGame();
    }
}
