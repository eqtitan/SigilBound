// The in-game Licences page (PLAN step 147): Resources/Licences.txt split into headings and paragraphs.
// "== Title ==" lines are headings; blank lines end a paragraph. Under a licence heading (one that names a licence:
// "...License...") the hard-wrapped lines of the licence text are joined so they wrap to the screen; elsewhere (the
// credit lists) each line stays its own line. Unity-free so Tests~ checks it against the shipped file.
using System.Collections.Generic;
using System.Text;

namespace Sigilbound.Core
{
    public static class LicenceText
    {
        public struct Para { public string Text; public bool Heading; }

        public static List<Para> Parse(string text)
        {
            var list = new List<Para>();
            if (string.IsNullOrEmpty(text)) return list;
            bool join = false;
            var sb = new StringBuilder();
            void Flush()
            {
                if (sb.Length > 0) list.Add(new Para { Text = sb.ToString() });
                sb.Clear();
            }
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) { Flush(); continue; }
                if (line.StartsWith("==") && line.EndsWith("==") && line.Length > 4)
                {
                    Flush();
                    var title = line.Trim('=', ' ');
                    list.Add(new Para { Text = title, Heading = true });
                    join = title.Contains("License") || title.Contains("Licence");
                    continue;
                }
                if (sb.Length > 0) sb.Append(join ? ' ' : '\n');
                sb.Append(line);
            }
            Flush();
            return list;
        }
    }
}
