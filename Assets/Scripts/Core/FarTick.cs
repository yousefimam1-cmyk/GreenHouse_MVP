using UnityEngine;

/// <summary>
/// Things far from the camera move with fewer, longer steps: full rate up to Near, every 4th frame to Far, every 12th
/// beyond. Dt returns 0 while a step is skipped, then all the time that passed (so speeds stay the same).
/// </summary>
public static class FarTick
{
    public const float Near = 45f, Far = 120f;
    private static Vector3 eye; private static int eyeFrame = -1; private static bool has;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { eyeFrame = -1; has = false; }

    /// <summary>Frames between two steps at a squared distance.</summary>
    public static int Every(float sqrDistance) => sqrDistance < Near * Near ? 1 : sqrDistance < Far * Far ? 4 : 12;

    public static float Dt(ref float saved, Vector3 at, int id)
    {
        int f = Time.frameCount;
        if (f != eyeFrame) { eyeFrame = f; var c = FoliageGrass.ViewCamera(); has = c != null; if (has) eye = c.transform.position; }
        saved += Time.deltaTime;
        int n = has ? Every((at - eye).sqrMagnitude) : 1;
        if (n > 1 && (f + (id & 0xff)) % n != 0) return 0f;   // spread over the frames, not all in the same one
        float dt = Mathf.Min(saved, 0.5f); saved = 0f;
        return dt;
    }
}
