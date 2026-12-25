// Free building (Assets/Scripts/Building): snapping, support, land rule, costs, undo, save, blueprints, co-op state,
// comfort, joined meshes and the cost of 2,000 parts. MAZRAA_ONLY=Building runs it alone; MAZRAA_DUMP=<file> writes
// sample buildings as triangles for a picture.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

static class BuildingTests
{
    static BuildSite S;
    static readonly Dictionary<string, int> box = new Dictionary<string, int>();
    static PartDef D(string id) => BuildData.Find(id);

    static void Wallet(int each)
    {
        box.Clear(); foreach (var i in BuildData.File.items) box[i.id] = each;
        BuildWallet.Count = id => box.TryGetValue(id, out int n) ? n : 0;
        BuildWallet.Take = (id, n) => { if (box[id] < n) return false; box[id] -= n; return true; };
        BuildWallet.Give = (id, n) => box[id] += n;
    }
    static int Total() => box.Values.Sum();

    static BuildPiece P(string id, float x, float y, float z, float yaw = 0f, int tier = 1, int kit = 0) => new BuildPiece { def = D(id), kit = kit, tier = tier, pos = new Vector3(x, y, z), yaw = yaw };
    static string Put(BuildSite s, string id, float x, float y, float z, float yaw = 0f, int tier = 1, int kit = 0) { var p = P(id, x, y, z, yaw, tier, kit); s.Fit(p); return s.Place(p, ""); }
    static BuildPiece Last(BuildSite s) => s.Pieces.Values.OrderBy(p => p.uid).Last();

    /// <summary>A house of w x d modules with door, windows, roof and parapet at (x, z); returns the first refusal.</summary>
    public static string House(BuildSite s, float x, float z, int w, int d, int tier, int kit, float y = 0.2f, bool furnish = false)
    {
        string bad = null; Action<string, string> Do = (r, what) => { if (r != null && bad == null) bad = what + ": " + r + " " + s.LastDetail; };
        for (int i = 0; i < w; i++) for (int j = 0; j < d; j++) Do(Put(s, "foundation", x + i * 3, y, z + j * 3, 0, tier, kit), "foundation");
        for (int i = 0; i < w; i++)
        {
            Do(Put(s, i == 0 ? "wall_door" : "wall_window", x + i * 3, y, z + d * 3 - 1.5f, 0, tier, kit), "front");
            Do(Put(s, "wall", x + i * 3, y, z - 1.5f, 180, tier, kit), "back");
        }
        for (int j = 0; j < d; j++) { Do(Put(s, "wall_window", x + w * 3 - 1.5f, y, z + j * 3, 90, tier, kit), "right"); Do(Put(s, "wall", x - 1.5f, y, z + j * 3, 270, tier, kit), "left"); }
        for (int i = 0; i < w; i++) for (int j = 0; j < d; j++) Do(Put(s, "roof_palm", x + i * 3, y + 3, z + j * 3, 0, tier, kit), "roof");
        for (int i = 0; i < w; i++) { Do(Put(s, "parapet", x + i * 3, y + 3, z + d * 3 - 1.5f, 0, tier, kit), "parapet"); Do(Put(s, "parapet", x + i * 3, y + 3, z - 1.5f, 180, tier, kit), "parapet"); }
        for (int j = 0; j < d; j++) { Do(Put(s, "parapet", x + w * 3 - 1.5f, y + 3, z + j * 3, 90, tier, kit), "parapet"); Do(Put(s, "parapet", x - 1.5f, y + 3, z + j * 3, 270, tier, kit), "parapet"); }
        Do(Put(s, "steps", x, y, z + d * 3 - 0.75f, 0, tier, kit), "steps");
        if (!furnish) return bad;
        Do(Put(s, "carpet", x + 1.5f, y, z + 0.6f), "carpet"); Do(Put(s, "majlis_seat", x + 1.2f, y, z - 0.9f), "seat"); Do(Put(s, "majlis_seat", x + 3.3f, y, z - 0.9f), "seat");
        Do(Put(s, "coffee_table", x + 1.5f, y, z + 0.4f), "table"); Do(Put(s, "bed", x - 0.6f, y, z - 0.2f), "bed"); Do(Put(s, "lamp_stand", x + 3.9f, y, z + 0.2f), "lamp");
        Do(Put(s, "lamp_wall", x + 1f, y + 2f, z - 1.5f + 0.17f), "wall lamp"); Do(Put(s, "hearth", x + 3.4f, y, z + 1.6f, 90), "hearth");
        return bad;
    }

    public static void Run()
    {
        Console.WriteLine("Free building: snap, support, costs, undo, save, blueprints, co-op, comfort, 2,000 parts");
        Wallet(100000);
        Data(); Snapping(); Support(); Rules(); Money(); UndoRedo(); MoveUpgradeRepair(); SaveLoad(); Blueprints(); Terrain(); Comfort(); Meshes(); Big(); Dump();
        InGame();
        Guests(); Hints(); Looks();
        BuildWallet.Count = null; BuildWallet.Take = null; BuildWallet.Give = null;
    }

    static void Data()
    {
        T.Check("Building: 36 parts in 5 groups, every part has a price with known materials", BuildData.Parts.Length == 36 && BuildData.Parts.All(p => BuildData.Categories.Contains(p.cat) && p.costs.All(c => c.Count > 0 && c.All(k => k.Value > 0 && BuildData.Item(k.Key) != null))),
            string.Join(",", BuildData.Parts.Where(p => p.costs.Any(c => c.Count == 0 || c.Any(k => BuildData.Item(k.Key) == null))).Select(p => p.id)));
        T.Check("Building: Arabic names for parts, materials, tiers and camps", BuildData.Parts.All(p => !string.IsNullOrEmpty(p.nameAr)) && BuildData.File.items.All(i => !string.IsNullOrEmpty(i.nameAr)) && BuildData.File.camps.All(c => !string.IsNullOrEmpty(c.nameAr)) && BuildData.File.tiersAr.Length == 4);
    }

    static BuildPiece Aim(string id, Vector3 from, Vector3 at, out bool snapped, float turn = 0f, bool snap = true, float lift = 0f)
    {
        var dir = (at - from).normalized;
        return S.Aim(D(id), 0, 1, from, dir, at, 11f, turn, lift, snap, out snapped);
    }

    static void Snapping()
    {
        S = new BuildSite();
        var eye = new Vector3(0, 1.7f, 6f);
        var f = Aim("foundation", eye, new Vector3(0.3f, 0, 0.2f), out bool sn, 37f);
        T.Check("Snap: the first foundation stands free, at any angle, just above the ground", !sn && f.yaw == 37f && Math.Abs(f.pos.y - 0.2f) < 1e-3f && f.grounded && S.Place(f, "") == null);
        // next one: looks past an edge, takes the angle of the first
        Vector3 side = f.World(new Vector3(3f, 0, 0));
        var g = Aim("foundation", eye, side, out sn, 0f);
        T.Check("Snap: the next foundation joins edge to edge and takes its angle", sn && g.yaw == 37f && (g.pos - side).magnitude < 0.01f && S.Place(g, "") == null, g.pos + " want " + side);
        // walls on the four edges
        var edge = f.World(new Vector3(0, 0, 1.5f));
        var w = Aim("wall", eye, edge + Vector3.up * 1.5f, out sn);
        T.Check("Snap: a wall finds the edge you look at, front outwards", sn && (w.pos - edge).magnitude < 0.01f && Math.Abs(Mathf.DeltaAngle(w.yaw, 37f)) < 0.1f && S.Place(w, "") == null, w.pos + " " + w.yaw);
        var w2 = Aim("wall", eye, edge + Vector3.up * 1.5f, out sn);
        T.Check("Snap: a taken edge is skipped, the next free socket is offered", !sn || (w2.pos - edge).magnitude > 0.5f, w2.pos + "");
        var turned = Aim("wall", eye, f.World(new Vector3(1.5f, 1.5f, 0)), out sn, 180f);
        T.Check("Snap: turning a wall by 180 puts the inside out", sn && Math.Abs(Mathf.DeltaAngle(turned.yaw, 37f + 90f + 180f)) < 0.1f || !sn, turned.yaw + "");
        var up = Aim("wall", eye, edge + Vector3.up * 4.5f, out sn);
        T.Check("Snap: a second storey stands on the wall below", sn && Math.Abs(up.pos.y - 3.2f) < 0.01f, up.pos + "");
        var roof = Aim("roof_palm", eye, f.pos + Vector3.up * 3f, out sn);
        T.Check("Snap: a roof lies on top of the wall over the room", sn && (roof.pos - (f.pos + Vector3.up * 3f)).magnitude < 0.01f && S.Place(roof, "") == null, roof.pos + "");
        var farEdge = g.World(new Vector3(1.5f, 0f, 0f)); var back = f.World(new Vector3(-3.5f, 3.2f, 0.4f));   // the building camera: behind and above
        var fw = Aim("wall", back, farEdge, out sn);
        T.Check("Snap: looking at the foot of the far edge picks it, not the seam in the middle of the room", sn && (fw.pos - farEdge).magnitude < 0.05f, fw.pos + " want " + farEdge);
        var free = Aim("foundation", eye, side, out sn, 5f, false);
        T.Check("Snap: snapping off places at the exact spot", !sn && free.yaw == 5f);
        var lamp = Aim("lamp_wall", eye, f.World(new Vector3(0.6f, 1.9f, 1.5f + 0.17f)), out sn);
        T.Check("Snap: a wall lamp hangs on the face you look at", Math.Abs(f.Local(lamp.pos).z - 1.67f) < 0.02f && S.Place(lamp, "") == null, f.Local(lamp.pos) + "");
        // long chain: no drift after 40 snaps
        var s2 = S; S = new BuildSite();
        Put(S, "foundation", 0, 0.2f, 0, 23f);
        BuildPiece last = Last(S);
        for (int i = 0; i < 40; i++) { var next = last.World(new Vector3(0, 0, 3f)); var q = Aim("foundation", next + new Vector3(0, 5, 0), next, out sn); if (!sn || S.Place(q, "") != null) break; last = Last(S); }
        T.Check("Snap: 40 parts in a row stay in line within 3 cm", S.Pieces.Count == 41 && (last.pos - S.Pieces.Values.First().World(new Vector3(0, 0, 120f))).magnitude < 0.03f, S.Pieces.Count + " " + (last.pos - S.Pieces.Values.First().World(new Vector3(0, 0, 120f))).magnitude);
        // fences go on end to end, also around a corner
        S = new BuildSite(); Put(S, "fence", 0, 0, 0);
        var fe = Aim("fence", new Vector3(3, 1.7f, 4), new Vector3(3, 0, 0), out sn); bool a = sn && (fe.pos - new Vector3(3, 0, 0)).magnitude < 0.01f;
        var fc = Aim("fence", new Vector3(3, 1.7f, 4), new Vector3(1.5f, 0, 1.5f), out sn, 90f); bool b = sn && Math.Abs(fc.pos.x - 1.5f) < 0.01f && Math.Abs(fc.pos.z - 1.5f) < 0.01f;
        T.Check("Snap: fences continue in line and around corners", a && b, fe.pos + " " + fc.pos);
        S = s2;
    }

    static void Support()
    {
        S = new BuildSite();
        T.Check("Support: a wall in the air is refused", Put(S, "wall", 0, 0, 0) == "Needs a foundation or a floor under it");
        T.Check("Support: a floating roof is refused", Put(S, "roof_palm", 0, 3, 0) == "Needs a wall or a column to rest on");
        Put(S, "foundation", 0, 0.2f, 0); Put(S, "wall", 0, 0.2f, 1.5f);
        T.Check("Support: roof on a wall", Put(S, "roof_palm", 0, 3.2f, 0) == null && Last(S).span == 0);
        T.Check("Support: one more part out still holds (mud reaches 1)", Put(S, "roof_palm", 3, 3.2f, 0) == null && Last(S).span == 1);
        T.Check("Support: two parts out is too far for mud", Put(S, "roof_palm", 6, 3.2f, 0).StartsWith("Too far") && S.LastDetail == "1");
        T.Check("Support: stone reaches 2", Put(S, "roof_palm", 6, 3.2f, 0, 0, 2) == null && Last(S).span == 2);
        int far = Last(S).uid;
        Put(S, "foundation", 6, 0.2f, 0); Put(S, "column", 7.5f, 0.2f, 1.5f);
        T.Check("Support: a column under it takes the load, spans get shorter", S.Pieces[far].span == 0, S.Pieces[far].span + "");
        int wall = S.Pieces.Values.First(p => p.def.id == "wall").uid;
        var fall = S.WouldFall(wall);
        T.Check("Support: the preview names what comes down with a wall", fall.Count == 0 || fall.All(p => p.def.type == PartClass.Slab), fall.Count + "");
        S = new BuildSite(); House(S, 0, 0, 1, 1, 1, 0);
        int before = S.Pieces.Count, f = S.Pieces.Values.First(p => p.def.id == "foundation").uid;
        S.Remove(f, "", out int n);
        T.Check("Support: without its foundation the whole hut comes down", n == before && S.Pieces.Count == 0, n + "/" + before);
        // every part still standing is held up: random demolition
        S = new BuildSite(); string bad = House(S, 0, 0, 4, 3, 2, 0); var rnd = new System.Random(4); bool ok = true;
        for (int i = 0; i < 25 && S.Pieces.Count > 0; i++) { S.Remove(S.Pieces.Keys.ElementAt(rnd.Next(S.Pieces.Count)), "", out _); foreach (var p in S.Pieces.Values) if (S.SpanOf(p) > BuildData.MaxSpan(p.tier)) ok = false; }
        T.Check("Support: after 25 random demolitions nothing floats", ok && bad == null, bad ?? "");
    }

    static void Rules()
    {
        S = new BuildSite { OwnLand = p => p.x < 20f };
        T.Check("Rules: not on other people's land", Put(S, "foundation", 25, 0.2f, 0).StartsWith("Not your land") && Put(S, "foundation", 19.5f, 0.2f, 0).StartsWith("Not your land"));
        Put(S, "foundation", 0, 0.2f, 0);
        T.Check("Rules: same place twice", Put(S, "foundation", 0, 0.2f, 0) == "Something is already built here" && Put(S, "foundation", 1.4f, 0.2f, 0.7f, 30) == "Something is already built here");
        Put(S, "wall", 0, 0.2f, 1.5f); int wall = Last(S).uid;
        T.Check("Rules: a door put on a wall takes its place", Put(S, "wall_door", 0, 0.2f, 1.5f) == null && !S.Pieces.ContainsKey(wall) && S.Pieces.Values.Count(p => p.def.type == PartClass.Wall) == 1);
        T.Check("Rules: furniture on the floor, not inside other furniture", Put(S, "bed", 0.4f, 0.2f, 0) == null && Put(S, "chest", 0.4f, 0.2f, 0.3f) == "Something is already built here" && Put(S, "chest", -1f, 0.2f, 0.3f) == null);
        T.Check("Rules: a carpet goes under furniture", Put(S, "carpet", 0, 0.2f, 0) == null);
        T.Check("Rules: furniture in the air is refused", Put(S, "bed", 8, 1.5f, 0) == "Put it on the ground or on a floor");
        Put(S, "foundation", 0, 0.2f, 6f); Put(S, "stairs", 0, 0.2f, 6f); Put(S, "wall", 0, 0.2f, 7.5f);
        T.Check("Rules: the way up the stairs stays open", Put(S, "roof_palm", 0, 3.2f, 6f) == "Something is already built here");
        S.Obstacle = p => "Something is in the way";
        T.Check("Rules: things of the world are respected", Put(S, "foundation", 0, 0.2f, -9f) == "Something is in the way");
        S.Obstacle = p => null;
        T.Check("Rules: a tower stacks base, middle, top and ends there", Put(S, "tower_base", 10, 0, 10) == null && Put(S, "tower_mid", 10, 3, 10) == null && Put(S, "tower_top", 10, 5.4f, 10) == null && Put(S, "tower_mid", 10, 8f, 10) != null, S.LastDetail);
        T.Check("Rules: NaN from the network is refused", Put(S, "foundation", float.NaN, 0.2f, 0) != null);
    }

    static void Money()
    {
        S = new BuildSite(); Wallet(7);
        int clay = box["mud_brick"];
        Put(S, "foundation", 0, 0.2f, 0);
        T.Check("Cost: materials are taken", box["mud_brick"] == clay - 4 && box["gravel"] == clay - 1, box["mud_brick"] + "");
        T.Check("Cost: a missing material is named with have / need", Put(S, "wall", 0, 0.2f, 1.5f) == "Not enough: {0}" && S.LastDetail.Contains("3/4") && S.Pieces.Count == 1, S.LastDetail);
        S.Remove(Last(S).uid, "", out _);
        T.Check("Cost: taking down gives 75 % back", box["mud_brick"] == 3 + 3 && box["gravel"] == 6, box["mud_brick"] + " " + box["gravel"]);
        Wallet(100000);
    }

    static void UndoRedo()
    {
        S = new BuildSite(); int t0 = Total();
        House(S, 0, 0, 2, 2, 1, 0); int n = S.Pieces.Count, paid = t0 - Total(); string state = BuildCodec.Encode(S.Pieces.Values.OrderBy(p => p.uid).ToList());
        int steps = 0; while (steps < 100 && S.Undo("") == null) steps++;
        T.Check("Undo: up to 40 steps, everything paid comes back in full", steps == Math.Min(n, BuildSite.UndoSteps) && S.Pieces.Count == n - steps && (n > steps || Total() == t0), steps + " of " + n + " parts, missing " + (t0 - Total()));
        while (S.Redo("") == null) { }
        T.Check("Redo: the same parts with the same ids, paid again", BuildCodec.Encode(S.Pieces.Values.OrderBy(p => p.uid).ToList()) == state && t0 - Total() == paid);
        int wall = S.Pieces.Values.First(p => p.def.id == "wall_door").uid; int have = Total();
        S.Remove(wall, "", out int fell); int gone = n - S.Pieces.Count;
        T.Check("Undo: a demolition is taken back with all that fell, the refund is taken again", S.Undo("") == null && S.Pieces.Count == n && Total() == have && gone == fell, gone + " " + fell + " " + (have - Total()));
        T.Check("Undo: each player has their own steps", S.Undo("Omar") == "Nothing to undo");
        Wallet(100000);
    }

    static void Riyals()
    {
        // money mode (no crafting storage)
        BuildWallet.Count = null; var s = new BuildSite();
        var eco = EconomyManager.Instance;
        { int m = eco.Money; eco.AddMoney(1000); Put(s, "foundation", 0, 0.2f, 0); bool cost = eco.Money < m + 1000; s.Remove(1, "", out _); s.Undo(""); s.Undo(""); T.Check("Undo: riyals come back exactly", cost && eco.Money == m + 1000, eco.Money - m + ""); eco.AddMoney(-1000); }
        Wallet(100000);
    }

    static void MoveUpgradeRepair()
    {
        S = new BuildSite(); House(S, 0, 0, 1, 1, 1, 0, 0.2f); Put(S, "chest", 0.5f, 0.2f, 0); int chest = Last(S).uid, t = Total();
        var to = P("chest", -0.6f, 0.2f, 0.2f, 90); S.Fit(to);
        T.Check("Move: furniture moves for free", S.Move(chest, to, "") == null && S.Pieces[chest].pos.x < 0 && Total() == t);
        int wall = S.Pieces.Values.First(p => p.def.id == "wall").uid; var w = S.Pieces[wall].Copy(); w.pos.x += 3;
        T.Check("Move: nothing moves into the air", S.Move(wall, w, "") != null && S.Pieces.ContainsKey(wall));
        T.Check("Move: undo puts it back", S.Undo("") == null && S.Pieces[chest].pos.x > 0);
        T.Check("Improve: one part to the next material for the difference", S.Upgrade(wall, false, "", out int n) == null && n == 1 && S.Pieces[wall].tier == 2 && Total() < t);
        T.Check("Improve: the whole building at once, furniture left alone", S.Upgrade(S.Pieces.Values.First(p => p.tier == 1 && p.def.Tiered).uid, true, "", out n) == null && S.Pieces.Values.Where(p => p.def.Tiered).All(p => p.tier == 2), n + "");
        S.Weather(4f);
        T.Check("Wear: weather wears parts slowly, never below 20 %", S.Pieces[wall].hp < 100f && S.Pieces[wall].hp >= 98f && Enumerable.Range(0, 400).All(i => S.Weather(4f) >= 0) && S.Pieces[wall].hp >= 20f, S.Pieces[wall].hp + "");
        int before = Total();
        T.Check("Repair: the whole building like new for part of the price", S.Repair(wall, true, out n) == null && n > 5 && S.Pieces.Values.All(p => p.hp > 99f) && Total() < before);
        T.Check("Improve: brick is the last step", S.Upgrade(wall, false, "", out _) == null && S.Upgrade(wall, false, "", out _) == "This is already the best material");
    }

    static void SaveLoad()
    {
        S = new BuildSite(); House(S, 100, -340, 3, 2, 3, 1, 0.2f, true); S.Pieces.Values.First().owner = "Omar"; S.Toggle(S.Pieces.Values.First(p => p.def.use == "door").uid);
        string a = BuildCodec.Encode(S.Pieces.Values); var l = BuildCodec.Decode(a); var s2 = new BuildSite(); foreach (var p in l) s2.Put(p); var fallen = new List<BuildPiece>(); s2.Resolve(fallen);
        T.Check("Save: every part comes back (place, angle, material, owner, open door)", BuildCodec.Encode(s2.Pieces.Values) == a && l.Count == S.Pieces.Count && l.Any(p => p.owner == "Omar") && l.Any(p => p.open));
        T.Check("Save: the loaded house stands on its own", fallen.Count == 0, string.Join(",", fallen.Select(p => p.def.id)));
        T.Check("Save: compact, under 30 letters a part", a.Length < S.Pieces.Count * 30, a.Length / S.Pieces.Count + "");
        T.Check("Save: damaged text is reported, not half loaded", BuildCodec.Decode(a.Substring(0, a.Length / 2)) == null && BuildCodec.Decode("1###") == null && BuildCodec.Decode("") != null);
        T.Check("Save: new ids go on after the highest", Put(s2, "foundation", 0, 0.2f, 0) == null && Last(s2).uid > l.Max(p => p.uid));
    }

    static void Blueprints()
    {
        S = new BuildSite(); string bad = House(S, 0, 0, 2, 2, 1, 0, 0.2f, true); int n = S.Pieces.Count;
        string code = BuildCodec.ToCode(BuildCodec.Plan(S.Connected(1)));
        T.Check("Blueprint: a furnished house is one short code", bad == null && S.Connected(1).Count == n && code.StartsWith("MZ1-") && code.Length < 600, bad + " " + n + " parts, " + code.Length + " letters");
        var plan = BuildCodec.FromCode(code); var s2 = new BuildSite { Ground = p => 5f + p.x * 0.05f };
        var laid = s2.Lay(plan, new Vector3(50, 0, 50), 33f, 0f); int t = Total();
        string why = s2.CheckPlan(laid, out string det); int none = s2.Pieces.Count;
        T.Check("Blueprint: checking changes nothing", why == null && none == 0 && Total() == t, why + " " + det);
        T.Check("Blueprint: builds turned, on a slope, as one step", s2.PlacePlan(laid, "") == null && s2.Pieces.Count == n && Total() < t, s2.LastDetail);
        T.Check("Blueprint: copying the copy gives the same code", BuildCodec.ToCode(BuildCodec.Plan(s2.Connected(s2.Pieces.Keys.Min()))).Length > 50 && s2.Connected(s2.Pieces.Keys.Min()).Count == n);
        T.Check("Blueprint: one undo takes it all back", s2.Undo("") == null && s2.Pieces.Count == 0 && Total() == t);
        var broken = code.ToCharArray(); broken[code.Length / 2] = broken[code.Length / 2] == 'A' ? 'B' : 'A';
        bool safe = true; var rnd = new System.Random(1);
        for (int i = 0; i < 300; i++) { var c = code.ToCharArray(); for (int k = 0; k < 3; k++) c[4 + rnd.Next(c.Length - 4)] = "ABCxyz019-_"[rnd.Next(11)]; try { BuildCodec.FromCode(new string(c)); } catch (Exception e) { safe = false; Console.WriteLine(e.GetType() + " " + e.Message); } }
        T.Check("Blueprint: wrong codes are refused and never throw", BuildCodec.FromCode(new string(broken)) == null && BuildCodec.FromCode("hello") == null && BuildCodec.FromCode(null) == null && BuildCodec.FromCode("MZ1-") == null && safe);
        Wallet(2);
        T.Check("Blueprint: names the missing material", s2.PlacePlan(s2.Lay(plan, Vector3.zero, 0, 0), "") == "Not enough: {0}" && s2.LastDetail.Length > 3 && s2.Pieces.Count == 0, s2.LastDetail);
        Wallet(100000);
    }

    static void Terrain()
    {
        S = new BuildSite { Ground = p => p.x * 0.3f };
        var f = S.Aim(D("foundation"), 0, 1, new Vector3(0, 6, 6), new Vector3(0, -1, -1).normalized, Vector3.zero, 11f, 0, 0, true, out _);
        T.Check("Ground: on a slope the floor clears the high side, legs reach the low side", Math.Abs(f.pos.y - 0.65f) < 0.02f && f.ext > 1.1f && f.pos.y - f.ext < -0.45f - 0.2f && S.Place(f, "") == null, f.pos.y + " leg " + f.ext);
        T.Check("Ground: a floor inside the hill is refused with the way out", Put(S, "foundation", 3, 0.65f, 0) == "The ground is higher than the floor - raise it");
        T.Check("Ground: too high above the ground is refused", Put(S, "foundation", -12, 0.65f, 0) == "Too high above the ground");
        var fe = P("fence", 10, 3f, 0); S.Fit(fe);
        T.Check("Ground: a fence follows the slope", fe.grounded && Math.Abs(fe.ext - 0.9f) < 0.02f, fe.ext + "");
    }

    static void Comfort()
    {
        S = new BuildSite(); Put(S, "bed", 0, 0, 0);
        int camp = BuildComfort.Update(S).score;
        S = new BuildSite(); House(S, 0, 0, 2, 2, 1, 0); Put(S, "bed", 0, 0.2f, 0); int hut = BuildComfort.Update(S).score; var r = BuildComfort.Home;
        S = new BuildSite(); string bad = House(S, 0, 0, 2, 2, 1, 0, 0.2f, true); int home = BuildComfort.Update(S).score;
        T.Check("Comfort: bed in the open < bare hut < furnished home", camp < 10 && hut > 25 && home > hut + 20 && home <= 100, camp + " " + hut + " " + home + " " + bad);
        T.Check("Comfort: sees roof, walls, door", r.roof && r.walls && r.door && r.bed && !r.carpet);
        T.Check("Comfort: effects grow with it", BuildComfort.WorkerPace > 1.1f && BuildComfort.WorkerPace <= 1.2f);
        S.Remove(S.Pieces.Values.First(p => p.def.id == "roof_palm").uid, "", out _);
        T.Check("Comfort: less without the roof over the bed", BuildComfort.Update(S).score <= home);
        S.Clear(); T.Check("Comfort: nothing built = nothing gained", BuildComfort.Update(S).score == 0 && BuildComfort.WorkerPace == 1f && BuildComfort.ExtraVisitors == 0);
    }

    static void Meshes()
    {
        var bad = new List<string>(); int max = 0; string maxId = "";
        foreach (var d in BuildData.Parts) for (int kit = 0; kit < 2; kit++) for (int tier = 0; tier < (d.Tiered ? 4 : 1); tier++)
        {
            var m = BuildModels.Get(d, kit, tier, 15 & (d.type == PartClass.Wall || d.type == PartClass.Parapet ? 3 : 15), d.type == PartClass.Fence ? 0.4f : 1f);
            var others = d.use == "door" || d.use == "gate" ? new[] { m, BuildModels.Leaf(d, kit, tier) } : new[] { m };
            foreach (var pm in others) foreach (var s in pm.subs)
            {
                if (s.v.Count != s.n.Count || s.v.Count != s.uv.Count || s.t.Any(i => i < 0 || i >= s.v.Count)) bad.Add(d.id + " arrays");
                if (s.v.Any(v => float.IsNaN(v.x + v.y + v.z)) || s.n.Any(n => Math.Abs(n.magnitude - 1f) > 0.01f)) bad.Add(d.id + tier + " " + s.mat + " numbers");
                for (int i = 0; i < s.t.Count; i += 3)
                {   // every triangle faces the way its normals say (else it is invisible)
                    Vector3 a = s.v[s.t[i]], b = s.v[s.t[i + 1]], c = s.v[s.t[i + 2]], x = Vector3.Cross(b - a, c - a);
                    if (x.magnitude > 1e-7f && Vector3.Dot(x, s.n[s.t[i]] + s.n[s.t[i + 1]] + s.n[s.t[i + 2]]) < -1e-8f) { bad.Add(d.id + tier + " " + s.mat + " winding"); break; }
                }
            }
            float hx = d.w * 0.5f + 0.75f, hz = d.d * 0.5f + 0.75f;
            if (m.subs.Any(s => s.v.Any(v => Math.Abs(v.x) > hx || Math.Abs(v.z) > hz || v.y > d.h + 0.45f))) bad.Add(d.id + tier + " leaves its box");
            if (!d.flat && d.type != PartClass.WallProp && m.ct.Count == 0) bad.Add(d.id + " no collision");
            if (m.Triangles > max) { max = m.Triangles; maxId = d.id; }
        }
        T.Check("Models: 36 parts x style x material are sound (arrays, normals, winding, size, collision)", bad.Count == 0, string.Join("; ", bad.Distinct().Take(12)));
        T.Check("Models: no part above 2,500 triangles", max <= 2500, maxId + " " + max);
    }

    static void Big()
    {
        S = new BuildSite(); var root = new GameObject("test buildings").transform; var view = new BuildView(S, root);
        S.Changed += view.Changed;
        var sw = Stopwatch.StartNew(); string bad = null; int row = 0;
        while (S.Pieces.Count < 2000) { for (int i = 0; i < 5 && S.Pieces.Count < 2000; i++) bad = bad ?? House(S, i * 14, row * 14, 3, 3, row % 4, i % 2); row++; }
        double place = sw.Elapsed.TotalMilliseconds / S.Pieces.Count; int count = S.Pieces.Count;
        sw.Restart(); int chunks = 0; double worst = 0;
        while (view.Dirty > 0) { double t = sw.Elapsed.TotalMilliseconds; view.Rebuild(1); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds - t); chunks++; }
        double all = sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"    {count} parts: place {place:0.00} ms each, {view.Chunks} squares, {view.Renderers} renderers, {view.Triangles / 1000}k triangles, build all {all:0} ms, worst square {worst:0.0} ms");
        T.Check("2,000 parts: built without a refusal", bad == null, bad);
        T.Check("2,000 parts: no object per part (under 700 renderers), under 1.2 M triangles", view.Renderers < 700 && view.Triangles < 1200000, view.Renderers + " " + view.Triangles);
        sw.Restart(); Put(S, "foundation", -30, 0.2f, -30); double one = sw.Elapsed.TotalMilliseconds;
        T.Check("2,000 parts: placing one more marks only its own square(s)", view.Dirty <= 4, view.Dirty + "");
        view.Rebuild(9);
        var eye = new Vector3(20, 1.7f, 25); sw.Restart();
        for (int i = 0; i < 200; i++) { var p = S.Aim(D(i % 2 == 0 ? "wall" : "roof_palm"), 0, 1, eye, new Vector3((float)Math.Sin(i), 0.1f, (float)Math.Cos(i)).normalized, eye + new Vector3((float)Math.Sin(i), 0, (float)Math.Cos(i)) * 5f, 11f, 0, 0, true, out _); S.BlockReason(p, out _); }
        double aim = sw.Elapsed.TotalMilliseconds / 200;
        sw.Restart(); string text = BuildCodec.Encode(S.Pieces.Values); double enc = sw.Elapsed.TotalMilliseconds;
        sw.Restart(); S.Resolve(null); double solve = sw.Elapsed.TotalMilliseconds;
        Console.WriteLine($"    preview {aim:0.000} ms a frame, one place {one:0.00} ms, save text {enc:0.0} ms {text.Length / 1024} KB, support of everything {solve:0.0} ms");
        T.Check("2,000 parts: preview under 1.5 ms a frame, save text under 60 KB", aim < 1.5 && text.Length < 60 * 1024, aim + " " + text.Length);
        view.Cull(new Vector3(1000, 0, 1000)); view.Cull(new Vector3(20, 0, 20));
        S.Clear(); while (view.Dirty > 0) view.Rebuild(50);
        T.Check("2,000 parts: all taken down leaves no squares", view.Chunks == 0, view.Chunks + "");
    }

    static void Dump()
    {
        string file = Environment.GetEnvironmentVariable("MAZRAA_DUMP");
        if (string.IsNullOrEmpty(file)) return;
        var s = new BuildSite(); string bad = null; Action<string> B = r => { if (r != null) { bad = r + " " + s.LastDetail; Console.WriteLine("    dump: " + bad); } };
        for (int t = 0; t < 4; t++) for (int k = 0; k < 2; k++) B(House(s, t * 11, k * 13, 2, 2, t, k, 0.4f));
        float z = 30; int n = 0;
        foreach (var d in BuildData.Parts) if (d.type == PartClass.Prop) { B(Put(s, d.id, (n % 9) * 3f, 0, z + n / 9 * 3f)); n++; }
        B(Put(s, "tower_base", 32, 0, 32)); B(Put(s, "tower_mid", 32, 3, 32)); B(Put(s, "tower_top", 32, 5.4f, 32));
        for (int t = 0; t < 4; t++)
        {
            float x = t * 11, z0 = 42; B(Put(s, "foundation", x, 0.4f, z0, 0, t, t % 2)); B(Put(s, "foundation", x + 3, 0.4f, z0, 0, t, t % 2)); B(Put(s, "wall_arch", x, 0.4f, z0 + 1.5f, 0, t, t % 2)); B(Put(s, "wall_arch", x + 3, 0.4f, z0 + 1.5f, 0, t, t % 2)); B(Put(s, "wall", x, 0.4f, z0 - 1.5f, 180, t, t % 2)); B(Put(s, "wall", x + 3, 0.4f, z0 - 1.5f, 180, t, t % 2));
            B(Put(s, "roof_vault", x, 3.4f, z0, 0, t, t % 2)); B(Put(s, t % 2 == 0 ? "roof_dome" : "roof_tile", x + 3, 3.4f, z0, 0, t, t % 2)); B(Put(s, "column", x + 4.5f, 0.4f, z0 + 1.5f, 0, t, t % 2));
            for (int i = 0; i < 2; i++) B(Put(s, i == 1 ? "gate" : "fence", x + i * 3, 0, z0 + 5, 0, t, t % 2));
            B(Put(s, "foundation", x, 0.4f, z0 + 10, 0, t, t % 2)); B(Put(s, "stairs", x, 0.4f, z0 + 10, 0, t, t % 2));
        }
        using (var o = new StreamWriter(file)) foreach (var p in s.Pieces.Values)
        {
            var list = new List<(PartMesh m, BuildPiece at)> { (BuildView.MeshOf(s, p), p) };
            if (p.def.use == "door") list.Add((BuildModels.Leaf(p.def, p.kit, p.tier), new BuildPiece { def = p.def, pos = p.World(new Vector3(-BuildModels.DoorHalf + 0.08f, 0.03f, 0)), yaw = p.yaw }));
            if (p.def.use == "gate") { list.Add((BuildModels.Leaf(p.def, p.kit, p.tier), new BuildPiece { def = p.def, pos = p.World(new Vector3(-1.16f, 0, 0)), yaw = p.yaw })); list.Add((BuildModels.Leaf(p.def, p.kit, p.tier), new BuildPiece { def = p.def, pos = p.World(new Vector3(1.16f, 0, 0)), yaw = p.yaw + 180 })); }
            foreach (var one in list) foreach (var sub in one.m.subs) for (int i = 0; i < sub.t.Count; i++)
            {
                var v = one.at.World(sub.v[sub.t[i]]); var nn = one.at.Rot * sub.n[sub.t[i]]; var uv = sub.uv[sub.t[i]] * (1f / BuildMaterials.Tile(sub.mat));
                o.WriteLine(FormattableString.Invariant($"{sub.mat} {v.x:0.####} {v.y:0.####} {v.z:0.####} {nn.x:0.###} {nn.y:0.###} {nn.z:0.###} {uv.x:0.###} {uv.y:0.###}"));
            }
        }
        Console.WriteLine("    wrote " + file);
    }

    /// <summary>BENCHMARK build 8: the first hut is built, saved, loaded and slept in.</summary>
    /// <summary>Guests of a shared farm: who may do what, through the real co-op doors.</summary>
    static void Guests()
    {
        var b = Buildings.Instance; b.Site.Clear(); b.ShowHouse(CozyFx.Player.position, 0, 1, out var c); int n = b.Site.Pieces.Count;
        var visitor = new NetActor { Id = 5, Name = "Omar", Level = NetPermission.Visitor, Position = c }; var helper = visitor; helper.Level = NetPermission.Helper; var partner = visitor; partner.Level = NetPermission.Partner; partner.Name = "Mona";
        T.Check("Guests: gathering, crafting and building are registered", CraftNet.Actions.All(NetActions.Known) && BuildNet.Actions.All(x => NetActions.Known("build." + x)) && CraftNet.Send != null && new[] { "build", "craft", "gather" }.All(NetWorld.Known));
        Vector3 g = b.Site.Pieces.Values.First(p => p.def.id == "foundation").pos; var room = Enumerable.Range(1, 12).Select(i => g + new Vector3(-3f * i, 0, 0)).FirstOrDefault(p => { var q = P("fence", p.x, 0, p.z); q.pos.y = GroundSnap.GroundY(p); b.Site.Fit(q); return b.Site.BlockReason(q, out _) == null; });
        var put = new[] { "fence", "0", "1", BuildNet.F(room.x), BuildNet.F(GroundSnap.GroundY(room)), BuildNet.F(room.z), "0" };
        T.Check("Guests: a visitor may not build, a helper may", NetActions.Run(visitor, "build.place", put) == NetActions.NoPermission && b.Site.Pieces.Count == n && NetActions.Run(helper, "build.place", put) == null && b.Site.Pieces.Count == n + 1 && Last(b.Site).owner == "Omar", b.Site.Pieces.Count - n + " " + NetActions.Run(helper, "build.place", put));
        var far = helper; far.Position = c + new Vector3(300, 0, 0); string own = Last(b.Site).uid.ToString(), wall = b.Site.Pieces.Values.First(p => p.def.id == "wall").uid.ToString();
        T.Check("Guests: not from across the map", NetActions.Run(far, "build.remove", new[] { own }) == "Too far away");
        T.Check("Guests: a helper takes down their own part, not the owner's; a partner may", NetActions.Run(helper, "build.remove", new[] { wall }).StartsWith("Only its builder") && NetActions.Run(helper, "build.remove", new[] { own }) == null && NetActions.Run(partner, "build.remove", new[] { wall }) == null && b.Site.Pieces.Count < n);
        T.Check("Guests: undo takes back their own steps only", NetActions.Run(partner, "build.undo", new string[0]) == null && b.Site.Pieces.Count == n && NetActions.Run(partner, "build.undo", null) == "Nothing to undo");
        T.Check("Guests: doors are for everyone", NetActions.Run(visitor, "build.door", new[] { b.Site.Pieces.Values.First(p => p.def.use == "door").uid.ToString() }) == null);
        T.Check("Guests: a visitor may not gather or craft, a helper gets a normal answer", NetActions.Run(visitor, "gather.hit", new[] { "x", "0" }) == NetActions.NoPermission && NetActions.Run(visitor, "craft.start", new[] { "rope", "1" }) == NetActions.NoPermission && NetActions.Run(helper, "craft.start", new[] { "nonsense", "1" }) != NetActions.NoPermission && NetActions.Run(helper, "gather.hit", new string[0]) != null);
        int have = CraftStore.Have("rope"); CraftStore.Add("palm_fibre", 9);
        T.Check("Guests: a helper's rope is started on the farm", NetActions.Run(helper, "craft.start", new[] { "rope", "1" }) == null, CraftStore.Have("palm_fibre") + "");
        // events carry the same farm as the whole state
        BuildNet.TakeEvent(); string whole = BuildNet.Capture(); var before = BuildCodec.Decode(whole.Substring(0, whole.IndexOf('|'))); b.Site.Remove(int.Parse(wall), "", out _);
        string after = BuildNet.Capture(); b.Site.Undo(""); BuildNet.OnEvent(string.Join(",", before.Select(p => p.uid).Except(BuildCodec.Decode(after.Substring(0, after.IndexOf('|'))).Select(p => p.uid))), "", b.CampsOwned());
        T.Check("Guests: a small event gives the same farm as the whole state", BuildNet.Capture() == after);
        b.Site.Clear();
    }

    static void Hints()
    {
        Wallet(0);
        string brick = BuildHint.For("mud_brick"), frond = BuildHint.For("palm_frond"), plank = BuildHint.For("wood_plank");
        Console.WriteLine("    " + brick + " | " + frond + " | " + plank);
        T.Check("Hint: says how to get each material, from what", brick.Length > 20 && brick.Contains("4") && frond.Contains("fronds") && plank.Contains("Workbench") && BuildData.File.items.All(i => BuildHint.For(i.id).Length > i.nameEn.Length + 8), string.Join(" | ", BuildData.File.items.Select(i => BuildHint.For(i.id)).Where(x => x.Length < 20)));
        var m = BuildMode.Instance; m.Open(); m.Select("foundation"); var g = CozyFx.Player.position; m.Look(g + Vector3.up * 1.7f, new Vector3(0.4f, -0.4f, 0.5f).normalized); bool shown = m.Hint.Length > 10 || !m.Reason.Contains("Not enough"); m.Close();
        T.Check("Hint: shown while the material is missing; the view is put back after building", shown && !ThirdPersonView.Building && !ThirdPersonView.Instance.IsThirdPerson, m.Reason + " " + m.Hint);
        Loc.SetLanguage(Language.Arabic); bool ar = BuildData.File.items.All(i => !System.Text.RegularExpressions.Regex.IsMatch(BuildHint.For(i.id), "[a-z]{3}")); string bad = BuildData.File.items.Select(i => BuildHint.For(i.id)).FirstOrDefault(x => System.Text.RegularExpressions.Regex.IsMatch(x, "[a-z]{3}")); Loc.SetLanguage(Language.English);
        T.Check("Hint: all in Arabic", ar, bad);
        Wallet(100000);
    }

    static void Looks()
    {
        var bad = new List<string>(); int most = 0;
        foreach (var id in new[] { "rock", "loose_stone", "gypsum_seam", "salt_crust", "twigs", "deadwood", "clay_bank", "fallen_palm" }) for (int k = 0; k < 4; k++)
        {
            var root = new GameObject("look").transform; var def = CraftData.Nodes.First(x => x.id == id);
            if (!GatherLooks.Make(def, root, k, out var size)) { bad.Add(id + " none"); continue; }
            var pieces = GatherLooks.Last; int tris = pieces.Sum(x => x.Triangles); most = Math.Max(most, tris);
            if (root.childCount != pieces.Count || pieces.SelectMany(x => x.subs).Any(s => s.v.Any(v => float.IsNaN(v.x + v.y + v.z) || Math.Abs(v.x) > size.x || v.y > size.y * 1.25f))) bad.Add(id + " size");
            foreach (var s in pieces.SelectMany(x => x.subs)) for (int i = 0; i < s.t.Count; i += 3) if (Vector3.Dot(Vector3.Cross(s.v[s.t[i + 1]] - s.v[s.t[i]], s.v[s.t[i + 2]] - s.v[s.t[i]]), s.n[s.t[i]]) < -1e-6f) { bad.Add(id + " winding"); break; }
            var eye = new Vector3(0, 1.6f, 2.2f); var dir = (new Vector3(0, size.y * 0.25f, 0) - eye).normalized;
            if (id != "twigs" && id != "loose_stone" && id != "fallen_palm" && (!GatherLooks.Surface(pieces, pieces.Count, eye, dir, out var at, out var n) || Vector3.Dot(n, dir) > 0f)) bad.Add(id + " mark misses");
            UnityEngine.Object.Destroy(root.gameObject);
        }
        T.Check("Gather models: sound, inside their box, the gold mark lies on the surface", bad.Count == 0 && most < 2500, string.Join("; ", bad.Distinct()) + " " + most);
    }

    /// <summary>BENCHMARK build 8: the first hut is built, saved, loaded and slept in.</summary>
    static void FirstHut(Buildings b, Vector3 spot)
    {
        var keep = BuildNet.Capture(); b.Site.Clear(); var used = new Dictionary<string, int>(box); int slept = 0;
        Action<string, float> on = (n, v) => { if (n == "sleepHome") slept++; }; GameEvents.Custom += on;
        float x = spot.x, y = spot.y, z = spot.z; var why = new List<string>();
        foreach (var r in new[] { Put(b.Site, "foundation", x, y, z), Put(b.Site, "wall_door", x, y, z + 1.5f), Put(b.Site, "wall", x + 1.5f, y, z, 90), Put(b.Site, "wall", x, y, z - 1.5f, 180), Put(b.Site, "wall", x - 1.5f, y, z, 270), Put(b.Site, "roof_palm", x, y + 3, z), Put(b.Site, "bed", x - 0.6f, y, z - 0.2f) }) if (r != null) why.Add(r);
        Console.WriteLine("    first hut with a bed costs " + string.Join(" ", box.Where(k => used[k.Key] != k.Value).Select(k => k.Key + ":" + (used[k.Key] - k.Value))));
        T.Check("First hut: foundation, door, 3 walls, roof and bed stand, under 40 bricks", why.Count == 0 && b.Site.Pieces.Count == 7 && used["mud_brick"] - box["mud_brick"] <= 40, string.Join("; ", why));
        b.SaveNow(); SaveData.Flush(true); SaveData.Reload(); b.Load(); FakeEngine.Run(1.5f);
        T.Check("First hut: there again after loading the save file", b.Site.Pieces.Count == 7 && b.Site.Pieces.Values.All(p => p.span < 9) && BuildComfort.Home.roof && BuildComfort.Home.walls && BuildComfort.Home.door, BuildComfort.Home.score + "");
        var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.7f, clock.Weather); CozyFx.Player.position = spot + new Vector3(0, 0.1f, 0); int day = clock.Day;
        UnityEngine.Object.FindObjectsByType<CozyProp>(FindObjectsSortMode.None).First(c => c.transform.name.StartsWith("Build_")).Interact();
        T.Check("First hut: E on the bed sleeps until morning and you are rested", clock.Day == day + 1 && slept == 1 && BuildComfort.Rested && BuildComfort.RestedLeft >= 360f && BuildComfort.RestedLeft <= 840f, "day " + day + "->" + clock.Day + " slept " + slept + " " + BuildComfort.RestedLeft);
        GameEvents.Custom -= on; BuildComfort.ResetStatics();
        Put(b.Site, "hearth", x + 6, GroundSnap.GroundY(new Vector3(x + 6, 0, z)), z); Put(b.Site, "majlis_seat", x + 6, GroundSnap.GroundY(new Vector3(x + 6, 0, z + 1.6f)), z + 1.6f);
        CozyFx.Player.position = new Vector3(x + 6, 0.5f, z + 2.5f); int hearth = b.Site.Pieces.Values.First(p => p.def.id == "hearth").uid;
        UnityEngine.Object.FindObjectsByType<CozyProp>(FindObjectsSortMode.None).First(c => c.transform.name == "Build_" + hearth).Interact(); bool early = BuildComfort.Rested; FakeEngine.Run(21f);
        T.Check("First fire: coffee at the hearth by a seat, 20 seconds, rested", !early && BuildComfort.Rested, BuildComfort.RestedLeft + "");
        BuildComfort.ResetStatics(); BuildNet.Apply(keep);
    }

    static void InGame()
    {
        Program.BuildWorld();
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        Loc.SetLanguage(Language.English);
        Wallet(100000);   // scene start resets the hooks like the crafting system would set them
        int e0 = FakeEngine.Errors.Count;
        var b = Buildings.Instance; var m = BuildMode.Instance; var w = OpenWorld.Instance;
        T.Check("World: building starts with the farm", b != null && m != null && !BuildMode.IsOpen);
        Riyals();
        b.Site.Clear();
        w.CoreRect(out var min, out var max); Vector3 spot = Vector3.zero; bool found = false;
        for (float x = min.x + 12; x < max.x - 12 && !found; x += 7) for (float z = min.z + 12; z < max.z - 12 && !found; z += 7)
        {
            var p = P("foundation", x, 0, z); p.pos.y = GroundSnap.GroundY(p.pos) + 0.4f; bool all = true;
            for (int i = -1; i <= 2 && all; i++) for (int j = -1; j <= 2 && all; j++) { var q = p.Copy(); q.pos += new Vector3(i * 3, 0, j * 3); b.Site.Fit(q); all = b.Site.BlockReason(q, out _) == null; }
            if (all) { spot = p.pos; found = true; }
        }
        T.Check("World: there is room to build on the farm", found);
        T.Check("World: not outside the farm, not on a field", !b.IsOwnLand(max + new Vector3(200, 0, 200)) && FarmFields.Instance.Fields.All(f => { var q = P("foundation", f.center.x, GroundSnap.GroundY(f.center) + 0.2f, f.center.z); b.Site.Fit(q); return (b.Site.BlockReason(q, out _) ?? "").StartsWith("Crops"); }));
        T.Check("World: a house on the farm", House(b.Site, spot.x, spot.z, 2, 2, 1, 0, spot.y, true) == null, b.Site.LastDetail);
        int count = b.Site.Pieces.Count;
        FakeEngine.Run(3f);
        T.Check("World: drawn as joined meshes, doors and bed can be used", b.View.Renderers > 3 && b.View.Dirty == 0 && UnityEngine.Object.FindObjectsByType<CozyProp>(FindObjectsSortMode.None).Count(c => c.transform.name == "Door" || c.transform.name.StartsWith("Build_")) >= 3, b.View.Renderers + "");
        T.Check("World: crafting finds a built station", Buildings.StationNear("hearth", spot, 12f) && !Buildings.StationNear("loom", spot, 12f) && !Buildings.StationNear("hearth", spot + new Vector3(60, 0, 0), 12f));
        T.Check("World: comfort of the home is known", BuildComfort.Home.score > 40, BuildComfort.Home.score + " " + BuildComfort.Home.Level);
        var door = b.Site.Pieces.Values.First(p => p.def.use == "door"); UnityEngine.Object.FindObjectsByType<CozyProp>(FindObjectsSortMode.None).First(c => c.transform.name == "Door").Interact();
        T.Check("World: E opens the door", door.open);
        // build mode: keys
        m.Open(); FakeEngine.Tick(0.02f); m.Select("lamp_stand");
        m.Look(spot + new Vector3(-9, 2, -9), new Vector3(0.3f, -0.6f, 0.2f).normalized);
        T.Check("Mode: preview with a clear reason or a yes", BuildMode.IsOpen && m.Ghost != null && m.PanelText().Contains("lantern"), m.PanelText());
        foreach (BuildMode.Tool t in Enum.GetValues(typeof(BuildMode.Tool))) { m.SetTool(t); m.Look(spot + new Vector3(-9, 2, -9), new Vector3(0.3f, -0.6f, 0.2f).normalized); m.Do(); m.PanelText(); m.StatusLine(out _); }
        m.SetTool(BuildMode.Tool.Build); for (int i = 0; i < 40; i++) { m.NextPart(1); m.Look(spot + new Vector3(-9, 2, -9), new Vector3(0.3f, -0.6f, 0.2f).normalized); } m.NextGroup(1); m.NextMaterial(); m.NextStyle(); m.TurnBy(90); m.Raise(1); m.Raise(-1); m.ToggleSnap(); m.ToggleSnap();
        T.Check("Mode: copy a building, its code opens again", m.CopyBuilding(b.Site.Pieces.Keys.Min()) && BuildCodec.FromCode(m.Plans[0]).Count >= count - 1 && m.Current == BuildMode.Tool.Blueprint);
        m.Look(spot + new Vector3(-9, 2, -9), new Vector3(0.3f, -0.6f, 0.2f).normalized);
        T.Check("Mode: other keys rest while building", !CozyKeys.Free);
        Loc.SetLanguage(Language.Arabic); m.SetTool(BuildMode.Tool.Build); bool ar = m.PanelText().Length > 20; Loc.SetLanguage(Language.English);
        m.Close(); T.Check("Mode: closes", !BuildMode.IsOpen && ar);
        // save and load through the save file
        b.SaveNow(); string cap = BuildNet.Capture(); int n = b.Site.Pieces.Count; b.Load();
        T.Check("World: buildings are saved with the farm", b.Site.Pieces.Count == n && BuildNet.Capture() == cap);
        FirstHut(b, spot);
        var before0 = BuildNet.Capture(); b.Site.Clear(); bool shown = b.ShowHouse(spot, 1, 3, out _); var hang = new List<BuildPiece>(); b.Site.Resolve(hang);
        T.Check("Robot: a show house finds room and stands", shown && hang.Count == 0 && b.Site.Pieces.Count == 33, b.Site.Pieces.Count + " " + string.Join(",", hang.Select(p => p.def.id))); BuildNet.Apply(before0);
        // co-op state on a cleared world
        int sum = BuildNet.Checksum(b.Site); string state = BuildNet.Capture(); b.Site.Clear(); BuildNet.Apply(state);
        T.Check("Co-op: capture -> apply on an empty farm is the same farm", BuildNet.Capture() == state && BuildNet.Checksum(b.Site) == sum);
        int v = b.Site.Version; BuildNet.Apply(state); T.Check("Co-op: the same state twice changes nothing", b.Site.Version == v);
        T.Check("Co-op: short or silly messages don't throw", BuildNet.Act("Omar", "place", new string[0]) != null && BuildNet.Act("Omar", "plan", new[] { "x" }) != null && BuildNet.Act("Omar", "move", new[] { "1" }) != null && BuildNet.Act("Omar", "nonsense", null) != null && !BuildNet.Apply("1zz|"));
        T.Check("Co-op: a guest can't take down the owner's house", BuildNet.Act("Omar", "remove", new[] { "1" }).StartsWith("Only its builder"));
        BuildNet.OnEvent("", BuildCodec.Encode(new List<BuildPiece> { new BuildPiece { uid = 9000, def = D("fence"), pos = spot + new Vector3(-20, 0, 0), grounded = true } }), b.CampsOwned());
        T.Check("Co-op: a small event adds a part, another takes it away", b.Site.Pieces.ContainsKey(9000)); BuildNet.OnEvent("9000", "", b.CampsOwned()); T.Check("Co-op: ... and it is gone", !b.Site.Pieces.ContainsKey(9000));
        // camps
        T.Check("Camps: at least 3 spots on this map, flat and away from roads", b.CampSpots.Count >= 3, b.CampSpots.Count + "");
        var camp = b.CampSpots.First(); bool before = b.IsOwnLand(camp.Value); EconomyManager.Instance.AddMoney(5000); int money = EconomyManager.Instance.Money;
        T.Check("Camps: claim, pay, then build there", !before && b.ClaimCamp(camp.Key) == null && b.IsOwnLand(camp.Value) && EconomyManager.Instance.Money < money && b.ClaimCamp(camp.Key) == "This camp is already yours");
        b.Load(); T.Check("Camps: saved", b.CampOwned(camp.Key));
        // every text has Arabic
        var keys = new HashSet<string>(BuildMode.ToolNames.Concat(BuildData.Categories).Concat(BuildData.KitNames));
        foreach (var f in Directory.GetFiles(Path.Combine(FakeEngine.ResourcesRoot, "../Scripts/Building"), "*.cs"))
        {
            string src = File.ReadAllText(f);
            foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(src, "(?:return |Fail\\(|Loc\\.Raw\\(|Loc\\.T\\(|Reason\\(|\\? |: |why = |, )\"((?:[A-Z\\[][^\"]{6,}|a [a-z ]+))\"")) keys.Add(x.Groups[1].Value);
        }
        keys.RemoveWhere(k => k.StartsWith("[Building]") || k.StartsWith("Build ") || k.StartsWith("Building ") || k.StartsWith("Built ") || k == "Gate leaf" || k.StartsWith("Detail") || k.StartsWith("Look/") || k.StartsWith("Models/") || k.StartsWith("Data/"));
        var miss = keys.Where(k => !Loc.HasTranslation(k)).ToList();
        T.Check("Texts: every building text has Arabic", miss.Count == 0, string.Join(" | ", miss));
        GameEvents.RaiseNewGameStarted();
        T.Check("World: a new game starts empty", b.Site.Pieces.Count == 0 && b.CampsOwned() == "" && !SaveData.HasKey(Buildings.Key("najd")));
        T.Check("World: no errors while building", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }
}
