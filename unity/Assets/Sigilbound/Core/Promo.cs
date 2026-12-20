// Promo codes, exactly as in public/game/modes.js: codes are stored only as a fingerprint
// (promoHash), and each can be redeemed once per save (fingerprints go in modes.codes, which
// travels with save codes, so a code used on the web can't be used again in the app). Tester-only
// reusable codes (Entry.Reusable, never in the store build) grant every time and are never recorded.
using System.Collections.Generic;
using System.Text;

namespace Sigilbound.Core
{
    public enum PromoResult { Redeemed, Empty, Invalid, AlreadyUsed }

    public static class Promo
    {
        // Reusable: granted on every redeem and never recorded in modes.codes (tester-only codes); otherwise once per save.
        public sealed class Entry { public Reward Reward; public string Label; public bool Reusable; }

        // To add one: put its fingerprint (Promo.Hash("YOUR-CODE")) and reward here AND in modes.js.
        // Tester-only reusable codes are the exception: they go here only, inside #if !SB_STORE, and are deliberately
        // NOT in public/game/modes.js, because the web build is public (and the Play Store build doesn't compile them).
        public static readonly Dictionary<string, Entry> Codes = new Dictionary<string, Entry>
        {
            ["1qestrz-ml0zya"] = new Entry { Reward = new Reward { Radiant = 5 }, Label = "Welcome gift" },
#if !SB_STORE
            ["rg7l66-gglzao"] = new Entry { Reward = new Reward { Tome = 100 }, Reusable = true, Label = "Tester Skill Tomes" },
#endif
        };

        // promoHash(): upper-cased, letters and digits only, then two 32-bit FNV-style mixes in base 36.
        public static string Hash(string code)
        {
            var sb = new StringBuilder();
            foreach (char ch in (code ?? "").Trim().ToUpperInvariant()) if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            uint a = 0x811c9dc5, b = 0x01000193;
            unchecked
            {
                foreach (char c in sb.ToString())
                {
                    a ^= c; a *= 16777619u;
                    b = (b ^ c) * 2246822519u; b = (b << 13) | (b >> 19);
                }
            }
            return Js.Base36(a) + "-" + Js.Base36(b);
        }

        public static PromoResult Redeem(Game g, string code, out Entry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(code)) return PromoResult.Empty;
            return RedeemKey(g, Hash(code), out entry);
        }

        // Redeem by fingerprint (Redeem hashes the typed code first); tests use it so no plain code is ever written down.
        internal static PromoResult RedeemKey(Game g, string key, out Entry entry)
        {
            var M = g.EnsureModes();
            if (!Codes.TryGetValue(key, out entry)) return PromoResult.Invalid;
            if (entry.Reusable) { g.Grant(entry.Reward); return PromoResult.Redeemed; }
            if (M.codes.Contains(key)) return PromoResult.AlreadyUsed;
            M.codes.Add(key);
            g.Grant(entry.Reward);
            return PromoResult.Redeemed;
        }
    }
}
