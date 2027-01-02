#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Scenarios "walk_into" and "walk_into_delta". The truth is what is DRAWN between knee and head, not the colliders:
/// the real player capsule walks at everything from eight sides and must never get its middle into a drawn cell.
/// Then into people and animals with real keys, and how people and the player move (foot slide, turning, height).
/// </summary>
public partial class SladePlaytest
{
    private IEnumerator WalkIntoBody()
    {
        yield return CloseAll(); Fast(); EventDirector.RandomEventsEnabled = false; var w = OpenWorld.Instance; var cc = Body.GetComponent<CharacterController>(); Vector3 start = Body.position;
        var spots = new List<KeyValuePair<string, Vector4>>(); var farm = w.Layout.Pois[w.Layout.FarmPoi].pos;
        for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) spots.Add(new KeyValuePair<string, Vector4>("farm", new Vector4(farm.x + x * 60f, 0f, farm.z + z * 60f, 45f)));
        foreach (var p in w.Layout.Pois) if (p.kind != PoiKind.Farm) spots.Add(new KeyValuePair<string, Vector4>(p.id, new Vector4(p.pos.x, 0f, p.pos.z, Mathf.Clamp(p.radius + 12f, 30f, 90f))));
        foreach (var s in WorldPlan.Bases(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("base " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var s in WorldPlan.Secrets(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("secret " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var r in w.Layout.Roads) if (!r.inCore && !r.ferry) for (int i = 12; i < r.path.Count; i += Mathf.Max(12, r.path.Count / 3)) spots.Add(new KeyValuePair<string, Vector4>("road " + r.name, new Vector4(r.path[i].x, 0f, r.path[i].z, 55f)));
        var drawn = new HashSet<long>(); var scan = new SolidScan { ground = p => w.TerrainY(p), solid = p => w.WaterDepth(p) > 0.9f, drawn = drawn };
        var text = new StringBuilder(); var kinds = new Dictionary<string, int>(); var tried = new HashSet<string>(); int walks = 0, through = 0, things = 0, shots = 0; float t0 = Time.realtimeSinceStartup;
        foreach (var s in spots)
        {
            if (Time.realtimeSinceStartup - t0 > 2700f) { Note("out of time at " + s.Key); break; }
            Vector3 c = new Vector3(s.Value.x, 0f, s.Value.z); c.y = w.TerrainY(c); Put(c); w.StreamNow(c); yield return Frames(3); yield return Game(0.6f);
            SolidCover.Instance.Now(c, s.Value.w + 6f); int before = scan.misses.Count; ScanAround(scan, c, s.Value.w); Physics.SyncTransforms();
            int bad = 0;
            for (int m = before; m < scan.misses.Count; m++)
            {
                var o = scan.misses[m]; if (o.kind.Contains("/Glint ") || o.kind.StartsWith("Saluki/")) continue; var at = new Vector3(((int)(o.cell >> 32) + 0.5f) * SolidScan.Cell, 0f, ((int)(uint)o.cell + 0.5f) * SolidScan.Cell); at.y = w.TerrainY(at); things++; bool got = false;
                for (int side = 0; side < 8 && !got; side++)
                {
                    Vector3 dir = Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward, from = at - dir * 2.2f; from.y = w.TerrainY(from) + 0.08f;
                    if (Mathf.Abs(from.y - at.y) > 1.2f || o.at.y + o.h < from.y + 0.3f || Drawn(drawn, from) || Physics.CheckCapsule(from + Vector3.up * 0.6f, from + Vector3.up * 1.5f, cc.radius, ~0, QueryTriggerInteraction.Ignore) && !Free(cc, from)) continue;
                    float step = side % 2 == 0 ? 0.15f : 0.4f;   // walking at 30 pictures a second, sprinting at 20
                    cc.enabled = false; Body.position = from; cc.enabled = true; Physics.SyncTransforms(); cc.Move(Vector3.down * 0.1f); if (Flat(Body.position, from) > 0.15f || Drawn(drawn, Body.position)) continue; walks++; Vector3 last = Body.position;   // started inside something: not a fair try
                    for (float gone = 0f; gone < 3.4f; gone += step)
                    {
                        cc.Move(dir * step + Vector3.down * 0.12f); var p = Body.position;
                        if ((Drawn(drawn, p) || Drawn(drawn, Vector3.Lerp(last, p, 0.5f))) && o.at.y + o.h > p.y + 0.2f /* feet above the thing: stepped over, not through */) { got = true; through++; bad++; var k = o.kind; int had; kinds.TryGetValue(k, out had); kinds[k] = had + 1; text.Append(s.Key).Append(": ").Append(o).Append(" walked in from ").Append(side * 45).Append(" at ").Append(V(p)).Append('\n');
                            if (had == 0 && shots < 12) { shots++; cc.enabled = false; Body.position = from; cc.enabled = true; yield return Aim(() => at + Vector3.up * 0.9f, 1.5f, 40); yield return Shot("through_" + shots, 6); } break; }
                        last = p;
                    }
                }
                if (m % 60 == 59) yield return null;
            }
            if (bad > 0) Note(s.Key + ": " + bad + " things walked into");
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "walk_into.txt"), text.ToString());
        Note(spots.Count + " spots, " + things + " drawn things, " + walks + " walks, " + through + " things walked into");
        foreach (var k in kinds.OrderByDescending(k => k.Value).Take(45)) Note(k.Value + " x " + k.Key);
        Note("covers: " + SolidCover.Instance.Boxes + " boxes on " + SolidCover.Instance.Done + " meshes; unreadable: " + string.Join(", ", SolidCover.Instance.Unreadable.Take(20).ToArray()));
        Expect(through == 0 && walks > 500, through + " things can be walked through"); Put(start); yield return Game(1f);
    }

    /// <summary>The player's middle is in a drawn cell.</summary>
    private static bool Drawn(HashSet<long> d, Vector3 p) => d.Contains(((long)Mathf.FloorToInt(p.x / SolidScan.Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / SolidScan.Cell));
    private bool Free(CharacterController cc, Vector3 at)
    {
        int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * 0.6f, at + Vector3.up * 1.5f, cc.radius, solids, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!(solids[i] is TerrainCollider) && solids[i] != cc) return false;
        return true;
    }

    private IEnumerator WalkPeopleBody()
    {
        var w = OpenWorld.Instance; Fast(); var spots = new List<Vector3> { w.Layout.Pois[w.Layout.FarmPoi].pos }; spots.AddRange(w.Layout.Pois.Where(p => p.kind == PoiKind.Neighbour || p.kind == PoiKind.Town).Select(p => p.pos).Take(3));
        int runs = 0, ghosts = 0, unlisted = 0; var bad = new List<string>();
        foreach (var at in spots)
        {
            Put(at); w.StreamNow(at); yield return Game(1.5f); NpcBump.Instance.Rescan();
            var bodies = FindObjectsByType<PersonBody>(FindObjectsSortMode.None).Where(b => Flat(b.transform.position, Body.position) < 70f && !Own(b.transform) && !Seated(b.transform) && b.Skin(0).enabled).Select(b => b.transform)
                .Concat(FindObjectsByType<Actor>(FindObjectsSortMode.None).Where(a => a.Body != null && a.mode != ActorMode.Fly && !Seated(a.transform) && Flat(a.transform.position, Body.position) < 70f).Select(a => a.transform)).ToList();
            var listed = NpcBump.Instance.Targets; if (BodyRoom.Instance != null) BodyRoom.Instance.Look();
            foreach (var t in bodies) { bool ok = false; foreach (var l in listed) if (l != null && t.IsChildOf(l)) { ok = true; break; } if (!ok && !(BodyRoom.Instance != null && BodyRoom.Instance.Knows(t)) && !Underfoot(t)) { unlisted++; if (bad.Count < 14) bad.Add("no room (" + (BodyRoom.Instance == null ? "no BodyRoom" : "not in its list") + (t.GetComponent<PersonBody>() != null ? ", person" : ", actor") + "): " + KindOf(t)); } }
            int n = 0;
            foreach (var t in bodies.OrderBy(x => Flat(x.position, Body.position)))
            {
                if (n >= 7 || t == null) break; var root = t; foreach (var l in listed) if (l != null && t.IsChildOf(l)) root = l;
                if (NpcBump.Radius(root.gameObject) < BodyRoom.Small || Underfoot(root)) continue;
                Vector3 d = Quaternion.Euler(0f, n * 97f, 0f) * Vector3.forward; Vector3 from = root.position - d * 1.8f; if (!StuckRescue.Clear(from, 0.5f)) continue;
                Put(from); Vector3 look = root.position - Body.position; look.y = 0f; Body.rotation = Quaternion.LookRotation(look); n++; runs++; Hold(Key.W, true); float near = 9f, began = Time.time;
                while (Time.time - began < 0.8f && root != null) { Vector3 to = root.position - Body.position; to.y = 0f; if (to.sqrMagnitude > 0.04f) Body.rotation = Quaternion.LookRotation(to); near = Mathf.Min(near, to.magnitude); yield return null; }
                Hold(Key.W, false); if (near < 0.45f) { ghosts++; if (bad.Count < 14) bad.Add(KindOf(t) + " " + near.ToString("F2") + " m"); if (ghosts < 3) yield return Shot("in_person_" + ghosts); }
                yield return Game(0.3f);
            }
        }
        Note(runs + " walks into people and animals, " + ghosts + " got inside, " + unlisted + " take no room: " + string.Join("; ", bad.ToArray()));
        Expect(ghosts == 0 && unlisted == 0 && runs > 8, ghosts + " of " + runs + " walked inside, " + unlisted + " take no room");
    }

    /// <summary>A driver in a car takes no room of their own: the car does.</summary>
    private static bool Seated(Transform t) => t.GetComponentInParent<Vehicle>() != null || t.GetComponentInParent<TrafficVehicle>() != null || t.GetComponentInParent<TownCar>() != null;

    /// <summary>Pets and hens run between the feet: meant to be passable.</summary>
    private static bool Underfoot(Transform t) { var a = t.GetComponentInParent<Actor>(); return a != null && (a.IsPet || a.Body != null && a.Body.Species.radius < 0.25f); }

    // ---- how they move: how far a standing foot slides, how fast a body turns, how far the lowest foot is off the ground
    private class Mover { public Transform root, body, l, r; public Vector3 lp, rp, at; public float yaw, ly, ry; public float slide, travelled, turn, high, low; public int samples; }
    private static Mover Track(Transform root, PersonBody p) { var a = p.GetComponent<Animation>(); if (a != null) a.cullingType = AnimationCullingType.AlwaysAnimate; return new Mover { root = root, body = p.transform, l = p.Bone("LeftFoot"), r = p.Bone("RightFoot") }; }   // off screen the legs would not move at all
    private void Sample(Mover m, float dt, bool first)
    {
        if (m.l == null || m.r == null || m.root == null) return; Vector3 l = m.l.position, r = m.r.position; float yaw = m.body.eulerAngles.y, g = Build.GroundNear(m.root.position + Vector3.up).y;
        if (!first)
        {
            float moved = Flat(m.root.position, m.at); m.travelled += moved; m.turn = Mathf.Max(m.turn, Mathf.Abs(Mathf.DeltaAngle(m.yaw, yaw)) / dt);
            // the planted foot is the lower one, and it did not rise: whatever it moved over the ground is slide
            bool left = l.y < r.y; Vector3 now = left ? l : r, was = left ? m.lp : m.rp; if (moved > 0.01f && Mathf.Abs(now.y - was.y) < 0.012f) { m.slide += Flat(now, was); m.samples++; }
            float off = Mathf.Min(l.y, r.y) - g; m.high = Mathf.Max(m.high, off); m.low = Mathf.Min(m.low, off);
        }
        m.lp = l; m.rp = r; m.at = m.root.position; m.yaw = yaw;
    }
    private static string Report(Mover m) => "slide " + (m.samples > 0 ? m.slide * 100f / m.samples : 0f).ToString("F1") + " cm a picture over " + m.travelled.ToString("F1") + " m, turn " + m.turn.ToString("F0") + " deg/s, foot " + m.low.ToString("F2") + " to " + m.high.ToString("F2") + " m";

    private IEnumerator MovesBody()
    {
        var w = OpenWorld.Instance; var home = w.Layout.Pois[w.Layout.FarmPoi].pos; Put(home); w.StreamNow(home); ThirdPersonView.SetMode(true); yield return Game(1f); Pace(1f / 30f, 1);
        Note("clip speeds for a grown body, leg lengths a second: " + string.Join(", ", new[] { "walk", "run", "sprint" }.Select(n => n + " " + PeopleData.GroundSpeed(n).ToString("F2")).ToArray()));
        var view = ThirdPersonView.Instance; var me = view.Model != null ? People.BodyOf(view.Model) : null; Need(me != null, "no player body in third person");
        var legs = new[] { new[] { Key.W }, new[] { Key.W, Key.LeftShift }, new[] { Key.A }, new[] { Key.S }, new[] { Key.D } }; var names = new[] { "walk", "sprint", "left", "back", "right" };
        var clear = home; for (int i = 0; i < 40; i++) { var q = home + Quaternion.Euler(0f, i * 61f, 0f) * Vector3.forward * (6f + i); if (StuckRescue.Clear(q, 4f)) { clear = q; break; } }
        int pictures = 0;
        for (int i = 0; i < legs.Length; i++)
        {
            Put(clear); yield return Game(0.4f); var m = Track(Body, me); foreach (var k in legs[i]) Hold(k, true); float began = Time.time; bool first = true; int f = 0;
            while (Time.time - began < 1.2f) { yield return null; Sample(m, Time.deltaTime, first); first = false; if ((i == 0 || i == 2) && ++f % 6 == 0 && pictures < 12) { pictures++; yield return Shot("move_" + names[i] + "_" + f, 0, false); first = true; } }
            foreach (var k in legs[i]) Hold(k, false); Note("player " + names[i] + ": " + Report(m));
        }
        ThirdPersonView.SetMode(false);
        // villagers on their way
        var village = w.Layout.Pois.First(p => p.kind == PoiKind.Neighbour || p.kind == PoiKind.Town).pos; Put(village); w.StreamNow(village); yield return Game(2f);
        var folk = FindObjectsByType<PersonBody>(FindObjectsSortMode.None).Where(b => !Own(b.transform) && Flat(b.transform.position, Body.position) < 60f && b.GetComponentInParent<Actor>() != null).Take(12).Select(b => Track(b.GetComponentInParent<Actor>().transform, b)).ToList();
        float t1 = Time.time; bool one = true; while (Time.time - t1 < 8f) { yield return null; foreach (var m in folk) Sample(m, Time.deltaTime, one); one = false; }
        foreach (var m in folk.Where(m => m.travelled > 0.5f)) Note("villager: " + Report(m));
        var walker1 = folk.OrderByDescending(m => m.travelled).FirstOrDefault();
        if (walker1 != null && walker1.root != null) for (int i = 0; i < 6; i++) { var p = walker1.root.position; Put(p + walker1.root.right * 3.5f); yield return Aim(() => walker1.root.position + Vector3.up, 2f, 20); yield return Shot("villager_" + i, 2, false); yield return Game(0.35f); }
        Fast();
    }
}
#endif
