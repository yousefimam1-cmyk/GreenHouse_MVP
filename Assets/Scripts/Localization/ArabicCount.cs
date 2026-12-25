using System.Collections.Generic;
using System.Text;

/// <summary>
/// Number and noun: "2 يوم" reads "يومين", "5 يوم" "5 أيام", "12 أيام" "12 يوم", "1 يوم" "يوم واحد". Texts are written with
/// any form of the noun ("{0} يوم"); Loc.Display puts the right one. Units (كجم, ريال, جنيه, لتر) do not change when spoken.
/// </summary>
public static class ArabicCount
{
    // one, two, 3 to 10, 11 and more
    private static readonly string[][] Nouns =
    {
        new[] { "يوم", "يومين", "أيام", "يوم" }, new[] { "ساعة", "ساعتين", "ساعات", "ساعة" }, new[] { "دقيقة", "دقيقتين", "دقايق", "دقيقة" },
        new[] { "ثانية", "ثانيتين", "ثواني", "ثانية" }, new[] { "سنة", "سنتين", "سنين", "سنة" }, new[] { "موسم", "موسمين", "مواسم", "موسم" },
        new[] { "حوض", "حوضين", "أحواض", "حوض" }, new[] { "حقل", "حقلين", "حقول", "حقل" }, new[] { "غيط", "غيطين", "غيطان", "غيط" },
        new[] { "قطعة", "قطعتين", "قطع", "قطعة" }, new[] { "حتة", "حتتين", "حتت", "حتة" }, new[] { "محصول", "محصولين", "محاصيل", "محصول" },
        new[] { "حمامة", "حمامتين", "حمامات", "حمامة" }, new[] { "بيضة", "بيضتين", "بيضات", "بيضة" }, new[] { "مكان", "مكانين", "أماكن", "مكان" },
        new[] { "شغلانة", "شغلانتين", "شغلانات", "شغلانة" }, new[] { "شغلة", "شغلتين", "شغلات", "شغلة" }, new[] { "مهمة", "مهمتين", "مهام", "مهمة" },
        new[] { "جار", "جارين", "جيران", "جار" }, new[] { "طلب", "طلبين", "طلبات", "طلب" }, new[] { "عقد", "عقدين", "عقود", "عقد" },
        new[] { "حيوان", "حيوانين", "حيوانات", "حيوان" }, new[] { "شجرة", "شجرتين", "شجرات", "شجرة" }, new[] { "نخلة", "نخلتين", "نخلات", "نخلة" },
        new[] { "مرة", "مرتين", "مرات", "مرة" }, new[] { "خطوة", "خطوتين", "خطوات", "خطوة" }, new[] { "نقطة", "نقطتين", "نقاط", "نقطة" },
    };
    private static readonly Dictionary<string, string[]> forms = Build();

    private static Dictionary<string, string[]> Build()
    {
        var d = new Dictionary<string, string[]>();
        foreach (var n in Nouns) foreach (var f in n) d[f] = n;
        return d;
    }

    // English unit after a number -> Arabic (the code writes most of them behind numbers without the language table)
    private static string Unit(string u)
    {
        switch (u)
        {
            case "m2": return "م2"; case "m3": return "م3"; case "m": return "م"; case "km": return "كم"; case "kg": return "كجم"; case "L": return "لتر"; case "t": return "طن"; case "ha": return "هكتار"; case "mm": return "مم";
            case "kW": return Loc.Egyptian ? "كيلووات" : "كيلوواط"; case "kWh": return Loc.Egyptian ? "كيلووات ساعة" : "كيلوواط ساعة"; case "h": return "س"; case "s": return "ث"; case "min": return "د"; case "km/h": return "كم/س"; case "m/s": return "م/ث";
            default: return null;
        }
    }
    private static bool Latin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

    private static bool Letter(char c) => c >= '\u0621' && c <= '\u0652';
    private static bool Digit(char c) => c >= '0' && c <= '9';

    /// <summary>Arabic comma, semicolon and question mark in a line that has Arabic; "x4" becomes "×4".</summary>
    private static string Marks(string s)
    {
        if (!ArabicShaper.HasArabic(s) && s.IndexOf('x') < 0) return s;
        bool arabic = ArabicShaper.HasArabic(s); char[] c = null;
        for (int i = 0; i < s.Length; i++)
        {
            char to = s[i];
            if (to == 'x' && i + 1 < s.Length && Digit(s[i + 1]) && (i == 0 || s[i - 1] == ' ' || s[i - 1] == '(')) to = '×';
            else if (!arabic) continue;
            else if (to == ',' && (i + 1 == s.Length || s[i + 1] == ' ')) to = '،';
            else if (to == ';' && (i + 1 == s.Length || s[i + 1] == ' ')) to = '؛';
            else if (to == '?' && i > 0 && Letter(s[i - 1])) to = '؟';
            if (to != s[i]) { if (c == null) c = s.ToCharArray(); c[i] = to; }
        }
        return c == null ? s : new string(c);
    }

    public static string Fix(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = Marks(s);
        StringBuilder sb = null; int done = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (!Digit(s[i])) continue;
            int a = i; while (i < s.Length && (Digit(s[i]) || (s[i] == ',' && i + 1 < s.Length && Digit(s[i + 1])))) i++;
            if (i + 1 < s.Length && s[i] == ' ' && Latin(s[i + 1]))
            {
                int e = i + 1; while (e < s.Length && (Latin(s[e]) || Digit(s[e]) || s[e] == '/')) e++;
                string unit = Unit(s.Substring(i + 1, e - i - 1));
                if (unit != null) { if (sb == null) sb = new StringBuilder(s.Length + 8); sb.Append(s, done, i + 1 - done).Append(unit); done = e; }
                i = e - 1; continue;
            }
            if (i + 1 >= s.Length || s[i] != ' ' || !Letter(s[i + 1])) continue;                       // "5kg", "5%", the end
            char before = a > 0 ? s[a - 1] : ' ';
            if (before == '.' || before == ':' || before == '-' || before == '/' || before == '#' || before == '>') continue;   // 2.5, 18:00, a range, a styled number
            int w = i + 1; while (w < s.Length && Letter(s[w])) w++;
            if (!forms.TryGetValue(s.Substring(i + 1, w - i - 1), out var f)) continue;
            int n = 0; for (int k = a; k < i; k++) if (Digit(s[k])) n = n >= 100000 ? n : n * 10 + (s[k] - '0');
            bool alone = before != '+' && before != '×';                                                // "+2 أيام" keeps its number
            int rest = n % 100;
            string number = s.Substring(a, i - a), text;
            if (n == 1 && alone) text = f[0] + (f[0][f[0].Length - 1] == 'ة' ? " واحدة" : " واحد");
            else if (n == 2 && alone) text = f[1];
            else text = number + " " + (rest >= 3 && rest <= 10 ? f[2] : f[3]);
            if (sb == null) sb = new StringBuilder(s.Length + 8);
            sb.Append(s, done, a - done).Append(text);
            done = w; i = w - 1;
        }
        return sb == null ? s : sb.Append(s, done, s.Length - done).ToString();
    }
}
