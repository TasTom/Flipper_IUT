"""Génère l'identité visuelle de la table Galaxie (thème espace / étoiles).

Toutes les images sont procédurales et reproductibles :
- GalaxiePlayfield.png : art imprimé du plateau (887 x 1774, même cadrage que VosgesPlayfield)
- GalaxieSky.png       : ciel panoramique 2:1 pour la skybox
- GalaxieBackglass.png : fond du fronton (1612 x 550)
- GalaxieControlsCard.png / GalaxieRulesCard.png : cartes d'instructions (2912 x 1440)
"""
from __future__ import annotations

import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Art", "Galaxie")
FONTS = os.path.join(ROOT, "Assets", "Art", "UI", "Fonts")
os.makedirs(OUT, exist_ok=True)

CREAM = (250, 243, 224)
GOLD = (246, 196, 96)
CYAN = (90, 224, 255)


def font(name: str, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def smooth_noise(width: int, height: int, cell_x: int, cell_y: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    gw = max(2, width // cell_x)
    gh = max(2, height // cell_y)
    grid = rng.random((gh, gw), dtype=np.float32)
    small = Image.fromarray((grid * 255).astype(np.uint8), mode="L")
    big = small.resize((width, height), Image.Resampling.BICUBIC)
    return np.asarray(big, dtype=np.float32) / 255.0


def fbm(width: int, height: int, seed: int, octaves=(24, 12, 6, 3)) -> np.ndarray:
    total = np.zeros((height, width), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for i, cell in enumerate(octaves):
        total += amp * smooth_noise(width, height, cell * 4, cell * 4, seed + i * 97)
        norm += amp
        amp *= 0.55
    return total / norm


def gradient_background(width: int, height: int) -> np.ndarray:
    y = np.linspace(0.0, 1.0, height, dtype=np.float32)[:, None]
    top = np.array([2, 3, 14], dtype=np.float32)
    mid = np.array([7, 5, 30], dtype=np.float32)
    bottom = np.array([3, 2, 14], dtype=np.float32)
    t1 = np.clip(y * 2.0, 0.0, 1.0)
    t2 = np.clip((y - 0.5) * 2.0, 0.0, 1.0)
    grad = top * (1 - t1) + mid * t1
    grad = grad * (1 - t2) + bottom * t2
    return np.repeat(grad[:, None, :], width, axis=1)


def add_nebula(img: np.ndarray, seed: int, strength: float = 1.0, band: bool = True) -> np.ndarray:
    h, w, _ = img.shape
    n1 = fbm(w, h, seed)
    n2 = fbm(w, h, seed + 311, octaves=(18, 9, 4, 2))
    n3 = fbm(w, h, seed + 733, octaves=(30, 15, 8, 4))

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = xx / max(1, w - 1)
    ny = yy / max(1, h - 1)
    if band:
        distance = np.abs((nx * 0.75 - ny) + 0.24)
        milky = np.exp(-(distance ** 2) / 0.035)
    else:
        milky = np.zeros((h, w), dtype=np.float32)

    cloud = np.clip((n1 * 0.62 + n2 * 0.38 - 0.43) * 2.6, 0.0, 1.0)
    fine = np.clip((n3 - 0.48) * 2.4, 0.0, 1.0)
    magenta = cloud * (0.35 + 0.65 * np.clip(n2 * 1.4 - 0.25, 0.0, 1.0))
    cyan = cloud * (1 - np.clip(n2 * 1.5 - 0.15, 0.0, 1.0)) * (0.45 + 0.55 * milky)
    violet = cloud * (0.35 + 0.45 * np.clip(n1, 0.0, 1.0))
    starcloud = milky * (0.25 + 0.75 * fine)

    out = img.copy()
    out += magenta[..., None] * np.array([110, 22, 86], dtype=np.float32) * (0.42 * strength)
    out += cyan[..., None] * np.array([16, 78, 120], dtype=np.float32) * (0.48 * strength)
    out += violet[..., None] * np.array([44, 28, 108], dtype=np.float32) * (0.48 * strength)
    out += starcloud[..., None] * np.array([76, 72, 108], dtype=np.float32) * (0.42 * strength)
    return np.clip(out, 0, 255)


def add_stars(base: Image.Image, seed: int, count: int, bright_count: int = 30,
              density_map: np.ndarray | None = None, supersample: int = 2) -> Image.Image:
    """Ajoute un champ d'étoiles avec halo et quelques étoiles à croisillons."""
    rng = random.Random(seed)
    w, h = base.size

    glow = Image.new("RGB", (w * supersample, h * supersample), (0, 0, 0))
    gd = ImageDraw.Draw(glow)
    crisp = Image.new("RGBA", (w * supersample, h * supersample), (0, 0, 0, 0))
    cd = ImageDraw.Draw(crisp)
    s = supersample

    placed = 0
    attempts = 0
    while placed < count and attempts < count * 6:
        attempts += 1
        x = rng.uniform(0, w)
        y = rng.uniform(0, h)
        if density_map is not None:
            ix = min(w - 1, max(0, int(x)))
            iy = min(h - 1, max(0, int(y)))
            if rng.random() > density_map[iy, ix]:
                continue
        brightness = rng.uniform(0.30, 0.92) ** 1.9
        radius = rng.choice([0.45, 0.55, 0.65, 0.8, 0.95, 1.15]) * (0.60 + 0.45 * brightness)
        palette = rng.choice([(255, 255, 255), (220, 235, 255), (255, 240, 210), (185, 225, 255), (255, 205, 225)])
        col = tuple(int(c * (0.55 + 0.45 * brightness)) for c in palette)
        r = radius * s
        cd.ellipse((x * s - r, y * s - r, x * s + r, y * s + r), fill=col + (255,))
        if brightness > 0.72:
            gr = radius * 3.2 * s
            gd.ellipse((x * s - gr, y * s - gr, x * s + gr, y * s + gr), fill=tuple(int(c * 0.22) for c in col))
        placed += 1

    for _ in range(bright_count):
        x = rng.uniform(0, w)
        y = rng.uniform(0, h)
        size = rng.uniform(2.2, 5.6) * s
        palette = rng.choice([(255, 255, 255), (180, 236, 255), (255, 226, 170), (255, 180, 220), (205, 195, 255)])
        gr = size * 3.4
        gd.ellipse((x * s - gr, y * s - gr, x * s + gr, y * s + gr), fill=tuple(int(c * 0.32) for c in palette))
        cd.line((x * s - size * 3.6, y * s, x * s + size * 3.6, y * s), fill=palette + (190,), width=max(1, int(0.8 * s)))
        cd.line((x * s, y * s - size * 3.8, x * s, y * s + size * 3.8), fill=palette + (190,), width=max(1, int(0.8 * s)))
        r = size * 0.75
        cd.ellipse((x * s - r, y * s - r, x * s + r, y * s + r), fill=(255, 255, 255, 255))

    glow_small = glow.resize((w, h), Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(4.0 * max(1, supersample / 2)))
    crisp_small = crisp.resize((w, h), Image.Resampling.LANCZOS)
    out = Image.fromarray(np.clip(np.asarray(base, dtype=np.float32) + np.asarray(glow_small, dtype=np.float32) * 1.2, 0, 255).astype(np.uint8), "RGB")
    out = Image.alpha_composite(out.convert("RGBA"), crisp_small).convert("RGB")
    return out


def glow_layer(size: tuple[int, int], draw_fn, blur: float, strength: float = 1.0) -> Image.Image:
    w, h = size
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    if blur > 0:
        layer = layer.filter(ImageFilter.GaussianBlur(blur))
    if strength != 1.0:
        arr = np.asarray(layer, dtype=np.float32)
        arr[..., 3] = np.clip(arr[..., 3] * strength, 0, 255)
        layer = Image.fromarray(arr.astype(np.uint8), "RGBA")
    return layer


def draw_ringed_planet(canvas: Image.Image, cx: float, cy: float, r: float) -> Image.Image:
    w, h = canvas.size
    s = 2
    hi = Image.new("RGBA", (w * s, h * s), (0, 0, 0, 0))
    cx, cy, r = cx * s, cy * s, r * s

    halo = Image.new("RGBA", hi.size, (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    for i in range(8, 0, -1):
        rr = r * (1.0 + i * 0.11)
        alpha = int(9 + (8 - i) * 2)
        hd.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=(118, 92, 255, alpha))
    halo = halo.filter(ImageFilter.GaussianBlur(18 * s))
    hi = Image.alpha_composite(halo, hi)
    d = ImageDraw.Draw(hi)

    def ring_arcs(back: bool):
        tilt = math.radians(-18)
        rx, ry = r * 2.05, r * 0.52
        steps = 240
        for i in range(steps):
            a0 = 2 * math.pi * i / steps
            a1 = 2 * math.pi * (i + 1) / steps
            mid = (a0 + a1) * 0.5
            front = math.sin(mid) >= 0
            if front != (not back):
                continue
            pts = []
            for a in (a0, a1):
                ex, ey = math.cos(a) * rx, math.sin(a) * ry
                px = cx + ex * math.cos(tilt) - ey * math.sin(tilt)
                py = cy + ex * math.sin(tilt) + ey * math.cos(tilt)
                pts.append((px, py))
            width = max(1, int(r * (0.055 if front else 0.04)))
            col = (246, 196, 96, 235) if front else (170, 140, 90, 170)
            d.line(pts, fill=col, width=width)
            if front and i % 5 < 2:
                d.line(pts, fill=(255, 238, 196, 180), width=max(1, width // 3))
        rx2, ry2 = r * 2.42, r * 0.65
        for i in range(steps):
            a0 = 2 * math.pi * i / steps
            a1 = 2 * math.pi * (i + 1) / steps
            mid = (a0 + a1) * 0.5
            front = math.sin(mid) >= 0
            if front != (not back):
                continue
            pts = []
            for a in (a0, a1):
                ex, ey = math.cos(a) * rx2, math.sin(a) * ry2
                pts.append((cx + ex * math.cos(tilt) - ey * math.sin(tilt),
                            cy + ex * math.sin(tilt) + ey * math.cos(tilt)))
            d.line(pts, fill=(98, 220, 246, 150 if not front else 200), width=max(1, int(r * 0.022)))

    ring_arcs(back=True)

    siz = int(r * 2 + 4)
    planet = Image.new("RGBA", (siz, siz), (0, 0, 0, 0))
    pd = ImageDraw.Draw(planet)
    pc = siz // 2
    for yy in range(siz):
        for_norm = (yy - pc) / r
        if abs(for_norm) >= 1:
            continue
        half = math.sqrt(max(0.0, 1.0 - for_norm * for_norm)) * r
        band = 0.5 + 0.5 * math.sin(for_norm * 5.5 + 0.7)
        light = 0.5 + 0.5 * (for_norm + 1.0) * 0.5
        rr = int(78 + 92 * band + 28 * light)
        gg = int(56 + 48 * (1 - band) + 50 * light)
        bb = int(168 + 55 * band)
        pd.line((pc - half, yy, pc + half, yy), fill=(min(255, rr), min(255, gg), min(255, bb), 255))
    mask = Image.new("L", (siz, siz), 0)
    ImageDraw.Draw(mask).ellipse((pc - r, pc - r, pc + r, pc + r), fill=255)
    planet.putalpha(Image.composite(planet.getchannel("A"), Image.new("L", (siz, siz), 0), mask))
    shade = Image.new("RGBA", (siz, siz), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shade)
    sd.ellipse((pc - r + r * 0.95, pc - r, pc + r * 2.2, pc + r), fill=(4, 4, 28, 175))
    shade = shade.filter(ImageFilter.GaussianBlur(r * 0.11))
    planet = Image.alpha_composite(planet, Image.composite(shade, Image.new("RGBA", (siz, siz), (0, 0, 0, 0)), mask))
    rim = Image.new("RGBA", (siz, siz), (0, 0, 0, 0))
    ImageDraw.Draw(rim).arc((pc - r + 2, pc - r + 2, pc + r - 2, pc + r - 2), 150, 290, fill=(180, 226, 255, 220), width=max(2, int(r * 0.045)))
    planet = Image.alpha_composite(planet, rim)
    hi.alpha_composite(planet, (int(cx - pc), int(cy - pc)))

    d = ImageDraw.Draw(hi)
    ring_arcs(back=False)
    down = hi.resize((w, h), Image.Resampling.LANCZOS)
    return Image.alpha_composite(canvas.convert("RGBA"), down).convert("RGB")


def draw_orbit_system(canvas: Image.Image, cx: float, cy: float) -> Image.Image:
    """Système stellaire stylisé en haut du plateau (écho de la ligne de crête Vosges)."""
    w, h = canvas.size
    s = 2
    hi = Image.new("RGBA", (w * s, h * s), (0, 0, 0, 0))
    cx, cy = cx * s, cy * s

    halo = Image.new("RGBA", hi.size, (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    for i, rr in enumerate([310, 230, 160, 110, 70]):
        hd.ellipse((cx - rr * s, cy - rr * 0.7 * s, cx + rr * s, cy + rr * 0.7 * s), fill=(130, 90, 255, 18 + i * 6))
    halo = halo.filter(ImageFilter.GaussianBlur(28 * s))
    hi = Image.alpha_composite(hi, halo)
    d = ImageDraw.Draw(hi)

    orbits = [(72, 22, -10, 200, 280), (128, 39, -10, 170, 250), (200, 60, -10, 130, 230), (292, 90, -10, 95, 195)]
    for rx, ry, tilt_deg, col_r, col_g in orbits:
        tilt = math.radians(tilt_deg)
        rx, ry = rx * s, ry * s
        pts = []
        for i in range(181):
            a = 2 * math.pi * i / 180
            ex, ey = math.cos(a) * rx, math.sin(a) * ry
            pts.append((cx + ex * math.cos(tilt) - ey * math.sin(tilt),
                        cy + ex * math.sin(tilt) + ey * math.cos(tilt)))
        d.line(pts, fill=(col_r, col_g, 222, 130), width=max(1, int(1.2 * s)))
    for i in range(5):
        rr = (36 - i * 6) * s
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=(255, 196 + i * 8, 96 + i * 14, 55 + i * 30))
    d.ellipse((cx - 15 * s, cy - 15 * s, cx + 15 * s, cy + 15 * s), fill=(255, 250, 228, 255))
    for ang in (0, 45, 90, 135):
        a = math.radians(ang)
        length = (118 if ang in (0, 90) else 68) * s
        d.line((cx - math.cos(a) * length, cy - math.sin(a) * length,
                cx + math.cos(a) * length, cy + math.sin(a) * length), fill=(255, 238, 196, 205), width=max(2, int(2.2 * s)))
    for rx, ry, tilt_deg, ang_deg, radius, color in [
        (128, 39, -10, 22, 8, (96, 222, 255)), (200, 60, -10, 158, 11, (255, 126, 178)),
        (292, 90, -10, 58, 9, (255, 214, 130)), (72, 22, -10, 250, 5, (190, 170, 255)),
    ]:
        tilt = math.radians(tilt_deg)
        a = math.radians(ang_deg)
        ex, ey = math.cos(a) * rx * s, math.sin(a) * ry * s
        px = cx + ex * math.cos(tilt) - ey * math.sin(tilt)
        py = cy + ex * math.sin(tilt) + ey * math.cos(tilt)
        rr = radius * s
        d.ellipse((px - rr, py - rr, px + rr, py + rr), fill=color + (255,))
        d.ellipse((px - rr * 1.9, py - rr * 1.9, px + rr * 1.9, py + rr * 1.9), outline=color + (110,), width=max(1, int(1.1 * s)))

    return Image.alpha_composite(canvas.convert("RGBA"), hi.resize((w, h), Image.Resampling.LANCZOS)).convert("RGB")


def draw_constellation_frame(canvas: Image.Image) -> Image.Image:
    """Motif rétro-futuriste doré/cyan le long des bords : nœuds et circuits-constellations."""
    w, h = canvas.size
    s = 2
    hi = Image.new("RGBA", (w * s, h * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(hi)

    def poly(points, fill, width=2.0):
        d.line([(x * s, y * s) for x, y in points], fill=fill, width=max(1, int(width * s)), joint="curve")

    def node(x, y, r, col):
        d.ellipse(((x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s), fill=col, outline=(8, 8, 24, 255), width=max(1, int(1.1 * s)))
        rr = r * 2.3
        d.ellipse(((x - rr) * s, (y - rr) * s, (x + rr) * s, (y + rr) * s), outline=col[:3] + (130,), width=max(1, int(0.9 * s)))

    gold = (246, 196, 96, 225)
    cyan = (90, 224, 255, 215)
    cream = (250, 243, 224, 230)

    left_paths = [
        ([(18, 520), (48, 520), (70, 552), (70, 620), (98, 650), (98, 712)],
         [(18, 690), (42, 690), (66, 716), (66, 800), (110, 844), (110, 930), (84, 956), (84, 1020)],
         [(18, 880), (46, 880), (72, 906), (72, 980)],
         [(22, 1110), (58, 1110), (88, 1080), (88, 1034)],
         [(24, 1200), (52, 1200), (74, 1222), (74, 1300), (104, 1330), (104, 1380)],
         [(18, 420), (56, 420), (78, 442), (78, 500)],
         [(26, 1460), (56, 1460), (84, 1432), (84, 1380)]),
        ([(869, 520), (839, 520), (817, 552), (817, 620), (789, 650), (789, 712)],
         [(869, 690), (845, 690), (821, 716), (821, 800), (777, 844), (777, 930), (803, 956), (803, 1020)],
         [(869, 880), (841, 880), (815, 906), (815, 980)],
         [(865, 1110), (829, 1110), (799, 1080), (799, 1034)],
         [(863, 1200), (835, 1200), (813, 1222), (813, 1300), (783, 1330), (783, 1380)],
         [(869, 420), (831, 420), (809, 442), (809, 500)],
         [(861, 1460), (831, 1460), (803, 1432), (803, 1380)]),
    ]
    for paths in left_paths:
        color_set = [gold, cyan, gold, cyan, cream, gold, cyan]
        for path, col in zip(paths, color_set):
            poly(path, col[:3] + (165,), 1.8)
            for x, y in path[1:]:
                node(x, y, 3.6 if col == gold else 3.0, col if col != cream else gold)

    for side in (-1, 1):
        cx = w / 2 + side * w * 0.55
        cy = h + 120
        for radius, col, width in [(370, gold, 6), (315, cream, 9), (255, cyan, 4), (200, gold, 3)]:
            bbox = ((cx - radius) * s, (cy - radius) * s, (cx + radius) * s, (cy + radius) * s)
            start = 200 if side < 0 else 250
            end = 262 if side < 0 else 340
            d.arc(bbox, start, end, fill=col[:3] + (195,), width=int(width * s))

    for (x, y, r, col) in [(52, 60, 14, gold), (w - 52, 60, 14, gold), (w - 78, 250, 7, cyan), (78, 250, 7, cyan)]:
        pts = []
        for i in range(8):
            ang = math.pi * i / 4
            rr = r if i % 2 == 0 else r * 0.38
            pts.append((x + math.cos(ang) * rr, y + math.sin(ang) * rr))
        d.polygon([(px * s, py * s) for px, py in pts], fill=col[:3] + (230,))

    return Image.alpha_composite(canvas.convert("RGBA"), hi.resize((w, h), Image.Resampling.LANCZOS)).convert("RGB")


def build_playfield() -> Image.Image:
    W, H = 887, 1774
    arr = gradient_background(W, H)
    arr = add_nebula(arr, seed=1337, strength=0.95, band=True)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx, ny = xx / (W - 1), yy / (H - 1)
    dist = np.abs((nx * 0.75 - ny) + 0.24)
    density = np.clip(0.32 + 0.60 * np.exp(-(dist ** 2) / 0.06), 0.20, 0.95)
    img = add_stars(img, seed=20261222, count=1400, bright_count=26, density_map=density)

    # Zone de jeu centrale assombrie : les cibles et les libellés doivent rester lisibles.
    arr = np.asarray(img, dtype=np.float32).copy()
    cx, cy = W * 0.5, H * 0.46
    rx, ry = W * 0.54, H * 0.27
    veil = np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2))
    arr *= (1.0 - 0.36 * veil)[..., None]
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")

    img = draw_orbit_system(img, W * 0.5, 258)
    img = draw_ringed_planet(img, W * 0.5, 1300, 126)

    layer = glow_layer((W, H), lambda d: (
        d.arc((-330, 980, 420, 1900), 290, 356, fill=(90, 224, 255, 150), width=4),
        d.arc((470, 980, 1220, 1900), 184, 250, fill=(255, 92, 170, 140), width=4),
        d.line((110, 640, 250, 520), fill=(255, 238, 196, 160), width=2),
        d.line((760, 980, 640, 860), fill=(90, 224, 255, 160), width=2),
    ), blur=3.0, strength=1.0)
    img = Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB")

    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)
    constellations = [
        [(360, 700), (420, 640), (486, 676), (528, 604), (600, 632)],
        [(296, 968), (350, 1012), (420, 980), (392, 918), (446, 872)],
        [(560, 1124), (512, 1092), (540, 1040), (610, 1052)],
    ]
    for pts in constellations:
        od.line(pts, fill=(180, 205, 255, 78), width=1)
        for px, py in pts:
            od.ellipse((px - 2.4, py - 2.4, px + 2.4, py + 2.4), fill=(220, 236, 255, 175))
    img = Image.alpha_composite(img.convert("RGBA"), overlay).convert("RGB")

    img = draw_constellation_frame(img)

    vig = Image.new("L", (W, H), 0)
    vd = ImageDraw.Draw(vig)
    vd.ellipse((-int(W * 0.18), -int(H * 0.08), int(W * 1.18), int(H * 1.08)), fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(70))
    dark = Image.new("RGB", (W, H), (3, 3, 14))
    img = Image.composite(img, dark, vig)
    return img


def build_sky() -> Image.Image:
    W, H = 2048, 1024
    arr = gradient_background(W, H)
    arr = add_nebula(arr, seed=77, strength=0.85, band=True)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx, ny = xx / (W - 1), yy / (H - 1)
    dist = np.abs((nx * 0.75 - ny) + 0.24)
    density = np.clip(0.35 + 0.65 * np.exp(-(dist ** 2) / 0.07), 0.2, 1.0)
    img = add_stars(img, seed=909, count=2600, bright_count=48, density_map=density)
    return img


def build_backglass() -> Image.Image:
    W, H = 1612, 550
    arr = gradient_background(W, H)
    arr = add_nebula(arr, seed=555, strength=0.90, band=True)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")
    img = add_stars(img, seed=444, count=620, bright_count=14)

    veil = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    vd = ImageDraw.Draw(veil)
    vd.rounded_rectangle((18, 16, W - 18, H - 16), radius=26, fill=(5, 5, 26, 96), outline=(90, 224, 255, 130), width=2)
    vd.rounded_rectangle((26, 24, W - 26, H - 24), radius=20, outline=(246, 196, 96, 90), width=1)
    img = Image.alpha_composite(img.convert("RGBA"), veil).convert("RGB")

    d = ImageDraw.Draw(img)
    for rx, ry, col in [(430, 130, (90, 224, 255, 70)), (520, 170, (246, 196, 96, 55))]:
        d.arc((W // 2 - rx, H // 2 - ry, W // 2 + rx, H // 2 + ry), 0, 360, fill=col, width=2)
    for x, y, r in [(96, 72, 3), (W - 110, 88, 2), (W - 150, H - 80, 3), (120, H - 96, 2)]:
        d.ellipse((x - r * 3, y - r * 3, x + r * 3, y + r * 3), fill=(255, 238, 196, 150))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 250, 230, 255))
    return img


def build_card(title: str, rows: list[tuple[str, str]], path: str) -> None:
    W, H = 2912, 1440
    arr = gradient_background(W // 4, H // 4)
    bg = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").resize((W, H), Image.Resampling.BICUBIC)
    bg = Image.fromarray(np.clip(np.asarray(bg, dtype=np.float32) * 0.9, 0, 255).astype(np.uint8), "RGB")
    bg = add_stars(bg, seed=sum(ord(c) for c in title), count=260, bright_count=4, supersample=1)
    img = bg.convert("RGB")
    d = ImageDraw.Draw(img)

    d.rounded_rectangle((42, 42, W - 42, H - 42), radius=54, fill=(6, 6, 26), outline=(246, 196, 96), width=9)
    d.rounded_rectangle((64, 64, W - 64, H - 64), radius=40, outline=(90, 224, 255), width=3)

    title_font = font("BigShouldersDisplay-ExtraBold.ttf", 160)
    tb = d.textbbox((0, 0), title, font=title_font)
    d.text(((W - (tb[2] - tb[0])) / 2, 112), title, font=title_font, fill=(250, 243, 224))
    d.line((300, 310, W - 300, 310), fill=(246, 196, 96), width=6)

    key_font = font("BigShouldersDisplay-ExtraBold.ttf", 112)
    row_font = font("Barlow-Medium.ttf", 92)
    y = 408
    step = 236
    for key, label in rows:
        kb = d.textbbox((0, 0), key, font=key_font)
        lb = d.textbbox((0, 0), label, font=row_font)
        key_w = kb[2] - kb[0]
        label_w = lb[2] - lb[0]
        gap = 96
        total = key_w + gap + label_w
        x = (W - total) / 2
        d.text((x, y + 10), key, font=key_font, fill=(246, 196, 96))
        d.text((x + key_w + gap, y), label, font=row_font, fill=(226, 236, 255))
        y += step

    for i in range(5):
        x = W / 2 - 240 + i * 120
        d.polygon([(x, H - 105), (x + 9, H - 93), (x + 24, H - 90), (x + 9, H - 84),
                   (x, H - 68), (x - 9, H - 84), (x - 24, H - 90), (x - 9, H - 93)], fill=(246, 196, 96))

    # Puissance de deux : évite les défauts de compression NPOT des petites cartes imprimées.
    img.resize((2048, 1024), Image.Resampling.LANCZOS).save(path, optimize=True)


def main():
    scene_path = os.path.join(OUT, "GalaxiePlayfield.png")
    build_playfield().save(scene_path, optimize=True)
    print("écrit", scene_path)

    sky_path = os.path.join(OUT, "GalaxieSky.png")
    build_sky().save(sky_path, optimize=True)
    print("écrit", sky_path)

    bg_path = os.path.join(OUT, "GalaxieBackglass.png")
    build_backglass().save(bg_path, optimize=True)
    print("écrit", bg_path)

    build_card("COMMANDES", [
        ("Q", "FLIPPER GAUCHE"),
        ("D", "FLIPPER DROIT"),
        ("ESPACE", "CHARGER / LANCER"),
        ("ÉCHAP", "PAUSE"),
    ], os.path.join(OUT, "GalaxieControlsCard.png"))
    print("écrit", os.path.join(OUT, "GalaxieControlsCard.png"))

    build_card("ODYSSÉE GALACTIQUE", [
        ("3 SOLEILS", "ALIGNER PUIS SUPERNOVA"),
        ("TROU DE VER", "TRAVERSER L'ORBITE"),
        ("SPINNER", "ALLUMER LA COMÈTE"),
        ("TROU NOIR", "OBJECTIF FINAL"),
    ], os.path.join(OUT, "GalaxieRulesCard.png"))
    print("écrit", os.path.join(OUT, "GalaxieRulesCard.png"))


if __name__ == "__main__":
    main()
