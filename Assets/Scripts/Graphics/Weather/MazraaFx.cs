using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Kinds of particles. One pooled system each, for the whole game.</summary>
public enum FxKind { Rain, Splash, Sand, Dust, Smoke, Fire, Ember, Spray, Mist, Mote, Leaf, Firefly, Chip, Spark, Glow }

/// <summary>
/// All small effects of the game come out of one pool: one ParticleSystem per kind, made once, fed with Emit(). No objects are
/// made or destroyed while playing, no garbage per frame, and every kind has a fixed budget per graphics preset (Max): when it
/// is full, new particles are skipped. Calm effects halve the budget. Without the shader (URP, a stripped build) it falls back
/// to the old dust material. Safe to call from anywhere, also headless.
/// Use: MazraaFx.Emit(FxKind.Dust, position, velocity, colour) or MazraaFx.Burst(FxKind.Chip, position, 12, colour).
/// </summary>
public static class MazraaFx
{
    public const string ParticlePath = "Look/Fx/FxParticle";
    public const int Kinds = 15;
    /// <summary>TransparentFX: every effect is on it, so the minimap camera can leave them out.</summary>
    public const int Layer = 1;

    private struct Def
    {
        public float shape, lit, additive, emit, scatter, soft, near, erode, fog;   // shader
        public float life, size, grow, gravity, drag, noise, spin, stretch;         // particle
        public int low, medium, high, ultra;                                        // budget
    }

    private static readonly Def[] defs =
    {
        /* Rain    */ new Def { shape = 4, lit = 1, scatter = 0.6f, near = 1.2f, fog = 0.5f, life = 0.9f, size = 0.42f, grow = 1f, stretch = 0.035f, low = 170, medium = 460, high = 900, ultra = 1400 },   // eight streaks to a card
        /* Splash  */ new Def { shape = 5, lit = 1, scatter = 0.6f, near = 0.6f, fog = 1, life = 0.28f, size = 0.045f, grow = 3f, low = 50, medium = 140, high = 260, ultra = 400 },
        /* Sand    */ new Def { shape = 0, lit = 1, scatter = 0.8f, soft = 0.8f, near = 2.5f, erode = 0.9f, fog = 1, life = 3.2f, size = 1.5f, grow = 1.8f, low = 50, medium = 120, high = 220, ultra = 320 },
        /* Dust    */ new Def { shape = 0, lit = 1, scatter = 0.8f, soft = 0.35f, near = 1.4f, erode = 0.85f, fog = 1, life = 1.9f, size = 0.55f, grow = 3.2f, gravity = -0.01f, drag = 1.4f, low = 90, medium = 170, high = 260, ultra = 340 },
        /* Smoke   */ new Def { shape = 0, lit = 1, scatter = 0.7f, soft = 0.4f, near = 1.2f, erode = 0.8f, fog = 1, life = 5f, size = 0.35f, grow = 4.5f, gravity = -0.012f, drag = 0.35f, noise = 0.12f, low = 50, medium = 100, high = 150, ultra = 200 },
        /* Fire    */ new Def { shape = 0, additive = 1, emit = 2.6f, soft = 0.15f, near = 0.4f, erode = 0.9f, fog = 1, life = 0.65f, size = 0.34f, grow = 0.25f, gravity = -0.12f, low = 20, medium = 40, high = 60, ultra = 80 },
        /* Ember   */ new Def { shape = 1, additive = 1, emit = 5f, near = 0.4f, fog = 1, life = 2.4f, size = 0.035f, grow = 0.4f, gravity = -0.05f, noise = 0.5f, low = 15, medium = 30, high = 50, ultra = 70 },
        /* Spray   */ new Def { shape = 0, lit = 1, scatter = 2.2f, soft = 0.25f, near = 0.8f, erode = 0.5f, fog = 1, life = 1.1f, size = 0.16f, grow = 3.5f, gravity = 0.75f, low = 110, medium = 240, high = 420, ultra = 600 },
        /* Mist    */ new Def { shape = 0, lit = 1, scatter = 1.1f, soft = 1.6f, near = 5f, erode = 0.8f, fog = 1, life = 14f, size = 9f, grow = 1.5f, low = 0, medium = 45, high = 80, ultra = 110 },
        /* Mote    */ new Def { shape = 1, lit = 1, scatter = 4f, near = 0.5f, fog = 0, life = 7f, size = 0.022f, grow = 1f, noise = 0.12f, low = 0, medium = 50, high = 110, ultra = 170 },
        /* Leaf    */ new Def { shape = 2, lit = 1, scatter = 1.2f, near = 0.5f, fog = 1, life = 6f, size = 0.085f, grow = 1f, gravity = 0.035f, drag = 0.2f, noise = 0.35f, spin = 160f, low = 12, medium = 28, high = 50, ultra = 70 },
        /* Firefly */ new Def { shape = 1, additive = 1, emit = 9f, near = 0.6f, fog = 1, life = 6f, size = 0.2f, grow = 1f, noise = 0.45f, low = 30, medium = 80, high = 150, ultra = 220 },
        /* Chip    */ new Def { shape = 3, lit = 1, near = 0.3f, fog = 1, life = 0.75f, size = 0.05f, grow = 0.6f, gravity = 1f, spin = 420f, low = 50, medium = 80, high = 120, ultra = 150 },
        /* Spark   */ new Def { shape = 1, additive = 1, emit = 5f, near = 0.3f, fog = 1, life = 0.45f, size = 0.04f, grow = 0.3f, gravity = 0.6f, low = 16, medium = 32, high = 50, ultra = 70 },
        /* Glow    */ new Def { shape = 1, additive = 1, emit = 1f, soft = 0.3f, near = 0.8f, fog = 1, life = 1f, size = 1.4f, grow = 1f, low = 12, medium = 20, high = 32, ultra = 40 },
    };

    private static readonly ParticleSystem[] systems = new ParticleSystem[Kinds];
    // expiry times in a ring per kind: the budget holds with or without an engine underneath
    private static readonly float[][] expiry = new float[Kinds][];
    private static readonly int[] head = new int[Kinds];
    private static readonly long[] emitted = new long[Kinds], refused = new long[Kinds];
    private static GameObject root;
    private static Material template; private static bool templateTried;
    private static Texture2D noise;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        root = null; template = null; flame = null; templateTried = false; noise = null; Ready = false;
        for (int i = 0; i < Kinds; i++) { systems[i] = null; emitted[i] = refused[i] = 0; head[i] = 0; if (expiry[i] != null) System.Array.Clear(expiry[i], 0, expiry[i].Length); }
    }

    public static bool Ready { get; private set; }
    public static bool Calm => GameSettings.CalmEffects;

    /// <summary>Most live particles of a kind at a preset (0 Low .. 3 Ultra).</summary>
    public static int Max(FxKind k, int preset, bool calm = false)
    {
        var d = defs[(int)k];
        int n = preset <= 0 ? d.low : preset == 1 ? d.medium : preset == 2 ? d.high : d.ultra;
        return calm ? n / 2 : n;
    }
    public static int TotalMax(int preset) { int n = 0; for (int i = 0; i < Kinds; i++) n += Max((FxKind)i, preset); return n; }
    public static int Budget(FxKind k) => Max(k, GraphicsEnhancer.Preset, Calm);
    /// <summary>Share of the budget to aim for at this preset, relative to High (rates scale with it).</summary>
    public static float Scale(FxKind k) => Budget(k) / (float)Mathf.Max(1, defs[(int)k].high);
    public static long Emitted(FxKind k) => emitted[(int)k];
    public static long Refused(FxKind k) => refused[(int)k];
    public static float Life(FxKind k) => defs[(int)k].life;

    /// <summary>Particles of a kind that are alive now.</summary>
    public static int Live(FxKind k)
    {
        var e = expiry[(int)k]; if (e == null) return 0;
        int n = 0; float now = Time.time;
        for (int i = 0; i < e.Length; i++) if (e[i] > now) n++;
        return n;
    }

    // ------------------------------------------------------------------ setup
    /// <summary>Make the systems (once per scene; called by WeatherFX).</summary>
    public static void Build(Transform parent)
    {
        if (root != null && root.transform.parent == parent) return;   // another parent = the farm was loaded again
        root = new GameObject("Mazraa Effects");
        root.transform.SetParent(parent, false);
        for (int i = 0; i < Kinds; i++)
        {
            expiry[i] = new float[Mathf.Max(1, defs[i].ultra)]; head[i] = 0;
            systems[i] = Make((FxKind)i, defs[i]);
        }
        Ready = true;
        ApplyBudget();
    }

    /// <summary>Preset or calm setting changed: new particle limits.</summary>
    public static void ApplyBudget()
    {
        for (int i = 0; i < Kinds; i++)
            if (systems[i] != null) { var m = systems[i].main; m.maxParticles = Mathf.Max(1, Budget((FxKind)i)); }
    }

    private static ParticleSystem Make(FxKind k, Def d)
    {
        var go = new GameObject("Fx " + k);
        go.transform.SetParent(root.transform, false);
        go.layer = Layer;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = false;
        main.startLifetime = d.life; main.startSpeed = 0f; main.startSize = d.size;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = d.gravity;
        main.maxParticles = 1;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        // fade in and out: nothing pops
        var g = new Gradient();
        bool quick = k == FxKind.Rain || k == FxKind.Chip || k == FxKind.Spark || k == FxKind.Splash;
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            quick ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) }
            : k == FxKind.Firefly ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.1f, 0.38f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0.1f, 0.8f), new GradientAlphaKey(0f, 1f) }
            : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
        var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(g);
        if (Mathf.Abs(d.grow - 1f) > 0.01f)
        {
            float top = Mathf.Max(1f, d.grow);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(top, new AnimationCurve(new Keyframe(0f, 1f / top), new Keyframe(1f, d.grow / top)));
        }
        if (d.drag > 0f) { var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 1000f; lv.dampen = 0f; lv.drag = d.drag; }
        if (d.noise > 0f) { var n = ps.noise; n.enabled = true; n.strength = d.noise; n.frequency = 0.35f; n.scrollSpeed = 0.15f; n.quality = ParticleSystemNoiseQuality.Low; }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = k == FxKind.Splash ? ParticleSystemRenderMode.HorizontalBillboard : d.stretch > 0f ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (d.stretch > 0f) { r.velocityScale = d.stretch; r.lengthScale = 1f; }
        r.sharedMaterial = MakeMaterial(k);
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.7f;
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ materials
    /// <summary>The particle material with the Mazraa/Particle shader, or null (URP, unsupported).</summary>
    public static Material Template()
    {
        if (!templateTried)
        {
            templateTried = true;
            var m = Resources.Load<Material>(ParticlePath);
            if (m != null && m.shader != null && m.shader.isSupported) template = m;
        }
        return template;
    }

    /// <summary>A new material for a kind (vertex colour tints it).</summary>
    public static Material MakeMaterial(FxKind k)
    {
        var t = Template();
        if (t == null) return DesertWeatherFX.PlainDustMaterial();
        var d = defs[(int)k];
        var m = new Material(t) { name = "Fx " + k + " (runtime)" };
        Set(m, d.shape, d.lit, d.additive, d.emit, d.scatter, d.soft, d.near, d.erode, d.fog);
        return m;
    }

    public static void Set(Material m, float shape, float lit, float additive, float emit, float scatter, float soft, float near, float erode, float fog)
    {
        m.SetFloat("_Shape", shape); m.SetFloat("_Lit", lit); m.SetFloat("_Additive", additive); m.SetFloat("_Emit", emit); m.SetFloat("_Scatter", scatter);
        m.SetFloat("_Soft", soft); m.SetFloat("_Near", near); m.SetFloat("_Erode", erode); m.SetFloat("_FogAmount", fog);
        m.SetTexture("_NoiseMap", Noise());
        m.renderQueue = 3000;
    }

    private static Material flame;
    /// <summary>Burning cards of a fire (one shared material), or null without the shader.</summary>
    public static Material FlameMaterial()
    {
        if (flame != null) return flame;
        var t = Template(); if (t == null) return null;
        flame = new Material(t) { name = "Fx flames (runtime)" };
        Set(flame, 6f, 0f, 0.6f, 1.9f, 0f, 0.12f, 0.3f, 0f, 1f);
        flame.renderQueue = 3010;
        return flame;
    }

    /// <summary>128 x 128 tiling noise, made once: r = clouds, g b = slopes of the clouds (ripples), a = cells (foam).</summary>
    public static Texture2D Noise()
    {
        if (noise != null) return noise;
        const int n = 128;
        var h = new float[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float v = 0f, amp = 0.5f; int per = 4;
            for (int o = 0; o < 5; o++) { v += Tile(x * per / (float)n, y * per / (float)n, per, o) * amp; amp *= 0.5f; per *= 2; }
            h[y * n + x] = Mathf.Clamp01((v / 0.97f - 0.5f) * 1.7f + 0.5f);
        }
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n], dy = h[(y + 1) % n * n + x] - h[(y + n - 1) % n * n + x];
            px[y * n + x] = new Color32((byte)(h[y * n + x] * 255f), B(dx * 3.5f), B(dy * 3.5f), (byte)(Cells(x * 9f / n, y * 9f / n, 9) * 255f));
        }
        noise = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Mazraa noise (runtime)", wrapMode = TextureWrapMode.Repeat };
        noise.SetPixels32(px);
        noise.Apply(true, true);
        return noise;
    }

    private static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(127.5f + v * 127.5f), 0, 255);
    private static float Tile(float x, float y, int per, int salt)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = FxRandom.Hash(x0 % per, y0 % per, salt), b = FxRandom.Hash((x0 + 1) % per, y0 % per, salt), c = FxRandom.Hash(x0 % per, (y0 + 1) % per, salt), d = FxRandom.Hash((x0 + 1) % per, (y0 + 1) % per, salt);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    private static float Cells(float x, float y, int per)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float best = 9f, second = 9f;
        for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
        {
            int cx = x0 + i, cy = y0 + j, wx = (cx + per) % per, wy = (cy + per) % per;
            float px = cx + FxRandom.Hash(wx, wy, 31) - x, py = cy + FxRandom.Hash(wx, wy, 57) - y, d = Mathf.Sqrt(px * px + py * py);
            if (d < best) { second = best; best = d; } else if (d < second) second = d;
        }
        return Mathf.Clamp01(1f - (second - best) * 2.2f);   // bright walls between bubbles
    }

    // ------------------------------------------------------------------ emitting
    /// <summary>One particle. size and life are multipliers of the kind's own. False when the budget is full.</summary>
    public static bool Emit(FxKind kind, Vector3 pos, Vector3 vel, Color color, float size = 1f, float life = 1f)
    {
        int k = (int)kind;
        if (!Ready) return false;
        int max = Budget(kind);
        if (max <= 0) { refused[k]++; return false; }
        var ring = expiry[k];
        if (head[k] >= max) head[k] = 0;
        float now = Time.time, lived = Mathf.Max(0.02f, defs[k].life * life);
        if (ring[head[k]] > now) { refused[k]++; return false; }
        ring[head[k]] = now + lived;
        if (++head[k] >= max) head[k] = 0;
        emitted[k]++;
        var ps = systems[k];
        if (ps == null) return true;
        var d = defs[k];
        var p = new ParticleSystem.EmitParams();
        p.position = pos; p.velocity = vel; p.startColor = color; p.startSize = d.size * size; p.startLifetime = lived;
        if (d.stretch <= 0f) p.rotation = d.shape == 3f || d.shape == 2f || d.shape == 0f ? FxRandom.Value * 360f : 0f;
        if (d.spin > 0f) p.angularVelocity = (FxRandom.Value * 2f - 1f) * d.spin;
        ps.Emit(p, 1);
        return true;
    }

    /// <summary>A small burst thrown up from a point (hits, harvest, splashes).</summary>
    public static int Burst(FxKind kind, Vector3 pos, int count, Color color, float speed = 1.5f, float spread = 0.2f, float size = 1f)
    {
        if (!Ready) return 0;
        count = Mathf.CeilToInt(count * Mathf.Clamp(Scale(kind), 0.25f, 1.3f));
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            float a = FxRandom.Value * 6.2832f, r = FxRandom.Value;
            Vector3 d = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float up = 0.45f + 0.75f * FxRandom.Value, tone = 0.85f + 0.3f * FxRandom.Value;
            var c = new Color(color.r * tone, color.g * tone, color.b * tone, color.a);
            if (Emit(kind, pos + d * spread, (d * 0.8f + Vector3.up * up) * speed, c, size * (0.7f + 0.6f * FxRandom.Value), 0.75f + 0.5f * FxRandom.Value)) n++;
        }
        return n;
    }

    /// <summary>Dust or splash behind a wheel or a hoof. dir = the way it moves, strength 0..1.</summary>
    public static void Kick(Vector3 ground, Vector3 dir, float strength, Color dust, float size = 1f)
    {
        Emit(FxKind.Dust, ground + Vector3.up * 0.12f, dir * (-0.6f - strength) + new Vector3(FxRandom.Range(-0.4f, 0.4f), 0.35f + 0.6f * strength, FxRandom.Range(-0.4f, 0.4f)),
            new Color(dust.r, dust.g, dust.b, dust.a * (0.35f + 0.65f * strength)), size * (0.6f + 0.7f * strength), 0.7f + 0.5f * strength);
    }
}
