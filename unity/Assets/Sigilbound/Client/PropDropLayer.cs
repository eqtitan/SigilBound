// Long props laid down when a hero goes down (Core/Kit/PropDrop.cs): while a death or defeat clip plays (Style.Death, Style.Defeat),
// after the animation each frame the prop hand turns so the prop lies flat beside the body, its tip on the ground, eased in over
// PropDrop.Fade. The prop's axis is measured once from the skinned mesh (the vertices weighted to the hand or its fingers), so a
// remodel needs no table. Added by CharacterView.Create to the heroes PropDrop lists.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(130)]   // after the animation (HumanoidRig -50), before body physics (150) and springs (200)
    public sealed class PropDropLayer : MonoBehaviour
    {
        CharacterView _v; HeroModel _m; Transform _hand; Vector3 _axis; float _reach, _w; bool _ok, _measured;
        // worn pieces (PropDrop.Accessories): bone, mode, its axis in the bone's frame and length (Swing), the flight's progress (Fly)
        sealed class Acc { public Transform Bone; public PropDrop.AccMode Mode; public Vector3 Axis, RestPos; public Quaternion RestRot; public float Reach, Fly; }
        readonly List<Acc> _accs = new List<Acc>(); bool _accBound;
        static readonly Regex Finger = new Regex("^(index|middle|ring|pinky|thumb)_0[123]_([lr])$");

        public static void Attach(CharacterView v)
        {
            if (v == null || v.Unit == null || v.Unit.Titan || v.Unit.Template == null) return;
            string id = v.Unit.Template.Id; if (!PropDrop.On(id) && !PropDrop.HasAccessories(id)) return;
            if (v.GetComponent<PropDropLayer>() == null) v.gameObject.AddComponent<PropDropLayer>();
        }

        void Bind()
        {
            if (_v == null) _v = GetComponent<CharacterView>();
            if (_v == null || _m == _v.Hero) return;
            _m = _v.Hero; _ok = false; _measured = false; _accs.Clear(); _accBound = false;
        }

        // The long prop in either hand, from the skinned meshes: the hand with the most vertices past PropDrop.MinFar wins.
        void Measure()
        {
            _measured = true;
            if (_m == null || _m.Root == null) return;
            PropDrop.Prop best = default; Transform bestHand = null; Matrix4x4 bestBind = default;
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
                    var verts = mesh.vertices; var bw = mesh.boneWeights; var offsets = new List<V3>();
                    for (int v = 0; v < verts.Length && v < bw.Length; v++)
                    {
                        var w = bw[v]; int b = w.boneIndex0; float top = w.weight0;
                        if (w.weight1 > top) { top = w.weight1; b = w.boneIndex1; }
                        if (w.weight2 > top) { top = w.weight2; b = w.boneIndex2; }
                        if (w.weight3 > top) { b = w.boneIndex3; }
                        if (!own.Contains(b)) continue;
                        var d = verts[v] - joint; offsets.Add(new V3(d.x, d.y, d.z));
                    }
                    if (PropDrop.Measure(offsets, out var p) && p.Verts > best.Verts) { best = p; bestHand = bones[h]; bestBind = bind; }
                }
            if (bestHand == null) return;
            // mesh-space axis into the hand bone's own frame (what its localToWorldMatrix maps to the world)
            _axis = bestBind.MultiplyVector(new Vector3((float)best.Axis.X, (float)best.Axis.Y, (float)best.Axis.Z)).normalized;
            _reach = (float)best.Reach; _hand = bestHand; _ok = true;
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
                    var cur = a.Bone.localToWorldMatrix.MultiplyVector(a.Axis).normalized;
                    var side = Vector3.Dot(a.Bone.position - root.position, root.right) >= 0 ? root.right : -root.right;
                    float y = a.Bone.position.y - root.position.y;
                    var t = PropDrop.Lay(new V3(side.x, side.y, side.z), new V3(side.x, side.y, side.z), y, a.Reach * scale);
                    var target = new Vector3((float)t.X, (float)t.Y, (float)t.Z);
                    a.Bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, target), e) * a.Bone.rotation;
                }
            }
        }

        void LateUpdate()
        {
            Bind();
            if (_m == null) return;
            string cur = _m.Current;
            bool down = cur != null && (System.Array.IndexOf(_m.Style.Death ?? new string[0], cur) >= 0 || cur == _m.Style.Defeat);
            _w = Mathf.MoveTowards(_w, down ? 1f : 0f, Time.deltaTime / (float)PropDrop.Fade);
            if (_m.Posed) _w = down ? 1f : 0f;   // a frozen frame (the clip tour) shows the settled layer, as play does after the ease
            AccessoriesTick(down);
            if (_w <= 0.001f || !PropDrop.On(_v.Unit.Template.Id)) return;
            if (!_measured) Measure();
            if (!_ok || _hand == null) return;
            var a = _hand.localToWorldMatrix.MultiplyVector(_axis).normalized;
            float scale = _m.Root.transform.lossyScale.y, handY = _hand.position.y - transform.position.y;
            var side = transform.right;
            var t = PropDrop.Lay(new V3(a.x, a.y, a.z), new V3(side.x, side.y, side.z), handY, _reach * scale);
            var target = new Vector3((float)t.X, (float)t.Y, (float)t.Z);
            float e = _w * _w * (3f - 2f * _w);
            _hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, target), e) * _hand.rotation;
        }
    }
}
