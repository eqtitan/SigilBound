// A label split into word runs and number runs (UI_STYLE_GUIDE 2): button labels and titles keep their words in the Cinzel
// display face and draw only the numbers in the sans face, because Cinzel's numerals are small capitals and its "1" reads
// as an "I" (FTUE review). "Continue · Stage 1-1" -> "Continue · Stage " + "1-1"; "Train +1 · 31" -> "Train " + "+1" +
// " · " + "31"; "Summon ×10" -> "Summon " + "×10". Core, no UnityEngine, so Tests~ checks the split.
using System.Collections.Generic;
using System.Text;

namespace Sigilbound.Core
{
    public static class TextRuns
    {
        static bool Digit(char c) => c >= '0' && c <= '9';
        // Characters that lead into a number ("+1", "×10", "#2") or join its digits ("1-1", "3/10", "15,295", "2.5", "1–30").
        const string Lead = "+×#-";
        const string Join = "-–/.,:%";
        public static bool HasDigit(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var c in s) if (Digit(c)) return true;
            return false;
        }
        // True when s[i] falls inside a number run (it will be drawn in the sans face).
        public static bool InNumber(string s, int i)
        {
            if (string.IsNullOrEmpty(s) || i < 0 || i >= s.Length) return false;
            int at = 0;
            foreach (var (t, num) in Split(s)) { if (i < at + t.Length) return num; at += t.Length; }
            return false;
        }
        public static List<(string text, bool number)> Split(string s)
        {
            var runs = new List<(string, bool)>();
            if (string.IsNullOrEmpty(s)) return runs;
            var cur = new StringBuilder(); bool inNum = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; char next = i + 1 < s.Length ? s[i + 1] : '\0';
                bool startsNum = Digit(c) || (Lead.IndexOf(c) >= 0 && Digit(next) && (i == 0 || !char.IsLetterOrDigit(s[i - 1])));
                bool continuesNum = inNum && (Digit(c) || (Join.IndexOf(c) >= 0 && Digit(next)) || ((c == 'k' || c == 'K' || c == 'M' || c == '%') && i > 0 && Digit(s[i - 1]) && !char.IsLetter(next)));
                bool num = continuesNum || (!inNum && startsNum);
                if (num != inNum && cur.Length > 0) { runs.Add((cur.ToString(), inNum)); cur.Clear(); }
                inNum = num; cur.Append(c);
            }
            if (cur.Length > 0) runs.Add((cur.ToString(), inNum));
            return runs;
        }
    }
}
