// Long props laid down when a hero goes down (Core/Kit/PropDrop.cs): while a death or defeat clip plays (Style.Death, Style.Defeat),
// after the animation each frame the prop hand turns so the prop lies flat beside the body, its tip on the ground, eased in over
// PropDrop.Fade. The prop's axis is measured once from the skinned mesh (the vertices weighted to the hand or its fingers), so a
// remodel needs no table. Added by CharacterView.Create to every hero PropDrop does not list as off.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    // After body physics (150): its ground clamp lifts a heavy hero's whole body out of the floor, arms and props with it. At 130 this
    // layer rested Brega's hammer on the floor and the clamp then raised both 0.35 m, while SBPROP logged the pose nobody saw
    // (proof 47982472676). Before the springs (200).
    [DefaultExecutionOrder(160)]
    public sealed class PropDropLayer : MonoBehaviour
    {
        public string Report, ShieldReport;   // the last laid prop and shield (ShotsMode logs them per lying frame)
        CharacterView _v; HeroModel _m; Transform _hand; Vector3 _axis, _side, _heading; float _reach, _back, _w; bool _ok, _measured, _hasHeading;
        Transform[] _body; string _handSide;   // body capsules' bones (PropDrop.Rest keeps the prop out of the body)
        // the other hand's prop for a hero holding two (PropDrop.TwoHanded): swapped into the fields above and laid the same way
        sealed class Held { public Transform Hand; public Vector3 Axis, Side, Heading; public float Reach, Back; public bool HasHeading; public string HandSide; }
        Held _alt;
        SkinnedMeshRenderer _tipSmr; int _tip = -1; Mesh _baked; float _laidY; readonly List<int> _propVerts = new List<int>();   // _laidY: the first prop hand's height as this layer left it
        // the prop's tilt as the skinned mesh renders it (the tip vertex from the hand), for the clip tour's SBPROP line: a laid hand
        // whose rendered prop does not follow shows here (Brega v2: tilt said flat, the hammer stood up)
        public string SkinCheck()
        {
            if (_tipSmr == null || _tip < 0 || _hand == null) return "";
            if (_baked == null) _baked = new Mesh();
            _tipSmr.BakeMesh(_baked, true);
            var vs = _baked.vertices; if (_tip >= vs.Length) return "";
            var w = _tipSmr.transform.TransformPoint(vs[_tip]); var d = (w - _hand.position).normalized;
            // the drawn hand against the one this layer laid: anything that moves the body after it shows as MOVED
            float drawn = _hand.position.y - transform.position.y, moved = drawn - _laidY, low = float.MaxValue, scale = _m.Root.transform.lossyScale.y;
            foreach (int v in _propVerts) if (v < vs.Length) low = Mathf.Min(low, _tipSmr.transform.TransformPoint(vs[v]).y - transform.position.y);
            var pel = Bone(_m.Root.transform, "pelvis"); float pelvisY = pel != null ? pel.position.y - transform.position.y : 9f;
            return $" skinTilt={Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg:0} tipY={w.y - transform.position.y:0.00} drawnY={drawn:0.00} propLow={low:0.00} pelvis={pelvisY / scale:0.00}" + (PropDrop.Floats(low, pelvisY, scale) ? " OFFFLOOR" : "") + (Mathf.Abs(moved) > 0.03f ? $" MOVED={moved:0.00}" : "");
        }
        void Swap()
        {
            var h = new Held { Hand = _hand, Axis = _axis, Side = _side, Heading = _heading, Reach = _reach, Back = _back, HasHeading = _hasHeading, HandSide = _handSide };
            _hand = _alt.Hand; _axis = _alt.Axis; _side = _alt.Side; _heading = _alt.Heading; _reach = _alt.Reach; _back = _alt.Back; _hasHeading = _alt.HasHeading; _handSide = _alt.HandSide;
            _alt = h;
        }
        // worn pieces (PropDrop.Accessories): bone, mode, its axis in the bone's frame and length (Swing), the flight's progress (Fly)
        sealed class Acc { public Transform Bone; public PropDrop.AccMode Mode; public Vector3 Axis, RestPos; public Quaternion RestRot; public float Reach, Fly; }
        readonly List<Acc> _accs = new List<Acc>(); bool _accBound;
        static readonly Regex Finger = new Regex("^(index|middle|ring|pinky|thumb)_0[123]_([lr])$");

        public static void Attach(CharacterView v)
        {
            if (v == null || v.Unit == null || v.Unit.Titan || v.Unit.Template == null) return;
            string id = v.Unit.Template.Id; if (!PropDrop.On(id) && !PropDrop.HasAccessories(id) && !PropDrop.HasForearmPiece(id)) return;
            if (v.GetComponent<PropDropLayer>() == null) v.gameObject.AddComponent<PropDropLayer>();
        }

        void Bind()
        {
            if (_v == null) _v = GetComponent<CharacterView>();
            if (_v == null || _m == _v.Hero) return;
            _m = _v.Hero; _phys = null; _shL = _shR = null; _ok = false; _measured = false; _alt = null; _tipSmr = null; _tip = -1; _accs.Clear(); _accBound = false; _body = null; _capR = null; _hasHeading = false; _arms.Clear(); _shieldMeasured = false; _shieldArm = null; _shieldFrame = null; _itemBound = false; _itemRoll = null;
            Warm();
        }

        // Reading every vertex costs 15-40 ms on a PC (timed 2026-12-23), a visible hitch if it happens as a hero falls: it is done while
        // the hero loads, and once per model. What was measured is kept by the model's first skinned mesh, with bones by name.
        sealed class Known { public string Hand, OtherHand, ShieldSide; public Vector3 Axis, Side, OtherAxis, OtherSide, ShieldN; public float Reach, Back, OtherReach, OtherBack; public bool ShieldRoll; public Vector3[] ShieldRim; public float[] Caps; public int TipMesh, Tip; public int[] Verts; }
        static readonly Dictionary<int, Known> _known = new Dictionary<int, Known>();
        void Warm()
        {
            if (_m == null || _m.Root == null) return;
            var smrs = _m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length == 0 || smrs[0].sharedMesh == null) return;
            string id = _v.Unit.Template.Id; int key = smrs[0].sharedMesh.GetInstanceID(); bool on = PropDrop.On(id), shield = PropDrop.HasShield(id);
            if (!_known.TryGetValue(key, out var k))
            {
                k = new Known();
                if (on) { Measure(); MeasureCaps(); }
                if (shield) MeasureShield();
                if (_ok)
                {
                    k.Hand = _handSide; k.Axis = _axis; k.Side = _side; k.Reach = _reach; k.Back = _back;
                    k.TipMesh = System.Array.IndexOf(smrs, _tipSmr); k.Tip = _tip; k.Verts = _propVerts.ToArray();
                    if (_alt != null) { k.OtherHand = _alt.HandSide; k.OtherAxis = _alt.Axis; k.OtherSide = _alt.Side; k.OtherReach = _alt.Reach; k.OtherBack = _alt.Back; }
                }
                k.Caps = _capR;
                if (_shieldArm != null) { k.ShieldSide = _shieldSide; k.ShieldN = _shieldN; k.ShieldRim = _shieldRim; k.ShieldRoll = _shieldFrame != _shieldArm; }
                _known[key] = k;
                return;
            }
            var root = _m.Root.transform; _measured = on; _shieldMeasured = shield; _capR = k.Caps;
            if (k.Hand != null)
            {
                _hand = Bone(root, "hand_" + k.Hand); _handSide = k.Hand; _axis = k.Axis; _side = k.Side; _reach = k.Reach; _back = k.Back; _ok = _hand != null;
                _tipSmr = k.TipMesh >= 0 && k.TipMesh < smrs.Length ? smrs[k.TipMesh] : null; _tip = k.Tip; _propVerts.Clear(); _propVerts.AddRange(k.Verts);
                if (k.OtherHand != null) _alt = new Held { Hand = Bone(root, "hand_" + k.OtherHand), HandSide = k.OtherHand, Axis = k.OtherAxis, Side = k.OtherSide, Reach = k.OtherReach, Back = k.OtherBack };
            }
            if (k.ShieldSide != null)
            {
                _shieldArm = Bone(root, "lowerarm_" + k.ShieldSide); _shieldHand = Bone(root, "hand_" + k.ShieldSide); _shieldSide = k.ShieldSide; _shieldN = k.ShieldN; _shieldRim = k.ShieldRim;
                _shieldFrame = k.ShieldRoll ? Bone(root, "lowerarm_roll_" + k.ShieldSide) : _shieldArm;
            }
        }

        // The long prop in either hand, from the skinned meshes: the hand with the most vertices past PropDrop.MinFar wins.
        void Measure()
        {
            _measured = true;
            if (_m == null || _m.Root == null) return;
            PropDrop.Prop best = default; Transform bestHand = null; Matrix4x4 bestBind = default; string bestSide = null; SkinnedMeshRenderer bestSmr = null; int bestTip = -1;
            var perSide = new Dictionary<string, (PropDrop.Prop p, Transform hand, Matrix4x4 bind)>();
            foreach (var side in new[] { "r", "l" })
                foreach (var smr in _m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                    var bones = smr.bones; int h = -1; var own = new HashSet<int>();
                    for (int i = 0; i < bones.Length; i++)
                    {
                        if (bones[i] == null) continue; string n = bones[i].name;
                        if (n == "hand_" + side) { h = i; own.Add(i); }
                        else { var fm = Finger.Match(n); if (fm.Success && fm.Groups[2].Value == side) own.Add(i); }
                    }
                    if (h < 0) continue;
                    var bind = mesh.bindposes[h]; Vector3 joint = bind.inverse.MultiplyPoint3x4(Vector3.zero);   // the hand joint in mesh space
                    var verts = mesh.vertices; var bw = mesh.boneWeights; var offsets = new List<V3>(); var idx = new List<int>();
                    for (int v = 0; v < verts.Length && v < bw.Length; v++)
                    {
                        var w = bw[v]; int b = w.boneIndex0; float top = w.weight0;
                        if (w.weight1 > top) { top = w.weight1; b = w.boneIndex1; }
                        if (w.weight2 > top) { top = w.weight2; b = w.boneIndex2; }
                        if (w.weight3 > top) { b = w.boneIndex3; }
                        if (!own.Contains(b)) continue;
                        var d = verts[v] - joint; offsets.Add(new V3(d.x, d.y, d.z)); idx.Add(v);
                    }
                    if (PropDrop.Measure(offsets, out var p, PropDrop.MinReach))
                    {
                        if (!perSide.TryGetValue(side, out var ps) || p.Verts > ps.p.Verts) perSide[side] = (p, bones[h], bind);
                        if (p.Verts > best.Verts)
                        {
                            best = p; bestHand = bones[h]; bestBind = bind; bestSide = side; bestSmr = smr;
                            // the vertex farthest along the prop's head: the clip tour checks the rendered mesh follows the laid hand
                            _propVerts.Clear(); for (int q = 0; q < offsets.Count; q++) if (offsets[q].Length >= PropDrop.MinFar) _propVerts.Add(idx[q]);
                            double far = -1; for (int q = 0; q < offsets.Count; q++) { double t = offsets[q].Dot(p.Axis); if (t > far) { far = t; bestTip = idx[q]; } }
                        }
                    }
                }
            if (bestHand == null) return;
            // mesh-space axis into the hand bone's own frame (what its localToWorldMatrix maps to the world)
            _axis = bestBind.MultiplyVector(new Vector3((float)best.Axis.X, (float)best.Axis.Y, (float)best.Axis.Z)).normalized;
            _side = bestBind.MultiplyVector(new Vector3((float)best.Side.X, (float)best.Side.Y, (float)best.Side.Z)).normalized;
            _reach = (float)best.Reach; _back = (float)best.Back; _hand = bestHand; _handSide = bestSide; _ok = true; _tipSmr = bestSmr; _tip = bestTip;
            string other = bestSide == "r" ? "l" : "r";
            if (PropDrop.TwoHanded(_v.Unit.Template.Id) && perSide.TryGetValue(other, out var o))
                _alt = new Held { Hand = o.hand, HandSide = other, Reach = (float)o.p.Reach, Back = (float)o.p.Back,
                    Axis = o.bind.MultiplyVector(new Vector3((float)o.p.Axis.X, (float)o.p.Axis.Y, (float)o.p.Axis.Z)).normalized,
                    Side = o.bind.MultiplyVector(new Vector3((float)o.p.Side.X, (float)o.p.Side.Y, (float)o.p.Side.Z)).normalized };
        }

        // The worn pieces' bones, and for Swing pieces their axis from the vertices bound to them (bone head to the far end).
        void BindAccessories()
        {
            _accBound = true;
            if (_m == null || _m.Root == null || !PropDrop.Accessories.TryGetValue(_v.Unit.Template.Id, out var list)) return;
            foreach (var (bone, mode) in list)
            {
                var t = BodyShaper.Find(_m.Root.transform, bone); if (t == null) continue;
                var a = new Acc { Bone = t, Mode = mode, RestPos = t.localPosition, RestRot = t.localRotation };
                if (mode == PropDrop.AccMode.Swing)
                {
                    foreach (var smr in _m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var mesh = smr.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                        int bi = System.Array.IndexOf(smr.bones, t); if (bi < 0) continue;
                        var bind = mesh.bindposes[bi]; var verts = mesh.vertices; var bw = mesh.boneWeights;
                        Vector3 far = Vector3.zero; float farL = 0;
                        for (int v = 0; v < verts.Length && v < bw.Length; v++)
                        {
                            if (bw[v].boneIndex0 != bi || bw[v].weight0 < 0.5f) continue;
                            var p = bind.MultiplyPoint3x4(verts[v]); float L = p.magnitude; if (L > farL) { farL = L; far = p; }
                        }
                        if (farL > 0.05f) { a.Axis = far.normalized; a.Reach = farL; break; }
                    }
                    if (a.Reach <= 0) continue;
                }
                _accs.Add(a);
            }
        }

        void AccessoriesTick(bool down)
        {
            if (!_accBound) BindAccessories();
            if (_accs.Count == 0) return;
            var root = transform; float scale = _m.Root.transform.lossyScale.y;
            float e = _w * _w * (3f - 2f * _w);
            foreach (var a in _accs)
            {
                if (a.Bone == null) continue;
                // no clip animates an acc_ bone: start each frame from its rest pose, or the changes below would add up frame on frame
                a.Bone.localPosition = a.RestPos; a.Bone.localRotation = a.RestRot;
                if (a.Mode == PropDrop.AccMode.Fly)
                {
                    // upright whatever the body does (yaw kept), then the flight while the hero goes down
                    a.Bone.rotation = Quaternion.FromToRotation(a.Bone.up, Vector3.up) * a.Bone.rotation;
                    a.Fly = _m.Posed ? (down ? 1f : 0f) : Mathf.MoveTowards(a.Fly, down ? 1f : 0f, Time.deltaTime / (float)PropDrop.FlyTime);
                    if (a.Fly > 0.001f)
                    {
                        var (up, outward, size) = PropDrop.Flight(a.Fly);
                        var side = Vector3.Dot(a.Bone.position - root.position, root.right) >= 0 ? root.right : -root.right;
                        a.Bone.position += (Vector3.up * (float)up + side * (float)outward) * scale;
                        a.Bone.localScale = Vector3.one * Mathf.Max(0.001f, (float)size);
                    }
                    else a.Bone.localScale = Vector3.one;
                }
                else if (e > 0.001f)
                {
                    var side = Vector3.Dot(a.Bone.position - root.position, root.right) >= 0 ? root.right : -root.right;
                    float floor = root.position.y + (float)PropDrop.AccRest * scale;
                    if (a.Bone.position.y < floor)   // a pivot under the floor: lift it onto the floor and out beside the body
                        a.Bone.position += (Vector3.up * (floor - a.Bone.position.y) + side * (float)PropDrop.SwingOut * scale) * e;
                    var cur = a.Bone.localToWorldMatrix.MultiplyVector(a.Axis).normalized;
                    float y = a.Bone.position.y - root.position.y;
                    var t = PropDrop.Lay(new V3(side.x, side.y, side.z), new V3(side.x, side.y, side.z), y, a.Reach * scale);
                    var target = new Vector3((float)t.X, (float)t.Y, (float)t.Z);
                    a.Bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, target), e) * a.Bone.rotation;
                }
            }
        }

        // The body as capsules (torso, head, legs, the free arm), radii at hero scale 1; the prop arm is left out (the prop starts in it).
        static readonly (string a, string b, float r)[] Caps =
        {
            ("pelvis", "spine_03", 0.14f), ("spine_03", "neck_01", 0.14f), ("neck_01", "head", 0.08f), ("head", "head+", 0.12f),
            ("thigh_l", "calf_l", 0.09f), ("thigh_r", "calf_r", 0.09f), ("calf_l", "foot_l", 0.07f), ("calf_r", "foot_r", 0.07f),
            ("upperarm_l", "lowerarm_l", 0.06f), ("upperarm_r", "lowerarm_r", 0.06f), ("lowerarm_l", "hand_l", 0.05f), ("lowerarm_r", "hand_r", 0.05f),
        };
        readonly List<PropDrop.Seg> _segs = new List<PropDrop.Seg>();
        float[] _capR;   // measured radii (mesh units), PropDrop.CapRadius
        void MeasureCaps()
        {
            _capR = new float[Caps.Length];
            var dists = new List<double>[Caps.Length];
            foreach (var smr in _m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var bones = smr.bones; var bp = mesh.bindposes;
                int Index(string n) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && string.Equals(bones[i].name, n, System.StringComparison.OrdinalIgnoreCase)) return i; return -1; }
                Vector3 J(int i) => bp[i].inverse.MultiplyPoint3x4(Vector3.zero);
                var verts = mesh.vertices; var bw = mesh.boneWeights;
                for (int c = 0; c < Caps.Length; c++)
                {
                    int ia = Index(Caps[c].a); if (ia < 0) continue;
                    Vector3 pa = J(ia), pb;
                    if (Caps[c].b == "head+") { int ineck = Index("neck_01"); if (ineck < 0) continue; pb = pa + (pa - J(ineck)); }
                    else { int ib = Index(Caps[c].b); if (ib < 0) continue; pb = J(ib); }
                    var list = dists[c] ?? (dists[c] = new List<double>());
                    for (int v = 0; v < verts.Length && v < bw.Length; v++)
                    {
                        var w = bw[v]; int b = w.boneIndex0; float top = w.weight0;
                        if (w.weight1 > top) { top = w.weight1; b = w.boneIndex1; }
                        if (w.weight2 > top) { top = w.weight2; b = w.boneIndex2; }
                        if (w.weight3 > top) { b = w.boneIndex3; }
                        if (b != ia) continue;
                        var ab = pb - pa; float t = Mathf.Clamp01(Vector3.Dot(verts[v] - pa, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                        list.Add((verts[v] - (pa + ab * t)).magnitude);
                    }
                }
            }
            for (int c = 0; c < Caps.Length; c++) _capR[c] = (float)PropDrop.CapRadius(dists[c], Caps[c].r);
        }
        // a bone by name, any case: image-to-3D rigs name the head "Head" (Maelis, Wynn), the kit rigs "head"; the Maelis build
        // 7086b662 + fix found no head capsule, so the trident still lay over her face
        static Transform Bone(Transform root, string name)
        {
            if (string.Equals(root.name, name, System.StringComparison.OrdinalIgnoreCase)) return root;
            foreach (Transform c in root) { var f = Bone(c, name); if (f != null) return f; }
            return null;
        }
        List<PropDrop.Seg> Body(float scale) => Body(scale, _handSide);
        readonly List<PropDrop.Seg> _segs2 = new List<PropDrop.Seg>();
        List<PropDrop.Seg> Body(float scale, string skipSide)
        {
            if (_capR == null) MeasureCaps();
            if (_body == null)
            {
                _body = new Transform[Caps.Length * 2];
                for (int i = 0; i < Caps.Length; i++)
                {
                    _body[i * 2] = Bone(_m.Root.transform, Caps[i].a);
                    _body[i * 2 + 1] = Caps[i].b == "head+" ? null : Bone(_m.Root.transform, Caps[i].b);
                }
            }
            var segs = skipSide == _handSide ? _segs : _segs2;
            segs.Clear();
            for (int i = 0; i < Caps.Length; i++)
            {
                if (skipSide != null && Caps[i].a.EndsWith("arm_" + skipSide)) continue;
                var A = _body[i * 2]; if (A == null) continue;
                Vector3 a = A.position, b;
                if (Caps[i].b == "head+") { var n = _body[4]; b = n != null ? a + (a - n.position) : a + A.up * 0.1f * scale; }   // the skull above the neck
                else { var B = _body[i * 2 + 1]; if (B == null) continue; b = B.position; }
                segs.Add(new PropDrop.Seg(new V3(a.x, a.y, a.z), new V3(b.x, b.y, b.z), (_capR[i] + (float)PropDrop.Clearance) * scale));
            }
            return segs;
        }

        // A hand the clip puts through the floor is lifted to rest on it, turning the upper arm about the shoulder (proof run
        // 47566115997: Wynn's Death01 laid his right arm, hand and bow 1,500 vertices under the floor; the bow, laid at the hand's
        // height, went with it). Twice, as turning keeps the arm's length.
        readonly Dictionary<string, (Transform up, Transform hand)> _arms = new Dictionary<string, (Transform, Transform)>();
        Transform _shL, _shR;
        float BodyAbove()
        {
            if (_shL == null) _shL = Bone(_m.Root.transform, "upperarm_l"); if (_shR == null) _shR = Bone(_m.Root.transform, "upperarm_r");
            if (_shL == null || _shR == null) return 1f;
            return (float)PropDrop.Above((_shL.position.y + _shR.position.y) * 0.5f - transform.position.y, _m.Root.transform.lossyScale.y);
        }
        BodyPhysics _phys;
        float Lift() { if (_phys == null && _m != null && _m.Root != null) _phys = _m.Root.GetComponentInChildren<BodyPhysics>(); return _phys != null ? _phys.WorldLift : 0f; }
        // once: only keep the hand out of the floor (after the arm was turned again); else also take the clamp's lift back off it
        void LiftHand(string side, float e, bool once = false)
        {
            if (!_arms.TryGetValue(side, out var arm)) _arms[side] = arm = (BodyShaper.Find(_m.Root.transform, "upperarm_" + side), BodyShaper.Find(_m.Root.transform, "hand_" + side));
            if (arm.up == null || arm.hand == null || e <= 0.001f) return;
            float floor = transform.position.y + (float)PropDrop.HandRest * _m.Root.transform.lossyScale.y;
            // the ground clamp raised the whole body to keep the trunk out of the floor: the hand goes back to the clip's own height
            // (or the floor), or it hangs in the air with its prop
            float rest = once ? floor : (float)PropDrop.HandHeight(arm.hand.position.y, Lift(), floor);
            for (int i = 0; i < 2; i++)
            {
                var s = arm.up.position; var h = arm.hand.position; if (once ? h.y >= rest : Mathf.Abs(h.y - rest) < 0.002f) return;
                var t = new Vector3(h.x, rest, h.z);
                arm.up.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(h - s, t - s), e) * arm.up.rotation;
            }
        }

        // The forearm shield (PropDrop.Shields): measured once from the skinned mesh, then in a lying clip the forearm twists about
        // its own axis until the shield's face is level.
        Transform _shieldArm, _shieldHand, _shieldFrame; Vector3 _shieldN; Vector3[] _shieldRim; string _shieldSide; bool _shieldMeasured;   // _shieldFrame: the bone the shield turns with (lowerarm_roll when the hero has twist bones; must-fix ef7a51c1)
        void MeasureShield()
        {
            _shieldMeasured = true; int best = 0;
            foreach (var side in new[] { "l", "r" })
                foreach (var smr in _m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                    var bones = smr.bones; int la = -1, ha = -1, lr = -1;
                    for (int i = 0; i < bones.Length; i++) { if (bones[i] == null) continue; if (bones[i].name == "lowerarm_" + side) la = i; else if (bones[i].name == "hand_" + side) ha = i; else if (bones[i].name == "lowerarm_roll_" + side) lr = i; }
                    if (la < 0 || ha < 0) continue;
                    var bind = mesh.bindposes[la]; Vector3 elbow = bind.inverse.MultiplyPoint3x4(Vector3.zero), wrist = mesh.bindposes[ha].inverse.MultiplyPoint3x4(Vector3.zero);
                    var verts = mesh.vertices; var bw = mesh.boneWeights; var offsets = new List<V3>();
                    for (int v = 0; v < verts.Length && v < bw.Length; v++)
                    {
                        var w = bw[v]; int b = w.boneIndex0; float top = w.weight0;
                        if (w.weight1 > top) { top = w.weight1; b = w.boneIndex1; }
                        if (w.weight2 > top) { top = w.weight2; b = w.boneIndex2; }
                        if (w.weight3 > top) { b = w.boneIndex3; }
                        if (b != la && b != lr) continue;   // a hero with forearm twist bones carries the shield on lowerarm_roll, bound at lowerarm's rest
                        var d = verts[v] - elbow; offsets.Add(new V3(d.x, d.y, d.z));
                    }
                    var ax = wrist - elbow;
                    if (PropDrop.MeasureShield(offsets, new V3(ax.x, ax.y, ax.z), out var s) && s.Verts > best)
                    {
                        best = s.Verts; _shieldArm = bones[la]; _shieldHand = bones[ha]; _shieldFrame = lr >= 0 ? bones[lr] : bones[la]; _shieldSide = side;
                        _shieldN = bind.MultiplyVector(new Vector3((float)s.Normal.X, (float)s.Normal.Y, (float)s.Normal.Z)).normalized;
                        var toFrame = lr >= 0 ? mesh.bindposes[lr] : bind; _shieldRim = new Vector3[s.Rim.Length];
                        for (int q = 0; q < s.Rim.Length; q++) _shieldRim[q] = toFrame.MultiplyPoint3x4(elbow + new Vector3((float)s.Rim[q].X, (float)s.Rim[q].Y, (float)s.Rim[q].Z));
                    }
                }
        }
        void ShieldTick(float e)
        {
            if (!_shieldMeasured) MeasureShield();
            if (_shieldArm == null || _shieldHand == null || _shieldFrame == null || e <= 0.001f) return;
            var a = (_shieldHand.position - _shieldArm.position).normalized;
            var n = _shieldFrame.localToWorldMatrix.MultiplyVector(_shieldN);
            var nP = n - a * Vector3.Dot(n, a); var uP = Vector3.up - a * Vector3.Dot(Vector3.up, a);
            if (nP.sqrMagnitude < 1e-6f || uP.sqrMagnitude < 0.04f) return;   // a forearm pointing straight up or down: no twist levels it
            if (Vector3.Dot(nP, uP) < 0) uP = -uP;   // face up or face down, whichever is the smaller turn
            float ang = Vector3.SignedAngle(nP, uP, a);
            _shieldArm.rotation = Quaternion.AngleAxis(ang * e, a) * _shieldArm.rotation;
            // a shield set at an angle to the forearm (Brega's wheel, 45 degrees off after the twist, shields proof 47583167903) cannot
            // be levelled by the twist alone: the forearm also tips at the elbow, up to ShieldTip, until the face is level
            var nT = _shieldFrame.localToWorldMatrix.MultiplyVector(_shieldN).normalized;
            var want = Vector3.Dot(nT, Vector3.up) >= 0 ? Vector3.up : Vector3.down;
            float left = Vector3.Angle(nT, want);
            if (left > 3f)
            {
                var tip = Quaternion.FromToRotation(nT, want);
                if (left > (float)PropDrop.ShieldTip) tip = Quaternion.Slerp(Quaternion.identity, tip, (float)PropDrop.ShieldTip / left);
                _shieldArm.rotation = Quaternion.Slerp(Quaternion.identity, tip, e) * _shieldArm.rotation;
            }
            float sunk = ShieldLow(); RaiseShield(e);
            var n2 = _shieldFrame.localToWorldMatrix.MultiplyVector(_shieldN).normalized;
            ShieldReport = $"shield={Mathf.Acos(Mathf.Clamp01(Mathf.Abs(n2.y))) * Mathf.Rad2Deg:0} armUp={Mathf.Asin(Mathf.Clamp(a.y, -1, 1)) * Mathf.Rad2Deg:0} twist={ang * e:0} shieldLow={sunk:0.00}>{ShieldLow():0.00}";   // shield 0 = its face level; shieldLow = its lowest point over the floor, before and after the raise
        }
        float ShieldLow() { float low = float.MaxValue; foreach (var p in _shieldRim) low = Mathf.Min(low, _shieldFrame.TransformPoint(p).y); return low - transform.position.y; }
        // the levelled shield out of the ground: the elbow rises (PropDrop.ElbowRise), the forearm and shield keep their turn
        void RaiseShield(float e)
        {
            if (!_arms.TryGetValue(_shieldSide, out var arm) || arm.up == null) return;
            var s = arm.up.position; var d = _shieldArm.position - s; float len = d.magnitude;
            float y = (float)PropDrop.ElbowRise(d.y, ShieldLow(), len, _m.Root.transform.lossyScale.y);
            var flat = new Vector3(d.x, 0, d.z); if (y - d.y < 1e-4f || flat.sqrMagnitude < 1e-8f) return;
            var to = flat.normalized * Mathf.Sqrt(Mathf.Max(0, len * len - y * y)) + Vector3.up * y; var keep = _shieldArm.rotation;
            arm.up.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(d, to), e) * arm.up.rotation;
            _shieldArm.rotation = keep;
        }

        // Swing the prop arm out along the floor (PropDrop.ArmSwings) to where the prop can lie clear of the body; true if it moved.
        bool SwingArm(float scale, List<PropDrop.Seg> body, Vector3 had, Vector3 side, float e)
        {
            if (_handSide == null || !_arms.TryGetValue(_handSide, out var arm) || arm.up == null) return false;
            // face down a bent arm traps the hand under the chest: the shoulder swing and the elbow turn (both about the vertical)
            // are searched together (proof v7: Lune's staff stayed 0.66 inside her body with the shoulder swing alone)
            var lower = Bone(_m.Root.transform, "lowerarm_" + _handSide);
            var rest = arm.up.rotation; var restLo = lower != null ? lower.rotation : Quaternion.identity;
            double bestCost = double.MaxValue; float bestYaw = 0, bestElbow = 0;
            foreach (var yaw in PropDrop.ArmSwings)
                foreach (var elbow in lower != null ? PropDrop.ElbowSwings : new[] { 0.0 })
                {
                    arm.up.rotation = Quaternion.AngleAxis((float)yaw, Vector3.up) * rest;
                    if (lower != null) lower.rotation = Quaternion.AngleAxis((float)elbow, Vector3.up) * lower.rotation;
                    var hp = _hand.position; hp.y = Mathf.Max(hp.y, transform.position.y + (float)PropDrop.HandRest * scale);   // the lift puts it here
                    var (_, inn) = PropDrop.RestBest(new V3(hp.x, hp.y, hp.z), transform.position.y, new V3(had.x, had.y, had.z), new V3(side.x, side.y, side.z), _reach * scale, _back * scale, body, scale);
                    double cost = inn + PropDrop.SwingCost * (System.Math.Abs(yaw) + System.Math.Abs(elbow));
                    if (cost < bestCost - 1e-9) { bestCost = cost; bestYaw = (float)yaw; bestElbow = (float)elbow; }
                    arm.up.rotation = rest; if (lower != null) lower.rotation = restLo;
                }
            if (Mathf.Abs(bestYaw) < 0.5f && Mathf.Abs(bestElbow) < 0.5f) return false;
            arm.up.rotation = Quaternion.AngleAxis(bestYaw * e, Vector3.up) * rest;
            if (lower != null) lower.rotation = Quaternion.AngleAxis(bestElbow * e, Vector3.up) * lower.rotation;
            LiftHand(_handSide, e, true);
            return true;
        }

        // A rigid item on a forearm roll bone (PropDrop.ForearmItems): bound once, then in a lying clip the arm swings it clear
        // of the body and holds that swing while the hero stays down. (No "stand it upright" step: Holt's cauldron opens along
        // the forearm, so no roll about the forearm can stand it up - a first version only spun it and its log claimed upright,
        // review 2026-12-06.)
        Transform _itemRoll, _itemUp, _itemLo, _itemHand; Vector3 _itemC; bool _itemBound, _itemHas; float _itemR, _itemSwing;
        Transform[] _itemCaps;   // body capsules the item keeps clear of: pairs of bones (head = the skull above the neck), radius each
        static readonly (string a, string b, float r)[] ItemCaps = { ("pelvis", "spine_03", 0.16f), ("spine_03", "neck_01", 0.16f), ("neck_01", "head", 0.16f), ("thigh_l", "calf_l", 0.10f), ("thigh_r", "calf_r", 0.10f), ("calf_l", "foot_l", 0.08f), ("calf_r", "foot_r", 0.08f) };
        void BindItem()
        {
            _itemBound = true; _itemRoll = null;
            if (!PropDrop.ForearmItems.TryGetValue(_v.Unit.Template.Id, out var s)) return;
            var root = _m.Root.transform;
            var roll = Bone(root, "lowerarm_roll_" + s); _itemUp = Bone(root, "upperarm_" + s); _itemLo = Bone(root, "lowerarm_" + s); _itemHand = Bone(root, "hand_" + s);

            _itemCaps = new Transform[ItemCaps.Length * 2];
            for (int i = 0; i < ItemCaps.Length; i++) { _itemCaps[i * 2] = Bone(root, ItemCaps[i].a); _itemCaps[i * 2 + 1] = Bone(root, ItemCaps[i].b); }
            if (roll == null) return;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                int bi = System.Array.IndexOf(smr.bones, roll); if (bi < 0) continue;
                var bind = mesh.bindposes[bi]; var verts = mesh.vertices; var bw = mesh.boneWeights; Vector3 sum = Vector3.zero; int n = 0;
                for (int v = 0; v < verts.Length && v < bw.Length; v++) { if (bw[v].boneIndex0 != bi || bw[v].weight0 < 0.5f) continue; sum += bind.MultiplyPoint3x4(verts[v]); n++; }
                if (n < 50) continue;
                _itemC = sum / n; _itemRoll = roll;
                // the item's own size: the 60th-percentile distance from its centre (the roll set also carries a bracer, so the
                // farthest point overstated it and "already clear" almost never held)
                var ds = new List<float>(n); for (int v = 0; v < verts.Length && v < bw.Length; v++) if (bw[v].boneIndex0 == bi && bw[v].weight0 >= 0.5f) ds.Add((bind.MultiplyPoint3x4(verts[v]) - _itemC).magnitude);
                ds.Sort(); _itemR = ds[(int)(ds.Count * 0.6f)]; return;
            }
        }
        void ItemTick(float e)
        {
            if (!_itemBound) BindItem();
            if (_itemRoll == null || _itemUp == null || _itemLo == null || _itemHand == null || e <= 0.001f) return;
            float scale = _m.Root.transform.lossyScale.y, clear = (float)PropDrop.ItemClear * scale;
            // 1. the arm swings about the vertical through the shoulder (heights kept): the angle that keeps the item farthest
            // from head and pelvis, up to the clearance, a small cost per degree (no swing when it is already clear)
            var sp = _itemUp.position; var c0 = _itemRoll.TransformPoint(_itemC);
            float Air(Vector3 c)
            {
                float d = clear;
                for (int i = 0; i < ItemCaps.Length; i++)
                {
                    var A = _itemCaps[i * 2]; var B = _itemCaps[i * 2 + 1]; if (A == null || B == null) continue;
                    Vector3 a = A.position, b = B.position, ab = b - a; if (ItemCaps[i].b == "head") { a = b; b = b + ab; ab = b - a; }   // the skull above the neck
                    float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0;
                    d = Mathf.Min(d, Vector3.Distance(c, a + ab * t) - (ItemCaps[i].r + _itemR) * scale);
                }
                return d;
            }
            float Score(float deg) => Air(sp + Quaternion.AngleAxis(deg, Vector3.up) * (c0 - sp)) - (float)PropDrop.SwingCost * Mathf.Abs(deg);
            // hold the swing chosen when he went down (no flip between near-equal angles frame to frame); a frozen frame
            // chooses fresh; change only for a clearly better angle (ItemKeep more air)
            float best = 0, bestS = Score(0);
            foreach (var a in PropDrop.ArmSwings) { float sc = Score((float)a); if (sc > bestS + 1e-4f) { bestS = sc; best = (float)a; } }
            if (_itemHas && !_m.Posed && bestS < Score(_itemSwing) + (float)PropDrop.ItemKeep * scale) best = _itemSwing;
            _itemSwing = best; _itemHas = true;
            if (best != 0) _itemUp.rotation = Quaternion.AngleAxis(best * e, Vector3.up) * _itemUp.rotation;
            var c2 = _itemRoll.TransformPoint(_itemC);
            ItemReport = $"item swing={best * e:0} air={Air(c2) / scale:0.00} y={(c2.y - transform.position.y) / scale:0.00}";   // air = gap to the body capsules after the swing
        }
        public string ItemReport;

        void LateUpdate()
        {
            Bind();
            if (_m == null) return;
            string cur = _m.Current;
            bool down = cur != null && (System.Array.IndexOf(_m.Style.Death ?? new string[0], cur) >= 0 || cur == _m.Style.Defeat);
            _w = Mathf.MoveTowards(_w, down ? 1f : 0f, Time.deltaTime / (float)PropDrop.Fade);
            if (_m.Posed) _w = down ? 1f : 0f;   // a frozen frame (the clip tour) shows the settled layer, as play does after the ease
            AccessoriesTick(down);
            if (!down && _w <= 0.001f) { _hasHeading = false; _itemHas = false; if (_alt != null) _alt.HasHeading = false; }
            if (_w <= 0.001f) return;
            float ease = _w * _w * (3f - 2f * _w) * BodyAbove();
            if (ease <= 0.001f) return;   // the body is under the floor: nothing to lay out (no report either)
            LiftHand("l", ease); LiftHand("r", ease);
            if (PropDrop.HasShield(_v.Unit.Template.Id)) ShieldTick(ease);
            if (PropDrop.HasForearmItem(_v.Unit.Template.Id)) ItemTick(ease);
            LiftHand("l", ease, true); LiftHand("r", ease, true);
            if (!PropDrop.On(_v.Unit.Template.Id)) return;
            if (!_measured) Measure();
            if (!_ok || _hand == null) return;
            var r1 = LayProp(ease); _laidY = _hand.position.y - transform.position.y;
            if (_alt != null && _alt.Hand != null) { Swap(); var r2 = LayProp(ease); Swap(); r1 = $"{r1} | {_alt.HandSide}: {r2}"; }
            Report = r1;
        }

        // Lays the prop in the fields (_hand, _axis, ...); returns the SBPROP report.
        string LayProp(float ease)
        {
            var a = _hand.localToWorldMatrix.MultiplyVector(_axis).normalized;
            float scale = _m.Root.transform.lossyScale.y;
            var side = transform.right; var hp = _hand.position;
            // keep the heading it had while it stays down (no flicker between equal choices); a frozen frame starts from the clip
            var had = _hasHeading && !_m.Posed ? _heading : a;
            var body = Body(scale);
            var t = PropDrop.Rest(new V3(hp.x, hp.y, hp.z), transform.position.y, new V3(had.x, had.y, had.z), new V3(side.x, side.y, side.z),
                _reach * scale, _back * scale, body, scale);
            if (PropDrop.Inside(new V3(hp.x, hp.y, hp.z), t, _reach * scale, _back * scale, body, scale) > PropDrop.SwingFrom && SwingArm(scale, body, had, side, ease))
            {
                a = _hand.localToWorldMatrix.MultiplyVector(_axis).normalized; hp = _hand.position;
                t = PropDrop.Rest(new V3(hp.x, hp.y, hp.z), transform.position.y, new V3(had.x, had.y, had.z), new V3(side.x, side.y, side.z), _reach * scale, _back * scale, body, scale);
            }
            var target = new Vector3((float)t.X, (float)t.Y, (float)t.Z);
            _heading = target; _hasHeading = true;
            var turn = Quaternion.FromToRotation(a, target);
            // roll about the prop so its width lies level (a bow flat on the ground, not on its edge)
            var w = turn * _hand.localToWorldMatrix.MultiplyVector(_side);
            var wp = (w - target * Vector3.Dot(w, target)); var flat = Vector3.Cross(Vector3.up, target);
            if (wp.sqrMagnitude > 1e-6f && flat.sqrMagnitude > 0.04f)
            {
                flat.Normalize(); if (Vector3.Dot(flat, wp) < 0) flat = -flat;
                turn = Quaternion.FromToRotation(wp.normalized, flat) * turn;
            }
            float e = ease;
            _hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, e) * _hand.rotation;
            // what the clip tour logs (SBPROP): the laid prop's tilt and roll (both 0 = flat), its hand's height and the body overlap
            var ax = _hand.localToWorldMatrix.MultiplyVector(_axis).normalized; var sd = _hand.localToWorldMatrix.MultiplyVector(_side).normalized;
            var hp2 = _hand.position;
            return $"tilt={Mathf.Asin(Mathf.Clamp(ax.y, -1, 1)) * Mathf.Rad2Deg:0} roll={Mathf.Asin(Mathf.Clamp(Mathf.Abs(sd.y), 0, 1)) * Mathf.Rad2Deg:0} handY={hp2.y - transform.position.y:0.00} inside={PropDrop.Inside(new V3(hp2.x, hp2.y, hp2.z), new V3(ax.x, ax.y, ax.z), _reach * scale, _back * scale, Body(scale), scale):0.000}";
        }
    }
}
