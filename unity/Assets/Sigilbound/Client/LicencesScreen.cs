// Settings > Credits > Licences (PLAN step 147, review R24): every credit and the full text of each licence the
// game ships under (CC0, MIT, Apache 2.0, SIL OFL), read from Resources/Licences.txt (Core/LicenceText.cs splits
// it). Tests~/CreditsTests.cs checks the file names every credit of the three CREDITS.md coverage tables. Drawn
// paragraph by paragraph and only where visible: the licence texts are ~17k characters, more than one IMGUI label
// should carry. Body text is 12 points through Ui.Text (rich text: CreditsTests keeps angle brackets out of the file).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        List<LicenceText.Para> _licParas;
        float[] _licH;            // each paragraph's height at _licW and _licGrow
        float _licW = -1, _licGrow = -1, _licTotal;
        Vector2 _licScroll;
        static readonly GUIContent _licGc = new GUIContent();

        public void OpenLicences()
        {
            if (_licParas == null)
            {
                var ta = Resources.Load<TextAsset>("Licences");
                _licParas = LicenceText.Parse(ta != null ? ta.text : "The licences file is missing from this build.");
            }
            _licScroll = Vector2.zero; _licW = -1;
            InfoModal("Licences", Mathf.Min(Ui.Safe.height - 40, 740), DrawLicences);
        }

        void DrawLicences(Rect outer)
        {
            float t = Mathf.Max(44, Ui.Tap);
            var view = new Rect(outer.x, outer.y, outer.width, outer.height - t - 10);
            float w = view.width - 1;
            if (_licH == null || _licH.Length != _licParas.Count || !Mathf.Approximately(_licW, w) || !Mathf.Approximately(_licGrow, Ui.TextGrow))
            {
                _licW = w; _licGrow = Ui.TextGrow; _licH = new float[_licParas.Count]; _licTotal = 0;
                for (int i = 0; i < _licParas.Count; i++)
                {
                    var p = _licParas[i];
                    _licGc.text = p.Text;
                    _licH[i] = p.Heading ? 28 * Ui.TextGrow + 12 : Ui.Label(12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true).CalcHeight(_licGc, w) + 8;
                    _licTotal += _licH[i];
                }
            }
            _licScroll = Scroller.Begin(view, _licScroll, _licTotal);
            float y = 0;
            for (int i = 0; i < _licParas.Count; i++)
            {
                float h = _licH[i];
                if (y + h >= _licScroll.y && y <= _licScroll.y + view.height) // only what is on screen
                {
                    var p = _licParas[i];
                    if (p.Heading)
                    {
                        float hh = 28 * Ui.TextGrow;
                        Ui.Heading(new Rect(0, y + 4, w, hh), p.Text, 16);
                        Ui.GoldRule(new Rect(0, y + 4 + hh, w, 2));
                    }
                    else Ui.Text(new Rect(0, y, w, h - 8), p.Text, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                }
                y += h;
            }
            Scroller.End();
            if (_licTotal > view.height + 1 && _licScroll.y < _licTotal - view.height - 1) // more below
                GUI.DrawTexture(new Rect(view.x, view.yMax - 18, view.width, 18), Ui.GradientTex(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.45f), null, 2));
            if (ModalFooter(outer, "Back to settings")) OpenSettings();
        }
    }
}
