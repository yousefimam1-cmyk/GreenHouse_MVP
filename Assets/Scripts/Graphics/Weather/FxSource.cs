using System.Collections.Generic;
using UnityEngine;

public enum FxSourceKind { CampFire, OvenSmoke, Chimney, Lantern, Torch }

/// <summary>
/// A place that burns, smokes or glows. Put one on anything: FxSource.Add(transform, FxSourceKind.CampFire, new Vector3(0, 0.2f, 0)).
/// It owns no particles (FarmFx feeds all of them from the shared pool, only near the camera) and at most one small light
/// without shadows, for fires, at night. Calm effects: the light stays steady.
/// </summary>
public class FxSource : MonoBehaviour
{
    public static readonly List<FxSource> All = new List<FxSource>();
    public FxSourceKind kind;
    public Vector3 offset;
    public float size = 1f;
    /// <summary>Turn a fire off and on (an oven that is not in use).</summary>
    public bool burning = true;
    /// <summary>0..24 clock hours it is lit; equal = always.</summary>
    public float fromHour, toHour;
    private Light lamp; private float lampBase, phase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    public static FxSource Add(Transform on, FxSourceKind kind, Vector3 offset, float size = 1f)
    {
        var s = on.gameObject.AddComponent<FxSource>();
        s.kind = kind; s.offset = offset; s.size = size;
        return s;
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); phase = FxRandom.Value * 10f; }
    private void OnDisable() { All.Remove(this); if (lamp != null) lamp.enabled = false; }
    private void OnDestroy() => All.Remove(this);

    public Vector3 Point => transform.TransformPoint(offset);
    public bool Fire => kind == FxSourceKind.CampFire || kind == FxSourceKind.Torch;

    /// <summary>Lit at this clock hour (0..24)?</summary>
    public bool Lit(float hour)
    {
        if (!burning) return false;
        if (Mathf.Abs(fromHour - toHour) < 0.01f) return true;
        return fromHour < toHour ? hour >= fromHour && hour < toHour : hour >= fromHour || hour < toHour;
    }

    /// <summary>Brightness of the flame light around 1: slow, small waves (never a flicker that could disturb).</summary>
    public static float Flicker(float t, bool calm) => calm ? 1f : 1f + 0.08f * Mathf.Sin(t * 5.1f) + 0.05f * Mathf.Sin(t * 8.7f + 1.3f);

    public void Glow(bool on, bool calm)
    {
        if (!Fire) return;
        if (on && lamp == null)
        {
            var go = new GameObject("Fire light"); go.transform.SetParent(transform, false); go.transform.localPosition = offset + Vector3.up * 0.5f * size;
            lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 9f * size; lamp.color = new Color(1f, 0.58f, 0.26f); lamp.shadows = LightShadows.None;
            Rp.LegacyLight(lamp, 1.6f * size); lampBase = lamp.intensity;
        }
        if (lamp == null) return;
        if (lamp.enabled != on) lamp.enabled = on;
        if (on) lamp.intensity = lampBase * Flicker(Time.time + phase, calm);
    }
}
