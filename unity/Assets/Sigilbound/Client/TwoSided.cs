// Two-sided heroes (technical artist, 2026-12-05; owner's production-ready rule): about 33 image-to-3D heroes are
// single-layer, front-only shells in places (capes, hems, half-shell legs) and show 1-8% see-through from some hero page
// angles. A hero listed in Resources/TwoSided.txt (one hero id per line, '#' comments; the hero-solids lane owns the
// list) draws both faces: its material's Cull goes Off (the hero shader's Cull [_Cull], so no extra pass and no extra
// triangles), and the shader flips the normal of back faces (SV_IsFrontFace) so the inside of a cloak is lit as such.
// Shadows and depth are two-sided too (same Cull state for every pass).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sigilbound.Client
{
    public static class TwoSided
    {
        static HashSet<string> _ids;
        static readonly int CullId = Shader.PropertyToID("_Cull");

        public static HashSet<string> Parse(string text)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return ids;
            foreach (var raw in text.Split('\n'))
            {
                int hash = raw.IndexOf('#');
                var line = (hash >= 0 ? raw.Substring(0, hash) : raw).Trim();
                if (line.Length > 0) ids.Add(line);
            }
            return ids;
        }

        public static bool Listed(string id)
        {
            if (_ids == null) { var t = Resources.Load<TextAsset>("TwoSided"); _ids = Parse(t != null ? t.text : null); }
            return _ids.Contains(id);
        }

        // Called for every high-detail hero material (Hollow copies too: they share the mesh and its open shells).
        public static void Apply(Material mat, string id)
        {
            if (mat == null || !mat.HasProperty(CullId) || !Listed(id)) return;
            mat.SetFloat(CullId, (float)CullMode.Off);
            Debug.Log($"SBTWOSIDED {id}: both faces drawn");
        }
    }
}
