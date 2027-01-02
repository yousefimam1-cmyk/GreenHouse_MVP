using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>
    /// Language and Arabic shaping. Callers pick text with T(english, arabic) and pass it unshaped to Hud.
    /// Subscribe to Changed to send the goal and hint again after a language switch.
    /// </summary>
    public static class Strings
    {
        static int arabic = -1;
        public static event Action Changed;

        public static bool Arabic
        {
            get { if (arabic < 0) arabic = PlayerPrefs.GetInt("room.arabic", 0); return arabic == 1; }
            set
            {
                if (Arabic == value) return;
                arabic = value ? 1 : 0;
                PlayerPrefs.SetInt("room.arabic", arabic);
                Changed?.Invoke();
            }
        }

        public static string T(string en, string ar) => Arabic ? ar : en;

        // letter, isolated form, number of forms (1 none, 2 joins right only, 4 joins both sides)
        static readonly Dictionary<char, (int iso, int forms)> Letters = Table();

        static Dictionary<char, (int, int)> Table()
        {
            var d = new Dictionary<char, (int, int)>();
            const string counts = "12222424" + "24444422" + "22444444" + "44"; // U+0621..U+063A
            int form = 0xFE80;
            for (int i = 0; i < 26; i++) // U+0621..U+063A
            {
                int n = counts[i] - '0';
                d[(char)(0x0621 + i)] = (form, n);
                form += n;
            }
            form = 0xFED1;
            const string rest = "44444" + "44224"; // U+0641..U+064A
            for (int i = 0; i < rest.Length; i++)
            {
                int n = rest[i] - '0';
                d[(char)(0x0641 + i)] = (form, n);
                form += n;
            }
            d['\u0640'] = (0x0640, 0); // tatweel: joins, keeps its shape
            return d;
        }

        static bool Mark(char c) => (c >= '\u064B' && c <= '\u065F') || c == '\u0670';
        static bool IsArabic(char c) => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFEFC');

        public static bool HasArabic(string s)
        {
            if (s != null) foreach (var c in s) if (IsArabic(c)) return true;
            return false;
        }

        /// <summary>Joined presentation forms, still in logical (typing) order.</summary>
        public static string Join(string s)
        {
            var o = new StringBuilder(s.Length);
            bool open = false; // the previous letter connects to the next one
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (Mark(c)) { o.Append(c); continue; }
                if (!Letters.TryGetValue(c, out var l)) { o.Append(c); open = false; continue; }
                if (l.forms == 0) { o.Append(c); open = true; continue; }

                int j = i + 1;
                while (j < s.Length && Mark(s[j])) j++;
                char next = j < s.Length ? s[j] : '\0';
                bool before = open && l.forms > 1;

                if (c == '\u0644') // lam + alef is one shape
                {
                    int lig = next == '\u0622' ? 0xFEF5 : next == '\u0623' ? 0xFEF7
                            : next == '\u0625' ? 0xFEF9 : next == '\u0627' ? 0xFEFB : 0;
                    if (lig != 0)
                    {
                        o.Append((char)(lig + (before ? 1 : 0)));
                        o.Append(s, i + 1, j - i - 1);
                        i = j;
                        open = false;
                        continue;
                    }
                }

                bool after = l.forms == 4 && Letters.TryGetValue(next, out var n) && n.forms != 1;
                int shape = before && after ? 3 : after ? 2 : before ? 1 : 0;
                o.Append((char)(l.iso + shape));
                open = after;
            }
            return o.ToString();
        }

        static bool Ltr(char c) => char.IsLetterOrDigit(c) && (!IsArabic(c) || (c >= '\u0660' && c <= '\u0669'));

        static char Mirrored(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '<': return '>';
                case '>': return '<';
                default: return c;
            }
        }

        // One line, right to left, for a left-to-right text box. Latin words and numbers keep their order.
        static string Reorder(string s)
        {
            var o = new StringBuilder(s.Length);
            int i = s.Length - 1;
            while (i >= 0)
            {
                if (!Ltr(s[i]))
                {
                    int m = i;
                    while (m > 0 && Mark(s[m])) m--; // a mark stays after its letter
                    o.Append(Mirrored(s[m]));
                    o.Append(s, m + 1, i - m);
                    i = m - 1;
                    continue;
                }
                int start = i;
                for (int k = i - 1; k >= 0; k--)
                {
                    if (Ltr(s[k])) start = k;
                    else if (IsArabic(s[k])) break;
                }
                int from = start, to = i + 1;
                // a sign written against a number stays with it: +5, 40%
                if (i + 1 < s.Length && s[i + 1] == '%' && o.Length > 0) { o.Length--; to++; }
                if (from > 0 && (s[from - 1] == '+' || s[from - 1] == '-')) from--;
                o.Append(s, from, to - from);
                i = from - 1;
            }
            return o.ToString();
        }

        /// <summary>Ready to put in a legacy Text. Wraps at maxChars before reordering, so lines stay in order.</summary>
        public static string Show(string s, int maxChars = 60)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var lines = new List<string>();
            foreach (var para in s.Split('\n'))
            {
                var line = "";
                foreach (var word in para.Split(' '))
                {
                    if (line.Length > 0 && line.Length + 1 + word.Length > maxChars) { lines.Add(line); line = word; }
                    else line = line.Length == 0 ? word : line + " " + word;
                }
                lines.Add(line);
            }
            if (HasArabic(s))
                for (int i = 0; i < lines.Count; i++) lines[i] = Reorder(Join(lines[i]));
            return string.Join("\n", lines);
        }
    }
}
