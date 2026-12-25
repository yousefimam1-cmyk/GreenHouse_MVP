#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios "build" (a small house with real keys: B, arrows, Enter, R) and "craft" (gather with E, make things on the R page).
/// The two systems are read by name, so these steps also compile against a game version that does not have them yet.</summary>
public partial class SladePlaytest
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static Type GameType(string n) { return typeof(UIManager).Assembly.GetType(n); }
    /// <summary>Peek("BuildMode.Instance.Part.id"): a field or property by path, null when anything is missing.</summary>
    private static object Peek(string path) { int d = path.IndexOf('.'); var t = GameType(path.Substring(0, d)); return t == null ? null : PeekFrom(null, t, path.Substring(d + 1)); }
    private static object PeekFrom(object o, Type t, string path)
    {
        foreach (var n in path.Split('.'))
        {
            if (t == null) return null;
            var f = t.GetField(n, Any); var p = f == null ? t.GetProperty(n, Any) : null;
            if (f == null && p == null) return null;
            try { o = f != null ? f.GetValue(o) : p.GetValue(o, null); } catch (Exception) { return null; }
            if (o == null) return null; t = o.GetType();
        }
        return o;
    }
    private static object Peek(object o, string path) { return o == null ? null : PeekFrom(o, o.GetType(), path); }
    private static object Call(string type, string method, params object[] a)
    {
        var t = GameType(type); if (t == null) return null;
        foreach (var m in t.GetMethods(Any))
        {
            var ps = m.GetParameters(); if (m.Name != method || ps.Length < a.Length) continue;
            var full = new object[ps.Length]; bool ok = true;
            for (int i = 0; i < ps.Length; i++) { if (i < a.Length) { full[i] = a[i]; if (a[i] != null && !ps[i].ParameterType.IsInstanceOfType(a[i])) ok = false; } else if (ps[i].ParameterType.IsByRef) full[i] = null; else if (ps[i].IsOptional) full[i] = ps[i].DefaultValue; else ok = false; }
            if (!ok) continue;
            object self = m.IsStatic ? null : Peek(type + ".Instance"); if (!m.IsStatic && self == null) return null;
            return m.Invoke(self, full);
        }
        return null;
    }

    // ------------------------------------------------------------------ build a house

    private static int Pieces { get { var c = Peek("Buildings.Instance.Site.Pieces") as ICollection; return c != null ? c.Count : -1; } }

    private IEnumerator PickPart(string id)
    {
        for (int i = 0; i < 80 && (string)Peek("BuildMode.Instance.Part.id") != id; i++) yield return Press(Key.RightArrow);
        Need((string)Peek("BuildMode.Instance.Part.id") == id, "the arrows do not reach the part " + id);
    }
    private int placed, refused;
    /// <summary>Aim at a point with the mouse, press Enter, count.</summary>
    private IEnumerator Put(string id, Vector3 at, bool turn = false)
    {
        yield return PickPart(id); if (turn) yield return Press(Key.R);
        if (Flat(Body.position, at) > 8f) { yield return Walk(at, 6.5f, 20f); }
        // a player looks at the preview before clicking: try a few heights until it stands where the part belongs
        bool there = false; foreach (float h in new[] { 0f, 0.6f, 1.2f, 1.8f, 2.4f, -0.3f })
        {
            Vector3 aim = at + Vector3.up * h; yield return Aim(() => aim, 1f, 60); yield return Frames(4);
            var g = Peek("BuildMode.Instance.Ghost.pos"); if (g is Vector3 && Flat((Vector3)g, at) < 0.9f && string.IsNullOrEmpty((string)Peek("BuildMode.Instance.Reason"))) { there = true; break; }
        }
        if (!there) Note(id + ": the preview does not go to " + V(at)); int n = Pieces;
        yield return Press(Key.Enter); yield return Game(0.3f);
        if (Pieces > n) placed++; else { refused++; Note(id + " not placed at " + V(at) + ": '" + Peek("BuildMode.Instance.Reason") + "'" + (Peek("BuildMode.Instance.Ghost") == null ? ", no preview" : "")); }
        if (turn) for (int i = 0; i < 3; i++) yield return Press(Key.R);
    }

    private IEnumerator BuildBody()
    {
        if (GameType("BuildMode") == null) { Fail("this game version has no free building"); yield break; }
        yield return CloseAll(); Fast(); placed = refused = 0;
        EconomyManager.Instance.AddMoney(60000);
        if (GameType("CraftStore") != null) foreach (var id in new[] { "palm_trunk", "palm_frond", "reed", "rope", "clay", "straw", "mud_brick", "stone", "gravel", "fired_brick", "lime", "wood_plank", "cloth", "wool", "iron", "glass", "copper" }) Call("CraftStore", "Add", id, 400);
        Note("robot help: 60,000 money and 400 of each material given");
        // a free flat place on the farm, seen from the player
        Vector3 c = Vector3.zero; bool found = false; Vector3 farm = FarmFields.Instance.GridCenter;
        for (float r = 14f; r < 75f && !found; r += 5f) for (int i = 0; i < 16 && !found; i++)
        {
            Vector3 p = farm + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * r; float y0, y1; if (!TerrainHeight(p, out y0)) continue; p.y = y0; bool ok = true;
            foreach (var o in new[] { new Vector3(5, 0, 5), new Vector3(-5, 0, 5), new Vector3(5, 0, -5), new Vector3(-5, 0, -5) }) if (!TerrainHeight(p + o, out y1) || Mathf.Abs(y1 - y0) > 0.5f) ok = false;
            foreach (var col in Physics.OverlapBox(p + Vector3.up * 2.2f, new Vector3(6f, 1.9f, 6f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide)) if (!Own(col.transform) && !(col is TerrainCollider)) ok = false;
            foreach (var f in FarmFields.Instance.Fields) if (f.Contains(p, 6f)) ok = false;
            var own = Call("Buildings", "IsOwnLand", p); if (own is bool && !(bool)own) ok = false;
            if (ok) { c = p; found = true; }
        }
        Need(found, "no free place of 12 x 12 m on the player's own land");
        Vector3 stand = c + new Vector3(0f, 0f, -7f); yield return Walk(stand, 1.5f, 60f); if (!walkOk) yield return Teleport(stand, 0.5f, "building site");
        yield return Press(Key.B); yield return Game(0.5f); Need(Peek("BuildMode.IsOpen") is bool && (bool)Peek("BuildMode.IsOpen"), "B does not open the build mode"); yield return Shot("build_open");
        // floor 2 x 2, walls on the outer edges, a door in front, windows, roofs
        Vector3 a = c; yield return Put("foundation", a); var first = FirstPiece(); Need(first != null, "the first foundation could not be placed");
        a = (Vector3)Peek(first, "pos"); float yaw = (float)Peek(first, "yaw"); Quaternion q = Quaternion.Euler(0f, yaw, 0f); yield return Shot("build_first_piece");
        Vector3 x = q * Vector3.right * 3f, z = q * Vector3.forward * 3f; if (Vector3.Dot(z, c - stand) < 0f) z = -z;
        yield return Put("foundation", a + x); yield return Put("foundation", a + z); yield return Put("foundation", a + x + z); yield return Shot("build_floor");
        Vector3 up = Vector3.up * 0.25f;
        // the far walls are placed standing on the floor: from outside the near walls are in the way of the crosshair
        yield return Walk(a + (x + z) * 0.5f, 1f, 15f);
        yield return Put("wall", a + z * 1.5f + up); yield return Put("wall_window", a + x + z * 1.5f + up); yield return Put("wall", a - x * 0.5f + z + up); yield return Put("wall_window", a - x * 0.5f + up); yield return Put("wall", a + x * 1.5f + z + up); yield return Put("wall", a + x * 1.5f + up);
        yield return Put("wall_window", a + x - z * 0.5f + up); yield return Walk(a - z * 1.6f, 1f, 20f); yield return Put("wall_door", a - z * 0.5f + up); yield return Shot("build_walls"); yield return Walk(a - z * 1.6f, 1f, 20f);
        Vector3 top = Vector3.up * 3.05f; yield return Put("roof_palm", a - z * 0.4f + top); yield return Put("roof_palm", a + x - z * 0.4f + top); yield return Put("roof_palm", a + z * 0.6f + top); yield return Put("roof_palm", a + x + z * 0.6f + top); yield return Shot("build_roof");
        int before = Pieces; yield return Press(Key.Backspace); yield return Game(0.3f); Expect(Pieces == before - 1, "Backspace does not undo the last part"); Hold(Key.LeftShift, true); yield return Press(Key.Backspace); Hold(Key.LeftShift, false); yield return Game(0.3f); Expect(Pieces == before, "Shift + Backspace does not bring it back");
        yield return Press(Key.B); yield return Game(0.3f); Expect(!(bool)Peek("BuildMode.IsOpen"), "B does not close the build mode");
        Vector3 mid = a + (x + z) * 0.5f + Vector3.up * 1.4f; yield return Tour("house_front", mid + (-z * 3f + x * 1.2f + Vector3.up * 1.2f), mid); yield return Tour("house_back", mid + (z * 3f - x * 2f + Vector3.up * 3f), mid);
        Vector3 door = a - z * 0.5f; yield return Walk(door - z * 0.6f, 0.8f, 20f); Vector3 dp = door + Vector3.up * 1.1f; yield return Aim(() => dp, 2f, 40); yield return Shot("house_door"); if (InteractionController.HasTarget) { yield return Press(Key.E); yield return Game(1f); }
        yield return Walk(a + (x + z) * 0.5f, 1.2f, 20f); Expect(walkOk, "the player cannot walk through the door into the house"); yield return LookLevel(); yield return Shot("house_inside", 8);
        Note("house: " + placed + " parts placed, " + refused + " refused"); Expect(placed >= 16, "only " + placed + " of 20 parts of a simple house could be placed"); CheckWorld(a, 14f, "house");
        int saved = Pieces; yield return SaveBody(); yield return LoadBody(); Expect(Pieces == saved, "after loading the house has " + Pieces + " parts instead of " + saved); yield return Tour("house_loaded", mid + (-z * 3f + x * 1.2f + Vector3.up * 1.2f), mid);
    }
    private static object FirstPiece() { var d = Peek("Buildings.Instance.Site.Pieces") as IDictionary; if (d != null) foreach (var v in d.Values) return v; return null; }

    /// <summary>The furnished sample houses of the build agent, outside by day and night and inside.</summary>
    private IEnumerator HousesBody()
    {
        if (GameType("Buildings") == null) Fail("this game version has no free building"); var c = WorldClock.Instance;
        foreach (var kt in new[] { new[] { 0, 1 }, new[] { 1, 3 } })
        {
            var args = new object[] { Body.position + Vector3.forward * 12f, kt[0], kt[1], null }; System.Reflection.MethodInfo m = null; foreach (var x in GameType("Buildings").GetMethods(Any)) if (x.Name == "ShowHouse" && x.GetParameters().Length == 4) m = x;
            Need(m != null, "Buildings.ShowHouse is missing"); m.Invoke(Peek("Buildings.Instance"), args); Vector3 at = args[3] is Vector3 ? (Vector3)args[3] : Body.position; string n = kt[0] == 0 ? "najd" : "delta";
            yield return Game(1f); c.ApplyRemote(c.Day, 0.25f, Weather.Sunny); yield return Game(3f); Vector3 e = at + Vector3.up * 1.5f;
            yield return Tour("sample_" + n + "_day", e + new Vector3(8f, 3f, 11f), e); yield return Tour("sample_" + n + "_inside", at + new Vector3(1.5f, 1.7f, 1.5f), at + new Vector3(-2f, 1f, -2f));
            c.ApplyRemote(c.Day, 0.75f, Weather.Sunny); yield return Game(3f); yield return Tour("sample_" + n + "_night", e + new Vector3(8f, 3f, 11f), e); CheckWorld(at, 14f, "house " + n);
        }
        c.ApplyRemote(c.Day, 0.25f, Weather.Sunny);
    }

    // ------------------------------------------------------------------ gather and craft

    private static int ShedCount { get { int n = 0; var all = Peek("CraftStore.All") as IEnumerable; if (all != null) foreach (var kv in all) n += Convert.ToInt32(Peek(kv, "Value") ?? 0); return n; } }
    private static string ShedText { get { var b = new System.Text.StringBuilder(); var all = Peek("CraftStore.All") as IEnumerable; if (all != null) foreach (var kv in all) b.Append(Peek(kv, "Key")).Append(' ').Append(Peek(kv, "Value")).Append(", "); return b.ToString(); } }

    private IEnumerator CraftBody()
    {
        if (GameType("GatherNodes") == null) { Fail("this game version has no gathering"); yield break; }
        yield return CloseAll(); Fast(); yield return Game(3f); Note("shed at the start: " + ShedText);
        var seen = new HashSet<string>(); int spots = 0;
        for (int round = 0; round < 7; round++)
        {
            var near = Call("GatherNodes", "Near", Body.position, 70f) as IEnumerable; object spot = null; float d = float.MaxValue;
            if (near != null) foreach (var s in near) { string id = Peek(s, "def.id") as string; float x = Flat((Vector3)Peek(s, "pos"), Body.position); if (seen.Contains(id) || x > d) continue; d = x; spot = s; }
            if (spot == null) { Note("nothing new to gather within 70 m"); break; }
            string kind = (string)Peek(spot, "def.id"); seen.Add(kind); Vector3 at = (Vector3)Peek(spot, "pos"); var go = Peek(spot, "go") as GameObject;
            yield return Walk(at, 1.9f, 60f); if (go != null) { var r = go.GetComponentInChildren<Renderer>(); if (r != null) at = r.bounds.center; }
            yield return Aim(() => at, 2f, 60); yield return Frames(4); yield return Shot("gather_" + kind);
            if (!InteractionController.HasTarget) { Expect(false, "no prompt at " + kind + ", " + Flat(Body.position, at).ToString("F1") + " m away"); continue; }
            string prompt = Snip(InteractionController.CurrentPrompt); int n0 = ShedCount; float t0 = Time.time; Hold(Key.E, true); yield return Game(1f); yield return Shot("gather_" + kind + "_swing", 2, false); while (Time.time - t0 < 9f && InteractionController.HasTarget) yield return null; Hold(Key.E, false); yield return Game(0.8f);
            Note(kind + " (" + prompt + "): +" + (ShedCount - n0) + " in " + (Time.time - t0).ToString("F0") + " s, " + d.ToString("F0") + " m away"); if (ShedCount > n0) spots++;
        }
        Expect(spots >= 2, "only " + spots + " kinds of things could be gathered"); Note("shed after gathering: " + ShedText);
        yield return Press(Key.R); yield return Real(0.6f); Need(Peek("CraftPage.IsOpen") is bool && (bool)Peek("CraftPage.IsOpen") || UiOpen, "R does not open the crafting page"); yield return Shot("craft_page");
        int jobs = Jobs, made = ShedCount; for (int i = 0; i < 12 && Jobs == jobs && ShedCount == made; i++) { yield return Tap(Key.Enter, 0.25f); if (Jobs == jobs && ShedCount == made) yield return Tap(Key.DownArrow, 0.1f); }
        yield return Shot("craft_started"); Expect(Jobs > jobs || ShedCount != made, "nothing could be crafted with what lies around the farm"); yield return CloseAll(); yield return Game(25f); Note("jobs " + jobs + " -> " + Jobs + ", shed: " + ShedText);
        var yard = Peek("Crafting.Instance.YardPosition"); if (yard is Vector3) { Vector3 y = (Vector3)yard; yield return Tour("craft_yard", y + new Vector3(7f, 4f, -7f), y + Vector3.up); yield return Walk(y, 4f, 80f); yield return LookLevel(); yield return Shot("craft_yard_on_foot"); CheckWorld(y, 14f, "yard"); }
    }
    private static int Jobs { get { var j = Peek("Crafting.Instance.Jobs") as ICollection; return j != null ? j.Count : 0; } }
}
#endif
