"""Modèles originaux de « Galaxie — Horizon », construits sur les cotes du plan.

blender --background --factory-startup --python Tools/blender/build_horizon.py
Lit Assets/Data/HorizonLayout.json (mm), écrit Assets/Models/Horizon/Horizon.fbx (mètres).

Repère : Unity lit (x, y, z) de Blender comme (-x, z, -y). Un point du plan (x vers la droite, y vers le
joueur, h vers le haut) s'écrit donc (-x, y, h) ici, et ressort en (x, h, -y) dans le plateau.
Le nom d'un matériau est celui que le constructeur Unity lui associe.
"""
import json, math, pathlib, random
import bmesh, bpy
from mathutils import Matrix, Vector, noise

ROOT = pathlib.Path(__file__).resolve().parents[2]
D = json.loads((ROOT / "Assets/Data/HorizonLayout.json").read_text(encoding="utf-8"))
OUT = ROOT / "Assets/Models/Horizon/Horizon.fbx"
W, H = D["width"], D["height"]
bpy.ops.wm.read_factory_settings(use_empty=True)
MATS = {}

def mat(name):
    if name not in MATS: MATS[name] = bpy.data.materials.new(name)
    return MATS[name]

def pairs(flat, n=2): return [tuple(flat[i:i + n]) for i in range(0, len(flat), n)]
def P(x, y, h=0.0): return Vector((-x, y, h)) * .001

class Part:
    """Un objet : sommets en mm du plan, origine donnée, plusieurs matériaux."""
    def __init__(self, name, origin=(0, 0, 0)):
        self.name, self.o, self.bm, self.mats = name, origin, bmesh.new(), []
        self.uv = self.bm.loops.layers.uv.new("UVMap")
    def slot(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)
    def v(self, x, y, h): return self.bm.verts.new((x, y, h))
    def face(self, vs, m, smooth=False, uv=None):
        f = self.bm.faces.new(vs); f.material_index = self.slot(m); f.smooth = smooth
        for k, l in enumerate(f.loops):
            l[self.uv].uv = uv[k] if uv else (l.vert.co.x / W, 1 - l.vert.co.y / H)
        return f

    def prism(self, pts, h0, h1, side, top=None, bevel=0.0):
        low = [self.v(x, y, h0) for x, y in pts]
        ins = pts
        rings = [low]
        if bevel:
            rings.append([self.v(x, y, h1 - bevel) for x, y in pts]); ins = inset(pts, bevel)
        rings.append([self.v(x, y, h1) for x, y in ins])
        n = len(pts)
        for a, b in zip(rings, rings[1:]):
            m = (top or side) if bevel and b is rings[-1] else side
            for i in range(n): self.face([a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]], m)
        self.face(rings[-1], top or side); self.face(low[::-1], side)

    def tube(self, path, r, m, sides=8, closed=False):
        path = [Vector(p) for p in path]; rings = []; n = len(path)
        up = Vector((0, 0, 1))
        for i, p in enumerate(path):
            a = path[i - 1] if i or closed else p; b = path[(i + 1) % n] if i + 1 < n or closed else p
            t = (b - a).normalized()
            s = t.cross(up)
            s = s.normalized() if s.length > .05 else Vector((1, 0, 0))
            u = s.cross(t)
            rings.append([self.bm.verts.new(p + (s * math.cos(q) + u * math.sin(q)) * r) for q in (2 * math.pi * k / sides for k in range(sides))])
        for i in range(n if closed else n - 1):
            a, b = rings[i], rings[(i + 1) % n]
            for k in range(sides): self.face([a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]], m, True)
        if not closed: self.face(rings[0][::-1], m); self.face(rings[-1], m)

    def lathe(self, prof, m, sides=40, c=(0, 0, 0)):
        """prof : (rayon, hauteur), de bas en haut ou d'un bord à l'autre."""
        rings = []
        for r, h in prof:
            rings.append([self.v(c[0] + r * math.cos(q), c[1] + r * math.sin(q), c[2] + h) for q in (2 * math.pi * k / sides for k in range(sides))] if r > .01 else [self.v(c[0], c[1], c[2] + h)])
        for j, (a, b) in enumerate(zip(rings, rings[1:])):
            for k in range(sides):
                q = [a[k % len(a)], a[(k + 1) % len(a)], b[(k + 1) % len(b)], b[k % len(b)]]
                q = [x for i, x in enumerate(q) if x not in q[:i]]
                if len(q) > 2: self.face(q, m, True)

    def disc(self, r, h, m, sides=72, c=(0, 0), inner=0.0):
        """Disque à plat, UV centrées : la texture tourne avec lui."""
        def uv(x, y): return (.5 + (x - c[0]) / (2 * r), .5 - (y - c[1]) / (2 * r))
        out = [self.v(c[0] + r * math.cos(q), c[1] + r * math.sin(q), h) for q in (2 * math.pi * k / sides for k in range(sides))]
        if not inner:
            self.face(out, m, uv=[uv(v.co.x, v.co.y) for v in out]); return
        inn = [self.v(c[0] + inner * math.cos(q), c[1] + inner * math.sin(q), h) for q in (2 * math.pi * k / sides for k in range(sides))]
        for k in range(sides):
            q = [out[k], out[(k + 1) % sides], inn[(k + 1) % sides], inn[k]]
            self.face(q, m, uv=[uv(v.co.x, v.co.y) for v in q])

    def ball(self, c, r, m, seg=28, squash=1.0):
        rows = seg // 2
        rings = [[self.v(c[0] + r * math.sin(p) * math.cos(q), c[1] + r * math.sin(p) * math.sin(q), c[2] - r * squash * math.cos(p))
                  for q in (2 * math.pi * k / seg for k in range(seg))] if 0 < j < rows else [self.v(c[0], c[1], c[2] - r * squash * math.cos(p))]
                 for j, p in enumerate(math.pi * j / rows for j in range(rows + 1))]
        for j, (a, b) in enumerate(zip(rings, rings[1:])):
            for k in range(seg):
                q = [(a[k % len(a)], k / seg, j / rows), (a[(k + 1) % len(a)], (k + 1) / seg, j / rows),
                     (b[(k + 1) % len(b)], (k + 1) / seg, (j + 1) / rows), (b[k % len(b)], k / seg, (j + 1) / rows)]
                if len(a) == 1: q.pop(1)
                elif len(b) == 1: q.pop(2)
                self.face([x[0] for x in q], m, True, [(x[1], x[2]) for x in q])

    def box(self, c, s, m):
        x, y, z = c; a, b, d = (k / 2 for k in s)
        self.prism([(x - a, y - b), (x + a, y - b), (x + a, y + b), (x - a, y + b)], z - d, z + d, m)

    def done(self, flat=False):
        bm = self.bm
        o = Vector(self.o)
        for v in bm.verts:
            p = v.co - o; v.co = Vector((-p.x, p.y, p.z)) * .001
        if flat:   # pièces imprimées ou lumineuses à plat : face vers le haut
            for f in bm.faces:
                f.normal_update()
                if f.normal.z < 0: f.normal_flip()
        else: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        me = bpy.data.meshes.new(self.name); bm.to_mesh(me); bm.free()
        for m in self.mats: me.materials.append(mat(m))
        ob = bpy.data.objects.new(self.name, me); ob.location = P(*o)
        bpy.context.scene.collection.objects.link(ob)
        return ob

def inset(pts, d):
    n = len(pts); area = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n)); s = 1 if area > 0 else -1
    out = []
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        def nrm(p, q):
            L = math.dist(p, q) or 1; return -(q[1] - p[1]) / L * s, (q[0] - p[0]) / L * s
        n0, n1 = nrm(a, b), nrm(b, c); k = d / max(.4, 1 + n0[0] * n1[0] + n0[1] * n1[1])
        out.append((b[0] + (n0[0] + n1[0]) * k, b[1] + (n0[1] + n1[1]) * k))
    return out

def spline(pts, step=8):
    """Catmull-Rom, la même famille de courbe que les rampes VPE."""
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = (Vector(pts[max(0, min(len(pts) - 1, i + k))]) for k in (-1, 0, 1, 2))
        n = max(1, int((p2 - p1).length / step))
        for j in range(n):
            t = j / n
            out.append(.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return out + [Vector(pts[-1])]

def side_of(path, i):
    t = path[min(i + 1, len(path) - 1)] - path[max(0, i - 1)]; t.z = 0; t.normalize()
    return Vector((t.y, -t.x, 0))

# --- murs -------------------------------------------------------------------------
walls = Part("Murs")
for w in D["walls"]:
    pts = pairs(w["pts"]); outer = "exterieur" in w["name"]
    walls.prism(pts, 0, w["height"] - (0 if outer else 0), "Marine", "Filet", 1.6)
walls.done()

# --- rampes -----------------------------------------------------------------------
def channel(name, path, w0, w1, colour):
    """Entrée de rampe en plastique clair, lèvres en acier."""
    p = Part(name); n = len(path); T = 1.4; rows = []
    for i, c in enumerate(path):
        s = side_of(path, i); w = (w0 + (w1 - w0) * i / max(1, n - 1)) / 2 - 1; hs = 24
        rows.append([p.bm.verts.new(c + s * a + Vector((0, 0, h))) for a, h in ((-w, hs), (-w, .8), (w, .8), (w, hs), (w + T, hs), (w + T, -T), (-w - T, -T), (-w - T, hs))])
    for a, b in zip(rows, rows[1:]):
        for k in range(8): p.face([a[k], a[(k + 1) % 8], b[(k + 1) % 8], b[k]], colour, k not in (3, 7))
    p.done()
    rails = Part(name + "_Levres")
    for sign in (-1, 1):
        rails.tube([c + side_of(path, i) * sign * ((w0 + (w1 - w0) * i / max(1, n - 1)) / 2) + Vector((0, 0, 24)) for i, c in enumerate(path)], 1.3, "Acier", 6)
    flap = path[0]
    rails.prism([(flap.x - w0 / 2 + 1, flap.y - 14), (flap.x + w0 / 2 - 1, flap.y - 14), (flap.x + w0 / 2 - 1, flap.y + 5), (flap.x - w0 / 2 + 1, flap.y + 5)], .2, .9, "Acier")
    rails.done()

def wireform(name, path, m="Acier", post_every=0):
    """Rail en fil d'acier : la bille repose sur deux tiges et reste entre deux autres."""
    p = Part(name); n = len(path)
    for lat, h in ((-9, 1.4), (9, 1.4), (-15.4, 17), (15.4, 17)):
        p.tube([c + side_of(path, i) * lat + Vector((0, 0, h)) for i, c in enumerate(path)], 1.5, m, 6)
    travelled = 0
    for i in range(1, n):
        travelled += (path[i] - path[i - 1]).length
        if travelled < 46 and i < n - 1: continue
        travelled = 0; s = side_of(path, i); c = path[i] + Vector((0, 0, 14.5))
        p.tube([c + s * math.sin(q) * 18 - Vector((0, 0, math.cos(q) * 16.2)) for q in (math.radians(a) for a in range(-100, 101, 20))], 1.2, m, 5)
    p.done()

for r in D["ramps"]:
    path = spline(pairs(r["pts"], 3)); short = r["name"].split("_")[1]
    if short == "Quasar": wireform("Quasar", path, "Laiton"); continue
    cut = next(i for i, c in enumerate(path) if c.z > 60)
    channel("Rampe" + short, path[:cut + 1], r["w0"], r["w1"], "ClairPetrole" if short == "Comete" else "ClairBraise")
    wireform("Fil" + short, path[cut - 1:])
    # Poteaux porteurs, posés hors des couloirs de bille.
posts = Part("Poteaux")
for x, y, h in ((63, 285, 74), (422, 192, 84), (62, 560, 50), (473, 480, 58), (473, 330, 72), (356, 300, 100), (46, 728, 30), (424, 728, 32)):
    posts.lathe([(4.6, 0), (4.6, 3), (3, 5), (3, h - 3), (4, h), (0, h + 1)], "Acier", 14, (x, y, 0))
posts.done()

# --- trou noir et arche -----------------------------------------------------------
hx, hy = D["hole"]
hole = Part("TrouNoir", (hx, hy, 0)); hole.disc(33, .5, "Accretion", c=(hx, hy), inner=14.5); hole.done(True)
rim = Part("TrouNoir_Bord"); rim.lathe([(16.5, .3), (17.5, 2.0), (15.5, 2.4), (14.4, .6), (13.5, -14), (0, -15)], "Noir", 48, (hx, hy, 0)); rim.done()
arch = Part("Arche")
cy = 325
def ribbon(r0, r1, depth, m, a0=0, a1=180, n=60, y=cy):
    rows = []
    for k in range(n + 1):
        q = math.radians(a0 + (a1 - a0) * k / n); c, s = math.cos(q), math.sin(q)
        rows.append([arch.v(hx + r * c, yy, r * s) for r, yy in ((r0, y - depth), (r1, y - depth), (r1, y + depth), (r0, y + depth))])
    for a, b in zip(rows, rows[1:]):
        for k in range(4): arch.face([a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]], m, False)
    arch.face(rows[0], m); arch.face(rows[-1][::-1], m)
ribbon(86, 90, 5, "Marine"); ribbon(91.5, 94, 3.2, "Braise"); ribbon(95.5, 98, 2.4, "Creme"); ribbon(100, 101.2, 1.6, "Braise", 14, 166)
arch.done()

# --- disque de la Galaxie ---------------------------------------------------------
mx, my = D["magnet"]
disc = Part("Disque", (mx, my, 0)); disc.disc(D["discRadius"] - 1, .55, "Galaxie", c=(mx, my)); disc.done(True)
eye = Part("Aimant"); eye.lathe([(11, .6), (10, 1.0), (0, 1.0)], "Acier", 36, (mx, my, 0)); eye.done()
ring = Part("Disque_Cercle"); ring.disc(D["discRadius"] + 2, .5, "Laiton", c=(mx, my), inner=D["discRadius"] - 1); ring.done(True)

# --- astéroïdes (bumpers) ---------------------------------------------------------
random.seed(7)
for i, (bx, by) in enumerate(pairs(D["bumpers"])):
    r = D["bumperRadius"]
    base = Part(f"Asteroide_{i + 1}_Socle"); base.lathe([(r - 1, 0), (r, 4), (r, 16), (r - 3, 19)], "Marine", 40, (bx, by, 0))
    base.lathe([(r + .5, 19), (r + 5, 21), (r + 5, 24), (r + .5, 25)], "Braise", 40, (bx, by, 0)); base.done()
    rock = Part(f"Asteroide_{i + 1}_Roche", (bx, by, 30))
    bmesh.ops.create_icosphere(rock.bm, subdivisions=5, radius=1)
    craters = [(Vector((random.gauss(0, 1), random.gauss(0, 1), random.uniform(.1, 1))).normalized(), random.uniform(.18, .42)) for _ in range(9)]
    offset = Vector((i * 7.3, i * 3.1, 1))
    for v in rock.bm.verts:
        d = v.co.normalized(); k = 1 + .16 * noise.noise(d * 1.6 + offset) + .06 * noise.noise(d * 4.5 + offset)
        for c, size in craters:
            q = (d - c).length / size
            if q < 1.25: k += (-.13 * (1 - q * q) if q < 1 else .035 * (1 - abs(q - 1.1) / .15)) * size / .4
        v.co = Vector((bx + d.x * k * (r + 1), by + d.y * k * (r + 1), 38 + d.z * k * 19))
    for f in rock.bm.faces: f.material_index = rock.slot("Roche" + str(i + 1)); f.smooth = True
    rock.done()

# --- boucliers (cibles tombantes) -------------------------------------------------
for i, (x, y) in enumerate(pairs(D["drops"])):
    s = Part(f"Bouclier_{i + 1}_Plaque", (x, y, 0)); a = 9.6
    for m, k, d0, d1 in (("Braise", 1.0, 1.0, 2.6), ("Marine", .8, -.4, 1.0), ("Creme", .32, 2.6, 3.4)):
        hexa = [(a * k * 1.02 * math.cos(q), 15 + 13.5 * k * math.sin(q)) for q in (math.radians(30 + 60 * j) for j in range(6))]
        lo = [s.v(x + u, y + d0, h) for u, h in hexa]; hi = [s.v(x + u, y + d1, h) for u, h in hexa]
        for j in range(6): s.face([lo[j], lo[(j + 1) % 6], hi[(j + 1) % 6], hi[j]], m)
        s.face(hi, m); s.face(lo[::-1], m)
    s.done()

# --- slingshots : caoutchouc et plastique imprimé ----------------------------------
for s in D["slings"]:
    tri = pairs(s["pts"]); p = Part(s["name"] + "_Plastique")
    fat = inset(tri, -5); p.prism(fat, 30, 32, "Plastiques", "Plastiques"); p.done()
    q = Part(s["name"] + "_Pieds")
    for x, y in inset(tri, 6): q.lathe([(5, 0), (5, 4), (3.4, 6), (3.4, 31), (4.2, 33), (0, 34.5)], "Acier", 16, (x, y, 0))
    for h in (12, 17): q.tube([(x, y, h) for x, y in rounded] if (rounded := inset(tri, 1.6)) else [], 1.7, "Creme", 6, True)
    q.done()

# --- tablier, montants, planétaire -------------------------------------------------
apron = Part("Tablier")
apron.prism([(4, 992), (205, 1052), (265, 1052), (469, 992), (469, 1067), (4, 1067)], 41, 43, "Plastiques", "Plastiques"); apron.done()
cab = Part("Meuble")
cab.prism([(-16, -78), (0, -78), (0, 1085), (-16, 1085)], -40, 74, "Marine", "Marine", 2.5)
cab.prism([(514, -78), (530, -78), (530, 1085), (514, 1085)], -40, 74, "Marine", "Marine", 2.5)
cab.prism([(-16, 1067), (530, 1067), (530, 1096), (-16, 1096)], -40, 66, "Marine", "Marine", 3)
for x in (-1.5, -14.5, 515.5, 528.5): cab.tube([(x, -78, 74), (x, 1072, 74)], 1.6, "Laiton", 8)
cab.tube([(-14, 1069, 66), (528, 1069, 66)], 1.6, "Laiton", 8); cab.tube([(-14, 1094, 66), (528, 1094, 66)], 1.6, "Laiton", 8)
cab.box((257, -3, 15), (514, 5, 70), "Marine")
cab.prism([(0, -78), (514, -78), (514, -5), (0, -5)], 40, 44, "Noir"); cab.done()

# Planétaire : cinq planètes au bout de bras de laiton, au fond de la table.
SYS = [("Mercure", 70, 9, 62, 0), ("Venus", 145, 14, 78, 0), ("Mars", 370, 12, 78, 0), ("Jupiter", 205 + 78, 25, 92, 0), ("Saturne", 455, 17, 68, 1)]
arms = Part("Planetaire_Bras"); arms.lathe([(16, 44), (16, 49), (9, 52), (5, 60), (5, 70), (0, 73)], "Laiton", 28, (215, -40, 0))
for name, x, r, h, ringed in SYS:
    py = -40
    arms.tube([(215 + (x - 215) * t, py + 14 * math.sin(math.pi * t), 62 + (h - r - 62) * t ** 2 - 8 * math.sin(math.pi * t)) for t in (k / 14 for k in range(15))], 1.4, "Laiton", 6)
    pl = Part("Planete_" + name, (x, py, h)); pl.ball((x, py, h), r, "Planete" + name, 36); pl.done()
    if ringed:
        rg = Part("Planete_Saturne_Anneau", (x, py, h))
        for a, b, m in ((1.35, 1.7, "Creme"), (1.78, 2.05, "Laiton")):
            rows = [[rg.v(x + k * r * math.cos(q), py + k * r * math.sin(q) * .92, h + k * r * math.sin(q) * .38) for k in (a, b)] for q in (2 * math.pi * j / 60 for j in range(60))]
            for j in range(60): rg.face([rows[j][0], rows[j][1], rows[(j + 1) % 60][1], rows[(j + 1) % 60][0]], m)
        rg.done(True)
arms.done()

# --- Station : moyeu, anneau tournant, panneaux ------------------------------------
sx, sy, sh = 422.5, 172, 86
hub = Part("Station_Moyeu"); hub.lathe([(4, 0), (4, sh - 14), (9, sh - 10), (12, sh), (12, sh + 14), (7, sh + 20), (7, sh + 28), (2, sh + 32), (1, sh + 46), (0, sh + 47)], "Creme", 28, (sx, sy, 0))
hub.lathe([(12.4, sh + 4), (12.8, sh + 5), (12.8, sh + 8), (12.4, sh + 9)], "Petrole", 28, (sx, sy, 0)); hub.done()
wheel = Part("Station_Anneau", (sx, sy, sh + 24)); zz = sh + 24
wheel.tube([(sx + 27 * math.cos(q), sy + 27 * math.sin(q), zz) for q in (2 * math.pi * k / 40 for k in range(40))], 4, "Creme", 10, True)
wheel.tube([(sx + 31.2 * math.cos(q), sy + 31.2 * math.sin(q), zz) for q in (2 * math.pi * k / 40 for k in range(40))], .9, "Petrole", 6, True)
for a in (45, 135, 225, 315): wheel.tube([(sx, sy, zz), (sx + 26 * math.cos(math.radians(a)), sy + 26 * math.sin(math.radians(a)), zz)], 1.5, "Acier", 6)
wheel.done()

# --- comète de la rampe gauche, rétrofusée, bille amarrée --------------------------
comet = Part("Comete", (63, 262, 118)); comet.ball((63, 262, 118), 9, "Creme", 20)
for k, (dx, dz, L) in enumerate(((0, 0, 52), (5, 4, 40), (-5, 3, 36), (2, -4, 30))):
    comet.tube([(63 + dx + t * L * .55, 262 - t * L * .2, 118 + dz + t * L * .55) for t in (0, .35, .7, 1)], 2.6 - .45 * k, "Petrole" if k % 2 else "Braise", 6)
comet.tube([(63, 262, 110), (63, 266, 96), (63, 285, 74)], 1.2, "Acier", 6); comet.done()
rocket = Part("Retrofusee"); rc = (24, 958, 0)
def along(prof, m, sides=20):   # révolution couchée, pointe vers le fond de la table
    rows = [[rocket.v(rc[0] + r * math.cos(q), rc[1] - l, 12 + r * math.sin(q)) for q in (2 * math.pi * k / sides for k in range(sides))] for r, l in prof]
    for a, b in zip(rows, rows[1:]):
        for k in range(sides): rocket.face([a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]], m, True)
along([(4, -16), (6.5, -14), (5, -4)], "Laiton"); along([(5, -4), (9, 2), (10, 14), (9, 26)], "Creme"); along([(9, 26), (7, 34), (3.4, 41), (.1, 44)], "Braise")
rocket.done()

# --- inserts lumineux --------------------------------------------------------------
def insert(name, pts, m="Insert", h=.45):
    p = Part("Insert_" + name); p.face([p.v(x, y, h) for x, y in pts], m); p.done(True)
def arrow(cx, cy, ang, L=30, w=13):
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang)); return [(cx + a * c - b * s, cy + a * s + b * c) for a, b in ((0, -L / 2), (w, -L * .02), (w * .45, -L * .02), (w * .45, L / 2), (-w * .45, L / 2), (-w * .45, -L * .02), (-w, -L * .02))]
def circle(cx, cy, r, n=28): return [(cx + r * math.cos(2 * math.pi * k / n), cy + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
for name, x, y, a in (("OrbitLeft", 44, 603, -14), ("Comet", 106, 598, -8), ("Wormhole", 160, 548, -4), ("LoopLeft", 211, 452, 0), ("BlackHole", 272, 452, 0), ("LoopRight", 333, 452, 0), ("Station", 378, 560, 6), ("OrbitRight", 436, 560, 10)):
    insert("Tir_" + name, arrow(x, y, a))
for i, name in enumerate(("Mercure", "Venus", "Mars", "Jupiter", "Saturne")):
    q = math.radians(-54 + 27 * i); insert("Planete_" + name, circle(235 + 88 * math.sin(q), 905 - 84 * math.cos(q), 11))
for i, x in enumerate((155.5, 198.5, 241.5)): insert(f"Couloir_{i + 1}", circle(x, 134, 7))
for i in range(3): insert(f"Amarre_{i + 1}", circle(383, 600 + 21 * i, 7))
for i, a in enumerate(D["fronde"]):
    far = 90 if a["shot"] in (3, 5) else 74; q = math.radians(a["angle"]); insert(f"Fronde_{a['shot']}", circle(mx + far * math.sin(q), my - far * math.cos(q), 6.5))
insert("Retrofusee", arrow(24, 880, 0, 26, 9)); insert("BilleBonus", circle(158, 580, 0.1) if False else circle(130, 640, 8)); insert("Sauvetage", circle(235, 962, 9))

# --- export -----------------------------------------------------------------------
OUT.parent.mkdir(parents=True, exist_ok=True)
tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects}
bpy.ops.export_scene.fbx(filepath=str(OUT), object_types={"MESH"}, apply_unit_scale=True, bake_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
print("HORIZON", len(tris), "objets,", sum(tris.values()), "triangles ;", sorted(tris.items(), key=lambda t: -t[1])[:8])
