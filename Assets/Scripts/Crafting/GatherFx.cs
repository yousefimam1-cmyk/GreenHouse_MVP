using UnityEngine;

/// <summary>
/// What a hit feels like on this machine: the tool in hand (first person), chips that fly and fall, a shake of the spot, a
/// dry sound per material. Everything is pooled: no garbage while working. Reduce motion: no shake, fewer chips.
/// </summary>
public class GatherFx
{
    private const int Chips = 18;
    private readonly Transform[] chip = new Transform[Chips];
    private readonly Renderer[] look = new Renderer[Chips];
    private readonly Vector3[] speed = new Vector3[Chips];
    private readonly float[] life = new float[Chips];
    private readonly GameObject root; private readonly AudioSource audio;
    private GameObject hand; private string handKey; private float shown;
    private Transform shaking; private Vector3 rest; private float shake; private int next;

    public GatherFx(Transform host)
    {
        root = new GameObject("Gather FX"); root.transform.SetParent(host, false);
        audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false; audio.spatialBlend = 1f; audio.minDistance = 2f; audio.maxDistance = 30f;
        for (int i = 0; i < Chips; i++)
        {
            var g = Build.Part(PrimitiveType.Cube, root.transform, Vector3.zero, Vector3.one * 0.05f, Build.Mat(new Color(0.5f, 0.5f, 0.5f), 0.1f), "Chip");
            chip[i] = g.transform; look[i] = g.GetComponent<MeshRenderer>(); g.SetActive(false);
        }
    }
    public void Dispose() { if (hand != null) Object.Destroy(hand); }

    /// <summary>Bring the tool up (third person: the character's own animation, see GatherNodes.SwingTool).</summary>
    public void Hold(string kind, int tier)
    {
        var cam = Camera.main;
        shown = 1.2f;
        if (cam == null || GameSettings.ThirdPerson) { Drop(); return; }
        string key = kind + tier;
        if (hand != null && handKey == key) { hand.SetActive(true); return; }
        Drop();
        handKey = key;
        hand = StationLooks.Tool(kind, tier, cam.transform);
        Pose(0f);
    }
    private void Drop() { if (hand != null) Object.Destroy(hand); hand = null; handKey = null; }

    /// <summary>Raise, strike fast at 0.45, follow through, come back.</summary>
    public void Pose(float t)
    {
        if (hand == null) return;
        shown = 1.2f;
        float a = t < 0.3f ? Mathf.SmoothStep(0f, -55f, t / 0.3f) : t < 0.45f ? Mathf.Lerp(-55f, 62f, (t - 0.3f) / 0.15f) : Mathf.SmoothStep(62f, 0f, (t - 0.45f) / 0.55f);
        hand.transform.localPosition = new Vector3(0.3f, -0.3f + (a < 0f ? -a * 0.002f : 0f), 0.62f + Mathf.Max(0f, a) * 0.002f);
        hand.transform.localRotation = Quaternion.Euler(a + 12f, -14f, 8f);
    }
    public void Rest(float dt) { if (hand == null || !hand.activeSelf) return; shown -= dt; if (shown <= 0f) hand.SetActive(false); }

    public void Impact(GatherNodes.Spot s, Vector3 at, bool sweet, bool over)
    {
        int n = GameSettings.ReduceMotion ? 3 : over ? 12 : sweet ? 8 : 5;
        var mat = Build.Mat(s.def.Color, 0.1f);
        float size = s.def.fx == "earth" || s.def.fx == "stone" ? 0.06f : 0.045f;
        for (int i = 0; i < n; i++)
        {
            int k = next = (next + 1) % Chips;
            chip[k].position = at;
            chip[k].localScale = s.def.fx == "wood" || s.def.fx == "plant" ? new Vector3(size * 0.4f, size * 0.3f, size * 2.2f) : Vector3.one * size * Random.Range(0.5f, 1.3f);
            chip[k].rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f);
            speed[k] = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(1.2f, 3.2f), Random.Range(-1.6f, 1.6f));
            life[k] = 0.7f;
            look[k].sharedMaterial = mat;
            chip[k].gameObject.SetActive(true);
        }
        if (!GameSettings.ReduceMotion && s.go != null)
        {
            if (shaking != null) shaking.position = rest;
            shaking = s.go.transform; rest = shaking.position; shake = 0.16f;
        }
        root.transform.position = at;
        var clip = CraftSounds.Get(s.def.fx);
        if (clip != null) { audio.pitch = sweet ? 1.14f : Random.Range(0.94f, 1.05f); audio.PlayOneShot(clip, (over ? 1f : 0.75f) * GameSettings.SfxVolume); }
    }

    public void Tick(float dt)
    {
        for (int i = 0; i < Chips; i++)
        {
            if (life[i] <= 0f) continue;
            life[i] -= dt;
            if (life[i] <= 0f) { chip[i].gameObject.SetActive(false); continue; }
            speed[i] += Vector3.down * 9.8f * dt;
            chip[i].position += speed[i] * dt;
        }
        if (shake > 0f)
        {
            shake -= dt;
            if (shaking == null) shake = 0f;
            else shaking.position = shake <= 0f ? rest : rest + new Vector3(Mathf.Sin(shake * 95f), 0f, Mathf.Cos(shake * 80f)) * shake * 0.22f;
        }
    }
}

/// <summary>Short impact sounds, made in code until recordings exist: Resources/Sounds/hit_wood (stone, metal, earth, plant) wins.</summary>
public static class CraftSounds
{
    private const int Rate = 22050;
    private static readonly System.Collections.Generic.Dictionary<string, AudioClip> cache = new System.Collections.Generic.Dictionary<string, AudioClip>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    public static AudioClip Get(string fx)
    {
        if (string.IsNullOrEmpty(fx)) fx = "wood";
        if (cache.TryGetValue(fx, out var c) && c != null) return c;
        string name = "hit_" + fx;
        c = Resources.Load<AudioClip>("Sounds/" + name);
        if (c == null) { var d = Synth(fx); c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); }
        cache[fx] = c;
        return c;
    }

    /// <summary>Struck body (a few decaying partials) + a burst of filtered noise.</summary>
    public static float[] Synth(string fx)
    {
        float[] f; float ring, noise, noiseDecay, low;
        switch (fx)
        {
            case "stone": f = new[] { 1750f, 2900f, 4300f }; ring = 45f; noise = 0.5f; noiseDecay = 70f; low = 0.7f; break;
            case "metal": f = new[] { 780f, 1930f, 3170f }; ring = 13f; noise = 0.25f; noiseDecay = 90f; low = 0.8f; break;
            case "earth": f = new[] { 95f, 140f }; ring = 38f; noise = 0.7f; noiseDecay = 32f; low = 0.16f; break;
            case "plant": f = new[] { 420f }; ring = 90f; noise = 0.9f; noiseDecay = 24f; low = 0.55f; break;
            default: f = new[] { 215f, 520f, 910f }; ring = 34f; noise = 0.4f; noiseDecay = 95f; low = 0.4f; break;
        }
        int n = (int)(Rate * (fx == "metal" ? 0.35f : 0.2f));
        var d = new float[n]; var rnd = new System.Random(fx.Length * 7 + fx[0]); float lp = 0f, peak = 0.001f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, v = 0f;
            for (int k = 0; k < f.Length; k++) v += Mathf.Sin(6.2832f * f[k] * t) * Mathf.Exp(-ring * (1f + k * 0.5f) * t) / (k + 1.5f);
            lp += low * ((float)rnd.NextDouble() * 2f - 1f - lp);
            v = (v * (1f - noise) + lp * noise * 1.6f * Mathf.Exp(-noiseDecay * t)) * Mathf.Min(1f, t * 900f);
            d[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        for (int i = 0; i < n; i++) d[i] *= 0.75f / peak * Mathf.Min(1f, (n - i) / 200f);
        return d;
    }
}
