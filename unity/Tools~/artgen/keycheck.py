"""Checks that the art pipeline's keys work, without spending credit and without printing them.

    python keycheck.py        -> one PASS/FAIL line per key; exit code 1 if any fails

Gemini: lists models on the OpenAI-compatible endpoint (free). fal.ai: asks the queue for the status of a request
id that doesn't exist; a rejected key answers 401/403, an accepted one 404/422 (free, nothing is queued).
"""
import os, sys, urllib.request, urllib.error
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import localkeys


def status(url, headers):
    try:
        return urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30).status
    except urllib.error.HTTPError as e:
        return e.code
    except Exception as e:  # network down, DNS, proxy
        return "no connection (" + type(e).__name__ + ")"


ok = True
g = localkeys.get("GEMINI_API_KEY", None)
if not g:
    print("FAIL  Gemini key: not set"); ok = False
else:
    s = status("https://generativelanguage.googleapis.com/v1beta/openai/models", {"Authorization": "Bearer " + g})
    good = s == 200
    print(("PASS" if good else "FAIL") + f"  Gemini key: HTTP {s}" + ("" if good else " (expected 200)")); ok &= good

f = localkeys.get("FAL_KEY", None)
if not f:
    print("FAIL  fal.ai key: not set"); ok = False
else:
    s = status("https://queue.fal.run/fal-ai/trellis/requests/00000000-0000-0000-0000-000000000000/status",
               {"Authorization": "Key " + f})
    good = isinstance(s, int) and s not in (401, 403) and s < 500
    hint = ""
    if not good and ":" not in f:  # fal keys are "<key id>:<key secret>"; a paste of only one half is rejected
        hint = " - the saved key has no ':' so it looks incomplete; paste the whole key (id:secret) from fal.ai"
    print(("PASS" if good else "FAIL") + f"  fal.ai key: HTTP {s}" + ("" if good else " (401/403 = key rejected)") + hint); ok &= good

sys.exit(0 if ok else 1)
