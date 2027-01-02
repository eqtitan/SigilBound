"""Bakes the sky's cloud sheet: a layer of cumulus marched in 3D from the arena's centre, lit by a high side sun.
Free and repeatable (numpy-style code on torch, fixed seed). Output: RGBA, R = light on the cloud, A = coverage; the game tints it.
u = azimuth (360 degrees, wraps), v = elevation 0 to 55 degrees (bottom to top).  Run: python clouds.py out.png [width] [height]"""
import sys, math, torch
from PIL import Image
out = sys.argv[1]; W = int(sys.argv[2]) if len(sys.argv) > 2 else 4096; H = int(sys.argv[3]) if len(sys.argv) > 3 else 512
dev = 'cuda' if torch.cuda.is_available() else 'cpu'
g = torch.Generator().manual_seed(11)
N = 64
lat = torch.rand(1, 1, N, N, N, generator=g).to(dev)
lat = torch.nn.functional.pad(lat, (0, 1, 0, 1, 0, 1), mode='circular')          # wraps: sampled with fractional coordinates
def noise(p):                                                                     # p: (...,3) in lattice cells
    q = torch.remainder(p, N); q = q.floor() + (q - q.floor()) ** 2 * (3 - 2 * (q - q.floor()))
    s = q.reshape(1, 1, 1, -1, 3) / N * 2 - 1
    return torch.nn.functional.grid_sample(lat, s, mode='bilinear', align_corners=True).reshape(p.shape[:-1])
def fbm(p, o):
    a, s, n = 0.5, 0, 0
    for i in range(o): s = s + a * noise(p); n += a; a *= 0.5; p = p * 2.03 + 17.1
    return s / n
BASE, TOP = 1.0, 2.3                                                              # km
def density(p, o=6):
    h = (p[..., 1] - BASE) / (TOP - BASE)
    big = fbm(torch.stack((p[..., 0] * 0.62, torch.zeros_like(h) + 3.3, p[..., 2] * 0.62), -1), 3)   # where the clouds stand
    cover = torch.clamp((big - 0.535) * 6.5, 0, 1)
    shape = fbm(p * torch.tensor([3.1, 3.4, 3.1], device=dev), o)
    prof = torch.clamp(h * 9, 0, 1) * torch.clamp((cover * 1.05 - h) * 2.6, 0, 1)                   # flat foot, domed top
    return torch.clamp(prof * 1.15 + (shape - 0.5) * 2.5 * torch.clamp(prof * 3, 0, 1) - 0.42, 0, 1) * ((h > 0) & (h < 1))
img = torch.zeros(H, W, 2)
C = 256
for x0 in range(0, W, C):
    az = (torch.arange(x0, min(W, x0 + C), device=dev) + 0.5) / W * 2 * math.pi
    el = (H - 0.5 - torch.arange(H, device=dev)) / H * math.radians(55); el = torch.clamp(el, min=math.radians(1.2))
    E, A = torch.meshgrid(el, az, indexing='ij')
    d = torch.stack((torch.sin(A) * torch.cos(E), torch.sin(E), torch.cos(A) * torch.cos(E)), -1)
    side = torch.stack((-torch.cos(A), torch.zeros_like(A), torch.sin(A)), -1)     # the sun stands up and to the left of every view
    L = side * 0.62 + torch.tensor([0., 0.72, 0.], device=dev) - d * 0.3; L = L / L.norm(dim=-1, keepdim=True)
    t0, t1 = BASE / d[..., 1], TOP / d[..., 1]; t1 = torch.minimum(t1, t0 + 7)
    jit = torch.rand(t0.shape, device=dev)                                         # hides the march's steps
    S = 84; dt = (t1 - t0) / S; tr = torch.ones_like(t0); lit = torch.zeros_like(t0)
    for s in range(S):
        p = d * (t0 + dt * (s + jit)).unsqueeze(-1) + torch.tensor([40., 0., 40.], device=dev)
        r = density(p)
        if r.max() <= 0: continue
        od = 0
        for k, st in enumerate((0.05, 0.12, 0.22, 0.38)): od = od + density(p + L * st, 4) * (0.07, 0.1, 0.13, 0.2)[k]
        sun = 0.72 * torch.exp(-od * 9) + 0.28 * torch.exp(-od * 2.2)
        h = torch.clamp((p[..., 1] - BASE) / (TOP - BASE), 0, 1)
        val = 0.16 + 0.22 * h + 0.9 * sun * (1 - 0.45 * torch.exp(-r * 7))
        a = 1 - torch.exp(-r * dt * 16); lit += tr * a * val; tr *= 1 - a
    cov = 1 - tr
    far = torch.clamp((t0 - 5) / 22, 0, 1)                                          # far clouds sink into the haze
    img[:, x0:x0 + C, 0] = (lit / torch.clamp(cov, min=1e-3)).cpu(); img[:, x0:x0 + C, 1] = (cov * (1 - far * 0.75) * torch.clamp((torch.rad2deg(E) - 1.6) / 2.5, 0, 1)).cpu()
l = torch.clamp(img[..., 0], 0, 1.1) / 1.1; a = torch.clamp(img[..., 1], 0, 1)
l = torch.where(a > 0.004, l, torch.full_like(l, 0.6))
b = (torch.stack((l, l, l, a), -1) * 255 + 0.5).byte().numpy()
Image.fromarray(b, 'RGBA').save(out)
print('coverage', float(a.mean()))
