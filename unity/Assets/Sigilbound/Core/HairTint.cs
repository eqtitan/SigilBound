// Fine hair fade (owner-approved mock-up docs/sigilbound/art/rollout/model-finish/hair-batch-e/kasimir_fine_fade_mockup.png):
// short-haired heroes draw a shared tile of fine hairs on their close-cropped hair layer, tinted per hero. This is the
// tint table's parser: Resources/HairTint.txt, one line per hero, "<heroId> <hex sRGB> [ao]" ("kasimir 3a2f28 0.6"); '#'
// starts a comment. ao (optional, 0..1) is the occlusion the layer is drawn with instead of its own AO texels: the layer
// lies on the scalp, whose baked AO is dark where the hair shell covers it, so it would draw darker than the hair above;
// give the AO measured under the hair shell. Without it the layer keeps the map's AO (ao = -1). A hero without a line draws no fine hairs (its layer keeps the painted albedo).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sigilbound.Core
{
    public static class HairTint
    {
        // Hero id -> sRGB colour (0..1 per channel). Bad lines are skipped and listed in errors.
        public static Dictionary<string, (float r, float g, float b, float ao)> Parse(string text, List<string> errors = null)
        {
            var map = new Dictionary<string, (float, float, float, float)>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return map;
            int n = 0;
            foreach (var raw in text.Split('\n'))
            {
                n++;
                int hash = raw.IndexOf('#');
                var line = (hash >= 0 ? raw.Substring(0, hash) : raw).Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float ao = -1f;
                if (parts.Length < 2 || parts.Length > 3 || parts[1].Length != 6
                    || !int.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb)
                    || (parts.Length == 3 && (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ao) || ao < 0f || ao > 1f)))
                { errors?.Add($"line {n}: \"{line}\" is not \"<heroId> <rrggbb> [ao 0..1]\""); continue; }
                if (map.ContainsKey(parts[0])) { errors?.Add($"line {n}: {parts[0]} is listed twice"); continue; }
                map[parts[0]] = (((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, ao);
            }
            return map;
        }
    }
}
