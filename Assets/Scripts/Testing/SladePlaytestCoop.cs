#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios "coop_host" and "coop_guest": two copies of the game on one machine (Tests/playtest/coop.sh) play one farm over the
/// network. They meet at named points through small files in -mazraa-coop, tell each other what their farm looks like, and each
/// compares the other's with its own. The clock is the real one (no fixed step): two machines cannot share a slowed-down clock.</summary>
public partial class SladePlaytest
{
    private string coopDir, me, other;
    private bool liveClock;
    /// <summary>Second run (coop.sh with COOP_LAG): 120 ms and 2 % loss on every packet, and the guest reports a phone's patch version.</summary>
    private bool Lagged { get { return Arg("-mazraa-coop-lag", "") != ""; } }
    private bool IsHostSide { get { return me == "host"; } }
    private static MultiplayerManager Mpm { get { return MultiplayerManager.Instance; } }
    private static readonly CultureInfo Iv = CultureInfo.InvariantCulture;

    private void Post(string key, string text) { string f = Path.Combine(coopDir, key); try { File.WriteAllText(f + ".tmp", text); if (File.Exists(f)) File.Delete(f); File.Move(f + ".tmp", f); } catch (Exception e) { Debug.Log("[Coop] post " + key + ": " + e.Message); } }
    private string ReadPost(string key) { try { string f = Path.Combine(coopDir, key); return File.Exists(f) ? File.ReadAllText(f) : null; } catch (Exception) { return null; } }
    private IEnumerator Meet(string point, float sec = 300f) { Post("at_" + point + "_" + me, "1"); yield return Until(() => ReadPost("at_" + point + "_" + other) != null, sec, other + " at '" + point + "'"); }

    private IEnumerator Coop(string who)
    {
        me = who; other = who == "host" ? "guest" : "host"; coopDir = Arg("-mazraa-coop", Path.Combine(Path.GetTempPath(), "mazraa-coop")); Directory.CreateDirectory(coopDir);
        if (Lagged && !IsHostSide) { string[] v = Application.version.Split('.'); NetHandshake.GameVersion = v[0] + "." + (v.Length > 1 ? v[1] : "0") + ".77"; }   // a phone build with another patch number of the same release
        yield return ToMainMenu(false);
        yield return Step("new_career_wizard", 400f, WizardBody("najd")); yield return Step("arrival", 500f, ArrivalBody(false));
        yield return Step("own_farm", 200f, OwnFarm());
        liveClock = true;
        yield return Step("join_by_code", 900f, IsHostSide ? HostBody() : JoinBody("code"));
        yield return Step("late_join_state", 400f, SameBody("joined", 90f));
        yield return Step("see_each_other", 400f, SeeBody());
        yield return Step("walk", 400f, WalkBody());
        yield return Step("chat_ping_role", 300f, TalkBody());
        yield return Step("guest_well", 400f, GuestDoes("well", GuestWell(), 40f));
        yield return Step("guest_field", 400f, GuestDoes("field", GuestField(), 40f));
        yield return Step("guest_greenhouse", 900f, GuestDoes("greenhouse", GuestStation(), 40f));
        yield return Step("guest_buys", 400f, GuestDoes("buy", GuestBuys(), 40f));
        yield return Step("animals", 300f, AnimalsBody());
        yield return Step("guest_builds", 500f, GuestDoes("build", GuestBuilds(), 40f));
        yield return Step("guest_gathers_and_crafts", 500f, GuestDoes("craft", GuestCrafts(), 40f));
        yield return Step("guest_drives", 600f, DriveTogether(true));
        yield return Step("host_drives", 600f, DriveTogether(false));
        yield return Step("guest_ploughs", 1300f, GuestDoes("plough", GuestPloughs(), 60f));
        yield return Step("host_harvests", 1300f, HostDoes("harvest", HostHarvests(), 60f));
        yield return Step("host_sells", 1300f, HostDoes("sell", HostSells(), 60f));
        yield return Step("mission", 300f, MissionTogether());
        if (!Lagged) yield return Step("connection_lost_45s", 500f, FreezeBody());
        yield return Step("cable_pulled_40s", 500f, CutBody());
        yield return Step(Lagged ? "four_minutes" : "ten_minutes", 1200f, SoakBody());
        yield return Step("host_saves_and_loads", 900f, IsHostSide ? HostReloads() : GuestGoesHome("host_gone"));
        yield return Step("join_again", 900f, IsHostSide ? HostBody() : JoinBody("code2"));
        yield return Step("state_after_reload", 400f, SameBody("again", 90f));
        yield return Step("guest_leaves", 500f, IsHostSide ? GuestGone() : GuestLeaves());
    }

    // ------------------------------------------------------------------ own farm, host, join

    private string ownBefore;
    /// <summary>The parts of the own save a player would miss, one per line.</summary>
    private static string OwnSave()
    {
        var b = new StringBuilder();
        foreach (var line in SaveData.Export(null).Split('\n'))
        {
            string k = line.Split('\t')[0];
            if (k == "mazraa.money" || k == "mazraa.mission" || k == "mazraa.region" || k == "mazraa.farmName" || k == "mazraa.coop.probe" || k == "mazraa.feed" || k.StartsWith("mazraa.animal.") || k.StartsWith("mazraa.seed.") || k.StartsWith("mazraa.store.") || k.StartsWith("mazraa.build") || k.StartsWith("mazraa.world.land")) b.Append(line).Append('\n');
        }
        return b.ToString();
    }
    private IEnumerator OwnFarm()
    {
        Fast(); yield return Game(4f); Need(Body != null, "no player"); if (UiOpen) { yield return Press(Key.Enter); yield return Game(1f); }
        yield return CloseAll(); var tut = ControlsTutorial.Instance; if (tut != null && tut.Showing) yield return Tap(Key.Backspace, 0.5f);
        var eco = EconomyManager.Instance;
        // two different farms, so a mix-up shows
        eco.AddMoney(IsHostSide ? 20000 : 137); eco.AddGood(IsHostSide ? "wheat" : "milk", IsHostSide ? 120f : 9f); SaveData.SetString("mazraa.coop.probe", me);
        if (IsHostSide)
        {   // changed before the guest comes: a late join must bring all of it
            Note("robot help: money and materials given to the host's farm");
            foreach (var it in CraftData.Items) CraftStore.Add(it.id, 80); eco.AddGood("straw", 80f);
            var f = FieldNo(1) ?? FieldNo(0); foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) if (gh.randomizeModules) { gh.BreakModule(ModuleType.Irrigation); gh.BreakModule(ModuleType.Energy); } Note("robot help: two modules of the untuned greenhouse broken, for the guest to repair");
            FarmFields.Instance.HandJob(f.center); FarmFields.Instance.HandJob(f.center + f.Rotation * Vector3.right * 3f); eco.TryBuy(eco.Data.animals[0].id);
        }
        yield return Game(2f); SaveData.Save(); SaveData.Flush(true); ownBefore = OwnSave(); Note("own farm: " + ownBefore.Replace('\t', ' ').Replace('\n', ',')); yield return Shot("own_farm");
    }
    private IEnumerator OpenMultiplayer() { yield return CloseAll(); yield return Tap(Key.P, 0.5f); yield return Pick("Multiplayer"); yield return WaitPage("Multiplayer"); }
    private int hosted;
    private IEnumerator HostBody()
    {
        liveClock = true; RealTime(); yield return OpenMultiplayer(); yield return Shot(me + "_multiplayer_page"); yield return Pick("Host on local network"); yield return Until(() => NetSession.IsHost, 20f, "hosting"); yield return CloseAll();
        yield return OpenMultiplayer(); yield return Shot("host_shows_code"); Expect(Mpm.JoinCode.Length == 6, "no six-character code for the local network (address " + MultiplayerPanel.LanAddress() + ")"); yield return CloseAll();
        hosted++; Note("code " + Mpm.JoinCode + " for " + MultiplayerPanel.LanAddress()); Post(hosted == 1 ? "code" : "code2", Mpm.JoinCode);
        yield return Until(() => Mpm.Players.Count == 2, 400f, "a guest"); yield return Meet("in" + hosted, 600f); Need(NetSession.IsHost && Mpm.Players.Count == 2, "the guest did not stay");
    }
    private IEnumerator JoinBody(string codeKey)
    {
        liveClock = true; RealTime(); yield return Until(() => ReadPost(codeKey) != null, 700f, "the host's code"); string code = ReadPost(codeKey);
        yield return OpenMultiplayer(); yield return Pick("Join with a code"); yield return WaitPage("MpCode"); Need(GameMenu.Instance.PasteCode(code), "the page does not take the code " + code); yield return Shot("guest_code_typed");
        float t0 = Time.realtimeSinceStartup; yield return Pick("Join"); yield return Until(() => NetSession.IsClient, 60f, "the connection"); float t1 = Time.realtimeSinceStartup;
        yield return Real(0.5f); yield return RawShot("guest_loading"); walker = null;
        yield return Until(() => !Mpm.LoadingWorld && !LoadingScreen.Visible && Body != null && NetSession.IsClient, 500f, "the host's farm"); walker = null;
        Note("connected after " + (t1 - t0).ToString("F0") + " s, on the farm after " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s (two games on one slow machine)"); yield return Real(2f); yield return Shot("guest_on_the_farm", 8);
        Expect(SaveData.InSession, "the guest writes into the own save"); if (GameMenu.IsOpen || UiOpen) yield return CloseAll();
        yield return Meet("in" + (codeKey == "code" ? "1" : "2"), 300f);
    }

    // ------------------------------------------------------------------ comparing the two farms

    private static uint H(byte[] b) { uint h = 2166136261; foreach (var x in b) h = (h ^ x) * 16777619; return h; }
    private static string R(float v, string f = "0.##") { return v.ToString(f, Iv); }
    /// <summary>One line per thing; "~" lines are numbers with a tolerance (name, value, tolerance).</summary>
    private static string CoopState()
    {
        var b = new StringBuilder(); var eco = EconomyManager.Instance; var c = WorldClock.Instance; var m = MissionManager.Instance;
        b.Append("money=").Append(eco.Money).Append("\nregion=").Append(Regions.CurrentId).Append("\nday=").Append(c.Day).Append("\nweather=").Append(c.Weather);
        b.Append("\n~time=").Append(R(c.DayProgress, "0.####")).Append("=0.02");
        b.Append("\nmission=").Append(m.Index).Append("\n~missionProgress=").Append(R(m.Progress)).Append("=0.5\nfarm=").Append(new FarmSection().Capture().Replace('\u001f', '/').Replace('\u001e', ',').Replace('\u001d', ':'));
        foreach (var g in eco.Data.goods) if (eco.Stored(g.id) > 0.05f) b.Append("\n~store ").Append(g.id).Append('=').Append(R(eco.Stored(g.id))).Append("=0.6");
        int wells = 0; foreach (var w in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (w.IsRunning) wells++; b.Append("\nwells=").Append(wells);
        foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) b.Append("\ngreenhouse ").Append(gh.name).Append('=').Append(gh.CaptureModules());
        foreach (var f in FarmFields.Instance.Fields)
        {
            float g = 0f, w = 0f; for (int i = 0; i < f.Cells; i++) { g += f.Get(FieldLayer.Growth, i); w += f.Get(FieldLayer.Moisture, i); }
            b.Append("\nfield ").Append(f.id).Append('=').Append(H(f.ground)).Append('/').Append(H(f.crop)).Append("\n~growth ").Append(f.id).Append('=').Append(R(g / f.Cells, "0.####")).Append("=0.03\n~water ").Append(f.id).Append('=').Append(R(w / f.Cells, "0.####")).Append("=0.05");
        }
        var tr = Tractor.Instance; if (tr != null) b.Append("\ntool=").Append(tr.ActiveImplement).Append(tr.ActiveImplement != Implement.None && tr.ImplementLowered ? " down" : ""); b.Append("\n~tank=").Append(R(FarmFields.Instance.Tank.kg)).Append("=1");
        b.Append("\nbuildings=").Append(Buildings.Instance != null ? Buildings.Instance.Site.Pieces.Count + "/" + BuildNet.Checksum(Buildings.Instance.Site) : "-");
        b.Append("\ncraft=").Append(Crafting.Instance != null ? Crafting.Instance.Capture() : "-").Append("\ngather=").Append(GatherNodes.Instance != null ? GatherNodes.Instance.Capture() : "-");
        b.Append("\npen=").Append(AnimalPen.Instance != null ? AnimalPen.Instance.AnimalCount : 0).Append("\nplayers=").Append(string.Join(",", new List<string>(Mpm.Players.Values).ToArray())).Append("\ngoal=").Append(CoopGoals.Instance != null ? CoopGoals.Instance.Capture().Replace('\u001f', '/') : "-");
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) { string id = NetIds.Of(v).Replace('=', ':'); b.Append("\n~x ").Append(id).Append('=').Append(R(v.transform.position.x)).Append("=2\n~z ").Append(id).Append('=').Append(R(v.transform.position.z)).Append("=2"); }
        return b.ToString();
    }
    private static Dictionary<string, string[]> Lines(string s) { var d = new Dictionary<string, string[]>(); foreach (var l in (s ?? "").Split('\n')) { int i = l.IndexOf('='); if (i <= 0) continue; string k = l.Substring(0, i), v = l.Substring(i + 1); d[k] = k[0] == '~' ? new[] { v.Substring(0, v.LastIndexOf('=')), v.Substring(v.LastIndexOf('=') + 1) } : new[] { v }; } return d; }
    private static List<string> Differences(string mine, string theirs)
    {
        var l = new List<string>(); var a = Lines(mine); var b = Lines(theirs); if (theirs == null) { l.Add("nothing heard from the other game"); return l; }
        var keys = new List<string>(a.Keys); foreach (var k in b.Keys) if (!a.ContainsKey(k)) keys.Add(k);
        foreach (var k in keys)
        {
            string[] x, y; a.TryGetValue(k, out x); b.TryGetValue(k, out y); string sx = x != null ? x[0] : "none", sy = y != null ? y[0] : "none";
            if (k[0] == '~') { float p, q, tol = float.Parse((x ?? y)[1], Iv); if (!float.TryParse(sx, NumberStyles.Float, Iv, out p)) p = 0f; if (!float.TryParse(sy, NumberStyles.Float, Iv, out q)) q = 0f; if (Mathf.Abs(p - q) <= tol) continue; }
            else if (sx == sy) continue;
            l.Add(k + " " + Cut(sx) + " / " + Cut(sy));
        }
        return l;
    }
    private static string Cut(string s) { return s.Length > 90 ? s.Substring(0, 90) + "..(" + s.Length + ")" : s; }
    private int compared, unequal;
    /// <summary>Both games write down their farm until they agree (the state may take a moment) or the time is up.</summary>
    private IEnumerator Same(string point, float sec = 30f, bool must = true)
    {
        yield return Meet("cmp_" + point); float t0 = Time.realtimeSinceStartup; List<string> d;
        while (true)
        {
            string mine = CoopState(); Post("state_" + point + "_" + me, mine); d = Differences(mine, ReadPost("state_" + point + "_" + other));
            if (d.Count == 0 || Time.realtimeSinceStartup - t0 > sec) break;
            yield return Real(0.7f);
        }
        compared++; if (d.Count > 0) unequal++;
        string took = (Time.realtimeSinceStartup - t0).ToString("F0") + " s";
        if (d.Count == 0) Note("same farm on both sides (" + point + ", after " + took + ", " + Lines(CoopState()).Count + " things)"); else { string s = point + ", " + me + " / " + other + " after " + took + ": " + string.Join("; ", d.ToArray()); if (must) Expect(false, "farms differ at " + s); else Note("farms differ at " + s); }
        // the other game may need my newest state to agree as well
        Post("ok_" + point + "_" + me, "1"); float t1 = Time.realtimeSinceStartup;
        while (ReadPost("ok_" + point + "_" + other) == null && Time.realtimeSinceStartup - t1 < sec + 20f) { Post("state_" + point + "_" + me, CoopState()); yield return Real(0.7f); }
    }
    private IEnumerator SameBody(string point, float sec) { yield return Same(point, sec); yield return Shot(point + "_" + me); }

    // ------------------------------------------------------------------ the two players

    private RemotePlayer Friend { get { foreach (var r in Mpm.Remotes) if (r != null) return r; return null; } }
    private IEnumerator LookAtFriend(string shot)
    {
        var f = Friend; if (f == null) { Expect(false, "the other player is not there"); yield break; }
        yield return Aim(() => (Friend != null ? Friend.transform.position : Body.position + Body.forward) + Vector3.up * 1.1f, 2f, 60); yield return Shot(shot, 6);
        CheckVisible(f, "the other player");
    }
    private IEnumerator SeeBody()
    {
        RealTime(); yield return Meet("see");
        if (!IsHostSide) { float d = Friend != null ? Flat(Friend.TargetPosition, Body.position) : -1f; Note("the guest starts " + d.ToString("F1") + " m from the host"); Expect(d >= 0f && d < 14f, "the guest does not start next to the host: " + d.ToString("F0") + " m"); }
        yield return LookAtFriend(me + "_sees_" + other); Expect(Friend == null || Friend.PlayerName.Length > 0, "no name over the other player"); yield return Meet("seen");
    }
    /// <summary>One walks, the other watches: moving in between, and at the right place at the end.</summary>
    private IEnumerator WalkBody()
    {
        yield return Meet("walk0"); Vector3 centre = Body.position;
        foreach (string who in new[] { "host", "guest" })
        {
            if (me == who)
            {
                var way = new[] { new Vector3(9f, 0f, 0f), new Vector3(0f, 0f, 9f) }; foreach (var o in way) yield return Walk(centre + o, 1.5f, 25f);
                yield return Real(2f); Post("pos_" + who, NetText.V(Body.position)); yield return Meet("walked_" + who);
            }
            else
            {
                Pace(0f, 20); var seen = new HashSet<string>(); float far = 0f, jump = 0f; Vector3 start = Friend != null ? Friend.transform.position : Vector3.zero, last = start; float t0 = Time.realtimeSinceStartup; bool shot = false;
                while (ReadPost("pos_" + who) == null && Time.realtimeSinceStartup - t0 < 200f)
                {
                    var f = Friend; if (f != null) { Vector3 p = f.transform.position; seen.Add(NetText.V(p)); far = Mathf.Max(far, Flat(p, start)); jump = Mathf.Max(jump, Flat(p, last)); last = p; if (!shot && far > 3f) { shot = true; yield return LookAtFriend(me + "_watches_" + who + "_walk"); Pace(0f, 20); if (Friend != null) last = Friend.transform.position; } }
                    yield return null;
                }
                RealTime(); yield return Real(2f); Vector3 end = NetText.PV(ReadPost("pos_" + who)); float off = Friend != null ? Flat(Friend.transform.position, end) : 999f;
                Note(who + " walked " + far.ToString("F1") + " m, seen at " + seen.Count + " places, biggest step " + jump.ToString("F1") + " m, ends " + off.ToString("F2") + " m from the true place");
                Expect(off < 1f, who + " is shown " + off.ToString("F1") + " m from where they are"); Expect(far > 4f && seen.Count > 8, who + " was not seen walking (" + seen.Count + " places, " + far.ToString("F1") + " m)");
                yield return Meet("walked_" + who);
            }
        }
    }
    private IEnumerator TalkBody()
    {
        RealTime(); yield return Meet("talk"); string line = "Hello from the " + me;
        if (MultiplayerPanel.Instance != null) { yield return Tap(Key.Enter, 0.4f); Expect(MultiplayerPanel.Instance.ChatOpen, "Enter does not open the chat line"); yield return RawShot(me + "_chat_open"); yield return Tap(Key.Escape, 0.3f); }
        Mpm.SendChat(line); Mpm.SendEmote(0); CoopRoles.Set(IsHostSide ? CoopRole.Farmer : CoopRole.Driver);
        yield return Until(() => Mpm.ChatLog.Exists(c => c.message == "Hello from the " + other), 20f, "the other player's chat line", false); Expect(Mpm.ChatLog.Exists(c => c.message == "Hello from the " + other), "chat did not arrive"); yield return Shot(me + "_chat_arrived");
        yield return Meet("talk2"); if (!IsHostSide) CoopPing.Instance.Call(CoopPing.Kind.Come);
        yield return Until(() => CoopPing.Instance.Markers.Count > 0, 15f, "the ping", false); Expect(CoopPing.Instance.Markers.Count > 0, "no ping marker"); if (CoopPing.Instance.Markers.Count > 0) { Vector3 at = CoopPing.Instance.Markers[0].position + Vector3.up * 1.5f; if (IsHostSide) yield return Aim(() => at, 3f, 40); yield return Shot(me + "_ping"); }
        ulong id = IsHostSide ? 99UL : 0UL; foreach (var k in Mpm.Players.Keys) if (k != NetSession.Backend.LocalId) id = k;
        yield return Until(() => Mpm.RoleOf(id) == (IsHostSide ? CoopRole.Driver : CoopRole.Farmer), 10f, "the role", false); Expect(Mpm.RoleOf(id) == (IsHostSide ? CoopRole.Driver : CoopRole.Farmer), "the other player's role did not arrive"); yield return Meet("talk3");
    }

    // ------------------------------------------------------------------ the guest works, the host watches, then both compare

    private IEnumerator GuestDoes(string what, IEnumerator body, float sec)
    {
        yield return Meet("start_" + what); string before = CoopState();
        if (IsHostSide) { yield return Until(() => ReadPost("did_" + what) != null, 900f, "the guest to finish '" + what + "'"); yield return Real(1f); if (ReadPost("did_" + what) != "ok") Note("the guest could not do it"); }
        else { yield return Guard(body, what); Post("did_" + what, trouble == "" ? "ok" : trouble); if (trouble != "") Expect(false, trouble); trouble = ""; yield return CloseAll(); yield return Shot("guest_after_" + what); }
        var changed = Differences(before, CoopState()); var real = changed.FindAll(x => !x.StartsWith("~time") && !x.StartsWith("~water") && !x.StartsWith("~growth")); Note("changed here: " + (real.Count == 0 ? "nothing" : string.Join("; ", real.ToArray()))); Expect(real.Count > 0, "'" + what + "' changed nothing on this side");
        if (IsHostSide) yield return LookAtFriend("host_after_" + what);
        yield return Same(what, sec);
    }
    private IEnumerator GuestWell()
    {
        var w = Nearest<WellController>(Body.position, x => !x.IsRunning); if (w == null) { trouble = "every well runs already"; yield break; }
        yield return Use(w, "well"); yield return Until(() => w.IsRunning, 20f, "the well to run on the guest's side");
    }
    private IEnumerator GuestField()
    {
        var f = FieldNo(0); yield return Walk(f.center, 3f, 60f); int done = 0;
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = Body.position + Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized * 1.6f; p.y = f.center.y; yield return Aim(() => p, 2f, 50); yield return Frames(3);
            if (InteractionController.CurrentPrompt == null) continue; uint h = H(f.ground) ^ H(f.crop); yield return Press(Key.E); yield return Until(() => (H(f.ground) ^ H(f.crop)) != h, 10f, "the field to change", false); if ((H(f.ground) ^ H(f.crop)) != h) done++; yield return Shot("guest_field_" + (i + 1)); yield return Walk(f.center + f.Rotation * new Vector3(3f * i - 3f, 0f, 3f), 1f, 15f);
        }
        Need(done > 0, "E on the field changed nothing for the guest");
    }
    private IEnumerator GuestStation()
    {
        GreenhouseManager sick = null; foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) if (gh.randomizeModules) sick = gh; Need(sick != null, "no untuned greenhouse");
        yield return Use(Nearest<ControllStation>(sick.transform.position), "control station"); Need(UiOpen, "the station panel did not open"); yield return Real(0.5f); yield return Shot("guest_station"); yield return TuneRows(); yield return CloseAll();
        yield return Use(SpotOf(sick, WaterPart.Panel, -1), "water panel"); Need(UIManager.Instance.WaterPage != null && UIManager.Instance.WaterPage.IsOpen, "the water page did not open"); yield return WaterByHand("guest_water"); yield return CloseAll();
    }
    private IEnumerator GuestBuys()
    {
        yield return Use(Nearest<ShopStall>(Body.position), "farm shop"); Need(ShopUI.Instance != null && ShopUI.Instance.IsOpen, "the shop did not open"); yield return Real(0.4f); yield return Shot("guest_shop"); yield return CloseAll();
        var eco = EconomyManager.Instance; int m0 = Money; float feed = eco.Feed; string crop = eco.AvailableFieldCrops()[0].id; int seeds = eco.Seeds(crop);
        Need(eco.TryBuy("feed"), "feed cannot be bought by a guest"); Need(eco.TryBuy("seed_" + crop), "seeds cannot be bought by a guest"); yield return Until(() => Money < m0 && eco.Feed > feed + 5f && eco.Seeds(crop) > seeds, 20f, "money, feed and seeds to change"); Note("money " + m0 + " -> " + Money);
        // more than a helper may spend in a day
        string dear = null; foreach (var a in eco.Data.animals) if (a.price > Mpm_Limit() && a.price < Money) dear = a.id; if (dear != null) { int o = eco.Owned(dear); m0 = Money; eco.TryBuy(dear); yield return Real(3f); Expect(eco.Owned(dear) == o && Money == m0, "a helper bought a " + dear + " over the daily limit"); }
    }
    private static int Mpm_Limit() { return CoopRules.DailyLimit(Money) + 1; }
    private IEnumerator AnimalsBody()
    {
        yield return Meet("animals"); var eco = EconomyManager.Instance; int n = AnimalPen.Instance.AnimalCount; Post("pen_" + me, n.ToString(Iv)); yield return Meet("animals1");
        if (IsHostSide) { int ok = 0; foreach (var a in eco.Data.animals) if (ok < 3 && a.price < 3000 && eco.TryBuy(a.id)) ok++; Note("host bought " + ok + " animals"); }
        yield return Until(() => AnimalPen.Instance.AnimalCount > n, 20f, "the new animals", false); Expect(AnimalPen.Instance.AnimalCount > n, "the new animals are not in the pen"); yield return Same("animals", 30f);
        int bodies = 0; Vector3 mid = Vector3.zero; foreach (var a in AnimalPen.Instance.Animals) if (a != null) { bodies++; mid += a.transform.position; } Expect(bodies >= AnimalPen.Instance.AnimalCount, bodies + " bodies for " + AnimalPen.Instance.AnimalCount + " animals");
        if (bodies > 0) { mid /= bodies; yield return Tour(me + "_pen", mid + new Vector3(6f, 4f, -6f), mid + Vector3.up * 0.5f); }
    }
    private IEnumerator GuestBuilds()
    {
        Vector3 c = Vector3.zero; bool found = false; Vector3 farm = FarmFields.Instance.GridCenter;
        for (float r = 14f; r < 75f && !found; r += 5f) for (int i = 0; i < 16 && !found; i++)
        {
            Vector3 p = farm + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * r; float y0, y1; if (!TerrainHeight(p, out y0)) continue; p.y = y0; bool ok = true;
            foreach (var o in new[] { new Vector3(4, 0, 4), new Vector3(-4, 0, 4), new Vector3(4, 0, -4), new Vector3(-4, 0, -4) }) if (!TerrainHeight(p + o, out y1) || Mathf.Abs(y1 - y0) > 0.4f) ok = false;
            foreach (var col in Physics.OverlapBox(p + Vector3.up * 2.2f, new Vector3(5f, 1.9f, 5f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide)) if (!Own(col.transform) && !(col is TerrainCollider)) ok = false;
            foreach (var f in FarmFields.Instance.Fields) if (f.Contains(p, 6f)) ok = false; if (ok && !Buildings.Instance.IsOwnLand(p)) ok = false; if (ok) { c = p; found = true; }
        }
        Need(found, "no free place to build"); Vector3 stand = c + new Vector3(0f, 0f, -5f); yield return Walk(stand, 1.5f, 60f); if (!walkOk) yield return Teleport(stand, 0.5f, "building site");
        yield return Press(Key.B); yield return Real(0.6f); Need(BuildMode.IsOpen, "B does not open the build mode for a guest"); int n = Pieces;
        yield return CoopPut("foundation", c); object first = null; var all = Peek("Buildings.Instance.Site.Pieces") as IDictionary; if (all != null) foreach (var v in all.Values) first = v;
        if (first != null) { Vector3 a = (Vector3)Peek(first, "pos"); Quaternion q = Quaternion.Euler(0f, (float)Peek(first, "yaw"), 0f); Vector3 z = q * Vector3.forward * 1.5f; if (Vector3.Dot(z, c - stand) < 0f) z = -z; yield return CoopPut("wall", a + z + Vector3.up * 0.25f); }
        yield return Press(Key.B); yield return Real(0.3f); if (Pieces < n + 2) trouble = "the guest placed " + (Pieces - n) + " of 2 parts"; yield return Shot("guest_wall");
    }
    private IEnumerator CoopPut(string id, Vector3 at)
    {
        yield return PickPart(id); yield return Aim(() => at, 1f, 60); yield return Frames(4); int n = Pieces; yield return Shot("guest_ghost_" + id); yield return Press(Key.Enter); yield return Until(() => Pieces > n, 10f, id + " to appear", false);
        if (Pieces <= n) Note(id + " refused: '" + Peek("BuildMode.Instance.Reason") + "'");
    }
    private IEnumerator GuestCrafts()
    {
        string made = null; string shed = Crafting.Instance.Capture();
        foreach (var r in CraftData.Recipes) if (r.ByHand && CraftStore.Known(r.unlock)) { made = r.id; break; }
        Need(made != null, "no recipe to make by hand"); CraftNet.Do("craft.start", made, "1"); yield return Until(() => Crafting.Instance.Capture() != shed, 15f, "the shed or the queue to change after crafting " + made); Note("crafted " + made);
        yield return Tap(Key.R, 0.6f); yield return Shot("guest_craft_page"); yield return CloseAll();
        var seen = new HashSet<string>(); int got = 0;
        for (int round = 0; round < 5 && got == 0; round++)
        {
            object spot = null; float d = float.MaxValue; foreach (var s in GatherNodes.Instance.Near(Body.position, 80f)) { string kind = Peek(s, "def.id") as string; float x = Flat((Vector3)Peek(s, "pos"), Body.position); if (x < d && !seen.Contains(kind)) { d = x; spot = s; } }
            if (spot == null) break;
            string id = (string)Peek(spot, "def.id"); seen.Add(id); Vector3 at = (Vector3)Peek(spot, "pos"); var go = Peek(spot, "go") as GameObject; yield return Walk(at, 1.9f, 60f); if (go != null) { var r = go.GetComponentInChildren<Renderer>(); if (r != null) at = r.bounds.center; }
            yield return Aim(() => at, 2f, 60); yield return Frames(4); if (!InteractionController.HasTarget) { Note("no prompt at " + id + ", " + Flat(Body.position, at).ToString("F1") + " m away"); continue; }
            string g0 = GatherNodes.Instance.Capture(), prompt = Snip(InteractionController.CurrentPrompt); int n0 = ShedCount; Hold(Key.E, true); float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 25f && ShedCount <= n0) yield return null; yield return Shot("guest_gathers_" + id, 2, false); Hold(Key.E, false); yield return Real(1.5f);
            Note("gathered " + id + " (" + prompt + "): +" + (ShedCount - n0)); if (ShedCount > n0 || GatherNodes.Instance.Capture() != g0) got++;
        }
        Need(got > 0, "holding E gave the guest nothing at " + seen.Count + " kinds of spots");
    }

    // ------------------------------------------------------------------ vehicles

    private IEnumerator DriveTogether(bool guestDrives)
    {
        string p = guestDrives ? "gdrive" : "hdrive"; Vehicle v = guestDrives ? (Vehicle)FarmTruck.Instance : Tractor.Instance; yield return Meet(p + "0"); Vector3 from = v.transform.position;
        if (guestDrives != IsHostSide)
        {
            yield return Guard(Use(v, "vehicle"), "getting in"); yield return Until(() => Vehicle.Current == v, 15f, "sitting in the vehicle"); if (CutsceneDirector.Busy) yield return Film("vehicle"); Post(p + "_in", "1"); yield return Shot(me + "_drives");
            Vector3 ahead = from + Vector3.ProjectOnPlane(v.transform.forward, Vector3.up).normalized * 22f; yield return Drive(ahead, 4f, 40f, 6f); yield return Real(2f); Post(p + "_end", NetText.V(v.transform.position)); yield return Meet(p + "_stopped"); yield return Press(Key.E); yield return Until(() => Vehicle.Current == null, 10f, "getting out"); trouble = "";
        }
        else
        {
            yield return Until(() => ReadPost(p + "_in") != null, 300f, "the other to sit in the vehicle"); yield return Until(() => v.RemoteDriven, 15f, "the vehicle to be driven by the other", false); Expect(v.RemoteDriven, "the vehicle is not marked as driven by the other player"); Expect(!v.CanInteract, "a second player could get in");
            Pace(0f, 20); var seen = new HashSet<string>(); float far = 0f, t0 = Time.realtimeSinceStartup; bool shot = false;
            while (ReadPost(p + "_end") == null && Time.realtimeSinceStartup - t0 < 250f) { seen.Add(NetText.V(v.transform.position)); far = Mathf.Max(far, Flat(v.transform.position, from)); if (!shot && far > 3f) { shot = true; Vector3 at = v.transform.position; yield return Tour(me + "_sees_vehicle_move", at + new Vector3(8f, 4f, -8f), at + Vector3.up); Pace(0f, 20); } yield return null; }
            RealTime(); yield return Real(2f); float off = Flat(v.transform.position, NetText.PV(ReadPost(p + "_end"))); Note("vehicle seen moving " + far.ToString("F1") + " m over " + seen.Count + " places, " + off.ToString("F2") + " m from the true place at the end"); Expect(off < 1.5f, "the vehicle stands " + off.ToString("F1") + " m from where the driver left it"); Expect(far > 5f && seen.Count > 8, "the vehicle was not seen moving"); yield return Meet(p + "_stopped"); yield return Until(() => !v.RemoteDriven, 15f, "the vehicle to be free", false); Expect(!v.RemoteDriven && v.CanInteract, "the vehicle is not free after the driver got out");
        }
        yield return Same(p, 40f);
    }
    private IEnumerator HostDoes(string what, IEnumerator body, float sec)
    {
        yield return Meet("start_" + what); string before = CoopState();
        if (!IsHostSide) { yield return Until(() => ReadPost("did_" + what) != null, 900f, "the host to finish '" + what + "'"); yield return Real(1f); }
        else { yield return Guard(body, what); Post("did_" + what, trouble == "" ? "ok" : trouble); if (trouble != "") Expect(false, trouble); trouble = ""; yield return CloseAll(); }
        yield return Shot(me + "_after_" + what); var f = FieldNo(0); yield return Tour(me + "_sees_" + what, f.center + new Vector3(-13f, 11f, -13f), f.center);
        var d = Differences(before, CoopState()).FindAll(x => !x.StartsWith("~time") && !x.StartsWith("~water") && !x.StartsWith("~growth")); Note("changed here: " + (d.Count == 0 ? "nothing" : string.Join("; ", d.ToArray())));
        yield return Same(what, sec);
    }
    private static int Count(FarmField f, Ground g) { int n = 0; for (int i = 0; i < f.Cells; i++) if (f.G(i) == g) n++; return n; }
    /// <summary>The guest hitches the plough, lets it down and drives over the second field; the host sees the furrows and the tool.</summary>
    private IEnumerator GuestPloughs()
    {
        var t = Tractor.Instance; var f = FieldNo(1) ?? FieldNo(0); yield return Use(t, "tractor"); yield return Until(() => Vehicle.Current == t, 15f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor");
        if (t.ActiveImplement != Implement.Plow) { t.Attach(Implement.Plow); Note("robot help: plough hitched without reversing up to it"); }
        Vector3 fw = f.Rotation * Vector3.forward, side = f.Rotation * Vector3.right; float half = f.depth * 0.5f, w = FarmTools.Width(Implement.Plow); int n0 = Count(f, Ground.Ploughed), dir = 1;
        for (int k = 0; k < 2; k++, dir = -dir)
        {
            Vector3 c = f.center + side * (-f.width * 0.5f + w * (0.5f + k)), a = c - fw * dir * (half + 9f); if (k == 0) { t.RescueTo(a, f.yaw); yield return Game(1f); Note("robot help: tractor placed at the field"); } else yield return Drive(a, 2.5f, 45f, 4f);
            if (k > 0 && !driveOk) { t.RescueTo(a, f.yaw + 180f); yield return Game(1f); Note("robot help: tractor turned round"); }
            if (!t.ImplementLowered) { yield return Press(Key.V); yield return Game(1f); } yield return DriveLane(a, c + fw * dir * (half + 4f), 60f); if (k == 0) yield return Shot("guest_ploughing");
        }
        yield return Real(2f); int n = Count(f, Ground.Ploughed) - n0; Note("ploughed " + n + " of " + f.Cells + " cells, seen by the guest"); Need(n > f.Cells / 4, "the guest's plough changed only " + n + " cells");
        Hold(Key.Space, true); yield return Until(() => Mathf.Abs(t.Speed) < 0.2f, 8f, "standing still", false); ReleaseAll(); yield return Press(Key.E); yield return Until(() => Vehicle.Current == null, 10f, "getting out");
    }
    /// <summary>The host cuts a ripe field with the tractor's harvester.</summary>
    private IEnumerator HostHarvests()
    {
        var t = Tractor.Instance; var f = FieldNo(0); var ff = FarmFields.Instance; Sow(f, "wheat", 1f); ff.Tank.kg = 0f; Note("robot help: field 1 set ripe by script"); yield return Real(4f);
        yield return Use(t, "tractor"); yield return Until(() => Vehicle.Current == t, 15f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor"); t.Attach(Implement.Harvester); yield return Game(1f);
        Vector3 fw = f.Rotation * Vector3.forward, side = f.Rotation * Vector3.right; float half = f.depth * 0.5f, w = FarmTools.Width(Implement.Harvester); int dir = 1;
        for (int k = 0; k < 2; k++, dir = -dir)
        {
            Vector3 c = f.center + side * (-f.width * 0.5f + w * (0.5f + k)), a = c - fw * dir * (half + 9f); if (k == 0) { t.RescueTo(a, f.yaw); yield return Game(1f); Note("robot help: tractor placed at the field"); } else yield return Drive(a, 2.5f, 45f, 4f);
            if (k > 0 && !driveOk) { t.RescueTo(a, f.yaw + (dir < 0 ? 180f : 0f)); yield return Game(1f); Note("robot help: tractor placed at the field"); }
            if (!t.ImplementLowered) { yield return Press(Key.V); yield return Game(1f); } yield return DriveLane(a, c + fw * dir * (half + 4f), 60f); if (CutsceneDirector.Busy) yield return Film("first_harvest");
        }
        int left = 0; for (int i = 0; i < f.Cells; i++) if (FarmSim.Ripe(f, i)) left++; Note("harvest: " + left + " of " + f.Cells + " cells left, tank " + ff.Tank.kg.ToString("F0") + " kg"); Need(left < f.Cells / 2, "the harvest cut too little");
        Hold(Key.Space, true); yield return Until(() => Mathf.Abs(t.Speed) < 0.2f, 8f, "standing still", false); ReleaseAll(); if (t.ImplementLowered) yield return Press(Key.V); yield return Press(Key.E); yield return Until(() => Vehicle.Current == null, 10f, "getting out");
    }
    private IEnumerator HostSells()
    {
        var truck = FarmTruck.Instance; yield return Use(truck, "truck"); yield return Until(() => Vehicle.Current == truck, 15f, "sitting in the truck"); if (CutsceneDirector.Busy) yield return Film("truck");
        yield return SellBody(); float grain = FarmFields.Instance.UnloadTank(); Note("robot help: harvester tank emptied into the store, " + grain.ToString("F0") + " kg"); Hold(Key.Space, true); yield return Until(() => Mathf.Abs(truck.Speed) < 0.2f, 8f, "standing still", false); ReleaseAll(); yield return Press(Key.E); yield return Until(() => Vehicle.Current == null, 10f, "getting out");
    }
    private IEnumerator MissionTogether()
    {
        yield return Meet("mission"); var m = MissionManager.Instance; int i0 = m.Index; if (IsHostSide) { Note("robot help: the goal is completed by script"); m.ApplyRemote(i0 + 1, 0f, true); SaveData.SetInt("mazraa.mission", m.Index); SaveData.SetFloat("mazraa.missionProgress", 0f); }
        yield return Until(() => m.Index > i0, 20f, "the next goal", false); Expect(m.Index > i0, "the goal did not go on"); yield return Shot(me + "_mission"); yield return Same("mission", 30f);
    }

    // ------------------------------------------------------------------ losing the connection, a long time, going home

    private IEnumerator FreezeBody()
    {
        yield return Meet("freeze");
        if (!IsHostSide)
        {
            float t0 = Time.realtimeSinceStartup; Post("freeze_guest", "45"); yield return Until(() => Time.realtimeSinceStartup - t0 > 40f, 200f, "the game to be frozen from outside"); bool lost = false; float t1 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t1 < 25f && !lost) { if (Mpm.Reconnecting) lost = true; yield return null; }
            if (lost) yield return RawShot("guest_reconnecting"); Note(lost ? "the game noticed the lost connection" : "the connection survived 45 s"); yield return Until(() => !Mpm.Reconnecting && NetSession.Backend.Mode == NetMode.Client, 120f, "being back on the farm"); Note("back after " + (Time.realtimeSinceStartup - t1).ToString("F0") + " s"); Post("thawed", "1");
        }
        else
        {
            bool away = false; float t0 = Time.realtimeSinceStartup; while (ReadPost("thawed") == null && Time.realtimeSinceStartup - t0 < 300f) { if (Mpm.AwayNames.Count > 0 || Friend == null) away = true; yield return null; } Expect(away, "the host never noticed that the guest was gone"); Need(ReadPost("thawed") != null, "the guest did not come back"); EconomyManager.Instance.AddMoney(11); yield return Until(() => Mpm.Players.Count == 2, 30f, "the guest in the list");
        }
        yield return Same("thawed", 60f); yield return Until(() => Friend != null, 60f, "the friend being back"); yield return LookAtFriend(me + "_after_reconnect");
    }
    /// <summary>coop.sh drops every packet between the two games for 40 s: both run on, neither hears the other.</summary>
    private IEnumerator CutBody()
    {
        yield return Meet("cut"); RealTime(); float t0 = Time.realtimeSinceStartup;
        if (!IsHostSide)
        {
            Post("cut_net", "40"); yield return Until(() => Mpm.Reconnecting, 60f, "the game to notice that nobody answers"); Note("noticed after " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s"); yield return Shot("guest_reconnecting"); Expect(NetSession.IsClient && SaveData.InSession, "the guest fell out of the host's farm at once"); int m = Money; EconomyManager.Instance.AddMoney(500); Expect(Money == m, "money could be made while cut off");
            yield return Until(() => !Mpm.Reconnecting && NetSession.Backend.Mode == NetMode.Client, 150f, "coming back"); Note("back " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s after the cable was pulled, without loading the farm again: " + !Mpm.LoadingWorld); Post("reconnected", "1");
        }
        else
        {
            yield return Until(() => ReadPost("net_is_cut") != null, 30f, "the cut", false); yield return Until(() => Friend == null, 60f, "the guest to vanish", false); Expect(Friend == null, "a guest nobody hears still stands on the farm"); EconomyManager.Instance.AddMoney(13); FarmFields.Instance.HandJob(FieldNo(0).center + Vector3.right * 4f);
            yield return Until(() => ReadPost("reconnected") != null, 200f, "the guest to come back"); yield return Until(() => Mpm.Players.Count == 2, 20f, "one guest in the list", false); Expect(Mpm.Players.Count == 2, Mpm.Players.Count + " players in the list after the guest came back"); Expect(Mpm.AwayNames.Count == 0, "a place is still kept for a guest who is back");
        }
        yield return Same("reconnected", 60f); yield return LookAtFriend(me + "_after_cable");
    }
    private IEnumerator SoakBody()
    {
        yield return Meet("soak"); float t0 = Time.realtimeSinceStartup; int bad0 = unequal, rounds = Lagged ? 4 : 10; Vector3 home = Body.position; var rnd = new System.Random(IsHostSide ? 1 : 2);
        for (int i = 0; i < rounds; i++)
        {
            yield return Walk(home + new Vector3(rnd.Next(-10, 11), 0f, rnd.Next(-10, 11)), 2f, 20f);
            if (i % 3 == (IsHostSide ? 0 : 1)) { var f = FieldNo(i % 2); Vector3 p = f.center + f.Rotation * new Vector3(rnd.Next(-6, 7), 0f, rnd.Next(-6, 7)); yield return Walk(p, 2f, 40f); FarmFields.Instance.HandTool(FieldTool.Hoe, p, 0f); }
            if (i % 4 == 2) EconomyManager.Instance.TryBuy("feed");
            while (Time.realtimeSinceStartup - t0 < (i + 1) * 60f) yield return null;
            yield return Same("soak" + i, 30f, false); if (NetSession.Mode == NetMode.Offline || Mpm.Reconnecting) { Expect(false, "the connection broke in minute " + (i + 1)); break; }
        }
        yield return Shot(me + "_after_ten_minutes"); Note(rounds + " minutes: " + (unequal - bad0) + " of " + rounds + " comparisons differ"); Expect(unequal == bad0, (unequal - bad0) + " of " + rounds + " comparisons differ");
    }
    private string stateSaved;
    private IEnumerator HostReloads()
    {
        yield return Meet("reload"); yield return SaveBody(); stateSaved = CoopState(); yield return LoadBody(); Expect(!NetSession.IsOnline, "still hosting after loading a save"); Post("host_gone", "1");
        var d = Differences(stateSaved, CoopState()).FindAll(x => !x.StartsWith("players") && !x.StartsWith("goal") && !x.StartsWith("~x") && !x.StartsWith("~z") && !x.StartsWith("~time") && !x.StartsWith("~water") && !x.StartsWith("~growth")); Expect(d.Count == 0, "the host's farm after loading differs: " + string.Join("; ", d.ToArray()));
        yield return Until(() => ReadPost("guest_home") != null, 400f, "the guest to be home");
    }
    private IEnumerator Home(string how)
    {
        RealTime(); walker = null; yield return Until(() => !NetSession.IsClient, 200f, "leaving the host's farm"); yield return Until(() => !SaveData.InSession && !LoadingScreen.Visible && Body != null && EconomyManager.Instance != null, 400f, "the own farm"); walker = null; string now = OwnSave();
        var d = Differences(ownBefore.Replace("\t", "="), now.Replace("\t", "=")); Expect(d.Count == 0, "the guest's own farm changed (" + how + "): " + string.Join("; ", d.ToArray())); Expect(SaveData.GetString("mazraa.coop.probe", "") == "guest", "this is not the guest's own farm");
        SaveData.Flush(true); string file = File.ReadAllText(SaveData.Path); Expect(file.Contains("mazraa.coop.probe"), "the save file is not the own farm"); Note("status: " + Mpm.Status); yield return Real(2f); yield return Shot("guest_home_" + how, 8); if (GameMenu.IsOpen || UiOpen) yield return CloseAll();
    }
    private IEnumerator GuestGoesHome(string wait) { yield return Meet("reload"); yield return Until(() => ReadPost(wait) != null || !NetSession.IsClient, 500f, "the host to load"); yield return Home("host_loaded"); Post("guest_home", "1"); }
    private IEnumerator GuestLeaves() { yield return Meet("leave"); yield return OpenMultiplayer(); yield return Shot("guest_leave_page"); yield return Pick("Leave the farm"); yield return Home("left"); Post("guest_left", "1"); }
    private IEnumerator GuestGone()
    {
        yield return Meet("leave"); yield return Until(() => ReadPost("guest_left") != null, 450f, "the guest to leave"); yield return Real(2f); Expect(Mpm.Players.Count == 1 && Friend == null, "the guest who left is still on the farm"); Expect(Mpm.AwayNames.Count == 0, "a place is kept for a guest who left on purpose"); yield return Shot("host_alone"); Note(compared + " comparisons, " + unequal + " unequal");
    }
}
#endif
