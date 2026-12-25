using System;
using System.Collections.Generic;
using UnityEngine;

// Data-driven cutscenes: Resources/Data/Cutscenes/*.json (loaded in file-name order, like every data pack).
// A cutscene is a list of shots; a shot moves a camera between two points around an anchor and shows one caption.
//   anchor      player | farm | well | market | field | vehicle | truck | world   (world = absolute coordinates)
//   from / to   camera offset from the anchor in metres, in the anchor's own heading (z = in front of it)
//   lookAnchor  what the camera looks at (default: the shot's anchor) + look offset
//   duration    seconds; stretched when the caption needs longer to read (CutsceneMath.ShotSeconds)
//   ease        inout | out | linear          cut: fade | cut (how the shot starts)
//   en / ar     caption (plain text, no rich-text tags)
[Serializable] public class CutVec { public float x, y, z; }

[Serializable]
public class CutShot
{
    public string anchor = "player", lookAnchor = "";
    public CutVec from, to, look;
    public float duration = 4f, fovFrom = 50f, fovTo = 50f;
    public string ease = "inout", cut = "fade";
    public string en = "", ar = "";
}

[Serializable]
public class CutsceneDef
{
    public string id = "";
    /// <summary>newGame | firstHarvest | firstVehicle | dayEnd | sandstorm | missionsDone | "" (only played by code / the editor menu).</summary>
    public string trigger = "";
    /// <summary>Region id this cutscene belongs to ("" = every map).</summary>
    public string region = "";
    public bool once = true, pauseWorld = false, letterbox = true;
    public CutShot[] shots;
}

[Serializable] public class CutsceneFile { public CutsceneDef[] cutscenes; }

/// <summary>Camera pose of a shot at one moment.</summary>
public struct CutPose { public Vector3 position, lookAt; public float fov; }

/// <summary>Pure cutscene maths and data rules (no scene access): timing, poses, reduced motion, validation.</summary>
public static class CutsceneMath
{
    public const float MinShot = 1.5f, MaxShot = 14f, FadeSeconds = 0.45f, SkipGuard = 0.35f;
    public static readonly string[] Anchors = { "player", "farm", "yard", "well", "market", "field", "vehicle", "truck", "world" };
    public static readonly string[] Triggers = { "", "newGame", "firstHarvest", "firstVehicle", "dayEnd", "sandstorm", "missionsDone" };

    public static Vector3 V(CutVec v) => v == null ? Vector3.zero : new Vector3(v.x, v.y, v.z);

    /// <summary>Seconds a caption needs on screen: 1.2 s to find it + 0.35 s a word, at most 9 s.</summary>
    public static float ReadSeconds(string caption)
    {
        int words = ArabicLayout.WordCount(caption);
        return words == 0 ? 0f : Mathf.Min(9f, 1.2f + 0.35f * words);
    }

    /// <summary>How long a shot really plays: its duration, never shorter than the longer caption needs.</summary>
    public static float ShotSeconds(CutShot s)
    {
        if (s == null) return 0f;
        float read = Mathf.Max(ReadSeconds(s.en), ReadSeconds(s.ar));
        return Mathf.Clamp(Mathf.Max(s.duration, read), MinShot, MaxShot);
    }

    public static float TotalSeconds(CutsceneDef c)
    {
        float t = 0f;
        if (c != null && c.shots != null) foreach (var s in c.shots) t += ShotSeconds(s);
        return t;
    }

    /// <summary>
    /// Pose at t (0..1) of a shot. origin / yaw: the anchor; lookOrigin: the look anchor. Reduce motion: the camera
    /// stands still on the shot's final framing (no travel, no zoom); shots then change with a fade.
    /// </summary>
    public static CutPose Pose(CutShot s, float t, Vector3 origin, float yawDegrees, Vector3 lookOrigin, bool reduceMotion)
    {
        float k = reduceMotion ? 1f : UiEase.ByName(s.ease, t);
        var rot = Quaternion.Euler(0f, yawDegrees, 0f);
        Vector3 from = origin + rot * V(s.from), to = origin + rot * V(s.to);
        return new CutPose
        {
            position = Vector3.Lerp(from, to, k),
            lookAt = lookOrigin + V(s.look),
            fov = Mathf.Lerp(s.fovFrom, s.fovTo, k),
        };
    }

    /// <summary>The caption in the current language (falls back to the other one when a line is missing).</summary>
    public static string Caption(CutShot s, bool arabic)
    {
        if (s == null) return "";
        string a = Loc.Of(s.ar ?? ""), e = s.en ?? "";
        return arabic ? (a != "" ? a : e) : (e != "" ? e : a);
    }

    /// <summary>Problems in the data (empty = fine). Used by the headless tests and the editor menu.</summary>
    public static List<string> Validate(IList<CutsceneDef> all)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>();
        if (all == null) return errors;
        foreach (var c in all)
        {
            if (c == null) { errors.Add("null cutscene"); continue; }
            string n = "[" + c.id + "] ";
            if (string.IsNullOrEmpty(c.id)) errors.Add("cutscene without an id");
            else if (!ids.Add(c.id)) errors.Add(n + "duplicate id");
            if (Array.IndexOf(Triggers, c.trigger ?? "") < 0) errors.Add(n + "unknown trigger '" + c.trigger + "'");
            if (c.shots == null || c.shots.Length == 0) { errors.Add(n + "no shots"); continue; }
            if (TotalSeconds(c) > 45f) errors.Add(n + "longer than 45 s (" + TotalSeconds(c).ToString("F0") + " s)");
            for (int i = 0; i < c.shots.Length; i++)
            {
                var s = c.shots[i]; string sn = n + "shot " + (i + 1) + ": ";
                if (s == null) { errors.Add(sn + "null"); continue; }
                if (Array.IndexOf(Anchors, s.anchor ?? "") < 0) errors.Add(sn + "unknown anchor '" + s.anchor + "'");
                if (!string.IsNullOrEmpty(s.lookAnchor) && Array.IndexOf(Anchors, s.lookAnchor) < 0) errors.Add(sn + "unknown lookAnchor '" + s.lookAnchor + "'");
                if (s.duration <= 0f) errors.Add(sn + "duration must be above 0");
                if (s.fovFrom < 15f || s.fovFrom > 90f || s.fovTo < 15f || s.fovTo > 90f) errors.Add(sn + "fov outside 15..90");
                if ((s.en ?? "") == "" != ((s.ar ?? "") == "")) errors.Add(sn + "caption needs both en and ar");
                foreach (string cap in new[] { s.en ?? "", s.ar ?? "" })
                {
                    if (cap.IndexOf('<') >= 0) errors.Add(sn + "captions are plain text (no tags)");
                    if (ArabicLayout.WordCount(cap) > 16) errors.Add(sn + "caption over 16 words");
                }
                string ar = s.ar ?? "";
                if (ar.IndexOf('.') >= 0 || ar.IndexOf('\u2026') >= 0) errors.Add(sn + "Arabic caption has a full stop or an ellipsis");
                bool sameAnchor = string.IsNullOrEmpty(s.lookAnchor) || s.lookAnchor == s.anchor;
                if (sameAnchor && (V(s.from) == V(s.look) || V(s.to) == V(s.look))) errors.Add(sn + "camera sits on its own look point");
            }
        }
        return errors;
    }
}

/// <summary>Loads the cutscene packs once.</summary>
public static class CutsceneLibrary
{
    private static List<CutsceneDef> all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all = null; }

    public static IList<CutsceneDef> All
    {
        get
        {
            if (all == null)
            {
                all = new List<CutsceneDef>();
                foreach (var f in DataPacks.LoadAs<CutsceneFile>("Cutscenes"))
                    if (f.cutscenes != null)
                        foreach (var c in f.cutscenes)
                            if (c != null && !string.IsNullOrEmpty(c.id)) { all.RemoveAll(x => x.id == c.id); all.Add(c); }   // a later pack replaces an id
            }
            return all;
        }
    }

    public static CutsceneDef Find(string id)
    {
        foreach (var c in All) if (c.id == id) return c;
        return null;
    }

    /// <summary>The cutscene a trigger plays on this map: the region's own one wins over the general one.</summary>
    public static CutsceneDef ForTrigger(string trigger, string regionId)
    {
        CutsceneDef general = null;
        foreach (var c in All)
        {
            if (c.trigger != trigger) continue;
            if (!string.IsNullOrEmpty(c.region)) { if (c.region == regionId) return c; }
            else if (general == null) general = c;
        }
        return general;
    }
}
