// The play-data consent question (design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md, "Consent"). Asked once per
// wording version through the pop-up queue (Core/PopupQueue Popup.Consent), never on a first launch, never in battle.
// Today it never shows: TelemetryConfig.Upload is false, so there is nothing to consent to (Telemetry.ShouldAsk).
// Rules: "No thanks" and "Share" are the same size and weight (no nudging); closing the dialog any other way is not a
// yes; the answer can be changed in Settings > Privacy.
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        bool _consentDetails;

        void ShowConsent()
        {
            _consentDetails = false;
            Modal(ConsentText.Title, Mathf.Min(Ui.Safe.height - 40, 360), DrawConsent);
        }

        void DrawConsent(Rect b)
        {
            float t = Tap, y = b.y;
            if (!_consentDetails)
            {
                Ui.Text(new Rect(b.x, y, b.width, 70), ConsentText.Body, 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true); y += 72;
                Ui.Text(new Rect(b.x, y, b.width, 40), ConsentText.Never, 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true); y += 42;
                Ui.Text(new Rect(b.x, y, b.width, 22), ConsentText.Later, 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            }
            else
            {
                // Each item takes the height it wraps to plus a gap (portrait QA: a wrapped item's second line sat tight on the next
                // item in fixed 30-unit rows; L368). Rows stay at least 30 as before, so one-line items in landscape keep main's
                // spacing (a tighter list left an empty band above the buttons: run 49471120335); only when those rows would reach
                // the buttons does the gap close, down to 2.
                var st = Ui.Label(12, null, FontStyle.Normal, TextAnchor.UpperLeft, true);
                var hs = ConsentText.Details.Select(d => Mathf.Ceil(st.CalcHeight(new GUIContent(Loc.Show("• " + d)), b.width))).ToArray();
                float room = b.yMax - 2 * t - 8 - 6 - y, gap = Mathf.Clamp((room - hs.Sum()) / Mathf.Max(1, hs.Length - 1), 2, 8);
                bool rows30 = hs.Sum(h => Mathf.Max(30, h + 6)) - 6 <= room;
                for (int i = 0; i < hs.Length; i++) { Ui.Text(new Rect(b.x, y, b.width, hs[i]), "• " + ConsentText.Details[i], 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true); y += rows30 ? Mathf.Max(30, hs[i] + 6) : hs[i] + gap; }
            }
            // A framed button like every menu button (QA 17+18: the Ghost one drew no painted frame), narrower than the two answers.
            float dw = Mathf.Min(b.width, 220);
            if (Ui.Button(new Rect(b.center.x - dw / 2, b.yMax - 2 * t - 8, dw, t), _consentDetails ? "Back" : "What is shared", Ui.Kind.Secondary, 13)) _consentDetails = !_consentDetails;
            float w = (b.width - 8) / 2, by = b.yMax - t;
            // Same kind for both answers: the choice is the player's, the design doesn't lean on it.
            if (Ui.Button(new Rect(b.x, by, w, t), ConsentText.No, Ui.Kind.Secondary, 13)) { TelemetryHooks.SetConsent(false); CloseModal(); Toast("Play data stays off"); }
            if (Ui.Button(new Rect(b.x + w + 8, by, w, t), ConsentText.Yes, Ui.Kind.Secondary, 13)) { TelemetryHooks.SetConsent(true); CloseModal(); Toast("Thanks! Change it any time in Settings"); }
        }
    }
}
