using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>People, animals and birds of the places (built near the player only, following the hours of the day), and the
/// Delta's railway with its train.</summary>
public partial class OpenWorld
{
    /// <summary>Who is where: place, local x / z, yaw, kind (m man, w woman, s sheep, c cow, h horse, d dog, k cat, n chicken, e eagle, b birds, C camel, B buffalo, g goat, D donkey, E egret, f fox), from / to hour, wander radius.</summary>
    private struct Who { public string place; public float x, z, yaw, from, to, roam; public char kind; public Who(string p, char k, float x, float z, float yaw, float from = 6f, float to = 22f, float roam = 0f) { place = p; kind = k; this.x = x; this.z = z; this.yaw = yaw; this.from = from; this.to = to; this.roam = roam; } }

    private static readonly Who[] People4 =
    {
        new Who("old_village", 'm', -10.2f, -31.8f, 90f, 6f, 11f), new Who("old_village", 'm', -10.2f, -35.2f, 90f, 16f, 22f), new Who("old_village", 'm', -6.8f, 5f, 90f, 7f, 21f), new Who("old_village", 'm', -6.8f, 14f, 90f, 7f, 21f), new Who("old_village", 'w', 6f, 0f, 0f, 7f, 20f, 9f), new Who("old_village", 'm', 1f, 32f, 180f, 7f, 21f, 12f), new Who("old_village", 'k', -8f, -34f, 0f, 0f, 24f, 4f), new Who("old_village", 'k', 5f, 20f, 0f, 0f, 24f, 8f), new Who("old_village", 'g', 10f, -36f, 0f, 6f, 18f, 5f), new Who("old_village", 'D', 14f, -30f, 90f, 0f, 24f), new Who("old_village", 'g', 12f, -38f, 0f, 6f, 18f, 5f), new Who("old_village", 'b', 0f, -40f, 16f, 6f, 18f),
        new Who("marqab", 'm', 4f, 8f, 200f, 17f, 20f), new Who("marqab", 'e', 0f, 0f, 30f, 7f, 18f),
        new Who("oasis", 'm', 30f, 40f, 0f, 6f, 11f, 6f), new Who("oasis", 'm', -20f, 43f, 20f, 6f, 19f), new Who("oasis", 'w', -9f, 28f, 0f, 16f, 20f), new Who("oasis", 's', -34f, 26f, 0f, 6f, 18f, 9f), new Who("oasis", 's', -30f, 22f, 0f, 6f, 18f, 9f), new Who("oasis", 's', -38f, 20f, 0f, 6f, 18f, 9f), new Who("oasis", 'b', 0f, 0f, 14f, 6f, 18f),
        new Who("pivots", 'm', 24f, -15f, 0f, 6f, 18f), new Who("pivots", 'm', 20f, 6f, 90f, 6f, 17f, 8f), new Who("pivots", 'b', -160f, 0f, 9f, 6f, 17f),
        new Who("camel_market", 'm', -20f, 4f, 0f, 6f, 18f, 5f), new Who("camel_market", 'm', 20f, 2f, 20f, 6f, 18f), new Who("camel_market", 'm', 34f, -6f, 0f, 7f, 12f), new Who("camel_market", 'm', 3.4f, 18f, 200f, 6f, 22f), new Who("camel_market", 's', -46f, -3f, 0f, 0f, 24f, 4f), new Who("camel_market", 's', -45f, -4f, 0f, 0f, 24f, 4f), new Who("camel_market", 's', -48f, -2f, 0f, 0f, 24f, 4f), new Who("camel_market", 'C', -33f, -3f, 0f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -31f, -5f, 90f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -20f, -3f, 40f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -21f, -25f, 200f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -18f, -23f, 20f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -7f, -3f, 300f, 0f, 24f, 3.5f), new Who("camel_market", 'C', -8f, -25f, 100f, 0f, 24f, 3.5f), new Who("camel_market", 'C', 6f, -25f, 0f, 0f, 24f, 3.5f), new Who("camel_market", 'C', 5f, -3f, 60f, 0f, 24f, 3.5f), new Who("camel_market", 'C', 34f, -14f, 20f, 0f, 24f, 3.5f), new Who("camel_market", 'd', 10f, 30f, 0f, 0f, 24f, 9f),
        new Who("date_factory", 'm', -18f, -7f, 0f, 6f, 14f), new Who("date_factory", 'w', -20f, 6f, 90f, 6f, 14f, 5f), new Who("date_factory", 'm', 21f, 12.6f, 0f, 0f, 24f),
        new Who("rest_stop", 'm', -8f, -14.2f, 0f, 6f, 23f), new Who("rest_stop", 'm', 14f, -17f, 20f, 7f, 23f), new Who("rest_stop", 'm', -14f, -15.4f, 180f, 11f, 23f), new Who("rest_stop", 'm', -30f, 8f, 90f, 6f, 22f, 10f), new Who("rest_stop", 'd', 22f, -12f, 0f, 0f, 24f, 7f),
        new Who("wadi_dam", 'm', -4f, -6f, 90f, 7f, 17f), new Who("wadi_dam", 'b', -10f, -30f, 12f, 6f, 18f),
        new Who("red_dunes", 'm', -2f, -2f, 60f, 16f, 24f), new Who("red_dunes", 'm', 4f, -1.6f, 290f, 16f, 24f), new Who("red_dunes", 'm', 7f, 1.6f, 0f, 6f, 9f),
        new Who("red_dunes", 'C', 22f, 6f, 200f, 0f, 24f, 4f), new Who("red_dunes", 'C', 25f, 2f, 230f, 0f, 24f, 4f), new Who("red_dunes", 'f', -26f, 20f, 0f, 20f, 24f, 14f),
        new Who("quarry", 'm', 5f, 14f, 200f, 6f, 18f), new Who("quarry", 'm', -14f, -6f, 40f, 6f, 12f, 5f), new Who("quarry", 'm', -20f, 7f, 180f, 15f, 18f, 4f),
        new Who("barrage", 'm', 1f, 2f, 200f, 6f, 18f), new Who("barrage", 'm', -20f, -10f, 270f, 5f, 8f), new Who("barrage", 'w', 5f, 12f, 180f, 15f, 20f), new Who("barrage", 'm', 9f, 20.4f, 0f, 8f, 23f), new Who("barrage", 'B', 26f, 6f, 0f, 6f, 19f, 6f), new Who("barrage", 'E', -24f, 6f, 0f, 6f, 18f, 5f), new Who("barrage", 'E', -26f, -4f, 0f, 6f, 18f, 5f), new Who("barrage", 'b', -30f, 0f, 14f, 6f, 18f),
        new Who("bridge_cafe", 'm', -9.8f, -7.8f, 55f, 6f, 24f), new Who("bridge_cafe", 'm', -4f, 0f, 120f, 9f, 23f), new Who("bridge_cafe", 'm', 3f, 1.6f, 250f, 9f, 23f), new Who("bridge_cafe", 'm', 10f, 17f, 0f, 6f, 9f), new Who("bridge_cafe", 'k', 2f, -7f, 0f, 0f, 24f, 5f),
        new Who("ferry", 'm', 3.6f, 9f, 270f, 6f, 20f), new Who("ferry", 'g', 8f, 2f, 0f, 0f, 24f, 3f), new Who("ferry", 'b', -30f, 0f, 9f, 6f, 18f),
        new Who("island", 'm', 5f, 2f, 0f, 6f, 19f, 7f), new Who("island", 'w', -8f, -5f, 20f, 7f, 18f, 4f), new Who("island", 'B', -14f, 20f, 0f, 0f, 24f, 6f), new Who("island", 'B', -10f, 24f, 0f, 0f, 24f, 6f),
        new Who("fish_lake", 'm', 12f, 24f, 180f, 6f, 18f), new Who("fish_lake", 'w', 17f, 24f, 180f, 9f, 13f), new Who("fish_lake", 'm', -20f, 18f, 0f, 15f, 19f, 6f), new Who("fish_lake", 'k', 10f, 26f, 0f, 0f, 24f, 6f), new Who("fish_lake", 'k', 14f, 18f, 0f, 0f, 24f, 6f), new Who("fish_lake", 'k', -6f, 26f, 0f, 0f, 24f, 8f), new Who("fish_lake", 'b', 0f, -30f, 12f, 6f, 18f),
        new Who("station", 'm', 0f, 11f, 0f, 5f, 22f), new Who("station", 'm', 6f, 8f, 60f, 5f, 22f, 8f), new Who("station", 'w', -8f, 10f, 30f, 6f, 20f, 6f), new Who("station", 'd', -4f, 6f, 0f, 0f, 24f, 9f),
        new Who("sugar_factory", 'm', 9f, 19f, 270f, 0f, 24f), new Who("sugar_factory", 'm', -10f, -8f, 0f, 6f, 22f, 9f), new Who("sugar_factory", 'm', 20f, 20f, 100f, 6f, 22f),
        new Who("brick_kiln", 'm', -22f, 12f, 0f, 5f, 11f, 6f), new Who("brick_kiln", 'm', -12f, 16f, 90f, 5f, 18f, 6f), new Who("brick_kiln", 'm', 12f, 3f, 200f, 5f, 18f, 4f), new Who("brick_kiln", 'D', 13f, 23.6f, 120f, 0f, 24f), new Who("brick_kiln", 'D', 9f, 14.6f, 40f, 0f, 24f), new Who("brick_kiln", 'k', 14f, -8f, 0f, 0f, 24f, 5f),
        new Who("ezba", 'w', 12f, 15.6f, 180f, 5f, 9f), new Who("ezba", 'm', -13f, 13f, 40f, 6f, 21f), new Who("ezba", 'm', -4f, -2f, 0f, 6f, 18f, 9f), new Who("ezba", 'w', 18f, 0f, 0f, 7f, 18f, 7f), new Who("ezba", 'g', 8f, -8f, 0f, 6f, 19f, 9f), new Who("ezba", 'g', 10f, -11f, 0f, 6f, 19f, 9f), new Who("ezba", 'g', 5f, -12f, 0f, 6f, 19f, 9f), new Who("ezba", 'D', 6f, 7.4f, 70f, 0f, 24f), new Who("ezba", 'B', 24f, 6f, 0f, 0f, 24f, 5f), new Who("ezba", 'B', 26f, 2f, 0f, 0f, 24f, 5f), new Who("ezba", 'n', 4f, 8f, 0f, 5f, 19f, 9f), new Who("ezba", 'n', 2f, 11f, 0f, 5f, 19f, 9f), new Who("ezba", 'n', 6f, 12f, 0f, 5f, 19f, 9f), new Who("ezba", 'b', -38f, -33f, 17f, 6f, 18f),
        new Who("moulid", 'm', -4f, -20f, 0f, 7f, 19f), new Who("moulid", 'm', -18.4f, 2f, 90f, 7f, 23f), new Who("moulid", 'm', 18.4f, 10f, 270f, 7f, 23f), new Who("moulid", 'w', 4f, 8f, 0f, 16f, 23f, 14f), new Who("moulid", 'm', -6f, 14f, 0f, 16f, 23f, 14f), new Who("moulid", 'w', 8f, -6f, 0f, 16f, 23f, 12f),
        new Who("silo", 'm', 9f, 2f, 270f, 6f, 18f, 5f), new Who("dairy", 'm', 6f, -9f, 0f, 5f, 19f, 5f), new Who("dairy", 'c', -17f, 1f, 0f, 0f, 24f, 4f), new Who("dairy", 'c', -15f, -2f, 0f, 0f, 24f, 4f), new Who("fodder", 'm', 9f, 7f, 270f, 6f, 18f, 4f), new Who("fuel", 'm', 4.6f, 2f, 270f, 0f, 24f), new Who("dealer", 'm', -7f, -8f, 0f, 7f, 20f, 6f), new Who("port", 'm', -8f, -9f, 60f, 6f, 20f, 9f), new Who("port", 'm', 28f, 13f, 200f, 0f, 24f), new Who("gin", 'm', -12f, -5f, 20f, 6f, 18f, 5f), new Who("ricemill", 'm', -14f, -3f, 90f, 6f, 18f, 5f),
        new Who("village", 'm', -4.5f, -12.4f, 0f, 7f, 20f), new Who("village", 'w', 4.5f, -9f, 180f, 7f, 19f, 6f), new Who("village", 'n', 18f, 4f, 0f, 5f, 19f, 8f), new Who("village", 'b', -27f, 9f, 13f, 6f, 18f),
    };
    /// <summary>Places that have somebody in them (tests).</summary>
    public static HashSet<string> Peopled { get { var h = new HashSet<string>(); foreach (var w in People4) h.Add(w.place); return h; } }

    /// <summary>What somebody at a place does with their hands (a clip of the people), for the ones who move about.</summary>
    public static string JobOf(string place, char kind)
    {
        switch (place)
        {
            case "pivots": case "oasis": case "island": return kind == 'w' ? "work-pick" : "work-hoe";
            case "ezba": return kind == 'w' ? "carry-walk" : "work-hoe";
            case "quarry": return "work-hoe";
            case "brick_kiln": case "sugar_factory": case "silo": case "port": case "date_factory": return "carry-walk";
            case "fodder": case "dairy": return "work-sow";
            case "fish_lake": return "carry-walk";
            default: return null;
        }
    }

    /// <summary>Villages with households: doors, lanes and a daily round (VillageFolk).</summary>
    public static bool HasHouseholds(PoiKind k) => k == PoiKind.OldVillage || k == PoiKind.Ezba || k == PoiKind.VillageSouq || k == PoiKind.Island;

    private void Life(Transform place, WorldPoi p, List<Vector3> doors = null, List<WorldCollider> solid = null)
    {
        if (HasHouseholds(p.kind) && doors != null && doors.Count >= 3)
        {
            var spots = new List<Vector3>(); foreach (var a in PlaceActions.All) { if (a.place != p.id) continue; float d = Mathf.Sqrt(a.x * a.x + a.z * a.z); Vector3 v = new Vector3(a.x, Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, a.z); if (d > 1.5f) { v.x -= a.x / d * 1.3f; v.z -= a.z / d * 1.3f; } spots.Add(v); }
            AddChunk(new Chunk { name = "Households " + p.id, c = place.position, near = Mathf.Max(p.radius, 60f) + 110f, build = t => Households(t, place, doors, solid, spots, p.id) });
        }
        var list = new List<Who>(); foreach (var w in People4) if (w.place == p.id) list.Add(w);
        if (p.kind == PoiKind.Neighbour) { list.Add(new Who(p.id, 'm', -8f, -14f, 0f, 6f, 18f, 16f)); list.Add(new Who(p.id, 'm', 6f, -8f, 0f, 6f, 18f, 16f)); if (Shape.Delta) { list.Add(new Who(p.id, 'B', 40f, 20f, 0f, 0f, 24f, 5f)); list.Add(new Who(p.id, 'D', 35f, 24f, 60f, 0f, 24f, 3f)); list.Add(new Who(p.id, 'E', 20f, -6f, 0f, 6f, 18f, 12f)); list.Add(new Who(p.id, 'E', 24f, -9f, 0f, 6f, 18f, 12f)); }
            else { list.Add(new Who(p.id, 's', 40f, 20f, 0f, 0f, 24f, 6f)); list.Add(new Who(p.id, 's', 43f, 23f, 90f, 0f, 24f, 6f)); list.Add(new Who(p.id, 'g', 37f, 24f, 200f, 0f, 24f, 6f)); }
             list.Add(new Who(p.id, 'd', 38f, 36f, 0f, 0f, 24f, 8f)); }
        if (list.Count == 0) return;
        AddChunk(new Chunk { name = "Life " + p.id, c = place.position, near = Mathf.Max(p.radius, 60f) + 90f, build = t => Spawn(t, place, list, p) });
    }

    private IEnumerator Households(Transform parent, Transform place, List<Vector3> doors, List<WorldCollider> solid, List<Vector3> spots, string id)
    {
        var sim = VillageFolk.Make(doors, solid, spots, id.Length * 31 + 5); if (sim == null) yield break;
        parent.gameObject.AddComponent<TownLife>().sim = sim; sim.CatchUp(TownLife.Day, TownLife.Hour); yield return null;
        foreach (var c in sim.People)
        {
            var a = Actor.Spawn(c.female ? "Characters/character-female-b" : "Characters/character-male-a", 1.75f, true, ActorMode.Stand, OnGround(place.TransformPoint(c.pos)), parent); if (a == null) continue;
            int seed = c.id * 5 + id.Length * 3;
            if (a.Person != null) a.Person.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, c.female, seed, c.id % 4 == 3 ? "elder" : c.id % 5 == 2 ? "child" : null)); else NpcWardrobe.DressRegional(a.gameObject, c.female, seed);
            var w = a.gameObject.AddComponent<TownWalker>(); w.onGround = true; w.Setup(a, c, place, 0f); yield return null;
        }
    }

    private IEnumerator Spawn(Transform parent, Transform place, List<Who> list, WorldPoi p)
    {
        int n = p.id.Length; var hours = parent.gameObject.AddComponent<PlaceHours>();
        foreach (var w in list)
        {
            n++; Vector3 at = OnGround(place.TransformPoint(new Vector3(w.x, 0f, w.z)));
            if (w.kind == 'b') { var f = BirdFlock.Create(parent, at, w.yaw, n); hours.Add(f.gameObject, w.from, w.to); yield return null; continue; }
            bool person = w.kind == 'm' || w.kind == 'w'; Actor a;
            if (person)
            {
                a = Actor.Spawn(w.kind == 'w' ? (n % 2 == 0 ? "Characters/character-female-b" : "Characters/character-female-d") : (n % 2 == 0 ? "Characters/character-male-a" : "Characters/character-male-c"), 1.7f + (n % 4) * 0.03f, true, p.kind == PoiKind.Neighbour || w.roam > 0f && JobOf(p.id, w.kind) != null ? ActorMode.Worker : w.roam > 0f ? ActorMode.Wander : ActorMode.Stand, at, parent);
                if (a != null) a.job = JobOf(p.id, w.kind);
                if (a != null) NpcWardrobe.DressRegional(a.gameObject, w.kind == 'w', n * 7 + 3);
            }
            else
            {
                string m = w.kind == 's' ? "sheep" : w.kind == 'c' ? "cow" : w.kind == 'h' ? "horse" : w.kind == 'd' ? "dog" : w.kind == 'k' ? "cat" : w.kind == 'n' ? "chicken" : w.kind == 'C' ? "camel" : w.kind == 'B' ? "buffalo" : w.kind == 'g' ? "goat" : w.kind == 'D' ? "donkey" : w.kind == 'E' ? "egret" : w.kind == 'f' ? "fox" : "eagle";
                a = Actor.Spawn(m, w.kind == 'c' ? 2.1f : w.kind == 'h' ? 2.2f : w.kind == 's' ? 1.15f : w.kind == 'd' ? 0.9f : w.kind == 'k' ? 0.5f : w.kind == 'n' ? 0.4f : w.kind == 'C' ? 2.8f : w.kind == 'B' ? 2.4f : w.kind == 'g' ? 1.1f : w.kind == 'D' ? 1.7f : w.kind == 'E' ? 0.5f : w.kind == 'f' ? 0.8f : 1.4f, false, w.kind == 'e' ? ActorMode.Fly : w.roam > 0f ? ActorMode.Wander : ActorMode.Stand, at, parent);
            }
            if (a == null) continue;
            a.transform.rotation = Quaternion.Euler(0f, place.eulerAngles.y + w.yaw, 0f);
            a.home = at; a.radius = Mathf.Max(w.roam, w.kind == 'e' ? 40f : 0.5f); a.speed = person ? a.mode == ActorMode.Worker ? 0.9f : 1f : 0.55f; if (a.mode == ActorMode.Worker) a.radius = Mathf.Min(a.radius, 5f);
            hours.Add(a.gameObject, w.from, w.to);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ railway

    public WorldTrain Train { get; private set; }

    private void BuildRailway()
    {
        Train = null;
        var line = Shape.Lines.Find(l => l.def.kind == WorldPlan.LineKind.Rail);
        if (line == null) return;
        var holder = new GameObject("Railway").transform; holder.SetParent(root, false);
        float x = line.pts[0].x, y = BaseY + line.def.floor, z0 = Layout.Center.z - Layout.Half, step = 250f;
        for (int i = 0; i < Mathf.CeilToInt(Layout.Half * 2f / step); i++)
        {
            Vector3 c = new Vector3(x, y, z0 + (i + 0.5f) * step); var m = new WorldMesh(); var near = new WorldMesh();
            m.Box(new Vector3(0f, -0.35f, 0f), new Vector3(3.4f, 0.42f, step), Quaternion.identity, WorldPlaces.Gravel);
            foreach (float s in new[] { -0.75f, 0.75f }) m.Box(new Vector3(s, 0.16f, 0f), new Vector3(0.08f, 0.15f, step), Quaternion.identity, WorldPlaces.Steel);
            for (float s = -step * 0.5f + 0.4f; s < step * 0.5f; s += 0.8f) near.Box(new Vector3(0f, 0.04f, s), new Vector3(2.5f, 0.14f, 0.26f), Quaternion.identity, WorldPlaces.Wood);
            var go = new GameObject("Rails"); go.transform.SetParent(holder, false); go.transform.position = c; m.Emit(go.transform, "Rails", false);
            var sl = new GameObject("Sleepers"); sl.transform.SetParent(holder, false); sl.transform.position = c; near.Emit(sl.transform, "Sleepers", false);
            culled.Add((go, c, 1100f)); culled.Add((sl, c, 230f));
        }
        Train = WorldTrain.Create(holder, new Vector3(x, y + 0.31f, Layout.Center.z), Layout.Half - 20f);
    }
}
