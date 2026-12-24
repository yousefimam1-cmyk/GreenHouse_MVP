#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// What makes play feel smooth, measured per step: main-thread CPU time of frames that draw nothing (so the software GPU
/// does not count), garbage per frame, hitches over 50 ms with what ran then, stuck movement; and in the "feel" step the
/// input-to-action delay in frames and the camera jitter.
/// </summary>
public partial class SladePlaytest
{
    private class Smooth { public int frames, hitches; public double ms, gc; public float worstMs, worstGc; public List<string> list = new List<string>(); }
    private readonly Dictionary<StepResult, Smooth> smooth = new Dictionary<StepResult, Smooth>();
    private readonly List<string> stuck = new List<string>();
    private ProfilerRecorder gcRec;
    private readonly List<KeyValuePair<string, ProfilerRecorder>> parts = new List<KeyValuePair<string, ProfilerRecorder>>();
    private float lastRt; private int skipFrames; private bool lastDrew = true; private int gcCount, afterDraw; private long lastHeap;
    private string doing = "";

    private void OnEnable()
    {
        gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");   // release players: 0 when the counter is missing
        foreach (var n in new[] { "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "Physics.Processing", "CoroutinesDelayedCalls", "GC.Collect", "UGUI.Rendering.UpdateBatches", "Loading.UpdatePreloading" })
            parts.Add(new KeyValuePair<string, ProfilerRecorder>(n, ProfilerRecorder.StartNew(ProfilerCategory.Internal, n)));
        lastRt = Time.realtimeSinceStartup;
    }
    private void OnDisable() { gcRec.Dispose(); foreach (var p in parts) p.Value.Dispose(); parts.Clear(); }

    private void SkipFrames(int n) { skipFrames = Mathf.Max(skipFrames, n); }
    private void StuckAt(Vector3 p, string how) { stuck.Add(step.name + ": " + how + " at " + V(p)); AddIssue("stuck", how + " at " + V(p)); }

    private void Update()
    {
        Time.captureDeltaTime = Time.timeScale == 0f ? 0f : paceDt;
        float now = Time.realtimeSinceStartup, ms = (now - lastRt) * 1000f; lastRt = now;
        bool drew = lastDrew; lastDrew = OnDemandRendering.willCurrentFrameRender;
        int gcs = System.GC.CollectionCount(0); bool collected = gcs != gcCount; gcCount = gcs;
        if (Time.timeScale == 0f) return;
        if (skipFrames > 0) { skipFrames--; return; }
        long heap = System.GC.GetTotalMemory(false); long grown = heap - lastHeap; lastHeap = heap;
        if (drew || lastDrew) { afterDraw = 10; return; }   // the CPU waits for the software GPU for some frames after a drawn one
        if (afterDraw > 0) { afterDraw--; return; }
        Smooth s; if (!smooth.TryGetValue(step, out s)) smooth[step] = s = new Smooth();
        float gc = grown > 0 ? grown : 0f;   // the profiler counter does not exist in release players
        s.frames++; s.ms += ms; s.gc += gc; s.worstMs = Mathf.Max(s.worstMs, ms); s.worstGc = Mathf.Max(s.worstGc, gc);
        if (ms > 50f)
        {
            s.hitches++;
            if (s.list.Count < 12)
            {
                var b = new StringBuilder(ms.ToString("F0") + " ms at game " + Time.time.ToString("F1") + " s");
                foreach (var p in parts) if (p.Value.Valid && p.Value.LastValue > 5000000L) b.Append(", ").Append(p.Key).Append(' ').Append((p.Value.LastValue / 1000000L).ToString()).Append(" ms");
                if (collected) b.Append(", garbage collection"); if (doing != "") b.Append(", after ").Append(doing);
                s.list.Add(b.ToString());
            }
        }
    }

    private readonly HashSet<int> prepared = new HashSet<int>();
    private void LateUpdate()
    {
        if (!Application.isEditor && SystemInfo.graphicsDeviceName.Contains("llvmpipe"))
            foreach (var c in Camera.allCameras)
                if (c.targetTexture == null && prepared.Add(c.GetInstanceID()))
                {   // scenario "probe": with Refraction on (colour pyramid) lavapipe draws the whole picture black
                    var d = c.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
                    if (d == null) d = c.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
                    if (!scenario.Contains("probe")) Override(d, "Refraction", false);
                }
    }

    private string SmoothJson(StepResult r)
    {
        Smooth s; if (!smooth.TryGetValue(r, out s) || s.frames == 0) return "null";
        return "{\"cpuFrames\":" + s.frames + ",\"cpuMsAvg\":" + N((float)(s.ms / s.frames)) + ",\"cpuMsWorst\":" + N(s.worstMs) + ",\"gcBytesPerFrame\":" + N((float)(s.gc / s.frames))
            + ",\"gcBytesWorst\":" + N(s.worstGc) + ",\"hitchesOver50ms\":" + s.hitches + ",\"hitches\":" + List(s.list) + "}";
    }

    /// <summary>Input-to-action delay in frames at 60 FPS, how evenly the view turns and moves.</summary>
    private IEnumerator FeelBody()
    {
        Need(Camera.main != null && Body != null, "no player"); Pace(1f / 60f, 1000); yield return Frames(30);
        // 10 s of standing and walking without drawing first: the clean CPU, garbage and hitch numbers of this step
        for (int i = 0; i < 600; i++) { if (i == 200) Hold(Key.S, true); if (i == 260) Hold(Key.S, false); if (i == 300) Hold(Key.W, true); if (i == 360) Hold(Key.W, false); yield return null; }
        yield return Frames(30);
        Vector3 p0 = Body.position; int n = 0; float t0 = Time.time;
        Hold(Key.W, true); while (Flat(Body.position, p0) < 0.005f && n < 60) { n++; yield return null; }
        int walkDelay = n; while (Flat(Body.position, p0) < 1f && Time.time - t0 < 4f) yield return null;
        float toMetre = Time.time - t0;
        // even walking: change of the camera's speed from frame to frame
        var steps = new List<float>(); Vector3 last = Camera.main.transform.position; float bob = 0f, lastDy = 0f;
        for (int i = 0; i < 90; i++) { yield return null; Vector3 q = Camera.main.transform.position; steps.Add(Flat(q, last)); float dy = q.y - last.y; bob = Mathf.Max(bob, Mathf.Abs(dy - lastDy)); lastDy = dy; last = q; }
        Hold(Key.W, false); Vector3 stopAt = Body.position; yield return Frames(45); float slide = Flat(stopAt, Body.position);
        // even turning: the same mouse movement every frame
        Vector3 f0 = Camera.main.transform.forward; n = 0; MouseMove(new Vector2(20f, 0f)); while (Vector3.Angle(f0, Camera.main.transform.forward) < 0.01f && n < 30) { n++; yield return null; }
        int lookDelay = n; var turns = new List<float>(); f0 = Camera.main.transform.forward;
        for (int i = 0; i < 60; i++) { MouseMove(new Vector2(10f, 0f)); yield return null; turns.Add(Vector3.Angle(f0, Camera.main.transform.forward)); f0 = Camera.main.transform.forward; }
        MouseMove(Vector2.zero);
        p0 = Body.position; n = 0; Hold(Key.Space, true); while (Body.position.y - p0.y < 0.02f && n < 60) { n++; yield return null; } Hold(Key.Space, false); int jumpDelay = n; yield return Frames(60);
        Note("feel: walk starts after " + walkDelay + " frames, 1 m after " + (toMetre * 1000f).ToString("F0") + " ms, slides " + slide.ToString("F2") + " m after letting go; view turns after " + lookDelay + " frames; jump after " + jumpDelay + " frames (60 FPS, 1 frame is the minimum)");
        Note("feel: walking unevenness " + (Uneven(steps) * 100f).ToString("F0") + "%, turning unevenness " + (Uneven(turns) * 100f).ToString("F0") + "%, vertical camera jerk " + (bob * 1000f).ToString("F1") + " mm per frame");
        if (walkDelay > 6) AddIssue("feel", "walking starts only after " + walkDelay + " frames");
        if (lookDelay > 3) AddIssue("feel", "the view turns only after " + lookDelay + " frames");
        if (Uneven(turns) > 0.35f) AddIssue("feel", "camera jitter while turning evenly: " + (Uneven(turns) * 100f).ToString("F0") + "%");
        if (Uneven(steps) > 0.35f) AddIssue("feel", "camera moves unevenly while walking: " + (Uneven(steps) * 100f).ToString("F0") + "%");
        yield return Shot("after_feel_test");
    }
    /// <summary>Mean change between neighbours divided by the mean (first third left out: acceleration).</summary>
    private static float Uneven(List<float> v)
    {
        float sum = 0f, diff = 0f; int from = v.Count / 3;
        for (int i = from; i < v.Count; i++) { sum += v[i]; if (i > from) diff += Mathf.Abs(v[i] - v[i - 1]); }
        return sum < 1e-5f ? 0f : diff / sum;
    }
}
#endif
