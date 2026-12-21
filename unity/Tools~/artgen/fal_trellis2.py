"""Image -> high-detail textured GLB with fal-ai/trellis-2 ($0.25 at 512, $0.30 at 1024, $0.35 at 1536) through fal's queue.

    python3 fal_trellis2.py IMAGE OUT.glb [--resolution 1536] [--texture 4096] [--verts 500000] [--seed N]

Used where a hero needs a high-detail source to bake normal and AO maps from (MODEL_STANDARD section 9 "Maps": a normal
map "baked from a high-detail source"). The dense mesh is the bake source; the game mesh is decimated from it.
The request id is kept in OUT.request, so an unclear submit is resumed, not billed twice. Never print or commit a key.
"""
import argparse, base64, json, mimetypes, os, sys, time, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import localkeys  # noqa: F401  OS certificate store for the CDN download, local keys (L130)
from fal_trellis import call, QUEUE

ENDPOINT = "fal-ai/trellis-2"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("image"); ap.add_argument("out")
    ap.add_argument("--resolution", type=int, default=1536, choices=[512, 1024, 1536])
    ap.add_argument("--texture", type=int, default=4096, choices=[1024, 2048, 4096])
    ap.add_argument("--verts", type=int, default=500000)  # decimation_target: vertices kept in the dense mesh
    ap.add_argument("--seed", type=int)
    a = ap.parse_args()
    rid_file = a.out + ".request"
    if os.path.exists(rid_file):
        sub = json.load(open(rid_file)); print("resuming", sub["request_id"])
    else:
        mime = mimetypes.guess_type(a.image)[0] or "image/png"
        uri = f"data:{mime};base64," + base64.b64encode(open(a.image, "rb").read()).decode()
        args = {"image_url": uri, "resolution": a.resolution, "texture_size": a.texture, "decimation_target": a.verts}
        if a.seed is not None: args["seed"] = a.seed
        sub = call(f"{QUEUE}/{ENDPOINT}", args)
        json.dump({k: sub.get(k) for k in ("request_id", "status_url", "response_url")}, open(rid_file, "w"))
        print("submitted", sub["request_id"])
    t0 = time.time()
    while True:
        st = call(sub["status_url"]).get("status")
        if st == "COMPLETED": break
        if time.time() - t0 > 1500: sys.exit("still running; rerun to keep polling")
        time.sleep(5)
    res = call(sub["response_url"])
    url = res["model_glb"]["url"]
    with urllib.request.urlopen(url, timeout=300) as r, open(a.out, "wb") as f: f.write(r.read())
    os.remove(rid_file)
    print("saved", a.out, os.path.getsize(a.out), "bytes")


if __name__ == "__main__":
    main()
