using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one material a vehicle or machine is drawn with: a lit material whose albedo and mask map are painted from the model's
/// atlas for its colour, dust, mud and rust (Resources/Shaders/VehicleBake, a blit when something changed, nothing per frame).
/// Own vehicles have their own; traffic and machines share one per colour. Without a graphics device the plain atlas is used.
/// </summary>
public sealed class VehicleAtlas
{
    /// <summary>The baked occlusion is 0 on treads and in the wheel arches: with no sun on them they came out as pitch black patches.</summary>
    public const float AoFloor = 0.45f;
    private static readonly Dictionary<string, VehicleAtlas> shared = new Dictionary<string, VehicleAtlas>();
    private static Material bake; private static bool bakeTried;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { shared.Clear(); bake = null; bakeTried = false; }

    public Material Material { get; private set; }
    public Color? Paint { get; private set; }
    /// <summary>The film of dust a road vehicle never loses (drawn only; Dust stays 0 after a wash).</summary>
    public const float RoadDust = 0.2f;
    public float Dust { get; private set; }
    public float Mud { get; private set; }
    public float Rust { get; private set; }
    /// <summary>Times the textures were painted (tests, profiling).</summary>
    public int Bakes { get; private set; }

    private readonly Texture2D albedo, mask, tint;
    private readonly bool mudInAlpha;
    private readonly int size;
    private RenderTexture colour, surface;

    private VehicleAtlas(string dir, bool detailed, Color? paint, bool machine)
    {
        string small = machine ? "" : "_1K", large = machine ? "_2K" : "";
        bool big = detailed && GraphicsEnhancer.Preset >= 2;
        albedo = Load(dir + "_Albedo" + (big ? large : small)) ?? Load(dir + "_Albedo");
        mask = Load(dir + "_Mask" + small) ?? Load(dir + "_Mask");
        tint = Load(dir + "_Tint" + small) ?? Load(dir + "_Tint");
        mudInAlpha = machine; size = big ? 2048 : 1024;
        Paint = paint;
        if (albedo == null) return;                                              // the importer's materials stay
        Material = new Material(Rp.Lit()) { name = "VehicleAtlas " + dir.Substring(dir.LastIndexOf('/') + 1) };
        Rp.SetColor(Material, Color.white); Rp.SetBaseMap(Material, albedo); Rp.SetMetallic(Material, 0f); Rp.SetSmoothness(Material, 0.4f);
        if (mask != null && Rp.IsHdrpLit(Material))
        {
            Material.SetTexture("_MaskMap", mask); Material.EnableKeyword("_MASKMAP");
            foreach (var p in new[] { "_MetallicRemap", "_SmoothnessRemap", "_AORemap" }) { Material.SetFloat(p + "Min", 0f); Material.SetFloat(p + "Max", 1f); }
            Material.SetFloat("_AORemapMin", AoFloor);
        }
        Texture2D normal = Load(dir + (machine || big ? "_Normal" : "_Normal_1K"));   // remade road vehicles have one too
        Rp.SetNormalMap(Material, normal != null ? normal : Texture2D.normalTexture);   // always one: the player only ships the mask + normal variant of the shader
        Rp.Validate(Material);
        Repaint();
    }

    private static Texture2D Load(string path) { var t = Resources.Load<Texture2D>(path); return t != null ? t : null; }

    public static VehicleAtlas Own(string dir, Color? paint) { var a = new VehicleAtlas(dir, true, paint, false); return a.Material != null ? a : null; }

    public static VehicleAtlas Shared(string dir, Color? paint)
    {
        string key = dir + (paint.HasValue ? ColorUtility.ToHtmlStringRGB(paint.Value) : "");
        if (!shared.TryGetValue(key, out var a)) { shared[key] = a = new VehicleAtlas(dir, false, paint, false); a.Set(0.3f, 0f, 0f); }
        return a.Material != null ? a : null;
    }

    /// <summary>All farm machines use one atlas; they get dirty together (they do the same work).</summary>
    public static VehicleAtlas Machines
    {
        get
        {
            if (!shared.TryGetValue("machines", out var a)) shared["machines"] = a = new VehicleAtlas("Models/Machines/Shared/Machines", true, null, true);
            return a.Material != null ? a : null;
        }
    }

    public void SetPaint(Color? c) { if (Paint.Equals(c)) return; Paint = c; Repaint(); }

    /// <summary>Condition 0..1, in steps: the textures are only painted again when a step is passed.</summary>
    public void Set(float dust, float mud, float rust)
    {
        dust = Step(dust); mud = Step(mud); rust = Step(rust);
        if (dust == Dust && mud == Mud && rust == Rust) return;
        Dust = dust; Mud = mud; Rust = rust;
        Repaint();
    }

    private static float Step(float v) => Mathf.Round(Mathf.Clamp01(v) * 8f) / 8f;

    /// <summary>The graphics device lost our textures (resolution change, sleep): paint them again.</summary>
    public void Check() { if (colour != null && !colour.IsCreated()) Repaint(); }

    private void Repaint()
    {
        if (Material == null || tint == null) return;
        // no early way out for a clean one: every car out here wears a little road dust
        if (!bakeTried)
        {
            bakeTried = true;
            var sh = Resources.Load<Shader>("Shaders/VehicleBake");
            if (sh != null && sh.isSupported && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) bake = new Material(sh);
        }
        if (bake == null) return;
        if (colour == null) { colour = Target(size, RenderTextureReadWrite.sRGB); Rp.SetBaseMap(Material, colour); }
        bake.SetTexture("_TintMask", tint);
        Color p = Paint ?? Color.white;
        bake.SetVector("_Paint", new Vector4(Lin(p.r), Lin(p.g), Lin(p.b), Paint.HasValue ? 1f : 0f));
        bake.SetVector("_Wear", new Vector4(mudInAlpha ? Dust : Mathf.Max(Dust, RoadDust), Mud, Rust, mudInAlpha ? 1f : 0f));
        bool delta = Regions.IsEgypt;
        bake.SetVector("_DustColour", delta ? new Vector4(0.33f, 0.26f, 0.18f, 1f) : new Vector4(0.50f, 0.37f, 0.23f, 1f));
        bake.SetVector("_MudColour", delta ? new Vector4(0.085f, 0.055f, 0.034f, 1f) : new Vector4(0.20f, 0.125f, 0.07f, 1f));
        var was = RenderTexture.active;
        Graphics.Blit(albedo, colour, bake, 0);
        if (mask != null && Rp.IsHdrpLit(Material))
        {
            if (surface == null) { surface = Target(1024, RenderTextureReadWrite.Linear); Material.SetTexture("_MaskMap", surface); }
            Graphics.Blit(mask, surface, bake, 1);
            surface.GenerateMips();
        }
        RenderTexture.active = was;
        colour.GenerateMips();
        Bakes++;
    }

    private static float Lin(float c) => Mathf.Pow(c, 2.2f);

    private static RenderTexture Target(int size, RenderTextureReadWrite rw)
    {
        var t = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, rw) { name = "Vehicle atlas", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat };
        t.Create();
        return t;
    }

    public void Release()
    {
        if (colour != null) { colour.Release(); Object.Destroy(colour); }
        if (surface != null) { surface.Release(); Object.Destroy(surface); }
        if (Material != null) Object.Destroy(Material);
        colour = surface = null; Material = null;
    }
}
