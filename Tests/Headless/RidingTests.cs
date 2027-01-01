// Riding, measured on the real meshes: skins rider and animal at walk, trot and gallop and looks how deep the legs and the robe are in the
// animal's body, whether each fist has its rein and whether getting on and off jumps. MAZRAA_ONLY=Riding runs it alone;
// MAZRAA_RIDE_DUMP=folder also writes the posed meshes (.obj like lines) for pictures.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class RidingTests
{
    class Beast { public string id; public GameObject go; public AnimalBody body; public Transform[] bones; public Vector3[] v, heads; public Quaternion[] rest; public int[] t, wi; public float[] w; public bool[] trunk; }
    static Beast Make(string id)
    {
        var j = (JObject)JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FakeEngine.ResourcesRoot, "../../Tests/Headless/RideMeshes.json")))[id]; var b = new Beast { id = id, go = new GameObject("Ride test " + id) };
        var tilt = new GameObject("Slope").transform; tilt.SetParent(b.go.transform, false); Dictionary<string, Vector3> rest; var map = AnimalRigs.Build(AnimalRigs.Json(id), tilt, out rest);
        b.body = b.go.AddComponent<AnimalBody>(); foreach (var p in new[] { ("Species", (object)AnimalSpecies.Get(id)), ("Pose", new AnimalPoser(tilt, AnimalSpecies.Get(id), 3)), ("Level", 0) }) typeof(AnimalBody).GetProperty(p.Item1).GetSetMethod(true).Invoke(b.body, new[] { p.Item2 });
        var names = j["bones"].Select(x => ((string)x)).ToArray(); b.bones = names.Select(n => map.ContainsKey(n) ? map[n] : map["body"]).ToArray(); b.heads = names.Select(n => rest.ContainsKey(n) ? rest[n] : rest["body"]).ToArray(); b.rest = b.bones.Select(x => x.rotation).ToArray();
        var f = j["v"].Select(x => (float)x).ToArray(); b.v = Enumerable.Range(0, f.Length / 3).Select(i => new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2])).ToArray(); b.t = j["t"].Select(x => (int)x).ToArray(); b.wi = j["i"].Select(x => (int)x).ToArray(); b.w = j["w"].Select(x => (float)x).ToArray();
        var limb = names.Select(n => n.StartsWith("foreM") || n.StartsWith("foreL") || n.StartsWith("foreH") || n.StartsWith("hindM") || n.StartsWith("hindL") || n.StartsWith("hindH") || n.StartsWith("ear") || n.StartsWith("tail")).ToArray();
        b.trunk = Enumerable.Range(0, b.t.Length / 3).Select(i => !Enumerable.Range(0, 3).Any(c => limb[b.wi[b.t[i * 3 + c] * 4]])).ToArray(); return b;
    }
    static Vector3[] Skin(Beast b)
    {
        var r = b.bones.Select((x, i) => x.rotation * Quaternion.Inverse(b.rest[i])).ToArray(); var p = b.bones.Select(x => x.position).ToArray();
        return b.v.Select((q, i) => { Vector3 s = Vector3.zero; for (int k = 0; k < 4; k++) if (b.w[i * 4 + k] > 0f) { int o = b.wi[i * 4 + k]; s += (p[o] + r[o] * (q - b.heads[o])) * b.w[i * 4 + k]; } return s; }).ToArray();
    }
    static Vector3[] Skin(PersonBody p, Mesh m)
    {
        var j = p.Data.joints; var r = p.Bones.Select(x => x.rotation).ToArray(); var at = p.Bones.Select(x => x.position).ToArray(); float s = p.transform.lossyScale.y;
        return m.vertices.Select((q, i) => { var w = m.boneWeights[i]; Func<int, Vector3> one = b => at[b] + r[b] * ((q - j[b]) * s); return one(w.boneIndex0) * w.weight0 + one(w.boneIndex1) * w.weight1 + one(w.boneIndex2) * w.weight2 + one(w.boneIndex3) * w.weight3; }).ToArray();
    }
    /// <summary>How deep a point lies in the trunk: 0 outside. Inside = the ray up crosses the skin an odd number of times.</summary>
    static float Depth(Vector3 q, Vector3[] v, Beast b)
    {
        int above = 0; float near = 9f;
        for (int i = 0; i < b.trunk.Length; i++)
        {
            Vector3 a = v[b.t[i * 3]], c = v[b.t[i * 3 + 1]], d = v[b.t[i * 3 + 2]];
            float x0 = Mathf.Min(a.x, Mathf.Min(c.x, d.x)), x1 = Mathf.Max(a.x, Mathf.Max(c.x, d.x)), z0 = Mathf.Min(a.z, Mathf.Min(c.z, d.z)), z1 = Mathf.Max(a.z, Mathf.Max(c.z, d.z));
            if (q.x >= x0 && q.x <= x1 && q.z >= z0 && q.z <= z1)
            {
                float e = (c.z - d.z) * (a.x - d.x) + (d.x - c.x) * (a.z - d.z); if (Mathf.Abs(e) > 1e-10f) { float l = ((c.z - d.z) * (q.x - d.x) + (d.x - c.x) * (q.z - d.z)) / e, m = ((d.z - a.z) * (q.x - d.x) + (a.x - d.x) * (q.z - d.z)) / e; if (l >= 0f && m >= 0f && l + m <= 1f && l * a.y + m * c.y + (1f - l - m) * d.y > q.y) above++; }
            }
            if (!b.trunk[i] || q.x < x0 - 0.1f || q.x > x1 + 0.1f || q.z < z0 - 0.1f || q.z > z1 + 0.1f) continue;
            near = Mathf.Min(near, (Closest(q, a, c, d) - q).magnitude);
        }
        return above % 2 == 1 && near < 8f ? near : 0f;
    }
    static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0f && d4 <= d3) return b; float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0f && d5 <= d6) return c; float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4; if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6)); float k = 1f / (va + vb + vc); return a + ab * (vb * k) + ac * (vc * k);
    }
    static PersonLook Dress(string what)
    {
        switch (what)
        {
            case "thobe": { var l = PersonLook.Base("man_young"); l.Wear(Outfit.Thobe, Appearance.ThobeColors[0], Appearance.ShemaghColors[0]); l.Beard(2); return l; }
            case "galabeya": { var l = PersonLook.Base("man_stout"); l.Wear(Outfit.Galabeya, NpcWardrobe.GalabeyaColors[0], NpcWardrobe.EmmaColors[0]); l.Beard(1); return l; }
            case "abaya": { var l = PersonLook.Base("woman_young"); l.Wear(Outfit.Abaya, Appearance.AbayaColors[0], Appearance.ScarfColors[0]); return l; }
            case "order": { var l = PersonLook.Base("man_slim"); l.Wear(Outfit.Thobe, Appearance.ThobeColors[0], Appearance.ShemaghColors[0]); l.Beard(3); return l; }
            case "bisht": return PersonLook.Regional(false, false, 4, "sheikh");
            case "boy": return PersonLook.Regional(true, false, 2, "child");
            default: { var l = PersonLook.Base("man_tall"); l.WearWork(0, false); return l; }
        }
    }

    public static void Run()
    {
        Console.WriteLine("Riding: legs, robe, reins on horse, camel and donkey"); if (!PeopleData.Load()) { T.Check("Riding: people data", false); return; }
        string dump = Environment.GetEnvironmentVariable("MAZRAA_RIDE_DUMP");
        // "order": this outfit was first worn by somebody who lists its parts the other way round, so the shared mesh has another order
        var other = Dress("order"); other.parts.Reverse(); var first = People.Meshes(other); T.Check("Riding: looks with the same parts share one mesh", ReferenceEquals(first, People.Meshes(Dress("order"))));
        foreach (string id in new[] { "horse", "camel", "donkey" })
        {
            var b = Make(id); var rig = RideRig.On(b.body); T.Check("Riding: " + id + " wears a saddle and a bridle", rig != null); if (rig == null) continue;
            foreach (string who in new[] { "thobe", "galabeya", "suit", "abaya", "bisht", "boy", "order" })
            {
                var holder = new GameObject("Rider " + who); var pg = new GameObject("Body"); pg.transform.SetParent(holder.transform, false); var p = pg.AddComponent<PersonBody>(); p.Wear(Dress(who)); holder.transform.position = new Vector3(-0.9f, 0f, 0f);
                rig.Seat(p, true); float legs = 0f, cloth = 0f, hand = 0f, knee = 0f, trot = 0.95f * Mathf.Sqrt(9.81f * b.body.Pose.LegLength); string where = "", hang = "";
                foreach (float speed in new[] { 0f, b.body.Species.walk, trot, b.body.Species.run })
                {
                    var q = b.body.Pose; q.Speed = speed; q.LookYaw = speed == 0f ? 25f : 0f; q.Turn = speed == b.body.Species.walk ? 60f : 0f; for (int i = 0; i < 90; i++) { q.Tick(1f / 60f); rig.Tick(1f / 60f); }
                    for (int f = 0; f < 4; f++)
                    {
                        for (int i = 0; i < 9; i++) { q.Tick(1f / 60f); rig.Tick(1f / 60f); }
                        var av = Skin(b); var m = p.Skin(0).sharedMesh; var pv = Skin(p, m); var bw = m.boneWeights;
                        for (int i = 0; i < pv.Length; i += dump != null ? 5 : 3)
                        {
                            var w = bw[i]; float leg = 0f; foreach (var kv in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) }) if (kv.Item1 >= 18 && kv.Item1 < 26) leg += kv.Item2;
                            if (pv[i].y > rig.World(rig.At(0)).y + 0.05f) continue; float d = Depth(pv[i], av, b); if (leg > 0.5f) { if (d > legs) { legs = d; where = "vertex " + i + " bone " + w.boneIndex0 + " at " + speed.ToString("F1"); } } else if (d > cloth) { cloth = d; hang = " at " + rig.Rest(pv[i]) + " speed " + speed.ToString("F1") + " weights " + w.boneIndex0 + " " + w.weight0.ToString("F2"); }
                        }
                        for (int s = 0; s < 2; s++)
                        {   // the closed hand itself: middle of the skinned finger and hand points
                            int hb = s == 0 ? 9 : 15; Vector3 mid = Vector3.zero; int n = 0; for (int i = 0; i < pv.Length; i++) if ((bw[i].boneIndex0 == hb + 1 || bw[i].boneIndex0 == hb) && bw[i].weight0 > 0.7f) { mid += pv[i]; n++; } mid /= Mathf.Max(1, n);
                            hand = Mathf.Max(hand, (rig.ReinEnd(s) - mid).magnitude);
                        }
                        Vector3 th = p.Bones[23].position - p.Bones[22].position, sh = p.Bones[24].position - p.Bones[23].position; knee = Mathf.Max(knee, Vector3.Angle(th, sh));
                        if (dump != null && f == 1) Dump(dump + "/" + id + "_" + who + "_" + (speed == 0f ? "stand" : speed == trot ? "trot" : speed == b.body.Species.run ? "gallop" : "walk") + ".txt", b, av, p, m, pv);
                    }
                }
                T.Check("Riding: " + who + " on the " + id + ": legs beside the body, never in it (2 cm)", legs < 0.02f, (legs * 100f).ToString("F1") + " cm " + where);
                T.Check("Riding: " + who + " on the " + id + ": robe lies over the back (3 cm)", cloth < 0.03f, (cloth * 100f).ToString("F1") + " cm" + hang);
                T.Check("Riding: " + who + " on the " + id + ": both fists hold a rein (3 cm), knees bent", hand < 0.03f && knee > 25f && knee < 125f, (hand * 100f).ToString("F1") + " cm, knee " + knee.ToString("F0"));
                if (dump != null) Console.WriteLine("    hip " + rig.At(22) + " knee " + rig.At(23) + " ankle " + rig.At(24) + " room " + rig.Room.ToString("F3"));
                rig.Let(); T.Check("Riding: " + who + " gets the walking clothes back", ReferenceEquals(p.Skin(0).sharedMesh, People.Meshes(p.Look).lods[0]) && p.transform.localPosition.magnitude < 0.001f);
                if (who == "thobe")
                {   // on and off without a jump
                    float worst = 0f; b.body.Pose.Speed = 0f; b.body.Pose.Turn = 0f; for (int i = 0; i < 90; i++) b.body.Pose.Tick(1f / 60f); Vector3 last = p.transform.position + Vector3.up; rig.Seat(p, false); worst = (p.Bones[0].position - last).magnitude; last = p.Bones[0].position;
                    for (int i = 0; i < 70; i++) { rig.Tick(1f / 60f); worst = Mathf.Max(worst, (p.Bones[0].position - last).magnitude); last = p.Bones[0].position; } bool up = rig.Seated >= 1f; rig.Leave(new Vector3(-0.9f, 0f, 0f), Quaternion.identity);
                    for (int i = 0; i < 70 && rig.Rider != null; i++) { rig.Tick(1f / 60f); worst = Mathf.Max(worst, (p.Bones[0].position - last).magnitude); last = p.Bones[0].position; }
                    T.Check("Riding: on and off the " + id + " without a jump (12 cm a frame)", up && rig.Rider == null && worst < 0.12f, (worst * 100f).ToString("F1") + " cm");
                }
                UnityEngine.Object.Destroy(holder);
            }
            Slopes(b, rig);
            UnityEngine.Object.Destroy(b.go);
        }
    }

    /// <summary>Over a dune with a sharp crest, along and across: hooves on the sand, rider in the saddle and tilted with it.</summary>
    static void Slopes(Beast b, RideRig rig)
    {
        typeof(AnimalBody).GetField("tilt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(b.body, b.go.transform.GetChild(0)); var q = b.body.Pose; var root = b.go.transform; var tilt = root.GetChild(0);
        var pg = new GameObject("Body"); var p = pg.AddComponent<PersonBody>(); p.Wear(Dress("thobe")); q.Speed = 0f; q.Turn = 0f; q.LookYaw = 0f; for (int i = 0; i < 120; i++) q.Tick(1f / 60f); rig.Seat(p, true);
        var rest = Enumerable.Range(0, 4).Select(i => q.Foot(i, tilt).y).ToArray(); var before = Physics.GroundFn; float air = 0f, dig = 0f, stand = 0f, seat = 0f, jump = 0f, most = 0f, rider = 0f, rein = 0f; string at = "";
        Physics.GroundFn = (x, z) => 2.2f - 0.5f * Mathf.Sqrt(z * z + 0.16f) + 0.18f * x;      // 27 degrees up, 27 degrees down, 10 degrees across
        try
        {
            foreach (float speed in new[] { 0f, b.body.Species.walk, b.body.Species.run })
            {
                q.Speed = speed; float z = -3.5f, was = float.NaN; int n = 0;
                while (z < 3.5f)
                {
                    root.position = new Vector3(0f, Physics.GroundFn(0f, z), z); for (int k = 0; k < (speed == 0f ? 40 : 1); k++) { b.body.Stand(1f / 60f); q.Tick(1f / 60f); rig.Tick(1f / 60f); }
                    if (n++ > 30 || speed == 0f)
                    {
                        float low = 9f, deep = 9f; for (int i = 0; i < 4; i++) { Vector3 f = tilt.TransformPoint(q.Foot(i, tilt)); float c = f.y - Physics.GroundFn(f.x, f.z) - rest[i]; low = Mathf.Min(low, Mathf.Abs(c)); deep = Mathf.Min(deep, c); if (speed == 0f) stand = Mathf.Max(stand, Mathf.Abs(c)); }
                        if (low > air) { air = low; at = speed.ToString("F1") + " m/s at z " + z.ToString("F2"); } dig = Mathf.Max(dig, -deep); most = Mathf.Max(most, Mathf.Abs(b.body.SlopeNow)); seat = Mathf.Max(seat, (p.Bones[0].position - rig.World(rig.At(0))).magnitude);
                        rider = Mathf.Max(rider, Vector3.Angle(p.Bones[2].rotation * Vector3.up, Vector3.up)); for (int s = 0; s < 2; s++) rein = Mathf.Max(rein, (rig.ReinEnd(s) - rig.Grip(s)).magnitude); if (speed > 0f && !float.IsNaN(was)) jump = Mathf.Max(jump, Mathf.Abs(b.body.SlopeNow - was)); was = b.body.SlopeNow;
                    }
                    z += speed == 0f ? 0.25f : speed / 60f;
                }
            }
        }
        finally { Physics.GroundFn = before; }
        T.Check("Riding: " + b.id + " on a dune crest: standing hooves on the sand (6 cm)", stand < 0.06f, (stand * 100f).ToString("F1") + " cm");
        T.Check("Riding: " + b.id + " over the crest at walk and gallop: the hooves follow the sand (12 cm in the leap), none deep in it (6 cm)", air < 0.12f && dig < 0.06f, (air * 100f).ToString("F1") + " " + at + ", dig " + (dig * 100f).ToString("F1"));
        T.Check("Riding: " + b.id + " pitches with the slope, smoothly (4 degrees a frame)", most > 18f && most <= AnimalBody.MaxSlope + 0.1f && jump < 4.5f, most.ToString("F1") + ", " + jump.ToString("F1"));
        T.Check("Riding: rider on the sloping " + b.id + " stays in the saddle, leans with it, reins in hand", seat < 0.01f && rider > 8f && rider < 45f && rein < 0.03f, (seat * 100f).ToString("F1") + " cm, " + rider.ToString("F0") + " degrees, rein " + (rein * 100f).ToString("F1"));
        for (int i = 0; i < 4; i++) q.Uneven[i] = 0f; tilt.localPosition = Vector3.zero; tilt.localRotation = Quaternion.identity; rig.Let(); UnityEngine.Object.Destroy(pg);
    }

    static void Dump(string file, Beast b, Vector3[] av, PersonBody p, Mesh m, Vector3[] pv)
    {
        var o = new System.IO.StreamWriter(file); Func<Vector3, string> V = v => v.x.ToString("F4") + " " + v.y.ToString("F4") + " " + v.z.ToString("F4"); Func<Color, string> C = c => c.r.ToString("F3") + " " + c.g.ToString("F3") + " " + c.b.ToString("F3");
        Action<string, string, IEnumerable<Vector3>, int[]> put = (n, c, v, t) => { var l = v.ToList(); o.WriteLine("mesh " + n + " " + c + " " + l.Count + " " + t.Length / 3); foreach (var q in l) o.WriteLine(V(q)); for (int i = 0; i + 2 < t.Length; i += 3) o.WriteLine(t[i] + " " + t[i + 1] + " " + t[i + 2]); };
        put("animal", b.id == "horse" ? "0.35 0.16 0.08" : b.id == "camel" ? "0.70 0.50 0.30" : "0.42 0.38 0.34", av, b.t);
        var mats = p.Skin(0).sharedMaterials; for (int s = 0; s < m.subMeshCount; s++) { var c = mats[s].color; if (mats[s].name == "people_skin") c = new Color(0.7f, 0.48f, 0.35f); else if (mats[s].name == "people_hair") c = new Color(0.08f, 0.06f, 0.05f); else if (mats[s].name == "people_cloth_b") c = new Color(0.55f, 0.35f, 0.30f); put("person" + s, C(c), pv, m.GetTriangles(s)); }
        foreach (var f in b.go.GetComponentsInChildren<MeshFilter>(true)) { var r = f.GetComponent<MeshRenderer>(); if (r == null || f.sharedMesh == null) continue; var w = f.sharedMesh.vertices.Select(q => f.transform.TransformPoint(q)).ToList(); for (int s = 0; s < f.sharedMesh.subMeshCount; s++) put(f.name.Replace(' ', '_') + s, C((r.sharedMaterials != null && s < r.sharedMaterials.Length ? r.sharedMaterials[s] : r.sharedMaterial).color), w, f.sharedMesh.GetTriangles(s)); }
        o.Dispose();
    }
}
