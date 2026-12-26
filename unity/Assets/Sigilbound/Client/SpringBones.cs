// Spring bones at runtime (character TD pilot 2026-11-28; physics standard, docs/sigilbound/art/PHYSICS.md): capes,
// skirts, robes, coat tails, tails, hair, ears and flaps that swing and slide off the body instead of being glued to it.
// The chains are nodes sb_<chain>_<bone> in the hero's GLB (added by blenderforge/physics_rig.py or the pilot's
// spring_rig.py; the last node of each chain is its tip; the chain number gives its kind, Core/Rig/RigChains.cs).
// Each kind runs its own solver (Core/SpringSolver.cs, after UniVRM's VRMSpringBone, MIT) with its own settings
// (Core/Kit/SpringRigs.cs) against its own groups of the hero's body colliders (Client/BodyPhysics.cs, the library's
// physics standard Core/Rig/RigPhysics.cs; groups and kinds Core/Rig/RigChains.cs): a skirt meets the hips and legs,
// hair the head, neck, chest and upper arms.
// Runs after the clip, RigExtras and DigitigradeLegs (execution order), in the model holder's own space, so the
// battle's moves, scale and camera never feed into the cloth and the result matches the offline previews.
// Low quality, or more simulated joints in the battle than ChainKinds.BattleBudget: kinematic (no swing, the cloth
// still pushed out of the body), a handful of capsule tests.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(200)]
    public sealed class SpringBones : MonoBehaviour
    {
        sealed class Group
        {
            public ChainKind Kind; public SpringSolver Solver;
            public Transform[] Joints, Anchors, Tails; public int[] ChainStart; public string[] ChainName; public SQuat[] ARot; public SVec[] APos;
            public int[] Shape; public float[] R;          // body shapes this kind collides with (radius override or <= 0)
            public Transform[,] Extra; public float[] ExtraR; // optional foot capsules / hip sphere (SpringRig.FootR, HipR)
            public SCapsule[] Caps; public bool Ground;
            public Transform Pelvis;   // fed to the solver for SpringRig.UnderAlong
            // SpringRig.ArmYield: forearm and hand capsules (A to B) and the blade on the weapon hand, fed to SpringSolver.SetSweepers
            public Transform[] SweepA, SweepB; public float[] SweepR; public Transform Blade; public Vector3 BladeTip; public SCapsule[] SweepCaps;
            public Transform[] Legs;   // pelvis, then hip, knee, ankle left and right (a gown that holds the legs, SpringRig.HoldThighR)
        }

        Transform _space;
        BodyPhysics _body;
        // a death or defeat clip is playing (HeroModel.SetCurrent): solvers lay a LayFlat fan at once when he is on his back (L364)
        public void SetLying(bool on) { foreach (var g in _groups) g.Solver.Lying = on; }
        // the hero stands on a menu, not in a battle (CharacterView.OnMenu): SpringRig.MenuPose fans take their menu pose
        public void SetMenu(bool on) { foreach (var g in _groups) g.Solver.SetMenu(on); }
        // a strike or ultimate clip was started (HeroModel.SetCurrent). HeroModel only hears of the clips it starts, so the flag used to
        // outlast the clip until the next Play: her wings stayed shut through the idle queued after an ult (0.67 s, real build
        // 50746133902, L367 pass 18). It now ends when the rig's current clip is no longer the one that was playing when it was set.
        public void SetStriking(bool on) { _striking = on; _strikeClip = null; if (!on) foreach (var g in _groups) g.Solver.Striking = false; }
        bool _striking, _rigLooked; string _strikeClip; HumanoidRig _rig;
        // forearm, hand and blade radii for SpringRig.ArmYield (metres); the pommel end of the blade as a share of hand-to-tip, behind the hand
        public const float SweepArmR = 0.045f, SweepHandR = 0.05f, SweepBladeR = 0.03f, BladePommel = -0.18f;
        bool StrikingNow()
        {
            if (!_striking) return false;
            if (!_rigLooked) { _rig = GetComponentInParent<HumanoidRig>(); if (_rig == null) _rig = GetComponentInChildren<HumanoidRig>(true); _rigLooked = true; }
            string cur = _rig != null ? _rig.Current : null;
            if (cur == null) return true;
            if (_strikeClip == null) _strikeClip = cur; else if (cur != _strikeClip) _striking = false;
            return _striking;
        }
        // the solver steps of the last frame and its game time, for the tour's SBPOSE line: steps=4 at dt over 4/60 s means the
        // chains dropped time (SpringSolver.MaxSteps), steps=1 after a long frame a reset (ResetDt); a capture must show neither (L042)
        public string StepState() { foreach (var g in _groups) return string.Format(System.Globalization.CultureInfo.InvariantCulture, "steps={0} dt={1:0.000}", g.Solver.StepsTaken, _lastDt); return ""; }
        public string LayStates() { var s = ""; foreach (var g in _groups) { var l = g.Solver.LayState; if (l.Length > 0) s += (s.Length > 0 ? "," : "") + l; } return s; }
        readonly List<Group> _groups = new List<Group>();
        int _joints;
        bool _counted;
        // the holder's world pose last frame, for world inertia (SpringRig.Inertia, SpringSolver.Carry; GEAR_PHYSICS.md 5)
        Vector3 _lastPos; Quaternion _lastRot; float _lastScale; bool _haveLast;
        Transform[] _nodes = new Transform[0];   // every simulated sb_ node: the chain roots' children, tips included (LowestNodeY)

        static int s_active;   // simulated joints of all enabled SpringBones (battle budget)
        public static int ActiveJoints => s_active;
        public int Joints => _joints;
        // Joints that count toward ChainKinds.MaxJointsPerHero: all but Hell's Puzzle's hang chain (owner decision 2026-11-29).
        public int HeroLimitJoints { get; private set; }
        public bool Kinematic { get; private set; }
        // Fixed solver steps run since Init, all kinds summed (0 while kinematic): the screenshot tour's proof that a cape
        // really simulated between two frames (ShotsMode SBCAPE lines).
        public long StepsRun { get; private set; }
        // Screenshot tour diagnosis (SBSPRING, GEAR_PHYSICS.md 7): while set, every chain is drawn at its animated rest (the clip
        // alone, no swing, no colliders) - the solver keeps running underneath, so clearing it resumes the same motion.
        public bool Frozen { get; set; }
        float _lastDt;
        public static System.Func<bool> LowQuality = () => Quality.I != null && Quality.I.Tier == 0;

        // Lowest world height of the simulated chain nodes, tips included; the roots (sb_<k>_0) ride on the body, which
        // Death01 sinks ~10 cm into the floor (screenshot tour SBCAPE low=: a cape under the floor, L043).
        public float LowestNodeY()
        {
            float lo = float.PositiveInfinity;
            foreach (var t in _nodes) if (t != null && t.position.y < lo) lo = t.position.y;
            return lo;
        }

        // Every simulated node's height above floorY and its name (smoke tour SBGEAR nodes=; L253: lying wings looked right in the
        // offline preview and wrong in the game, and the frames alone could not say where the chain was)
        public string NodeHeights(float floorY)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var n in _nodes) { if (n == null) continue; if (sb.Length > 0) sb.Append(','); sb.Append(n.name).Append(':').Append((n.position.y - floorY).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }

        // Every soft-wing rib now: its name, how far its line from root to tip points up (degrees), and whether the body pushed any of
        // its joints in the last step (the page capture's SBWING lines, L507: a frame shows a hanging sail but not what moved it)
        public void WingRibs(List<(string rib, float up, bool hit)> into)
        {
            into.Clear();
            foreach (var g in _groups)
            {
                if (g.Kind != ChainKind.SoftWings) continue;
                for (int c = 0; c < g.ChainStart.Length; c++)
                {
                    int a = g.ChainStart[c], b = c + 1 < g.ChainStart.Length ? g.ChainStart[c + 1] : g.Joints.Length; bool hit = false;
                    for (int i = a; i < b; i++) hit |= (g.Solver.Hit[i] & SpringSolver.HitBody) != 0;
                    var d = g.Solver.Tail(b - 1) - g.Solver.Head(a);
                    into.Add((g.ChainName[c], Mathf.Asin(Mathf.Clamp(d.Y / Mathf.Max(1e-5f, d.Length), -1f, 1f)) * Mathf.Rad2Deg, hit));
                }
            }
        }

        public static bool Needed(Transform root) => FirstChainRoot(root) != null;
        static Transform FirstChainRoot(Transform t)
        {
            if (t.name.StartsWith("sb_") && t.name.EndsWith("_0")) return t;
            foreach (Transform c in t) { var f = FirstChainRoot(c); if (f != null) return f; }
            return null;
        }

        static bool Parse(string n, out int chain, out int bone)
        {
            chain = bone = -1;
            if (!n.StartsWith("sb_")) return false;
            var p = n.Split('_');
            return p.Length == 3 && int.TryParse(p[1], out chain) && int.TryParse(p[2], out bone);
        }

        // model: the holder the GLB was instantiated under (unscaled glTF space = the previews' space).
        // body: the hero's body collider set (made here if the caller has none).
        // Core/GearMounts: the gear mount sockets for the hero's body archetype, made once under their bones (an existing one
        // is kept as it is: hand-tuned).
        public static GearArchetype ArchetypeOf(Transform model, string heroId)
        {
            var prof = RigProfiles.Of(heroId);
            bool tail = false; foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (GearMounts.IsTailChain(t.name)) { tail = true; break; }
            Transform ul = BodyShaper.Find(model, "upperarm_l"), ur = BodyShaper.Find(model, "upperarm_r"), hd = BodyShaper.Find(model, "Head");
            float span = ul != null && ur != null ? Vector3.Distance(model.InverseTransformPoint(ul.position), model.InverseTransformPoint(ur.position)) : 0f;
            float headY = hd != null ? model.InverseTransformPoint(hd.position).y : 0f;
            return GearMounts.ArchetypeOf(prof != null && prof.Skeleton == SkeletonKind.Brute, tail, span, headY);
        }

        public static void MakeMounts(Transform model, string heroId)
        {
            var arch = ArchetypeOf(model, heroId);
            foreach (var s0 in GearMounts.All)
            {
                var s = GearMounts.For(s0, arch);
                string bn = GearMounts.BoneOf(s, n => BodyShaper.Find(model, n) != null);
                if (bn == null) continue;
                var bone = BodyShaper.Find(model, bn);
                if (bone.Find(s.Name) != null) continue;
                var m = new GameObject(s.Name).transform; m.SetParent(bone, false);
                // offsets are glTF axes; glTFast mirrors glTF x into Unity (-x), so x and the turns about y and z change sign
                m.localPosition = bone.InverseTransformVector(model.TransformVector(new Vector3(-s.X, s.Y, s.Z)));
                m.rotation = model.rotation * Quaternion.Euler(s.RotX, 0f, -s.RotZ);
            }
        }

        public void Init(Transform model, string heroId, BodyPhysics body = null)
        {
            _space = model;
            MakeMounts(model, heroId);
            _body = body != null ? body : GetComponent<BodyPhysics>();
            if (_body == null) { _body = gameObject.AddComponent<BodyPhysics>(); _body.Init(model, RigProfiles.Legacy(heroId)); }
            var chains = new SortedDictionary<int, SortedDictionary<int, Transform>>();
            var nodes = new List<Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (Parse(t.name, out int c, out int b)) { if (!chains.TryGetValue(c, out var d)) chains[c] = d = new SortedDictionary<int, Transform>(); d[b] = t; if (b > 0) nodes.Add(t); }
            _nodes = nodes.ToArray();
            // Grouped by kind; Hell's Puzzle's hang chain (sb_66, Client/HellsPuzzle.cs) is a group of its own with its own settings.
            var byKind = new SortedDictionary<int, List<List<Transform>>>();
            foreach (var kv in chains)
            {
                int k = (int)ChainKinds.Of(kv.Key) * 2 + (kv.Key == ChainKinds.PuzzleChain ? 1 : 0);
                if (!byKind.TryGetValue(k, out var l)) byKind[k] = l = new List<List<Transform>>();
                l.Add(new List<Transform>(kv.Value.Values));
            }
            Count(false); _groups.Clear(); _joints = 0;
            int heroJoints = 0;
            foreach (var kv in chains) if (ChainKinds.CountsTowardHeroLimit(kv.Key)) heroJoints += kv.Value.Count - 1;
            HeroLimitJoints = heroJoints;
            foreach (var kv in byKind) _groups.Add(MakeGroup(model, heroId, (ChainKind)(kv.Key / 2), kv.Value, kv.Key % 2 == 1 ? SpringRigs.HellsPuzzle : null));
            if (_groups.Exists(x => x.Solver.Rig.TailR > 0f))   // SpringRig.TailR: the tail moves first, so the cloth meets this frame's tail
            {
                var tl = _groups.FindAll(x => x.Kind == ChainKind.Tail); _groups.RemoveAll(x => x.Kind == ChainKind.Tail); _groups.InsertRange(0, tl);
            }
            if (isActiveAndEnabled) Count(true); // AddComponent ran OnEnable before the chains existed
        }

        Group MakeGroup(Transform model, string heroId, ChainKind kind, List<List<Transform>> chains, SpringRig rigOverride = null)
        {
            var tails = new List<Transform>(); var cstart = new List<int>(); var cname = new List<string>();
            var joints = new List<Transform>(); var parent = new List<int>(); var anchorIdx = new List<int>(); var anchors = new List<Transform>();
            var lpos = new List<SVec>(); var lrot = new List<SQuat>(); var axis = new List<SVec>();
            foreach (var bones in chains)
                for (int s = 0; s < bones.Count - 1; s++) // the last node is the tip
                {
                    var t = bones[s]; tails.Add(bones[s + 1]);
                    if (s == 0) { cstart.Add(joints.Count); cname.Add(t.name.Substring(0, t.name.LastIndexOf('_'))); }
                    if (s == 0)
                    {
                        int ai = anchors.IndexOf(t.parent); if (ai < 0) { anchors.Add(t.parent); ai = anchors.Count - 1; }
                        parent.Add(-1); anchorIdx.Add(ai);
                    }
                    else { parent.Add(joints.Count - 1); anchorIdx.Add(-1); }
                    joints.Add(t); lpos.Add(V(t.localPosition)); lrot.Add(Q(t.localRotation)); axis.Add(V(bones[s + 1].localPosition));
                }
            var rig = rigOverride ?? SpringRigs.Of(heroId, kind);
            var g = new Group { Kind = kind, Joints = joints.ToArray(), Anchors = anchors.ToArray(), Tails = tails.ToArray(), ChainStart = cstart.ToArray(), ChainName = cname.ToArray() };
            g.Solver = new SpringSolver(parent.ToArray(), anchorIdx.ToArray(), lpos.ToArray(), lrot.ToArray(), axis.ToArray(), rig);
            g.ARot = new SQuat[g.Anchors.Length]; g.APos = new SVec[g.Anchors.Length];
            var mask = rig.Mask != 0 ? (BodyGroup)rig.Mask : ChainKinds.Mask(kind);
            var shape = new List<int>(); var rr = new List<float>();
            for (int i = 0; i < _body.Bodies.Count; i++)
            {
                var grp = RigPhysics.Group(_body.Bodies[i].Name);
                if ((grp & mask) == 0) continue;
                float r = grp == BodyGroup.Thighs && rig.ThighR > 0 ? rig.ThighR : grp == BodyGroup.Calves && rig.CalfR > 0 ? rig.CalfR : _body.Bodies[i].R + rig.Inflate;
                shape.Add(i); rr.Add(r);
            }
            g.Shape = shape.ToArray(); g.R = rr.ToArray();
            var ex = new List<(Transform, Transform, float)>();
            foreach (var s in new[] { "l", "r" })
            {
                var fo = BodyShaper.Find(model, "foot_" + s); var ba = BodyShaper.Find(model, "ball_" + s);
                if (fo != null && ba != null && rig.FootR > 0) ex.Add((fo, ba, rig.FootR));
            }
            var pel = BodyShaper.Find(model, "pelvis");
            if (pel != null && rig.HipR > 0) ex.Add((pel, pel, rig.HipR));
            if (rig.TailR > 0f)
            {
                var tb = new List<Transform>(); for (int k = 0; ; k++) { var t = BodyShaper.Find(model, "sb_30_" + k); if (t == null) break; tb.Add(t); }
                for (int k = 0; k + 1 < tb.Count; k++)
                    ex.Add((tb[k], tb[k + 1], rig.TailR * (1f - (1f - SpringRig.TailTaper) * k / Mathf.Max(1, tb.Count - 2))));
            }
            g.Extra = new Transform[ex.Count, 2]; g.ExtraR = new float[ex.Count];
            for (int i = 0; i < ex.Count; i++) { g.Extra[i, 0] = ex[i].Item1; g.Extra[i, 1] = ex[i].Item2; g.ExtraR[i] = ex[i].Item3; }
            if (rig.UnderAlong > 0f) g.Pelvis = pel;
            if (rig.ArmYield > 0f)
            {
                var sa = new List<Transform>(); var sb = new List<Transform>(); var sr = new List<float>();
                foreach (var hs in new[] { "l", "r" })
                {
                    Transform el = BodyShaper.Find(model, "lowerarm_" + hs), wr = BodyShaper.Find(model, "hand_" + hs), fi = BodyShaper.Find(model, "middle_03_" + hs);
                    if (el == null || wr == null) continue;
                    sa.Add(el); sb.Add(wr); sr.Add(SweepArmR);
                    if (fi != null) { sa.Add(wr); sb.Add(fi); sr.Add(SweepHandR); }
                    // the rig gives the tip in glTF axes; the game mirrors x (RigProfiles back gear note)
                    if (hs == "r" && (rig.BladeX != 0f || rig.BladeY != 0f || rig.BladeZ != 0f)) { g.Blade = wr; g.BladeTip = new Vector3(-rig.BladeX, rig.BladeY, rig.BladeZ); }
                }
                g.SweepA = sa.ToArray(); g.SweepB = sb.ToArray(); g.SweepR = sr.ToArray(); g.SweepCaps = new SCapsule[g.SweepA.Length + (g.Blade != null ? 1 : 0)];
            }
            if (g.Solver.HoldsLegs)
            {
                g.Legs = new[] { pel, BodyShaper.Find(model, "thigh_l"), BodyShaper.Find(model, "calf_l"), BodyShaper.Find(model, "foot_l"), BodyShaper.Find(model, "thigh_r"), BodyShaper.Find(model, "calf_r"), BodyShaper.Find(model, "foot_r") };
                foreach (var l in g.Legs) if (l == null) { g.Legs = null; break; }
            }
            g.Ground = (mask & BodyGroup.Ground) != 0;
            g.Caps = new SCapsule[g.Shape.Length + ex.Count + (g.Ground ? 1 : 0)];
            _joints += g.Joints.Length;
            return g;
        }

        void Count(bool on)
        {
            if (on == _counted) return;
            _counted = on; s_active += on ? _joints : -_joints;
        }

        void OnEnable() { _haveLast = false; foreach (var g in _groups) g.Solver.Reset(); Count(true); if (!s_order.Contains(this)) s_order.Add(this); }
        void OnDisable() { Count(false); s_order.Remove(this); }

        void LateUpdate()
        {
            if (_space == null || _groups.Count == 0) return;
            // over the battle budget: the heroes enabled last go kinematic (they still keep cloth out of the body)
            Kinematic = LowQuality() || s_active > ChainKinds.BattleBudget && _joints > 0 && OverBudget();
            var inv = Quaternion.Inverse(_space.rotation);
            // the holder's own motion since last frame, as the move of a world-still point in holder space (Carry)
            float sc = Mathf.Max(1e-4f, _space.lossyScale.x);
            SQuat cr = SQuat.Identity; SVec ct = default;
            bool carry = _haveLast && Mathf.Abs(sc - _lastScale) < 1e-4f;
            if (carry) { cr = Q(inv * _lastRot); ct = V(inv * (_lastPos - _space.position) / sc); }
            _lastPos = _space.position; _lastRot = _space.rotation; _lastScale = sc; _haveLast = true; _lastDt = Time.deltaTime;
            bool striking = StrikingNow();
            foreach (var g in _groups)
            {
                g.Solver.Striking = striking;
                if (g.SweepCaps != null)
                {
                    int ns = 0;
                    for (int i = 0; i < g.SweepA.Length; i++) g.SweepCaps[ns++] = new SCapsule { A = At(g.SweepA[i]), B = At(g.SweepB[i]), R = g.SweepR[i] };
                    if (g.Blade != null) g.SweepCaps[ns++] = new SCapsule { A = V(_space.InverseTransformPoint(g.Blade.TransformPoint(g.BladeTip * BladePommel))), B = V(_space.InverseTransformPoint(g.Blade.TransformPoint(g.BladeTip))), R = SweepBladeR };
                    g.Solver.SetSweepers(g.SweepCaps, ns);
                }
                for (int i = 0; i < g.Anchors.Length; i++)
                {
                    g.ARot[i] = Q(inv * g.Anchors[i].rotation);
                    g.APos[i] = V(_space.InverseTransformPoint(g.Anchors[i].position));
                    if (g.Solver.Rig.HangItem > 0f && g.Anchors[i].parent != null)   // a hanging item's handle lies across the forearm (SpringSolver.Orient)
                        (g.Solver.Arm ??= new SVec[g.Anchors.Length])[i] = V(_space.InverseTransformVector(g.Anchors[i].position - g.Anchors[i].parent.position));
                }
                int n = 0;
                for (int i = 0; i < g.Shape.Length; i++)
                {
                    var b = _body.Bodies[g.Shape[i]];
                    g.Caps[n++] = new SCapsule { A = V(_space.InverseTransformPoint(b.A.position)), B = V(_space.InverseTransformPoint(b.B.position)), R = g.R[i] };
                }
                for (int i = 0; i < g.ExtraR.Length; i++)
                    g.Caps[n++] = new SCapsule { A = V(_space.InverseTransformPoint(g.Extra[i, 0].position)), B = V(_space.InverseTransformPoint(g.Extra[i, 1].position)), R = g.ExtraR[i] };
                if (g.Ground) g.Caps[n++] = ChainKinds.Ground();
                if (g.Pelvis != null) g.Solver.SetPelvis(At(g.Pelvis));
                if (g.Legs != null) g.Solver.SetLegs(At(g.Legs[0]), At(g.Legs[1]), At(g.Legs[2]), At(g.Legs[3]), At(g.Legs[4]), At(g.Legs[5]), At(g.Legs[6]));
                if (carry && !Kinematic) g.Solver.Carry(cr, ct, Time.deltaTime);
                StepsRun += g.Solver.Update(Time.deltaTime, g.ARot, g.APos, g.Caps, n, Kinematic);
                for (int i = 0; i < g.Joints.Length; i++) g.Joints[i].localRotation = U(Frozen ? g.Solver.Rest(i) : g.Solver.Local[i]);
            }
        }

        // One SBSPRING line per chain for the screenshot tour (the spring chains are the one thing the game runs that the offline
        // previews' frames did not predict): bend = the largest angle of one joint from its rest bend; off = the largest angle of
        // a bone from where the clip alone puts it (bends added up the chain); stretch = the largest bone length over its rest
        // length (the solver only turns bones, so anything but 1.000 is a bug elsewhere); hit = joints pushed out of the body /
        // the floor / held at the swing limit in the last step; steps and dt of the last frame; gf = upright-gravity factor.
        public IEnumerable<string> ChainReport()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var g in _groups)
                for (int c = 0; c < g.ChainStart.Length; c++)
                {
                    int a = g.ChainStart[c], b = c + 1 < g.ChainStart.Length ? g.ChainStart[c + 1] : g.Joints.Length;
                    float bend = 0f, off = 0f, stretch = 0f; int bendAt = a, offAt = a, body = 0, ground = 0, clamp = 0;
                    Quaternion sim = Quaternion.identity, rest = Quaternion.identity;
                    for (int i = a; i < b; i++)
                    {
                        var l = U(g.Solver.Local[i]); var r = U(g.Solver.Rest(i));
                        float d = Quaternion.Angle(l, r); if (d > bend) { bend = d; bendAt = i; }
                        sim = sim * l; rest = rest * r;
                        float o = Quaternion.Angle(sim, rest); if (o > off) { off = o; offAt = i; }
                        var ax = g.Solver.Axis(i); float restLen = new Vector3(ax.X, ax.Y, ax.Z).magnitude * g.Joints[i].lossyScale.x;
                        if (restLen > 1e-6f && g.Tails[i] != null) stretch = Mathf.Max(stretch, Vector3.Distance(g.Joints[i].position, g.Tails[i].position) / restLen);
                        var h = g.Solver.Hit[i];
                        if ((h & SpringSolver.HitBody) != 0) body++;
                        if ((h & SpringSolver.HitGround) != 0) ground++;
                        if ((h & SpringSolver.HitClamp) != 0) clamp++;
                    }
                    yield return string.Format(ci, "chain={0} kind={1} joints={2} bend={3:0.0}@{4} off={5:0.0}@{6} stretch={7:0.000} hit=body:{8},ground:{9},clamp:{10} steps={11} dt={12:0.0000} gf={13:0.00} frozen={14}",
                        g.ChainName[c], g.Kind, b - a, bend, g.Joints[bendAt].name, off, g.Joints[offAt].name, stretch, body, ground, clamp,
                        g.Solver.StepsTaken, _lastDt, g.Solver.GravityFactor, Frozen ? "true" : "false");
                }
        }

        // Deterministic choice of who drops to kinematic: instances in enable order fill the budget first.
        static readonly List<SpringBones> s_order = new List<SpringBones>();
        bool OverBudget()
        {
            s_order.RemoveAll(x => x == null);
            int sum = 0;
            foreach (var x in s_order) { sum += x._joints; if (x == this) return sum > ChainKinds.BattleBudget; }
            return false;
        }

        SVec At(Transform t) => V(_space.InverseTransformPoint(t.position));
        static SVec V(Vector3 v) => new SVec(v.x, v.y, v.z);
        static SQuat Q(Quaternion q) => new SQuat(q.x, q.y, q.z, q.w);
        static Quaternion U(SQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
