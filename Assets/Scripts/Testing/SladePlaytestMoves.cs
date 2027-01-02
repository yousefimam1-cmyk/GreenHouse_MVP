#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario "moves": how people walk, seen from the side, ten pictures a game second, with stripes half a metre apart on the ground, and the numbers of FootMeter.</summary>
/// <summary>Called when everything of a frame has moved.</summary>
[DefaultExecutionOrder(30000)]
public class PlaytestLate : MonoBehaviour { public Action each; private void LateUpdate() { if (each != null) each(); } }

public partial class SladePlaytest
{
    private Camera sideCam; private FootMeter meter; private const float MoveDt = 1f / 30f;
    private IEnumerator MoveSeq(string name, float seconds, PersonBody who, Vector3 side, Action<float> act = null, float far = 3.3f, bool pictures = true)
    {
        var an = who.GetComponent<Animation>(); var was = an.cullingType; an.cullingType = AnimationCullingType.AlwaysAnimate; meter = new FootMeter(who, p => Build.GroundNear(p + Vector3.up * 0.1f, 0.5f, 3f).y);
        var late = who.gameObject.AddComponent<PlaytestLate>(); var mine = meter; late.each = () => mine.Sample(Time.deltaTime);
        Pace(MoveDt, pictures ? 3 : 30); Vector3 last = who.transform.position; float t = 0f; int f = 0; var others = Camera.allCameras.Where(c => c != sideCam && c.targetTexture == null).ToList(); foreach (var c in others) c.enabled = false; sideCam.enabled = true;   // one picture to draw, and only when it is taken
        while (t < seconds && who != null)
        {
            if (act != null) act(t); Vector3 c = who.transform.position; Vector3 v = c - last; last = c; c += v + Vector3.up * 0.85f; sideCam.transform.position = c + side * far + Vector3.up * 0.25f; sideCam.transform.rotation = Quaternion.LookRotation(c - sideCam.transform.position);
            if (pictures && f % 3 == 0) { yield return RawShot(name + "_" + (f / 3).ToString("00")); Pace(MoveDt, 3); }   // (the end of a frame comes only on drawn frames: waiting for it skipped most of them)
            t += Time.deltaTime; f++; yield return null;
        }
        if (late != null) Destroy(late); sideCam.enabled = false; foreach (var c in others) if (c != null) c.enabled = true; if (act != null) act(-1f); an.cullingType = was; Note(name + ": " + meter);
    }

    private IEnumerator MovesSeqBody(bool player)
    {
        yield return CloseAll(); Fast(); EventDirector.RandomEventsEnabled = false; var w = OpenWorld.Instance; var farm = w.Layout.Pois[w.Layout.FarmPoi].pos; var cl = WorldClock.Instance; cl.ApplyRemote(cl.Day, 0.25f, Weather.Sunny);
        var go = new GameObject("Side Camera"); sideCam = go.AddComponent<Camera>(); sideCam.nearClipPlane = 0.1f; sideCam.farClipPlane = 1500f; sideCam.fieldOfView = 38f; sideCam.depth = 70f; GraphicsEnhancer.ConfigureCamera(sideCam); go.tag = "MainCamera"; sideCam.enabled = false;
        // open flat ground
        Vector3 mid = farm; float best = 99f;
        for (int i = 0; i < 400; i++) { var q = farm + Quaternion.Euler(0f, i * 61f, 0f) * Vector3.forward * (40f + i * 0.7f); float y = w.TerrainY(q), rough = 0f; for (int k = -8; k <= 8; k += 2) for (int j = -4; j <= 4; j += 4) rough = Mathf.Max(rough, Mathf.Abs(w.TerrainY(q + new Vector3(j, 0f, k)) - y)); if (rough < best && StuckRescue.Clear(new Vector3(q.x, y + 0.1f, q.z), 9f)) { best = rough; mid = new Vector3(q.x, y, q.z); } }
        Note("ground " + V(mid) + " rough " + best.ToString("F2")); Put(mid); w.StreamNow(mid); ThirdPersonView.SetMode(true); yield return Game(2f);
        var dark = Build.Mat(new Color(0.25f, 0.12f, 0.08f)); var root = new GameObject("Stripes").transform;
        for (int i = -24; i <= 24; i++) { var s = Build.Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(1.6f, 0.01f, 0.04f), dark, "Stripe"); var c = s.GetComponent<Collider>(); if (c != null) Destroy(c); var q = mid + new Vector3(0f, 0f, i * 0.5f); q.y = w.TerrainY(q) + 0.005f; s.transform.position = q; }
        var me = People.BodyOf(ThirdPersonView.Instance.Model); Need(me != null, "no player body"); Vector3 right = Vector3.right; Transform b = Body;
        Action<float, float> set = (z, yaw) => { Put(mid + new Vector3(0f, 0f, z)); b.rotation = Quaternion.Euler(0f, yaw, 0f); };
        if (player)
        {
        set(-7f, 0f); yield return Game(1f); yield return MoveSeq("p_walk", 2f, me, right, t => Hold(Key.W, t >= 0.2f));
        set(-7f, 0f); yield return Game(0.5f); Hold(Key.W, true); yield return Game(0.8f); yield return MoveSeq("p_stop", 1.2f, me, right, t => Hold(Key.W, t >= 0f && t < 0.3f));
        set(-9f, 0f); yield return Game(0.5f); yield return MoveSeq("p_run", 1.8f, me, right, t => { Hold(Key.W, t >= 0.2f); Hold(Key.LeftShift, t >= 0.2f); });
        set(-4f, 0f); yield return Game(0.5f); yield return MoveSeq("p_turn", 1.8f, me, right, t => { Hold(Key.W, t >= 0f); if (t > 0.6f) b.rotation = Quaternion.Euler(0f, Mathf.Min(180f, (t - 0.6f) * 600f), 0f); });
        set(0f, 0f); yield return Game(0.5f); yield return MoveSeq("p_look", 1.4f, me, right, t => { if (t > 0.1f) b.rotation = Quaternion.Euler(0f, Mathf.Min(150f, (t - 0.1f) * 300f), 0f); });
        set(3f, 0f); yield return Game(0.5f); yield return MoveSeq("p_back", 1.2f, me, right, t => Hold(Key.S, t >= 0.2f));
        // a ramp of 15 degrees and three steps of 17 cm
        var ramp = Build.Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(1.1f, 0.2f, 9f), Build.Mat(new Color(0.6f, 0.52f, 0.4f)), "Ramp"); ramp.AddComponent<BoxCollider>();   // Build.Part takes its own away at the end of the frame ramp.transform.rotation = Quaternion.Euler(-15f, 0f, 0f); ramp.transform.position = mid + new Vector3(0f, 1.0f, 1f);
        set(-5.5f, 0f); yield return Game(0.5f); Hold(Key.W, true); yield return Game(0.35f); yield return MoveSeq("p_slope", 1.3f, me, right, t => Hold(Key.W, t >= 0f)); 
        b.GetComponent<CharacterController>().enabled = false; b.position = mid + new Vector3(0f, 1.3f, 1f); b.GetComponent<CharacterController>().enabled = true; yield return Game(0.6f); yield return MoveSeq("p_slope_stand", 0.5f, me, right);
        ramp.SetActive(false); var steps = new List<GameObject>(); for (int i = 0; i < 5; i++) { var s = Build.Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(1.1f, 0.17f * (i + 1), 4f), Build.Mat(new Color(0.62f, 0.6f, 0.55f)), "Step"); s.AddComponent<BoxCollider>(); s.transform.position = mid + new Vector3(0f, 0.085f * (i + 1), i * 0.4f + 2f); steps.Add(s); }
        set(-3f, 0f); yield return Game(0.5f); yield return MoveSeq("p_steps", 1.3f, me, right, t => Hold(Key.W, t >= 0f)); foreach (var s in steps) s.SetActive(false);
        sideCam.enabled = false; ThirdPersonView.SetMode(false); Destroy(go); Destroy(root.gameObject); Fast(); yield break;
        }
        // a man, a woman and a child who wander, and workers
        set(-3f, 0f); Put(mid + new Vector3(-6f, 0f, -9f)); var kinds = new[] { "man", "woman" };
        for (int k = 0; k < kinds.Length; k++)
        {
            var g = new GameObject("Mover " + kinds[k]); g.transform.position = mid + new Vector3(0f, 0f, -2f); g.transform.position = Build.GroundNear(g.transform.position); bool fem = k == 1; var m = Build.TryModelHeight(fem ? "Characters/character-female-b" : "Characters/character-male-b", g.transform, 1.75f); var a = Actor.Attach(g, m, ActorMode.Wander, false); var body = People.BodyOf(g); body.Wear(PersonLook.Regional(false, fem, 4 + k, k == 2 ? "child" : k == 3 ? "elder" : null)); a.radius = 5f; a.speed = k == 1 ? 1.1f : k == 2 ? 1.2f : k == 3 ? 0.7f : 1.2f;
            Pace(MoveDt, 30); float t0 = Time.time; while (Time.time - t0 < 20f && body.Current != "walk") yield return null; yield return MoveSeq("w_" + kinds[k], 1.3f, body, Side(g.transform)); yield return MoveSeq("w_" + kinds[k] + "_long", 6f, body, right, null, 3.3f, false); Destroy(g); yield return null;
        }
        foreach (var job in new[] { "work-hoe", "work-pick", "work-sow" })
        {
            var g = new GameObject("Mover " + job); g.transform.position = Build.GroundNear(mid + new Vector3(0f, 0f, -2f)); var m = Build.TryModelHeight("Characters/character-male-b", g.transform, 1.75f); var a = Actor.Attach(g, m, ActorMode.Worker, false); var body = People.BodyOf(g); body.Wear(PersonLook.Regional(false, false, 9, "worker")); a.job = job; a.radius = 2f; a.speed = 0.7f;
            Pace(MoveDt, 30); float t0 = Time.time; while (Time.time - t0 < 20f && body.Current != job) yield return null; yield return Game(0.6f); yield return MoveSeq(job, 1.5f, body, Side(g.transform)); Destroy(g); yield return null;
        }
        // real people of the town
        var all = new List<TownWalker>(); Fast();
        foreach (var poi in w.Layout.Pois.Where(p => p.kind == PoiKind.Town || p.kind == PoiKind.Neighbour)) { Put(poi.pos); w.StreamNow(poi.pos); yield return Game(6f); all = TownWalker.All.Where(x => x != null && x.Visible && x.citizen != null && x.actor != null && x.actor.Person != null && Flat(x.transform.position, poi.pos) < 120f).OrderBy(x => x.citizen.moving ? 0 : 1).ThenBy(x => Flat(x.transform.position, poi.pos)).ToList(); Note(poi.id + ": " + all.Count); if (all.Any(x => x.citizen.moving) && all.Count > 3) break; }
        Note(all.Count + " people of the town");
        int shown = 0;
        foreach (var x in all.Where(q => q.citizen.moving).Take(2)) { var t = x.transform; Put(t.position - t.forward * 5f + t.right * 4f); yield return Game(0.3f); yield return MoveSeq("town_walk" + shown, shown == 0 ? 1.3f : 4f, x.actor.Person, Side(t), null, 3.3f, shown == 0); shown++; }
        var talker = all.FirstOrDefault(q => q.citizen.moving && q.Visible); if (talker != null) { Put(talker.transform.position + talker.transform.right * 2f); yield return MoveSeq("town_talk", 2.2f, talker.actor.Person, talker.transform.forward, t => { if (t > 0.3f && t < 0.4f) { talker.Hold(6f, b); PersonFace.Speak(talker.gameObject, 3f); } }); }
        var still = all.FirstOrDefault(q => !q.citizen.moving && !q.citizen.Sitting && q.Visible); if (still != null) { Put(still.transform.position + still.transform.forward * 2f); yield return MoveSeq("town_idle", 1.2f, still.actor.Person, (still.transform.right + still.transform.forward).normalized); }
        sideCam.enabled = false; ThirdPersonView.SetMode(false); Destroy(go); Destroy(root.gameObject); Fast();
    }
    /// <summary>The side from which a person can be seen.</summary>
    private static Vector3 Side(Transform t) { Vector3 o = t.position + Vector3.up; foreach (var d in new[] { t.right, -t.right, (t.right + t.forward).normalized, (t.forward - t.right).normalized }) if (!Physics.Raycast(o, d, 3.6f, ~0, QueryTriggerInteraction.Ignore)) return d; return t.right; }
}
#endif
