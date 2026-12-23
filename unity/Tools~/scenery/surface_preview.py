# A quick look at a stage's surfaces and foliage without Unity (OpenGL on the CPU, a few seconds a picture): the generated
# layout, the painted ground, the props' ramp and a GLSL mirror of Client/Shaders/SigilScenery.shader. Not used by the game;
# the proof is still a real build (L004). Needs moderngl, numpy and Pillow, and Mesa's EGL.
#   dotnet run --project unity/Tests~ -c Release -- surfaces DIR CHAPTER STAGE [tier]     (from 0)
#   python surface_preview.py DIR OUT.jpg [camera] [plain] [zoom X Y W]     camera: angle (default), classic, front ...
import json, math, os, struct, sys
import numpy as np
import moderngl
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import paint as P
SURF = os.path.join(HERE, "..", "..", "Assets", "Resources", "Surfaces")
W, H = 1600, 900
AG, K = 0.46, 0.55

VS = """#version 330
uniform mat4 VP, M; uniform float scale, shift; uniform mat4 SM;
in vec3 pos; in vec3 nrm; in vec2 uv; in vec4 card;
out vec3 ws, n, pT, nT; out vec2 u; out vec3 c; out vec4 sh;
void main(){ vec4 w = M*vec4(pos,1); ws=w.xyz; n=mat3(M)*nrm/scale; pT=pos*scale; nT=nrm; u=uv; c=vec3(card.x+(card.y<0.5?shift:0.0),card.y,card.w); sh=SM*w; gl_Position=VP*w; }"""
FS = """#version 330
in vec3 ws, n, pT, nT; in vec2 u; in vec3 c; in vec4 sh; out vec4 o;
uniform sampler2D base, s0, s1, s2, s3, leafmap; uniform sampler2DShadow smap;
uniform vec4 tiles; uniform float relief, wet, gloss0; uniform int mode; // 0 plain, 1 ground, 2 prop, 3 ground-coloured cards
uniform vec3 sunDir, sunCol, amb, fog, eye, tint; uniform vec2 fogR;
vec2 bend(vec4 s){ return (s.ag*2.0-1.0)*relief; }
vec4 pick(int k, vec2 q, vec2 dx, vec2 dy){ return k==1?textureGrad(s0,q,dx,dy):k==2?textureGrad(s1,q,dx,dy):k==3?textureGrad(s2,q,dx,dy):textureGrad(s3,q,dx,dy); }
void main(){
  vec4 p = texture(base,u); vec3 alb = p.rgb*tint; vec3 N = normalize(n); float value=1, hgt=0.5, thru=0, occ=1, gl=gloss0;
  if (c.z>0.5){ vec4 l=texture(leafmap,c.xy); float cov=clamp((l.a-0.42)/max(fwidth(l.a),1e-3)+0.5,0,1); if(cov<0.5) discard; value=0.35+1.45*l.r*(mode==3?1.3:1.0); thru=l.g; }
  else if (mode==1){
    vec2 q=ws.xz, f=vec2(q.x*0.819-q.y*0.574,q.x*0.574+q.y*0.819);
    vec4 a=texture(s0,q/tiles.x), m=texture(s0,f/(tiles.x*3.7)+0.31), b=texture(s1,q/tiles.y+0.17);
    float w=clamp((p.a*2-1+(b.b-a.b)*0.7+(m.r-0.5)*0.5)*2.2+0.5,0,1); vec4 s=mix(a,b,w);
    value=s.r*2*mix(0.78,1.22,m.r); hgt=s.b; vec2 d=bend(s)+bend(m)*0.35; N=normalize(N+vec3(d.x,0,d.y));
    float pool=smoothstep(0.42,0.22,hgt)*wet; alb*=1-0.3*pool; gl=mix(gloss0+0.12*wet,0.72,pool); N=normalize(mix(N,vec3(0,1,0),pool*0.8)); occ=mix(0.72,1.0,smoothstep(0.05,0.5,hgt)); }
  else if (mode==2){ int k=int(round(p.a*4)); if(k>0){
    float t=k==1?tiles.x:k==2?tiles.y:k==3?tiles.z:tiles.w; vec3 q=pT/t, w=pow(abs(normalize(nT)),vec3(4)); w/=w.x+w.y+w.z; vec3 dx=dFdx(q), dy=dFdy(q);
    vec4 x=pick(k,q.zy,dx.zy,dy.zy), y=pick(k,q.xz,dx.xz,dy.xz), z=pick(k,q.xy,dx.xy,dy.xy), s=x*w.x+y*w.y+z*w.z;
    value=s.r*2; hgt=s.b; vec2 bx=bend(x)*w.x, by=bend(y)*w.y, bz=bend(z)*w.z; N=normalize(N+vec3(by.x+bz.x,bx.y+bz.y,bx.x+by.y)); occ=mix(0.65,1.0,smoothstep(0.05,0.5,hgt)); gl=gloss0+0.12*hgt; } }
  alb*=value; vec3 V=normalize(eye-ws), L=-sunDir, Hv=normalize(V+L);
  vec3 q=sh.xyz/sh.w*0.5+0.5; float s=0; if(q.x>0&&q.x<1&&q.y>0&&q.y<1) for(int i=-1;i<2;i++)for(int j=-1;j<2;j++) s+=texture(smap,vec3(q.xy+vec2(i,j)/2048.0,q.z-0.0015))/9.0; else s=1; s=mix(1,s,0.82);
  float r=1-gl; r=max(r*r,0.04); float nh=max(dot(N,Hv),0), D=r*r/pow(nh*nh*(r*r-1)+1.0001,2.0);
  vec3 col=alb*amb*(0.75+0.35*N.y)*occ + (alb+0.04*D*0.25/max(0.1,pow(max(dot(L,Hv),0.1),2.0)*(r+0.5)))*sunCol*max(dot(N,L),0)*s;
  if(c.z>0.5) col+=alb*sunCol*((max(dot(-N,L),0)*0.45+pow(max(dot(-V,L),0),4)*0.55)*thru*mix(0.35,1.0,s)*0.6);
  float f=clamp((length(eye-ws)-fogR.x)/(fogR.y-fogR.x),0,1); col=mix(col,fog,f);
  o=vec4(pow(clamp(col,0,1),vec3(1/2.2)),1); }"""


def look(eye, at, up=(0, 1, 0)):
    f = np.array(at, float) - eye; f /= np.linalg.norm(f); s = np.cross(up, f); s /= np.linalg.norm(s); u = np.cross(f, s)   # Unity: left-handed
    m = np.eye(4); m[0, :3], m[1, :3], m[2, :3] = s, u, f; m[:3, 3] = -m[:3, :3] @ np.array(eye, float); return m


def persp(fov, asp, n=0.3, f=200):
    t = 1 / math.tan(math.radians(fov) / 2); m = np.zeros((4, 4)); m[0, 0] = t / asp; m[1, 1] = t; m[2, 2] = (f + n) / (f - n); m[2, 3] = -2 * f * n / (f - n); m[3, 2] = 1; return m


def main():
    d, out = sys.argv[1], sys.argv[2]; rest = sys.argv[3:]; plain = "plain" in rest; cam_name = next((a for a in rest if a.isalpha() and a not in ("plain", "zoom")), "angle")
    S = json.load(open(os.path.join(d, "surfaces.json"))); b = open(os.path.join(d, "meshes.bin"), "rb").read(); o = 4; meshes = {}
    for _ in range(struct.unpack_from("<i", b)[0]):
        ln, = struct.unpack_from("<i", b, o); name = b[o + 4:o + 4 + ln].decode(); o += 4 + ln; vc, ic = struct.unpack_from("<2i", b, o); o += 8
        meshes[name] = (np.frombuffer(b, "<f4", vc * 12, o).reshape(vc, 12), np.frombuffer(b, "<i4", ic, o + vc * 48)); o += vc * 48 + ic * 4
    names = json.loads(os.environ.get("STAGE", "null")) or [int(x) for x in open(os.path.join(d, "stage.txt")).read().split()]
    st = next(s for s in json.load(open(os.path.join(d, "layouts.json"))) if s["chapter"] == names[0] and s["stage"] == names[1]); li = st["light"]
    h = P.hexc; lin = lambda c: np.asarray(c, float) ** 2.2
    # ---- the painted ground (alpha: how worn), the ramp (alpha: the surface class)
    ext = 45; n = 256; xs = -(np.arange(n) / (n - 1) * 2 - 1) * ext; X, Z = np.meshgrid(xs, xs)
    top, bot, sil = h(S["top"]), h(S["bot"]), h(S["sil"]); bot = P.lerp(bot, sil * 1.6, li["dusk"]); sun = P.lerp(bot, np.ones(3), 0.45)
    spots = (*(h(S["leaves"][-1]) * AG), 0.35) if S["leaves"] else None
    g = P.ground(h(S["grass"]) * AG, h(S["grass2"]) * AG, h(S["wornc"]) * AG * 0.9, h(S["rock"]) * 0.5, seed=(st["chapter"] * 7 + st["stage"]) % 97, flag=S["flag"], wet=h(S["wornc"]) * 0.25,
                 water_z=st["water"] if st["water"] > 0 else None, horizon=P.lerp(h(S["hill"]) * AG, bot * 0.6, 0.5), path=st["path"], world=li["world"], lane=li["lane"], spots=spots)
    e = np.sqrt((X / 5.4) ** 2 + ((Z - 0.6) / 5.0) ** 2); worn = P.smooth(1.42, 1.0, e + (P.fbm(X * 0.8, Z * 0.8, 41, 3) - 0.5) * 0.35); pd = np.full_like(X, 9.0)
    for (ax, az), (bx, bz) in zip(st["path"][:-1], st["path"][1:]):
        dx, dz = bx - ax, bz - az; u = np.clip(((X - ax) * dx + (Z - az) * dz) / max(1e-6, dx * dx + dz * dz), 0, 1); pd = np.minimum(pd, np.hypot(X - ax - dx * u, Z - az - dz * u))
    worn = np.maximum(worn, P.smooth(1.5, 0.9, pd + (P.fbm(X * 0.7, Z * 0.7, 101, 2) - 0.5) * 0.7))
    lv = S["leaves"] or [S["tuft"]]; sr = S["strata"]; mix = P.lerp; gl = 1.45 if S["glowLeaves"] else 1
    rows = [h(S["bark"])] + [h(lv[i % len(lv)]) * gl for i in range(3)] + [h(sr[0] if sr else S["rock"])]
    rows += [mix(h(S["tuft"]), rows[4], 0.35), mix(h(S["bark"]) * 1.35, h(S["wornc"]), 0.3), h(sr[2]) if sr else mix(h(S["rock"]), h(S["wornc"]), 0.35) * 1.08, h(S["cloth"]), h("#3c3a40"), h(S["mote"]) * 0.5, h("#d8cdb0"),
             mix(h(S["tuft"]), h(S["wornc"]), 0.3), h(sr[1]) if sr else h(S["hill"]), h("#c9a24a"), h("#2a1a14")]
    rows = [r * K * li["world"] for r in rows]; far = [np.clip(mix(r, sil, 0.55) * 0.7, 0, 1) for r in rows]
    ctx = moderngl.create_standalone_context(backend="egl"); ctx.enable(moderngl.DEPTH_TEST)
    def tex(a, mips=False, srgb=True, rep=False):
        a = np.clip(np.asarray(a, np.float32), 0, 1); a = np.dstack([a[..., :3] ** 2.2 if srgb else a[..., :3], a[..., 3] if a.shape[2] > 3 else np.ones(a.shape[:2])]).astype("f4")
        t = ctx.texture((a.shape[1], a.shape[0]), 4, a.tobytes(), dtype="f4"); t.repeat_x = t.repeat_y = rep
        if mips: t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 1
        return t
    surf = lambda nm: tex(np.asarray(Image.open(os.path.join(SURF, nm + ".png")))[::-1] / 255.0, True, False, True)
    ramp = lambda r: tex(np.dstack([P.ramp(r, sil, sun), np.repeat(np.repeat(np.array(S["classes"]) / 4.0, 4)[:, None], 64, 1)]))
    T = dict(ground=tex(np.dstack([g, worn]), True), near=ramp(rows), far=ramp(far), base=surf(S["base"]), worn=surf(S["worn"]), rock=surf("rock"), stone=surf("stone"), bark=surf("bark"), wood=surf("wood"), leaves=surf("leaves"))
    prog = ctx.program(VS, FS); shp = ctx.program("#version 330\nuniform mat4 SM,M; uniform float shift; in vec3 pos; in vec4 card; out vec3 c; void main(){c=vec3(card.x+(card.y<0.5?shift:0.0),card.y,card.w);gl_Position=SM*M*vec4(pos,1);}",
                                                  "#version 330\nin vec3 c; uniform sampler2D leafmap; void main(){ if(c.z>0.5&&texture(leafmap,c.xy).a<0.42) discard; }")
    def put(p, k, v):
        if k in p: p[k].write(np.asarray(v, "f4").T.tobytes()) if getattr(v, "ndim", 0) == 2 else p[k].__setattr__("value", v)
    # ---- meshes
    hs = np.array(st["heights"]).reshape(46, 46); gv = []
    for iz in range(46):
        for ix in range(46):
            x, z = -45 + ix * 2, -45 + iz * 2; gx = (hs[iz, min(ix + 1, 45)] - hs[iz, max(ix - 1, 0)]) / 4; gz = (hs[min(iz + 1, 45), ix] - hs[max(iz - 1, 0), ix]) / 4; nn = np.array([-gx, 1, -gz]); nn /= np.linalg.norm(nn)
            gv.append([x, hs[iz, ix], z, *nn, (1 - x / 45) / 2, (1 - z / 45) / 2, 0, 0, 0, 0])
    gi = [k for iz in range(45) for ix in range(45) for a in [iz * 46 + ix] for k in (a, a + 46, a + 47, a, a + 47, a + 1)]
    def vaos(v, i):
        vb, ib = ctx.buffer(v.astype("f4").tobytes()), ctx.buffer(np.asarray(i, "i4").tobytes()); return ctx.vertex_array(prog, [(vb, "3f 3f 2f 4f", "pos", "nrm", "uv", "card")], ib), ctx.vertex_array(shp, [(vb, "3f 20x 4f", "pos", "card")], ib)
    draws = [(vaos(np.array(gv), gi), np.eye(4), 1.0, "ground", 1)]; cache = {}
    if len(meshes["@meadow"][0]) and not plain:
        v = meshes["@meadow"][0].copy(); v[:, 6] = (1 - v[:, 0] / 45) / 2; v[:, 7] = (1 - v[:, 2] / 45) / 2; draws.append((vaos(v, meshes["@meadow"][1]), np.eye(4), 1.0, "ground", 3))
    for it in st["items"]:
        m = meshes.get(it["mesh"])
        if m is None: continue
        if it["mesh"] not in cache:
            v = m[0].copy(); v[:, 7] = (v[:, 7] + 0.5) / 16; cache[it["mesh"]] = vaos(v, m[1])
        a = math.radians(it["yaw"]); s = it["s"]; M = np.array([[math.cos(a) * s, 0, math.sin(a) * s, it["x"]], [0, s, 0, it["y"]], [-math.sin(a) * s, 0, math.cos(a) * s, it["z"]], [0, 0, 0, 1]])
        draws.append((cache[it["mesh"]], M, s, "far" if it["far"] or it["layer"] == "Skyline" else "near", 2))
    # ---- the battle's light (Core/BattleLight) and camera
    p, y = math.radians(44), math.radians(35); sd = np.array([math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p)])
    ortho = np.diag([1 / 24, 1 / 24, 1 / 60, 1.0]); SMx = ortho @ look(-sd * 30, (0, 0, 0))
    k = next(c for c in st["cams"] if c["name"].startswith(cam_name + "@1.78")); eye = np.array(k["eye"], float); VP = persp(k["fov"], W / H) @ look(eye, k["target"])
    night = li["mood"] == "Night"
    sm = ctx.depth_texture((2048, 2048)); sm.compare_func = "<="; sf = ctx.framebuffer(depth_attachment=sm); sf.use(); sf.clear(); T["leaves"].use(5); shp["leafmap"] = 5
    put(shp, "SM", SMx); put(shp, "shift", 0.5 if S["blossom"] else 0.0)
    for (_, va), M, s, mt, mode in draws[1:]:
        if mode == 3: continue
        put(shp, "M", M); va.render()
    fb = ctx.framebuffer([ctx.renderbuffer((W, H), 4, samples=4)], ctx.depth_renderbuffer((W, H), samples=4)); fb.use(); fb.clear(*bot, 1.0)
    for i, nm in enumerate(("base", "s0", "s1", "s2", "s3", "leafmap", "smap")): put(prog, nm, i)
    T["leaves"].use(5); sm.use(6)
    lum = 1.28 if not night else 1.6
    for kk, v in dict(VP=VP, SM=SMx, shift=0.5 if S["blossom"] else 0.0, sunDir=tuple(sd), sunCol=tuple(np.array([1, .93, .82]) * max(1.45, li["sun"] * 1.65) * (0.55 if night else 1.0)), amb=tuple((lin(bot) * 0.5 + 0.3) * (0.6 if night else 1)), fog=tuple(lin(bot)), eye=tuple(eye), fogR=(li["fogNear"], li["fogFar"])).items(): put(prog, kk, v)
    for (va, _), M, s, mt, mode in draws:
        g_ = mode in (1, 3); T[mt].use(0)
        for i, nm in enumerate(("base", "worn", "bark", "wood") if g_ else ("rock", "stone", "bark", "wood")): T[nm].use(1 + i)
        put(prog, "M", M); put(prog, "scale", s); put(prog, "mode", 0 if plain and mode != 3 else mode); put(prog, "tint", (lum,) * 3 if g_ else (1.0, 1.0, 1.0)); put(prog, "gloss0", 0.08 if g_ else 0.12)
        put(prog, "relief", S["relief"]); put(prog, "wet", S["wet"]); put(prog, "tiles", (S["baseTile"], S["wornTile"], 1.0, 1.0) if g_ else tuple(S["propTile"][1:]))
        va.render()
    o2 = ctx.framebuffer([ctx.renderbuffer((W, H), 4)]); ctx.copy_framebuffer(o2, fb); im = Image.frombytes("RGB", (W, H), o2.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM)
    if "zoom" in rest: x, y0, w = map(int, rest[rest.index("zoom") + 1:][:3]); im = im.crop((x, y0, x + w, y0 + w * 9 // 16)).resize((W, H), Image.LANCZOS)
    im.save(out, quality=90); print("wrote", out)


main()
