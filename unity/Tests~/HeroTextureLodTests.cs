// GPU-compressed hero textures and LOD1 meshes (PLAN step 124, PMO P2-1 / P2-2; performance review #1.4, #3).
// prepare-models.mjs ships every high-detail hero's maps as KTX2 (Basis Universal, transcoded on the device) and,
// where the mesh simplifies, a LOD1 ("SBL1", Core/HdLod.cs) over the shipped mesh. These checks read what it wrote:
// the KTX2 files are valid, mip-mapped and the only maps that ship; every LOD1 parses, matches its full mesh (vertex
// and index counts, first triangle and positions), keeps the full mesh's skin (same file, so same bones and clips;
// kept vertices' weights still sum to 1 over joints the skin has) and cuts the triangles to about 40-50%.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class HeroTextureLodTests
{
    static bool OnCi => Environment.GetEnvironmentVariable("CI") == "true";

    public static void Run(Action<bool, string> check)
    {
        Synthetic(check);

        string root = FindUp();
        string hdOut = root == null ? null : Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd");
        if (hdOut == null || !File.Exists(Path.Combine(hdOut, "index_ktx.txt")))
        {
            check(!OnCi, "hero textures/LOD1: StreamingAssets/Models/heroes_hd not prepared" + (OnCi ? " (run prepare-models.mjs before the tests on CI)" : " here (skipped)"));
            return;
        }
        var ids = Lines(Path.Combine(hdOut, "index.txt"));
        var ktx = Lines(Path.Combine(hdOut, "index_ktx.txt")).Select(l => l.Split(' ')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);

        // ---- KTX2 maps ----
        var missing = ids.Where(id => !ktx.TryGetValue(id, out var m) || !m.Contains("a")).ToList();
        check(missing.Count == 0, $"hero textures: all {ids.Count} high-detail heroes ship KTX2 maps" + (missing.Count > 0 ? " — not: " + string.Join(", ", missing.Take(5)) : ""));
        // Heroes whose albedo ships as UASTC + zstd (prepare-models.mjs ALBEDO_HQ: dark cloth ETC1S turned into coloured blocks, L324).
        var hqM = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(root, "Tools~", "models", "prepare-models.mjs")), @"ALBEDO_HQ = new Set\(\[([^\]]*)\]\)");
        var albedoHq = new HashSet<string>(hqM.Success ? hqM.Groups[1].Value.Split(',').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 0) : new string[0]);
        int files = 0, bad = 0; var badNames = new List<string>(); long ktxBytes = 0;
        foreach (var kv in ktx)
            foreach (var c in kv.Value)
            {
                string map = MapName(c);
                string f = map == null ? null : Path.Combine(hdOut, $"SB_Hero_{kv.Key}_HD_{map}.ktx2");
                files++;
                if (f == null || !File.Exists(f)) { bad++; badNames.Add($"{kv.Key} {c}"); continue; }
                var b = File.ReadAllBytes(f); ktxBytes += b.Length;
                string why = CheckKtx2(b, map, map == "albedo" && albedoHq.Contains(kv.Key));
                if (why != null) { bad++; badNames.Add($"{kv.Key} {map}: {why}"); }
            }
        check(files > 0 && bad == 0, $"hero textures: {files} KTX2 maps are Basis Universal KTX2 files with a full mip chain (albedo/normal/AO ETC1S, mask and {albedoHq.Count} ALBEDO_HQ albedo UASTC+zstd), {ktxBytes / 1048576.0:0.0} MB" + (bad > 0 ? " — not: " + string.Join("; ", badNames.Take(4)) : ""));
        var plainMaps = Directory.GetFiles(hdOut).Select(Path.GetFileName).Where(n => n.EndsWith(".jpg") || n.EndsWith(".png")).ToList();
        check(plainMaps.Count == 0, "hero textures: no JPEG/PNG maps ship next to the KTX2 ones (one form per map)" + (plainMaps.Count > 0 ? " — " + string.Join(", ", plainMaps.Take(4)) : ""));
        // Memory on the device, from the formats KTX for Unity transcodes to: ETC1S -> ETC2 RGB / BC1 (0.5 byte per
        // pixel), UASTC -> ASTC 4x4 / BC7 / ETC2 RGBA (1 byte), each with mips (x4/3). Before: RGBA32 (4 bytes) with mips.
        double after = 0, before = 0; int heroes = 0;
        foreach (var kv in ktx)
        {
            heroes++;
            foreach (var c in kv.Value)
            {
                if (MapName(c) == null) continue;
                var f = Path.Combine(hdOut, $"SB_Hero_{kv.Key}_HD_{MapName(c)}.ktx2");
                if (!File.Exists(f)) continue;
                var b = File.ReadAllBytes(f); long px = (long)BitConverter.ToUInt32(b, 20) * BitConverter.ToUInt32(b, 24);
                after += px * (c == 'm' || (c == 'a' && albedoHq.Contains(kv.Key)) ? 1.0 : 0.5) * 4 / 3; before += px * 4.0 * 4 / 3;
            }
        }
        check(heroes > 0 && after * 5 < before, $"hero textures: GPU memory per hero about {after / heroes / 1048576:0.00} MB (was {before / heroes / 1048576:0.00} MB as RGBA32)");

        // ---- AAA+ maps (PLAN step 154, bake-maps.mjs) ----
        // Every baked AO source ships as its own small KTX2 map (an AO inside the UASTC mask cost 8x the bytes), and every
        // hero with a normal-map source ships it.
        var srcDir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(hdOut)))), "Tools~", "models", "heroes_hd");
        if (Directory.Exists(srcDir))
        {
            var srcNames = Directory.GetFiles(srcDir).Select(Path.GetFileName).ToList();
            List<string> HasSrc(string map) => srcNames.Select(n => System.Text.RegularExpressions.Regex.Match(n, $"^SB_Hero_([a-z]+)_HD_{map}\\.(jpg|png)$")).Where(m => m.Success).Select(m => m.Groups[1].Value).Where(ids.Contains).ToList();
            var aoSrc = HasSrc("ao"); var nSrc = HasSrc("normal");
            var aoLost = aoSrc.Where(id => !ktx.TryGetValue(id, out var m) || !m.Contains("o")).ToList();
            var nLost = nSrc.Where(id => !ktx.TryGetValue(id, out var m) || !m.Contains("n")).ToList();
            long aoBytes = aoSrc.Select(id => Path.Combine(hdOut, $"SB_Hero_{id}_HD_ao.ktx2")).Where(File.Exists).Sum(f => new FileInfo(f).Length);
            check(aoLost.Count == 0 && nLost.Count == 0, $"hero AAA+ maps: {nSrc.Count} heroes ship a normal map and {aoSrc.Count} a baked AO map ({aoBytes / 1024.0 / Math.Max(1, aoSrc.Count):0} KB each)"
                + (aoLost.Count + nLost.Count > 0 ? " — not shipped: " + string.Join(", ", aoLost.Concat(nLost).Take(5)) : ""));
            var bigAo = aoSrc.Where(id => { var f = Path.Combine(hdOut, $"SB_Hero_{id}_HD_ao.ktx2"); return File.Exists(f) && BitConverter.ToUInt32(File.ReadAllBytes(f), 20) > 256; }).ToList();
            check(bigAo.Count == 0, "hero AAA+ maps: AO maps ship at 256 px (soft; ~18 KB each, APK budget)" + (bigAo.Count > 0 ? " — " + string.Join(", ", bigAo.Take(4)) : ""));
        }

        // ---- LOD1 and LOD2 (step 154: 15-25% for crowded battles, Core.HdLodRule) ----
        var lod1 = Lines(Path.Combine(hdOut, "index_lod1.txt"));
        foreach (var (lv, lo, hi) in new[] { (1, 0.3f, 0.6f), (2, 0.15f, 0.25f) })
        {
        var lodIds = Lines(Path.Combine(hdOut, $"index_lod{lv}.txt"));
        int ok = 0; var wrong = new List<string>(); double ratioSum = 0, vertSum = 0; long lodBytes = 0;
        foreach (var id in lodIds)
        {
            string lf = Path.Combine(hdOut, $"SB_Hero_{id}_HD_LOD{lv}.sbl"), gf = Path.Combine(hdOut, $"SB_Hero_{id}_HD.glbz");
            try
            {
                if (!File.Exists(lf) || !File.Exists(gf)) { wrong.Add(id + " missing file"); continue; }
                var lb = File.ReadAllBytes(lf); lodBytes += lb.Length;
                var lod = HdLod.Parse(Gunzip(lb));
                var glb = new Glb(ModelPack.Unpack(Gunzip(File.ReadAllBytes(gf))));
                var pos = glb.Floats("POSITION", 3); var w = glb.Floats("WEIGHTS_0", 4); var j = glb.Joints(); var idx = glb.Indices();
                int nv = pos.Length / 3;
                string why = null;
                if (lod.FullVertices != nv || lod.FullIndices != idx.Length) why = $"counts {lod.FullVertices}/{lod.FullIndices} vs mesh {nv}/{idx.Length}";
                else if (lod.FirstTriangle[0] != idx[0] || lod.FirstTriangle[1] != idx[1] || lod.FirstTriangle[2] != idx[2]) why = "first triangle differs";
                else if (Enumerable.Range(0, 9).Any(k => Math.Abs(lod.FirstPositions[k] - pos[lod.FirstTriangle[k / 3] * 3 + k % 3]) > 1e-6)) why = "first positions differ";
                else if (lod.TriangleRatio < lo || lod.TriangleRatio > hi) why = $"keeps {lod.TriangleRatio:P0} of the triangles";
                else if (lod.Indices.Distinct().Count() != lod.Keep.Length) why = "unused kept vertices";
                else
                {
                    // The LOD's vertices are the full mesh's own: gather them as HeroModels.BuildLodMesh does and check the skin.
                    var kw = lod.Gather(w, 4); var kj = lod.Gather(j, 4); int joints = glb.SkinJoints();
                    for (int i = 0; i < lod.Keep.Length && why == null; i++)
                    {
                        float s = kw[i * 4] + kw[i * 4 + 1] + kw[i * 4 + 2] + kw[i * 4 + 3];
                        if (Math.Abs(s - 1) > 1e-5) why = $"vertex {lod.Keep[i]} weights sum {s}";
                        for (int k = 0; k < 4 && why == null; k++) if (kw[i * 4 + k] > 0 && kj[i * 4 + k] >= joints) why = $"vertex {lod.Keep[i]} uses joint {kj[i * 4 + k]} of {joints}";
                    }
                    // Degenerate triangles would mean the simplifier collapsed edges without removing the face.
                    for (int t = 0; t < lod.Indices.Length && why == null; t += 3)
                        if (lod.Indices[t] == lod.Indices[t + 1] || lod.Indices[t + 1] == lod.Indices[t + 2] || lod.Indices[t] == lod.Indices[t + 2]) why = "degenerate triangle";
                    // Flipping for a Unity mesh (glTFast reverses the winding) gives a valid triangle list too.
                    if (why == null && lod.UnityTriangles(idx[0], idx[2], idx[1]) is int[] fl && (fl[1] != lod.Indices[2] || fl[2] != lod.Indices[1])) why = "winding flip";
                }
                if (why == null) { ok++; ratioSum += lod.TriangleRatio; vertSum += (double)lod.Keep.Length / lod.FullVertices; } else wrong.Add(id + ": " + why);
            }
            catch (Exception e) { wrong.Add(id + " " + e.GetType().Name + " " + e.Message); }
        }
        // Since PLAN step 133 the image-to-3D soups are welded first (weld-hd.mjs), so only the Titan keeps the full mesh.
        if (lv == 1) check(lod1.Count >= ids.Count - 1, $"hero LOD1: {lod1.Count} of {ids.Count} high-detail heroes have one (only the Titan keeps the full mesh; image-to-3D heroes are welded first)" + (lod1.Count < ids.Count - 1 ? " — none: " + string.Join(", ", ids.Where(i => !lod1.Contains(i)).Take(6)) : ""));
        // LOD2 can't be built for kit heroes yet: their atlases are made of tiny UV islands (83% of vertices on a seam), so the
        // simplifier stops at 31-44% unless it is allowed across seams, which smears texels (L074, L116). They draw LOD1 (owner 2026-12-01; PLAN step 155 fixes the kit UVs later).
        if (lv == 2) check(lodIds.Count >= 30 && lodIds.All(ids.Contains) && !lodIds.Contains("titan"), $"hero LOD2: {lodIds.Count} of {ids.Count} heroes have one (image-to-3D; kit heroes fall back to LOD1 until the kit builder makes larger UV islands)");
        check(lodIds.Count > 0 && ok == lodIds.Count, $"hero LOD{lv}: all {ok} parse, match their full mesh, keep its skin (weights sum to 1, joints within the skin) and have no degenerate triangles; {100 * ratioSum / Math.Max(1, ok):0}% of the triangles and {100 * vertSum / Math.Max(1, ok):0}% of the vertices on average, {lodBytes / 1048576.0:0.0} MB"
            + (wrong.Count > 0 ? " — not: " + string.Join("; ", wrong.Take(4)) : ""));
        var orphan = Directory.GetFiles(hdOut, $"*_HD_LOD{lv}.sbl").Select(Path.GetFileName).Where(n => !lodIds.Contains(n.Substring(8, n.Length - 8 - $"_HD_LOD{lv}.sbl".Length))).ToList();
        check(orphan.Count == 0, $"hero LOD{lv}: every shipped LOD{lv} file is listed in index_lod{lv}.txt" + (orphan.Count > 0 ? " — " + string.Join(", ", orphan.Take(4)) : ""));
        }

        // The LOD rule (Core.HdLodRule): allies full on High, LOD1 on Medium, LOD2 on Low only when crowded; Hollow enemies
        // LOD1 on High, LOD2 on Medium when crowded and always on Low; the Titan always full; a missing level falls back finer.
        int C = HdLodRule.CrowdAt;
        check(HdLodRule.Level(2, false, false, 99) == 0 && HdLodRule.Level(2, true, false, 99) == 1 && HdLodRule.Level(1, false, false, 99) == 1
              && HdLodRule.Level(1, true, false, C - 1) == 1 && HdLodRule.Level(1, true, false, C) == 2 && HdLodRule.Level(0, false, false, C - 1) == 1
              && HdLodRule.Level(0, false, false, C) == 2 && HdLodRule.Level(0, true, false, 0) == 2 && HdLodRule.Level(0, true, true, 99) == 0
              && HdLodRule.Available(2, true, false) == 1 && HdLodRule.Available(2, false, false) == 0 && HdLodRule.Available(1, true, true) == 1,
            $"hero LOD rule: LOD2 on Low when {C}+ figures share the field (and for Low/Medium-crowded enemies), never on High, never the Titan; a hero without LOD2 draws its LOD1");
    }

    // Format checks on a hand-made file, independent of the prepared models.
    static void Synthetic(Action<bool, string> check)
    {
        // Full mesh of 6 vertices, 4 triangles; LOD keeps vertices 0, 2, 3, 5 with 2 triangles.
        var ms = new MemoryStream(); var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("SBL1")); bw.Write(1); bw.Write(6); bw.Write(12); bw.Write(4); bw.Write(6);
        bw.Write(0); bw.Write(1); bw.Write(2); for (int i = 0; i < 9; i++) bw.Write(i * 0.5f);
        foreach (var d in new[] { 0, 2, 1, 2 }) bw.Write(d);
        foreach (var x in new ushort[] { 0, 1, 2, 2, 1, 3 }) bw.Write(x);
        var bytes = ms.ToArray();
        var l = HdLod.Parse(bytes);
        check(l.Keep.SequenceEqual(new[] { 0, 2, 3, 5 }) && l.Triangles == 2 && Math.Abs(l.TriangleRatio - 0.5f) < 1e-6 && l.FirstPositions[8] == 4f,
            "hero LOD1: an SBL1 file parses (kept vertices from deltas, triangles, first-triangle check data)");
        check(l.Gather(new[] { 10, 11, 12, 13, 14, 15 }).SequenceEqual(new[] { 10, 12, 13, 15 }) && l.Gather(new[] { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 }, 2).SequenceEqual(new[] { 0, 0, 2, 2, 3, 3, 5, 5 }),
            "hero LOD1: Gather picks the kept vertices' attributes (any stride)");
        var same = l.UnityTriangles(1, 2, 0); var flip = l.UnityTriangles(2, 1, 0);
        check(same != null && same.SequenceEqual(l.Indices) && flip != null && flip.SequenceEqual(new[] { 0, 2, 1, 2, 3, 1 }) && l.UnityTriangles(3, 4, 5) == null,
            "hero LOD1: the triangles follow the Unity mesh's winding (glTFast flips it) and a different mesh is refused");
        var broken = (byte[])bytes.Clone(); BitConverter.GetBytes(0).CopyTo(broken, 72 + 4); // second delta 0: not ascending
        bool threw = false; try { HdLod.Parse(broken); } catch (FormatException) { threw = true; }
        var shortFile = bytes.Take(bytes.Length - 2).ToArray(); bool threw2 = false; try { HdLod.Parse(shortFile); } catch (FormatException) { threw2 = true; }
        check(threw && threw2, "hero LOD1: a damaged LOD file is an error, not a garbled mesh");

        // Bind poses (laptop review 2026-11-29): glTFast adds a skinned mesh's bind poses only at instantiation, so the LOD1
        // built at load had none and every LOD1 figure lay flat, unskinned. The swap must copy them from the full mesh and
        // refuse a LOD1 that still has none; the smoke check fails on that warning.
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "hero LOD1: client sources not found here (skipped)"); return; }
        var hm = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "HeroModels.cs"));
        var smoke = Path.Combine(root, "..", "tools", "unity-smoke-check.sh");
        check(hm.Contains("bk.Lod.bindposes = fullPoses") && hm.Contains("if (bk.Lod.bindposes.Length > 0) smr.sharedMesh = bk.Lod;")
              && (!File.Exists(smoke) || File.ReadAllText(smoke).Contains("no bind poses")),
              "hero LOD1: the swap copies the full mesh's instantiation-time bind poses and never draws a LOD1 without them (smoke check fails on it)");
        // Normal maps need a tangent frame, and the hero meshes have none (no TANGENT in the GLBs, and glTFast only makes
        // one for a glTF material with a normal texture): the shader must build it from the UV derivatives (step 154).
        var sh = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilCharacterPainted.shader"));
        check(sh.Contains("ddx(i.positionWS)") && sh.Contains("ddx(i.uv)") && sh.Contains("t = lerp(t, tOld, _SigilPre154)") && sh.Contains("_OcclusionMap"),
            "hero AAA+ maps: the hero shader builds the normal-map frame from UV derivatives (meshes carry no tangents) and reads the baked AO map");
        check(hm.Contains("if (!low && maps.Contains(\"o\"))") && hm.Contains("mat.SetTexture(\"_OcclusionMap\", aoTex)"),
            "hero AAA+ maps: the AO map is loaded above Low only (like normal maps) and set on the hero material");
        // Shading upgrade (2026-12-04, docs/sigilbound/art/HERO_SHADING.md): no keywords (one variant per pass), the old look
        // kept behind the tour-only _SigilPreShade switch, derivatives taken outside that branch, trilinear hero maps, the
        // hero page's studio light, and the tour that shoots the owner's before/after frames.
        var shots = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        var heroCam = Path.Combine(root, "Assets", "Sigilbound", "Client", "App.HeroCamera.cs");
        int branch = sh.IndexOf("if (_SigilPreShade < 0.5)"), deriv = sh.IndexOf("float texelsPerPixel = sqrt(");
        check(branch > 0 && deriv > 0 && deriv < branch && sh.Contains("float3 ShadeHero(") && !sh.Contains("shader_feature") && !sh.Contains("#pragma multi_compile_local"),
            "hero shading upgrade: one shader, no new keywords; the old look stays behind _SigilPreShade and the texel footprint is measured before the branch");
        check(hm.Contains("t.filterMode = FilterMode.Trilinear"), "hero shading upgrade: hero maps are trilinear (no mip bands)");
        check(File.Exists(heroCam) && File.ReadAllText(heroCam).Contains("\"_SigilStudio\"") && sh.Contains("float _SigilStudio;"),
            "hero shading upgrade: the hero page sets the studio light the shader reads");
        check(shots.Contains("yield return ShadeTour();") && shots.Contains("Shader.SetGlobalFloat(\"_SigilPreShade\", 0f); HeroPresentationOff = false;"),
            "hero shading upgrade: the screenshot tour shoots before/after frames and switches the old look off again");
        // L318: Ui.Offset is the column's only inside its OnGUI (Updater.Overlay begins full width last), so the hero
        // page's stage must become an NDC box in DrawHero, not in Update (run 47433824941: hero framed at the left edge).
        var screens = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Screens.cs"));
        check(screens.Contains("_heroStage = NdcBox(") && File.Exists(heroCam) && !File.ReadAllText(heroCam).Contains("NdcBox("),
            "hero page camera: the stage box is converted to NDC in DrawHero (Ui.Offset is wrong in Update)");
        // L319: the low hero page camera looks into the menu forest; the page clears scenery around the hero and stands
        // the hero in front of a studio card, on a taller stage (run 47457182556: a bush read as a lump behind Vex).
        var heroCamSrc = File.Exists(heroCam) ? File.ReadAllText(heroCam) : "";
        var arena = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Arena.cs"));
        check(arena.Contains("public void ClearStage(") && arena.Contains("_stageHidden") && heroCamSrc.Contains("Arena.ClearStage(p,")
              && heroCamSrc.Contains("Arena.ClearStage(null,") && heroCamSrc.Contains("\"HeroCard\""),
            "hero page: scenery near the hero is hidden while the page is open (and restored), and a studio card stands behind the hero");
        check(screens.Contains("float stage = Ui.Landscape ? HeroStageH : Mathf.Max(HeroStageH,") && screens.Contains("stageY + stage - (_heroClose ? closePush + 8 : 56))") && heroCamSrc.Contains("HeroStageH = 356f"),
            "hero page: the 3D stage is taller (at least 330 layout units) so the hero is bigger, and the fit keeps the feet above the hint");
        // L320: the halo and studio card cut the ground in a straight line (run 47471068218: read as a wall edge); both
        // textures fade out toward the ground.
        check(heroCamSrc.Contains("GroundFade(") && heroCamSrc.Contains("CardTexture(CardGroundV)") && heroCamSrc.Contains("RadialTexture(false, HaloGroundV)"),
            "hero page: the halo and studio card fade out where they meet the ground (no wall edge)");
        // L321: the owner could not see Vex (#107 sheet): a near-black robe in a same-hue field. Dark paint is lifted by a gain
        // (hue kept) with a stronger rim and kicker; the page card and halo are paler; a close-up button frames face and torso.
        check(sh.Contains("kDarkFloor") && sh.Contains("float lift = lerp(1.0, clamp(floorL / max(lumG, 1e-4), 1.0, gainMax), darkness * _DarkLift);") && sh.Contains("albedo *= lift;") && sh.Contains("kDarkFloorBattle") && sh.Contains("envTint * env * envNight * fres") && sh.Contains("* rimSoft * cavity * thin)")
              && sh.Contains("kRimGain * (1.0 + (kDarkRim + kBattleDarkRim * (1.0 - studio)) * darkEdge)") && sh.Contains("float darkEdge = darkness * edgeOnly;") && sh.Contains("nv = max(nv, saturate(dot(n0, v)) * kEdgeTrue);") && sh.Contains("clamp(lumNow * kKickBody, kKickFloor, kKickCap)") && sh.Contains("kCloseForm * _SigilClose") && heroCamSrc.Contains("_heroClose ? ClosePitch : HeroPitch"),
            "hero shading: near-black paint is lifted by a gain (hue kept) and dark pixels get a stronger rim (L321)");
        check(sh.Contains("lift *= 1.0 - kWhiteEase * smoothstep(kWhiteLo, kWhiteHi, lum0) * (1.0 - battle);"), "hero page: white cloth is eased under the studio key so its folds show; battle unchanged");
        // L323: textures are stored as one coarse colour per 4x4 block; a gain or a steep threshold on that colour drew squares on cloth
        // (run 48789716151). Hue, lift and the material guesses read a blurred albedo; the gold edge is gradual and above cloth yellow.
        check(sh.Contains("SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, max(kEvenLod, log2(max(texelsPerPixel, 1.0))))") && sh.Contains("float3 hsv = Hsv(sqrt(saturate(even * lift)));") && sh.Contains("smoothstep(0.108, 0.135, hsv.x)"),
            "hero shading: hue, lift and the gold guess come from a blurred albedo, so texture blocks do not show (L323)");
        check(sh.Contains("max(rimOld * kOldRim - rimNow, 0.0) * black") && sh.Contains("plateGain * black * plate * plate") && sh.Contains("0.45 * _SigilEnvNight") && sh.Contains("plateGain = lerp(kFormPlain, plateGain, saturate(_SigilGraded));")
              && File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "PostFx.cs")).Contains("Shader.SetGlobalFloat(\"_SigilGraded\", tier >= 1 ? 1f : 0f);"),
            "hero shading: black armour keeps its old edge light and gets a plate light sized for the tone curve, smaller on Low where there is none (L323)");
        // L324: some heroes' dark cloth is painted in uneven patches that black hid; lifted, it showed blotches up close (runs 48842637376,
        // 48860429318). A per-hero row (HeroModels.DarkLiftOf -> _DarkLift) keeps their dark paint as it was before the upgrade.
        check(sh.Contains("_DarkLift (") && sh.Contains("float _DarkLift;") && sh.Contains("float noHue = kNoHue * _DarkLift *") && sh.Contains("float black = _DarkLift *") && sh.Contains("darkness * _DarkLift * saturate(dot(n, frontDir)")
              && hm.Contains("[\"vorgrim\"] = 0.25f };") && hm.Contains("[\"morwenna\"] = 0f") && hm.Contains("MidLiftOf = new Dictionary<string, float> { [\"ilsabet\"] = 0f, [\"vorgrim\"] = 0f }") && hm.Contains("mat.SetFloat(\"_MidLift\", midLift);") && sh.Contains("float _MidLift;") && sh.Contains("* 0.25 * _MidLift;") && sh.Contains("_MidLift (\"") && hm.Contains("[\"ilsabet\"] = 0f") && hm.Contains("mat.SetFloat(\"_DarkLift\", darkLift);"),
            "hero shading: heroes listed in DarkLiftOf (Morwenna, Ilsabet) keep their dark paint as before the upgrade (no lift, steel look or plate light); MidLiftOf (Ilsabet, Vorgrim) also skips the battle midtone lift (L324, L394)");
        // L324: the baked AO of kit heroes is unreliable on small parts (Aurelia's pauldrons black in the open), so the highlights and
        // edge terms ignore it as before the upgrade; and dark cloth that ETC1S turns into coloured blocks ships as UASTC (Vex).
        var prep = File.ReadAllText(Path.Combine(root, "Tools~", "models", "prepare-models.mjs"));
        var kw = File.ReadAllText(Path.Combine(root, "Tools~", "models", "ktx-worker.mjs"));
        check(sh.Contains("float lit = saturate(ndl * 4.0) * atten * thin;") && sh.Contains("* rimLit * thin;") && sh.Contains("smoothstep(0.3, 0.85, 1.0 - nv) * thin;")
              && !sh.Contains("* rimLit * ao") && !sh.Contains("black * ao * plate"),
            "hero shading: highlights, rim, kicker and plate light do not use the baked AO (Aurelia's pauldrons, L324)");
        check(prep.Contains("const ALBEDO_HQ = new Set([\"vex\", \"kasimir\", \"ashmira\"]);") && prep.Contains("ALBEDO_HQ.has(id) ? \"albedoHQ\" : \"albedo\"") && kw.Contains("albedoHQ: { isUASTC: true"),
            "hero textures: heroes in ALBEDO_HQ ship their albedo as UASTC, not ETC1S blocks (Vex's coat, Kasimir's cape, L324)");
        // Thin parts: edge light and highlights fade where a part is under a pixel wide, by the normal's turn per pixel and on flat
        // faces seen edge-on (Aurelia's wire loops came out as broken dashes, reviewer run 48939339101; L325).
        check(sh.Contains("float thinPx = length(fwidth(n0));") && sh.Contains("texelsPerPixel, edgeAA, thinPx, light)")
              && sh.Contains("float edgeOn = smoothstep(kEdgeOnLo, kEdgeOnHi, 1.0 - abs(dot(n0, v))) * (1.0 - smoothstep(kFlatLo, kFlatHi, edgeAA));")
              && sh.Contains("max(smoothstep(kThinLo, kThinHi, thinPx), edgeOn)") && sh.Contains("plate * plate * thin)") && sh.Contains("* rimSoft * thin;")
              && sh.Contains("brightEase * thin;"),
            "hero shading: edge light and highlights fade on parts under a pixel wide (thin wires dash less; L325)");
        var shotsSrc = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        check(screens.Contains("ToggleHeroClose();") && screens.Contains("if (_heroClose && !HeroPresentationOff) stage = Mathf.Max(stage, area.height - (22 + 2 * tap) + closePush)") && heroCamSrc.Contains("|{_heroClose}\"") && heroCamSrc.Contains("top * CloseFrom") && heroCamSrc.Contains("if (t.name == \"Head\") { _heroHead = t; break; }") && heroCamSrc.Contains("Arena.TeamView = (_closeEye + d, _closeTarget + d, CloseFov);") && heroCamSrc.Contains("_headTopUp = HeadTopOf(v.Hero.Root, _heroHead.position, top * HeadReach);") && heroCamSrc.Contains("_halfWidth = WidthOf(v.Hero.Root, p, WidthPercentile);") && heroCamSrc.Contains("foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))")
              && heroCamSrc.Contains("smr.BakeMesh(baked, true);") && heroCamSrc.Contains("var m = smr.transform.localToWorldMatrix;") && !heroCamSrc.Contains("Matrix4x4.TRS(smr.")   // L322: the hero's scale counts
              && shotsSrc.Contains("shade-{id}-page-close") && shotsSrc.Contains("clip-{id}-face"),
            "hero page: a close-up button refits the camera to face and torso, and the shade tour shoots it (L321)");
        // Gold guess switch: heroes listed in Resources/GoldMapped.txt (their metal map marks the trim) get no albedo guess.
        var goldHm = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "HeroModels.cs"));
        string goldList = Path.Combine(root, "Assets", "Resources", "GoldMapped.txt");
        var goldIds = File.Exists(goldList) ? File.ReadAllLines(goldList).Select(l => (l.IndexOf('#') >= 0 ? l.Substring(0, l.IndexOf('#')) : l).Trim()).Where(l => l.Length > 0).ToList() : new List<string>();
        var matIds = new HashSet<string>(Lines(Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd", "index_mat.txt")));
        check(sh.Contains("smoothstep(0.5, 0.65, hsv.z) * _GoldGuess;") && goldHm.Contains("mat.SetFloat(\"_GoldGuess\", GoldMapped(id) ? 0f : 1f);") && File.Exists(goldList)
              && goldIds.All(matIds.Contains) && goldIds.Distinct().Count() == goldIds.Count,
            $"hero shading: the gold guess is off only for heroes listed in GoldMapped.txt, and each of those ships a metal map ({goldIds.Count} listed; without a map: {string.Join(", ", goldIds.Where(i => !matIds.Contains(i)))})");
        var postSrc = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "PostFx.cs"));
        check(postSrc.Contains("DepthOfFieldMode.Gaussian") && postSrc.Contains("PerfBudgets.DofAllowed(_tier, focus.HasValue, battle)") && heroCamSrc.Contains("PostFx.SetHeroFocus(_heroClose ?") && heroCamSrc.Contains("PostFx.SetHeroFocus(null)")
              && heroCamSrc.Contains("_heroClose ? CloseFov : HeroFov"),
            "hero page close-up: a longer lens and a cheap Gaussian depth of field behind the hero (High/Ultra), off everywhere else");
    }

    // KTX2 header (Khronos KTX 2.0 spec, section 3): identifier, vkFormat, typeSize, pixelWidth, pixelHeight, depth,
    // layers, faces, levelCount, supercompressionScheme. Basis Universal files have vkFormat 0.
    static string CheckKtx2(byte[] b, string map, bool uastc = false)
    {
        var id = new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A };
        if (b.Length < 80 || !b.Take(12).SequenceEqual(id)) return "not KTX2";
        uint vk = BitConverter.ToUInt32(b, 12), w = BitConverter.ToUInt32(b, 20), h = BitConverter.ToUInt32(b, 24), levels = BitConverter.ToUInt32(b, 40), sc = BitConverter.ToUInt32(b, 44);
        if (vk != 0) return $"vkFormat {vk}, not Basis";
        if (w < 64 || h < 64 || w % 4 != 0 || h % 4 != 0) return $"{w}x{h}"; // block formats need multiples of 4 (768 px normal maps are fine)
        uint want = 1; for (uint s = Math.Max(w, h); s > 1; s >>= 1) want++;
        if (levels != want) return $"{levels} mip levels of {want}";
        uint scheme = map == "mask" || uastc ? 2u : 1u; // 1 BasisLZ (ETC1S), 2 Zstandard (UASTC)
        if (sc != scheme) return $"supercompression {sc}, expected {scheme}";
        return null;
    }

    // index_ktx.txt letters (prepare-models.mjs LETTER): a albedo, n normal, m mask, o baked ambient occlusion (step 154).
    static string MapName(char c) => c == 'a' ? "albedo" : c == 'n' ? "normal" : c == 'm' ? "mask" : c == 'o' ? "ao" : null;

    static List<string> Lines(string f) => File.Exists(f) ? File.ReadAllLines(f).Select(x => x.Trim()).Where(x => x.Length > 0).ToList() : new List<string>();

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }

    static byte[] Gunzip(byte[] b)
    {
        using var src = new MemoryStream(b); using var gz = new GZipStream(src, CompressionMode.Decompress); using var dst = new MemoryStream();
        gz.CopyTo(dst); return dst.ToArray();
    }

    // Just enough of a GLB reader: the first primitive's attributes and indices, and the skin's joint count.
    sealed class Glb
    {
        readonly byte[] _b; readonly int _bin; readonly System.Text.Json.JsonElement _r, _prim;
        public Glb(byte[] b)
        {
            _b = b; int jsonLen = BitConverter.ToInt32(b, 12); _bin = 20 + jsonLen + 8;
            _r = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, jsonLen)).RootElement;
            _prim = _r.GetProperty("meshes")[0].GetProperty("primitives")[0];
        }
        (int off, int count, int stride, int type) Acc(int ai, int defStride)
        {
            var a = _r.GetProperty("accessors")[ai]; var v = _r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            int stride = v.TryGetProperty("byteStride", out var st) ? st.GetInt32() : defStride;
            int off = _bin + (v.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
            return (off, a.GetProperty("count").GetInt32(), stride, a.GetProperty("componentType").GetInt32());
        }
        public float[] Floats(string name, int comps)
        {
            var (off, count, stride, _) = Acc(_prim.GetProperty("attributes").GetProperty(name).GetInt32(), comps * 4);
            var o = new float[count * comps];
            for (int i = 0; i < count; i++) for (int k = 0; k < comps; k++) o[i * comps + k] = BitConverter.ToSingle(_b, off + i * stride + k * 4);
            return o;
        }
        public int[] Joints()
        {
            int ai = _prim.GetProperty("attributes").GetProperty("JOINTS_0").GetInt32();
            var t = _r.GetProperty("accessors")[ai].GetProperty("componentType").GetInt32(); int size = t == 5121 ? 1 : 2;
            var (off, count, stride, _) = Acc(ai, 4 * size);
            var o = new int[count * 4];
            for (int i = 0; i < count; i++) for (int k = 0; k < 4; k++) o[i * 4 + k] = size == 1 ? _b[off + i * stride + k] : BitConverter.ToUInt16(_b, off + i * stride + k * 2);
            return o;
        }
        public int[] Indices()
        {
            int ai = _prim.GetProperty("indices").GetInt32();
            var t = _r.GetProperty("accessors")[ai].GetProperty("componentType").GetInt32(); int size = t == 5125 ? 4 : t == 5123 ? 2 : 1;
            var (off, count, _, _) = Acc(ai, size);
            var o = new int[count];
            for (int i = 0; i < count; i++) o[i] = size == 4 ? (int)BitConverter.ToUInt32(_b, off + i * 4) : size == 2 ? BitConverter.ToUInt16(_b, off + i * 2) : _b[off + i];
            return o;
        }
        public int SkinJoints() => _r.GetProperty("skins")[0].GetProperty("joints").GetArrayLength();
    }
}
