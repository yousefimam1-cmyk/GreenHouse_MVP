using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Night light for the open world's places: hundreds of lamps are only glowing heads; the few nearest to the camera get a
/// real point light from a small pool (no shadows). Lamps fade in at dusk and out at dawn.
/// </summary>
[MazraaSystem(71)]
public class WorldLamps : MonoBehaviour
{
    public static WorldLamps Instance { get; private set; }
    private static readonly int[] pool = { 3, 5, 8, 10 };   // by graphics preset
    /// <summary>Lamps of the player's own farm (FarmYard).</summary>
    public static readonly List<Vector3> Home = new List<Vector3>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Home.Clear();
    private readonly List<Vector3> all = new List<Vector3>();
    private readonly List<Light> lights = new List<Light>();
    private readonly List<int> near = new List<int>();
    private float tick, level;
    public int Lit { get; private set; }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>0 by day, 1 at night (18:15 to 05:45).</summary>
    public static float Night(float hour) => hour >= 12f ? Mathf.Clamp01((hour - 17.75f) * 1.6f) : 1f - Mathf.Clamp01((hour - 5.25f) * 1.6f);

    private void Update()
    {
        var w = OpenWorld.Instance; var cam = FoliageGrass.ViewCamera();
        level = Night(TownLife.Hour);
        if (DayNightCycle.Instance != null && !DayNightCycle.Instance.IsNight) level = 0f;   // the sun is up: no lamps (they glowed along the road at noon when the town clock had not started)
        if (w == null || !w.IsBuilt || cam == null || level <= 0.01f) { if (Lit > 0) { foreach (var l in lights) if (l != null) l.enabled = false; Lit = 0; } return; }
        if ((tick -= Time.deltaTime) > 0f) return;
        tick = 0.3f;
        int n = pool[Mathf.Clamp(GraphicsEnhancer.Preset, 0, pool.Length - 1)]; Vector3 eye = cam.transform.position; all.Clear(); all.AddRange(Home); all.AddRange(w.LampSpots); var s = all;
        near.Clear();
        for (int i = 0; i < s.Count; i++)
        {
            float d = (s[i] - eye).sqrMagnitude; if (d > 110f * 110f) continue;
            int k = near.Count; while (k > 0 && (s[near[k - 1]] - eye).sqrMagnitude > d) k--;
            if (k < n) { near.Insert(k, i); if (near.Count > n) near.RemoveAt(n); }
        }
        while (lights.Count < near.Count)
        {
            var go = new GameObject("Place Lamp"); go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 17f; l.color = new Color(1f, 0.74f, 0.44f); l.shadows = LightShadows.None; lights.Add(l);
        }
        for (int i = 0; i < lights.Count; i++)
        {
            bool on = i < near.Count; lights[i].enabled = on;
            if (!on) continue;
            lights[i].transform.position = s[near[i]]; Rp.LegacyLight(lights[i], 1.1f * level);
        }
        Lit = near.Count;
    }
}
