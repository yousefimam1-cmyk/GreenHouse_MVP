using System.Collections.Generic;
using UnityEngine;

/// <summary>What people carry while they work: hoe, watering can, harvest basket, seed bag, crate. Made in code once, shared by everybody.</summary>
public class PersonTools
{
    public enum Kind { None, Hoe, Can, Basket, SeedBag, Crate }
    private readonly PersonBody body; private readonly Dictionary<Kind, GameObject> made = new Dictionary<Kind, GameObject>();
    public Kind Shown { get; private set; }
    public PersonTools(PersonBody b) { body = b; }

    public static Kind For(string clip) => clip == "work-hoe" ? Kind.Hoe : clip == "work-water" ? Kind.Can : clip == "work-pick" ? Kind.Basket : clip == "work-sow" ? Kind.SeedBag : clip == "carry-walk" || clip == "carry-idle" ? Kind.Crate : Kind.None;

    public void Show(Kind k)
    {
        if (Shown == k) return;
        GameObject g; if (made.TryGetValue(Shown, out g) && g != null) g.SetActive(false);
        Shown = k; if (k == Kind.None) return;
        if (!made.TryGetValue(k, out g) || g == null) { g = Make(k); made[k] = g; }
        g.SetActive(true);
    }

    private GameObject Make(Kind k)
    {
        var go = new GameObject("Tool " + k); int h = System.Array.IndexOf(PeopleData.BoneNames, "RightHand"); var j = body.Data.joints;
        Vector3 f = (j[h + 1] - j[h]).normalized, t = j[h + 2] - j[h]; t = (t - f * Vector3.Dot(t, f)).normalized; var m = new WorldMesh();
        if (k == Kind.Hoe)
        {   // along the thumb side, as the hoeing clip holds it: ash handle, iron eye, a broad fas blade
            Bone(go, "RightHand", f * 0.085f + Vector3.Cross(f, t) * 0.025f, Quaternion.LookRotation(t, f));
            var q = Quaternion.Euler(90f, 0f, 0f); m.Cylinder(new Vector3(0f, 0f, -0.50f), 0.016f, 1.26f, 10, q, Wood);
            m.Cylinder(new Vector3(0f, 0.03f, 0.72f), 0.026f, 0.06f, 10, Quaternion.Euler(180f, 0f, 0f), Iron);
            m.Box(new Vector3(0f, -0.21f, 0.700f), new Vector3(0.15f, 0.20f, 0.007f), Quaternion.Euler(12f, 0f, 0f), Iron); m.Box(new Vector3(0f, -0.21f, 0.745f), new Vector3(0.152f, 0.022f, 0.005f), Quaternion.Euler(12f, 0f, 0f), Edge);
        }
        else if (k == Kind.Can)
        {   // hangs level under the hand, spout forward
            Rest(go, "RightHand", new Vector3(0f, -0.045f, 0.03f), "work-water");
            m.Cylinder(new Vector3(0f, -0.36f, 0f), 0.105f, 0.23f, 18, Quaternion.identity, Tin); m.Cylinder(new Vector3(0f, -0.365f, 0f), 0.109f, 0.012f, 18, Quaternion.identity, Edge); m.Cylinder(new Vector3(0f, -0.14f, 0f), 0.109f, 0.012f, 18, Quaternion.identity, Edge);
            Tube(m, 0.009f, Tin, new Vector3(0f, -0.135f, -0.095f), new Vector3(0f, -0.05f, -0.075f), new Vector3(0f, -0.005f, -0.02f), new Vector3(0f, -0.005f, 0.04f), new Vector3(0f, -0.06f, 0.09f), new Vector3(0f, -0.135f, 0.095f));
            Tube(m, 0.016f, Tin, new Vector3(0f, -0.32f, 0.09f), new Vector3(0f, -0.24f, 0.22f), new Vector3(0f, -0.13f, 0.33f)); m.Cone(new Vector3(0f, -0.135f, 0.325f), 0.017f, 0.05f, 14, Tin, 0.045f);
        }
        else if (k == Kind.Basket)
        {   // a palm-leaf basket (zanbil, maqtaf) on the left arm, half full
            Rest(go, "LeftHand", new Vector3(0f, -0.02f, 0.02f), "work-pick");
            m.Cone(new Vector3(0f, -0.33f, 0f), 0.125f, 0.22f, 18, Palm, 0.185f); m.Cone(new Vector3(0f, -0.325f, 0f), 0.118f, 0.21f, 18, PalmDark, 0.176f); for (int i = 0; i < 3; i++) Ring(m, new Vector3(0f, -0.30f + i * 0.085f, 0f), 0.132f + i * 0.023f, 0.007f, PalmDark); Ring(m, new Vector3(0f, -0.11f, 0f), 0.186f, 0.011f, Palm);
            for (int i = 0; i < 2; i++) { float s = i * 2 - 1; Tube(m, 0.009f, PalmDark, new Vector3(-0.08f, -0.11f, s * 0.165f), new Vector3(-0.05f, 0f, s * 0.07f), new Vector3(0.05f, 0f, s * 0.07f), new Vector3(0.08f, -0.11f, s * 0.165f)); }
            for (int i = 0; i < 16; i++) { float a = i * 2.4f, r = 0.125f * Mathf.Sqrt((i + 0.5f) / 16f); m.Dome(new Vector3(Mathf.Cos(a) * r, -0.150f + 0.02f * (i % 3), Mathf.Sin(a) * r), 0.036f, i % 4 == 0 ? Green : Red, false); }
        }
        else if (k == Kind.SeedBag)
        {   // jute bag held against the left hip
            Rest(go, "LeftHand", new Vector3(0f, -0.02f, 0.05f), "work-sow");
            m.Cone(new Vector3(0f, -0.27f, 0f), 0.095f, 0.10f, 14, Jute, 0.135f); m.Cone(new Vector3(0f, -0.17f, 0f), 0.135f, 0.13f, 14, Jute, 0.105f); Ring(m, new Vector3(0f, -0.035f, 0f), 0.107f, 0.014f, Jute); m.Dome(new Vector3(0f, -0.10f, 0f), 0.095f, Grain);
        }
        else
        {   // a slatted crate of vegetables between both hands
            var chest = body.Bone("Hips"); go.transform.SetParent(chest, false); go.transform.localPosition = new Vector3(0f, 0.02f, 0.42f);
            const float W = 0.40f, D = 0.28f, H = 0.21f;
            for (int i = 0; i < 3; i++) foreach (float s in new[] { -1f, 1f }) { float y = 0.005f + i * 0.072f; m.Box(new Vector3(0f, y, s * D * 0.5f), new Vector3(W, 0.055f, 0.009f), Quaternion.identity, Wood); m.Box(new Vector3(s * W * 0.5f, y, 0f), new Vector3(0.009f, 0.055f, D), Quaternion.identity, Wood); }
            foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) m.Box(new Vector3(a * (W * 0.5f - 0.014f), 0f, b * (D * 0.5f - 0.014f)), new Vector3(0.022f, H, 0.022f), Quaternion.identity, Wood);
            m.Box(new Vector3(0f, 0f, 0f), new Vector3(W, 0.01f, D), Quaternion.identity, Wood);
            for (int x = 0; x < 6; x++) for (int z = 0; z < 4; z++) m.Dome(new Vector3((x - 2.5f) * 0.062f, 0.135f + 0.016f * ((x * 3 + z * 5) % 3), (z - 1.5f) * 0.060f), 0.040f, (x + z * 2) % 7 == 0 ? Green : Red, false);
        }
        m.Emit(go.transform, "Tool", false);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = body.gameObject.layer;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        return go;
    }

    private void Bone(GameObject go, string bone, Vector3 at, Quaternion turn) { go.transform.SetParent(body.Bone(bone), false); go.transform.localPosition = at; go.transform.localRotation = turn; }

    /// <summary>Hang something from a hand so that it is upright in the first frame of a clip: turned back by the hand's rotation there.</summary>
    private void Rest(GameObject go, string bone, Vector3 offset, string clip)
    {
        Quaternion q = Quaternion.identity; int b = System.Array.IndexOf(PeopleData.BoneNames, bone); int hand = b;
        foreach (var c in PeopleData.Clips) if (c.name == clip) for (; b >= 0; b = PeopleData.Parents[b]) q = PeopleData.Rotation(c, 0, b) * q;
        Quaternion back = Quaternion.Inverse(q); var j = body.Data.joints; Vector3 palm = (j[hand + 1] - j[hand]) * 0.8f;
        Bone(go, bone, palm + back * offset, back);
    }

    private static void Tube(WorldMesh m, float r, Material mat, params Vector3[] p)
    {
        for (int i = 1; i < p.Length; i++) { Vector3 d = p[i] - p[i - 1]; m.Cylinder(p[i - 1] - d.normalized * r * 0.4f, r, d.magnitude + r * 0.8f, 8, Quaternion.FromToRotation(Vector3.up, d.normalized), mat); }
    }
    private static void Ring(WorldMesh m, Vector3 c, float r, float thick, Material mat)
    {
        const int N = 18; for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N; Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), q = c + new Vector3(Mathf.Cos(b) * r, 0f, Mathf.Sin(b) * r); m.Cylinder(p, thick, (q - p).magnitude, 6, Quaternion.FromToRotation(Vector3.up, (q - p).normalized), mat); }
    }

    private static Material Wood => Build.Mat(new Color(0.50f, 0.36f, 0.22f), 0.2f);
    private static Material Iron => Build.Mat(new Color(0.20f, 0.19f, 0.18f), 0.35f, 0.6f);
    private static Material Edge => Build.Mat(new Color(0.55f, 0.55f, 0.54f), 0.55f, 0.8f);
    private static Material Tin => Build.Mat(new Color(0.46f, 0.52f, 0.50f), 0.45f, 0.5f);
    private static Material Palm => Build.Mat(new Color(0.72f, 0.60f, 0.36f), 0.12f);
    private static Material PalmDark => Build.Mat(new Color(0.52f, 0.40f, 0.22f), 0.1f);
    private static Material Jute => Build.Mat(new Color(0.60f, 0.48f, 0.31f), 0.06f);
    private static Material Grain => Build.Mat(new Color(0.78f, 0.62f, 0.32f), 0.1f);
    private static Material Red => Build.Mat(new Color(0.72f, 0.12f, 0.07f), 0.55f);
    private static Material Green => Build.Mat(new Color(0.34f, 0.45f, 0.14f), 0.4f);
}
