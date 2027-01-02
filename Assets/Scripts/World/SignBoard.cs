using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The writing on every painted sign (name boards, road, shop, field, office, greenhouse, direction signs): always flat on the
/// board, in its middle, as big as fits inside it, never turned to the camera. English and Arabic follow the language while the
/// game runs. All = every sign standing now (SignTests and the robot scenario "signs" measure each one).
/// </summary>
public class SignBoard : MonoBehaviour
{
    public static readonly List<SignBoard> All = new List<SignBoard>();
    /// <summary>The words start this far in front of the board's face.</summary>
    public const float Lift = 0.012f;
    /// <summary>Part of the board the words may use.</summary>
    public const float FillX = 0.9f, FillY = 0.8f;

    /// <summary>Size of the board and how thick it is, in this object's own metres; this object is the middle of the board, front to -z.</summary>
    public float width, height, thickness;
    /// <summary>One letter size per kind of sign (TMP font size, 10 = 1 m of em); 0 = as large as the board takes.</summary>
    public float size;
    /// <summary>Kinds: road signposts, a post with a name, a bilingual name board.</summary>
    public const float RoadSize = 2.6f, PostSize = 2.4f, NameSize = 3.4f;
    /// <summary>A board this much wider than tall carries its two languages side by side.</summary>
    public const float SideBySide = 4f;
    /// <summary>English on the left and Arabic on the right (in two languages, on a long board).</summary>
    public bool Sided => second.Count > 0 && !Loc.IsArabic && width >= height * SideBySide;
    public bool twoSided;
    public readonly List<TextMeshPro> texts = new List<TextMeshPro>();
    private readonly List<TextMeshPro> second = new List<TextMeshPro>();   // the Arabic line of a sign in two languages
    private Func<string> en, ar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    /// <summary>Where a reader of the front (or back) stands: straight out from the board.</summary>
    public Vector3 Out(int side) => transform.rotation * new Vector3(0f, 0f, side == 0 ? -1f : 1f);

    /// <summary>
    /// Writes on a board that is there already. at = the middle of the board, rot * forward = into the board (the reader looks along
    /// it), thickness = how thick the board is. arabic null: one line in the language of the game; else both, as on real signs there.
    /// </summary>
    public static SignBoard Paint(Transform parent, Vector3 at, Quaternion rot, float width, float height, float thickness, Func<string> text, Func<string> arabic, Color ink, bool twoSided)
    {
        var go = new GameObject("Sign text"); go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = rot;
        var s = go.AddComponent<SignBoard>();
        s.width = width; s.height = height; s.thickness = thickness; s.twoSided = twoSided; s.en = text; s.ar = arabic;
        for (int side = 0; side < (twoSided ? 2 : 1); side++)
        {
            s.texts.Add(s.Line(side, ink));
            if (arabic != null) s.second.Add(s.Line(side, ink));
        }
        if (arabic != null) s.size = NameSize;
        s.Begin(); All.Add(s);
        return s;
    }
    public static SignBoard Paint(Transform parent, Vector3 at, Quaternion rot, float width, float height, float thickness, string key, Color ink, bool twoSided = true)
        {
        var s = Paint(parent, at, rot, width, height, thickness, () => "", null, ink, twoSided); s.SetKey(key); return s;
    }
    /// <summary>Set the letter size of this kind of sign.</summary>
    public SignBoard Sized(float s) { size = s; Write(); return this; }
    /// <summary>English key of a sign in one language (null = its words come from data).</summary>
    public string Key { get; private set; }
    public string FirstKey { get; private set; }
    /// <summary>Other words on the same board (the market is the "Village souq" on the Nile Delta).</summary>
    public void SetKey(string key) { if (FirstKey == null) FirstKey = key; Key = key; en = () => Loc.T(Key); Write(); }

    /// <summary>A small sign on its own post: foot at the parent's point "at" (parent space), the board turned by yaw; text is ready for display.</summary>
    public static SignBoard Stand(Transform parent, Vector3 at, float yaw, Func<string> text, float width = 1.3f, float height = 0.4f, float middle = 1.35f, Color? board = null)
    {
        var root = new GameObject("Name sign").transform; root.SetParent(parent, false); root.localPosition = at; root.localRotation = Quaternion.Euler(0f, yaw, 0f);
        root.gameObject.layer = parent != null ? parent.gameObject.layer : 0;
        var wood = Resources.Load<Material>("Models/Mazraa/Props/Materials/PH_weathered_brown_planks") ?? Build.Mat(new Color(0.42f, 0.29f, 0.17f), 0.1f); Color paint = board ?? new Color(0.16f, 0.36f, 0.22f);
        // the post ends under the board: nothing stands before the words on either face
        Build.Part(PrimitiveType.Cube, root, new Vector3(0f, (middle - height * 0.5f - 0.3f) * 0.5f, 0f), new Vector3(0.08f, middle - height * 0.5f + 0.3f, 0.08f), wood, "Post");
        Build.Part(PrimitiveType.Cube, root, new Vector3(0f, middle, 0f), new Vector3(width, height, 0.04f), Build.Mat(paint, 0.3f), "Board");
        foreach (float e in new[] { -1f, 1f })   // a wooden frame round the painted board
        {
            Build.Part(PrimitiveType.Cube, root, new Vector3(0f, middle + e * (height * 0.5f + 0.02f), 0f), new Vector3(width + 0.08f, 0.05f, 0.07f), wood, "Frame");
            Build.Part(PrimitiveType.Cube, root, new Vector3(e * (width * 0.5f + 0.02f), middle, 0f), new Vector3(0.05f, height, 0.07f), wood, "Frame");
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = root.gameObject.layer;
        var solid = root.gameObject.AddComponent<BoxCollider>(); float top = middle + height * 0.5f; solid.center = new Vector3(0f, top * 0.5f, 0f); solid.size = new Vector3(width, top, 0.12f);   // nobody walks through a sign
        return Paint(root, new Vector3(0f, middle, 0f), Quaternion.identity, width, height, 0.04f, text, null, Color.white, true);
    }
    public static SignBoard Stand(Transform parent, Vector3 at, float yaw, string key, float width = 1.3f, float height = 0.4f, float middle = 1.35f, Color? board = null)
        {
        width = Mathf.Max(width, Mathf.Min(2.2f, key.Length * 0.115f + 0.2f));   // the board grows with its words, so every post has the same letters
        var s = Stand(parent, at, yaw, () => "", width, height, middle, board); s.size = PostSize; s.SetKey(key); return s;
    }

    private TextMeshPro Line(int side, Color ink)
    {
        var go = new GameObject("Words", typeof(RectTransform)); go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, (side == 0 ? -1f : 1f) * (thickness * 0.5f + Lift)); go.transform.localRotation = Quaternion.Euler(0f, side == 0 ? 0f : 180f, 0f);
        var t = go.AddComponent<TextMeshPro>();
        t.alignment = TextAlignmentOptions.Midline;   // the middle of the letters themselves, not of the line with its empty room above
        t.color = ink; t.textWrappingMode = TextWrappingModes.NoWrap; t.margin = Vector4.zero; t.overflowMode = TextOverflowModes.Overflow;
        t.enableAutoSizing = true; t.fontSizeMin = 0.2f;
        Loc.ExcludeFromScene(t);
        return t;
    }

    private void Place(TextMeshPro t, float x, float y, float w, float h)
    {
        ((RectTransform)t.transform).sizeDelta = new Vector2(w, h);
        var p = t.transform.localPosition; t.transform.localPosition = new Vector3(x, y, p.z);
        t.fontSizeMax = Mathf.Max(0.3f, size > 0f ? Mathf.Min(size, h * 10f) : h * 10f); t.lineSpacing = -20f;
    }

    private void Begin() { Loc.OnLanguageChanged += Write; Write(); }

    /// <summary>Words, font and size for the language now.</summary>
    public void Write()
    {
        if (this == null || texts.Count == 0) return;
        float h = height * FillY, w = width * FillX; bool both = second.Count > 0 && !Loc.IsArabic, sided = Sided;
        float gap = width * 0.06f, half = (w - gap) * 0.5f;
        for (int i = 0; i < texts.Count; i++)
        {
            var t = texts[i]; if (t == null) continue;
            Loc.ApplyFont(t); t.text = second.Count > 0 && Loc.IsArabic ? ArabicShaper.Shape(ar()) : en();
            float mirror = i == 0 ? 1f : -1f;   // "left" is the reader's left, on either face
            // Arabic on the right from the right, English on the left from the left; on a tall board the Arabic on top
            t.alignment = sided ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
            if (sided) Place(t, -mirror * (half + gap) * 0.5f, 0f, half, h); else Place(t, 0f, both ? -h * 0.25f : 0f, w, both ? h * 0.48f : h);
            if (second.Count == 0) continue;
            var a = second[i]; a.gameObject.SetActive(both); if (!both) continue;
            Loc.ApplyFont(a); a.text = ArabicShaper.Shape(ar());
            a.alignment = sided ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
            if (sided) Place(a, mirror * (half + gap) * 0.5f, 0f, half, h); else Place(a, 0f, h * 0.25f, w, h * 0.5f);
            // the Arabic is never the smaller of the two
            t.ForceMeshUpdate(true, true); a.ForceMeshUpdate(true, true);
            if (t.fontSize > 0f && a.fontSize > 0f && a.fontSize < t.fontSize) { t.fontSizeMax = a.fontSize; t.ForceMeshUpdate(true, true); }
        }
    }

    /// <summary>Every line that shows now.</summary>
    public IEnumerable<TextMeshPro> Shown() { foreach (var t in texts) yield return t; if (!Loc.IsArabic) foreach (var t in second) yield return t; }

    private void OnDestroy() { Loc.OnLanguageChanged -= Write; All.Remove(this); }
}
