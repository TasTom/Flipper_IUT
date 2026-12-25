"""Impressions de « Galaxie — Horizon » : plateau, plastiques et tablier, calés sur les cotes du plan.

python Tools/galaxie/horizon_art.py
Peintures sources (générées localement, sans modèle ni table existante) : Tools/galaxie/art-source/.
Sorties : Assets/Art/Horizon/.
"""
import json, math, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC, OUT = ROOT / "Tools/galaxie/art-source", ROOT / "Assets/Art/Horizon"
D = json.loads((ROOT / "Assets/Data/HorizonLayout.json").read_text(encoding="utf-8"))
W, H, S = D["width"], D["height"], 3.83
SIZE = (round(W * S), round(H * S))
INK, EMBER, CREAM, TEAL = (7, 19, 32), (214, 84, 34), (250, 220, 172), (52, 120, 122)
FONT = ROOT / "Assets/Art/UI/Fonts"

def font(px, bold=True):
    return ImageFont.truetype(str(FONT / ("BigShouldersDisplay-ExtraBold.ttf" if bold else "Barlow-Medium.ttf")), round(px))

def warp(img):
    """Amène le trou noir et la galaxie peints exactement sous leurs mécanismes."""
    src = np.asarray(img.convert("RGB").resize(SIZE, Image.LANCZOS)).astype(np.float32)
    h, w = src.shape[:2]
    hole, eye = D["hole"], D["magnet"]
    ys = np.interp(np.arange(h) / h, [0, hole[1] / H, eye[1] / H, 1], [0, .365, .706, 1])
    centre = np.interp(np.arange(h) / h, [0, hole[1] / H - .1, hole[1] / H + .06, eye[1] / H - .06, eye[1] / H + .12, 1], [.5, hole[0] / W, hole[0] / W, eye[0] / W, eye[0] / W, .5])
    kernel = np.hanning(301); kernel /= kernel.sum()
    centre = np.convolve(np.pad(centre, 150, "edge"), kernel, "valid"); ys = np.convolve(np.pad(ys, 150, "reflect", reflect_type="odd"), kernel, "valid")
    out = np.empty_like(src); xs = np.arange(w) / w
    for j in range(h):
        c = centre[j]; sx = np.where(xs < c, xs / c * .497, .497 + (xs - c) / (1 - c) * .503) * (w - 1)
        y = np.clip(ys[j] * (h - 1), 0, h - 2); a = int(y); row = src[a] * (1 - y + a) + src[a + 1] * (y - a)
        i = np.clip(sx.astype(int), 0, w - 2); f = (sx - i)[:, None]
        out[j] = row[i] * (1 - f) + row[i + 1] * f
    return Image.fromarray(out.clip(0, 255).astype(np.uint8))

class Ink:
    """Dessin en mm, suréchantillonné deux fois."""
    def __init__(self, size=SIZE, scale=S):
        self.k = scale * 2; self.im = Image.new("RGBA", (size[0] * 2, size[1] * 2)); self.d = ImageDraw.Draw(self.im); self.size = size
    def p(self, pts): return [(x * self.k, y * self.k) for x, y in pts]
    def line(self, pts, c, w): self.d.line(self.p(pts), fill=c, width=max(1, round(w * self.k)), joint="curve")
    def poly(self, pts, c): self.d.polygon(self.p(pts), fill=c)
    def ring(self, x, y, r, c, w): self.d.ellipse([(x - r) * self.k, (y - r) * self.k, (x + r) * self.k, (y + r) * self.k], outline=c, width=round(w * self.k))
    def dot(self, x, y, r, c): self.d.ellipse([(x - r) * self.k, (y - r) * self.k, (x + r) * self.k, (y + r) * self.k], fill=c)
    def text(self, x, y, s, px, c=CREAM, angle=0, bold=True, track=0, plate=False):
        f = font(px * self.k, bold); w = sum(f.getlength(ch) + track * self.k for ch in s); h = px * self.k * 1.4
        t = Image.new("RGBA", (round(w) + 8, round(h))); d = ImageDraw.Draw(t); u = 4
        if plate:   # cartouche d'encre : le libellé se lit même sur la galaxie
            pad = px * self.k * .45; t2 = Image.new("RGBA", (round(t.width + 2 * pad), round(px * self.k * 1.45))); ImageDraw.Draw(t2).rounded_rectangle([0, 0, t2.width - 1, t2.height - 1], radius=t2.height / 2, fill=INK + (225,))
            t, d, u, h = t2, ImageDraw.Draw(t2), 4 + pad, t2.height * .97
        for ch in s: d.text((u, h / 2), ch, font=f, fill=c, anchor="lm"); u += f.getlength(ch) + track * self.k
        t = t.rotate(angle, expand=True, resample=Image.BICUBIC)
        self.im.alpha_composite(t, (max(0, round(x * self.k - t.width / 2)), max(0, round(y * self.k - t.height / 2))))
    def done(self): return self.im.resize(self.size, Image.LANCZOS)

def arrow(cx, cy, ang, L=30, w=13):
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return [(cx + a * c - b * s, cy + a * s + b * c) for a, b in ((0, -L / 2), (w, -L * .02), (w * .45, -L * .02), (w * .45, L / 2), (-w * .45, L / 2), (-w * .45, -L * .02), (-w, -L * .02))]

def grow(pts, k):
    cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in pts]

SHOTS = (("ORBITE", 44, 603, -14), ("COMÈTE", 106, 598, -8), ("TROU DE VER", 160, 548, -4), ("HORIZON", 211, 452, 0),
         ("SINGULARITÉ", 272, 452, 0), ("HORIZON", 333, 452, 0), ("STATION", 378, 560, 6), ("ORBITE", 436, 560, 10))

def playfield():
    base = warp(Image.open(SRC / "plateau.png"))
    # Le bas s'assombrit : la bille chromée et les inserts s'y détachent.
    a = np.asarray(base).astype(np.float32); y = np.linspace(0, 1, a.shape[0])[:, None, None]
    a = a * (1 - .42 * np.clip((y - .78) / .16, 0, 1)) ; base = Image.fromarray(a.clip(0, 255).astype(np.uint8)).convert("RGBA")
    k = Ink()
    # Inserts : un cerne d'encre et un filet crème autour de chaque lumière.
    for name, x, y, ang in SHOTS:
        pts = arrow(x, y, ang); k.poly(grow(pts, 1.42), INK + (235,)); k.poly(grow(pts, 1.22), CREAM); k.poly(pts, INK)
        q = math.radians(ang); k.text(x - 25 * -math.sin(q) * 1, y + 24 * math.cos(q), name, 8.4, CREAM, -ang, track=.3, plate=True)
    mx, my = D["magnet"]
    k.dot(mx, my, 62.5, INK); k.ring(mx, my, 66, CREAM, .9)
    for a in D["fronde"]:
        far = 90 if a["shot"] in (3, 5) else 74; q = math.radians(a["angle"]); x, y = mx + far * math.sin(q), my - far * math.cos(q)
        k.line([(mx + 101 * math.sin(q), my - 101 * math.cos(q)), (mx + 116 * math.sin(q), my - 116 * math.cos(q))], EMBER, 1.1)
        k.dot(x, y, 9.4, INK); k.ring(x, y, 8.6, CREAM, 1.1)
    k.text(mx, my + 74, "FRONDE GRAVITATIONNELLE", 8, CREAM, track=.5, plate=True)
    names = ("MERCURE", "VÉNUS", "MARS", "JUPITER", "SATURNE")
    arc = [(235 + 88 * math.sin(math.radians(a)), 905 - 84 * math.cos(math.radians(a))) for a in range(-54, 55, 4)]
    k.line(arc, EMBER, 1.2)
    for i, n in enumerate(names):
        q = math.radians(-54 + 27 * i); x, y = 235 + 88 * math.sin(q), 905 - 84 * math.cos(q)
        k.dot(x, y, 15.2, INK); k.ring(x, y, 13.6, CREAM, 1.5); k.text(x, y + 20, n, 7, CREAM, track=.2, plate=True)
    for x in (155.5, 198.5, 241.5): k.dot(x, 134, 10, INK); k.ring(x, 134, 9.2, CREAM, 1.2)
    for i in range(3): k.dot(383, 600 + 21 * i, 9.8, INK); k.ring(383, 600 + 21 * i, 9, CREAM, 1.2)
    k.text(383, 660, "AMARRAGE", 7.4, track=.3, plate=True)
    k.poly(grow(arrow(24, 880, 0, 26, 9), 1.45), INK); k.poly(grow(arrow(24, 880, 0, 26, 9), 1.22), CREAM); k.poly(arrow(24, 880, 0, 26, 9), INK)
    k.text(24, 851, "RÉTRO", 7, track=.3); k.text(24, 860, "FUSÉE", 7, track=.3)
    k.dot(130, 640, 11, INK); k.ring(130, 640, 10, CREAM, 1.2); k.text(130, 656, "BILLE BONUS", 7, track=.2, plate=True)
    k.dot(235, 962, 12, INK); k.ring(235, 962, 11, CREAM, 1.3); k.text(235, 942, "BILLE SAUVÉE", 7, track=.3, plate=True)
    # Couloir du lanceur : trajectoire de tir.
    k.poly([(477, 170), (510, 150), (510, 1067), (477, 1067)], INK + (210,))
    for i in range(14): k.poly([(493.5, 300 + i * 44), (500, 312 + i * 44), (493.5, 308 + i * 44), (487, 312 + i * 44)], EMBER + (255 - i * 12,))
    base.alpha_composite(k.done()); base.convert("RGB").save(OUT / "HorizonPlateau.png")

def plastics():
    """Mêmes coordonnées que le plateau : slingshots et tablier découpés dans l'affiche."""
    k = Ink(); im = Image.new("RGBA", SIZE, INK + (255,))
    for s in D["slings"]:
        pts = [tuple(s["pts"][i:i + 2]) for i in range(0, 6, 2)]; big = grow(pts, 1.6); left = s["name"].endswith("Gauche")
        k.poly(big, EMBER)
        xs = 90 if left else 380; sg = 1 if left else -1
        for r, c in ((70, CREAM), (62, INK), (54, TEAL), (45, INK), (37, CREAM), (30, EMBER)): k.dot(xs - 4 * sg, 838, r, c)
        for j in range(9): k.dot(xs + sg * (8 + (j * 17) % 36), 742 + j * 6, .9 + j % 3 * .4, CREAM)
    k.poly([(0, 980), (514, 980), (514, 1067), (0, 1067)], INK)
    for r, c in ((172, EMBER), (166, INK), (160, CREAM), (157, INK), (146, TEAL), (143, INK)): k.dot(235, 1196, r, c)
    k.text(235, 1054, "GALAXIE", 9, CREAM, track=3.2)
    for x, title, line in ((66, "VISEZ LE TROU DE VER", "IL OUVRE UNE MISSION"), (404, "ABATTEZ LE BOUCLIER", "LE TROU NOIR S'OUVRE")):
        k.text(x, 1024, title, 8, EMBER, track=.35); k.text(x, 1034, line, 7, CREAM, track=.3)
    im.alpha_composite(k.done()); im.convert("RGB").save(OUT / "HorizonPlastiques.png")

def planets():
    """Cartes équirectangulaires sérigraphiées, une par planète."""
    rng = np.random.default_rng(5)
    def grain(w, h, n):
        g = np.zeros((h, w))
        for o in range(5):
            c = 2 ** (o + n); t = rng.random((max(2, c // 2), c)); t = np.concatenate([t, t[:, :1]], 1)
            g += np.asarray(Image.fromarray((t * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255 / 2 ** o
        return (g - g.min()) / (g.max() - g.min())
    pal = dict(Mercure=(TEAL, CREAM, INK), Venus=(CREAM, EMBER, (240, 180, 110)), Mars=(EMBER, (120, 40, 20), CREAM), Jupiter=(CREAM, EMBER, TEAL), Saturne=((240, 190, 120), TEAL, CREAM))
    for name, (a, b, c) in pal.items():
        w, h = 512, 256; g = grain(w, h, 2); y = np.linspace(0, 1, h)[:, None]
        band = np.sin((y * (9 if name in ("Jupiter", "Saturne") else 3) + g * (.35 if name in ("Jupiter", "Saturne") else 1.6)) * math.pi * 2)
        img = np.where((band > .15)[..., None], np.array(a), np.array(b)); img = np.where((band > .82)[..., None], np.array(c), img)
        Image.fromarray(img.astype(np.uint8)).filter(ImageFilter.GaussianBlur(.6)).save(OUT / f"Planete{name}.png")
    g = grain(512, 512, 3); rock = np.array([176, 160, 148]) * (.35 + .95 * g[..., None]); rock = np.where((g > .72)[..., None], np.array(CREAM) * .8, rock)
    Image.fromarray(rock.clip(0, 255).astype(np.uint8)).save(OUT / "Roche.png")

def galaxy_disc():
    """La galaxie peinte, redressée en cercle : elle tourne sans balourd."""
    im = Image.open(SRC / "plateau.png").convert("RGB"); f = im.width / 896
    im = im.rotate(-14, center=(445 * f, 1310 * f), resample=Image.BICUBIC).crop(tuple(round(v * f) for v in (175, 1118, 715, 1502)))
    im.resize((1024, 1024), Image.LANCZOS).save(OUT / "HorizonGalaxie.png")

def backglass():
    """Fronton au format de l'afficheur ; le centre s'assombrit pour que le score se lise."""
    a = np.asarray(Image.open(SRC / "fronton.png").convert("RGB").crop((0, 100, 1664, 624))).astype(np.float32)
    dim = np.interp(np.arange(a.shape[1]), [470, 640, 1080, 1330], [1, .16, .16, .8])[None, :, None]
    floor = np.interp(np.arange(a.shape[0]), [360, 440], [1, .35])[:, None, None]
    a = np.array(INK) * .5 * (1 - dim * floor) + a * dim * floor
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(OUT / "HorizonFronton.png")

def accretion_disc(n=1024):
    """Spirale d'accrétion tracée en polaire dans les encres de l'affiche."""
    y, x = np.mgrid[0:n, 0:n]; dx, dy = (x - n / 2) / (n / 2), (y - n / 2) / (n / 2)
    r = np.hypot(dx, dy); q = np.arctan2(dy, dx); swirl = q + 3.2 * np.log(r + .12)
    band = np.sin(r * 58 + 2.2 * np.sin(swirl * 2) + .8 * np.sin(swirl * 5 + r * 20))
    img = np.where((band > -.35)[..., None], np.array(EMBER), np.array((94, 30, 16)))
    img = np.where((band > .25 + .9 * np.clip(r - .5, 0, 1))[..., None], np.array((240, 150, 78)), img)
    img = np.where((band > .45 + 1.2 * np.clip(r - .45, 0, 1))[..., None], np.array(CREAM), img)
    img = np.where((band < -.72)[..., None], np.array(INK), img)
    Image.fromarray(img.astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8)).save(OUT / "HorizonAccretion.png")

if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    playfield(); plastics(); planets()
    galaxy_disc(); accretion_disc()
    backglass()
    print("Impressions écrites dans", OUT)
