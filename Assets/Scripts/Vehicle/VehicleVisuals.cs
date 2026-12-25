using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The look of a vehicle, cheap on RAM and CPU: URP/Lit paint, rubber, chrome and glass materials (glossy paint, matte
/// tyres); the Mazraa livery (green / sand truck, red tractor: recoloured copies of the Kenney colour map, 6 KB each);
/// emissive head, tail / brake, indicator and reversing lamps and an amber roof beacon that react to driving; one
/// headlight spot at night; exhaust smoke that thickens when you accelerate and a dust trail on sand, dirt and fields
/// (two small particle systems); and a little body pitch / roll when accelerating, braking and turning (the "Body" pivot).
/// Wheel spin and steering are done by Vehicle. Built by VehicleSpawner.
/// </summary>
public class VehicleVisuals : MonoBehaviour
{
    public static readonly Color MazraaGreen = new Color(0.1f, 0.4f, 0.22f);
    public static readonly Color MazraaSand = new Color(0.9f, 0.82f, 0.64f);
    public static readonly Color MazraaGold = new Color(0.86f, 0.66f, 0.2f);
    public static readonly Color TractorRed = new Color(0.72f, 0.1f, 0.08f);

    /// <summary>Where the lamps, exhaust and beacon go (vehicle space).</summary>
    public struct Layout
    {
        public Vector3 headL, headR, tailL, tailR, exhaust, beacon, dust;
        public bool exhaustUp, noBeacon;
        public float lamp;   // lamp size
    }

    // shared materials (cached by Build.Mat), on / off variants switched per frame: no allocations, batching friendly
    public static Material Paint(Color c) => Build.Mat(c, 0.62f, 0.25f);
    public static Material Chrome => Build.Mat(new Color(0.78f, 0.79f, 0.8f), 0.92f, 1f);
    public static Material Rubber => Build.Mat(new Color(0.05f, 0.05f, 0.055f), 0.15f);
    public static Material Glass => Build.Mat(new Color(0.08f, 0.12f, 0.16f), 0.95f, 0.1f);
    private static Material HeadOff => Build.Mat(new Color(0.9f, 0.9f, 0.85f), 0.9f, 0f, new Color(0.25f, 0.24f, 0.2f));
    private static Material HeadOn => Build.Mat(new Color(1f, 0.97f, 0.88f), 0.9f, 0f, new Color(3.2f, 3f, 2.5f));
    private static Material TailOff => Build.Mat(new Color(0.55f, 0.04f, 0.04f), 0.85f);
    private static Material TailOn => Build.Mat(new Color(0.75f, 0.05f, 0.05f), 0.85f, 0f, new Color(0.9f, 0.04f, 0.04f));
    private static Material BrakeOn => Build.Mat(new Color(1f, 0.08f, 0.06f), 0.85f, 0f, new Color(3.5f, 0.15f, 0.1f));
    private static Material AmberOff => Build.Mat(new Color(0.75f, 0.42f, 0.05f), 0.85f);
    private static Material AmberOn => Build.Mat(new Color(1f, 0.6f, 0.1f), 0.85f, 0f, new Color(3.2f, 1.6f, 0.2f));
    private static Material ReverseOn => Build.Mat(new Color(1f, 1f, 1f), 0.9f, 0f, new Color(2.5f, 2.5f, 2.5f));

    private static Material smokeMat;
    private static readonly Dictionary<string, Material> modelMats = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { smokeMat = null; modelMats.Clear(); own.Clear(); }

    // ---- lamps that belong to a model: lit they show our lamp material, off their own lens again
    public enum Lamp { Off, Head, Tail, Brake, Amber, Reverse }
    private static readonly Dictionary<Renderer, Material> own = new Dictionary<Renderer, Material>();

    /// <summary>Light a model's own lamps (no work when nothing changes).</summary>
    public static void Show(Renderer[] rs, Lamp state)
    {
        if (rs == null) return;
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (!own.TryGetValue(r, out var lens)) own[r] = lens = r.sharedMaterial;
            var m = state == Lamp.Head ? HeadOn : state == Lamp.Tail ? TailOn : state == Lamp.Brake ? BrakeOn : state == Lamp.Amber ? AmberOn : state == Lamp.Reverse ? ReverseOn : lens;
            if (r.sharedMaterial != m) r.sharedMaterial = m;
        }
    }

    public static void Forget(Renderer[] rs) { if (rs != null) foreach (var r in rs) if (!ReferenceEquals(r, null)) own.Remove(r); }
    private void OnDestroy() { foreach (var rs in new[] { mHeads, mTails, mBrakes, mIndL, mIndR, mReverse, mBeacon }) Forget(rs); }

    private Vehicle v;
    private Transform body;
    private Renderer[] heads, tails, indL, indR, reverse, beacons;
    private ParticleSystem smoke, dust;
    private Light headLamp;
    private Renderer[] mHeads, mTails, mBrakes, mIndL, mIndR, mReverse, mBeacon;   // the model's own lamps
    private float roll, pitch, blink;
    private SpringValue pitchSpring, rollSpring, heaveSpring;
    private Vector3 bodyRest;

    // ---- state for tests / debugging
    public float SmokeRate { get; private set; }
    public float DustRate { get; private set; }
    public bool HeadlightsOn { get; private set; }
    public bool BrakeLightsOn { get; private set; }
    public bool IndicatorLeftOn { get; private set; }
    public bool IndicatorRightOn { get; private set; }
    public bool BeaconOn { get; private set; }
    public bool TailLit { get; private set; }
    public float Pitch => pitch;
    public float Roll => roll;
    /// <summary>Lamps that work: the simple ones and the model's own.</summary>
    public int LampCount
    {
        get
        {
            int n = heads.Length + tails.Length + indL.Length + indR.Length + reverse.Length + beacons.Length;
            foreach (var rs in new[] { mHeads, mTails, mBrakes, mIndL, mIndR, mReverse, mBeacon }) if (rs != null) n += rs.Length;
            return n;
        }
    }

    // ------------------------------------------------------------------ setup
    public static VehicleVisuals Setup(Vehicle vehicle, Transform body, Layout layout, VehicleModel look = null)
    {
        // wheels stand on the ground while the body leans over them
        if (vehicle.wheels != null && body != null)
            foreach (var w in vehicle.wheels) if (w != null && w.IsChildOf(body)) w.SetParent(vehicle.transform, true);
        var vis = vehicle.gameObject.AddComponent<VehicleVisuals>();
        vis.v = vehicle;
        vis.body = body;
        if (look != null)
        {
            vis.mHeads = look.Lamps("head_l", "head_r", "head"); vis.mTails = look.Lamps("tail_l", "tail_r", "tail"); vis.mBrakes = look.Lamps("brake_l", "brake_r", "brake");
            vis.mIndL = look.Lamps("ind_fl", "ind_rl"); vis.mIndR = look.Lamps("ind_fr", "ind_rr"); vis.mReverse = look.Lamps("reverse", "reverse_l", "reverse_r"); vis.mBeacon = look.Lamps("beacon");
        }
        VehicleWear.Of(vehicle);
        vis.Construct(layout);
        vis.bodyRest = body != null ? body.localPosition : Vector3.zero;
        return vis;
    }

    private void Construct(Layout l)
    {
        float s = l.lamp > 0f ? l.lamp : 0.22f;
        Vector3 head = new Vector3(s * 1.3f, s * 0.7f, 0.05f), tail = new Vector3(s, s * 0.6f, 0.05f), ind = new Vector3(s * 0.45f, s * 0.4f, 0.05f);
        // simple box lamps only where the model has none
        var none = new Renderer[0];
        heads = !Missing(mHeads) ? none : new[] { Lens("Headlight", l.headL, head, HeadOff), Lens("Headlight", l.headR, head, HeadOff) };
        tails = !Missing(mTails) ? none : new[] { Lens("Tail light", l.tailL, tail, TailOff), Lens("Tail light", l.tailR, tail, TailOff) };
        // indicators just outside the head and tail lamps, reversing lamps just inside the tail lamps
        indL = !Missing(mIndL) ? none : new[] { Lens("Indicator", l.headL + new Vector3(-Side(l.headR) * s * 1.05f, 0f, -0.01f), ind, AmberOff), Lens("Indicator", l.tailL + new Vector3(-Side(l.tailR) * s * 0.85f, 0f, 0.01f), ind, AmberOff) };
        indR = !Missing(mIndR) ? none : new[] { Lens("Indicator", l.headR + new Vector3(Side(l.headR) * s * 1.05f, 0f, -0.01f), ind, AmberOff), Lens("Indicator", l.tailR + new Vector3(Side(l.tailR) * s * 0.85f, 0f, 0.01f), ind, AmberOff) };
        reverse = !Missing(mReverse) ? none : new[] { Lens("Reversing light", l.tailL + new Vector3(Side(l.tailR) * s * 0.75f, 0f, 0.01f), ind, TailOff) };
        if (l.headL.x > l.headR.x) { var t = indL; indL = indR; indR = t; }   // left is -x

        // amber roof beacon (farm vehicles carry one on the road)
        if (l.noBeacon || !Missing(mBeacon)) beacons = none;
        else
        {
        var b = new GameObject("Beacon").transform;
        b.SetParent(body, false);
        b.localPosition = l.beacon;
        Build.Part(PrimitiveType.Cylinder, b, new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.03f, 0.24f), Rubber, "Base");
        beacons = new[] { Build.Part(PrimitiveType.Sphere, b, new Vector3(0f, 0.12f, 0f), new Vector3(0.2f, 0.2f, 0.2f), AmberOff, "Lens").GetComponent<Renderer>() };
        }

        smoke = Emitter("Exhaust smoke", l.exhaust, new Color(0.35f, 0.35f, 0.36f, 0.45f), 1.6f, 0.45f, l.exhaustUp ? 1.4f : 0.7f, -0.06f, 70);
        smoke.transform.localRotation = l.exhaustUp ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(0f, 180f, 0f);
        dust = Emitter("Dust trail", l.dust, new Color(0.84f, 0.72f, 0.52f, 0.5f), 2.2f, 1.1f, 0.8f, -0.02f, 90);
        dust.transform.localRotation = Quaternion.Euler(-20f, 180f, 0f);

        var lampGo = new GameObject("Headlamp");
        lampGo.transform.SetParent(body, false);
        lampGo.transform.localPosition = (l.headL + l.headR) * 0.5f + new Vector3(0f, 0.05f, 0.1f);
        lampGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        headLamp = lampGo.AddComponent<Light>();
        headLamp.type = LightType.Spot;
        headLamp.range = 32f; headLamp.spotAngle = 70f; Rp.LegacyLight(headLamp, 3f);
        headLamp.color = new Color(1f, 0.93f, 0.8f);
        headLamp.shadows = LightShadows.None;
        headLamp.enabled = false;

        foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer == 0) r.gameObject.layer = 7;
    }

    private static bool Missing(Renderer[] mine) => mine == null || mine.Length == 0;
    private static float Side(Vector3 p) => p.x < 0f ? -1f : 1f;

    private Renderer Lens(string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = Build.Part(PrimitiveType.Cube, body, pos, size, mat, name);
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    private ParticleSystem Emitter(string name, Vector3 pos, Color color, float life, float size, float speed, float gravity, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(body, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = life; main.startSpeed = speed; main.startSize = size; main.maxParticles = max;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // the trail stays behind the vehicle
        main.gravityModifier = gravity;
        var em = ps.emission; em.rateOverTime = 0f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(0.15f, 0.15f, 0.15f);
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = SmokeMaterial();
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
        return ps;
    }

    /// <summary>Soft round particle shared by every vehicle (white base: the particle colour tints it).</summary>
    private static Material SmokeMaterial()
    {
        if (smokeMat != null) return smokeMat;
        smokeMat = new Material(DesertWeatherFX.DustMaterial());
        smokeMat.name = "Vehicle smoke (runtime)";
        Rp.SetColor(smokeMat, Color.white);
        return smokeMat;
    }

    // ------------------------------------------------------------------ model materials + layout
    /// <summary>
    /// Give a Kenney vehicle model lit (HDRP/Lit) paint (glossy, a touch metallic) with the livery colour map, and matte rubber
    /// on its wheels (original colour map, so hubs keep their grey). Materials are shared between copies.
    /// </summary>
    public static void Restyle(GameObject model, Transform[] wheels, Texture livery)
    {
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            bool wheel = false;
            if (wheels != null) foreach (var w in wheels) if (w != null && r.transform.IsChildOf(w)) wheel = true;
            var mats = r.sharedMaterials;
            if (mats == null) continue;
            for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = Restyled(mats[i], wheel ? null : livery, wheel);
            r.sharedMaterials = mats;
        }
    }

    private static Material Restyled(Material src, Texture tex, bool rubber)
    {
        string key = (rubber ? "rubber|" : "paint|") + (tex != null ? tex.name : "-") + "|" + src.name;
        Material m;
        if (modelMats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(src);
        m.name = src.name + (rubber ? " (rubber)" : " (paint)");
        if (tex != null) { Rp.SetBaseMap(m, tex); m.mainTexture = tex; }
        Rp.SetSmoothness(m, rubber ? 0.18f : 0.62f);
        Rp.SetMetallic(m, rubber ? 0f : 0.22f);
        modelMats[key] = m;
        return m;
    }

    /// <summary>
    /// Lamp / beacon / exhaust spots on a Kenney model, from its body mesh bounds (fractions measured on the CC0 models:
    /// x across, y up, z from the back to the front). Mirrored to the right end if the model faces the other way.
    /// </summary>
    public static Layout ModelLayout(GameObject model, Transform[] wheels, Transform root, Transform body, bool tractor)
    {
        MeshFilter bodyMesh = null; float best = 0f;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            bool wheel = false;
            if (wheels != null) foreach (var w in wheels) if (w != null && mf.transform.IsChildOf(w)) wheel = true;
            if (wheel || mf.sharedMesh == null) continue;
            var sz = mf.sharedMesh.bounds.size;
            if (sz.x * sz.y * sz.z >= best) { best = sz.x * sz.y * sz.z; bodyMesh = mf; }
        }
        Bounds mb = bodyMesh != null ? bodyMesh.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.zero);
        bool ok = bodyMesh != null && mb.size.x > 1e-4f && mb.size.y > 1e-4f && mb.size.z > 1e-4f;
        bool flip = false;
        System.Func<float, float, float, Vector3> P = (fx, fy, fz) =>
        {
            if (flip) fz = 1f - fz;
            Vector3 local = mb.min + Vector3.Scale(mb.size, new Vector3(1f - fx, fy, fz));
            return body.InverseTransformPoint(bodyMesh.transform.TransformPoint(local));
        };
        var l = new Layout();
        if (!ok) return tractor ? TractorPrimitiveLayout() : TruckPrimitiveLayout();
        if (P(0.5f, 0.5f, 1f).z < P(0.5f, 0.5f, 0f).z) flip = true;   // the model's front must be +z of the vehicle
        if (!tractor)
        {
            l.headL = P(0.82f, 0.355f, 1f) + new Vector3(0f, 0f, 0.03f); l.headR = P(0.18f, 0.355f, 1f) + new Vector3(0f, 0f, 0.03f);
            l.tailL = P(0.82f, 0.435f, 0f) - new Vector3(0f, 0f, 0.03f); l.tailR = P(0.18f, 0.435f, 0f) - new Vector3(0f, 0f, 0.03f);
            l.beacon = P(0.5f, 1f, 0.66f);
            l.exhaust = P(0.25f, 0.12f, 0f) - new Vector3(0f, 0f, 0.05f);
            l.dust = P(0.5f, 0.05f, 0.02f);
            l.lamp = 0.22f;
        }
        else
        {
            l.headL = P(0.6f, 0.4f, 1f) + new Vector3(0f, 0f, 0.03f); l.headR = P(0.4f, 0.4f, 1f) + new Vector3(0f, 0f, 0.03f);
            l.tailL = P(0.88f, 0.47f, 0f) - new Vector3(0f, 0f, 0.03f); l.tailR = P(0.12f, 0.47f, 0f) - new Vector3(0f, 0f, 0.03f);
            l.beacon = P(0.5f, 1f, 0.25f);
            l.exhaust = P(0.42f, 0.75f, 0.63f); l.exhaustUp = true;
            l.dust = P(0.5f, 0.05f, 0.1f);
            l.lamp = 0.16f;
        }
        return l;
    }

    public static Layout TruckPrimitiveLayout() => new Layout
    {
        headL = new Vector3(-0.65f, 0.85f, 2.3f), headR = new Vector3(0.65f, 0.85f, 2.3f),
        tailL = new Vector3(-0.7f, 0.8f, -2.36f), tailR = new Vector3(0.7f, 0.8f, -2.36f),
        beacon = new Vector3(0f, 1.83f, 0.75f), exhaust = new Vector3(0.82f, 2.05f, 0.0f), exhaustUp = true,
        dust = new Vector3(0f, -0.3f, -2.2f), lamp = 0.24f,
    };

    public static Layout TractorPrimitiveLayout() => new Layout
    {
        headL = new Vector3(-0.3f, 0.75f, 2.07f), headR = new Vector3(0.3f, 0.75f, 2.07f),
        tailL = new Vector3(-0.75f, 0.85f, -1.12f), tailR = new Vector3(0.75f, 0.85f, -1.12f),
        beacon = new Vector3(0f, 2.3f, -0.45f), exhaust = new Vector3(0.3f, 1.68f, 1.4f), exhaustUp = true,
        dust = new Vector3(0f, -0.5f, -1.2f), lamp = 0.16f,
    };

    // ------------------------------------------------------------------ per frame
    private void LateUpdate()
    {
        if (v == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool driving = v.IsDriving || v.RemoteDriven;
        bool night = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
        blink = Mathf.Repeat(blink + dt * 1.6f, 1f);
        bool blinkOn = blink < 0.5f;

        var mode = v.Lights;
        HeadlightsOn = driving && mode != LightMode.Off;
        Set(heads, HeadlightsOn ? HeadOn : HeadOff); Show(mHeads, HeadlightsOn ? Lamp.Head : Lamp.Off);
        bool beam = HeadlightsOn && (night || mode != LightMode.Auto);
        if (headLamp != null)
        {
            if (headLamp.enabled != beam) headLamp.enabled = beam;
            float reach = mode == LightMode.High ? 75f : 36f;
            if (beam && headLamp.range != reach) { headLamp.range = reach; headLamp.spotAngle = mode == LightMode.High ? 50f : 74f; Rp.LegacyLight(headLamp, mode == LightMode.High ? 5.5f : 3f); }
        }
        BrakeLightsOn = v.BrakeLights;
        Set(tails, BrakeLightsOn ? BrakeOn : (driving || night) ? TailOn : TailOff);
        bool back = driving && v.Speed < -0.2f, tailLit = HeadlightsOn && (night || mode != LightMode.Auto) || (night && driving);
        TailLit = tailLit;
        Show(mTails, BrakeLightsOn && Missing(mBrakes) ? Lamp.Brake : tailLit ? Lamp.Tail : Lamp.Off); Show(mBrakes, BrakeLightsOn ? Lamp.Brake : Lamp.Off);
        Set(reverse, back ? ReverseOn : TailOff); Show(mReverse, back ? Lamp.Reverse : Lamp.Off);
        float steer = v.SteerInput;
        IndicatorLeftOn = driving && steer < -0.45f && blinkOn;
        IndicatorRightOn = driving && steer > 0.45f && blinkOn;
        Set(indL, IndicatorLeftOn ? AmberOn : AmberOff);
        Set(indR, IndicatorRightOn ? AmberOn : AmberOff);
        Show(mIndL, IndicatorLeftOn ? Lamp.Amber : Lamp.Off); Show(mIndR, IndicatorRightOn ? Lamp.Amber : Lamp.Off);
        BeaconOn = driving && Mathf.Repeat(blink * 2f, 1f) < 0.5f;
        Set(beacons, BeaconOn ? AmberOn : AmberOff); Show(mBeacon, BeaconOn ? Lamp.Amber : Lamp.Off);

        // exhaust: idle puffs with the engine on, thick when the throttle opens under load
        var d = v.Drive;
        bool engine = d != null && d.EngineOn && v.Fuel > 0f;
        float push = Mathf.Clamp01(Mathf.Abs(v.ThrottleInput)) * (0.4f + 0.6f * (d != null ? d.Load : 0f));
        SmokeRate = engine ? 2f + 34f * push : 0f;
        var em = smoke.emission; em.rateOverTime = SmokeRate;
        // dust on loose dry ground, more with speed
        var surf = v.SurfaceNow;
        bool loose = !v.SurfaceWet && (surf == DriveSurface.Sand || surf == DriveSurface.DirtRoad || surf == DriveSurface.Field);
        DustRate = loose ? Mathf.Clamp01((Mathf.Abs(v.Speed) - 1.5f) / 9f) * (surf == DriveSurface.Sand ? 40f : 28f) * (1f + 0.6f * v.Skid) : 0f;
        var dem = dust.emission; dem.rateOverTime = MazraaFx.Ready ? 0f : DustRate;   // FarmFx draws the trail at each wheel from DustRate

        // The body on its springs: nose up under power, down under the brakes, out of the bend, a dip after a landing. The
        // forces come from the chassis (physics steps), so the picture is as smooth at 144 frames as at 30.
        var c = v.Chassis;
        bool bike = v.Def != null && v.Def.IsBike;
        float soft = v.Def != null ? Mathf.Clamp(12f / Mathf.Max(6f, v.springOmega), 0.7f, 1.5f) : 1f;
        float targetPitch = Mathf.Clamp(-c.LongAccel * 0.3f * soft, -2.4f, 2.8f);
        float targetRoll = bike ? -Mathf.Clamp(Mathf.Atan2(c.LatAccel, 9.81f) * Mathf.Rad2Deg, -40f, 40f) : Mathf.Clamp(c.LatAccel * 0.55f * soft, -5f, 5f);
        if (c.LandingImpact > 1f && heaveSpring.v > -0.5f) heaveSpring.v = -Mathf.Min(1.2f, c.LandingImpact * 0.22f);
        pitch = pitchSpring.Step(targetPitch, 8.5f, 0.5f, dt);
        roll = rollSpring.Step(targetRoll, bike ? 9f : 7.5f, bike ? 0.9f : 0.55f, dt);
        float heave = Mathf.Clamp(heaveSpring.Step(0f, 11f, 0.4f, dt), -0.09f, 0.06f);
        // stationary diesel shiver, too small to notice until it is missing
        if (engine && Mathf.Abs(v.Speed) < 0.5f && !GameSettings.ReduceMotion) heave += Mathf.Sin(Time.time * 71f) * 0.0011f;
        if (body != null) { body.localRotation = Quaternion.Euler(pitch, 0f, roll); body.localPosition = bodyRest + new Vector3(0f, heave, 0f); }
    }

    private static void Set(Renderer[] rs, Material m)
    {
        if (rs == null) return;
        foreach (var r in rs) if (r != null && r.sharedMaterial != m) r.sharedMaterial = m;
    }
}
