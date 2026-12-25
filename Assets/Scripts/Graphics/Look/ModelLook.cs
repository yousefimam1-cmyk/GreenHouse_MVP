using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Material pass for imported models (Build.TryModel calls Upgrade once per instance): animals get matte fur / wool /
/// feather materials (no plastic shine; sheep and goats get the CC0 wool weave on their fleece), characters get matte
/// skin and cloth, and every model casts and receives shadows. Replacements are cached per source material, so all
/// copies of an animal share one material (batching, low RAM). Vehicles and crops are left alone (their own systems).
/// On High / Ultra the opaque matte materials get a character copy (HDRP/Lit with a soft skin / cloth sheen: a little more
/// smoothness; HDRP's SSAO, contact shadows and sky light do the rest); Refresh swaps them back and forth when the preset
/// changes (MaxLook). The old hand-written URP Mazraa/Character shader is gone with the HDRP switch.
/// </summary>
public static class ModelLook
{
    private static readonly Dictionary<Material, Material> upgraded = new Dictionary<Material, Material>();
    // High / Ultra: matte material -> character copy (HDRP/Lit with sheen), and back
    private static readonly Dictionary<Material, Material> styled = new Dictionary<Material, Material>();
    private static readonly Dictionary<Material, Material> unstyled = new Dictionary<Material, Material>();
    private static readonly HashSet<Material> mattes = new HashSet<Material>();
    private static Shader characterShader;
    private static bool shaderTried;
    public const string CharacterShader = Rp.LitName;
    /// <summary>Extra smoothness of the character copy over the matte material (skin / cloth sheen).</summary>
    public const float CharacterSheen = 0.12f;
    public static int Upgraded { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { upgraded.Clear(); styled.Clear(); unstyled.Clear(); mattes.Clear(); characterShader = null; shaderTried = false; Upgraded = 0; }

    /// <summary>The character shader (HDRP/Lit), or null when it is not in the build / not supported (the matte material is kept).</summary>
    public static Shader Character()
    {
        if (!shaderTried) { shaderTried = true; var s = Shader.Find(CharacterShader); if (s != null && s.isSupported) characterShader = s; }
        return characterShader;
    }

    /// <summary>The material to draw with for the current preset: the character copy on High / Ultra.</summary>
    public static Material Styled(Material matte)
    {
        if (matte == null || !MaxLook.CharactersOn || !mattes.Contains(matte) || Character() == null) return matte;
        Material s;
        if (styled.TryGetValue(matte, out s) && s != null) return s;
        s = new Material(matte);
        if (s.shader != Character() && (s.shader == null || s.shader.name != CharacterShader)) s.shader = Character();
        Rp.SetSmoothness(s, Mathf.Min(0.6f, Rp.GetSmoothness(matte, 0.18f) + CharacterSheen));
        s.name = matte.name + " (character)";
        styled[matte] = s; unstyled[s] = matte;
        return s;
    }

    /// <summary>Preset change: swap every upgraded model between the matte material and its character copy. Returns swaps.</summary>
    public static int Refresh()
    {
        if (mattes.Count == 0) return 0;
        int swaps = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            var ms = r.sharedMaterials;
            if (ms == null) continue;
            bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i];
                if (m == null) continue;
                Material matte;
                if (!unstyled.TryGetValue(m, out matte)) matte = mattes.Contains(m) ? m : null;
                if (matte == null) continue;
                var want = Styled(matte);
                if (want != m) { ms[i] = want; changed = true; swaps++; }
            }
            if (changed) r.sharedMaterials = ms;
        }
        return swaps;
    }

    private static readonly string[] Animals = { "cow", "sheep", "goat", "chicken", "horse", "dog", "cat", "eagle", "camel", "pigeon", "bee", "duck", "donkey", "buffalo" };

    public static bool IsAnimal(string modelName)
    {
        string n = (modelName ?? "").ToLowerInvariant();
        foreach (var a in Animals) if (n.EndsWith(a) || n.Contains("/" + a)) return true;
        return false;
    }

    public static bool IsCharacter(string modelName) => (modelName ?? "").StartsWith("Characters/");

    /// <summary>Upgrade one freshly spawned model (no-op for vehicles, crops and unknown models).</summary>
    public static void Upgrade(GameObject go, string modelName)
    {
        if (go == null) return;
        bool animal = IsAnimal(modelName), person = IsCharacter(modelName);
        if (!animal && !person) return;
        string n = modelName.ToLowerInvariant();
        bool woolly = n.EndsWith("sheep") || n.EndsWith("goat");
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            var ms = r.sharedMaterials;
            if (ms == null) continue;
            bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i];
                if (m == null) continue;
                Material back;
                if (unstyled.TryGetValue(m, out back)) m = back;   // already styled (upgraded twice)
                Material up;
                if (mattes.Contains(m)) up = m;
                else if (!upgraded.TryGetValue(m, out up) || up == null)
                {
                    up = Make(m, animal, woolly, n);
                    upgraded[m] = up;
                }
                up = Styled(up);
                if (up != ms[i]) { ms[i] = up; changed = true; }
            }
            if (changed) r.sharedMaterials = ms;
        }
        Upgraded++;
    }

    private static Texture2D peopleMap;

    private static Material Make(Material src, bool animal, bool woolly, string model = "")
    {
        if (src.shader == null || !src.HasProperty("_Smoothness")) return src;
        Color c = Rp.GetColor(src);
        // Fleece (the light, low-saturation parts of sheep / goats): CC0 wool weave tinted with the model's colour.
        if (woolly && c.grayscale > 0.55f && Saturation(c) < 0.25f && LookLibrary.IsTextured(LookMat.Wool) && src.mainTexture == null)
            return LookLibrary.Tinted(LookMat.Wool, new Color(Mathf.Min(1f, c.r * 1.08f), Mathf.Min(1f, c.g * 1.06f), Mathf.Min(1f, c.b * 1.02f)), 0.05f);
        var m = new Material(src);
        m.name = src.name + (animal ? " (fur)" : " (matte)");
        // People: the models' colour map (skin, hair, clothes) is embedded in the FBX and was never linked, so they were plain white.
        if (!animal && Rp.GetBaseMap(m) == null)
        {
            if (peopleMap == null) peopleMap = Resources.Load<Texture2D>("Models/Textures/colormap_characters");
            if (peopleMap != null) { Rp.SetBaseMap(m, peopleMap); if (c.r > 0.95f && c.g > 0.95f && c.b > 0.95f) Rp.SetColor(m, Color.white); }
        }
        // Some animal models lost their colours on import (plain white, no texture): give them a coat by part name / species.
        if (animal && Rp.GetBaseMap(src) == null && c.r > 0.95f && c.g > 0.95f && c.b > 0.95f) Rp.SetColor(m, CoatColor(src.name, model));
        Rp.SetSmoothness(m, animal ? 0.08f : 0.18f);
        Rp.SetMetallic(m, 0f);
        if (m.renderQueue < 2450) mattes.Add(m);   // opaque only: cut-out / transparent parts keep their material
        // (no new shader keywords here: a keyword no shipped material uses has no variant in the build)
        return m;
    }

    /// <summary>Coat colour for an animal part whose material came in white: by the part's name first, then the species.</summary>
    public static Color CoatColor(string part, string model)
    {
        string p = (part ?? "").ToLowerInvariant(), m = (model ?? "").ToLowerInvariant();
        if (p.Contains("eye") || p.Contains("pupil") || p.Contains("nose") || p.Contains("hoof") || p.Contains("black")) return new Color(0.05f, 0.045f, 0.04f);
        if (p.Contains("beak") || p.Contains("leg") || p.Contains("feet") || p.Contains("yellow")) return new Color(0.86f, 0.62f, 0.16f);
        if (p.Contains("claw")) return new Color(0.12f, 0.1f, 0.09f);
        if (p.Contains("pink") || p.Contains("tongue") || p.Contains("ear")) return new Color(0.84f, 0.56f, 0.52f);
        if (p.Contains("comb") || p.Contains("red")) return new Color(0.7f, 0.12f, 0.1f);
        if (p.Contains("white")) return new Color(0.9f, 0.87f, 0.8f);
        if (p.Contains("grey") || p.Contains("gray")) return new Color(0.46f, 0.44f, 0.42f);
        if (p.Contains("brown") || p.Contains("wing") || p.Contains("tail") || p.Contains("mane")) return new Color(0.3f, 0.2f, 0.12f);
        if (m.EndsWith("eagle")) return p.Contains("head") ? new Color(0.88f, 0.84f, 0.74f) : new Color(0.36f, 0.26f, 0.17f);
        if (m.EndsWith("horse")) return p.EndsWith("006") || p.EndsWith("002") ? new Color(0.09f, 0.06f, 0.05f) : new Color(0.42f, 0.24f, 0.12f);
        if (m.EndsWith("cat")) return new Color(0.78f, 0.56f, 0.3f);
        if (m.EndsWith("dog")) return new Color(0.62f, 0.46f, 0.28f);
        if (m.EndsWith("cow")) return new Color(0.5f, 0.32f, 0.2f);
        if (m.EndsWith("chicken")) return new Color(0.9f, 0.84f, 0.72f);
        if (m.EndsWith("camel")) return new Color(0.74f, 0.56f, 0.36f);
        return new Color(0.7f, 0.6f, 0.48f);
    }

    private static float Saturation(Color c)
    {
        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        return max <= 0.001f ? 0f : (max - min) / max;
    }
}
