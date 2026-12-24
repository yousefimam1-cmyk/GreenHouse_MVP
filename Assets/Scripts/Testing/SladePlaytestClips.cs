#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Debug = UnityEngine.Debug;

/// <summary>Gameplay footage at a true 60 frames per game second. Game time per frame is fixed at 1/60 s and every frame is drawn
/// and piped to ffmpeg, so the clip is smooth however slowly the software renderer draws. It shows motion, not real GPU speed.
/// clip_*.csv has the camera per frame; Tests/playtest/motion.py finds jitter, frozen frames and flicker in it.</summary>
public partial class SladePlaytest
{
    private const int ClipFps = 60;
    private Process enc; private StreamWriter track; private bool recording;

    private IEnumerator Clip(string name, float gameSeconds, IEnumerator action)
    {
        string file = Path.Combine(dir, "clip_" + name + ".mp4");
        var p = new ProcessStartInfo("ffmpeg", string.Format("-loglevel error -y -f rawvideo -pix_fmt rgb24 -video_size {0}x{1} -framerate {2} -i - -vf vflip -c:v libx264 -preset veryfast -crf 23 -pix_fmt yuv420p \"{3}\"", Screen.width, Screen.height, ClipFps, file))
            { UseShellExecute = false, RedirectStandardInput = true };
        enc = Process.Start(p);
        track = new StreamWriter(Path.Combine(dir, "clip_" + name + ".csv")); track.WriteLine("frame,t,cx,cy,cz,yaw,pitch,bx,by,bz");
        recording = true; Pace(1f / ClipFps, 1);
        var act = action != null ? StartCoroutine(action) : null;
        float r0 = Time.realtimeSinceStartup; int n = 0, want = Mathf.RoundToInt(gameSeconds * ClipFps);
        var eof = new WaitForEndOfFrame();
        while (n < want && Time.realtimeSinceStartup - r0 < 1700f)
        {
            yield return eof;
            if (Time.timeScale == 0f) continue;       // a menu or film stops game time
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(), rgb = tex;
            if (tex.format != TextureFormat.RGB24) { rgb = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false); rgb.SetPixels32(tex.GetPixels32()); }
            byte[] raw = rgb.GetRawTextureData();
            enc.StandardInput.BaseStream.Write(raw, 0, rgb.width * rgb.height * 3);
            if (rgb != tex) Destroy(rgb); Destroy(tex);
            var cam = ViewCamera(); var c = cam != null ? cam.transform.position : Vector3.zero; var e = cam != null ? cam.transform.eulerAngles : Vector3.zero;
            var b = Body != null ? Body.position : Vector3.zero;
            track.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4},{3:F4},{4:F4},{5:F3},{6:F3},{7:F4},{8:F4},{9:F4}", n, Time.time, c.x, c.y, c.z, e.y, e.x, b.x, b.y, b.z));
            n++;
        }
        recording = false; if (act != null) StopCoroutine(act); ReleaseAll();
        enc.StandardInput.BaseStream.Flush(); enc.StandardInput.Close(); enc.WaitForExit(60000); enc = null; track.Dispose(); track = null;
        Note(name + ": " + n + " frames at " + ClipFps + " fps in " + (Time.realtimeSinceStartup - r0).ToString("F0") + " s");
        Expect(n >= want, "clip " + name + " stopped after " + n + " of " + want + " frames"); Fast();
    }

    /// <summary>The camera the player looks through: in a vehicle it is not Camera.main (the driving clips had no camera numbers at all).</summary>
    private static Camera ViewCamera()
    {
        if (Camera.main != null) return Camera.main;
        Camera best = null; foreach (var c in Camera.allCameras) if (c.isActiveAndEnabled && c.targetTexture == null && (best == null || c.depth > best.depth)) best = c;
        return best;
    }

    /// <summary>One activity per machine: "clip_walk", "clip_greenhouse", ... so full-length clips fit in one run.</summary>
    private IEnumerator Clips(string which)
    {
        switch (which)
        {
            case "clip_walk": yield return Step(which, 1800f, Clip("walk_look", 12f, WalkLook())); break;
            case "clip_greenhouse": yield return Step("start_the_well", 240f, WellBody()); yield return Step(which, 1800f, Clip("greenhouse", 12f, WalkInto())); break;
            case "clip_tractor": yield return Step("enter_tractor", 300f, EnterBody(true)); yield return Step(which, 2000f, Clip("tractor", 14f, DriveAbout())); break;
            case "clip_truck": yield return Step("enter_truck", 300f, EnterBody(false)); yield return Step(which, 2000f, Clip("truck", 14f, DriveAbout())); break;
            case "clip_storm": yield return Step(which, 1800f, Clip("storm_walk", 14f, StormWalk())); break;
            case "clip_day": yield return Step(which, 1800f, Clip("day_in_12s", 12f, DayPass())); break;
            case "clip_night": yield return Step(which, 1800f, Clip("night_walk", 10f, AtHour(0.75f, Weather.Sunny))); break;
            case "clip_rain": yield return Step(which, 1800f, Clip("rain_walk", 10f, AtHour(0.3f, Weather.Rain))); break;
        }
    }
    /// <summary>What a person does with one hand on the mouse: walk, sweep the view gently both ways, sprint, jump.</summary>
    private IEnumerator WalkLook()
    {
        Hold(Key.W, true); float t0 = Time.time;
        while (true)
        {
            float t = Time.time - t0;
            MouseMove(new Vector2(Mathf.Sin(t * 0.9f) * 7f, Mathf.Sin(t * 0.5f) * 1.2f));
            Hold(Key.LeftShift, t > 5f && t < 8.5f); Hold(Key.Space, t > 9f && t < 9.1f);
            yield return null;
        }
    }
    private IEnumerator WalkInto()
    {
        var bed = Nearest<Cropbed>(Body.position, b => true);
        if (bed != null) { Vector3 at = bed.transform.position; yield return Walk(at, 3f, 9f); yield return Aim(() => at, 2f, 60); }
        yield return WalkLook();
    }
    private IEnumerator DriveAbout()
    {
        float t0 = Time.time;
        while (true) { float t = Time.time - t0; Hold(Key.W, t < 11f); Hold(Key.D, t > 3f && t < 5f); Hold(Key.A, t > 6f && t < 8f); Hold(Key.Space, t > 11.5f); yield return null; }
    }
    private IEnumerator DayPass()
    {
        var c = WorldClock.Instance; float t0 = Time.time;
        while (true) { c.ApplyRemote(c.Day, Mathf.Repeat((Time.time - t0) / 12f, 1f), Weather.Sunny); yield return null; }
    }
    private IEnumerator AtHour(float h, Weather w) { var c = WorldClock.Instance; c.ApplyRemote(c.Day, h, w); yield return WalkLook(); }
}
#endif
