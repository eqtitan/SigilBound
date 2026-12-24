#if !SB_STORE
// Launch flags (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// They work only on a device where the owner's code has unlocked Developer tools (App.DebugMenu.cs, Core/DevTools.cs);
// anywhere else every -sbDev flag is ignored and the game starts as usual. CI uses none of them (its tours are -sbShots).
// They put the game in a known state at start so a bug can be reproduced, or a screen looked at, without playing there.
// Same style as the screenshot tour's flags (-sbShots=, -sbLocale=). Windows:
//   Sigilbound.exe -sbDevSave=C:\saves\late.txt -sbDevSeed=7 -sbDevBattle=stage:60 -sbDevGod -sbDevShot=C:\shots\a.png
// Android (not tried yet): adb shell am start -n <package>/com.unity3d.player.UnityPlayerActivity -e unity "-sbDevScreen=Heroes"
// Any -sbDev flag makes the run THROWAWAY: nothing is written to the real save unless -sbDevWrite is given
// (one exception: the tutorial counts as done afterwards).
//   -sbDevSave=<file>       load this save (an SB1. save code, or the save's JSON) instead of the phone's own
//   -sbDevNew               no save yet: start a new game with the first starter (so there is a team to play with)
//   -sbDevSeed=<n>          seed the game's random numbers (battles, summons, drops): the same seed and the same
//                           save and the same taps play out the same way
//   -sbDevDo=<keys|all>     the Admin menu cheats, comma separated: gold essence tomes shards stages10 stages heroes levels stars skills gear tries
//   -sbDevGod, -sbDevOneHit, -sbDevSpeed=<1|2|3|5>     battle options (as in Developer tools)
//   -sbDevScreen=<Screen>   open this screen (Home, Campaign, Heroes, Summon, Titan, Modes ...; screens that need a chosen hero or stage are not supported)
//   -sbDevBattle=<what>     start a fight: stage:<n> (0-based) | hard:<n> | orchard:<n> | titan | practice (fills the team if it is empty)
//   -sbDevShot=<file.png>   after the screen settles, save a full-size picture and <file>.txt (the feedback report, with State)
//   -sbDevShotDelay=<sec>   how long to wait before the picture (default 5; a battle may want more)
//   -sbDevKeep              keep the game open after the picture (it quits by default, so a script can wait for it)
//   -sbDevWrite             allow saving (the cheats and loaded save then change the phone's real save: use with care)
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static string _launchNote = "";
        static string LaunchValue(string prefix) { foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith(prefix, StringComparison.Ordinal)) return a.Substring(prefix.Length); return null; }
        static bool LaunchFlag(string name) => Environment.GetCommandLineArgs().Any(a => a == name);
        static bool LaunchAny() => DevTools.Unlocked && LaunchAsked();
        static bool LaunchAsked() => string.IsNullOrEmpty(ShotsArg()) && Environment.GetCommandLineArgs().Any(a => a.StartsWith("-sbDev", StringComparison.Ordinal));

        // Before the arena is built (the cleared stages choose its scenery): the save, the seed, the cheats, the battle options.
        void ApplyLaunchEarly()
        {
            Feedback.StateProvider = QuickState;
            RestoreDevTools();   // first: the flags below need the unlock
            if (!LaunchAny()) { if (LaunchAsked()) Debug.Log("SBDEV: launch flags ignored (locked on this device)"); return; }
            NoSave = !LaunchFlag("-sbDevWrite");
            var file = LaunchValue("-sbDevSave=");
            if (!string.IsNullOrEmpty(file))
            {
                try
                {
                    var txt = File.ReadAllText(file).Trim();
                    var sd = txt.StartsWith("{", StringComparison.Ordinal) ? SaveCodec.FromJson(txt) : SaveCodec.FromCode(txt);
                    if (sd == null) Debug.LogWarning("SBDEV: " + file + " is not a save code or save JSON; using the normal save");
                    else if (DevTools.Use("loaded save")) { G = new Game(sd); _launchNote += " · loaded save"; }
                }
                catch (Exception e) { Debug.LogWarning("SBDEV: could not read " + file + ": " + e.Message); }
            }
            if (int.TryParse(LaunchValue("-sbDevSeed="), out int seed) && DevTools.Use("fixed seed")) { G = new Game(G.S, seed); _launchNote += $" · seed {seed}"; }
            if (LaunchFlag("-sbDevNew") && !G.S.started && DevTools.Use("new game")) { G.StartWith(GameData.Starters[0]); _launchNote += " · new game"; }
            G.EnsureDaily();
            var doList = LaunchValue("-sbDevDo=");
            if (!string.IsNullOrEmpty(doList))
                foreach (var k in doList == "all" ? DebugKeys : doList.Split(',').Select(x => x.Trim().ToLowerInvariant()))
                    if (DebugApply(k) == null) Debug.LogWarning("SBDEV: unknown -sbDevDo key '" + k + "' (" + string.Join(" ", DebugKeys) + ")");
            if (LaunchFlag("-sbDevGod")) DevTools.SetGod(true);
            if (LaunchFlag("-sbDevOneHit")) DevTools.SetOneHit(true);
            if (float.TryParse(LaunchValue("-sbDevSpeed="), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sp)) DevTools.SetSpeed(sp);
            Debug.Log("SBDEV: launch flags on (nothing is saved" + (NoSave ? "" : "... except that -sbDevWrite is on") + ")" + _launchNote);
        }

        // After the arena and the models are started: tutorial and What's New out of the way, then the screen, the fight, the picture.
        void ApplyLaunchLate()
        {
            if (!LaunchAny()) return;
            Tutorial.Step = 0; MarkChangelogSeen();
            StartCoroutine(LaunchRun());
        }

        IEnumerator LaunchRun()
        {
            for (int i = 0; i < 3; i++) yield return null;   // let the first frames and the pop-up check go by
            var scr = LaunchValue("-sbDevScreen=");
            if (!string.IsNullOrEmpty(scr))
            {
                if (Enum.TryParse(scr, true, out ScreenId id) && id != ScreenId.Battle && id != ScreenId.Hero && id != ScreenId.Prep) { CloseModal(); Go(id); _launchNote += " · opened " + id; }
                else Debug.LogWarning("SBDEV: -sbDevScreen=" + scr + " is not a screen that opens by itself");
            }
            var bat = LaunchValue("-sbDevBattle=");
            if (!string.IsNullOrEmpty(bat) && DevTools.Use("started battle"))
            {
                if (G.Team.Count == 0) G.FillTeam(G.S.heroes);
                var parts = bat.Split(':'); int n = parts.Length > 1 && int.TryParse(parts[1], out int v) ? v : 0;
                CloseModal();
                switch (parts[0].ToLowerInvariant())
                {
                    case "stage": Battle.Begin(BattleSpec.ForStage(n)); break;
                    case "hard": Battle.Begin(BattleSpec.ForHard(n)); break;
                    case "orchard": Battle.Begin(BattleSpec.ForOrchard(n)); break;
                    case "titan": Battle.Begin(BattleSpec.Titan()); break;
                    case "practice": Battle.Begin(BattleSpec.TitanPractice()); break;
                    default: Debug.LogWarning("SBDEV: -sbDevBattle=" + bat + " (use stage:N hard:N orchard:N titan practice)"); break;
                }
            }
            var shot = LaunchValue("-sbDevShot=");
            if (string.IsNullOrEmpty(shot)) yield break;
            float delay = float.TryParse(LaunchValue("-sbDevShotDelay="), out float d) ? d : 5f;
            yield return new WaitForSecondsRealtime(delay);
            CloseModal();
            if (PrivateOnScreen()) { Debug.LogWarning("SBDEV: no picture, this screen shows names or messages"); yield break; }
            yield return new WaitForEndOfFrame();
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(shot)); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(shot, tex.EncodeToPNG()); Destroy(tex);
                File.WriteAllText(shot + ".txt", Feedback.Report("launch-flag picture" + _launchNote, true, null, "other", Screen.ToString(), true));
                Debug.Log("SBDEV: picture saved " + shot);
            }
            catch (Exception e) { Debug.LogWarning("SBDEV: picture failed: " + e.Message); }
            if (!LaunchFlag("-sbDevKeep")) Application.Quit();
        }
    }
}
#endif
