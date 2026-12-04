"""Concept images through fal.ai's hosted Gemini image model (fal-ai/nano-banana, ~4 US cents an image) - the
fallback when the Gemini prepaid credit is depleted (HTTP 402), and the way to pass reference images (the portrait).

    python3 fal_image.py PROMPT_FILE OUT_PREFIX [--ref IMAGE ...] [--n 1] [--endpoint fal-ai/nano-banana]

With --ref the /edit endpoint is used and the images go in as references (identity: face, colours, outfit).
The fal key is the network secret saved on the cloud environment for queue.fal.run; the proxy injects it
(Authorization: Key ...), replacing the placeholder. Never print or commit a key. The request id is kept in
OUT_PREFIX.request so an unclear submit is resumed, not billed twice.
"""
import argparse, base64, json, mimetypes, os, sys, time, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import localkeys  # noqa: F401  (OS certificate store for the CDN download, local keys)
from fal_trellis import call, QUEUE


def data_uri(path):
    mime = mimetypes.guess_type(path)[0] or "image/png"
    return f"data:{mime};base64," + base64.b64encode(open(path, "rb").read()).decode()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("prompt"); ap.add_argument("out")
    ap.add_argument("--ref", nargs="*", default=[]); ap.add_argument("--n", type=int, default=1)
    ap.add_argument("--endpoint", default="fal-ai/nano-banana")
    a = ap.parse_args()
    ep = a.endpoint + ("/edit" if a.ref and not a.endpoint.endswith("/edit") else "")
    rid_file = a.out + ".request"
    if os.path.exists(rid_file):
        sub = json.load(open(rid_file)); print("resuming", sub["request_id"])
    else:
        args = {"prompt": open(a.prompt).read().strip(), "num_images": a.n, "output_format": "png"}
        if a.ref: args["image_urls"] = [data_uri(p) for p in a.ref]
        sub = call(f"{QUEUE}/{ep}", args)
        json.dump({k: sub.get(k) for k in ("request_id", "status_url", "response_url")}, open(rid_file, "w"))
        print("submitted", sub["request_id"])
    t0 = time.time()
    while call(sub["status_url"]).get("status") != "COMPLETED":
        if time.time() - t0 > 600: sys.exit("still running; rerun to keep polling")
        time.sleep(3)
    res = call(sub["response_url"])
    for i, im in enumerate(res.get("images", []), 1):
        u, path = im["url"], f"{a.out}_{i}.png"
        if u.startswith("data:"): open(path, "wb").write(base64.b64decode(u.split(",", 1)[1]))
        else:
            with urllib.request.urlopen(u, timeout=120) as f, open(path, "wb") as o: o.write(f.read())
        print("saved", path)
    if res.get("description"): print("model note:", res["description"][:300])
    os.remove(rid_file)


if __name__ == "__main__":
    main()
