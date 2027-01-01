#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario vehicles, first step: the truck and then the tractor drive a real road with the keys only, and the drive
/// is measured: camera jitter, worst frame, times it stood stuck, distance from the line it should keep.</summary>
public partial class SladePlaytest
{
    private IEnumerator RouteBody(Vehicle v, float cruise)
    {
        yield return CloseAll(); var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt && v != null, "no open world");
        var line = Route(ow, DeliveryZone.LoadingBay.transform.position, 320f); Need(line.Count > 20, "no road long enough");
        string n = Clean(v.name); Vector3 first = line[1] - line[0];
        v.RescueTo(ow.OnGround(line[0]), Mathf.Atan2(first.x, first.z) * Mathf.Rad2Deg); yield return Game(1f);
        yield return Use(v, n); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the " + n); if (CutsceneDirector.Busy) yield return Film("vehicle_" + n);
        yield return Game(1f); Pace(1f / 60f, 20);
        int at = 0, frames = 0, stuckN = 0, shot = 0, jerks = 0, fresh = 60, counted = 0, worstAt = 0, hits = v.ImpactCount; float t0 = Time.time, slowSince = -1f, off = 0f, offMax = 0f, jit = 0f, jitMax = 0f, top = 0f, driven = 0f;
        var cam = v.CameraRig.transform; Vector3 p1 = cam.position, p2 = p1, was = v.transform.position;
        while (Time.time - t0 < 90f && Vehicle.Current == v)
        {
            Vector3 p = v.transform.position; p.y = 0f;
            while (at < line.Count - 1 && Flat(line[at + 1], p) <= Flat(line[at], p)) at++;
            if (at >= line.Count - 3) break;
            int ahead = at; float look = 4f + Mathf.Abs(v.Speed) * 0.6f; while (ahead < line.Count - 1 && Flat(line[ahead], p) < look) ahead++;
            Vector3 to = line[ahead] - p; to.y = 0f; float err = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), to, Vector3.up);
            int far = Mathf.Min(line.Count - 1, ahead + 8); float bend = Vector3.Angle(line[ahead] - line[at], line[far] - line[ahead]);
            float want = bend > 35f || Mathf.Abs(err) > 30f ? 4f : cruise;
            Hold(Key.D, err > 2.5f); Hold(Key.A, err < -2.5f); Hold(Key.W, v.Speed < want); Hold(Key.Space, v.Speed > want + 2.5f);
            yield return null;
            frames++; top = Mathf.Max(top, v.Speed); driven += Flat(was, v.transform.position); was = v.transform.position;
            float d = float.MaxValue, part; for (int i = Mathf.Max(0, at - 2); i < Mathf.Min(line.Count - 1, at + 3); i++) d = Mathf.Min(d, WorldShape.Seg(Level(v.transform.position), line[i], line[i + 1], out part));
            off += d; offMax = Mathf.Max(offMax, d);
            Vector3 q = cam.position; float j = (q - p1 * 2f + p2).magnitude; p2 = p1; p1 = q; if (fresh > 0) fresh--; else { jit += j; counted++; if (j > jitMax) { jitMax = j; worstAt = frames; } if (j > 0.05f) jerks++; }
            if (Mathf.Abs(v.Speed) > 1f) slowSince = -1f; else if (slowSince < 0f) slowSince = Time.time;
            else if (Time.time - slowSince > 3f)
            {
                stuckN++; StuckAt(v.transform.position, "route, last obstacle " + (v.LastObstacle != null ? PathOf(v.LastObstacle.transform) : "none")); if (stuckN > 3) break;
                ReleaseAll(); Hold(Key.S, true); yield return Game(2f); ReleaseAll(); slowSince = -1f; fresh = 3;
            }
            if (driven > 70f * (shot + 1)) { yield return Shot("route_" + n + "_" + shot++, 3); Pace(1f / 60f, 20); p1 = p2 = cam.position; fresh = 3; }
        }
        ReleaseAll(); Hold(Key.Space, true); yield return Game(2f); ReleaseAll(); yield return Shot("route_" + n + "_end", 3);
        Smooth s; smooth.TryGetValue(step, out s);
        Note("route " + n + ": " + driven.ToString("F0") + " m in " + (Time.time - t0).ToString("F0") + " s, top " + (top * 3.6f).ToString("F0") + " km/h, off the line " + (off / Mathf.Max(1, frames)).ToString("F2") + " m mean " + offMax.ToString("F2") + " m most, camera jitter " + (jit * 1000f / Mathf.Max(1, counted)).ToString("F1") + " mm mean " + (jitMax * 1000f).ToString("F0") + " mm most (" + jerks + " frames over 5 cm, most at frame " + worstAt + " of " + frames + "), stuck " + stuckN + ", impacts " + (v.ImpactCount - hits) + ", worst frame " + (s != null ? s.worstMs.ToString("F0") : "-") + " ms");
        Expect(driven > 150f, n + " got only " + driven.ToString("F0") + " m along the road"); Expect(offMax < 5f, n + " left the line by " + offMax.ToString("F1") + " m"); Expect(stuckN == 0, n + " stood stuck " + stuckN + " times");
        yield return Press(Key.E); yield return Game(1f);
    }

    private static Vector3 Level(Vector3 p) { p.y = 0f; return p; }

    /// <summary>The road from the farm outwards: pieces joined end to end, a point every 2 m, in the right-hand lane.</summary>
    private static List<Vector3> Route(OpenWorld w, Vector3 from, float length)
    {
        var used = new HashSet<WorldRoad>(); var mid = new List<Vector3>(); Vector3 end = Level(from), heading = Vector3.zero; float sum = 0f, width = 6f;
        while (sum < length)
        {
            WorldRoad best = null; bool flip = false; float score = mid.Count == 0 ? 200f : 6f;
            foreach (var r in w.Layout.Roads)
            {
                if (r.ferry || used.Contains(r) || r.path.Count < 2) continue;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 a = Level(r.path[k == 0 ? 0 : r.path.Count - 1]), b = Level(r.path[k == 0 ? 1 : r.path.Count - 2]);
                    float s = Vector3.Distance(a, end); if (mid.Count > 0) { if (s > 5f) continue; s = Vector3.Angle(heading, b - a) / 30f; }
                    if (s < score) { score = s; best = r; flip = k == 1; }
                }
            }
            if (best == null) break;
            used.Add(best); width = best.width;
            for (int i = 0; i < best.path.Count; i++)
            {
                Vector3 q = Level(best.path[flip ? best.path.Count - 1 - i : i]);
                if (mid.Count == 0) { mid.Add(q); continue; }
                Vector3 last = mid[mid.Count - 1]; float d = Vector3.Distance(last, q); if (d < 0.5f) continue;
                for (float t = 2f; t < d; t += 2f) mid.Add(Vector3.Lerp(last, q, t / d));
                mid.Add(q); sum += d; heading = (q - last).normalized;
            }
            end = mid[mid.Count - 1];
        }
        var lane = new List<Vector3>(mid.Count);
        for (int i = 0; i < mid.Count; i++) { Vector3 dir = (mid[Mathf.Min(i + 1, mid.Count - 1)] - mid[Mathf.Max(0, i - 1)]).normalized; lane.Add(mid[i] + Vector3.Cross(Vector3.up, dir) * Mathf.Min(1.6f, width * 0.22f)); }
        return lane;
    }
}
#endif
