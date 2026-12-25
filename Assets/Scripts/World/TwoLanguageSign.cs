using System;
using TMPro;
using UnityEngine;

/// <summary>
/// The writing on a shop or road sign. English: both languages, like the real signs there. Arabic: only Arabic, bigger, in
/// the middle of the board. Follows the language while the game runs.
/// </summary>
public class TwoLanguageSign : MonoBehaviour
{
    private TMP_Text en, ar; private Func<string> arabic; private Vector3 below, middle; private float size;

    public static void On(GameObject holder, TMP_Text en, TMP_Text ar, Func<string> arabic, Vector3 middle)
    {
        var s = holder.AddComponent<TwoLanguageSign>();
        s.en = en; s.ar = ar; s.arabic = arabic; s.below = ar.transform.localPosition; s.middle = middle; s.size = ar.fontSize;
        s.Begin();
    }

    private void Begin() { Loc.OnLanguageChanged += Write; Write(); }

    private void OnDestroy() => Loc.OnLanguageChanged -= Write;

    private void Write()
    {
        if (en == null || ar == null) return;
        en.gameObject.SetActive(!Loc.IsArabic);
        ar.transform.localPosition = Loc.IsArabic ? middle : below;
        ar.fontSize = Loc.IsArabic ? size * 1.25f : size;
        ar.text = ArabicShaper.Shape(arabic());
    }
}
