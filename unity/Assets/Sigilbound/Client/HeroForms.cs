// Two-form heroes on screen (Ashmira, docs/sigilbound/design/ASHMIRA_FORMS.md). The model carries both hand items on swap
// bones under hand_r: acc_form1 (the pomegranate) and acc_form2 (the seed-blade), each item bound 100% to its bone. The
// inactive form's bone is scaled to zero (side-session hand-over from the art session). Every model starts in form 1
// (HeroModels.Reveal); a battle view follows its unit's form (CharacterView.Update), which Core.Battle switches.
using UnityEngine;

namespace Sigilbound.Client
{
    public static class HeroForms
    {
        public const string Form1Bone = "acc_form1", Form2Bone = "acc_form2";

        // Shows form 1 or 2's hand item on a model; false when the model has no form bones (every one-form hero).
        public static bool Show(Transform root, int form)
        {
            if (root == null) return false;
            var a = BodyShaper.Find(root, Form1Bone); var b = BodyShaper.Find(root, Form2Bone);
            if (a == null && b == null) return false;
            if (a != null) a.localScale = form == 2 ? Vector3.zero : Vector3.one;
            if (b != null) b.localScale = form == 2 ? Vector3.one : Vector3.zero;
            return true;
        }
    }
}
