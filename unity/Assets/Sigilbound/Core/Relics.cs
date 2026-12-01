// Hell's Puzzle (docs/sigilbound/art/HELLS_PUZZLE.md, owner decisions 2026-11-29): a unique relic, one per account,
// given once to every save in the tester build (the GitHub APK and the Windows build; never the Play Store build,
// SB_STORE) as a thank-you for testing. It can't be duplicated, sold or released: it is not a piece of gear in the
// bag, only a flag on the save and the uid of the hero holding it (SaveData.puzzleOwned / puzzleHolder).
//
// Integration (least invasive): its own account-wide relic slot next to the four gear slots, not a fifth gear slot.
// Gear is a bag of GearSave items with web-game JSON, set bonuses, auto-equip, selling and gear scores; the puzzle has
// none of that, so it stays out of all of it and the web save layout is untouched (the optional "relics" key is
// written only once owned, and the web game keeps keys it doesn't know). Any hero can hold it; moving it to another
// hero takes it off the first (one holder at most). A released holder drops it back into the slot.
//
// The battle rule lives in Battle.Hit (deterministic, no RNG): once per battle the holder's first own hit that lands on
// a living boss or the Titan adds PuzzleBossPct of the boss's max HP (PuzzleTitanPct of the Titan's), then the holder
// pays PuzzleCost of their CURRENT HP, which never kills (at least 1 HP is left).
using System;
using System.Linq;

namespace Sigilbound.Core
{
    public static class Relics
    {
        public const string PuzzleId = "hells_puzzle";
        public const string PuzzleName = "Hell's Puzzle";
        public const double PuzzleBossPct = 0.15;   // of a boss's max HP
        public const double PuzzleTitanPct = 0.05;  // of the Titan's max HP (TitanMaxHp)
        public const double PuzzleCost = 0.30;      // of the holder's current HP, never lethal
        public const int PuzzleTitanOpens = 2;      // opens on the first two qualifying hits of a Titan fight; the price is paid once
        public const string PuzzleLine = "Open me… and owe me.";
        public const string PuzzleBlurb = "Once per battle, your next boss hit deals +15% of its max HP, then costs 30% of your current HP (never fatal). On the Titan: twice, +5% each, paid once.";
        public const string ThanksTitle = "Thank you for testing";

        // The Titan can't be killed: its unit carries a placeholder HP (99,999,999). Its real "max HP" is the one its
        // health bar shows: the top reward tier (TitanSpec.Health), so the puzzle's 5% stays inside the reward scale.
        public static long TitanMaxHp => GameData.TitanTiers[GameData.TitanTiers.Length - 1].Dmg;

        // The bonus damage the puzzle adds on this target (0 = not a boss or the Titan).
        public static int PuzzleBonus(Unit target)
        {
            if (target == null) return 0;
            if (target.Titan) return Math.Max(1, Js.RoundInt(TitanMaxHp * PuzzleTitanPct));
            if (target.Boss) return Math.Max(1, Js.RoundInt(target.MaxHp * PuzzleBossPct));
            return 0;
        }

        // The holder's price: 30% of the current HP, rounded down, never the last point.
        public static int PuzzlePrice(int currentHp) => currentHp <= 1 ? 0 : Math.Min(currentHp - 1, (int)Math.Floor(currentHp * PuzzleCost));
    }

    public sealed partial class Game
    {
        public bool PuzzleOwned => S.puzzleOwned;
        // The hero holding the puzzle, or null (in the slot, or the holder is gone).
        public HeroSave PuzzleHolder => S.puzzleOwned && S.puzzleHolder != 0 ? HeroByUid(S.puzzleHolder) : null;
        public bool HoldsPuzzle(HeroSave h) => h != null && S.puzzleOwned && S.puzzleHolder == h.uid && S.heroes.Contains(h);

        // Gives the puzzle to this hero (off whoever had it). False if it isn't owned or the hero isn't in the roster.
        public bool EquipPuzzle(HeroSave h)
        {
            if (!S.puzzleOwned || h == null || !S.heroes.Contains(h)) return false;
            S.puzzleHolder = h.uid;
            return true;
        }
        public void UnequipPuzzle() { S.puzzleHolder = 0; }

        // Load-time repair: a holder that isn't in the roster (released, or a damaged save) puts it back in the slot,
        // and a holder without ownership is cleared.
        public static void FixPuzzle(SaveData s)
        {
            if (s == null) return;
            if (!s.puzzleOwned || (s.puzzleHolder != 0 && !s.heroes.Any(h => h.uid == s.puzzleHolder))) s.puzzleHolder = 0;
        }

#if !SB_STORE
        // Tester builds only (never compiled with SB_STORE; StoreBuildTests checks it): grants the puzzle once to a save
        // that doesn't have it yet. True when it was granted now (the caller saves and shows the thank-you pop-up).
        // Granting again is impossible: ownership is a flag, never a second item.
        public bool GrantTesterGift()
        {
            if (S.puzzleOwned) return false;
            S.puzzleOwned = true; S.puzzleHolder = 0; S.puzzleThanked = false;
            return true;
        }
#endif
    }
}
