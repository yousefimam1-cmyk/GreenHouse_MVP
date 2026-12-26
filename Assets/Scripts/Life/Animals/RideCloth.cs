using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A robe in the saddle. A thobe, galabeya, abaya or bisht is one closed tube; astride it is hitched up: over both thighs, down outside
/// the shins, and laid over the animal's back before and behind the rider. The points of the skirt are placed that way once per outfit
/// and animal, kept out of the body and off the legs, and tied to the hips and legs again, so it costs nothing while riding. Light trousers (sirwal)
/// are added underneath, because the hem now shows the shins. People in trousers keep their mesh.
/// </summary>
public class RideCloth
{
    private static readonly Dictionary<string, Mesh[]> cache = new Dictionary<string, Mesh[]>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => cache.Clear();
    private static readonly string[] Robes = { "thobe", "galabeya", "abaya", "bisht" };

    private PersonBody who; private string key; private Mesh[] walk, ride;
    /// <summary>Still the same outfit on the same person?</summary>
    public bool Fits(PersonBody p) => p == who && (ReferenceEquals(p.Skin(0).sharedMesh, walk[0]) || ReferenceEquals(p.Skin(0).sharedMesh, ride[0]));
    public void Wear(bool on) { if (who == null || worn == on && ReferenceEquals(who.Skin(0).sharedMesh, on ? ride[0] : walk[0])) return; if (!Fits(who)) return; worn = on; for (int l = 0; l < 3; l++) who.Skin(l).sharedMesh = on ? ride[l] : walk[l]; }
    private bool worn;

    public static RideCloth For(RideRig rig, PersonBody p, float k)
    {
        var look = p.Look; bool robe = false; foreach (var r in Robes) robe |= look.parts.Contains(r);
        var set = People.Meshes(look); var c = new RideCloth { who = p, walk = set.lods, ride = set.lods }; if (!robe) return c;
        c.key = rig.Animal.Species.id + "|" + Mathf.RoundToInt(k * 50f) + "|" + look.MeshKey; Mesh[] made;
        if (!cache.TryGetValue(c.key, out made) || made[0] == null) { made = new Mesh[3]; for (int l = 0; l < 3; l++) made[l] = Make(rig, look, set, l, k); cache[c.key] = made; }
        c.ride = made; return c;
    }

    private static Mesh Make(RideRig rig, PersonLook look, People.MeshSet set, int lod, float k)
    {
        var src = set.lods[lod]; int body = Mathf.Max(0, PeopleData.BodyIndex(look.body)); var v = src.vertices; var n = src.normals; var uv = src.uv; var bw = src.boneWeights; var s = rig.Shape;
        var joints = PeopleData.Bodies[body].joints; float hem = joints[20].y - 0.02f, waist = joints[0].y + 0.03f;
        var pos = new List<Vector3>(v); var nor = new List<Vector3>(n); var tex = new List<Vector2>(uv); var bones = new List<BoneWeight>(bw); var subs = new List<List<int>>(); for (int i = 0; i < src.subMeshCount; i++) subs.Add(new List<int>(src.GetTriangles(i)));
        // the parts lie one after the other, as PeopleData.Build put them
        int at = 0, main = -1, mainVertex = 0, plain = 0; bool bisht = look.parts.Contains("bisht");
        foreach (int pi in set.parts)   // not look.parts: whoever wore this outfit first decided the order
        {
            string name = PeopleData.Parts[pi].name; var sh = PeopleData.ShapeOf(body, pi); if (sh == null || lod >= PeopleData.Parts[pi].lods.Length) continue; int count = sh[lod].pos.Length;
            if (System.Array.IndexOf(Robes, name) >= 0)
            {
                float off = name == "bisht" ? 0.026f : bisht ? 0.006f : 0.010f; var moved = new bool[count]; var seat = new Vector3[count];
                bool sewn = !bisht; var gone = new bool[count];   // a robe on its own: the skirt under the hips is cut away and sewn new for the saddle (Skirts)
                for (int i = 0; i < count; i++)
                {
                    var w = bw[at + i]; float skirt = Skirt(w); Vector3 q = v[at + i]; if (skirt <= 0.02f)
                    {   // the seat of the robe under the waist: out of the saddle
                        Vector3 g = seat[i] = Skinned(rig, w, q, k); if (q.y < waist) { Vector3 c = rig.Shape.PushOut(g, 0.004f); if ((c - g).sqrMagnitude > 1e-6f) { seat[i] = c; pos[at + i] = Unskin(rig, w, c, k); } }
                        continue;
                    }
                    float t = Mathf.Clamp01((waist - q.y) / (waist - hem)), angle = Mathf.Atan2(q.x - joints[0].x, q.z - joints[0].z) * Mathf.Rad2Deg; bool right = angle >= 0f; angle = Mathf.Abs(angle);
                    if (sewn)
                    {
                        var hips = Body(w); Vector3 hung = Skinned(rig, hips, q, k); Vector3 lies = rig.Shape.PushOut(hung, off * 0.5f); seat[i] = lies; gone[i] = t > Cut; if (gone[i]) lies = rig.At(0) + Vector3.up * 0.07f;   // (nothing is drawn there any more)
                        bones[at + i] = hips; pos[at + i] = Unskin(rig, hips, lies, k); nor[at + i] = n[at + i]; continue;
                    }
                    float leg; Vector3 a = Drape(rig, angle, t, right ? 1f : -1f, k, off, out leg); float mix = Mathf.Clamp01(skirt * 1.6f) * Mathf.Clamp01(t / 0.10f); Vector3 stay = Skinned(rig, Body(w), q, k); a = Vector3.Lerp(stay, a, mix * mix * (3f - 2f * mix));
                    a = Clear(rig, a, k, off); var b = Tie(leg, t, right); seat[i] = a; moved[i] = true; bones[at + i] = b; pos[at + i] = Unskin(rig, b, a, k);
                }
                // normals of the sheet as it hangs now, shared across seams
                int start = at; var sum = new Dictionary<long, Vector3>(); System.Func<int, long> cell = i => { var q = v[start + i] * 2000f; return (Mathf.RoundToInt(q.x) + 100000L) << 40 | (Mathf.RoundToInt(q.y) + 100000L) << 20 | (Mathf.RoundToInt(q.z) + 100000L); };
                foreach (var tr in subs) for (int i = 0; i + 2 < tr.Count; i += 3)
                {
                    int x = tr[i] - at, y = tr[i + 1] - at, z = tr[i + 2] - at; if (x < 0 || y < 0 || z < 0 || x >= count || y >= count || z >= count) continue;
                    Vector3 f = Vector3.Cross(seat[y] - seat[x], seat[z] - seat[x]); foreach (int c in new[] { x, y, z }) { var g = cell(c); Vector3 o; sum.TryGetValue(g, out o); sum[g] = o + f; }
                }
                for (int i = 0; i < count; i++) if (moved[i]) { Vector3 o; if (sum.TryGetValue(cell(i), out o) && o.sqrMagnitude > 1e-14f) nor[at + i] = UnskinDirection(rig, bones[at + i], o.normalized, k); }
                // where the narrow cloth round a leg folds over itself three layers lie in one place: the turned one in the middle goes, or it shows as dark spots
                foreach (var tr in subs)
                {
                    int to = 0; for (int i = 0; i + 2 < tr.Count; i += 3)
                    {
                        int x = tr[i] - at, y = tr[i + 1] - at, z = tr[i + 2] - at; if (x >= 0 && y >= 0 && z >= 0 && x < count && y < count && z < count && (gone[x] || gone[y] || gone[z] || moved[x] && moved[y] && moved[z] && Turned(rig, seat[x], seat[y], seat[z], k))) continue;
                        tr[to] = tr[i]; tr[to + 1] = tr[i + 1]; tr[to + 2] = tr[i + 2]; to += 3;
                    }
                    if (to < tr.Count) tr.RemoveRange(to, tr.Count - to);
                }
                if (name != "bisht")
                {   // the pictures of the skirt have their folds painted in: the new skirt takes the smooth cloth on the outside of the upper arm
                    Vector3 arm = (joints[7] + joints[8]) * 0.5f + Vector3.left * 0.05f; float near = 9f; for (int i = 0; i < count; i++) { float d = (v[at + i] - arm).sqrMagnitude; if (d < near) { near = d; plain = at + i; } }
                }
                if (name != "bisht") { mainVertex = at; for (int i = 0; i < count; i++) if (v[at + i].y < waist - 0.2f && v[at + i].z < -0.05f && Mathf.Abs(v[at + i].x) < 0.06f) mainVertex = at + i; int from = at, end = at + count; for (int m = 0; m < subs.Count; m++) if (subs[m].Exists(x => x >= from && x < end)) main = m; }
            }
            if (name == "head") for (int i = 0; i < count; i++) if (v[at + i].y < joints[4].y - 0.03f) pos[at + i] -= n[at + i] * 0.022f;   // the bare chest stays under the cloth when the arms reach forward
            at += count;
        }
        if (bisht)
        {   // the sheets as they hang in the saddle: head cloth over the bisht, no robe under it
            int nc, ns, nr, coat = ClothLayers.Range(body, set.parts, lod, ClothLayers.Coat, out nc), scarf = ClothLayers.Range(body, set.parts, lod, ClothLayers.Scarf, out ns), robe = ClothLayers.Range(body, set.parts, lod, ClothLayers.Robe, out nr);
            if (coat >= 0)
            {
                var hang = new Vector3[v.Length]; var face = new Vector3[v.Length]; for (int i = 0; i < hang.Length; i++) { hang[i] = Skinned(rig, bones[i], pos[i], k); if (i >= coat && i < coat + nc) face[i] = (Skinned(rig, bones[i], pos[i] + nor[i] * 0.01f, k) - hang[i]).normalized; }
                var sheet = new ClothLayers.Sheet(hang, face, subs, coat, nc);
                if (scarf >= 0) for (int i = scarf; i < scarf + ns; i++) { Vector3 o = sheet.Outside(hang[i], 0.014f); if ((o - hang[i]).sqrMagnitude > 1e-8f) pos[i] = Unskin(rig, bones[i], o, k); }
                if (robe >= 0) foreach (var t in subs) ClothLayers.Hide(sheet, hang, t, robe, nr);
            }
        }
        if (main >= 0 && !bisht) Skirts(rig, lod, k, uv[plain], pos, nor, tex, bones, subs[main]);
        if (main >= 0) for (int side = -1; side < 2; side += 2) Sirwal(joints, side, lod, uv[mainVertex], pos, nor, tex, bones, subs[main]);
        var r = new Mesh { name = src.name + " riding" }; r.SetVertices(pos); r.SetNormals(nor); r.SetUVs(0, tex); r.boneWeights = bones.ToArray(); r.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) r.SetTriangles(subs[i], i); r.bindposes = src.bindposes;
        if (lod == 0) CopyFace(src, r, pos.Count); if (lod < 2) r.RecalculateTangents(); r.bounds = src.bounds; return r;
    }

    /// <summary>Does this piece of cloth lie round a leg with its inside out?</summary>
    private static bool Turned(RideRig rig, Vector3 a, Vector3 b, Vector3 c, float k)
    {
        Vector3 q = (a + b + c) / 3f, n = Vector3.Cross(b - a, c - a), o = Vector3.zero; float near = 0.17f * k; if (n.sqrMagnitude < 1e-14f) return true;
        for (int u = 18; u <= 22; u += 4) for (int i = 0; i < 2; i++) { Vector3 p = rig.At(u + i), d = rig.At(u + i + 1) - p, r; float t = Mathf.Clamp01(Vector3.Dot(q - p, d) / d.sqrMagnitude); r = q - (p + d * t); if (r.magnitude < near) { near = r.magnitude; o = i == 0 && t < 0.6f ? Vector3.zero : r; } }   // the thigh keeps its cloth
        return o != Vector3.zero && Vector3.Dot(n.normalized, o.normalized) < -0.15f;
    }

    private static void CopyFace(Mesh from, Mesh to, int count)
    {
        var d = new Vector3[from.vertexCount];
        for (int i = 0; i < from.blendShapeCount; i++) { from.GetBlendShapeFrameVertices(i, 0, d, null, null); var e = new Vector3[count]; System.Array.Copy(d, e, d.Length); to.AddBlendShapeFrame(from.GetBlendShapeName(i), 100f, e, null, null); }
    }

    /// <summary>Trouser legs from the thigh to the ankle, tied like the leg.</summary>
    private static void Sirwal(Vector3[] j, int side, int lod, Vector2 uv, List<Vector3> pos, List<Vector3> nor, List<Vector2> tex, List<BoneWeight> bones, List<int> tris)
    {
        int u = side < 0 ? 18 : 22, N = lod == 0 ? 12 : lod == 1 ? 8 : 5, s = pos.Count; float[] at = { 0.6f, 0.8f, 0.93f, 1f, 1.07f, 1.2f, 1.5f, 1.75f, 1.9f, 1.94f };
        for (int r = 0; r < at.Length; r++)
        {
            float t = at[r]; Vector3 c = t < 1f ? Vector3.Lerp(j[u], j[u + 1], t) : Vector3.Lerp(j[u + 1], j[u + 2], t - 1f); float rad = t < 1f ? Mathf.Lerp(0.088f, 0.066f, t) : Mathf.Lerp(0.066f, 0.053f, t - 1f); if (r == at.Length - 1) rad *= 0.8f; float low = Mathf.Clamp01((t - 0.86f) / 0.28f);
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2f / N; Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); pos.Add(c + d * rad); nor.Add(d); tex.Add(uv + new Vector2(0.012f * i / N, 0.03f * t));
                bones.Add(new BoneWeight { boneIndex0 = u, weight0 = 1f - low, boneIndex1 = u + 1, weight1 = low });
            }
        }
        for (int r = 0; r + 1 < at.Length; r++) for (int i = 0; i < N; i++) { int a = s + r * (N + 1) + i, b = a + 1, c = a + N + 1, d = c + 1; tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
    }

    /// <summary>How far down the skirt (0 waist, 1 hem) the walking robe is kept.</summary>
    private const float Cut = 0.27f;

    /// <summary>
    /// The skirt of a robe in the saddle, hitched up as riders do: a wide sleeve of cloth over each thigh that falls from the knee to the middle of the
    /// shin, a lap between the thighs and a tail laid over the animal's back. Made of plain grids, so nothing can fold through itself on a small
    /// animal with bent knees (the walking robe bent into this shape did).
    /// </summary>
    private static void Skirts(RideRig rig, int lod, float k, Vector2 uv, List<Vector3> pos, List<Vector3> nor, List<Vector2> tex, List<BoneWeight> bones, List<int> tris)
    {
        var s = rig.Shape; Vector3 hip = rig.At(0), up = Vector3.up, f = Vector3.forward; int N = lod == 0 ? 20 : lod == 1 ? 12 : 7, R = lod == 0 ? 18 : lod == 1 ? 10 : 6; var ridge = new Vector3[2][];
        System.Action<Vector3[,], System.Func<int, int, BoneWeight>, bool> sew = (g, tie, flip) =>
        {   // a grid of points in the saddle -> cloth, both the points and the way they look brought back to the standing pose
            int a = g.GetLength(0), b = g.GetLength(1), o = pos.Count;
            for (int i = 0; i < a; i++) for (int j = 0; j < b; j++)
            {
                bool ring = (g[i, 0] - g[i, b - 1]).sqrMagnitude < 1e-8f; int l = j > 0 ? j - 1 : ring ? b - 2 : 0, m = j + 1 < b ? j + 1 : ring ? 1 : b - 1;
                Vector3 d = Vector3.Cross(g[Mathf.Min(a - 1, i + 1), j] - g[Mathf.Max(0, i - 1), j], g[i, m] - g[i, l]); if (flip) d = -d; var w = tie(i, j);
                pos.Add(Unskin(rig, w, g[i, j], k)); nor.Add(UnskinDirection(rig, w, d.sqrMagnitude > 1e-14f ? d.normalized : up, k)); tex.Add(uv + new Vector2(0.03f * j / (b - 1), 0.035f * i / (a - 1))); bones.Add(w);
            }
            for (int i = 0; i + 1 < a; i++) for (int j = 0; j + 1 < b; j++) { int q = o + i * b + j, e = q + b; if (flip) { tris.Add(q); tris.Add(q + 1); tris.Add(e); tris.Add(q + 1); tris.Add(e + 1); tris.Add(e); } else { tris.Add(q); tris.Add(e); tris.Add(q + 1); tris.Add(q + 1); tris.Add(e); tris.Add(e + 1); } }
        };
        for (int side = 0; side < 2; side++)
        {
            int u = side == 0 ? 18 : 22; float out_ = side == 0 ? -1f : 1f; Vector3 h = rig.At(u), kn = rig.At(u + 1), an = rig.At(u + 2), a = Vector3.Lerp(kn, h, 0.34f), b = Vector3.Lerp(kn, an, 0.34f), end = Vector3.Lerp(kn, an, 0.60f);
            // the middle line: along the thigh, round the knee, down the shin
            System.Func<float, Vector3> line = t => t < 0.45f ? Vector3.Lerp(h, a, t / 0.45f) : t < 0.8f ? Bend(a, kn, b, (t - 0.45f) / 0.35f) : Vector3.Lerp(b, end, (t - 0.8f) / 0.2f);
            var tube = new Vector3[R + 1, N + 1]; ridge[side] = new Vector3[R + 1]; Vector3 across = Vector3.Cross(kn - h, an - kn); across = across.sqrMagnitude > 1e-6f ? across.normalized : Vector3.right; if (across.x * out_ < 0f) across = -across;
            across = Vector3.Lerp(across, Vector3.right * out_, 0.3f).normalized;
            for (int i = 0; i <= R; i++)
            {
                float t = i / (float)R; Vector3 c = line(t), d = (line(Mathf.Min(1f, t + 0.03f)) - line(Mathf.Max(0f, t - 0.03f))).normalized, o = Vector3.ProjectOnPlane(across, d).normalized, top = Vector3.Cross(o, d); if (Vector3.Dot(top, t < 0.55f ? up : f) < 0f) top = -top;
                float wide = Mathf.Lerp(0.104f, 0.112f, t) + 0.022f * Mathf.Clamp01((t - 0.7f) / 0.3f), sag = 0.030f * Mathf.Sin(Mathf.Clamp01(t / 0.7f) * Mathf.PI) + 0.02f * Mathf.Clamp01((t - 0.6f) / 0.4f), folds = 0.0045f * Mathf.Clamp01(t * 2.5f) + 0.007f * Mathf.Clamp01((t - 0.65f) / 0.35f);
                for (int j = 0; j <= N; j++)
                {
                    float n = j * Mathf.PI * 2f / N, co = Mathf.Cos(n), si = Mathf.Sin(n), low = Mathf.Clamp01(-co), rad = wide + folds * Mathf.Sin(n * 5f + t * 4f + side) * (0.4f + 0.6f * low);   // it lies on the leg and hangs from under it
                    Vector3 q = c + (top * (co * rad - low * sag) + o * (si * rad)) * k; tube[i, j] = s.PushOut(q, 0.027f);
                }
                tube[i, N] = tube[i, 0]; ridge[side][i] = tube[i, 0];
            }
            System.Func<int, int, BoneWeight> tied = (i, j) => { float t = i / (float)R, low = Mathf.Clamp01((t - 0.50f) / 0.24f), leg = Mathf.Clamp01(t / 0.18f); return new BoneWeight { boneIndex0 = 0, weight0 = 1f - leg, boneIndex1 = u, weight1 = leg * (1f - low), boneIndex2 = u + 1, weight2 = leg * low }; };
            // which way round the rings go: the cloth looks away from the leg
            bool flip; { Vector3 n = Vector3.Cross(tube[2, 1] - tube[1, 1], tube[1, 2] - tube[1, 1]); flip = Vector3.Dot(n, tube[1, 1] - line(1f / R)) < 0f; }
            sew(tube, tied, flip); int from = Mathf.Max(0, R - 4); var lining = new Vector3[R - from + 1, N + 1]; for (int i = from; i <= R; i++) for (int j = 0; j <= N; j++) lining[i - from, j] = Vector3.Lerp(tube[i, j], line(i / (float)R), 0.05f); sew(lining, (i, j) => tied(i + from, j), !flip);   // its inside at the hem
        }
        {   // the lap: from thigh to thigh, sagging onto the saddle
            int rows = lod == 0 ? 8 : 5, cols = lod == 0 ? 12 : 6; var lap = new Vector3[rows + 1, cols + 1]; float last = 0.47f;
            for (int i = 0; i <= rows; i++)
            {
                float t = last * i / rows; Vector3 l = Along(ridge[0], t), r = Along(ridge[1], t), mid = (l + r) * 0.5f; l = Vector3.Lerp(l, mid, 0.12f) - up * 0.010f * k; r = Vector3.Lerp(r, mid, 0.12f) - up * 0.010f * k;
                for (int j = 0; j <= cols; j++) { float x = j / (float)cols, dip = 4f * x * (1f - x); Vector3 q = Vector3.Lerp(l, r, x) - up * dip * (0.03f + 0.10f * i / rows) * k + f * dip * 0.05f * k * i / rows; q.y += 0.004f * Mathf.Sin(x * 17f + i * 0.6f) * k; lap[i, j] = s.PushOut(q, 0.018f); }
            }
            sew(lap, (i, j) => new BoneWeight { boneIndex0 = 0, weight0 = 1f }, Vector3.Cross(lap[2, 2] - lap[1, 2], lap[1, 3] - lap[1, 2]).y < 0f);
        }
        {   // the tail: flat on the back behind the rider
            int rows = lod == 0 ? 8 : 4, cols = lod == 0 ? 12 : 6; var tail = new Vector3[rows + 1, cols + 1];
            for (int i = 0; i <= rows; i++) for (int j = 0; j <= cols; j++)
            {
                float t = i / (float)rows, x = j / (float)cols * 2f - 1f, z = hip.z + (-0.02f - 0.27f * t + 0.03f * x * x * t) * k, an = x * Mathf.Lerp(50f, 40f, t); tail[i, j] = s.On(z, an, s.Thick(z, an) + 0.018f + (0.05f * (1f - t) * (1f - t) + 0.005f * Mathf.Sin(x * 9f + 1f) * t) * k);
            }
            sew(tail, (i, j) => new BoneWeight { boneIndex0 = 0, weight0 = 1f }, Vector3.Cross(tail[2, 2] - tail[1, 2], tail[1, 3] - tail[1, 2]).y < 0f);
        }
    }
    private static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
    private static Vector3 Along(Vector3[] l, float t) { float x = Mathf.Clamp01(t) * (l.Length - 1); int i = Mathf.Min(l.Length - 2, (int)x); return Vector3.Lerp(l[i], l[i + 1], x - i); }

    private static float Skirt(BoneWeight w) => (w.boneIndex0 >= 26 ? w.weight0 : 0f) + (w.boneIndex1 >= 26 ? w.weight1 : 0f) + (w.boneIndex2 >= 26 ? w.weight2 : 0f) + (w.boneIndex3 >= 26 ? w.weight3 : 0f);
    /// <summary>The same weights with the skirt chains given to the hips.</summary>
    private static BoneWeight Body(BoneWeight w) { if (w.boneIndex0 >= 26) w.boneIndex0 = 0; if (w.boneIndex1 >= 26) w.boneIndex1 = 0; if (w.boneIndex2 >= 26) w.boneIndex2 = 0; if (w.boneIndex3 >= 26) w.boneIndex3 = 0; return w; }
    private static BoneWeight Tie(float leg, float t, bool right)
    {
        int u = right ? 22 : 18; float low = Mathf.Clamp01((t - 0.55f) / 0.3f) * leg, up = leg * Mathf.Clamp01(t / 0.3f) - low; if (up < 0f) up = 0f;
        return new BoneWeight { boneIndex0 = 0, weight0 = 1f - up - low, boneIndex1 = u, weight1 = up, boneIndex2 = u + 1, weight2 = low };
    }

    /// <summary>Where a point of the skirt lies: angle round the waist (0 front, 90 side, 180 back), t down the cloth.</summary>
    private static Vector3 Drape(RideRig rig, float angle, float t, float side, float k, float off, out float leg)
    {
        int u = side > 0f ? 22 : 18; Vector3 h = rig.At(u), kn = rig.At(u + 1), an = rig.At(u + 2), hip = rig.At(0), o = Vector3.right * side, f = Vector3.forward, y = Vector3.up; var s = rig.Shape; float R = 0.105f * k, zs = hip.z;
        System.Func<float, Vector3> back = z => s.On(z, 0f, s.Thick(z, 0f) + off + 0.004f); Vector3 mid = Vector3.Lerp(h, kn, 0.55f), a = Vector3.Lerp(kn, an, 0.42f), b = Vector3.Lerp(kn, an, 0.66f);
        Vector3 thighUp = Vector3.ProjectOnPlane(y, kn - h).normalized, shinOut = Vector3.ProjectOnPlane(o, an - kn).normalized;
        // rings at the waist, over the thighs, at the knees and the hem; five points each from front to back
        Vector3[][] ring =
        {
            new[] { hip + f * 0.15f * k + y * 0.02f, hip + (f * 0.11f + o * 0.11f + y * 0.02f) * k, hip + (o * 0.175f) * k, hip + (o * 0.12f - f * 0.11f) * k, hip - f * 0.14f * k },
            new[] { hip + (f * 0.17f - y * 0.03f) * k, mid + thighUp * R, mid + (o * 0.7f + thighUp * 0.5f).normalized * R, h + (o * 0.10f - f * 0.12f - y * 0.07f) * k, hip + (-f * 0.17f - y * 0.07f) * k },
            new[] { back(zs + 0.24f * k) + y * 0.03f, kn + (thighUp * 0.8f + f * 0.3f).normalized * R * 0.95f, kn + (o + thighUp * 0.3f).normalized * R * 0.95f, Vector3.Lerp(kn, an, 0.12f) + (o * 0.35f - f).normalized * R * 1.15f, back(zs - 0.25f * k) },
            new[] { back(zs + 0.31f * k), a + (f + o * 0.35f).normalized * R * 0.95f, b + shinOut * R, a + (o * 0.4f - f).normalized * R * 1.25f, back(zs - 0.37f * k) },
        };
        float x = Mathf.Clamp(angle / 45f, 0f, 3.9999f), row = Mathf.Clamp(t, 0f, 0.9999f) * 3f; int c = (int)x, r = (int)row; x -= c; row -= r;
        System.Func<int, Vector3> across = i => { var g = ring[i]; Vector3 p0 = c > 0 ? g[c - 1] : Mirror(g[1]), p1 = g[c], p2 = g[c + 1], p3 = c < 3 ? g[c + 2] : Mirror(g[3]); return Curve(p0, p1, p2, p3, x); };
        Vector3 e0 = across(r), e1 = across(r + 1), at = r == 0 ? Curve(e0 + (e0 - e1) * 0.5f, e0, e1, across(2), row) : Curve(across(r - 1), e0, e1, r < 2 ? across(r + 2) : e1 + (e1 - e0) * 0.6f, row);
        leg = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01((angle - 8f) / 156f) * Mathf.PI) * 1.5f); return at;
    }
    private static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);
    private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

    /// <summary>Off the legs and out of the animal.</summary>
    private static Vector3 Clear(RideRig rig, Vector3 q, float k, float off)
    {
        for (int n = 0; n < 3; n++)
        {
            for (int u = 18; u <= 22; u += 4) for (int i = 0; i < 2; i++)
            {
                Vector3 a = rig.At(u + i), d = rig.At(u + i + 1) - a; float t = Mathf.Clamp01(Vector3.Dot(q - a, d) / d.sqrMagnitude); Vector3 o = q - (a + d * t); float r = (RideRig.LegRadius(i + t) + 0.013f) * k + off, m = o.magnitude;
                if (m < r) q += (m > 1e-4f ? o / m : Vector3.up) * (r - m);
            }
            q = rig.Shape.PushOut(q, off + 0.012f);
        }
        return q;
    }

    private static Vector3 Skinned(RideRig rig, BoneWeight w, Vector3 q, float k) => One(rig, w.boneIndex0, q, k) * w.weight0 + One(rig, w.boneIndex1, q, k) * w.weight1 + One(rig, w.boneIndex2, q, k) * w.weight2 + One(rig, w.boneIndex3, q, k) * w.weight3;
    private static Vector3 One(RideRig rig, int b, Vector3 q, float k) { if (b >= 26) b = 0; return rig.At(b) + rig.TurnOf(b) * (q * k - rig.Joint(b)); }

    /// <summary>The rest-pose point that skinning brings to a place in the saddle: the blended matrix, inverted.</summary>
    private static Vector3 Unskin(RideRig rig, BoneWeight w, Vector3 target, float k)
    {
        Vector3 o = Skinned(rig, w, Vector3.zero, k), x = Skinned(rig, w, Vector3.right, k) - o, y = Skinned(rig, w, Vector3.up, k) - o, z = Skinned(rig, w, Vector3.forward, k) - o; return Solve(x, y, z, target - o);
    }
    private static Vector3 UnskinDirection(RideRig rig, BoneWeight w, Vector3 d, float k)
    {   // normals go through the transposed matrix here, so that skinning turns them to d
        Vector3 o = Skinned(rig, w, Vector3.zero, k), x = Skinned(rig, w, Vector3.right, k) - o, y = Skinned(rig, w, Vector3.up, k) - o, z = Skinned(rig, w, Vector3.forward, k) - o; Vector3 r = Solve(x, y, z, d); return r.sqrMagnitude > 1e-12f ? r.normalized : Vector3.up;
    }
    private static Vector3 Solve(Vector3 x, Vector3 y, Vector3 z, Vector3 b)
    {
        float det = Vector3.Dot(x, Vector3.Cross(y, z)); if (Mathf.Abs(det) < 1e-7f) det = det < 0f ? -1e-7f : 1e-7f;
        return new Vector3(Vector3.Dot(b, Vector3.Cross(y, z)), Vector3.Dot(x, Vector3.Cross(b, z)), Vector3.Dot(x, Vector3.Cross(y, b))) / det;
    }
}
