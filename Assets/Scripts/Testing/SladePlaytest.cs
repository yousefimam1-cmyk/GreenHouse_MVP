#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

/// <summary>
/// Robot playtester "Slade": plays the real game through simulated keyboard and mouse input, takes named screenshots and
/// writes results.json (step, pass / fail, seconds, FPS, notes, issues) after every step. Started by PlaytestBoot only with
/// -mazraa-playtest. Arguments: -mazraa-scenario a[+b], -mazraa-lang en|ar, -mazraa-out folder, -mazraa-preset 0..3.
/// Every step has a real-time limit; a stuck or broken step is marked failed and the run goes on.
/// Whenever the robot helps itself (teleport, skipped days, money) it says so in the step's notes: those are not proof
/// that a player could do it. Files: this one (runner, input, pictures), SladePlaytestChecks (automatic checks),
/// SladePlaytestSteps (what is played).
/// </summary>
public partial class SladePlaytest : MonoBehaviour
{
    private class Issue { public string kind, detail, step, shot; public int count = 1; }
    private class StepResult { public string name, status = "pass", error = ""; public float seconds, fps; public bool helped; public List<string> notes = new List<string>(), shots = new List<string>(), wrong = new List<string>(); }
    private class StepFail : Exception { public StepFail(string m) : base(m) { } }

    private string dir, scenario = "smoke", lang = "en";
    private readonly List<StepResult> results = new List<StepResult>();
    private readonly List<Issue> issues = new List<Issue>();
    private readonly Dictionary<string, Issue> issueByKey = new Dictionary<string, Issue>();
    private StepResult step = new StepResult { name = "boot" };
    private int shotNo;
    private float runStart;
    private string lastShot = "";
    private bool finished;

    // ------------------------------------------------------------------ boot

    private void OnDestroy() => Application.logMessageReceived -= OnLog;

    private void Awake()
    {
        Application.runInBackground = true;
        Application.logMessageReceived += OnLog;
        try { InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; } catch (Exception e) { Debug.Log("[Playtest] focus setting: " + e.Message); }
        QualitySettings.vSyncCount = 0;
        dir = Arg("-mazraa-out", Path.Combine(Application.persistentDataPath, "playtest"));
        scenario = Arg("-mazraa-scenario", scenario);
        lang = Arg("-mazraa-lang", lang);
        Directory.CreateDirectory(dir);
        int preset;
        if (int.TryParse(Arg("-mazraa-preset", ""), out preset)) PlayerPrefs.SetInt("mazraa.settings.graphics", preset);
        runStart = Time.realtimeSinceStartup;
    }

    private static string Arg(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
    }

    private IEnumerator Start()
    {
        Debug.Log("[Playtest] " + scenario + " " + lang + " | " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType + " compute " + SystemInfo.supportsComputeShaders
            + " | " + Screen.width + "x" + Screen.height + " | " + SystemInfo.processorCount + " cores");
        foreach (string s in scenario.Split('+')) yield return Scenario(s);
        Finish();
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        WriteResults(true);
        Debug.Log("[Playtest] finished");
        Application.Quit();
    }

    // ------------------------------------------------------------------ step runner

    /// <summary>Run one step: exceptions, StepFail and the time limit end only this step. Nested IEnumerators are run by hand so they are covered too.</summary>
    private IEnumerator Step(string name, float limitSeconds, IEnumerator body)
    {
        step = new StepResult { name = name };
        results.Add(step);
        Debug.Log("[Playtest] >>> " + name);
        float t0 = Time.realtimeSinceStartup; int f0 = Time.renderedFrameCount;
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            object cur = null; bool moved;
            try
            {
                var top = stack.Peek();
                moved = top.MoveNext();
                if (moved) cur = top.Current;
            }
            catch (StepFail e) { step.status = "fail"; step.error = e.Message; break; }
            catch (Exception e) { step.status = "error"; step.error = e.GetType().Name + ": " + e.Message + " @ " + FirstLines(e.StackTrace, 3); break; }
            if (!moved) { stack.Pop(); continue; }
            if (Time.realtimeSinceStartup - t0 > limitSeconds) { step.status = "timeout"; step.error = "stopped after " + limitSeconds.ToString("F0") + " s"; break; }
            var inner = cur as IEnumerator;
            if (inner != null) { stack.Push(inner); continue; }
            yield return cur;
        }
        ReleaseAll();
        if (step.wrong.Count > 0)
        {   // the step did what it should, but something wrong was seen on the way: that is not a pass
            if (step.status == "pass") step.status = "fail";
            step.error += (step.error == "" ? "" : " | ") + step.wrong.Count + " wrong: " + string.Join("; ", step.wrong.GetRange(0, Mathf.Min(4, step.wrong.Count)).ToArray());
        }
        if (step.status == "pass" && step.helped) step.status = "helped";   // worked only because the robot helped itself: no proof for a player
        if (step.status != "pass" && step.status != "helped") { yield return null; yield return RawShot(name + "_" + step.status.ToUpperInvariant()); }
        step.seconds = Time.realtimeSinceStartup - t0;
        step.fps = (Time.renderedFrameCount - f0) / Mathf.Max(0.01f, step.seconds);
        Debug.Log("[Playtest] <<< " + name + " " + step.status + " " + step.seconds.ToString("F0") + "s " + step.error);
        WriteResults(false);
    }

    private void Note(string s) { step.notes.Add(s); if (s.StartsWith("robot help")) step.helped = true; Debug.Log("[Playtest] note: " + s); }
    private static void Fail(string s) { throw new StepFail(s); }
    private static void Need(bool ok, string what) { if (!ok) throw new StepFail(what); }
    /// <summary>A wrong thing that does not stop the step.</summary>
    private void Expect(bool ok, string what) { if (!ok) { step.status = "fail"; step.error += (step.error == "" ? "" : " | ") + what; Debug.Log("[Playtest] expected: " + what); } }

    /// <summary>Kinds that make a step fail even when it did its job. The others (stuck, floating, under-ground) are suspects: look at the picture.</summary>
    private static readonly string[] Hard = { "exception", "error", "pink", "black-picture", "white-picture", "flat-picture", "camera-inside", "film-blocked", "material", "terrain-material", "ui-overlap", "ui-off-screen", "ui-truncated",
        "ui-text-taller-than-box", "ui-text-wider-than-box", "missing-glyph", "wrong-currency", "nan", "fell-through", "wedged", "invisible", "wheel", "not-translated", "feel" };

    private void AddIssue(string kind, string detail)
    {
        string key = kind + "|" + detail; Issue i;
        if (issueByKey.TryGetValue(key, out i)) { i.count++; return; }
        i = new Issue { kind = kind, detail = detail, step = step.name, shot = lastShot };
        issueByKey[key] = i;
        if (issues.Count < 600) issues.Add(i);
        if (Array.IndexOf(Hard, kind) >= 0) step.wrong.Add(kind + ": " + (detail.Length > 150 ? detail.Substring(0, 150) : detail));
    }

    private void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        if (type == LogType.Warning)
        {
            if (msg.IndexOf("character with Unicode", StringComparison.OrdinalIgnoreCase) >= 0) AddIssue("missing-glyph", FirstLines(msg, 1));
            return;
        }
        AddIssue(type == LogType.Exception ? "exception" : "error", FirstLines(msg, 2) + (string.IsNullOrEmpty(stack) ? "" : " @ " + FirstLines(stack, 6)));
    }

    private static string FirstLines(string s, int n)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var l = s.Trim().Split('\n');
        return string.Join(" / ", l, 0, Mathf.Min(n, l.Length));
    }

    // ------------------------------------------------------------------ time and pictures

    /// <summary>Game time per frame is fixed, so the game behaves the same however slowly the software renderer draws.</summary>
    private void Pace(float dt, int drawEvery)
    {
        if (recording) { dt = 1f / ClipFps; drawEvery = 1; }   // a clip keeps its 60 frames per game second
        if (liveClock) dt = 0f;   // two games share the real clock (scenarios coop_*)
        paceDt = dt; Time.captureDeltaTime = Time.timeScale == 0f ? 0f : dt;   // paused game: menus and films run on real time
        OnDemandRendering.renderFrameInterval = Mathf.Max(1, drawEvery);
    }
    private float paceDt;
    private void Fast() => Pace(0.05f, 20);
    private void RealTime() => Pace(0f, 1);

    private IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    /// <summary>Let game seconds pass (menus stop game time: use Real there).</summary>
    private IEnumerator Game(float seconds)
    {
        float t0 = Time.time, r0 = Time.realtimeSinceStartup;
        while (Time.time - t0 < seconds)
        {
            if (Time.timeScale == 0f && Time.realtimeSinceStartup - r0 > 10f) { Note("game time stands still"); yield break; }
            yield return null;
        }
    }
    private IEnumerator Real(float seconds) { float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < seconds) yield return null; }

    private IEnumerator Until(Func<bool> ok, float realSeconds, string what, bool must = true)
    {
        float t0 = Time.realtimeSinceStartup;
        while (!ok())
        {
            if (Time.realtimeSinceStartup - t0 > realSeconds) { if (must) Fail("waited " + realSeconds.ToString("F0") + " s for " + what); else Note("never happened: " + what); yield break; }
            yield return null;
        }
    }

    /// <summary>Picture + UI checks. settle: frames drawn first (exposure, shadows, panels).</summary>
    private IEnumerator Shot(string name, int settle = 4, bool checkUi = true)
    {
        int was = OnDemandRendering.renderFrameInterval;
        OnDemandRendering.renderFrameInterval = 1;
        yield return Frames(settle);
        yield return RawShot(name);
        if (checkUi) CheckUi();
        CheckPlayer(); CheckView();
        OnDemandRendering.renderFrameInterval = was;
    }

    private IEnumerator RawShot(string name)
    {
        SkipFrames(4);
        OnDemandRendering.renderFrameInterval = 1;
        yield return new WaitForEndOfFrame();
        string file = (++shotNo).ToString("00") + "_" + name + ".jpg";
        Texture2D tex = null;
        try
        {
            tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToJPG(step.name == "menus" ? 98 : 85));
            lastShot = file;
            step.shots.Add(file);
            CheckPicture(tex);
        }
        catch (Exception e) { Note("screenshot failed: " + e.Message); }
        if (tex != null) Destroy(tex);
    }

    // ------------------------------------------------------------------ simulated input

    private readonly HashSet<Key> down = new HashSet<Key>();

    private void SendKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) kb = InputSystem.AddDevice<Keyboard>();
        var a = new Key[down.Count]; down.CopyTo(a);
        InputSystem.QueueStateEvent(kb, new KeyboardState(a));
    }
    private void Hold(Key k, bool on) { if (on ? down.Add(k) : down.Remove(k)) SendKeys(); }
    private void ReleaseAll() { if (down.Count > 0) { down.Clear(); SendKeys(); } }

    /// <summary>Tap a key: down one frame, up the next, then a frame for the game to react.</summary>
    private IEnumerator Press(Key k, int heldFrames = 1)
    {
        doing = "key " + k;
        // nothing is drawn while a key goes down and up: a software frame of 0.7 s would turn a tap into a hold (V folds, Enter buys a cow)
        int was = OnDemandRendering.renderFrameInterval; OnDemandRendering.renderFrameInterval = 1000;
        yield return Frames(3);
        Hold(k, true);
        yield return Frames(heldFrames + 1);
        Hold(k, false);
        yield return Frames(3);
        OnDemandRendering.renderFrameInterval = was;
    }

    private void MouseMove(Vector2 delta)
    {
        var m = Mouse.current;
        if (m == null) m = InputSystem.AddDevice<Mouse>();
        InputSystem.QueueStateEvent(m, new MouseState { position = new Vector2(Screen.width / 2f, Screen.height / 2f), delta = delta });
    }

    // ------------------------------------------------------------------ results

    private static string J(string s)
    {
        var b = new StringBuilder("\"");
        foreach (char c in s ?? "")
            switch (c)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': break;
                case '\t': b.Append(' '); break;
                default: if (c < ' ') b.Append(' '); else b.Append(c); break;
            }
        return b.Append('"').ToString();
    }
    private static string N(float f) => float.IsNaN(f) || float.IsInfinity(f) ? "-1" : f.ToString("0.##", CultureInfo.InvariantCulture);
    private static string List(List<string> l) { var b = new StringBuilder("["); for (int i = 0; i < l.Count; i++) b.Append(i > 0 ? "," : "").Append(J(l[i])); return b.Append(']').ToString(); }

    private void WriteResults(bool done)
    {
        var b = new StringBuilder();
        b.Append("{\"scenario\":").Append(J(scenario)).Append(",\"language\":").Append(J(lang)).Append(",\"finished\":").Append(done ? "true" : "false")
         .Append(",\"version\":").Append(J(Application.version)).Append(",\"gpu\":").Append(J(SystemInfo.graphicsDeviceName)).Append(",\"resolution\":").Append(J(Screen.width + "x" + Screen.height))
         .Append(",\"seconds\":").Append(N(Time.realtimeSinceStartup - runStart)).Append(",\n\"steps\":[");
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            b.Append(i > 0 ? ",\n" : "\n").Append("{\"step\":").Append(J(r.name)).Append(",\"status\":").Append(J(r.status)).Append(",\"seconds\":").Append(N(r.seconds)).Append(",\"fps\":").Append(N(r.fps))
             .Append(",\"error\":").Append(J(r.error)).Append(",\"notes\":").Append(List(r.notes)).Append(",\"shots\":").Append(List(r.shots)).Append(",\"smooth\":").Append(SmoothJson(r)).Append('}');
        }
        b.Append("],\n\"stuck\":").Append(List(stuck)).Append(",\n\"issues\":[");
        for (int i = 0; i < issues.Count; i++)
        {
            var s = issues[i];
            b.Append(i > 0 ? ",\n" : "\n").Append("{\"kind\":").Append(J(s.kind)).Append(",\"count\":").Append(s.count).Append(",\"step\":").Append(J(s.step)).Append(",\"shot\":").Append(J(s.shot)).Append(",\"detail\":").Append(J(s.detail)).Append('}');
        }
        b.Append("]}\n");
        try { File.WriteAllText(Path.Combine(dir, "results.json"), b.ToString()); } catch (Exception e) { Debug.Log("[Playtest] results: " + e.Message); }
    }
}
#endif
