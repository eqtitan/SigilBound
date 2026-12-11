# Google Play trailer: 30-second storyboard

_Written 2026-12-05 by the store launch producer. Footage comes only from the real game, captured by the trailer tour
(`powershell -File tools/store-shots.ps1 -Trailer -Team a,b,c,d -Approved a,b,...`, `Client/ShotsMode.Trailer.cs`)
in the store-look player on the laptop GPU: 1920x1080, 30 fps JPEG sequences, phone UI scale. The final cut is
shot **after the art stage lands on main**, with a team of approved heroes picked with the art director, and goes to
the lead for the owner's GO before it is uploaded. Rules: `PLAY_SPECS.md` section 5 (real game only, no invented
scenes, no store badges or prices in the video)._

**Format:** landscape 1920x1080, 30 fps, H.264 MP4, 30.0 s, stereo AAC. Uploaded by the owner to their YouTube
channel (public or unlisted, ads off, not age-restricted, not "made for kids"), and the URL is pasted into Play
Console > Main store listing > Video. Play shows the feature graphic as its cover, so the first second must read
well behind a play button.

**Music:** one bed, the game's own `music_titan.ogg` (made for Sigilbound, CREDITS.md: promotional use is fine),
from 0:00, with a 0.3 s duck at each hard cut on a hit, and `music_victory.ogg` (6.5 s) as the sting at 26.0 s.
No voice-over. Sound effects from the game (`hit`, `big_kill`, `legendary`) under the matching beats; the capture has
no audio, so they are laid in during the edit. If the audio lane delivers a trailer mix or new themes before the
cut, use theirs.

**On-screen text:** Cinzel Bold (the game's font), gold #f3c45b with a soft dark shadow, centred low third, 2.0 s
max per line, nothing within 5% of the edges (YouTube and Play controls).

| # | Time | Clip (tour name) | What we see | Text | Sound |
|---|---|---|---|---|---|
| T1 | 0.0-2.5 s | still: title card | The SIGILBOUND wordmark from the feature graphic fades up over black with the sigil's glow | SIGILBOUND | music in: the first low hit of `music_titan` |
| T2 | 2.5-7.0 s | `T2-lair` (6 s, use 0.0-4.5) | The Leaning Bell Tower lair reveal: the fly-in over the ruins at golden hour, the title card, the team arriving | The Sigil has shattered | bell toll (in-game lair sound) |
| T3a | 7.0-9.0 s | `T3-battle` (12 s) | An elemental hit with a big WEAK number | Master five elements | `hit` |
| T3b | 9.0-11.0 s | `T3-battle` | A CRIT number and a Break bar filling | | `hit`, duck |
| T3c | 11.0-13.0 s | `T3-battle` | An ultimate with full VFX (pick the strongest 2 s) | | `big_kill` |
| T4 | 13.0-16.5 s | `T4-summon` (4 s) | A Radiant summon: the burst, then the LEGENDARY! card with the hero's painted portrait (approved hero only) | Summon 150+ heroes | `legendary` fanfare |
| T5 | 16.5-24.5 s | `T5-titan` (14 s) | The Titan: the knuckle-walk arrival over the lava, the worm's-eye view, then a Bedrock Hammer slam or the Heartfire Torrent; cut on the impact | Topple the Titan | the Titan's growl, music peak |
| T6 | 24.5-26.0 s | `T6-night` (5 s) | Hard mode by night: lantern light, a burst of hits | Hard mode by night | |
| T7 | 26.0-28.0 s | `T7-victory` (4 s) | The VICTORY screen with MVP, XP and "New best!" | | `music_victory` sting |
| T8 | 28.0-30.0 s | still: end card | The feature graphic's key art with the wordmark | SIGILBOUND · Play offline. No ads. | sting tail, fade out |

**Pick rules:** only approved heroes and screens in frame; no pink placeholder or debug text; the top HUD must not be
cut off (routed to bugs-gaps on 2026-12-05: re-shoot after that fix); skip frames where a number covers a face.

## Assembly (on the laptop)

1. Run the trailer tour (above). Clips land in `store-shots/<date>/trailer/clips/T2-lair/00000.jpg ...`, with
   `T2-lair.webp` previews and `-strip.jpg` contact strips from `tools/trailer-preview.py`.
2. Pick the in and out frames for each row from the strips (frame = seconds x 30).
3. With ffmpeg (install it with `winget install Gyan.FFmpeg` on the laptop if it isn't there; the owner's OK), turn each
   picked range into a segment, for example T5 from 1.2 s for 8 s:
   `ffmpeg -framerate 30 -start_number 36 -i T5-titan/%05d.jpg -frames:v 240 -c:v libx264 -pix_fmt yuv420p -crf 16 t5.mp4`
4. Title and end cards: `ffmpeg -loop 1 -i card.png -t 2.5 -r 30 -c:v libx264 -pix_fmt yuv420p t1.mp4` (cards from
   `tools/feature-graphic.py --card`).
5. Join the segments, lay the text and the music:
   `ffmpeg -f concat -i list.txt -i music_titan.ogg -i music_victory.ogg -filter_complex "<drawtext lines, adelay 26000 on the sting, amix, afade out at 29>" -t 30 -c:v libx264 -crf 16 -c:a aac sigilbound-trailer.mp4`
   (or any editor: DaVinci Resolve is free).
6. Watch it at phone size and full screen; send the MP4 to the lead for the owner's GO. The owner uploads it to YouTube.

## Checked on 2026-12-05 (try run, default team)

The tour ran in 314 s on the Radeon 780M and wrote every clip at 30 fps (T2 180, T3 360, T4 120, T5 420, T6 150,
T7 120 frames; about 430 MB). The motion is smooth because game time steps exactly 1/30 s per captured frame. Seen in
the try: the summon pulled an unapproved Legendary (so pass `-Approved` on the real run; the tour retries up to 6
times), the top HUD is cut off in battle clips (bugs-gaps), and the enemies' pink outline look (effects lane).
