# Part the head, with its hair and beard, from the coat along the crease between them (regen worker A, Fabian, 2026-12-11).
#   python part_head.py -- IN.blend OUT.blend --head x0,x1,y0,y1,z0,z1 [--head ...] --zmin 1.1 [--show PREVIEW.blend]
# Generated hair, beard and collar are one skin, so every turn of the head stretches it, whatever the weights are. Here the
# head becomes a closed solid of its own that sits in the collar. The line is a minimum cut over the faces: --head boxes are
# surely head, cloth-coloured (blue) faces and everything under --zmin are surely body, and crossing an edge is cheap in a
# crease and dear on a flat or bulging surface. Both sides are capped, so each is a closed solid.
import bpy, bmesh, sys, math, argparse
from collections import deque
from mathutils import Vector
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--head", action="append", required=True)
ap.add_argument("--zmin", type=float, required=True); ap.add_argument("--show")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:]); boxes = [tuple(map(float, b.split(","))) for b in a.head]
bpy.ops.wm.open_mainfile(filepath=a.src)
ob = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); mw = ob.matrix_world
img = next(n.image for m in ob.data.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image); w, h = img.size; px = img.pixels[:]
bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table(); bm.normal_update(); uvl = bm.loops.layers.uv.active
def colour(f):
    U = [l[uvl].uv for l in f.loops]; acc = [0, 0, 0]
    for k in ((1/3, 1/3, 1/3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6)):
        u = sum(q * p.x for q, p in zip(k, U)) % 1; v = sum(q * p.y for q, p in zip(k, U)) % 1; i = (min(h - 1, int(v * h)) * w + min(w - 1, int(u * w))) * 4
        for c in range(3): acc[c] += px[i + c] / 4
    return acc
N = len(bm.faces); S, T = N, N + 1; G = [[] for _ in range(N + 2)]   # edge: [to, capacity, index of the way back]
def link(u, v, c, back=0.0): G[u].append([v, c, len(G[v])]); G[v].append([u, back, len(G[u]) - 1])
INF = 1e9; ns = nb = 0
for f in bm.faces:
    p = mw @ f.calc_center_median(); r, g, b = colour(f)
    if any(x0 <= p.x <= x1 and y0 <= p.y <= y1 and z0 <= p.z <= z1 for x0, x1, y0, y1, z0, z1 in boxes): link(S, f.index, INF); ns += 1
    elif p.z < a.zmin or b > r * 1.05: link(f.index, T, INF); nb += 1
for e in bm.edges:
    if len(e.link_faces) != 2: continue
    f, g = e.link_faces; ang = e.calc_face_angle_signed(0.0)   # below 0 in a crease
    link(f.index, g.index, *([e.calc_length() * (math.exp(ang * 2.5) if ang < 0 else 1 + 2 * ang) + 1e-6] * 2))
flow = 0.0
while True:   # Dinic
    lev = [-1] * (N + 2); lev[S] = 0; q = deque([S])
    while q:
        u = q.popleft()
        for v, c, _ in G[u]:
            if c > 1e-9 and lev[v] < 0: lev[v] = lev[u] + 1; q.append(v)
    if lev[T] < 0: break
    it = [0] * (N + 2)
    while True:
        path = []; u = S
        while u != T:
            while it[u] < len(G[u]) and not (G[u][it[u]][1] > 1e-9 and lev[G[u][it[u]][0]] == lev[u] + 1): it[u] += 1
            if it[u] == len(G[u]):
                if not path: break
                u, k = path.pop(); it[u] += 1
            else: path.append((u, it[u])); u = G[u][it[u]][0]
        if u != T: break
        m = min(G[x][k][1] for x, k in path); flow += m
        for x, k in path: e = G[x][k]; e[1] -= m; G[e[0]][e[2]][1] += m
head = {f for f in bm.faces if lev[f.index] >= 0}
while True:   # plain loops only: where the line touches itself in a point, the head gives that point up
    cutv = {v for f in head for v in f.verts if sum(len({x in head for x in e.link_faces}) == 2 for e in v.link_edges) > 2}
    if not cutv: break
    head -= {f for v in cutv for f in v.link_faces}
left = set(head); parts = []
while left:
    q = [left.pop()]; part = set(q)
    while q:
        for e in q.pop().edges:
            for x in e.link_faces:
                if x in left: left.discard(x); part.add(x); q.append(x)
    parts.append(part)
head = max(parts, key=len)
line = [e for e in bm.edges if len({x in head for x in e.link_faces}) == 2]
print("[head] %d of %d faces, seeds %d head %d body, line %.2f m over %d edges, mean crease %.0f deg" % (len(head), N, ns, nb, sum(e.calc_length() for e in line), len(line), math.degrees(sum(e.calc_face_angle_signed(0) for e in line) / len(line))))
if a.show:
    b2 = bm.copy(); b2.faces.ensure_lookup_table(); lay = b2.loops.layers.color.new("part")
    for f in head:
        for l in b2.faces[f.index].loops: l[lay] = (1, 0, 0, 1)
    me = ob.data.copy(); b2.to_mesh(me); old = ob.data; ob.data = me; bpy.ops.wm.save_as_mainfile(filepath=a.show, copy=True); ob.data = old
bmesh.ops.split_edges(bm, edges=line)
rim = {e for e in bm.edges if len(e.link_faces) == 1}; caps = 0; new = set()
while rim:
    e0 = rim.pop(); loop = [e0]; v = e0.verts[1]
    while v is not e0.verts[0]:
        e = next(e for e in v.link_edges if e in rim); rim.discard(e); loop.append(e); v = e.other_vert(v)
    vs = {v for e in loop for v in e.verts}; c = bm.verts.new(sum((v.co for v in vs), Vector()) / len(vs))
    # one plain tone a cap (rim paint ran to the middle as a striped fan when the head turned): the darker cloth or hair by the rim
    near = {x for v in vs for x in v.link_faces}; near |= {y for x in near for v in x.verts for y in v.link_faces}
    tone = sorted((x for x in near if x not in new), key=lambda x: sum(colour(x)) + (9 if x not in head and colour(x)[2] < colour(x)[0] * 1.05 else 0))
    at = sum((l[uvl].uv for l in tone[len(tone) // 10].loops), Vector((0, 0))) / 3
    for e in loop:
        l = e.link_loops[0]; u, t = l.vert, l.link_loop_next.vert
        f = bm.faces.new((t, u, c)); f.smooth = True; f.material_index = l.face.material_index; caps += 1; new.add(f)
        for k, q in zip(f.loops, ((0, 0), (1e-3, 0), (0, 1e-3))): k[uvl].uv = at + Vector(q)
bm.to_mesh(ob.data); ob.data.update(); print("[head] %d cap faces, open edges %d" % (caps, sum(len(e.link_faces) != 2 for e in bm.edges)))
bpy.ops.wm.save_as_mainfile(filepath=a.dst)
