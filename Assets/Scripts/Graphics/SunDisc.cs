using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The sun (and moon) as a soft bright disc in the sky. The gradient sky has no sun of its own, so the day had no light
/// source to look at. A procedural SRP lens flare element (a circle, no texture) on the one sun / moon light: it sits at the
/// light's direction, is hidden behind hills and buildings, and is not washed out by the haze. DayNightCycle sets its
/// strength (0 while the light changes sides at the horizon).
/// </summary>
public static class SunDisc
{
    private static LensFlareComponentSRP flare;
    private static LensFlareDataSRP data;
    /// <summary>Disc strength now (tests).</summary>
    public static float Strength { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { flare = null; data = null; Strength = 0f; }

    /// <summary>Attach to the sun light (once per light) and set the strength: about 1 for the noon sun, 0.35 for the moon.</summary>
    public static void Set(Light sun, float strength)
    {
        Strength = strength;
        if (sun == null || !Rp.IsHdrp) return;
        if (flare == null || flare.gameObject != sun.gameObject)
        {
            flare = sun.GetComponent<LensFlareComponentSRP>();
            if (flare == null) flare = sun.gameObject.AddComponent<LensFlareComponentSRP>();
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
                data.name = "Mazraa sun disc (runtime)";
                var core = new LensFlareDataElementSRP { flareType = SRPLensFlareType.Circle, localIntensity = 3f, uniformScale = 0.45f, fallOff = 0.6f, edgeOffset = 0.25f, count = 1, modulateByLightColor = false, tint = Color.white };
                var glow = new LensFlareDataElementSRP { flareType = SRPLensFlareType.Circle, localIntensity = 0.12f, uniformScale = 3.2f, fallOff = 2.5f, edgeOffset = 0.9f, count = 1, modulateByLightColor = false, tint = Color.white };
                data.elements = new[] { core, glow };
            }
            flare.lensFlareData = data;
            flare.useOcclusion = true;
            flare.allowOffScreen = false;
            flare.scale = 1f;
        }
        var tint = Color.Lerp(Color.white, sun.color, 0.7f);   // near white at noon, the light's own orange at dawn and dusk, pale blue for the moon
        if (data != null && data.elements != null) for (int i = 0; i < data.elements.Length; i++) data.elements[i].tint = tint;
        if (data != null && data.elements != null) data.elements[0].localIntensity = PhysicalSky.On ? 0f : 3f;   // the real sky draws its own disc: only the glow stays
        flare.intensity = Mathf.Max(0f, strength);
        flare.enabled = strength > 0.01f;
    }
}
