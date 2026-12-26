using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A short line over somebody's head (one at a time), in the region's own dialect.</summary>
public static class WorldBark
{
    private static readonly (string en, string ar)[] Najd =
    {
        ("Peace be upon you!", "السلام عليكم!"), ("Welcome, welcome!", "يا هلا ومرحبا!"), ("How is the farm?", "وش علوم المزرعة؟"), ("Come, have coffee!", "أقلط، القهوة جاهزة!"), ("God give you strength!", "الله يعطيك العافية!"),
        ("You brought dates?", "معك تمر؟"),
    };
    private static readonly (string en, string ar)[] Delta =
    {
        ("Peace be upon you!", "السلام عليكم!"), ("Good morning, neighbour!", "صباح الفل يا جار!"), ("How are the crops?", "أخبار الزرع إيه؟"), ("Come drink tea!", "اتفضل اشرب شاي!"), ("You lit up the place!", "نوّرت البلد!"),
        ("Is that mud or cologne?", "دي طينة ولا ريحة؟"),
    };
    public static IEnumerable<(string en, string ar)> All { get { foreach (var l in Najd) yield return l; foreach (var l in Delta) yield return l; } }
    private static GameObject bubble; private static TMPro.TextMeshPro text; private static float until;
    public static string Last { get; private set; } = "";
    public static int Said { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { bubble = null; text = null; until = 0f; Last = ""; Said = 0; }

    public static (string en, string ar) Greeting(int id, bool female)
    {
        var l = Regions.CurrentId == "nile_delta" ? Delta : Najd; int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 0;
        return female ? l[(id + day) % 3] : l[(id + day) % l.Length];
    }

    public static void Say(Transform who, (string en, string ar) line)
    {
        if (who == null || Time.time < until) return;
        until = Time.time + 2.6f; Last = line.en; Said++;
        if (bubble == null)
        {
            bubble = new GameObject("Bark"); text = bubble.AddComponent<TMPro.TextMeshPro>(); text.alignment = TMPro.TextAlignmentOptions.Center; text.fontSize = 2.2f; text.color = new Color(1f, 0.97f, 0.88f); text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            Loc.ExcludeFromScene(text); bubble.AddComponent<Billboard>().keepText = true; bubble.AddComponent<BarkTimer>();
        }
        bubble.transform.SetParent(who, false); bubble.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        if (Loc.IsArabic) { var f = Loc.ArabicFont; if (f != null) text.font = f; ArabicAutoWrap.Ensure(text); text.text = Loc.Display(Loc.Of(line.ar)); } else text.text = line.en;
        bubble.SetActive(true);
    }
    /// <summary>Is the current line over?</summary>
    public static bool Done => Time.time >= until;
}
