// Review videos (-sbShots=<dir> -sbShotsVideo; CI: linux-preview's "Review videos" step, run when the dispatch sets
// clip_heroes or capture_scene; docs/sigilbound/studio/PROOFS.md). Owner decision 2026-12-18: a review sheet is a short
// video and GIF from a real build, not a grid of frozen poses. Every clip is real-time playback at a fixed 30 steps per
// game second (Time.captureFramerate, through the trailer's Clip recorder): software GL under xvfb is slow and uneven, so a
// fixed step is the only true pacing (L042). Frames go to <dir>/video-frames/<name>/00000.jpg...; the workflow encodes each
// folder to video/<name>.mp4 and video/<name>.gif (tools/release/sheet-video.mjs encode) and drops the frames.
//   -sbClipHeroes=a,b   per hero (the first VideoHeroMax): <hero>_battle, the hero alone as the team in the look battle
//                       "day" (ClipLookPass's setup: stage 3-2 at New York noon, level 30, 5 stars), a seeded fight with a
//                       staged opening (StageOpening: a foe acts first, then the hero's ult, then its basic strike) recorded from
//                       HeroLead s for VideoSeconds s (SBVIDEO-COVER says how many strikes, ultimates and hits it held,
//                       L157); and <hero>_turntable, the hero alone in its idle on the same day-lit stage 3-2 arena under
//                       the battle light (TurntableBackdrop), the camera once round.
//   -sbCapture=<items>  named captures (the workflow's capture_scene): items split by ';', each "<id>" or
//                       "<id>:key=value,key=value", looked up in Captures (day, forge, arena, fx, titan, puzzle; the team is
//                       the clip heroes, else the starters), recorded as video-frames/scene_<id>[_<stage>|_<skill>|_<beat>]:
//                         fx:skill=<name>   a staged skill (VideoSkill): the fx-skill-<name>-staged shot's hero, stage and
//                                           spot (ShotsMode.StagedSkills), turns held, 3.0 s from 0.5 s before the cast
//                         titan:beat=crit|bolt  the Titan practice fight (titan-1..6's staging), turns held, 3.0 s centred on
//                                           a staged crit's number pop or a storm bolt's impact (VideoTitan)
//                         puzzle            Hell's Puzzle, holder Ysolde, boss stage 2-6 at 1x: from the trigger through the
//                                           5.0 s cinematic plus 0.5 s (VideoPuzzle)
//                       A new sheet item is one more Captures entry. Common keys: seconds, lead, seed, tier
//                       (Low|Medium|High|Ultra), gif (the GIF width the encoder uses, default 480), name. The screen size is
//                       the player's: CI runs the captures in a second player at the first item's size= (default
//                       1280x720), with -sbVideoNoHeroes so the clip heroes are only their team.
// Sound (phase 3, L409): CI has no audio device and the mixer runs in wall time while the video steps fixed game time, so
// nothing is recorded live. Instead every effect a battle clip plays is logged (Sound.CueLog: file, volume, pitch, pan) at
// its frame, into video-frames/<name>/cues.txt, and the encoder mixes those files from Resources/Audio offline. Hell's
// Puzzle's cue has a source of its own that its show seeks (and could Pause/UnPause) without passing PlayCue; CueWatch
// follows that source every frame and writes those moves as an offset into the file and a stop time (L409's open point).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static bool VideoArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsVideo");
        public const int VideoSeconds = 5, VideoHeroMax = 7, VideoSeed = 20261218;
        public const float VideoLead = 4f;
        // The hero clips' lead: the battle loop waits 0.5 s before its first actor, so 0.3 s shows the idle, then the
        // staged foe's wind-up, its hit on the hero, the hero's ult and (time allowing) its basic strike inside the 5 s.
        public const float HeroLead = 0.3f;   // game seconds into the fight before recording: the battle intro has settled
        const string VideoRoot = "video-frames";

        // A capture: what it records into video-frames/<name>, from its key=value args, with this team (clip heroes or starters).
        delegate IEnumerator Capture(App app, string name, Dictionary<string, string> args, List<string> team);
        // The capture registry (-sbCapture; the workflow's capture_scene). Battle-scenes' later items go here.
        static readonly Dictionary<string, Capture> Captures = new Dictionary<string, Capture>
        {
            ["day"] = (app, name, a, team) => app.VideoBattle(name, team, LookSpec("day"), a),
            ["forge"] = (app, name, a, team) => app.VideoBattle(name, team, LookSpec("forge"), a),
            // arena:stage=04-6[,tier=Low][,seed=N][,lead=1][,reveal=1]: a campaign stop (chapter-stop, 1-based) from the battle
            // camera on its opening wave, recorded from `lead` s (default 1) after the battle starts; reveal=1 plays the lair reveal.
            ["arena"] = (app, name, a, team) =>
            {
                int stage = StageOf(Arg(a, "stage", "01-1"));
                if (stage < 0) { app.ShotLog($"SBVIDEO {name}: stage must be chapter-stop like 04-6"); return Nothing(); }
                if (Arg(a, "reveal", "0") == "1") BattleController.ForgetLairReveals();
                if (!a.ContainsKey("lead")) a["lead"] = "1";
                return app.VideoBattle(name, team, BattleSpec.ForStage(stage), a);
            },
            // fx:skill=eruption[,seconds=3][,pre=0.5]: the staged skill (battle-scenes priority: eruption, thousand-winds,
            // starless-rain, maelstrom, crack-the-sigil, rake, ascend; any StagedSkills name works)
            ["fx"] = (app, name, a, team) => app.VideoSkill(name, a, team),
            // titan:beat=crit|bolt[,seconds=3]
            ["titan"] = (app, name, a, team) => app.VideoTitan(name, a, team),
            // puzzle[,holder=ysolde][,stage=02-6][,after=0.5]
            ["puzzle"] = (app, name, a, team) => app.VideoPuzzle(name, a, team),
            // page[:hero=ysabeau][,visits=8][,lift=old]: the hero page and its close-up, opened afresh `visits` times (VideoPage)
            ["page"] = (app, name, a, team) => app.VideoPage(name, a, team),
            // living[:page=trials][,tier=Low]: the moving paintings on the Battle or Trials page (VideoLiving)
            ["living"] = (app, name, a, team) => app.VideoLiving(name, a, team),
            // menus[:show=pages|summon|opening]: menu motion with a pretend finger: pages, buttons and cards; the summon reveals; or one
            // opening of a stone for every rarity and a ten, of heroes picked here (VideoMenus)
            ["menus"] = (app, name, a, team) => app.VideoMenus(name, a, team),
        };
        // The capture's file name (Core/VideoCaptures.Name): scene_<name>, else scene_<id> plus its skill, beat or stage.
        public static string CaptureName(string id, Dictionary<string, string> args) => VideoCaptures.Name(id, args);
        public const float SkillSeconds = 3f, SkillPre = 0.5f, TitanSeconds = 3f, PuzzleAfter = 0.5f;
        static IEnumerator Nothing() { yield break; }

        // The cue sheet of the clip being recorded: one row per effect, from StartCues to WriteCues. offset (seconds into the
        // file) and end (the frame it stops on, -1 = plays out) are only set for the cue source's seeks and Pause/UnPause.
        sealed class CueRow { public int frame, end = -1; public string file; public float vol, pitch, pan, offset; }
        List<CueRow> _cues;
        int _cueFrame0 = -1;   // Time.frameCount of the clip's frame 0 (set by Clip)
        public const float CueKeepBefore = 6f;   // cues that started over 6 s before frame 0 are not written (they are over)
        // Starts logging every effect (Sound.CueLog). Call it before the action starts, so a cue that begins before the
        // clip's first frame is kept with a negative time (the encoder starts it part-way through).
        void StartCues()
        {
            _cues = new List<CueRow>(); _cueFrame0 = -1; _cueOpen = null; _cueRun++; _cueFollow = new CueFollow(TrailerFps);
            Sound.CueLog = (file, vol, pitch, pan) =>
            {
                if (_cues == null) return;
                var row = new CueRow { frame = Time.frameCount, file = file, vol = vol, pitch = pitch, pan = pan };
                _cues.Add(row);
                // PlayCue's own source (Hell's Puzzle): CueWatch follows it from here
                var src = Sound.I != null ? Sound.I.CueSource : null;
                if (src != null && src.clip != null && src.clip.name == file && src.time < 0.05f)
                {
                    _cueOpen = row; _cueFollow.Start(Time.frameCount, src.time, AudioSettings.dspTime, src.pitch);
                }
            };
            StartCoroutine(CueWatch(_cueRun));
        }

        // Hell's Puzzle's cue plays on a source of its own (Sound.PlayCue) that its show moves without passing PlayCue: a seek
        // past its hold section (no close-up, 2x/3x, a tap), a late start at the unfold, and Pause/UnPause. Each frame
        // Core/CueFollow compares the source with the frame before, on the game clock (the mixer runs in wall time, L409):
        // a Pause ends the cue's row, UnPause and a forward seek start a new row from their place in the file (offset).
        // Logged as SBVIDEO-CUESRC lines.
        CueRow _cueOpen; CueFollow _cueFollow; int _cueRun;
        IEnumerator CueWatch(int run)
        {
            while (_cues != null && run == _cueRun)
            {
                var src = Sound.I != null ? Sound.I.CueSource : null;
                var last = _cueOpen ?? _cues.LastOrDefault(c => c.end >= 0);
                if (src != null && src.clip != null && last != null && (_cueFollow.Open || _cueFollow.Paused))
                {
                    if (src.clip.name != last.file) { _cueFollow.Stop(); _cueOpen = null; }   // another cue took the source
                    else
                    {
                        var ev = _cueFollow.Step(Time.frameCount, src.isPlaying, src.time, AudioSettings.dspTime, src.pitch, src.clip.length);
                        if (ev.HasValue)
                        {
                            var (kind, at, applied) = ev.Value;
                            ShotLog($"SBVIDEO-CUESRC {kind} {last.file} at={at:0.00}s{(kind == "seek" ? (applied ? " applied" : " ignored (not ahead of the game clock)") : "")} frame={Time.frameCount - _cueFrame0}");
                            if (applied && _cueOpen != null) _cueOpen.end = Time.frameCount;
                            if (applied && kind != "pause")
                            {
                                var next = new CueRow { frame = Time.frameCount, file = last.file, vol = src.volume, pitch = src.pitch, pan = src.panStereo, offset = (float)at };
                                _cues.Add(next); _cueOpen = next;
                            }
                            else if (kind == "pause") _cueOpen = null;
                        }
                        if (!_cueFollow.Open && !_cueFollow.Paused) _cueOpen = null;
                    }
                }
                yield return null;
            }
        }

        // Stops logging and writes video-frames/<name>/cues.txt: "time file volume pitch pan" per line, time in seconds of
        // fixed game time from the clip's frame 0 (frame N = N / TrailerFps). Music and ambience beds are not in it.
        void WriteCues(string name, float seconds)
        {
            Sound.CueLog = null;
            var all = _cues; _cues = null; _cueOpen = null;
            if (all == null) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            float T(int frame) => (frame - _cueFrame0) / (float)TrailerFps;
            // long over before the clip (the puzzle logs from its boss wave's start): not written, so they take no mixer input
            var cues = all.Where(c => T(c.frame) >= -CueKeepBefore && (c.end < 0 || c.end > _cueFrame0)).ToList();
            var lines = new List<string> { $"# review-video cue sheet (ShotsMode.Video.cs): time_s file volume pitch pan [offset_s until_s]; fps={TrailerFps} seconds={seconds.ToString("0.###", inv)} frame0={_cueFrame0} audio=Resources/Audio/<file>.ogg" };
            foreach (var c in cues)
            {
                var cols = new List<string> { T(c.frame).ToString("0.000", inv), c.file, c.vol.ToString("0.0000", inv), c.pitch.ToString("0.0000", inv), c.pan.ToString("0.000", inv) };
                if (c.offset > 0 || c.end >= 0) { cols.Add(c.offset.ToString("0.000", inv)); cols.Add(c.end >= 0 ? T(c.end).ToString("0.000", inv) : "-"); }
                lines.Add(string.Join("\t", cols));
            }
            try { System.IO.File.WriteAllLines(System.IO.Path.Combine(_shotDir, VideoRoot, name, "cues.txt"), lines); } catch (Exception) { }
            ShotLog($"SBVIDEO-CUES {name} {cues.Count} effects ({cues.Count(c => c.frame < _cueFrame0)} before frame 0, {all.Count - cues.Count} over before it left out, {cues.Count(c => c.offset > 0 || c.end >= 0)} cue-source moves)");
        }
        static string Arg(Dictionary<string, string> a, string key, string fallback) => a.TryGetValue(key, out var v) && v.Length > 0 ? v : fallback;
        static float ArgF(Dictionary<string, string> a, string key, float fallback) => float.TryParse(Arg(a, key, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;
        // "04-6" -> chapter 4, stop 6 -> stage index 23; -1 when it is not a campaign stop.
        public static int StageOf(string id)
        {
            var p = id.Split('-');
            if (p.Length != 2 || !int.TryParse(p[0], out int ch) || !int.TryParse(p[1], out int stop)) return -1;
            int s = (ch - 1) * GameData.StagesPerChapter + stop - 1;
            return ch >= 1 && stop >= 1 && stop <= GameData.StagesPerChapter && s < GameData.TotalStages ? s : -1;
        }
        // "arena:stage=04-6,tier=Low;day" -> [("arena", {stage, tier}), ("day", {})] (Core/VideoCaptures.Parse).
        public static List<(string id, Dictionary<string, string> args)> ParseCaptures(string spec) => VideoCaptures.Parse(spec);

        static List<string> VideoArgList(string prefix) => Environment.GetCommandLineArgs().Where(a => a.StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(a => a.Substring(prefix.Length).Split(',')).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();

        IEnumerator VideoTour()
        {
            float t0 = Time.realtimeSinceStartup;
            var known = VideoArgList("-sbClipHeroes=").Where(id => id != "titan" && GameData.Hero(id) != null).ToList();
            // Capped so the videos stay under about 10 minutes of the proof: proof run 50386323860 (leofric, ilsabet; staged fight,
            // day turntable, sound) measured about 68 s a hero with its encode after an 18 s player start, so 7 heroes are about
            // 8 minutes; the rest are logged.
            var heroes = known.Take(VideoHeroMax).ToList();
            if (known.Count > heroes.Count) ShotLog($"SBVIDEO skipped (over the {VideoHeroMax}-hero video cap): {string.Join(",", known.Skip(VideoHeroMax))}");
            var captures = ParseCaptures(Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("-sbCapture=", StringComparison.Ordinal))?.Substring(11));
            ShotLog($"SBVIDEO heroes={string.Join(",", heroes)} captures={string.Join(";", captures.Select(c => c.id))} fps={TrailerFps} seconds={VideoSeconds} lead={VideoLead:0.0} screen={UnityEngine.Screen.width}x{UnityEngine.Screen.height}");
            FixLookSky();
            int clips = 0;
            // -sbVideoNoHeroes: the clip heroes are only the captures' team (CI's second run, at the captures' screen size)
            bool heroClips = !Environment.GetCommandLineArgs().Contains("-sbVideoNoHeroes");
            foreach (var id in heroClips ? heroes : new List<string>())
            {
                yield return VideoBattle($"{id}_battle", new List<string> { id }, LookSpec("day"), new Dictionary<string, string> { ["staged"] = "1", ["lead"] = HeroLead.ToString(System.Globalization.CultureInfo.InvariantCulture) }); clips++;
                yield return VideoTurntable(id); clips++;
                ShotLog($"SBVIDEO {id} done at {Time.realtimeSinceStartup - t0:0} s");
            }
            var team = heroes.Take(4).ToList();
            var names = new HashSet<string>();
            foreach (var (cid, args) in captures)
            {
                if (!Captures.TryGetValue(cid, out var capture)) { ShotLog($"SBVIDEO capture {cid}: unknown (known: {string.Join(", ", Captures.Keys)})"); continue; }
                string name = CaptureName(cid, args);
                for (int n = 2; !names.Add(name); n++) name = $"{name}_{n}";
                string tier = Arg(args, "tier", "");
                if (tier.Length > 0 && Array.IndexOf(Quality.Tiers, tier) < 0) { ShotLog($"SBVIDEO {name}: tier {tier} is not one of {string.Join("|", Quality.Tiers)}; kept the tour's"); tier = ""; }
                if (tier.Length > 0) PinTier(tier, $"capture {name}");
                yield return capture(this, name, args, team); clips++;
                if (tier.Length > 0) PinTier(TierArg("High"), "captures");
            }
            UnfixLookSky();
            ShotLog($"SBVIDEO-DONE clips={clips} took {Time.realtimeSinceStartup - t0:0} s");
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // One battle from the battle camera with its UI: a warm-up fight loads every model, then the same seeded fight starts
        // again at fixed game time from its first frame (BeatSegment's way), so main and a branch play the same fight.
        // Keys: seconds (default VideoSeconds), lead (game seconds before recording, default VideoLead), seed, gif, reveal,
        // staged (1 = StageOpening on the recorded fight), speed (1-3: the battle speed button).
        IEnumerator VideoBattle(string name, List<string> team, BattleSpec spec, Dictionary<string, string> args)
        {
            args ??= new Dictionary<string, string>();
            float seconds = ArgF(args, "seconds", VideoSeconds), lead = ArgF(args, "lead", VideoLead);
            int seed = int.TryParse(Arg(args, "seed", ""), out var sd) ? sd : VideoSeed;
            ShotLog($"SBVIDEO {name} seconds={seconds:0.0} lead={lead:0.0} seed={seed} team={string.Join(",", team)}");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037: never inherit a running battle
            Game Fresh()
            {
                var g = new Game(new SaveData(), seed: seed);
                g.StartWith(GameData.Starters[0]);
                LookTeam(g, team.Count > 0 ? team : g.S.team.Select(uid => g.S.heroes.First(h => h.uid == uid).id).ToList());
                return g;
            }
            G = Fresh(); CloseModal(); Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            if (spec.Mode == BattleMode.Stage) HeroModels.Preload(Game.StageWaves(spec.Stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true)).ToList());
            Battle.Begin(spec);
            if (!Battle.InProgress) { ShotLog($"SBVIDEO {name}: the battle did not start"); yield break; }
            float wait = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < wait && !(Battle.Views.Any() && Battle.Views.All(v => v == null || v.Hero != null))) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            Battle.End(ScreenId.Home);
            yield return null;
            G = Fresh(); CloseModal(); Go(ScreenId.Home);
            G.S.settings.speed = Mathf.Clamp((int)ArgF(args, "speed", 1), 1, 3);
            yield return null;
            var beats = new List<string>();
            UnityEngine.Random.InitState(seed);
            int clipFrame0 = int.MaxValue;   // the frame recording starts; a beat's time in the clip is from here
            BattleController.Beat = s => beats.Add(Time.frameCount >= clipFrame0 ? $"{s} @{(Time.frameCount - clipFrame0) / (float)TrailerFps:0.00}s" : s);
            Time.captureFramerate = TrailerFps;
            // reveal=1: the warm-up fight played the lair reveal; the recorded one plays it again
            if (Arg(args, "reveal", "0") == "1") BattleController.ForgetLairReveals();
            StartCues();
            try
            {
                Battle.Begin(spec);
                // before the battle loop's first actor (it waits 0.5 s after Begin), so the staged order is the one played
                if (Arg(args, "staged", "0") == "1") ShotLog($"SBVIDEO {name} {StageOpening(Battle.Engine)}");
                for (int f = 0; f < lead * TrailerFps && Battle.InProgress; f++) yield return null;
                beats.Clear(); clipFrame0 = Time.frameCount;
                yield return Clip(name, seconds, null, VideoRoot);
                WriteCues(name, seconds);
                EncodeHints(name, args);
            }
            finally
            {
                Sound.CueLog = null; _cues = null;
                BattleController.Beat = null; Time.captureFramerate = 0;
                if (Battle.InProgress) Battle.End(ScreenId.Home);
            }
            // What the clip held, per team hero (L157: a recording states what it must cover): strike = its own blow,
            // ult = its ultimate, hit = a blow landing on it. A clip missing one is marked PARTIAL, not failed.
            foreach (var id in G.S.team.Select(uid => G.S.heroes.First(h => h.uid == uid).id))
            {
                int strike = beats.Count(b => b.StartsWith($"contact {id} ", StringComparison.Ordinal) && b.Contains(" ult=0"));
                int ult = beats.Count(b => b.StartsWith($"contact {id} ", StringComparison.Ordinal) && b.Contains(" ult=1"));
                int hit = beats.Count(b => b.StartsWith($"cue {id} ", StringComparison.Ordinal));
                string at = string.Join(",", beats.Where(b => b.StartsWith($"contact {id} ", StringComparison.Ordinal) || b.StartsWith($"cue {id} ", StringComparison.Ordinal))
                    .Select(b => (b.StartsWith("cue", StringComparison.Ordinal) ? "hit" : b.Contains(" ult=1") ? "ult" : "strike") + (b.LastIndexOf(" @", StringComparison.Ordinal) is int k && k >= 0 ? b.Substring(k + 1) : "")).Take(8));
                ShotLog($"SBVIDEO-COVER {name} {id} strike={strike} ult={ult} hit={hit}{(strike == 0 || ult == 0 || hit == 0 ? " PARTIAL" : "")} at=[{at}]");
            }
        }

        // A staged opening for a one-hero review clip (capture-only: the engine's units for this fight, no game rule changed).
        // Turn order is by turn meter (Core Battle.NextActor: the fullest meter over TmFull acts; acting sets it to 0), so:
        // the first foe of the opening wave starts over full and acts first (a hit taken), the hero starts just under it
        // and acts second with its ult ready (AiChoose casts the longest-cooldown usable skill), and skill 2 waits, so its
        // next turn is its basic strike. The foes are slowed to a third of the hero's speed (a weak, slow group), so the
        // hero's second turn comes before theirs. Same seed, same order in every build. The ult used to come third (basic
        // first): it landed after the 5 s window on most heroes (SBVIDEO-COVER ult=0 for Obrecht, Morwenna, Ysabeau), and
        // the ult is the beat a reviewer needs most, so it goes second and the basic takes the window's tail.
        static string StageOpening(Sigilbound.Core.Battle b)
        {
            var hero = b?.Allies.FirstOrDefault(u => u.Alive);
            var foes = b?.Enemies.Where(u => u.Alive).ToList();
            if (hero == null || foes == null || foes.Count == 0) return "staged: no hero or no foes (left as played)";
            foreach (var u in b.Units) u.Tm = 0;
            foes[0].Tm = Sigilbound.Core.Battle.TmFull + 200;
            hero.Tm = Sigilbound.Core.Battle.TmFull + 100;
            for (int i = 1; i < hero.Cds.Length; i++) hero.Cds[i] = i == 2 ? 0 : 3;
            foreach (var f in foes) f.Spd = Math.Min(f.Spd, hero.Spd / 3);
            return $"staged: first {foes[0].Template.Id}, then {hero.Template.Id} (ult, then basic); {foes.Count} foes at spd<={hero.Spd / 3:0.#}";
        }

        // The fresh save every capture starts from (VideoBattle's): the heroes as the team (LookTeam: level 30, 5 stars, every
        // stage open, auto at speed 1), else the starters; lv > 0 raises the team (the scene tour's level 60, so a late
        // chapter's foes don't end the fight before the turns are held).
        Game VideoGame(int seed, IEnumerable<string> ids, int lv = 0)
        {
            var g = new Game(new SaveData(), seed: seed);
            g.StartWith(GameData.Starters[0]);
            var list = ids?.ToList() ?? new List<string>();
            var added = LookTeam(g, list.Count > 0 ? list : g.S.team.Select(uid => g.S.heroes.First(h => h.uid == uid).id).ToList());
            if (lv > 0) foreach (var h in added) h.level = Math.Max(h.level, lv);
            return g;
        }
        // Starts the battle from Home and waits for every model (and a boss stop's lair reveal, 2.5 s); false if it never began.
        IEnumerator VideoBegin(string name, BattleSpec spec, Action<bool> began)
        {
            CloseModal(); Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            if (spec.Mode == BattleMode.Stage) HeroModels.Preload(Game.StageWaves(spec.Stage).SelectMany(w => w).Select(e => (e.Template.Id, e.El, false, true)).ToList());
            Battle.Begin(spec);
            if (!Battle.InProgress) { ShotLog($"SBVIDEO {name}: the battle did not start"); began(false); yield break; }
            yield return new WaitForSecondsRealtime(2.5f);
            for (float until = Time.realtimeSinceStartup + 60f; Battle.InProgress && Battle.ModelsPending() && Time.realtimeSinceStartup < until; ) yield return null;
            if (Battle.ModelsPending()) ShotLog($"SBVIDEO {name}: a model still loading");
            began(Battle.InProgress);
        }
        // Holds the battle's turns (L412 round 3: the current turn finishes, nothing new starts) and lets the last cast fade.
        IEnumerator VideoHold(float settle, Action<bool> held)
        {
            Battle.HoldTurns = true;
            for (float until = Time.realtimeSinceStartup + 15f; Battle.InProgress && !Battle.AtHold && Time.realtimeSinceStartup < until; ) yield return null;
            bool ok = Battle.AtHold;
            yield return new WaitForSecondsRealtime(settle);
            held(ok);
        }
        void VideoCleanup()
        {
            Sound.CueLog = null; _cues = null;
            Time.captureFramerate = 0; Time.timeScale = 1f;
            if (Battle != null) Battle.HoldTurns = false;
            if (Battle != null && Battle.InProgress) Battle.End(ScreenId.Home);
        }

        // fx:skill=<name>: the staged skill shot as a clip (battle-scenes spec). The same cast as fx-skill-<name>-staged (the
        // scene tour's StagedSkills: hero, skill, element, stage, and Battle.StageSkill's spot on the team), turns held so
        // only the cast plays, at game time (fixed 30 steps a second): recorded from `pre` s (0.5) before the cast for 3.0 s,
        // through its ground effects' peak (SkillFx.FlatPeak, logged) and about 1.5 s after. Battle.StageSkill(sound: true)
        // plays the cues the battle plays for that cast (cast or swing, ult signature, each hit), so the cue sheet has them.
        IEnumerator VideoSkill(string name, Dictionary<string, string> a, List<string> team)
        {
            string skill = Arg(a, "skill", "eruption");
            var found = FindStagedSkill(skill);
            if (found == null) { ShotLog($"SBVIDEO {name}: {skill} is not a staged skill (known: {string.Join(", ", StagedSkillScenes.SelectMany(t => StagedSkills(t)).Select(x => x.name))})"); yield break; }
            var (tag, hero, idx, el) = found.Value;
            int stage = StageOf(tag.Substring("scene-".Length));
            float seconds = ArgF(a, "seconds", SkillSeconds), pre = ArgF(a, "pre", SkillPre);
            int seed = int.TryParse(Arg(a, "seed", ""), out var sd) ? sd : VideoSeed;
            ShotLog($"SBVIDEO {name} skill={skill} hero={hero} idx={idx} el={(el.HasValue ? el.Value.ToString() : "own")} stage={tag} seconds={seconds:0.0} pre={pre:0.00} seed={seed}");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            G = VideoGame(seed, team, 60);
            UnityEngine.Random.InitState(seed);
            bool began = false, held = false;
            yield return VideoBegin(name, BattleSpec.ForStage(stage), b => began = b);
            if (!began) { VideoCleanup(); yield break; }
            yield return VideoHold(1.6f, h => held = h);
            bool cast = false; float peakIn = -1, peakLevel = 0;
            int castFrame = Mathf.RoundToInt(pre * TrailerFps);
            Battle.ClearStageBanner();   // proof 50443838847: the held fight's last cast ("Thousand Winds") showed until the staged one
            Time.timeScale = 1f; Time.captureFramerate = TrailerFps;
            StartCues();
            try
            {
                yield return Clip(name, seconds, null, VideoRoot, i =>
                {
                    if (i == castFrame) cast = Battle.InProgress && Battle.StageSkill(hero, idx, el, true);
                    else if (i == castFrame + 1 && cast && SkillFx.I != null) (peakIn, peakLevel) = SkillFx.I.FlatPeak();
                });
                WriteCues(name, seconds);
                EncodeHints(name, a);
                string peak = peakIn < 0 ? "?" : $"{(castFrame + 1f) / TrailerFps + peakIn:0.00}s";
                ShotLog($"SBVIDEO-FX {name} skill={skill} cast={(cast ? "yes" : "NO")} at={castFrame / (float)TrailerFps:0.00}s peak={peak} level={peakLevel:0.00} turnsHeld={held} area=({Battle.LastAreaAt.x:0.0},{Battle.LastAreaAt.z:0.0}){(cast ? "" : " MISSING")}");
            }
            finally { VideoCleanup(); }
        }

        // titan:beat=crit|bolt: the Titan practice fight as titan-1..6 stage it (its arrival intro, the fight settled), turns
        // held so the Titan stands free, then 3.0 s at game time centred on the beat: crit = a team hero's critical blow
        // through the hit path's pieces (Battle.StageTitanCrit: weapon x plate, the stagger, the "CRIT" number pop); bolt = the
        // storm bolt as the Titan fight lands it (titan-bolt-read: Battle.TitanBoltSpot, the Titan's shoulder on the side of the
        // team's middle gap; else the search below) with its own crack-and-impact cue (titanBolt, played by the bolt itself).
        // Both logged as SBVIDEO-TITAN with the beat's clip time.
        IEnumerator VideoTitan(string name, Dictionary<string, string> a, List<string> team)
        {
            string beat = Arg(a, "beat", "crit");
            if (beat != "crit" && beat != "bolt") { ShotLog($"SBVIDEO {name}: beat must be crit or bolt"); yield break; }
            float seconds = ArgF(a, "seconds", TitanSeconds);
            int seed = int.TryParse(Arg(a, "seed", ""), out var sd) ? sd : VideoSeed;
            ShotLog($"SBVIDEO {name} titan beat={beat} seconds={seconds:0.0} seed={seed}");
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            G = VideoGame(seed, team, 60);
            UnityEngine.Random.InitState(seed);
            CloseModal(); Go(ScreenId.Home);
            yield return new WaitForSecondsRealtime(1f);
            Battle.Begin(BattleSpec.TitanPractice());
            if (!Battle.InProgress) { ShotLog($"SBVIDEO {name}: the Titan fight did not start"); VideoCleanup(); yield break; }
            yield return new WaitForSecondsRealtime(6f);   // titan-1..6: the arrival intro first
            yield return LayoutQuiet(20f);
            bool held = false;
            yield return VideoHold(1.6f, h => held = h);
            Battle.ClearStageBanner();   // proof 50446924957: both beats showed the held fight's last cast ("Heartfire Torrent")
            string hero = G.S.team.Select(uid => G.HeroByUid(uid)?.id).FirstOrDefault(x => x != null) ?? GameData.Starters[0];
            Vector3 boltAt = Vector3.zero;
            if (beat == "bolt")
            {
                if (ArenaReactor.Live == null || Arena.Cam == null) { ShotLog($"SBVIDEO {name}: no arena reactor on the Titan arena (no bolt)"); VideoCleanup(); yield break; }
                // Near the middle of the shot. The Titan camera looks up from low down, so almost no floor shows (proof 50443838847:
                // rays through the screen's lower half missed the ground and the bolt fell below the frame; fx-bolt-staged's 0.16 x
                // spot was at the left edge in 50440314471): a floor point ahead of the camera, beside the Titan's body, whose
                // impact lands in the frame left of centre (x 0.25-0.45, y 0.05-0.55), the nearest that fits.
                if (Battle.TitanBoltSpot() is Vector3 spot) boltAt = spot;
                else
                {
                    var cam = Arena.Cam.transform; var fwd = cam.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                    var right = Vector3.Cross(Vector3.up, fwd); bool found = false;
                    foreach (var dist in new[] { 10f, 14f, 18f, 24f, 32f, 42f })
                    {
                        foreach (var side in new[] { -4f, -6f, -8f, -11f, -14f })
                        {
                            var p = cam.position + fwd * dist + right * side; p.y = 0;
                            var v = Arena.Cam.WorldToViewportPoint(p);
                            if (v.z > 0 && v.x >= 0.25f && v.x <= 0.45f && v.y >= 0.05f && v.y <= 0.55f) { boltAt = p; found = true; break; }
                        }
                        if (found) break;
                    }
                    if (!found) { var p = cam.position + fwd * 24f - right * 8f; p.y = 0; boltAt = p; }
                }
                var vp = Arena.Cam.WorldToViewportPoint(boltAt);
                ShotLog($"SBVIDEO {name} bolt lands at ({boltAt.x:0.0},{boltAt.y:0.0},{boltAt.z:0.0}), screen ({vp.x:0.00},{vp.y:0.00})");
            }
            int at = Mathf.RoundToInt(seconds * 0.5f * TrailerFps), beatFrame = -1, boltFrames = 0;
            string result = "not staged";
            Time.timeScale = 1f; Time.captureFramerate = TrailerFps;
            StartCues();
            try
            {
                yield return Clip(name, seconds, null, VideoRoot, i =>
                {
                    if (beat == "bolt" && ArenaReactor.Live != null && ArenaReactor.Live.BoltShown) boltFrames++;   // frames the bolt's line drew (counted after the previous frame's capture)
                    if (i < at || beatFrame >= 0 || !Battle.InProgress) return;
                    if (beat == "crit")
                    {
                        result = Battle.StageTitanCrit(hero);   // busy: the next frame (a move still finishing)
                        if (result == "ok" || i > at + 15) beatFrame = i;
                    }
                    else
                    {
                        ArenaReactor.Live.StageStrike(boltAt);   // plays its own cue (titanBolt)
                        result = "ok"; beatFrame = i;
                    }
                });
                WriteCues(name, seconds);
                EncodeHints(name, a);
                ShotLog($"SBVIDEO-TITAN {name} beat={beat} {result} at={(beatFrame < 0 ? "-" : $"{beatFrame / (float)TrailerFps:0.00}s")} hero={hero} turnsHeld={held}{(beat == "bolt" ? $" boltAt=({boltAt.x:0.0},{boltAt.z:0.0}) boltFrames={boltFrames}" : "")}{(result == "ok" ? "" : " MISSING")}");
            }
            finally { VideoCleanup(); }
        }

        // puzzle: Hell's Puzzle as the player sees it at 1x (the full show: the push-in, the unfold, the breathing hold, the
        // chains, the crush and the price; Core/PuzzleCloseup.Total(1) = 5.0 s). Holder Ysolde (max stars and level, holding
        // the puzzle) with the team, boss stage 2-6; the waves before the boss at 3x in wall time, the boss wave at 1x on game
        // time (Time.captureFramerate) with the cue log on; recording starts on the frame after the show starts (the battle's
        // PuzzleClock) and runs 5.0 s + `after` (0.5). The cue's own source is followed by CueWatch (seeks, Pause/UnPause), so
        // its hum stays under the close-up's hold. SBVIDEO-PUZZLE logs the show clock at frame 0 and the close-up's weight.
        IEnumerator VideoPuzzle(string name, Dictionary<string, string> a, List<string> team)
        {
            string holder = Arg(a, "holder", "ysolde");
            int stage = StageOf(Arg(a, "stage", "02-6"));
            if (GameData.Hero(holder) == null || stage < 0) { ShotLog($"SBVIDEO {name}: holder must be a hero id and stage chapter-stop like 02-6"); yield break; }
            float after = ArgF(a, "after", PuzzleAfter), seconds = ArgF(a, "seconds", (float)PuzzleCloseup.Total(1) + after);
            int seed = int.TryParse(Arg(a, "seed", ""), out var sd) ? sd : VideoSeed;
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            var mates = (team.Count > 0 ? team : new List<string>(GameData.Starters)).Where(x => x != holder).Take(3);
            var g = VideoGame(seed, new[] { holder }.Concat(mates));
            var ph = g.S.team.Select(uid => g.HeroByUid(uid)).FirstOrDefault(h => h != null && h.id == holder);
            if (ph == null) { ShotLog($"SBVIDEO {name}: {holder} is not in the team"); yield break; }
            ph.stars = GameData.MaxStars; ph.level = GameData.MaxLevelFor(ph.stars);
            g.S.puzzleOwned = true; g.EquipPuzzle(ph);
            G = g;
            ShotLog($"SBVIDEO {name} puzzle holder={holder} stage={Arg(a, "stage", "02-6")} team={string.Join(",", g.S.team.Select(uid => g.HeroByUid(uid)?.id))} seconds={seconds:0.00} seed={seed}");
            BattleController.ForgetPuzzleCloseup();   // the close-up plays (auto-replay and Auto Climb show it once a session)
            UnityEngine.Random.InitState(seed);
            bool began = false;
            yield return VideoBegin(name, BattleSpec.ForStage(stage), b => began = b);
            if (!began) { VideoCleanup(); yield break; }
            bool bossWave = false;
            try
            {
                for (float until = Time.realtimeSinceStartup + 240f; Battle.InProgress && Battle.PuzzleClock < 0 && Time.realtimeSinceStartup < until; )
                {
                    var core = Battle.Engine;
                    bool boss = core != null && core.Wave >= core.Waves.Count - 1;
                    if (boss && !bossWave)
                    {
                        bossWave = true; Time.captureFramerate = TrailerFps; StartCues();
                        ShotLog($"SBVIDEO {name} boss wave at {Time.realtimeSinceStartup:0} s: 1x on game time, cue log on");
                    }
                    Time.timeScale = boss ? 1f : 3f;
                    yield return null;
                }
                if (Battle.PuzzleClock < 0) { ShotLog($"SBVIDEO-PUZZLE {name} did not open (bossWave={bossWave}, inProgress={Battle.InProgress}) MISSING"); yield break; }
                if (!bossWave) { Time.captureFramerate = TrailerFps; StartCues(); }
                float clock0 = -1, maxW = 0, speed = Time.timeScale;
                yield return Clip(name, seconds, null, VideoRoot, i =>
                {
                    if (i == 1) clock0 = Battle.PuzzleClock;   // runs on frame 0's frame, after its capture
                    maxW = Mathf.Max(maxW, Battle.PuzzleCamWeight);
                });
                int cueRows = _cues != null ? _cues.Count(c => c.file == "sfx_hells_puzzle") : 0;
                WriteCues(name, seconds);
                EncodeHints(name, a);
                ShotLog($"SBVIDEO-PUZZLE {name} holder={holder} showAtFrame0={clock0:0.00}s seconds={seconds:0.00} closeup={(maxW >= 0.999f ? "yes" : maxW > 0.001f ? "partial" : "NO")} maxWeight={maxW:0.00} speed={speed:0.#} cueRows={cueRows}{(cueRows == 0 ? " NO-CUE" : "")}");
            }
            finally { VideoCleanup(); }
        }

        // The turntable's backdrop: the arena the day look battle builds (BattleController.Begin's Build + BrightenBattle for
        // LookSpec("day")), called directly with nothing changed in them. Returns the battle field's centre.
        static int TurntableStage => 2 * GameData.StagesPerChapter + 1;
        Vector3 TurntableBackdrop()
        {
            int st = TurntableStage;
            Arena.Build(Mathf.Min(Game.ChapterOf(st), GameData.Chapters.Length - 1), false, Game.IsBossStage(st), st % GameData.StagesPerChapter, false);
            Arena.BrightenBattle(false);
            return Arena.ToUnity(BattleLayout.Centre);
        }

        // What the CI encoder should do with this clip (tools/release/sheet-video.mjs reads video-frames/<name>/encode.json).
        void EncodeHints(string name, Dictionary<string, string> args)
        {
            if (args == null || !args.TryGetValue("gif", out var gif) || !int.TryParse(gif, out int w) || w < 64) return;
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(_shotDir, VideoRoot, name, "encode.json"), $"{{\"gifWidth\": {w}}}"); } catch (Exception) { }
        }

        const float TurntableMargin = 0.92f;   // share of the half picture the hero may fill: room for the idle's sway

        // The nearest distance, never under the usual one, from which every point stays inside the picture at every angle round.
        static float TurntableFit(List<Vector3> pts, Vector3 look, float el, float fov, float aspect, float usual)
        {
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * TurntableMargin, best = usual;
            for (int k = 0; k < 24; k++)
            {
                float az = k * Mathf.PI / 12f;
                var back = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));   // look to camera
                var right = new Vector3(Mathf.Cos(az), 0, -Mathf.Sin(az)); var up = Vector3.Cross(back, right);
                foreach (var p in pts)
                {
                    var d = p - look;
                    best = Mathf.Max(best, Vector3.Dot(d, back) + Mathf.Max(Mathf.Abs(Vector3.Dot(d, up)), Mathf.Abs(Vector3.Dot(d, right)) / aspect) / tan);
                }
            }
            return best;
        }

        // The hero alone (no UI) playing its idle in real time while the camera goes once round it at the clip check's height
        // and distance, on the day look battle's own arena: stage 3-2 at New York noon (FixLookSky) under the battle light
        // (Arena.BrightenBattle), exactly as that fight is lit in play, so colours read true. The Home backdrop it used
        // before was the last chapter's (LookTeam clears every stage), moonlit and dark (proof run 50370600082).
        // page: the hero page as a player opens it, and as the clip tour shoots it (full body, then the close-up), `visits` times from
        // Home: each visit builds the hero again and starts her idle at a random point. A fault that shows in some visits only (Ysabeau's
        // hanging sail, 3 builds of 7, L507) needs many visits, not one shot. Every frame's wing ribs go into one SBWING line a visit:
        // lowest..highest angle, the largest change in a frame, and the share of frames the body pushed it. The 5 s clip (close-up, then
        // the full body from 3.5 s) is the first visit with a rib below WingDown, else the last. lift=old: SpringSolver.LowRibOneSide.
        public const float WingDown = -32f;   // the hang is -40..-58; Idle_Loop dips the old sail to about -27 for a moment
        IEnumerator VideoPage(string name, Dictionary<string, string> a, List<string> team)
        {
            string id = Arg(a, "hero", team.Count > 0 ? team[0] : "ysabeau"); int visits = Mathf.Clamp((int)ArgF(a, "visits", 8), 1, 20); bool old = Arg(a, "lift", "") == "old";
            if (GameData.Hero(id) == null) { ShotLog($"SBVIDEO {name}: no hero {id}"); yield break; }
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            G = VideoGame(VideoSeed, new List<string> { id });
            var h = G.S.heroes.First(x => x.id == id);
            _shotLineup = null; _shotNoUi = false; SpringSolver.LowRibOneSide = old;
            int down = 0; bool filmed = false;
            var ribs = new List<(string rib, float up, bool hit)>();
            try
            {
                for (int n = 1; n <= visits; n++)
                {
                    _heroClose = false; CloseModal(); _lineupKey = ""; Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.3f);
                    _lineupKey = ""; _heroUid = h.uid; Go(ScreenId.Hero); yield return null; yield return null;
                    float wait = Time.realtimeSinceStartup + 25f;
                    while (Time.realtimeSinceStartup < wait && !(_lineup.Count == 1 && _lineup[0] != null && _lineup[0].Hero != null)) yield return null;
                    var sb = _lineup.Count == 1 && _lineup[0] != null ? _lineup[0].GetComponentInChildren<SpringBones>() : null;
                    if (sb == null) { ShotLog($"SBWING {name} visit={n} {id}: no model or no spring bones"); continue; }
                    var seen = new SortedDictionary<string, (float lo, float hi, float step, float last, int hits)>(); int frames = 0; float slow = 0f;
                    void Look()
                    {
                        if (sb == null) return;
                        sb.WingRibs(ribs); frames++; slow = Mathf.Max(slow, Time.deltaTime);
                        foreach (var (rib, up, hit) in ribs)
                            seen[rib] = seen.TryGetValue(rib, out var s) ? (Mathf.Min(s.lo, up), Mathf.Max(s.hi, up), Mathf.Max(s.step, Mathf.Abs(up - s.last)), up, s.hits + (hit ? 1 : 0)) : (up, up, 0f, up, hit ? 1 : 0);
                    }
                    IEnumerator Watch(float seconds) { for (float t = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < t;) { yield return null; Look(); } }
                    yield return Watch(2f);
                    yield return Shot($"page-{(old ? "old" : "new")}-{n}-full"); Look();
                    _heroClose = true; yield return CloseUpReady(); yield return Watch(1.6f);
                    yield return Shot($"page-{(old ? "old" : "new")}-{n}-close", 2); Look();
                    yield return Watch(2f);
                    bool fell = seen.Values.Any(s => s.lo < WingDown); if (fell) down++;
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    ShotLog($"SBWING {name} visit={n} {id} lift={(old ? "old" : "new")} {(fell ? "DOWN" : "up")} frames={frames} slowest={slow.ToString("0.00", ci)}s " + string.Join(" ", seen.Select(s => string.Format(ci, "{0}={1:0}..{2:0}/step{3:0.0}/hit{4:0}%", s.Key, s.Value.lo, s.Value.hi, s.Value.step, 100f * s.Value.hits / Mathf.Max(1, frames)))));
                    if (!filmed && (fell || n == visits))
                    {
                        filmed = true; frames = 0; seen.Clear();
                        yield return Clip(name, VideoSeconds, null, VideoRoot, i => { Look(); _heroClose = i < 3.5f * TrailerFps; });
                    }
                }
                ShotLog($"SBWING-DONE {name} {id} lift={(old ? "old" : "new")}: a rib hung in {down} of {visits} visits");
            }
            finally { SpringSolver.LowRibOneSide = false; _heroClose = false; _lineupKey = ""; VideoCleanup(); }
        }

        // Menu motion (Motion.cs) at true speed: a pretend finger presses what a player would press, and the page is opened as its
        // button opens it. Seeded, so two builds show the same pulls; nothing is saved.
        IEnumerator VideoMenus(string name, Dictionary<string, string> a, List<string> team)
        {
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            G = VideoGame(VideoSeed, team);
            foreach (var tip in Tips.All) Tips.MarkShown(G, tip.Id);
            foreach (var h in GameData.Heroes.Where(h => h.Rarity < Rarity.Mythical && Portraits.Get(h.Id) != null).Take(24)) G.AddHero(h.Id);
            G.S.shardMystic = 10; G.S.pityMystic = GameData.ShardPity(GameData.Shard.Mystic) - 7; G.S.shardRadiant = 1; G.S.pityRadiant = GameData.ShardPity(GameData.Shard.Radiant) - 1;   // the single pull is a Legendary
            _shotLineup = null; _shotNoUi = false; _codex = false; _lineupKey = ""; CloseModal();
            bool opening = Arg(a, "show", "pages") == "opening", summon = opening || Arg(a, "show", "pages") == "summon";
            const float hold = 0.17f;   // seconds the finger stays down
            Vector2 Px(Rect r) => r.center * Ui.Scale;
            Rect Page() { var s = Ui.Safe; return new Rect(0, s.y + 44, Ui.FullW, s.height - 44 - 64); }
            Vector2 Nav(int i) => Px(NavCell(i, Ui.Safe.yMax - 64));
            Vector2 Back() { var p = Page(); return new Vector2(p.x + MenuLayout.Pad + 40, p.y + 30) * Ui.Scale; }
            Vector2 Card(int i) { var p = Page(); float top = MenuLayout.Tools(p.width, Ui.Tap).Height; var c = Ui.ToRect(MenuLayout.Cards(p.width).Cell(i, 4)); c.position += new Vector2(p.x, p.y + top); return Px(c); }
            Vector2 Shard(int i, bool ten)
            {
                var p = Page(); var c = Ui.ToRect(MenuLayout.Summon(p.width, p.height).Cards[i]); c.position += p.position;
                var L = MenuLayout.ShardCard(Ui.ToBox(Ui.CardInner(c))); return Px(Ui.ToRect(ten ? L.Ten : L.One));
            }
            Vector2 Ok() => new Vector2(ModalPx.center.x, UnityEngine.Screen.height - ModalPx.y - (16 + Mathf.Max(44, Ui.Tap) / 2) * Ui.Scale);
            Action Open(GameData.Shard shard, int n, Rarity best) => () =>
            {
                var pick = GameData.Heroes.Where(h => h.Rarity == best && Portraits.Get(h.Id) != null).Take(1).Concat(GameData.Heroes.Where(h => h.Rarity <= Rarity.Rare && Portraits.Get(h.Id) != null).Take(n - 1)).ToList();
                if (n > 1) { pick.Add(pick[0]); pick.RemoveAt(0); pick.Insert(6, pick[n - 1]); pick.RemoveAt(n); }
                ShowSummon(shard, n, pick.Select(h => G.S.heroes.First(x => x.id == h.Id)).ToList(), new List<HeroSave>());
            };
            var taps = opening ? new List<(float at, Func<Vector2> where, Action act)>
            {
                (0.4f, () => Shard(0, false), Open(GameData.Shard.Common, 1, Rarity.Common)), (4.4f, Ok, CloseModal), (5f, () => Shard(0, false), Open(GameData.Shard.Common, 1, Rarity.Rare)), (9.6f, Ok, CloseModal),
                (10.2f, () => Shard(1, false), Open(GameData.Shard.Mystic, 1, Rarity.Epic)), (15.4f, Ok, CloseModal), (16f, () => Shard(2, false), Open(GameData.Shard.Radiant, 1, Rarity.Legendary)), (22.6f, Ok, CloseModal),
                (23.2f, () => Shard(1, true), Open(GameData.Shard.Mystic, 10, Rarity.Legendary)), (31f, Ok, CloseModal),
            } : summon ? new List<(float at, Func<Vector2> where, Action act)>
            {
                (0.6f, () => Shard(2, false), () => DoSummon(GameData.Shard.Radiant, 1)), (6.6f, Ok, CloseModal),
                (7.4f, () => Shard(1, true), () => DoSummon(GameData.Shard.Mystic, 10)), (14.4f, Ok, CloseModal),
            } : new List<(float at, Func<Vector2> where, Action act)>
            {
                (0.6f, () => Nav(1), () => Go(ScreenId.Modes)), (2f, () => Nav(2), () => Go(ScreenId.Heroes)),
                (3.4f, () => Card(2), () => { _heroUid = SortedHeroes()[2].uid; Go(ScreenId.Hero); }), (5.4f, Back, GoBack),
                (6.8f, () => Nav(4), () => Go(ScreenId.Trials)), (8.2f, () => Nav(3), () => Go(ScreenId.Summon)), (9.6f, () => Nav(0), () => Go(ScreenId.Home)),
            };
            float seconds = ArgF(a, "seconds", opening ? 32f : summon ? 15.4f : 11f);
            Go(ScreenId.Hero); yield return new WaitForSecondsRealtime(1f);
            if (summon) Go(ScreenId.Summon);
            else { foreach (var s in new[] { ScreenId.Modes, ScreenId.Heroes, ScreenId.Trials, ScreenId.Summon }) { Go(s); yield return new WaitForSecondsRealtime(0.3f); } Go(ScreenId.Home); }   // every painting loaded once
            float wait = Time.realtimeSinceStartup + 25f;
            yield return new WaitForSecondsRealtime(1f);
            while (!summon && Time.realtimeSinceStartup < wait && !(_lineup.Count > 0 && _lineup.All(v => v == null || v.Hero != null))) yield return null;
            StartCues();
            try
            {
                yield return Clip(name, seconds, null, VideoRoot, i =>
                {
                    float t = i / (float)TrailerFps;
                    foreach (var (at, where, act) in taps)
                    {
                        if (i == Mathf.RoundToInt(at * TrailerFps)) Motion.PretendTouch = where();
                        if (i != Mathf.RoundToInt((at + hold) * TrailerFps)) continue;
                        Motion.PretendTouch = null; Sound.I?.Play(UiAudio.Tap, 1, 1, 0); act();
                        ShotLog($"SBVIDEO {name} tap at {t:0.00}s: {Screen}{(ModalOpen ? " dialog" : "")}");
                    }
                });
                WriteCues(name, seconds);
                EncodeHints(name, a);
            }
            finally { Motion.PretendTouch = null; Sound.CueLog = null; _cues = null; CloseModal(); _lineupKey = ""; VideoCleanup(); }
        }

        // The Battle page (or Trials) held still while its paintings move: every mode open.
        IEnumerator VideoLiving(string name, Dictionary<string, string> a, List<string> team)
        {
            if (Battle.InProgress) Battle.End(ScreenId.Home);   // L037
            G = VideoGame(VideoSeed, team);
            foreach (var tip in Tips.All) Tips.MarkShown(G, tip.Id);
            G.S.cleared = GameData.TotalStages;
            _shotLineup = null; _shotNoUi = false; _codex = false; _lineupKey = ""; CloseModal();
            Go(Arg(a, "page", "modes") == "trials" ? ScreenId.Trials : ScreenId.Modes);
            yield return new WaitForSecondsRealtime(1f);
            float seconds = ArgF(a, "seconds", 12f);
            try { yield return Clip(name, seconds, null, VideoRoot, null); ShotLog($"SBVIDEO {name} {LivingArt.Summary}"); EncodeHints(name, a); }
            finally { VideoCleanup(); }
        }

        IEnumerator VideoTurntable(string id)
        {
            var def = GameData.Hero(id);
            string name = $"{id}_turntable";
            if (Battle.InProgress) Battle.End(ScreenId.Home);
            CloseModal();
            _shotLineup = new List<string>(); _shotNoUi = true; _lineupKey = "";
            Go(ScreenId.Home);
            var centre = TurntableBackdrop();
            ShotLog($"SBVIDEO {name} backdrop=day-look stage {TurntableStage / GameData.StagesPerChapter + 1}-{TurntableStage % GameData.StagesPerChapter + 1} arena, sky {SkySun.FixedName ?? "live"}, battle light, mood={Arena.Light?.Mood} sun={(Arena.Sun != null ? Arena.Sun.intensity : 0):0.00} amb={RenderSettings.ambientLight.grayscale:0.000}");
            yield return new WaitForSecondsRealtime(0.5f);
            var v = CharacterView.Create(new Unit { Template = def, Name = def.Name, El = def.Element, Ally = true, Key = "K0" }, centre, 0f, 1f);
            float wait = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < wait && (v == null || v.Hero == null)) yield return null;
            if (v == null || v.Hero == null) { ShotLog($"SBVIDEO {name}: model did not load"); if (v) Destroy(v.gameObject); yield break; }
            var m = v.Hero;
            var idle = m.Style.Idle ?? m.Style.Ready;
            if (idle != null) m.Play(idle, loop: true);
            yield return new WaitForSecondsRealtime(0.5f);
            const float H = 2.3f;
            var look = centre + new Vector3(0, H * 0.45f, 0);
            float dist = H * 1.9f, el = 18f * Mathf.Deg2Rad, frames = VideoSeconds * TrailerFps;
            // Wide wings and tall crests ran out of the picture (Ysabeau, run 50746133902): the camera backs off just enough to keep
            // the whole hero in frame all the way round. A hero who fits keeps the usual distance, so old and new videos match.
            float fit = TurntableFit(WorldVerts(v.gameObject), look, el, 34f, UnityEngine.Screen.width / (float)Mathf.Max(1, UnityEngine.Screen.height), dist);
            ShotLog($"SBVIDEO {name} camera distance {fit:0.00} m (usual {dist:0.00} m)");
            dist = fit;
            yield return Clip(name, VideoSeconds, null, VideoRoot, i =>
            {
                float az = (55f + 360f * i / frames) * Mathf.Deg2Rad;   // from the clip check's front (55 degrees round)
                Arena.Override(look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist, look, 34f, 1f);
            });
            Arena.ClearOverride();
            Arena.RestoreLight();
            Destroy(v.gameObject);
            _shotLineup = null; _shotNoUi = false; _lineupKey = "";
        }
    }
}
