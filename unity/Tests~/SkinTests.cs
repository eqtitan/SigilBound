// Hero skins (Core/Skins.cs): the skin list, the saved choice and its round trips, and the client wiring.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class SkinTests
{
    public static void Run(Action<bool, string> check)
    {
        // The list: every skin belongs to a real hero, keys are file-safe, no duplicates.
        var ids = GameData.Heroes.Select(h => h.Id).ToHashSet();
        check(Skins.All.Count > 0 && Skins.All.All(s => ids.Contains(s.Hero)), "skins: every skin belongs to a hero in the roster");
        check(Skins.All.All(s => System.Text.RegularExpressions.Regex.IsMatch(s.Key, "^[a-z0-9]+$") && !string.IsNullOrEmpty(s.Name)),
            "skins: skin keys are lowercase letters and digits (safe in file names) and every skin has a name");
        check(Skins.All.Select(s => s.Id).Distinct().Count() == Skins.All.Count, "skins: no skin is listed twice");
        var silver = Skins.Find("ulfgar", "silver");
        check(silver != null && silver.Id == "ulfgar@silver" && silver.FileKey == "ulfgar__silver" && Skins.HeroOfFile("ulfgar__silver") == "ulfgar"
              && Skins.HeroOfFile("ulfgar") == "ulfgar" && Skins.FileKey("ulfgar", null) == "ulfgar" && Skins.BaseName("ulfgar") == "Slate" && Skins.BaseName("ysolde") == "Default",
            "skins: Ulfgar's original silver look is the skin ulfgar@silver, files SB_Hero_ulfgar__silver_HD*; his base look is called Slate");

        // An old save (no "skins" key) shows the base look and writes no key.
        {
            var g = new Game(null, 4); g.StartWith("ysolde");
            string plain = SaveCodec.ToJson(g.S);
            var back = SaveCodec.FromJson(plain);
            check(!plain.Contains("\"skins\"") && back.skins != null && back.skins.Count == 0 && Skins.Chosen(back, "ulfgar") == null && SaveCodec.ToJson(back) == plain,
                "skins: a save without \"skins\" loads with every hero in the base look and saves back unchanged");
        }
        // Picking a skin round-trips; going back to the base look removes the key.
        {
            var g = new Game(null, 4); g.StartWith("ysolde");
            bool picked = Skins.Choose(g.S, "ulfgar", "silver");
            bool again = Skins.Choose(g.S, "ulfgar", "silver");
            string json = SaveCodec.ToJson(g.S); var back = SaveCodec.FromJson(json);
            bool round = picked && !again && json.Contains("\"skins\":{\"ulfgar\":\"silver\"}") && Skins.ChosenKey(back, "ulfgar") == "silver" && SaveCodec.ToJson(back) == json;
            bool reset = Skins.Choose(back, "ulfgar", null);
            string j2 = SaveCodec.ToJson(back);
            check(round && reset && !j2.Contains("\"skins\"") && Skins.Chosen(SaveCodec.FromJson(j2), "ulfgar") == null,
                "skins: a picked skin saves as \"skins\":{\"ulfgar\":\"silver\"}, loads back, and picking the base look again removes the key");
        }
        // Unknown skins: refused when picking; kept (but not shown) when a newer build saved one.
        {
            var g = new Game(null, 4); g.StartWith("ysolde");
            bool refused = !Skins.Choose(g.S, "ulfgar", "gold") && !Skins.Choose(g.S, "ysolde", "silver") && g.S.skins.Count == 0;
            Skins.Choose(g.S, "ulfgar", "silver");
            string json = SaveCodec.ToJson(g.S).Replace("\"skins\":{\"ulfgar\":\"silver\"}", "\"skins\":{\"ulfgar\":\"silver\",\"ysolde\":\"winter\",\"bad\":5}");
            var back = SaveCodec.FromJson(json);
            string again = SaveCodec.ToJson(back);
            check(refused && Skins.Chosen(back, "ysolde") == null && Skins.ChosenKey(back, "ulfgar") == "silver" && again.Contains("\"ysolde\":\"winter\"") && !again.Contains("\"bad\""),
                "skins: an unknown skin can't be picked; one saved by a newer build is kept in the save but shows the base look here; non-text entries are dropped");
        }
        // Save codes carry the choice too (they are the same JSON).
        {
            var g = new Game(null, 4); g.StartWith("ysolde"); Skins.Choose(g.S, "ulfgar", "silver");
            var back = SaveCodec.FromJson(SaveCodec.ToJson(SaveCodec.FromJson(SaveCodec.ToJson(g.S))));
            check(Skins.ChosenKey(back, "ulfgar") == "silver", "skins: the choice survives two save/load cycles");
        }

        // Rig data: a skin key takes its own entry first, then its hero's (must-fix-models, 2026-12-05).
        {
            var kinds = Enum.GetValues(typeof(ChainKind)).Cast<ChainKind>().ToList();
            bool Same(SpringRig x, SpringRig y) => x.Stiffness == y.Stiffness && x.Drag == y.Drag && x.Gravity == y.Gravity && x.MaxAngle == y.MaxAngle && x.JointRadius == y.JointRadius;
            bool springs = kinds.All(k => Same(SpringRigs.Of("ulfgar__silver", k), SpringRigs.Of("ulfgar", k)));
            bool profile = ReferenceEquals(RigProfiles.Of("ulfgar__silver"), RigProfiles.Of("ulfgar")) && RigProfiles.Of("nobody__silver") == null;
            var table = new System.Collections.Generic.Dictionary<string, int> { ["ulfgar"] = 1, ["ysolde__winter"] = 3, ["ysolde"] = 2 };
            bool own = Skins.Lookup(table, "ysolde__winter", out int a) && a == 3 && Skins.Lookup(table, "ulfgar__silver", out int b) && b == 1
                       && Skins.Lookup(table, "ysolde", out int c) && c == 2 && !Skins.Lookup(table, "corran__x", out _);
            check(springs && profile && own, "skins: rig profiles, spring rigs and clip overrides for a skin use its own entry when it has one, else its hero's");
        }

        // Client wiring (source checks): the loader reads a skin's files with the base's as fallback, every place that
        // builds a hero passes the chosen skin, and the hero page has the picker.
        string root = Root();
        if (root == "") { check(false, "skins: unity folder found"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f)).Replace("\r\n", "\n");
        string hm = Src("HeroModels.cs");
        check(hm.Contains("string glbId = _hd.Contains(fk) ? fk : id;") && hm.Contains("string texId = HasTextures(fk) ? fk : id;") && hm.Contains("SB_Hero_{glbId}_HD.glb") && hm.Contains("SB_Hero_{texId}_HD_albedo"),
            "skins: the high-detail loader reads a skin's GLB and textures when they ship, each falling back to the hero's own");
        check(hm.Contains("public static string SkinOf(Unit unit)") && hm.Contains("HdKey(id, unit.El, titan, hollow, skin)"),
            "skins: the chosen skin is part of the model cache key, so the base look and the skin never share a cached model");
        check(hm.Contains("string rigKey = Skins.FileKey(id, skin);") && hm.Contains("string profileId = titan ? \"titan\" : rigKey;") && hm.Contains("Init(holder, rigKey, bodyPhys)") && hm.Contains("AnimStyle.HdAliasesFor(rigKey)"),
            "skins: a skinned hero's rig profile, spring chains and run alias are looked up by the skin key (falling back to the hero)");
        string app = Src("App.cs");
        check(app.Contains("bool own = Screen != ScreenId.FriendProfile && Screen != ScreenId.Intro && _shotLineup == null;") && app.Contains("Rival = !own"),
            "skins: a friend's heroes, the starter pick and the screenshot gallery show the base look, not the player's chosen skin");
        string shots = Src("ShotsMode.cs");
        check(shots.Contains("ClipCheckHeroes().SelectMany(h => new[] { h }.Concat(Skins.For(h).Select(sk => sk.FileKey)))") && shots.Contains("} finally { Skins.Choose(G.S, id, prevSkin); }")
              && shots.Contains("$\"SBTEAR-HERO {entry} area=") && shots.Contains("$\"clip-{entry}-detail\""),
            "skins: the smoke tour's clip check shoots and tear-measures each named hero's skins too (clip-ulfgar__silver-*, SBTEAR-HERO ulfgar__silver), worn for that entry only");
        string screens = Src("Screens.cs");
        check(screens.Contains("DrawSkinPicker(") && screens.Contains("Skins.Choose(G.S, h.id,") && screens.Contains("var c = Ui.CardContent(r);   // inside the painted frame"), "skins: the hero page shows a skin picker that saves the choice");
    }

    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Assets", "Sigilbound"))) d = d.Parent;
        return d?.FullName ?? "";
    }
}
