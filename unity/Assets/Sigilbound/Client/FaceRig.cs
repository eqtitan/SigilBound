// Drives a hero's face blend shapes (PLAN step 154 tool 2): Core.FaceExpressions decides the weights (idle blinks every
// 3-6 s, Pain on a hit, Cheer on victory, Dead on death), this applies them in LateUpdate, after the clips. Attach() adds
// it only when the model has the face rig's shapes (Tools~/models/face-rig.mjs), so heroes without one cost nothing.
// The renderer's mesh can change (the LOD swap, HeroModels.BuildLodMesh copies the shapes onto it), so the shape
// indices are looked up again whenever the mesh changes.
// Hooks: CharacterView.Hit/Win/Die/Revived call Set. The animation session's hooks (PR #37 plan F) share this API.
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class FaceRig : MonoBehaviour
    {
        SkinnedMeshRenderer[] _renderers;
        Mesh[] _meshes;
        int[][] _index;
        float[][] _full;
        FaceExpressions _face;
        readonly float[] _w = new float[4];

        public FaceExpression Current => _face != null ? _face.Current : FaceExpression.Neutral;

        // The FaceRig of a hero model, or null when its meshes have no face rig.
        public static FaceRig Attach(GameObject root)
        {
            if (root == null) return null;
            var rs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool any = false;
            foreach (var r in rs) if (r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex(FaceExpressions.Shapes[0]) >= 0) any = true;
            if (!any) return null;
            var f = root.GetComponent<FaceRig>();
            if (f == null) f = root.AddComponent<FaceRig>();   // not ??: Unity objects compare to null by their own == (L066)
            f._renderers = rs;
            f._meshes = new Mesh[rs.Length];
            f._index = new int[rs.Length][];
            f._full = new float[rs.Length][];
            f._face = new FaceExpressions(root.GetInstanceID());
            return f;
        }

        // The weight at which a shape is fully on: its last frame's weight. glTFast adds each morph target as one frame at
        // weight 1 (not Unity's usual 100); a weight past it extrapolates, so 100 threw the face 100x too far (real build
        // 46584265464: metre-long spikes from the head).
        public static float FullWeight(Mesh mesh, int shape) => mesh.GetBlendShapeFrameWeight(shape, mesh.GetBlendShapeFrameCount(shape) - 1);

        public void Set(FaceExpression e, float seconds = 0f) { if (_face != null) _face.Set(e, seconds); }

        void LateUpdate()
        {
            if (_face == null) return;
            _face.Step(Time.deltaTime, _w);
            for (int r = 0; r < _renderers.Length; r++)
            {
                var smr = _renderers[r];
                if (smr == null) continue;
                var mesh = smr.sharedMesh;
                if (mesh != _meshes[r])
                {
                    _meshes[r] = mesh;
                    _index[r] = new int[4];
                    _full[r] = new float[4];
                    for (int i = 0; i < 4; i++) { _index[r][i] = mesh != null ? mesh.GetBlendShapeIndex(FaceExpressions.Shapes[i]) : -1; _full[r][i] = _index[r][i] >= 0 ? FullWeight(mesh, _index[r][i]) : 0f; }
                }
                for (int i = 0; i < 4; i++) if (_index[r][i] >= 0) smr.SetBlendShapeWeight(_index[r][i], _w[i] * _full[r][i]);
            }
        }
    }
}
