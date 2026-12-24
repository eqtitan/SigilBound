#if !SB_STORE
// The lock on the Admin menu (once called Developer tools; tester builds only; the Play Store build, SB_STORE, doesn't compile this file:
// StoreBuildTests). Owner decision tester-tools-262: every tester gets quick feedback; the cheats and the -sbDev launch
// flags work only after the owner's code has been entered on that device.
//   - The repo holds a salt and a one-way hash (DevToolsCode.cs), never the code. tools/dev-code/make-code.mjs makes both.
//   - Unlocking keeps a token on the device: the derived key, masked with the device's id. It can't be made without the code,
//     so editing the stored value, or copying it to another device, doesn't unlock anything.
//   - Every cheat goes through DevTools.Use(...), which refuses while locked and remembers what was used, so a feedback
//     report from that session says so in its State line.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Sigilbound.Core
{
    public sealed class DevLock
    {
        readonly byte[] _salt, _check; readonly int _iterations;
        public DevLock(byte[] salt, int iterations, byte[] check) { _salt = salt; _iterations = iterations; _check = check; }

        // How a typed code is read: capitals, extra spaces and other separators (a phone keyboard adds them) don't matter.
        public static string Normal(string typed)
        {
            var sb = new StringBuilder(); bool gap = false;
            foreach (char raw in typed ?? "")
            {
                char c = char.ToLowerInvariant(raw);
                if (c >= 'a' && c <= 'z') { if (gap && sb.Length > 0) sb.Append(' '); gap = false; sb.Append(c); }
                else gap = true;
            }
            return sb.ToString();
        }

        // The device's token for a typed code, or null when the code is wrong. Slow on purpose (about a second on a phone):
        // call it off the main thread.
        public string Unlock(string typed, string device)
        {
            var code = Normal(typed);
            if (code.Length == 0) return null;
            var key = Pbkdf2(Encoding.UTF8.GetBytes(code), _salt, _iterations);
            return Good(key) ? Convert.ToBase64String(Mask(key, device)) : null;
        }

        // Does a stored token unlock this device? Fast (one hash), so it runs at every start.
        public bool Opens(string token, string device)
        {
            if (string.IsNullOrEmpty(token)) return false;
            byte[] key;
            try { key = Convert.FromBase64String(token); } catch (FormatException) { return false; }
            return key.Length == 32 && Good(Mask(key, device));
        }

        bool Good(byte[] key)
        {
            var h = Sha(key); int diff = h.Length ^ _check.Length;
            for (int i = 0; i < h.Length && i < _check.Length; i++) diff |= h[i] ^ _check[i];
            return diff == 0;
        }

        byte[] Mask(byte[] key, string device)
        {
            var id = Encoding.UTF8.GetBytes(device ?? ""); var m = new byte[_salt.Length + id.Length];
            Buffer.BlockCopy(_salt, 0, m, 0, _salt.Length); Buffer.BlockCopy(id, 0, m, _salt.Length, id.Length);
            var pad = Sha(m); var r = new byte[key.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (byte)(key[i] ^ pad[i]);
            return r;
        }

        public static byte[] Sha(byte[] data) { using (var h = new SHA256Managed()) return h.ComputeHash(data); }

        // PBKDF2-HMAC-SHA256, one 32-byte block. Written out because Rfc2898DeriveBytes finds its hash class by name, which
        // Android's code stripping can remove (the same trap as L417); DevToolsTests compares the two.
        public static byte[] Pbkdf2(byte[] password, byte[] salt, int iterations)
        {
            using (var mac = new HMACSHA256(password))
            {
                var first = new byte[salt.Length + 4]; Buffer.BlockCopy(salt, 0, first, 0, salt.Length); first[salt.Length + 3] = 1;
                var u = mac.ComputeHash(first); var r = (byte[])u.Clone();
                for (int n = 1; n < iterations; n++) { u = mac.ComputeHash(u); for (int i = 0; i < r.Length; i++) r[i] ^= u[i]; }
                return r;
            }
        }
    }

    public static class DevTools
    {
        public static DevLock Lock = new DevLock(Convert.FromBase64String(DevToolsCode.Salt), DevToolsCode.Iterations, Convert.FromBase64String(DevToolsCode.Check));   // tests put their own in
        public static bool Unlocked { get; private set; }

        // Battle options, this session only. All off while locked, so no real or simulated battle changes.
        public static bool God { get; private set; }
        public static bool OneHit { get; private set; }
        public static bool Ready { get; private set; }   // the team's skills never cool down
        public static float Speed { get; private set; } = 1f;

        // Called before every cheat, so the client can keep a copy of the honest save first (AdminBackup). Null in tests and sims.
        public static Action BeforeCheat;

        static readonly List<string> _used = new List<string>();

        // At start (the stored token) and after the right code. False: stays locked.
        public static bool Open(string token, string device) { if (!Lock.Opens(token, device)) return false; Unlocked = true; return true; }

        // Locks again. Running battle options stop; what was used this session stays on record for the reports.
        public static void Close() { Unlocked = false; God = OneHit = Ready = false; Speed = 1f; }

        // Every cheat asks here first: false while locked.
        public static bool Use(string what)
        {
            if (!Unlocked) return false;
            BeforeCheat?.Invoke();
            if (!_used.Contains(what)) _used.Add(what);
            return true;
        }
        public static void SetGod(bool on) { if (!on) God = false; else if (Use("god mode")) God = true; }
        public static void SetOneHit(bool on) { if (!on) OneHit = false; else if (Use("one-hit kills")) OneHit = true; }
        public static void SetReady(bool on) { if (!on) Ready = false; else if (Use("skills always ready")) Ready = true; }
        public static void SetSpeed(float x) { if (!(x > 1f)) Speed = 1f; else if (Use("battle speed")) Speed = Math.Min(5f, x); }

        // "" until a cheat was used in this session.
        public static string Note => _used.Count == 0 ? "" : "CHEATS USED this session (" + string.Join(", ", _used) + ")";
        // The feedback report's State line: the cheats come first, whatever the rest says.
        public static string State(string where) => string.IsNullOrEmpty(where) ? (Note.Length == 0 ? "unknown" : Note) : Note.Length == 0 ? where : Note + " · " + where;

        public static void ResetForTests() { Close(); _used.Clear(); BeforeCheat = null; }
    }

    // The save from before the first cheat, kept beside the real one so it can be put back (as in Hexbound's admin menu).
    // One copy: later cheats never replace it, only putting it back removes it.
    public static class AdminBackup
    {
        public const string Key = SaveStore.MainKey + ".before-admin";
        public static bool Has(ISaveStorage st) => !string.IsNullOrEmpty(st.Get(Key));
        // True when this call made the copy. A game that hasn't started yet has nothing worth keeping.
        public static bool Keep(ISaveStorage st, SaveData s)
        {
            if (s == null || !s.started || Has(st)) return false;
            st.Set(Key, SaveCodec.ToJson(s)); st.Flush();
            return true;
        }
        // The kept save, or null when there is none or it can't be read (it then stays where it is).
        public static SaveData Read(ISaveStorage st) => SaveStore.TryParse(st.Get(Key), out var s, out _) ? s : null;
        public static void Drop(ISaveStorage st) { st.Set(Key, ""); st.Flush(); }
    }

    // "Hold N fingers": fires once when exactly N fingers land together, stay down and stay still. Fingers that arrive one after
    // another (thumbs already on the screen, a hand taking hold of the tablet), a swipe (many phones take a screenshot with a
    // three-finger swipe) or one finger more than asked never fire; everything has to lift before it can fire again.
    public sealed class HoldGesture
    {
        public const float HoldSeconds = 0.6f, LandSeconds = 0.35f, SlopDp = 24f, MaxStep = 0.1f;
        readonly int _fingers; float _since, _held; bool _spent;
        public HoldGesture(int fingers) { _fingers = fingers; }

        // count: fingers down now; movedDp: the farthest any of them is from where it landed; dt: real seconds since the last call.
        public bool Step(int count, float movedDp, float dt)
        {
            dt = Math.Min(dt, MaxStep);   // one slow frame can't turn a tap into a hold
            if (count <= 0) { _since = _held = 0f; _spent = false; return false; }
            if (_spent) return false;
            if (count > _fingers || movedDp > SlopDp || (count < _fingers && (_held > 0f || _since > LandSeconds))) { _spent = true; return false; }
            if (count < _fingers) { _since += dt; return false; }
            if (_held <= 0f && _since > LandSeconds) { _spent = true; return false; }
            _held += Math.Max(dt, 1e-4f);
            if (_held < HoldSeconds) return false;
            _spent = true; return true;
        }
    }
}
#endif
