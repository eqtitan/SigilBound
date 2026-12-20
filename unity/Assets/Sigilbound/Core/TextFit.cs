// The one text-fit rule (docs/sigilbound/art/UI_LAYOUT.md rule 4, PLAN step 138, review R15): a line of text that
// does not fit its box first SHRINKS, down to a floor (3/4 of its size, never under the 11-point minimum), and only
// then is CUT with an ellipsis ("Morwenna Abyss-C…"). It never runs past its box into the next thing (the owner's
// S26+ screenshots of build 299: "Kharvok the Ashen Titan" under "2 left", "Morwenna Abyss-(" into "In team #2").
// Plain math over a measure function, so Tests~ checks it with Accessibility.ApproxWidth and Client/Ui.cs runs it
// with the real font (GUIStyle.CalcSize).
using System;
using System.Text;

namespace Sigilbound.Core
{
    public static class TextFit
    {
        public const string Ellipsis = "…";
        public const int MinText = 11;          // design rule 11 (Ui.MinText)
        public const double ShrinkTo = 0.75;    // a line may shrink to this share of its size before it is cut

        // The smallest size a line written at `size` (already scaled for the player's text setting) may shrink to.
        // A bigger text setting never shrinks below the Default size's floor (Accessibility.FitFloor) either.
        public static int Floor(int size) => Math.Max(MinText, Math.Min(size, (int)Math.Ceiling(size * ShrinkTo)));

        // Fits one line: the largest px from top down to floor at which measure(text, px) <= width; when even the
        // floor is too wide, the longest ellipsized prefix that fits at the floor. Returns the px and the text to draw.
        // Rich-text colour tags (<color=#..>..</color>, <b>, <i>) are kept and closed; they take no width.
        public static (int px, string shown) Fit(string text, double width, int top, int floor, Func<string, int, double> measure)
        {
            if (string.IsNullOrEmpty(text)) return (top, text);
            floor = Math.Min(floor, top);
            for (int px = top; px >= floor; px--)
                if (measure(text, px) <= width + 0.5) return (px, text);
            return (floor, Cut(text, width, floor, measure));
        }

        // The longest prefix of text (by visible characters) that fits with an ellipsis, at px. Trailing spaces and
        // separators (" · ", "-") are trimmed before the ellipsis. Never empty: at least one character and the dots.
        public static string Cut(string text, double width, int px, Func<string, int, double> measure)
        {
            int visible = Visible(text);
            if (visible <= 1) return text;
            int lo = 1, hi = visible - 1, best = 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (measure(Prefix(text, mid), px) <= width + 0.5) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return Prefix(text, best);
        }

        // A button's label once its size is settled (Ui.ButtonCut; L289): what may stay whole, and how the rest is cut.
        // room: the width inside the painted frame's ornaments, where a wrapping label wraps. The plate itself is wider: a one-line
        // label may run over the ornaments up to PlateEdge from the plate's sides (a stage chip is 45 wide with 7 units of room
        // inside its ornaments: measured against those, "10-1" became "1…"). A label written on two lines keeps its lines:
        // it stays whole while it fits the plate's height, else each line is drawn unwrapped on the plate like a one-line label and
        // cut by itself only past the plate, so a price is never lost (a gear slot "Weapon +0" wrapped inside the ornaments: "We…").
        public const double PlateEdge = 4;
        public static string ButtonLabel(string text, double plateW, double plateH, double room, bool oneLine, double wrappedH, int px, Func<string, int, double> measure, ref bool cutToOneLine)
        {
            bool lines = text.IndexOf('\n') >= 0;
            double plate = Math.Max(room, plateW - 2 * PlateEdge);
            if (!lines && measure(text, px) <= (oneLine ? plate : room) + 1) return text;
            if (!oneLine && wrappedH <= (lines ? plateH + 4 : plateH - 4)) return text;
            if (lines)
            {
                var parts = text.Split('\n');
                cutToOneLine = true;   // no wrap: each written line stays one line
                for (int i = 0; i < parts.Length; i++) if (measure(parts[i], px) > plate + 0.5) parts[i] = Cut(parts[i], plate, px, measure);
                return string.Join("\n", parts);
            }
            cutToOneLine = true;
            return measure(text, px) <= plate ? text : Cut(text, plate, px, measure);
        }

        // The lines a word-wrapped text takes at width (greedy, at spaces; a word wider than width takes its own line). Layout
        // math for boxes that wrap instead of cutting (L368): a box sized for WrapLines lines never needs the ellipsis.
        public static int WrapLines(string text, double width, int px, Func<string, int, double> measure) => WrapSplit(text, width, px, measure).Count;

        // The lines themselves, broken only at spaces (never inside a word: the calendar's "Brightshiel / d", run 49471120335;
        // L368). A box draws them one line each, so a word too wide for the box shrinks or cuts on its own line instead.
        public static System.Collections.Generic.List<string> WrapSplit(string text, double width, int px, Func<string, int, double> measure)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            string cur = "";
            foreach (var w in text.Split(' '))
            {
                string next = cur.Length == 0 ? w : cur + " " + w;
                if (cur.Length > 0 && measure(next, px) > width + 0.5) { lines.Add(cur); cur = w; }
                else cur = next;
            }
            lines.Add(cur);
            return lines;
        }

        // True when the cut took a digit: a price, a stage number or a count the player needs (the SBLABEL gate, L289).
        public static bool LosesNumber(string text, string shown)
        {
            int Digits(string s) { int n = 0; if (s != null) foreach (char c in s) if (c >= '0' && c <= '9') n++; return n; }
            return shown != text && Digits(shown) < Digits(text);
        }

        // How many characters show (tags excluded).
        public static int Visible(string text)
        {
            int n = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int end = TagEnd(text, i);
                if (end > i) { i = end; continue; }
                n++;
            }
            return n;
        }
        // If a rich-text tag starts at i, the index of its '>'; else -1.
        static int TagEnd(string t, int i)
        {
            if (t[i] != '<') return -1;
            int j = t.IndexOf('>', i + 1);
            if (j < 0) return -1;
            string body = t.Substring(i + 1, j - i - 1);
            if (body.StartsWith("/")) body = body.Substring(1);
            return body.StartsWith("color") || body == "b" || body == "i" || body.StartsWith("size") ? j : -1;
        }

        // The first n visible characters (tags kept), trimmed, plus the ellipsis, with any open tag closed after it.
        public static string Prefix(string text, int n)
        {
            var sb = new StringBuilder(text.Length + 8);
            var open = new System.Collections.Generic.List<string>();
            int seen = 0;
            for (int i = 0; i < text.Length && seen < n; i++)
            {
                int end = TagEnd(text, i);
                if (end > i)
                {
                    string tag = text.Substring(i, end - i + 1);
                    if (tag.StartsWith("</")) { if (open.Count > 0) open.RemoveAt(open.Count - 1); }
                    else open.Add(tag.StartsWith("<color") ? "</color>" : tag.StartsWith("<size") ? "</size>" : "</" + tag.Substring(1));
                    sb.Append(tag); i = end; continue;
                }
                sb.Append(text[i]); seen++;
            }
            // Trim what reads badly before the dots: spaces, the " · " separator, a dash, an opening bracket.
            int k = sb.Length;
            while (k > 0 && " ·-(|,".IndexOf(sb[k - 1]) >= 0) k--;
            if (k == 0) k = Math.Min(1, sb.Length);
            sb.Length = k;
            sb.Append(Ellipsis);
            for (int i = open.Count - 1; i >= 0; i--) sb.Append(open[i]);
            return sb.ToString();
        }
    }
}
