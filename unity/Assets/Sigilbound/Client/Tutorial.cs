// First-time tutorial (release prep): a short guided first session for NEW saves only. It points at the
// Summon tab, then Heroes, then the Campaign, explains the battle screen (turn order, skills, Auto,
// speed) and the rewards. Skippable at any time and never shown again. Its state lives in PlayerPrefs
// (sb.tutorial), not the save, so saves stay identical to the web version's.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Tutorial
    {
        // 0 = not running (finished, skipped or an existing player). 1.. = the current step.
        public static int Step
        {
            get => PlayerPrefs.GetInt("sb.tutorial", 0);
            set { PlayerPrefs.SetInt("sb.tutorial", value); PlayerPrefs.Save(); }
        }
        public static bool Active => Step > 0;
        // Its coach panel is (or is about to be) on screen: other pop-ups wait (Core/PopupQueue). Step 9 is the
        // free play in the first battle, with no panel.
        public static bool Blocking => Active && Step != 9;
        public static void Start() { if (!PlayerPrefs.HasKey("sb.tutorialDone")) Step = 1; }
        public static void Finish() { Step = 0; PlayerPrefs.SetInt("sb.tutorialDone", 1); PlayerPrefs.Save(); }

        static int _heroCount = -1; static bool _sawBattle;

        // The hero page's Train row, in screen pixels (it lives inside a scroll view), and the frame it was drawn on: step 4
        // rings it so a new player spends the starting gold on levels (FTUE_AND_PACING.md change A).
        static Rect _trainRect; static int _trainFrame = -10, _trainHero, _trainLevelAt = -1;
        static bool _trainVisible;
        public static void NoteTrain(Rect guiRect, int heroUid, bool visible)
        {
            if (!Active) return;
            _trainVisible = visible;
            if (heroUid != _trainHero) _trainLevelAt = -1;
            _trainRect = guiRect; _trainFrame = Time.frameCount; _trainHero = heroUid;
        }
        static Rect TrainRect()
        {
            if (Time.frameCount - _trainFrame > 2 || !_trainVisible) return Rect.zero;   // scrolled out of view: the page brings it back
            return _trainRect;
        }

        // Menus: called from App.OnGUI after the screen and nav are drawn (not under a modal).
        public static void Draw(App app, float navTop)
        {
            if (Quiet(app)) return;
            var G = app.G; int heroes = G.S.heroes.Count;
            Rect Nav(int i) => App.NavCell(i, navTop); // the same cells the nav draws
            var sc = Ui.SafeContent(8);
            bool home = app.Screen == ScreenId.Home && App.HomeLane.width > 0;
            float laneTop = app.TopBarBottom + 8;
            var lane = home ? App.HomeLane : new Rect(sc.x + 4, laneTop, sc.width - 8, navTop - 8 - laneTop);
            switch (Step)
            {
                case 1:
                    if (app.Screen == ScreenId.Summon) { Step = 2; _heroCount = heroes; break; }
                    Coach("Summon heroes", "Your first team is ready. Shards call new heroes: tap Summon below.", Nav(3), lane, false); break;
                case 2:
                    if (_heroCount < 0) _heroCount = heroes;
                    if (heroes > _heroCount || app.Screen != ScreenId.Summon) { Step = 3; break; }
                    Coach("Call a hero", "Press a gold Summon button to spend a shard. Rarer shards call rarer heroes.", Rect.zero, lane, false); break;   // no Next: a summon, or leaving the page, moves on
                case 3:
                    if (app.Screen == ScreenId.Heroes || app.Screen == ScreenId.Hero) { Step = 4; break; }
                    Coach("Your heroes", "Tap Heroes to see everyone you have.", Nav(2), lane, false); break;
                case 4:
                {
                    if (app.Screen != ScreenId.Heroes && app.Screen != ScreenId.Hero) { Step = 5; break; }
                    // On a hero's page: ring Train until a level is bought (gold buys levels: the 5,000 starting gold).
                    var train = app.Screen == ScreenId.Hero ? TrainRect() : Rect.zero;
                    var th = G.HeroByUid(_trainHero);
                    if (train.width > 0 && th != null)
                    {
                        if (_trainLevelAt < 0) _trainLevelAt = th.level;
                        if (th.level > _trainLevelAt) { Step = 5; _trainLevelAt = -1; break; }
                        Coach("Level up", "Gold buys levels: tap Train. Your starting gold is enough for several levels.", train, lane, true);
                    }
                    else Coach("Team and levels", "Tap a hero to train it with gold and equip gear. Up to four heroes fight as your team; new summons fill an empty slot.", Rect.zero, lane, true);
                    break;
                }
                case 5:
                    if (app.Screen == ScreenId.Campaign || app.Screen == ScreenId.Prep || app.Screen == ScreenId.Battle) { Step = 6; break; }
                    // The shortest way: Home, Continue, Battle.
                    if (app.Screen == ScreenId.Home && App.HomeCta.width > 0) Coach("To battle", "Press Continue to start your first battle.", App.HomeCta, new Rect(lane.x, lane.y, App.HomeCta.xMax - lane.x, lane.height), false);
                    else if (app.Screen == ScreenId.Modes) Coach("To battle", "Tap Campaign to start the first stage.", Rect.zero, lane, false);
                    else Coach("To battle", "Tap Home, then Continue, to start your first battle.", Nav(0), lane, false);
                    break;
                case 6: case 7: case 8: case 9:
                    if (app.Screen == ScreenId.Battle) _sawBattle = true;
                    else if (_sawBattle) { Step = 10; break; }
                    if (Step != 6) break;
                    if (app.Screen == ScreenId.Prep && App.PrepCta.width > 0) Coach("Your team", "This is your team. Press Battle.", App.PrepCta, lane, false);
                    else if (app.Screen == ScreenId.Campaign) Coach("Start a stage", "Tap the first place on the map, then Team beside its first stage.", Rect.zero, lane, false);
                    else if (app.Screen != ScreenId.Battle) Coach("To battle", "Tap Home, then Continue, to start your first battle.", Nav(0), lane, false);
                    break;
                case 10:
                    Coach("Rewards", "Wins give gold, shards and hero XP. Claim daily quests and logins on Home, and try the Trials when you're stronger. Have fun!", Rect.zero, lane, true, "Done"); break;
                default: Finish(); break;
            }
        }

        // Battle: called at the end of the battle HUD. Three short pointers, then it lets you play. They show only while the
        // fight waits for the player (their hero's turn, not on Auto), above the skill buttons on the right, where the
        // ground is empty: never over a hero, a foe or an attack.
        static bool _skillsShown;
        public static void DrawBattle(App app)
        {
            if (Quiet(app) || Step < 6 || Step > 9) return;
            if (!_sawBattle) _skillsShown = false;
            _sawBattle = true;
            if (Step == 9) return; // playing: the tutorial resumes on the results screen
            var skills = BattleController.HudSkills;
            if (skills.width <= 0)
            {
                if (Step == 7 && _skillsShown && Event.current.type == EventType.Repaint) Step = 8;   // a skill was used: that step is learned
                return;
            }
            var safe = Ui.Safe; bool wide = Ui.Landscape;
            float right = Mathf.Min(Ui.W - 8, safe.xMax - 8), left = Mathf.Max(8, safe.x + 8), top = safe.y + 66;
            float w = wide ? Mathf.Min(UiLayout.CoachTargetW, right - left) : right - left;
            var lane = new Rect(right - w, top, w, BattleController.HudFoot - 8 - top);
            switch (Step)
            {
                // The rings use the rects the HUD drew this frame (BattleController.Hud*), so they land on the controls.
                case 6: Coach("Turn order", "The glowing ring under a hero shows whose turn it is. Each bar's thin gold strip fills toward their next turn; faster heroes act more often.", BattleController.HudTurns, lane, true, beside: false); break;
                case 7: _skillsShown = true; Coach("Skills", "Pick a skill, then tap a foe. Strong skills need a few turns to recharge.", skills, lane, true); break;
                case 8: Coach("Auto and speed", "Auto plays your turns for you; the speed button runs the fight at 2x or 3x.", BattleController.HudAutoSpeed, lane, true, beside: false); break;
            }
        }

        // True when nothing is drawn. The card's shield (Ui.Shield) is lifted first, and set again by Coach if it draws.
        static bool Quiet(App app)
        {
            bool quiet = !Active || app.ModalOpen;
            if (quiet || Event.current.type == EventType.Repaint) Ui.Shield = null;
            return quiet;
        }

        // The coach's card (words, Next/Done and Skip) and, when target isn't empty, a pulsing ring and arrow on it. The card
        // stands next to the target (beside), or at the foot of the lane (Core/UiLayout.Coach).
        static void Coach(string title, string text, Rect target, Rect lane, bool next, string nextLabel = "Next", bool beside = true)
        {
            if (target.width > 0)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                var ring = new Rect(target.x - 4, target.y - 4, target.width + 8, target.height + 8);
                var c = new Color(1f, 0.82f, 0.35f, 0.35f + 0.45f * pulse);
                Ui.Round(ring, new Color(0, 0, 0, 0), c, 12);
                Ui.Round(new Rect(ring.x - 2, ring.y - 2, ring.width + 4, ring.height + 4), new Color(c.r, c.g, c.b, 0.10f * pulse), new Color(c.r, c.g, c.b, c.a * 0.7f), 14);
                Ui.Round(new Rect(ring.x - 5, ring.y - 5, ring.width + 10, ring.height + 10), new Color(0, 0, 0, 0), new Color(c.r, c.g, c.b, c.a * 0.4f), 16);
                bool below = target.center.y < Ui.H * 0.5f;
                float ay = below ? ring.yMax + 8 + pulse * 6 : ring.y - 40 - pulse * 6;
                // A drawn arrow (no glyph: fonts on the owner's devices lacked them), turned to point at the target.
                var keep = GUI.matrix;
                // A double chevron on a dark disc, 32 units, bouncing toward the target: a single small chevron inside the panel header
                // read as an expand caret (reviewer, proof 47526139615).
                var ar = new Rect(target.center.x - 16, ay, 32, 32);
                Ui.Dot(new Rect(ar.x - 3, ar.y - 3, ar.width + 6, ar.height + 6), new Color(0.05f, 0.04f, 0.08f, 0.85f), new Color(1f, 0.82f, 0.35f, 0.8f));
                // GUIUtility.RotateAroundPivot uses the pivot without the UI scale, so the arrow turned about the wrong point and was
                // never seen (reviewer, proof 47517609236): turn about the pivot where it really is on screen.
                var pv = (Vector3)keep.MultiplyPoint3x4(ar.center);
                GUI.matrix = Matrix4x4.TRS(pv, Quaternion.Euler(0, 0, below ? 0 : 180), Vector3.one) * Matrix4x4.TRS(-pv, Quaternion.identity, Vector3.one) * keep;
                Icons.Draw(new Rect(ar.x + 4, ar.y + 4, ar.width - 8, ar.height - 8), Icon.Climb, Palette.Gold);   // two chevrons, pointing up; turned 180 to point down
                GUI.matrix = keep;
            }
            // As tall as its words (long steps wrapped into the buttons: UI/UX review #26); 48 dp buttons.
            bool aim = beside && target.width > 0, last = Step >= 10;
            text = Loc.Show(text);
            float tap = Mathf.Max(44, Ui.Tap), oneLine = Ui.Label(14).CalcSize(new GUIContent(text)).x + 2;
            float w = UiLayout.CoachW(lane.width, aim, oneLine, next), tw = UiLayout.CoachTextW(w, next);
            float textH = Mathf.Ceil(Ui.Label(14, null, FontStyle.Normal, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(text), tw));
            float h = UiLayout.CoachH(w, textH, tap, next);
            var r = Ui.ToRect(UiLayout.Coach(Ui.ToBox(lane), aim ? Ui.ToBox(target) : default, w, h));
            if (Event.current.type == EventType.Repaint) Ui.Shield = Ui.ToPixels(r);
            bool wasTop = Ui.OnTop, was = GUI.enabled;
            Ui.OnTop = true; GUI.enabled = true;
            try
            {
                Ui.Solid(r);
                Ui.Row(r, new Color(0.06f, 0.05f, 0.09f, 0.97f), Palette.Gold);
                Ui.Text(new Rect(r.x + 16, r.y + 11, r.width - 32 - 100, 24), title, 16, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                Ui.Text(new Rect(r.x + 16, r.y + 36, tw, textH + 2), text, 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                if (!last)
                {
                    var skip = new Rect(r.xMax - 16 - 96, r.y + 1, 96, 44);
                    Ui.Text(new Rect(skip.x, r.y + 11, skip.width, 24), "Skip tutorial", 12, Palette.Hex("#c9bda6"), FontStyle.Bold, TextAnchor.MiddleRight);
                    if (Ui.Button(skip, "", Ui.Kind.Ghost)) Finish();
                }
                if (next && Ui.Button(new Rect(r.xMax - 14 - UiLayout.CoachNextW, r.yMax - tap - 11, UiLayout.CoachNextW, tap), nextLabel, Ui.Kind.Primary, 14)) { if (last) Finish(); else Step = Step + 1; }
            }
            finally { GUI.enabled = was; Ui.OnTop = wasTop; }
        }
    }
}
