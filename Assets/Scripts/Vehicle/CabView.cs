using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// What the driver sees from the seat, made when the cab view is first chosen: a hood with moving needles (speed, engine,
/// fuel) and warning lamps behind the steering wheel, mirrors, and in the combine a side console with the drive lever. The
/// mirrors are small pictures taken a few times a second, one after the other; on low graphics they are painted glass.
/// </summary>
public class CabView : MonoBehaviour
{
    public const float SweepDeg = 240f, MirrorHz = 12f;
    private Vehicle v;
    private Transform speed, rpm, fuel, lever;
    private Renderer lampL, lampR, lampFuel, lampLight;
    private Material off, green, amber, blue;
    private VehicleVisuals lamps;
    private struct Mirror { public Renderer glass; public Camera cam; public RenderTexture rt; public Transform at; }
    private Mirror[] mirrors = new Mirror[0];
    private SpringValue sSpeed, sRpm, sFuel;
    private float next; private int turn; private Camera live; private bool painted;
    private static Material paint;

    public float SpeedNeedle => sSpeed.x;
    public float RpmNeedle => sRpm.x;
    public int Mirrors => mirrors.Length;
    public bool LivePictures => !painted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => paint = null;

    /// <summary>Needle angle for 0..1 of the dial (degrees, up = 0, to the left +).</summary>
    public static float Angle(float share) => SweepDeg * (0.5f - Mathf.Clamp01(share));

    /// <summary>Made for a vehicle with a cab and an eye point in it, else null.</summary>
    public static CabView For(Vehicle v)
    {
        if (v == null || v.Look == null || !v.Look.real || v.Look.Anchor("cabcam") == null || v.Def != null && v.Def.IsBike) return null;
        var eye = v.Look.Anchor("cabcam");
        var go = new GameObject("Cab view");
        go.transform.SetPositionAndRotation(eye.position, v.transform.rotation);
        go.transform.SetParent(eye.parent != null ? eye.parent : v.transform, true);
        var c = go.AddComponent<CabView>(); c.v = v; c.lamps = v.GetComponent<VehicleVisuals>();
        c.Make();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.gameObject.layer = 7; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        return c;
    }

    private Transform Piece(PrimitiveType p, Transform parent, Vector3 pos, Vector3 size, Material m, string n, Vector3? euler = null)
    {
        var go = Build.Part(p, parent, pos, size, m, n, euler ?? Vector3.zero);
        var c = go.GetComponent<Collider>(); if (c != null) { c.enabled = false; Destroy(c); }
        return go.transform;
    }

    private void Make()
    {
        var trim = Build.Mat(new Color(0.13f, 0.13f, 0.14f), 0.35f); var face = Build.Mat(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0f, new Color(0.012f, 0.012f, 0.014f));
        var mark = Build.Mat(new Color(0.92f, 0.92f, 0.88f), 0.1f, 0f, new Color(0.28f, 0.28f, 0.26f)); var red = Build.Mat(new Color(0.95f, 0.3f, 0.12f), 0.2f, 0f, new Color(0.6f, 0.12f, 0.03f));
        off = Build.Mat(new Color(0.09f, 0.09f, 0.09f), 0.2f); green = Build.Mat(new Color(0.1f, 0.9f, 0.3f), 0.2f, 0f, new Color(0.05f, 0.8f, 0.2f)); amber = Build.Mat(new Color(1f, 0.6f, 0.1f), 0.2f, 0f, new Color(0.9f, 0.4f, 0.02f)); blue = Build.Mat(new Color(0.2f, 0.5f, 1f), 0.2f, 0f, new Color(0.1f, 0.3f, 0.9f));

        var wheel = v.steeringWheel; bool tall = v is CombineVehicle || v is Tractor;
        Vector3 hub = wheel != null ? transform.InverseTransformPoint(wheel.position) : new Vector3(0f, -0.42f, 0.5f);
        var hood = new GameObject("Dials").transform; hood.SetParent(transform, false);
        hood.localPosition = hub + new Vector3(0f, tall ? 0.03f : 0.05f, tall ? 0.12f : 0.16f);
        Vector3 to = hood.localPosition; hood.localRotation = Quaternion.Euler(Mathf.Clamp(Mathf.Atan2(-to.y, Mathf.Max(0.1f, to.z)) * Mathf.Rad2Deg * 0.85f, 5f, 50f), 0f, 0f);   // turned up to the eyes
        Piece(PrimitiveType.Cube, hood, new Vector3(0f, 0f, 0.03f), new Vector3(0.34f, 0.17f, 0.05f), trim, "Hood");
        Piece(PrimitiveType.Cube, hood, new Vector3(0f, 0.09f, -0.015f), new Vector3(0.35f, 0.012f, 0.1f), trim, "Hood roof");
        speed = Dial(hood, new Vector3(-0.082f, 0.008f, 0f), 0.062f, 9, face, mark, red);
        rpm = Dial(hood, new Vector3(0.082f, 0.008f, 0f), 0.062f, 7, face, mark, red);
        fuel = Dial(hood, new Vector3(0f, -0.038f, 0f), 0.028f, 3, face, mark, red);
        lampL = Lamp(hood, -0.03f); lampFuel = Lamp(hood, -0.01f); lampLight = Lamp(hood, 0.01f); lampR = Lamp(hood, 0.03f);

        if (v is CombineVehicle)
        {
            Piece(PrimitiveType.Cube, transform, new Vector3(0f, -0.66f, 0.86f), new Vector3(1.42f, 0.07f, 0.16f), trim, "Cowl");
            Piece(PrimitiveType.Cube, transform, new Vector3(0.46f, -0.62f, 0.3f), new Vector3(0.17f, 0.42f, 0.62f), trim, "Console");
            Piece(PrimitiveType.Cube, transform, new Vector3(0.46f, -0.405f, 0.38f), new Vector3(0.11f, 0.012f, 0.3f), face, "Console top");
            for (int i = 0; i < 4; i++) Piece(PrimitiveType.Cylinder, transform, new Vector3(0.43f + 0.06f * (i % 2), -0.395f, 0.27f + 0.05f * (i / 2)), new Vector3(0.026f, 0.008f, 0.026f), i == 0 ? red : i == 1 ? green : amber, "Button");
            lever = new GameObject("Drive lever").transform; lever.SetParent(transform, false); lever.localPosition = new Vector3(0.46f, -0.42f, 0.46f);
            Piece(PrimitiveType.Cylinder, lever, new Vector3(0f, 0.07f, 0f), new Vector3(0.018f, 0.07f, 0.018f), mark, "Rod");
            Piece(PrimitiveType.Sphere, lever, new Vector3(0f, 0.15f, 0f), new Vector3(0.05f, 0.06f, 0.05f), trim, "Knob");
        }

        painted = GraphicsEnhancer.Preset < 2 || Application.isMobilePlatform || !Rp.IsHdrp;
        if (v is CombineVehicle) { AddMirror(new Vector3(-0.826f, -0.207f, 0.9f), 0.118f, 0.232f, -7f, false); AddMirror(new Vector3(0.826f, -0.207f, 0.9f), 0.118f, 0.232f, 7f, false); }
        else if (v is Tractor) { AddMirror(new Vector3(-0.66f, -0.02f, 0.85f), 0.13f, 0.2f, -8f, true); AddMirror(new Vector3(0.66f, -0.02f, 0.85f), 0.13f, 0.2f, 8f, true); }
        else if (v.Def == null || !v.Def.Open) { AddMirror(new Vector3(-0.387f, -0.088f, 0.6f), 0.115f, 0.1f, -10f, true); AddMirror(new Vector3(0.06f, 0.13f, 0.5f), 0.2f, 0.06f, 0f, true);   // over the round one on the door; the other clear of the HUD cards }
    }

    private Transform Dial(Transform parent, Vector3 at, float r, int marks, Material face, Material mark, Material red)
    {
        Piece(PrimitiveType.Cylinder, parent, at, new Vector3(r * 2f, 0.003f, r * 2f), face, "Dial", new Vector3(90f, 0f, 0f));
        for (int i = 0; i < marks; i++)
        {
            float a = Angle(i / (float)(marks - 1)); Quaternion q = Quaternion.Euler(0f, 0f, a);
            Piece(PrimitiveType.Cube, parent, at + q * new Vector3(0f, r * 0.84f, 0f) + new Vector3(0f, 0f, -0.004f), new Vector3(r * 0.05f, r * (i % 2 == 0 ? 0.22f : 0.13f), 0.002f), i == marks - 1 ? red : mark, "Mark", new Vector3(0f, 0f, a));
        }
        var n = new GameObject("Needle").transform; n.SetParent(parent, false); n.localPosition = at + new Vector3(0f, 0f, -0.008f);
        Piece(PrimitiveType.Cube, n, new Vector3(0f, r * 0.36f, 0f), new Vector3(r * 0.06f, r * 0.9f, 0.002f), red, "Hand");
        Piece(PrimitiveType.Cylinder, n, Vector3.zero, new Vector3(r * 0.24f, 0.003f, r * 0.24f), mark, "Cap", new Vector3(90f, 0f, 0f));
        return n;
    }

    private Renderer Lamp(Transform hood, float x) => Piece(PrimitiveType.Cylinder, hood, new Vector3(x, 0.066f, -0.001f), new Vector3(0.013f, 0.003f, 0.013f), off, "Lamp", new Vector3(90f, 0f, 0f)).GetComponent<Renderer>();

    private void AddMirror(Vector3 at, float w, float h, float outDeg, bool frame)
    {
        var t = new GameObject("Mirror").transform; t.SetParent(transform, false); t.localPosition = at;
        t.localRotation = Quaternion.LookRotation(at.normalized, Vector3.up);        // its glass looks at the driver
        if (frame)
        {
            var trim = Build.Mat(new Color(0.1f, 0.1f, 0.11f), 0.35f);
            Piece(PrimitiveType.Cube, t, new Vector3(0f, 0f, 0.012f), new Vector3(w + 0.018f, h + 0.018f, 0.02f), trim, "Mirror frame");
            if (v is Tractor) Piece(PrimitiveType.Cylinder, t, new Vector3(0f, -h * 0.5f - 0.2f, 0.02f), new Vector3(0.018f, 0.2f, 0.018f), trim, "Mirror arm");
            else if (Mathf.Abs(outDeg) < 1f) Piece(PrimitiveType.Cylinder, t, new Vector3(0f, h * 0.5f + 0.04f, 0.02f), new Vector3(0.012f, 0.05f, 0.012f), trim, "Mirror arm");
        }
        var m = new Mirror { at = t };
        var glass = Piece(PrimitiveType.Quad, t, new Vector3(0f, 0f, -0.002f), new Vector3(-w, h, 1f), Painted(), "Mirror glass");   // -w: a mirror turns left and right round
        m.glass = glass.GetComponent<Renderer>();
        if (!painted)
        {
            m.rt = new RenderTexture(w > h ? 256 : 128, w > h ? Mathf.RoundToInt(256f * h / w) : Mathf.RoundToInt(128f * h / w), 16) { name = "Mirror" };
            var mat = new Material(Rp.Unlit()) { name = "Mirror" }; Rp.SetBaseMap(mat, m.rt); mat.mainTexture = m.rt; Rp.SetColor(mat, new Color(0.88f, 0.9f, 0.92f));
            m.glass.sharedMaterial = mat;
            var go = new GameObject("Mirror camera"); go.transform.SetParent(transform, false);
            Vector3 p = at; if (Mathf.Abs(outDeg) > 1f) p.x += Mathf.Sign(at.x) * 0.25f; else p.z = -0.5f;
            go.transform.localPosition = p; go.transform.localRotation = Quaternion.Euler(4f, 180f - outDeg, 0f);
            var c = go.AddComponent<Camera>(); c.enabled = false; c.targetTexture = m.rt; c.fieldOfView = w > h ? 24f : 38f; c.nearClipPlane = 0.1f; c.farClipPlane = 160f;
            c.cullingMask = ~((1 << 5) | (1 << MazraaFx.Layer)); c.depth = -9f;
            var hd = go.AddComponent<HDAdditionalCameraData>(); hd.customRenderingSettings = true; hd.hasPersistentHistory = true; hd.stopNaNs = true;
            foreach (var f in new[] { FrameSettingsField.ShadowMaps, FrameSettingsField.SSAO, FrameSettingsField.SSR, FrameSettingsField.Volumetrics, FrameSettingsField.ContactShadows, FrameSettingsField.Refraction, FrameSettingsField.Distortion, FrameSettingsField.MotionVectors, FrameSettingsField.VolumetricClouds })
            { hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; hd.renderingPathCustomFrameSettings.SetEnabled(f, false); }
            m.cam = c;
        }
        var all = new Mirror[mirrors.Length + 1]; mirrors.CopyTo(all, 0); all[mirrors.Length] = m; mirrors = all;
    }

    /// <summary>Sky over land, for the graphics levels that cannot afford a second picture.</summary>
    private static Material Painted()
    {
        if (paint != null) return paint;
        const int H = 32; var t = new Texture2D(4, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[4 * H];
        for (int y = 0; y < H; y++)
        {
            float k = y / (float)(H - 1);
            Color c = k > 0.55f ? Color.Lerp(new Color(0.78f, 0.82f, 0.84f), new Color(0.42f, 0.58f, 0.74f), (k - 0.55f) / 0.45f) : Color.Lerp(new Color(0.5f, 0.42f, 0.31f), new Color(0.7f, 0.62f, 0.5f), k / 0.55f);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        t.SetPixels(px); t.Apply();
        paint = Build.Mat(new Color(0.99f, 1f, 1f), 0.9f); paint = new Material(paint) { name = "Painted mirror" }; Rp.SetBaseMap(paint, t);
        return paint;
    }

    private void LateUpdate()
    {
        if (v == null) return;
        float dt = Time.deltaTime; var d = v.Drive;
        if (dt > 0f && d != null)
        {
            sSpeed.Step(Mathf.Abs(v.Speed) / Mathf.Max(3f, v.maxSpeed * 1.1f), 9f, 1f, dt);
            sRpm.Step(d.EngineOn ? d.Rpm / Mathf.Max(1000f, d.governorRpm * 1.15f) : 0f, 11f, 0.8f, dt);
            sFuel.Step(v.Fuel / Mathf.Max(1f, v.fuelCapacity), 3f, 1f, dt);
            speed.localRotation = Quaternion.Euler(0f, 0f, Angle(sSpeed.x)); rpm.localRotation = Quaternion.Euler(0f, 0f, Angle(sRpm.x)); fuel.localRotation = Quaternion.Euler(0f, 0f, Angle(sFuel.x));
            if (lever != null) lever.localRotation = Quaternion.Euler(Mathf.Clamp(v.Speed / Mathf.Max(1f, v.maxSpeed) * 60f, -18f, 32f), 0f, 0f);
            Light(lampL, lamps != null && lamps.IndicatorLeftOn, green); Light(lampR, lamps != null && lamps.IndicatorRightOn, green);
            Light(lampFuel, v.Fuel < v.fuelCapacity * 0.15f, amber); Light(lampLight, lamps != null && lamps.TailLit, blue);
        }
        if (painted) return;
        if (live != null) { live.enabled = false; live = null; }     // it drew last frame
        if ((next -= Time.unscaledDeltaTime) > 0f) return;
        next = 1f / MirrorHz;
        live = mirrors[turn++ % mirrors.Length].cam; if (live != null) live.enabled = true;
    }

    private void Light(Renderer r, bool on, Material lit) { var to = on ? lit : off; if (r != null && r.sharedMaterial != to) r.sharedMaterial = to; }

    private void OnDisable() { if (live != null) { live.enabled = false; live = null; } }
    private void OnDestroy() { foreach (var m in mirrors) { if (m.rt != null) { if (m.cam != null) m.cam.targetTexture = null; Destroy(m.glass != null ? m.glass.sharedMaterial : null); m.rt.Release(); Destroy(m.rt); } } }
}
