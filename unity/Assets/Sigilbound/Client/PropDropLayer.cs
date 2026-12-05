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
        static readonly Regex Finger = new Regex("^(index|middle|ring|pinky|thumb)_0[123]_([lr])$");

        public static void Attach(CharacterView v)
        {
            if (v == null || v.Unit == null || v.Unit.Titan || v.Unit.Template == null || !PropDrop.On(v.Unit.Template.Id)) return;
            if (v.GetComponent<PropDropLayer>() == null) v.gameObject.AddComponent<PropDropLayer>();
        }

        void Bind()
        {
            if (_v == null) _v = GetComponent<CharacterView>();
            if (_v == null || _m == _v.Hero) return;
            _m = _v.Hero; _ok = false; _measured = false;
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

        void LateUpdate()
        {
            Bind();
            if (_m == null) return;
            string cur = _m.Current;
            bool down = cur != null && (System.Array.IndexOf(_m.Style.Death ?? new string[0], cur) >= 0 || cur == _m.Style.Defeat);
            _w = Mathf.MoveTowards(_w, down ? 1f : 0f, Time.deltaTime / (float)PropDrop.Fade);
            if (_m.Posed) _w = down ? 1f : 0f;   // a frozen frame (the clip tour) shows the settled layer, as play does after the ease
            if (_w <= 0.001f) return;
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
