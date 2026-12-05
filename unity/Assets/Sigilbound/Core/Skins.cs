// Hero skins: alternate looks for a hero, picked on the hero page and used everywhere the hero is drawn (battle,
// Home, the hero page). A skin is "<hero>@<key>" in data; its files are "SB_Hero_<hero>__<key>_HD..." in heroes_hd
// (no '@' in file paths). A skin may ship only textures on the hero's own mesh (preferred: smallest APK) or its own
// GLB on the same skeleton; whatever it leaves out comes from the hero's base files. The rig, spring chains,
// accessories and clips stay keyed by the hero id.
// The choice is saved per hero (not per copy) under the optional "skins" save key; a save without it, or naming a
// skin this build doesn't know, shows the hero's base look and keeps the entry for the build that does.
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public sealed class SkinDef
    {
        public string Hero, Key, Name, Blurb;
        public string Id => Hero + Skins.Sep + Key;
        public string FileKey => Skins.FileKey(Hero, Key);
    }

    public static class Skins
    {
        public const string Sep = "@", FileSep = "__";

        // Every skin in the game. Free to pick once you own the hero.
        public static readonly List<SkinDef> All = new List<SkinDef>
        {
            // Owner, 2026-12-05: Ulfgar's slate plate (#116) is his default; his original silver look stays as a skin.
            new SkinDef { Hero = "ulfgar", Key = "silver", Name = "Silver", Blurb = "His original silver plate and closed helm." },
        };

        // The base look's name on the picker, for heroes whose base look has a better name than "Default".
        static readonly Dictionary<string, string> BaseNames = new Dictionary<string, string> { ["ulfgar"] = "Slate" };
        public static string BaseName(string hero) => hero != null && BaseNames.TryGetValue(hero, out var n) ? n : "Default";

        public static List<SkinDef> For(string hero) => All.Where(s => s.Hero == hero).ToList();
        public static bool Has(string hero) => All.Any(s => s.Hero == hero);
        public static SkinDef Find(string hero, string key) => string.IsNullOrEmpty(key) ? null : All.FirstOrDefault(s => s.Hero == hero && s.Key == key);
        public static string FileKey(string hero, string key) => string.IsNullOrEmpty(key) ? hero : hero + FileSep + key;
        // "ulfgar__silver" -> "ulfgar"; a plain hero id is returned as it is.
        public static string HeroOfFile(string fileKey) { int i = fileKey?.IndexOf(FileSep) ?? -1; return i > 0 ? fileKey.Substring(0, i) : fileKey; }
        // Per-hero rig data (RigProfiles, SpringRigs, HeroAnim.HdOverrides) for a skin key: the skin's own entry when its
        // shape needs one ("ulfgar__silver"), else the hero's ("ulfgar"). A skin adds rig data only where it differs.
        public static bool Lookup<T>(IDictionary<string, T> table, string key, out T value)
        {
            value = default;
            if (key == null || table == null) return false;
            if (table.TryGetValue(key, out value)) return true;
            string hero = HeroOfFile(key);
            return hero != key && table.TryGetValue(hero, out value);
        }

        // The skin shown for a hero: the saved choice when this build knows it, else null (the base look).
        public static SkinDef Chosen(SaveData s, string hero) =>
            s?.skins != null && hero != null && s.skins.TryGetValue(hero, out var k) ? Find(hero, k) : null;
        public static string ChosenKey(SaveData s, string hero) => Chosen(s, hero)?.Key;

        // Picks a skin (null or "" = the base look). An unknown key is refused. Returns whether the save changed.
        public static bool Choose(SaveData s, string hero, string key)
        {
            if (s == null || string.IsNullOrEmpty(hero)) return false;
            if (s.skins == null) s.skins = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(key)) return s.skins.Remove(hero);
            if (Find(hero, key) == null) return false;
            if (s.skins.TryGetValue(hero, out var old) && old == key) return false;
            s.skins[hero] = key;
            return true;
        }
    }
}
