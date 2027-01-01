using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The people of a town as plain logic: each has a home, a job or errands, a cafe they like, and a day - up at dawn,
/// work, the noon prayer, a rest in the heat, work again, the evening at the cafe or a stroll, home. On Friday the shops
/// close around noon and everybody goes to the mosque. They walk on a graph made of the sidewalks (junctions of the walk
/// lines), so there is nothing to get stuck on; when the town is not shown, CatchUp puts them where they would be.
/// TownWalker shows a citizen; tests run it for days without a scene.
/// </summary>
public class NpcSim
{
    public enum Act { Home, Work, Pray, Cafe, Errand, Stroll }
    public struct Place { public Vector3 p; public float yaw; public bool inside, sit; public int node; }
    public struct Stop { public float from; public Act act; public int place; }

    public class Citizen
    {
        public int id; public bool female, worker; public float speed;
        public Vector3 pos; public float yaw; public int at = -1, goal = -1; public Act act; public bool moving;
        public readonly List<Vector3> path = new List<Vector3>(); public int leg;
        public Stop[] day, friday; public float travelled, slotLeft, late; public int reached, missed;
        /// <summary>Indoors (home, mosque): not on the street.</summary>
        public bool Hidden { get; internal set; }
        public bool Sitting { get; internal set; }
        internal int stop = -1; internal Act stopAct; internal bool round; internal float dwell;
    }

    private readonly List<Vector3> nodes = new List<Vector3>();
    private readonly List<List<int>> edges = new List<List<int>>();
    public readonly List<Place> Places = new List<Place>();
    public readonly List<Citizen> People = new List<Citizen>();
    public int Nodes => nodes.Count;
    // people on errands do not stand at one door for hours: they look, wait a little and walk on to the next one
    private List<int> rounds;
    private readonly System.Random rnd;

    /// <summary>Lanes given as points and the ones that can see each other (villages).</summary>
    public int AddNode(Vector3 p) { nodes.Add(p); edges.Add(new List<int>()); return nodes.Count - 1; }
    public void Join(int a, int b) => Link(a, b);
    public bool Reaches(int fromPlace, int place) => Route(Places[fromPlace].p, Places[fromPlace].node, place, new List<Vector3>());

    public NpcSim(int seed) { rnd = new System.Random(seed); }

    // ------------------------------------------------------------------ walkways

    /// <summary>Make the walkway graph from straight lines (they join wherever they cross).</summary>
    public void SetWalks(List<List<Vector3>> lines)
    {
        nodes.Clear(); edges.Clear();
        var on = new List<List<int>>();
        for (int i = 0; i < lines.Count; i++) { on.Add(new List<int>()); on[i].Add(Node(lines[i][0])); on[i].Add(Node(lines[i][lines[i].Count - 1])); }
        for (int i = 0; i < lines.Count; i++)
            for (int j = i + 1; j < lines.Count; j++)
                if (Cross(lines[i][0], lines[i][lines[i].Count - 1], lines[j][0], lines[j][lines[j].Count - 1], out var p)) { int n = Node(p); on[i].Add(n); on[j].Add(n); }
        for (int i = 0; i < lines.Count; i++)
        {
            Vector3 a = lines[i][0]; on[i].Sort((x, y) => (nodes[x] - a).sqrMagnitude.CompareTo((nodes[y] - a).sqrMagnitude));
            for (int k = 1; k < on[i].Count; k++) Link(on[i][k - 1], on[i][k]);
        }
    }

    private int Node(Vector3 p)
    {
        for (int i = 0; i < nodes.Count; i++) if ((nodes[i] - p).sqrMagnitude < 0.04f) return i;
        nodes.Add(p); edges.Add(new List<int>()); return nodes.Count - 1;
    }
    private void Link(int a, int b) { if (a == b) return; if (!edges[a].Contains(b)) edges[a].Add(b); if (!edges[b].Contains(a)) edges[b].Add(a); }

    private static bool Cross(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out Vector3 at)
    {
        at = a; float rx = b.x - a.x, rz = b.z - a.z, sx = d.x - c.x, sz = d.z - c.z, den = rx * sz - rz * sx;
        if (Mathf.Abs(den) < 1e-4f) return false;
        float t = ((c.x - a.x) * sz - (c.z - a.z) * sx) / den, u = ((c.x - a.x) * rz - (c.z - a.z) * rx) / den;
        if (t < 0f || t > 1f || u < 0f || u > 1f) return false;
        at = a + (b - a) * t; return true;
    }

    /// <summary>A place people go to: joined to the nearest point of the walkways.</summary>
    public int AddPlace(Vector3 p, float yaw, bool inside, bool sit)
    {
        int ba = 0, bb = 0; float best = float.MaxValue; Vector3 at = p;
        for (int a = 0; a < nodes.Count; a++)
            foreach (int b in edges[a])
            {
                if (b < a) continue;
                float d = WorldShape.Seg(p, nodes[a], nodes[b], out float t);
                if (d < best) { best = d; ba = a; bb = b; at = Vector3.Lerp(nodes[a], nodes[b], t); }
            }
        int n = Node(at);
        if (n != ba && n != bb) { edges[ba].Remove(bb); edges[bb].Remove(ba); Link(ba, n); Link(n, bb); }
        Places.Add(new Place { p = p, yaw = yaw, inside = inside, sit = sit, node = n });
        return Places.Count - 1;
    }

    private readonly List<int> open = new List<int>();
    private float[] dist = new float[0]; private int[] prev = new int[0];

    /// <summary>Way along the walkways from a position to a place (empty = unreachable).</summary>
    public bool Route(Vector3 from, int fromNode, int place, List<Vector3> path)
    {
        path.Clear(); var pl = Places[place];
        if (dist.Length < nodes.Count) { dist = new float[nodes.Count]; prev = new int[nodes.Count]; }
        for (int i = 0; i < nodes.Count; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        dist[fromNode] = 0f; open.Clear(); open.Add(fromNode);
        while (open.Count > 0)
        {
            int k = 0; for (int i = 1; i < open.Count; i++) if (dist[open[i]] < dist[open[k]]) k = i;
            int n = open[k]; open.RemoveAt(k); if (n == pl.node) break;
            foreach (int e in edges[n]) { float d = dist[n] + (nodes[e] - nodes[n]).magnitude; if (d < dist[e] - 1e-4f) { dist[e] = d; prev[e] = n; if (!open.Contains(e)) open.Add(e); } }
        }
        if (dist[pl.node] == float.MaxValue) return false;
        for (int n = pl.node; n >= 0; n = prev[n]) path.Insert(0, nodes[n]);
        path.Add(pl.p);
        return true;
    }

    private int NearestNode(Vector3 p) { int b = 0; float bd = float.MaxValue; for (int i = 0; i < nodes.Count; i++) { float d = (nodes[i] - p).sqrMagnitude; if (d < bd) { bd = d; b = i; } } return b; }

    // ------------------------------------------------------------------ people

    /// <summary>Fill the town: a worker for every work place, the rest with errands, cafe evenings and strolls.</summary>
    public void Settle(int count, List<int> homes, List<int> works, List<int> errands, List<int> seats, int mosque, int nightOwls = 4)
    {
        rounds = nightOwls > 0 && errands.Count > 2 ? errands : null;
        for (int i = 0; i < count; i++)
        {
            var c = new Citizen { id = i, female = i % 3 == 1, worker = i < works.Count, speed = 1.15f + (float)rnd.NextDouble() * 0.35f };
            int home = homes[(i * 7) % homes.Count], work = c.worker ? works[i] : -1; Func<List<int>, int> any = l => l[rnd.Next(l.Count)];
            int seat = seats.Count > 0 ? seats[i % seats.Count] : any(errands); float j = (float)rnd.NextDouble();
            bool cafe = !c.female && seats.Count > 0 && i % seats.Count == i % 7 % seats.Count && i < seats.Count * 2;
            int pray = mosque >= 0 ? mosque : home; var d = new List<Stop>();
            Action<float, Act, int> at = (h, a, p) => d.Add(new Stop { from = h, act = a, place = p });
            if (c.worker) { at(6f + j, Act.Work, work); at(11.9f + j * 0.2f, Act.Pray, pray); at(12.8f, i % 2 == 0 ? Act.Work : Act.Home, i % 2 == 0 ? work : home); at(15.5f + j * 0.5f, Act.Work, work); at(20.2f + j, cafe ? Act.Cafe : Act.Home, cafe ? seat : home); }
            else if (nightOwls == 0)
            {   // a village: always somebody on the way, to a neighbour, the well, the oven
                for (float h = 6.6f + j; h < 11.4f; h += 0.55f + (float)rnd.NextDouble() * 0.5f) at(h, Act.Errand, any(errands));
                at(11.8f + j * 0.3f, Act.Home, home); for (float h = 15.4f + j * 0.8f; h < 19.2f; h += 0.6f + (float)rnd.NextDouble() * 0.5f) at(h, h > 17f ? Act.Stroll : Act.Errand, any(errands)); at(19.4f + j, Act.Home, home);
            }
            else { at(7f + j * 2f, Act.Errand, any(errands)); at(9.5f + j, Act.Errand, any(errands)); at(11.8f + j * 0.3f, c.female ? Act.Home : Act.Pray, c.female ? home : pray); at(13f + j, i % 3 == 0 ? Act.Errand : Act.Home, i % 3 == 0 ? any(errands) : home); at(15.8f + j, Act.Stroll, any(errands)); at(17.4f + j * 0.4f, Act.Errand, any(errands)); at(19f + j, cafe ? Act.Cafe : Act.Home, cafe ? seat : home); }
            at(i < nightOwls ? 25f : cafe ? 22.3f + j : 21.6f + j, Act.Home, home);     // four of them are still about after midnight
            if (i < nightOwls) d[d.Count - 1] = new Stop { from = 21.4f, act = seats.Count > 0 ? Act.Cafe : Act.Stroll, place = seats.Count > 0 ? seats[i % seats.Count] : any(errands) };
            c.day = d.ToArray();
            for (int k = 0; k < d.Count; k++) if (d[k].from > 10.8f && d[k].from < 15f) d[k] = new Stop { from = Mathf.Max(11.2f, d[k].from - 0.6f), act = c.female ? Act.Home : Act.Pray, place = c.female ? home : pray };
            c.friday = d.ToArray();
            c.at = home; c.pos = Places[home].p; c.Hidden = Places[home].inside;
            People.Add(c);
        }
    }

    public static bool Friday(int day) => day % 7 == 5;
    /// <summary>Are the shops open (closed at night, Friday noon)?</summary>
    public static bool ShopsOpen(int day, float hour) => hour >= 7f && hour < 22f && !(Friday(day) && hour >= 11.2f && hour < 14f);

    private static int Slot(Stop[] d, float hour) { int k = d.Length - 1; for (int i = 0; i < d.Length; i++) if (d[i].from <= hour) k = i; if (hour < d[0].from) k = d.Length - 1; return k; }

    /// <summary>Put everyone where they would be at this hour (the town comes back into view, the player slept, a save was loaded).</summary>
    public void CatchUp(int day, float hour)
    {
        foreach (var c in People)
        {
            var d = Friday(day) ? c.friday : c.day; var s = d[Slot(d, hour)];
            c.stop = s.place; c.stopAct = s.act; c.round = false;
            c.goal = c.at = s.place; c.act = s.act; c.path.Clear(); c.moving = false; Arrive(c, false);
            if (Rounds(c) && c.id % 3 != 0) { Next(c); if (c.moving && c.path.Count > 2) { c.leg = 1 + rnd.Next(c.path.Count - 2); c.pos = c.path[c.leg - 1]; } }   // somebody is on the way already
        }
    }

    private bool Rounds(Citizen c) => rounds != null && (c.act == Act.Errand || c.act == Act.Stroll);
    private void Next(Citizen c)
    {
        int to = c.at; float best = float.MaxValue; c.dwell = 4f;
        for (int i = 0; i < 4; i++)
        {   // the nearest of a few: people do their shopping in one corner
            int r = rounds[rnd.Next(rounds.Count)]; float d = r == c.at ? float.MaxValue : (Places[r].p - c.pos).sqrMagnitude; if (d < best) { best = d; to = r; }
        }
        if (to == c.at || !Route(c.pos, Places[c.at].node, to, c.path)) return;
        c.goal = to; c.leg = 0; c.moving = c.round = true; c.Hidden = c.Sitting = false;
    }

    private void Arrive(Citizen c, bool count)
    {
        c.dwell = 5f + 14f * (float)rnd.NextDouble();
        var p = Places[c.goal]; c.at = c.goal; c.moving = false; c.pos = p.p; if (!p.inside && c.act != Act.Errand) c.pos += Quaternion.Euler(0f, p.yaw, 0f) * new Vector3((c.id % 3 - 1) * 0.55f * (p.sit ? 0f : 1f), 0f, 0f);
        c.yaw = p.yaw; c.Hidden = p.inside; c.Sitting = p.sit; if (count) c.reached++;
    }

    /// <summary>Advance by dt real seconds at a day and hour. hoursPerSecond = how fast the clock runs.</summary>
    public void Step(float dt, int day, float hour)
    {
        foreach (var c in People)
        {
            var d = Friday(day) ? c.friday : c.day; var s = d[Slot(d, hour)];
            if (s.place != c.stop || s.act != c.stopAct)
            {
                if (c.moving && !c.round) c.missed++;
                c.stop = s.place; c.stopAct = s.act; c.round = false;
                c.act = s.act; c.goal = s.place;
                if (c.goal != c.at || c.moving)
                {
                    Vector3 from = c.pos; int n = c.moving && c.leg < c.path.Count ? NearestNode(c.path[c.leg]) : Places[c.at].node;
                    if (Route(from, n, c.goal, c.path)) { c.leg = 0; c.moving = true; c.Hidden = c.Sitting = false; } else Arrive(c, false);
                }
            }
            if (!c.moving && Rounds(c) && (c.dwell -= dt) <= 0f) Next(c);
            if (!c.moving) continue;
            float left = c.speed * (c.round ? 0.95f : 1.12f) * dt;   // an appointment is walked to a little faster than the shops
            while (left > 0f && c.leg < c.path.Count)
            {
                Vector3 to = c.path[c.leg] - c.pos; to.y = 0f; float m = to.magnitude;
                if (m <= left) { c.pos = c.path[c.leg++]; left -= m; c.travelled += m; continue; }
                to /= m; c.pos += to * left; c.travelled += left; c.yaw = Mathf.MoveTowardsAngle(c.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 260f * dt); left = 0f;
            }
            if (c.leg >= c.path.Count) Arrive(c, !c.round);
        }
    }

    public int Outside { get { int n = 0; foreach (var c in People) if (!c.Hidden) n++; return n; } }
}
