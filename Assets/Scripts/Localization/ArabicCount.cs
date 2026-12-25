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

    private static bool Letter(char c) => c >= '\u0621' && c <= '\u0652';
    private static bool Digit(char c) => c >= '0' && c <= '9';

    public static string Fix(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        StringBuilder sb = null; int done = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (!Digit(s[i])) continue;
            int a = i; while (i < s.Length && (Digit(s[i]) || (s[i] == ',' && i + 1 < s.Length && Digit(s[i + 1])))) i++;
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
