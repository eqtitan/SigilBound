// Review videos (Client/ShotsMode.Video.cs, docs/sigilbound/studio/PROOFS.md "Review videos"): the pure parts, so Tests~
// checks them without Unity. Nothing in play uses this file.
//   VideoCaptures  the -sbCapture list (the workflow's capture_scene): items split by ';', each "<id>" or
//                  "<id>:key=value,key=value", and each clip's file name.
//   CueFollow      follows Hell's Puzzle's own cue source (Client/Sound.PlayCue) frame by frame on the game clock, so the
//                  offline mix hears its seeks and Pause/UnPause, which never pass PlayCue (L409).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public static class VideoCaptures
    {
        // "arena:stage=04-6,tier=Low;day" -> [("arena", {stage, tier}), ("day", {})].
        public static List<(string id, Dictionary<string, string> args)> Parse(string spec)
        {
            var list = new List<(string, Dictionary<string, string>)>();
            foreach (var item in (spec ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                int c = item.IndexOf(':');
                var args = new Dictionary<string, string>();
                if (c > 0)
                    foreach (var kv in item.Substring(c + 1).Split(',').Where(x => x.Contains('=')))
                        args[kv.Substring(0, kv.IndexOf('=')).Trim()] = kv.Substring(kv.IndexOf('=') + 1).Trim();
                list.Add((c > 0 ? item.Substring(0, c) : item, args));
            }
            return list;
        }

        // The clip's folder (and MP4/GIF) name: scene_<name> when the item has name= (so a main and a branch run pair up by
        // file name), else scene_<id> plus its skill, beat or stage: scene_fx_eruption, scene_titan_crit, scene_arena_04-6.
        public static string Name(string id, Dictionary<string, string> args)
        {
            if (args != null && args.TryGetValue("name", out var n) && n.Length > 0) return "scene_" + n;
            foreach (var k in new[] { "skill", "beat", "stage" })
                if (args != null && args.TryGetValue(k, out var v) && v.Length > 0) return $"scene_{id}_{v}";
            return "scene_" + id;
        }
    }

    // One cue source followed on the game clock. The review video steps fixed game time (1/30 s a frame) while the mixer
    // plays in wall time (about 3x faster on the runner), so the source's own position is not the picture's: the cue's
    // position is kept as frames since it started x pitch (GameClock). Each frame Step compares the source with the frame
    // before: a Pause (it stopped mid-clip) ends the segment at the game clock; UnPause starts a new one from there; a jump
    // beyond its own wall-clock play is a seek, applied as a new segment from the target only when that is ahead of the game
    // clock (the show's seeks all skip ahead: past the hold section, to the unfold; a seek back to where the game clock
    // already is, or behind it, comes from the wall-clock drift and changes nothing). A natural end (time back at 0 or at
    // the clip's length) is no event: the offline mix plays the file out.
    public sealed class CueFollow
    {
        public const double SeekTolerance = 0.15, AheadBy = 0.1, Edge = 0.05;
        readonly int _fps;
        int _frame; double _offset, _pitch = 1, _pausedAt;
        double _lastTime, _lastDsp; bool _lastPlaying;
        public bool Open { get; private set; }     // a segment is playing
        public bool Paused { get; private set; }   // a Pause ended the last one; UnPause starts the next
        public CueFollow(int fps) { _fps = Math.Max(1, fps); }

        // PlayCue started the cue on this frame (time = the source's position, dsp = the audio clock in seconds).
        public void Start(int frame, double time, double dsp, double pitch)
        {
            Open = true; Paused = false; _frame = frame; _offset = 0; _pitch = pitch > 0 ? pitch : 1;
            _lastTime = time; _lastDsp = dsp; _lastPlaying = true;
        }
        public void Stop() { Open = Paused = false; }
        // The cue's position on the game clock (seconds into the file) on this frame.
        public double GameClock(int frame) => _offset + (frame - _frame) / (double)_fps * _pitch;

        // One frame's look at the source. Returns null, or the event: kind "pause" (at = the game clock it stopped at),
        // "unpause" (at = where the new segment starts in the file), "seek" (at = the target; applied = a new segment).
        public (string kind, double at, bool applied)? Step(int frame, bool playing, double time, double dsp, double pitch, double length)
        {
            (string, double, bool)? ev = null;
            if (Open)
            {
                double game = GameClock(frame);
                if (_lastPlaying && !playing && time > Edge && time < length - Edge)
                {
                    _pausedAt = Math.Min(game, length); Open = false; Paused = true;
                    ev = ("pause", _pausedAt, true);
                }
                else if (playing && _lastPlaying)
                {
                    double expect = _lastTime + (dsp - _lastDsp) * (pitch > 0 ? pitch : 1);
                    if (Math.Abs(time - expect) > SeekTolerance)
                    {
                        bool ahead = time > game + AheadBy;
                        if (ahead) { _frame = frame; _offset = time; _pitch = pitch > 0 ? pitch : 1; }
                        ev = ("seek", time, ahead);
                    }
                }
                else if (!playing && (time <= Edge || time >= length - Edge)) Open = false;   // played out (wall clock): the mix plays it out too
            }
            else if (Paused && playing)
            {
                Open = true; Paused = false; _frame = frame; _offset = _pausedAt; _pitch = pitch > 0 ? pitch : 1;
                ev = ("unpause", _pausedAt, true);
            }
            _lastTime = time; _lastDsp = dsp; _lastPlaying = playing;
            return ev;
        }
    }
}
