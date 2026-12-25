"""Génère l'identité visuelle de la table Galaxie (thème espace / étoiles).

Toutes les images sont procédurales et reproductibles, dessinées pour la géométrie VPE d'Industries :
- GalaxiePlayfield  : plateau 2048 x 4096, motifs calés sur les pièces
- GalaxiePanel, GalaxiePlate* : plaques ; GalaxiePlanet*, GalaxieBlackHole : dessus de bumpers
- GalaxieSky, GalaxieBackglass, GalaxieControlsCard, GalaxieRulesCard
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


def star_field(img: Image.Image, seed: int, count: int, bright: int, scale: float) -> Image.Image:
    """Champ d'étoiles fin, à la résolution finale : points nets et quelques halos."""
    rng = random.Random(seed)
    w, h = img.size
    glow = Image.new("RGB", (w // 4, h // 4))
    gd = ImageDraw.Draw(glow)
    out = img.convert("RGB")
    d = ImageDraw.Draw(out)
    tints = [(255, 255, 255), (214, 230, 255), (255, 238, 208), (188, 226, 255), (255, 208, 228)]
    for i in range(count + bright):
        x, y, c = rng.uniform(0, w), rng.uniform(0, h), rng.choice(tints)
        big = i >= count
        k = 1.0 if big else rng.uniform(0.25, 0.8)
        r = scale * (rng.uniform(1.5, 2.4) if big else rng.uniform(0.5, 1.1))
        d.ellipse((x - r, y - r, x + r, y + r), fill=tuple(int(v * k) for v in c))
        if big:
            g = r * 2.2
            gd.ellipse(((x - g) / 4, (y - g) / 4, (x + g) / 4, (y + g) / 4), fill=tuple(v // 2 for v in c))
    glow = glow.filter(ImageFilter.GaussianBlur(2.2 * scale)).resize((w, h), Image.Resampling.BICUBIC)
    return Image.fromarray(np.clip(np.asarray(out, np.float32) + np.asarray(glow, np.float32), 0, 255).astype(np.uint8), "RGB")


def space(width: int, height: int, seed: int, strength: float) -> Image.Image:
    """Fond nébuleux calculé en petit puis agrandi : un dégradé n'a pas besoin de détail."""
    small = add_nebula(gradient_background(width // 4, height // 4), seed=seed, strength=strength, band=True)
    return Image.fromarray(small.astype(np.uint8), "RGB").resize((width, height), Image.Resampling.BICUBIC)


def label(d: ImageDraw.ImageDraw, xy, text: str, size: int, fill, name: str = "Barlow-Medium.ttf", spacing: int = 0) -> None:
    """Texte centré sur xy, avec approche réglable."""
    f = font(name, size)
    width = sum(d.textlength(c, font=f) for c in text) + spacing * (len(text) - 1)
    x, y = xy[0] - width / 2, xy[1]
    for c in text:
        d.text((x, y), c, font=f, fill=fill, anchor="lm")
        x += d.textlength(c, font=f) + spacing


# Repères du plateau VPE d'Industries, en mètres locaux (x vers la droite, z vers le fond).
PF_WIDTH, PF_LENGTH = 0.5138, 1.1669
PLANETS = [
    ("Or", (0.2840, 0.4010), (255, 184, 84)),
    ("Magenta", (0.3660, 0.3700), (255, 96, 178)),
    ("Cyan", (0.3570, 0.2350), (84, 220, 255)),
    ("Violet", (0.2780, 0.2680), (168, 128, 255)),
]
BLACK_HOLE, WORMHOLE = (0.1193, 0.3839), (0.1190, 0.5740)
LYRE = [(0.0883, 0.6631), (0.0973, 0.6365), (0.1061, 0.6058)]
ORION = [(0.3755, 0.6167), (0.3875, 0.6477), (0.3995, 0.6787)]


def build_playfield() -> Image.Image:
    """Plateau 2048 x 4096. Chaque motif désigne une vraie pièce ; le centre reste calme."""
    W, H = 2048, 4096
    at = lambda p: (p[0] / PF_WIDTH * W, p[1] / PF_LENGTH * H)
    img = star_field(space(W, H, 1337, 1.15), 20261223, 2600, 46, 1.7)

    light = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(light)

    def ellipse(c, rx, ry, color, alpha, width):
        d.ellipse((c[0] - rx, c[1] - ry, c[0] + rx, c[1] + ry), outline=color + (alpha,), width=width)

    # Système solaire : une étoile au centre des quatre planètes, orbites passant par elles.
    cx = sum(at(p)[0] for _, p, _ in PLANETS) / 4
    cy = sum(at(p)[1] for _, p, _ in PLANETS) / 4
    for _, p, color in PLANETS:
        x, y = at(p)
        r = math.hypot(x - cx, y - cy)
        ellipse((cx, cy), r, r, color, 90, 4)
        ellipse((x, y), 196, 196, color, 150, 5)
    for k in range(9):
        r = 86 - k * 8
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(255, 208 + k * 4, 120 + k * 14, 26 + k * 12))
    for k in range(8):
        a, r = math.pi * k / 4, 150 if k % 2 == 0 else 112
        d.line((cx + math.cos(a) * 60, cy + math.sin(a) * 60, cx + math.cos(a) * r, cy + math.sin(a) * r), fill=(255, 226, 168, 210), width=5)

    def spiral(c, inner, outer, turns, colors):
        for arm, color in enumerate(colors):
            pts = []
            for i in range(181):
                t = i / 180
                a = t * turns * 2 * math.pi + arm * 2 * math.pi / len(colors)
                r = inner + (outer - inner) * t
                pts.append((c[0] + math.cos(a) * r, c[1] + math.sin(a) * r))
            for i in range(180):
                d.line(pts[i:i + 2], fill=color + (int(215 * (1 - i / 200)),), width=max(2, int(11 * (1 - i / 210))))

    spiral(at(BLACK_HOLE), 150, 262, 0.55, [(255, 122, 48), (255, 184, 84), (255, 122, 48), (255, 184, 84)])
    spiral(at(WORMHOLE), 98, 176, 0.75, [(84, 220, 255), (168, 128, 255), (255, 96, 178)])

    # Constellations : les trois inserts de chaque côté sont leurs étoiles.
    for stars, color, side in ((LYRE, (255, 184, 84), 1), (ORION, (84, 220, 255), -1)):
        pts = [at(p) for p in stars]
        far = [(pts[0][0] + side * 150, pts[0][1] + 74), (pts[1][0] + side * 214, pts[1][1] - 20)] if side > 0 else \
              [(pts[1][0] + side * 214, pts[1][1] + 8), (pts[2][0] + side * 150, pts[2][1] + 60)]
        chain = pts + far if side > 0 else far[::-1] + pts[::-1]
        d.line(chain, fill=color + (120,), width=4)
        for x, y in far:
            d.ellipse((x - 9, y - 9, x + 9, y + 9), fill=(255, 255, 255, 230))

    # Voie lactée : traînée vers l'entrée de la rampe, dans l'axe des flèches lumineuses.
    x0, y0, x1, y1 = 1100, 2420, 1500, 1830
    for k in range(-3, 4):
        d.line((x0 + k * 26, y0 + k * 18, x1 + k * 11, y1 + k * 8), fill=(168, 128, 255, 74 - abs(k) * 17), width=7)

    # Couloirs latéraux, comme les guides imprimés d'Industries mais en trajectoires courbes.
    for side, color in ((-1, (84, 220, 255)), (1, (255, 96, 178))):
        for off, alpha, width in ((0, 170, 8), (16, 80, 4)):
            pts = []
            for i in range(61):
                t = i / 60
                bend = 760 - 180 * (1 - t) ** 2
                pts.append((966 + side * (bend + off - 10), 2440 + t * 1020))
            d.line(pts, fill=color + (alpha,), width=width)

    glow = light.resize((W // 4, H // 4), Image.Resampling.BILINEAR).filter(ImageFilter.GaussianBlur(7)).resize((W, H), Image.Resampling.BICUBIC)
    img = Image.alpha_composite(Image.alpha_composite(img.convert("RGBA"), glow), light).convert("RGB")

    # Planète à anneaux derrière le titre : dessinée à part puis fondue, pour rester discrète.
    box = (470, 2360, 1466, 2960)
    crop = img.crop(box)
    img.paste(Image.blend(crop, draw_ringed_planet(crop, 498, 250, 148), 0.92), box[:2])

    d = ImageDraw.Draw(img)
    label(d, (946, 2866), "GALAXIE", 216, CREAM, "BigShouldersDisplay-ExtraBold.ttf", 14)
    label(d, (946, 3000), "ODYSSÉE EN SEPT ÉTAPES", 42, GOLD, spacing=4)
    label(d, (at(WORMHOLE)[0] + 236, 1862), "TROU DE VER", 50, (150, 232, 255), spacing=3)
    label(d, (at(BLACK_HOLE)[0] + 60, 1662), "TROU NOIR", 50, (255, 160, 96), spacing=3)
    label(d, (760, 2300), "LYRE", 54, GOLD, spacing=8)
    label(d, (1296, 2440), "ORION", 54, (150, 232, 255), spacing=8)
    label(d, (1010, 2090), "VOIE LACTÉE", 50, (206, 184, 255), spacing=3)
    return img


def build_panel() -> Image.Image:
    """Tôle spatiale sans texte, pour toutes les plaques du plateau."""
    img = space(1024, 2048, 91, 0.7)
    img = Image.blend(img, Image.new("RGB", img.size, (30, 22, 74)), 0.42)
    return star_field(img, 5, 420, 8, 1.2)


def build_plate(size, word: str, sub: str, center, angle: float, font_size: int, color, seed: int) -> Image.Image:
    """Plaque latérale : mot incliné dans l'axe de la pièce."""
    w, h = size
    img = Image.blend(space(w, h, seed, 0.8), Image.new("RGB", size, (34, 24, 84)), 0.45)
    img = star_field(img, seed, 130, 4, 1.1)
    layer = Image.new("RGBA", (1100, 300), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    label(d, (550, 120), word, font_size, CREAM + (255,), "BigShouldersDisplay-ExtraBold.ttf", 6)
    half = d.textlength(word, font=font("BigShouldersDisplay-ExtraBold.ttf", font_size)) / 2 + 10
    d.line((550 - half, 196, 550 + half, 196), fill=color + (255,), width=5)
    label(d, (550, 228), sub, max(26, font_size // 5), color + (255,), spacing=3)
    turned = layer.rotate(angle, expand=True, resample=Image.Resampling.BICUBIC)
    img.paste(turned, (int(center[0] * w - turned.width / 2), int(center[1] * h - turned.height / 2)), turned)
    return img


def build_planet(color, seed: int, bands: float) -> Image.Image:
    """Dessus de bumper : une planète éclairée, vue de face, cadrée sur le disque."""
    n = 512
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = (xx - 256) / 236, (yy - 256) / 236
    r = np.sqrt(x * x + y * y)
    z = np.sqrt(np.clip(1 - r * r, 0, 1))
    noise = fbm(n, n, seed, octaves=(26, 13, 6, 3))
    stripe = 0.5 + 0.5 * np.sin((y * 0.94 + x * 0.34) * bands + (noise - 0.5) * 7)
    tone = 0.42 + 0.44 * stripe + 0.30 * (noise - 0.5)
    shade = np.clip(0.30 + 0.86 * (-0.42 * x - 0.52 * y + 0.74 * z), 0.16, 1.15)
    base = np.array(color, np.float32)
    light = base * 0.45 + 255 * 0.55
    surface = (base[None, None] * (1 - stripe[..., None] * 0.55) + light[None, None] * stripe[..., None] * 0.55) * (tone * shade)[..., None] * 1.25
    rim = np.exp(-((r - 0.985) / 0.035) ** 2)[..., None] * base * 0.9
    out = np.where((r <= 1)[..., None], surface + rim, np.array([12, 9, 34], np.float32) + rim)
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGB")


def build_black_hole() -> Image.Image:
    """Dessus du bumper boss : disque d'accrétion autour d'un cœur noir."""
    n = 512
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = (xx - 256) / 236, (yy - 256) / 236
    r, a = np.sqrt(x * x + y * y), np.arctan2(y, x)
    swirl = 0.62 + 0.38 * np.sin(a * 3 + r * 13) * (0.6 + 0.8 * fbm(n, n, 12))
    disk = np.exp(-((r - 0.60) / 0.17) ** 2) * swirl
    photon = np.exp(-((r - 0.405) / 0.022) ** 2)
    out = disk[..., None] * np.array([255, 116, 34], np.float32) + (disk ** 3)[..., None] * np.array([40, 110, 90], np.float32)
    out += photon[..., None] * np.array([255, 226, 176], np.float32) + np.array([9, 5, 20], np.float32) * np.clip(r - 0.4, 0, 1)[..., None] * 2
    out[r < 0.39] = (2, 1, 5)
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGB")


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

    # Aucun tracé : les cartes et les textes du fronton occupent toute la surface.
    return img


def build_card(title: str, rows: list[tuple[str, str]]) -> Image.Image:
    """Carte du tablier : grands corps, car elle est vue de loin."""
    W, H = 2048, 1130
    img = star_field(space(W, H, sum(map(ord, title)), 0.6), len(title), 160, 4, 1.6)
    img = Image.blend(img, Image.new("RGB", (W, H), (22, 16, 60)), 0.5)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((26, 26, W - 26, H - 26), radius=60, outline=GOLD, width=12)
    label(d, (W / 2, 150), title, 176, CREAM, "BigShouldersDisplay-ExtraBold.ttf", 10)
    d.line((220, 262, W - 220, 262), fill=GOLD, width=6)
    key, text = font("BigShouldersDisplay-ExtraBold.ttf", 126), font("Barlow-Medium.ttf", 92)
    step = (H - 330) / len(rows)
    for i, (k, v) in enumerate(rows):
        y = 262 + 34 + step * (i + 0.5)
        d.text((W * 0.35, y), k, font=key, fill=GOLD, anchor="rm")
        d.text((W * 0.385, y), v, font=text, fill=(232, 238, 255), anchor="lm")
    return img


def main():
    def save(name: str, image: Image.Image) -> None:
        path = os.path.join(OUT, name + ".png")
        image.save(path)
        print("écrit", path)

    save("GalaxiePlayfield", build_playfield())
    save("GalaxiePanel", build_panel())
    save("GalaxiePlateLeftSling", build_plate((512, 1081), "GALAXIE", "SECTEUR 7", (0.42, 0.50), 75, 150, GOLD, 21))
    save("GalaxiePlateRightSling", build_plate((512, 1054), "ODYSSÉE", "SECTEUR 7", (0.56, 0.50), 75, 150, (255, 130, 196), 22))
    save("GalaxiePlateRight", build_plate((512, 1547), "ORION", "CONSTELLATION", (0.42, 0.40), 90, 190, CYAN, 23))
    save("GalaxiePlateLeft", build_plate((512, 2127), "LYRE", "CONSTELLATION", (0.70, 0.44), 90, 132, GOLD, 24))
    for i, (name, _, color) in enumerate(PLANETS):
        save("GalaxiePlanet" + name, build_planet(color, 40 + i, (15, 7, 11, 19)[i]))
    save("GalaxieBlackHole", build_black_hole())
    save("GalaxieSky", build_sky())
    save("GalaxieBackglass", build_backglass())
    save("GalaxieControlsCard", build_card("COMMANDES", [
        ("Q / A", "FLIPPER GAUCHE"), ("D", "FLIPPER DROIT"), ("ESPACE", "CHARGER / LANCER"), ("ÉCHAP", "PAUSE")]))
    save("GalaxieRulesCard", build_card("ODYSSÉE", [
        ("3 ÉTOILES", "ALLUMER LYRE OU ORION"), ("RAMPE", "SUIVRE LA VOIE LACTÉE"),
        ("SCOOP", "PASSER LE TROU DE VER"), ("4 PLANÈTES", "SUPERNOVA")]))


if __name__ == "__main__":
    main()
