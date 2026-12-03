"""Gemini image generation through Google's OpenAI-compatible images endpoint (~4 US cents an image).

    python3 gemini_image.py gemini-2.5-flash-image PROMPT_FILE OUT_PREFIX [n]   -> OUT_PREFIX_1.png ...

The Gemini API key is a network secret saved on the cloud environment for generativelanguage.googleapis.com;
the proxy injects it (Authorization: Bearer), replacing the placeholder below. On the owner's laptop there is no
proxy: GEMINI_API_KEY comes from the environment or ~/.sigilbound/art-keys.env (tools/art-setup.ps1, localkeys.py).
Never paste a key here.
"""
import sys, os, json, base64, urllib.request, urllib.error
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import localkeys
model, pf, out = sys.argv[1:4]; n = int(sys.argv[4]) if len(sys.argv) > 4 else 1
body = {"model": model, "prompt": open(pf, encoding="utf-8").read(), "n": n, "response_format": "b64_json"}
r = urllib.request.Request("https://generativelanguage.googleapis.com/v1beta/openai/images/generations", json.dumps(body).encode(),
                           {"Content-Type": "application/json", "Authorization": "Bearer " + localkeys.get("GEMINI_API_KEY")})
try: d = json.load(urllib.request.urlopen(r, timeout=300))
except urllib.error.HTTPError as e: sys.exit(f"HTTP {e.code} {e.read().decode()[:600]}")
for i, im in enumerate(d.get("data", []), 1):
    open(f"{out}_{i}.png", "wb").write(base64.b64decode(im["b64_json"])); print("saved", f"{out}_{i}.png")
if not d.get("data"): print(json.dumps(d)[:600])
