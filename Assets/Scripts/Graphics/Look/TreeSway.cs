using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trees move in the wind. HDRP/Lit has no wind of its own, so the trees near the eye lean and rock as a whole about their foot:
/// gusts travel over the land with the wind, every tree has its own beat. Only the nearest ones (Max per preset, within Reach)
/// are turned; further out nobody sees half a degree. Off on Low and with Reduce motion. Trees add themselves (TreeModels.Dress).
/// </summary>
[MazraaSystem(76)]
public class TreeSway : MonoBehaviour
{
    public const float Reach = 65f;
    private struct Tree { public Transform t; public Quaternion rest; public Vector3 pos, axis; public float beat, stiff; }
    private static readonly List<Transform> all = new List<Transform>();
    private readonly List<Tree> near = new List<Tree>(96);
    private readonly HashSet<Transform> has = new HashSet<Transform>();
    private int cursor;
    public static int Known => all.Count;
    public int Moving => near.Count;
    public static int Max(int preset) => preset <= 0 ? 0 : preset == 1 ? 24 : preset == 2 ? 48 : 80;
    private static readonly Vector3 WindDir = new Vector3(-0.6f, 0f, -0.8f);   // as DesertWeatherFX

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    /// <summary>A tree whose origin is its foot.</summary>
    public static void Add(Transform t) { if (t != null) all.Add(t); }

    /// <summary>Lean in degrees at a place: wind 0..1, t seconds.</summary>
    public static float Lean(float wind, float t, Vector3 p, float beat)
    {
        float along = p.x * WindDir.x + p.z * WindDir.z;
        float gust = 0.5f + 0.5f * Mathf.Sin(t * 0.55f - along * 0.05f) * Mathf.Sin(t * 0.21f - along * 0.017f + 1.3f);
        return Mathf.Lerp(0.35f, 2.4f, wind) * (0.25f + 0.75f * gust) + Mathf.Lerp(0.16f, 0.7f, wind) * Mathf.Sin(t * (1.3f + 0.5f * beat) + beat * 6.28f);
    }

    private void LateUpdate()
    {
        int max = GameSettings.ReduceMotion ? 0 : Max(GraphicsEnhancer.Preset);
        var cam = max > 0 ? FoliageGrass.ViewCamera() : null;
        if (cam == null) { if (near.Count > 0) Rest(); return; }
        Vector3 eye = cam.transform.position;
        // look at a few known trees a frame, so thousands cost nothing
        for (int n = Mathf.Min(40, all.Count); n > 0 && all.Count > 0; n--)
        {
            cursor = (cursor + 1) % all.Count; var t = all[cursor];
            if (t == null) { all[cursor] = all[all.Count - 1]; all.RemoveAt(all.Count - 1); continue; }
            if (near.Count >= max || has.Contains(t)) continue;
            Vector3 p = t.position; if (Far(p, eye, Reach)) continue;
            var parent = t.parent != null ? t.parent.rotation : Quaternion.identity;
            float beat = Mathf.Abs(p.x * 0.371f + p.z * 0.173f) % 1f;
            near.Add(new Tree { t = t, rest = t.localRotation, pos = p, axis = Quaternion.Inverse(parent) * Vector3.Cross(Vector3.up, WindDir), beat = beat, stiff = 0.8f + 0.4f * beat });
            has.Add(t);
        }
        float wind = Mathf.Clamp01(DesertWeatherFX.Wind01), now = Time.time;
        for (int i = near.Count - 1; i >= 0; i--)
        {
            var k = near[i];
            if (k.t == null || i >= max || Far(k.pos, eye, Reach * 1.15f)) { if (k.t != null) k.t.localRotation = k.rest; has.Remove(k.t); near[i] = near[near.Count - 1]; near.RemoveAt(near.Count - 1); continue; }
            k.t.localRotation = Quaternion.AngleAxis(Lean(wind, now, k.pos, k.beat) * k.stiff, k.axis) * k.rest;
        }
    }

    private void Rest() { foreach (var k in near) if (k.t != null) k.t.localRotation = k.rest; near.Clear(); has.Clear(); }
    private void OnDisable() => Rest();
    private static bool Far(Vector3 a, Vector3 b, float r) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z > r * r; }
}
