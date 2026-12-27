// "Coming Next" on the News page (Assets/Resources/ComingNext.txt), edited by hand. Format, soonest first:
//   ## Being made now
//   Title: one line in plain player words
// Lines starting with "#" (one hash), blank lines and lines without a colon are ignored.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public sealed class ComingGroup
    {
        public string Title;
        public readonly List<(string Name, string Text)> Items = new List<(string, string)>();
    }

    public static class ComingNext
    {
        public static List<ComingGroup> Parse(string text)
        {
            var list = new List<ComingGroup>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("## ", StringComparison.Ordinal)) { list.Add(new ComingGroup { Title = line.Substring(3).Trim() }); continue; }
                int colon = line.IndexOf(':');
                if (list.Count == 0 || colon <= 0 || line[0] == '#') continue;
                list[list.Count - 1].Items.Add((line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim()));
            }
            list.RemoveAll(g => g.Items.Count == 0);
            return list;
        }
    }
}
