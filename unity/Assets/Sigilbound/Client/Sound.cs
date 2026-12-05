// Sound effects, ambience and music. Effects are true-stereo variant sets (Tools~/audio/make_real.py):
// CC0 recordings (Kenney Impact Sounds / RPG Audio / Sci-fi, sfx-kit; CREDITS.md) layered with modal
// metal synthesis, granular rattles and generated stereo reverbs. sfx_x.ogg, sfx_x_2.ogg ... are loaded
// as variants of one name and rotated without immediate repeats. A hit is two layers: the attacker's
// weapon (hit_<family>) and the defender's armour (armour_<class>, from Core.HeroArmour): plate clangs
// and rattles, mail jingles, leather slaps, cloth thuds. Each sound pans to where it happens on screen
// (PlayAt / PanOf). Ambience, music, crossfades, ducking and positional scene loops live in Sound.Scene.cs.
// Volume sliders stay in the save (settings.sfxVol / musicVol, shared with the web save); music plays at
// 0.55 of its slider, ambience at 0.6 of the effects slider (the shared mixer: docs/sigilbound/audio/MIXER.md).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class Sound : MonoBehaviour
    {
        public static Sound I;
        // Sound name the code plays -> file in Resources/Audio. Tests~ checks every name exists.
        public static readonly Dictionary<string, string> Files = new Dictionary<string, string>
        {
            ["hit"] = "hit", ["crit"] = "sfx_crit", ["kill"] = "sfx_kill", ["swing"] = "sfx_swing_blade", ["cast"] = "sfx_hit_magic",
            ["heal"] = "sfx_heal", ["buff"] = "sfx_buff", ["victory"] = "level_up", ["coin"] = "coin",
            ["tap"] = "sfx_tap", ["confirm"] = "sfx_confirm", ["bigKill"] = "big_kill", ["hurt"] = "hurt", ["downed"] = "sfx_downed",
            ["legendary"] = "sfx_summon_legendary", ["epic"] = "sfx_summon_epic", ["rare"] = "sfx_summon_rare", ["reward"] = "sfx_reward",
            // summon reveals by rarity (Core/RevealAudio, Tools~/audio/make_summon.py); Sound.Reveal plays them
            ["reveal_common"] = "sfx_reveal_common", ["reveal_rare"] = "sfx_reveal_rare", ["reveal_epic"] = "sfx_reveal_epic",
            ["reveal_legendary"] = "sfx_reveal_legendary", ["reveal_mythical"] = "sfx_reveal_mythical",
            // the UI family (Core/UiAudio, Tools~/audio/make_ui.py): taps, Back, toggles, deny, rewards by size, level and rank up, the login claim
            ["ui_tap"] = "sfx_ui_tap", ["ui_back"] = "sfx_ui_back", ["ui_toggle_on"] = "sfx_ui_toggle_on", ["ui_toggle_off"] = "sfx_ui_toggle_off", ["ui_deny"] = "sfx_ui_deny",
            ["ui_reward_s"] = "sfx_ui_reward_s", ["ui_reward_m"] = "sfx_ui_reward_m", ["ui_reward_l"] = "sfx_ui_reward_l", ["ui_levelup"] = "sfx_ui_levelup",
            ["ui_rankup"] = "sfx_ui_rankup", ["ui_calendar"] = "sfx_ui_calendar", ["ui_calendar_big"] = "sfx_ui_calendar_big",
            ["debuff"] = "sfx_debuff", ["stun"] = "sfx_stun", ["poison"] = "sfx_poison", ["shield"] = "sfx_shield", ["arrow"] = "sfx_arrow",
            ["titanRoar"] = "sfx_titan_roar", ["titanSlam"] = "sfx_titan_slam", ["earthsplit"] = "sfx_earthsplit", ["meteor"] = "sfx_meteor",
            ["titanStep"] = "sfx_titan_step", ["titanSwing"] = "sfx_titan_swing", ["titanBreath"] = "sfx_titan_breath",
            ["swing_blade"] = "sfx_swing_blade", ["swing_heavy"] = "sfx_swing_heavy", ["swing_polearm"] = "sfx_swing_polearm", ["swing_daggers"] = "sfx_swing_daggers",
            ["swing_bow"] = "sfx_swing_bow", ["swing_shield"] = "sfx_swing_shield", ["swing_unarmed"] = "sfx_swing_unarmed",
            ["hit_blade"] = "sfx_hit_blade", ["hit_heavy"] = "sfx_hit_heavy", ["hit_polearm"] = "sfx_hit_polearm", ["hit_daggers"] = "sfx_hit_daggers",
            ["hit_arrow"] = "sfx_hit_arrow", ["hit_shield"] = "sfx_hit_shield", ["hit_unarmed"] = "sfx_hit_unarmed", ["hit_magic"] = "sfx_hit_magic",
            ["armour_plate"] = "sfx_armour_plate", ["armour_mail"] = "sfx_armour_mail", ["armour_leather"] = "sfx_armour_leather", ["armour_cloth"] = "sfx_armour_cloth",
            ["cast_flame"] = "sfx_cast_flame", ["cast_gale"] = "sfx_cast_gale", ["cast_tide"] = "sfx_cast_tide", ["cast_light"] = "sfx_cast_light", ["cast_shadow"] = "sfx_cast_shadow",
            // boss lairs: the landmark set-pieces reacting to the fight (story scenes; Tools~/audio/make_lairs.py)
            ["lairBell"] = "sfx_lair_bell", ["lairWheel"] = "sfx_lair_wheel", ["lairPyre"] = "sfx_lair_pyre", ["lairBeam"] = "sfx_lair_beam",
            ["lairSnuff"] = "sfx_lair_snuff", ["lairThunder"] = "sfx_lair_thunder", ["lairChime"] = "sfx_lair_chime", ["lairDrip"] = "sfx_lair_drip", ["lairShard"] = "sfx_lair_shard",
            ["lairReveal"] = "sfx_lair_reveal",   // the boss-lair camera reveal: sub swell, choir/wind pad, a low boom at ~2.2 s
            ["hellsPuzzle"] = "sfx_hells_puzzle",   // Hell's Puzzle: the whole 1.5 s unfold on one cue, with a code-made whisper placeholder (Tools~/audio/make_puzzle.py)
        };
        // Ambience beds (amb_*.ogg, streamed, loaded when a scene needs one). Which bed each arena theme, night and Home
        // use: Core/SceneAudioRules (Tools~/audio/scene_audio.py makes them; every biome has its own since 2026-12-04).
        public static readonly Dictionary<string, string> Beds = new Dictionary<string, string>
        {
            ["forest"] = "amb_forest", ["meadow"] = "amb_meadow", ["shore"] = "amb_shore", ["wind"] = "amb_wind",
            ["marsh"] = "amb_marsh", ["fire"] = "amb_fire", ["storm"] = "amb_storm", ["caldera"] = "amb_caldera",
            ["canyon"] = "amb_canyon", ["ruins"] = "amb_ruins", ["crystal"] = "amb_crystal", ["glass"] = "amb_glass",
            ["harbor"] = "amb_harbor", ["moor"] = "amb_moor", ["fen"] = "amb_fen", ["crag"] = "amb_crag",
            ["forest_night"] = "amb_forest_night", ["meadow_night"] = "amb_meadow_night",
            ["home_day"] = "amb_home_day", ["home_dusk"] = "amb_home_dusk", ["home_night"] = "amb_home_night",
        };
        // Positional scene loops (fire bowls, braziers, torches, lanterns; the shoreline): Sound.Scene.cs places them.
        public static readonly Dictionary<string, string> PointLoops = new Dictionary<string, string> { ["fire"] = "amb_pt_fire", ["water"] = "amb_pt_water" };
        // Music. menu/titan/victory: make_music.py; boss/act2/map: make_music2.py (stereo, streamed); battle: the CC0 theme cut to a seamless loop (loop_battle.py).
        public static readonly Dictionary<string, string> Tracks = new Dictionary<string, string>
        {
            ["menu"] = "music_menu", ["battle"] = "music_battle", ["titan"] = "music_titan", ["victory"] = "music_victory",
            ["boss"] = "music_boss", ["act2"] = "music_act2", ["map"] = "music_map",
        };
        const float MusicMax = 0.55f, AmbMax = 0.6f;
        const int MaxVariants = 8;
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> _last = new Dictionary<string, int>();
        readonly Dictionary<string, AudioClip> _tracks = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> _sfx = new List<AudioSource>();
        AudioSource _a, _b, _sting, _amb, _ambOld; string _track, _bed; Coroutine _fade, _ambFade;
        App _app;
        float SfxVol => (float)(_app?.G?.S.settings.sfxVol ?? 0.8);
        float MusicVol => (float)(_app?.G?.S.settings.musicVol ?? 0.6);
        float MusicLevel => Mathf.Min(1, MusicVol * MusicMax);
        float AmbLevel => Mathf.Min(1, SfxVol * AmbMax);

        public static Sound Create(App app)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var s = app.gameObject.AddComponent<Sound>();
            s._app = app; I = s;
            // Effects load lazily (performance review #4): loading all 206 clips here decoded about 21 MB of
            // PCM (135 short one-shots, 122 s of stereo) before the first frame. Warm() loads one cue per frame
            // after start-up, the menu taps first, and the import rules decode them off the main thread
            // (AudioImportRules: loadInBackground); a cue played before its turn loads on the spot.
            foreach (var kv in Tracks) { var c = Resources.Load<AudioClip>("Audio/" + kv.Value); if (c != null) s._tracks[kv.Key] = c; }
            AudioSource Src(bool loop) { var a = app.gameObject.AddComponent<AudioSource>(); a.loop = loop; a.playOnAwake = false; return a; }
            s._a = Src(true); s._b = Src(true); s._sting = Src(false); s._amb = Src(true); s._ambOld = Src(true);
            for (int i = 0; i < 16; i++) s._sfx.Add(Src(false));   // hits are two layers (weapon + armour)
            s.InitScene(Src);   // scatter and positional voices (Sound.Scene.cs)
            s.Music("menu");
            s.StartCoroutine(s.Warm());
            Debug.Log($"SBPERF sound: created in {sw.Elapsed.TotalMilliseconds:0.0} ms (effects load after start-up)");
            return s;
        }

        static readonly AudioClip[] NoClips = new AudioClip[0];
        // A cue's clip and its variants (sfx_x, sfx_x_2 ...), loaded the first time the cue is wanted.
        AudioClip[] Clips(string name)
        {
            if (name == null) return NoClips;
            if (_clips.TryGetValue(name, out var set)) return set;
            if (!Files.TryGetValue(name, out var file)) return NoClips;   // unknown cue: silence, and not cached
            var list = new List<AudioClip>();
            var c0 = Resources.Load<AudioClip>("Audio/" + file); if (c0 != null) list.Add(c0);
            for (int v = 2; v <= MaxVariants && c0 != null; v++) { var c = Resources.Load<AudioClip>("Audio/" + file + "_" + v); if (c == null) break; list.Add(c); }
            set = list.Count > 0 ? list.ToArray() : NoClips;
            _clips[name] = set;
            return set;
        }
        static readonly string[] WarmFirst = { "ui_tap", "tap", "confirm", "reward", "coin" };
        // Step 149: each clip file loads with Resources.LoadAsync, one at a time, so no frame waits on a read. A cue used to
        // load all its variants (up to 8 files) synchronously in one frame: run 276 logged a 57 ms frame doing that. The
        // longest main-thread step and its cue go to the SBPERF line. A cue played before its turn still loads on the spot.
        IEnumerator Warm()
        {
            yield return null; // after the first frame
            var sw = new System.Diagnostics.Stopwatch(); double worst = 0, total = 0; int frames = 0, clips = 0; string worstCue = "-";
            foreach (var name in WarmFirst.Concat(Files.Keys))
            {
                if (_clips.ContainsKey(name) || !Files.TryGetValue(name, out var file)) continue;
                var list = new List<AudioClip>();
                for (int v = 1; v <= MaxVariants; v++)
                {
                    sw.Restart();
                    var req = Resources.LoadAsync<AudioClip>("Audio/" + file + (v == 1 ? "" : "_" + v));
                    double ms = sw.Elapsed.TotalMilliseconds;
                    while (!req.isDone) { yield return null; frames++; }
                    sw.Restart(); var c = req.asset as AudioClip; ms += sw.Elapsed.TotalMilliseconds;
                    total += ms; if (ms > worst) { worst = ms; worstCue = name + (v == 1 ? "" : "_" + v); }
                    if (c == null) break;
                    list.Add(c);
                }
                if (!_clips.ContainsKey(name)) { _clips[name] = list.Count > 0 ? list.ToArray() : NoClips; clips += list.Count; }
                yield return null; frames++;
            }
            Debug.Log($"SBPERF sound: {clips} effect clips loaded async over {frames} frames, {total:0} ms main thread in all (longest step {worst:0.0} ms, {worstCue})");
        }

        // play(name, { volume, rate, jitter }) from audio.js; pan -1 (left) .. 1 (right). A random variant,
        // never the same one twice running.
        public void Play(string name, float volume = 1, float rate = 1, float jitter = 0.06f, float pan = 0)
        {
            if (SfxVol <= 0 || name == null) return;
            var set = Clips(name); if (set.Length == 0) return;   // unknown cue or missing file: silence
            int i = 0;
            if (set.Length > 1)
            {
                int last = _last.TryGetValue(name, out var l) ? l : -1;
                i = Random.Range(0, set.Length - (last >= 0 ? 1 : 0));
                if (last >= 0 && i >= last) i++;
            }
            _last[name] = i;
            AudioSource src = null;
            foreach (var a in _sfx) if (!a.isPlaying) { src = a; break; }
            if (src == null) src = _sfx[Random.Range(0, _sfx.Count)];
            src.pitch = rate * (1 + Random.Range(-1f, 1f) * jitter);
            src.panStereo = Mathf.Clamp(pan, -1f, 1f);
            src.PlayOneShot(set[i], volume * SfxVol);
        }
        // Where a sound happens on screen: the camera's view of the point, mapped to a stereo position
        // (kept inside +-0.85 so nothing vanishes from one ear).
        public static float PanOf(Vector3 world)
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            var v = cam.WorldToViewportPoint(world);
            return v.z <= 0 ? 0 : Mathf.Clamp((v.x - 0.5f) * 1.7f, -0.85f, 0.85f);
        }
        // Unknown names (or a missing file) play nothing: Play looks the name up and returns quietly.
        public void PlayAt(string name, Vector3 world, float volume = 1, float rate = 1, float jitter = 0.06f)
        {
            if (string.IsNullOrEmpty(name) || Clips(name).Length == 0) return;
            Play(name, volume, rate, jitter, PanOf(world));
        }

        // A long cue on a source of its own (Hell's Puzzle's 1.5 s timeline), so its cinematic can hold it with
        // Pause/UnPause while the close-up eases back, without touching the shared effect sources.
        AudioSource _cue;
        public AudioSource PlayCue(string name, Vector3 world, float volume = 1)
        {
            if (SfxVol <= 0 || string.IsNullOrEmpty(name)) return null;
            var set = Clips(name); if (set.Length == 0) return null;
            if (_cue == null) { _cue = gameObject.AddComponent<AudioSource>(); _cue.playOnAwake = false; _cue.loop = false; }
            _cue.Stop(); _cue.clip = set[0]; _cue.pitch = 1; _cue.panStereo = PanOf(world); _cue.volume = volume * SfxVol;
            _cue.Play();
            return _cue;
        }

        // ---- per weapon / armour / element / status (each hero sounds like its weapon) ----
        static string Fam(WeaponFamily f) => f switch
        {
            WeaponFamily.Heavy => "heavy", WeaponFamily.Polearm => "polearm", WeaponFamily.Daggers => "daggers", WeaponFamily.Bow => "bow",
            WeaponFamily.Shield => "shield", WeaponFamily.Unarmed => "unarmed", WeaponFamily.Caster or WeaponFamily.Support => "magic", _ => "blade",
        };
        static string Arm(ArmourClass a) => a switch { ArmourClass.Plate => "plate", ArmourClass.Mail => "mail", ArmourClass.Leather => "leather", _ => "cloth" };
        // How much of the armour's own sound a weapon brings out: a hammer rings plate fully, an arrow ticks it, a spell barely.
        static float ArmourWeight(WeaponFamily f) => f switch
        {
            WeaponFamily.Heavy => 1f, WeaponFamily.Shield => 0.95f, WeaponFamily.Blade => 0.9f, WeaponFamily.Polearm => 0.85f,
            WeaponFamily.Unarmed => 0.75f, WeaponFamily.Daggers => 0.7f, WeaponFamily.Bow => 0.6f, _ => 0.35f,
        };
        public static ArmourClass ArmourOf(Unit u) => u == null ? ArmourClass.Leather : u.Titan ? ArmourClass.Plate : HeroArmour.Of(u.Template?.Id, u.Template?.Role ?? Role.Attack);
        public void Swing(WeaponFamily f, float volume = 0.6f, float pan = 0) => Play(f == WeaponFamily.Caster || f == WeaponFamily.Support ? "hit_magic" : "swing_" + Fam(f), volume, 1, 0.06f, pan);
        // A blow landing: the weapon's impact plus the defender's armour answering it. rate < 1 for huge bodies.
        public void Hit(WeaponFamily f, bool crit, ArmourClass armour = ArmourClass.Leather, float pan = 0, float rate = 1)
        {
            Play(f == WeaponFamily.Bow ? "hit_arrow" : "hit_" + Fam(f), crit ? 1f : 0.8f, rate, 0.06f, pan);
            Play("armour_" + Arm(armour), (crit ? 1f : 0.85f) * ArmourWeight(f), rate, 0.05f, pan);
            if (crit) Play("crit", 0.6f, 1, 0.05f, pan);
        }
        public void Cast(Element el, float volume = 0.6f, float pan = 0) => Play("cast_" + el.ToString().ToLowerInvariant(), volume, 1, 0.06f, pan);
        public void Status(FxType fx, float pan = 0)
        {
            string n = fx == FxType.Stun ? "stun" : fx == FxType.Poison || fx == FxType.Burn ? "poison" : fx == FxType.Shield ? "shield" : FxDef.IsBuff(fx) ? "buff" : "debuff";
            Play(n, 0.4f, 1, 0.06f, pan);
        }

        // ---- ambience, music, ducking and positional scene loops: Sound.Scene.cs (the shared mixer layout: docs/sigilbound/audio/MIXER.md) ----
    }
}
