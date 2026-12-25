"""Plan à l'échelle de la table « Galaxie — Horizon » : géométrie en mm, contrôles, page HTML,
et `Assets/Data/HorizonLayout.json` que lit le constructeur Unity (BuildHorizonTable).

Origine en haut à gauche du plateau (514 x 1067 mm), y vers les flippers.
Usage : python Tools/galaxie/plan_table.py
"""
import json, math, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]

BALL = 27.0
WALL = 4.0   # demi-épaisseur d'un mur ou d'un poteau

def arc(cx, cy, r, a0, a1, n=18):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def mirror(pts):
    return [(470 - x, y) for x, y in pts]

# --- murs au niveau du plateau : (groupe, polyligne) ------------------------------
SLING = [(90, 727), (90, 818), (140, 856), (90, 727)]
GUIDE = [(46, 730), (46, 852), (127, 898.5)]
WALLS = [
    ("exterieur", [(2, 1060), (2, 142)] + arc(142, 142, 140, 180, 270) + arc(372, 142, 140, 270, 360) + [(512, 1060)]),
    ("couloir", [(473, 1060), (473, 170)]),
    ("orbite G", [(62, 405), (62, 160)] + arc(142, 160, 80, 180, 262)),
    # Poche des astéroïdes : son fond ramène la bille dans l'orbite gauche par une ouverture.
    ("poche", [(188, 385), (62, 455), (62, 560)]),
    ("orbite D", [(263, 118), (263, 92)] + arc(340, 160, 80, 272, 360) + [(420, 520)]),
    ("epaule", [(473, 584), (457, 608)]),          # fait rouler la bille sur le flipper du haut
    ("deflecteur", [(276, 239), (420, 165)]),   # ferme le dos de la rampe droite
    ("horizon", [(188, 420), (188, 325)] + arc(272, 325, 84, 180, 360) + [(356, 420)]),
    ("horizon", [(234, 396), (234, 325)] + arc(272, 325, 38, 180, 360) + [(310, 396)]),
    ("rampe G", [(72, 560), (72, 470)]), ("rampe G", [(126, 560), (126, 470)]),
    ("rampe D", [(356, 520), (356, 430)]), ("rampe D", [(410, 520), (410, 430)]),
    ("entonnoir", [(2, 985), (205, 1045)]), ("entonnoir", [(473, 985), (265, 1045)]),
    ("scoop", [(138, 478), (146, 470), (170, 470), (178, 476), (188, 420)]),
    ("sling G", SLING), ("sling D", mirror(SLING)),
    ("guide G", GUIDE), ("guide D", mirror(GUIDE)),
] + [("couloirs hauts", [(x, 86), (x, 118)]) for x in (134, 177, 220)]
BANK = ("bouclier", [(238, 400), (306, 400)])
BUMPERS = [(125, 204), (216, 186), (125, 290)]
BUMPER_R = 24
UPPER = [(452, 625), (394.7, 665.1)]          # flipper du haut au repos

# --- tirs : (nom, point d'entrée, flippers qui doivent l'atteindre) ----------------
SHOTS = [
    ("Orbite gauche", (32, 560), "D"), ("Rampe Comète", (99, 560), "D"),
    ("Trou de ver", (158, 498), "D H"), ("Horizon gauche", (211, 420), "G D H"),
    ("Singularité", (272, 420), "G D"), ("Horizon droit", (333, 420), "G D"),
    ("Rampe Station", (383, 520), "G"), ("Orbite droite", (445, 520), "G"),
]
MAGNET, DISC, HOLE, SCOOP = (212, 715), (212, 715), (272, 350), (158, 494)

def bat(side):
    if side == "G": return [(140 + 80 * t / 20, 915) for t in range(8, 21)]
    if side == "D": return [(330 - 80 * t / 20, 915) for t in range(8, 21)]
    return [(452 - 70 * t / 20, 625) for t in range(8, 21)]

# --- géométrie --------------------------------------------------------------------
def pt_seg(p, a, b):
    ax, ay = b[0] - a[0], b[1] - a[1]
    L = ax * ax + ay * ay
    t = 0 if L == 0 else max(0, min(1, ((p[0] - a[0]) * ax + (p[1] - a[1]) * ay) / L))
    return math.hypot(p[0] - a[0] - t * ax, p[1] - a[1] - t * ay)

def seg_seg(a, b, c, d):
    def side(p, q, r): return (q[0]-p[0])*(r[1]-p[1]) - (q[1]-p[1])*(r[0]-p[0])
    if side(a, b, c) * side(a, b, d) < 0 and side(c, d, a) * side(c, d, b) < 0: return 0
    return min(pt_seg(a, c, d), pt_seg(b, c, d), pt_seg(c, a, b), pt_seg(d, a, b))

def segments(pts): return list(zip(pts, pts[1:]))

def clearance(a, b, with_bank=True, with_upper=True):
    """Distance libre entre le trajet a-b du centre de la bille et le premier obstacle."""
    walls = WALLS + ([BANK] if with_bank else []) + ([("flipper H", UPPER)] if with_upper else [])
    best = min((seg_seg(a, b, c, d) - WALL, n) for n, pts in walls for c, d in segments(pts))
    return min([best] + [(pt_seg(c, a, b) - BUMPER_R, "bumper") for c in BUMPERS])

def open_line(origins, target, **kw):
    best = max((clearance(o, target, **kw)[0], o) for o in origins)
    return best[0] >= BALL / 2, best[1], best[0]

def shot_report():
    rows = []
    for name, target, sides in SHOTS:
        for s in sides.split():
            ok, origin, room = open_line(bat(s), target, with_bank=name != "Singularité", with_upper=s != "H")
            angle = math.degrees(math.atan2(target[0] - origin[0], origin[1] - target[1]))
            rows.append((name, s, ok, origin, target, angle, room))
    return rows

def pinches():
    """Intervalles entre 25 et 35 mm, mur à mur ou mur à bumper : la bille (27 mm) peut s'y coincer."""
    lines = WALLS + [BANK, ("flipper H", UPPER)]
    found = {}
    for i, (na, a) in enumerate(lines):
        for nb, b in lines[i + 1:]:
            if na == nb or {na, nb} in ({"exterieur", "couloir"}, {"exterieur", "entonnoir"}, {"couloir", "epaule"}): continue   # couloir du lanceur : une bille exactement
            if {na, nb} == {"couloir", "orbite D"}: continue           # l'orbite elle-même, 45 mm
            d = min(seg_seg(*x, *y) for x in segments(a) for y in segments(b))
            d -= 2 * WALL
            if 25 <= d < 35: found[(na, nb)] = d
        for c in BUMPERS:
            d = min(pt_seg(c, *x) for x in segments(a)) - BUMPER_R - WALL
            if 25 <= d < 35: found[(na, "bumper")] = d
    for i, a in enumerate(BUMPERS):
        for b in BUMPERS[i + 1:]:
            d = math.dist(a, b) - 2 * BUMPER_R
            if 25 <= d < 35: found[("bumper", "bumper")] = d
    return found

SHOT_ROWS = shot_report()
FRONDE = [n for n, t, _ in SHOTS if clearance(MAGNET, t, with_bank=n != "Singularité")[0] >= BALL / 2 + 2]

# --- dessin -----------------------------------------------------------------------
def path(pts): return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in pts)

def smooth(pts):
    d = f"M{pts[0][0]} {pts[0][1]}"
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i-1, 0)], pts[i], pts[i+1], pts[min(i+2, len(pts)-1)]
        d += (f" C{p1[0]+(p2[0]-p0[0])/6:.1f} {p1[1]+(p2[1]-p0[1])/6:.1f}"
              f" {p2[0]-(p3[0]-p1[0])/6:.1f} {p2[1]-(p3[1]-p1[1])/6:.1f} {p2[0]} {p2[1]}")
    return d

def turn(cx, cy, r, h0, h1, n=6):
    """Demi-tour de rampe, de la gauche vers la droite si r > 0."""
    return [(round(cx - r * math.cos(math.pi * i / n), 1), round(cy - abs(r) * math.sin(math.pi * i / n), 1),
             round(h0 + (h1 - h0) * i / n, 1)) for i in range(n + 1)]

# (couleur, nom, largeurs entrée/sortie, points x, y, hauteur au-dessus du plateau)
RAMPS = [
    ("#38d6e8", "Comète", 46, 34, [(99, 562, 0), (99, 434, 36), (99, 340, 60)] + turn(63, 285, -36, 74, 76)
        + [(27, 350, 72), (27, 440, 64), (31, 540, 53), (42, 640, 40), (60, 710, 35), (68, 755, 32), (68, 792, 30)]),
    ("#ff5fa8", "Station", 46, 34, [(383, 522, 0), (383, 394, 36), (383, 290, 64)] + turn(422.5, 170, 39.5, 86, 86)
        + [(462, 250, 80), (462, 340, 72), (462, 480, 58), (458, 600, 46), (436, 690, 37), (406, 738, 33), (402, 768, 31), (402, 795, 30)]),
    ("#ffb84a", "Quasar", 34, 34, [(272, 320, 122)] + turn(320, 255, 48, 118, 108)
        + [(376, 320, 100), (392, 400, 84), (408, 480, 64), (415, 540, 46), (416, 582, 32)]),
]

def svg():
    o = ['<svg viewBox="-6 -6 526 1079" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Plan à l\'échelle de la table">',
         '<path class="field" d="M2 1064V142A140 140 0 0 1 142 2H372A140 140 0 0 1 512 142V1064Z"/>']
    o.append(f'<g class="disc"><circle cx="{DISC[0]}" cy="{DISC[1]}" r="60"/>')
    for k in range(3):
        o.append(f'<path d="{smooth([(DISC[0] + (6+k2*9)*math.cos(k*2.094+k2*.75), DISC[1] + (6+k2*9)*math.sin(k*2.094+k2*.75)) for k2 in range(6)])}"/>')
    o.append('</g>')
    o.append(f'<g class="magnet"><circle cx="{MAGNET[0]}" cy="{MAGNET[1]}" r="24"/><circle cx="{MAGNET[0]}" cy="{MAGNET[1]}" r="13"/></g>')
    o.append('<g class="shots">')
    for name, s, ok, a, b, _, _ in SHOT_ROWS:
        o.append(f'<path class="s{s}{"" if ok else " bad"}" d="{path([a, b])}"/>')
    o.append('</g><g class="fronde">')
    for n, t, _ in SHOTS:
        if n in FRONDE: o.append(f'<path d="{path([MAGNET, t])}"/>')
    o.append('</g>')
    o.append(f'<circle class="hole" cx="{HOLE[0]}" cy="{HOLE[1]}" r="21"/><circle class="hole" cx="{SCOOP[0]}" cy="{SCOOP[1]}" r="15"/>')
    for n, pts in WALLS:
        cls = "sling" if n.startswith("sling") else "wall"
        o.append(f'<path class="{cls}" d="{path(pts)}"/>')
        if n.startswith(("horizon", "rampe", "orbite")):
            end = pts[0] if n != "orbite D" else pts[-1]
            o.append(f'<circle class="post" cx="{end[0]}" cy="{end[1]}" r="5"/>')
    for k in range(3):
        o.append(f'<rect class="drop" x="{240 + k*22}" y="395" width="20" height="10" rx="2"/>')
    for x, y in BUMPERS:
        o.append(f'<circle class="bumper" cx="{x}" cy="{y}" r="{BUMPER_R}"/><circle class="cap" cx="{x}" cy="{y}" r="15"/>')
    o.append('<path class="spinner" d="M9 440H55"/><path class="gate" d="M131 8L131 74M475 168L508 147M4 652L40 684"/>')
    o.append('<g class="flip"><path d="M140 915L209 955"/><path d="M330 915L261 955"/><path class="upper" d="' + path(UPPER) + '"/></g>')
    o.append('<g class="orrery"><circle cx="272" cy="325" r="103"/>')
    for k, a in enumerate((222, 255, 286, 320, 18)):
        x, y = 272 + 103 * math.cos(math.radians(a)), 325 + 103 * math.sin(math.radians(a))
        o.append(f'<circle class="planet p{k}" cx="{x:.1f}" cy="{y:.1f}" r="9"/>')
    o.append('</g><g class="ramps">')
    for color, _, _, _, pts in RAMPS:
        pts = [(x, y) for x, y, _ in pts]
        o.append(f'<path class="bed" stroke="{color}" d="{smooth(pts)}"/><path class="rail" stroke="{color}" d="{smooth(pts)}"/>')
    for y in (300, 330, 360): o.append(f'<circle class="ball" cx="462" cy="{y}" r="13.5"/>')
    o.append('</g><circle class="ball" cx="493" cy="1020" r="13.5"/><path class="kick" d="M24 985V940M15 951L24 938L33 951"/>')
    for i, (n, (x, y), _) in enumerate(SHOTS, 1):
        dy = 24 if i not in (5,) else 36
        o.append(f'<g class="num"><circle cx="{x}" cy="{y+dy}" r="13"/><text x="{x}" y="{y+dy+5}">{i}</text></g>')
    for x, y, t, c in [(200, 70, "COULOIRS", ""), (148, 372, "ASTÉROÏDES", ""), (272, 386, "TROU NOIR", "gold"),
                       (212, 800, "LA GALAXIE", "violet"), (375, 692, "FLIPPER HAUT", ""),
                       (100, 700, "COMÈTE", "cyan"), (345, 122, "STATION", "pink"), (168, 30, "PORTE", "")]:
        o.append(f'<text class="lab {c}" x="{x}" y="{y}">{t}</text>')
    o.append('</svg>')
    return "".join(o)

FLIP = {"G": "gauche", "D": "droit", "H": "haut"}

def page():
    pin = pinches()
    bad = [r for r in SHOT_ROWS if not r[2]]
    rows = "".join(
        f"<tr><td class='n'>{i}</td><td>{n}</td><td>{', '.join(FLIP[s] for s in sides.split())}</td></tr>"
        for i, (n, _, sides) in enumerate(SHOTS, 1))
    check = (f"<b>{len(SHOT_ROWS) - len(bad)}/{len(SHOT_ROWS)}</b> trajectoires flipper → entrée dégagées pour une bille de 27 mm · "
             f"<b>{len(pin)}</b> passage(s) de 25 à 35 mm · la fronde a une ligne libre vers <b>{len(FRONDE)}/8</b> tirs.")
    return TEMPLATE.replace("__SVG__", svg()).replace("__ROWS__", rows).replace("__CHECK__", check).replace("__FRONDE__", str(len(FRONDE)))

TEMPLATE = """<!doctype html><html lang="fr"><head><meta charset="utf-8"><title>Galaxie — Horizon · plan de table</title>
<style>
:root{--bg:#070a1c;--panel:#10152f;--ink:#e9e6ff;--dim:#9b98c4;--gold:#ffb84a;--cyan:#38d6e8;--pink:#ff5fa8;--violet:#a58bff}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.55 "Barlow","Segoe UI",sans-serif}
main{display:grid;grid-template-columns:minmax(320px,560px) minmax(300px,1fr);gap:28px;max-width:1240px;margin:auto;padding:24px}
@media(max-width:760px){main{grid-template-columns:1fr}}
h1{font-size:34px;line-height:1.1;margin:0 0 4px;letter-spacing:.02em}h2{font-size:13px;letter-spacing:.16em;text-transform:uppercase;color:var(--gold);margin:26px 0 8px}
p{margin:0 0 8px}.dim{color:var(--dim)}section.card{background:var(--panel);border-radius:14px;padding:4px 16px 12px;margin-top:14px}
.board{position:sticky;top:12px;align-self:start}svg{width:100%;height:auto;max-height:calc(100vh - 124px)}
.tools{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:8px}.tools label{background:var(--panel);border-radius:99px;padding:5px 12px;cursor:pointer;font-size:13px}
table{border-collapse:collapse;width:100%}td{padding:5px 8px;border-top:1px solid #262c55}td.n{color:var(--gold);width:28px;font-weight:600}
ul{padding-left:18px;margin:0}li{margin:0 0 6px}b{font-weight:600}
.field{fill:#0b1030;stroke:#4a4f8c;stroke-width:4}.wall{fill:none;stroke:#e9e6ff;stroke-width:4;stroke-linecap:round;stroke-linejoin:round}
.sling{fill:#2b1d4d;stroke:var(--pink);stroke-width:4;stroke-linejoin:round}.post{fill:#e9e6ff}
.bumper{fill:#1c2352;stroke:var(--gold);stroke-width:4}.cap{fill:var(--gold);opacity:.55}
.drop{fill:var(--gold)}.hole{fill:#000;stroke:var(--gold);stroke-width:4}
.disc circle{fill:#1a1446;stroke:var(--violet);stroke-width:2}.disc path{fill:none;stroke:var(--violet);stroke-width:3;opacity:.6}
.magnet circle{fill:none;stroke:var(--violet);stroke-width:3;stroke-dasharray:7 5}
.shots path{stroke-width:2;fill:none;opacity:.4}.sG{stroke:var(--cyan)}.sD{stroke:var(--pink)}.sH{stroke:var(--gold)}.shots .bad{stroke:red;stroke-width:5;opacity:1}
.fronde path{stroke:var(--violet);stroke-width:2.5;stroke-dasharray:3 9;fill:none}
.flip path{stroke:#f4f1ff;stroke-width:16;stroke-linecap:round;fill:none}.flip .upper{stroke:var(--gold);stroke-width:13}
.ramps path{fill:none;stroke-linecap:round}.ramps .bed{stroke-width:24;opacity:.2}.ramps .rail{stroke-width:3;opacity:.95}
.orrery>circle:first-child{fill:none;stroke:#6e72b5;stroke-width:1.5;stroke-dasharray:2 7}
.p0{fill:#c9c2b8}.p1{fill:#ffcf7a}.p2{fill:#ff6a4a}.p3{fill:#d9a06b}.p4{fill:#8fb7ff}
.ball{fill:#dfe6f5;stroke:#7b86a8;stroke-width:2}.spinner,.gate,.kick{stroke:var(--cyan);stroke-width:5;fill:none;stroke-linecap:round}
.num circle{fill:var(--gold)}.num text{fill:#140c02;font:700 15px "Segoe UI";text-anchor:middle}
.lab{fill:var(--dim);font:600 11px "Segoe UI";letter-spacing:.14em;text-anchor:middle;paint-order:stroke;stroke:#0b1030;stroke-width:4px}
.lab.gold{fill:var(--gold)}.lab.cyan{fill:var(--cyan)}.lab.pink{fill:var(--pink)}.lab.violet{fill:var(--violet)}
</style></head><body><main>
<div class="board">
 <div class="tools"><label><input type="checkbox" data-g="shots"> Trajectoires des flippers</label><label><input type="checkbox" checked data-g="ramps"> Rampes en hauteur</label>
 <label><input type="checkbox" checked data-g="fronde"> Visées de la fronde</label><label><input type="checkbox" checked data-g="orrery"> Planétaire</label></div>
 __SVG__
</div>
<div>
 <h1>Galaxie — Horizon</h1>
 <p class="dim">Plateau standard 514 × 1067 mm, dessiné à l'échelle. Trois flippers, trois rampes, huit tirs, un trou noir.</p>
 <p class="dim">__CHECK__</p>

 <h2>Ce dont le joueur se souvient</h2>
 <section class="card"><ul style="margin-top:12px">
  <li><b>La Galaxie, pièce maîtresse.</b> Un disque qui tourne au centre du plateau, parfois à contresens, avec un aimant dans son œil.</li>
  <li><b>La fronde gravitationnelle.</b> L'aimant saisit la bille, un curseur lumineux balaie __FRONDE__ des huit tirs, vous appuyez : elle part vers la planète choisie.</li>
  <li><b>Le bouclier et le trou noir.</b> Trois cibles protègent le trou. Abattez-les, plongez : la bille disparaît sous la table et ressort en jet de quasar, droit sur le flipper du haut.</li>
  <li><b>Les boucles Horizon.</b> Un fer à cheval autour du trou noir, jouable dans les deux sens et enchaînable.</li>
  <li><b>La Station.</b> Les billes verrouillées restent visibles, amarrées au-dessus du plateau, avant de retomber en multiball.</li>
  <li><b>Le planétaire.</b> Cinq planètes en orbite autour du trou noir s'allument mission après mission, puis s'alignent au final.</li>
 </ul></section>

 <h2>Les tirs</h2><table>__ROWS__</table>
 <p class="dim" style="margin-top:8px">Le flux en huit : le flipper droit monte la Comète, qui revient à gauche ; le flipper gauche monte la Station, qui revient à droite. On peut alterner sans fin.</p>

 <h2>Le voyage · cinq missions au trou de ver</h2>
 <section class="card"><ul style="margin-top:12px">
  <li><b>Mercure, course au Soleil :</b> alterner les deux rampes, chronomètre serré, valeur croissante.</li>
  <li><b>Vénus, atmosphère :</b> spinner et orbites gonflent un jackpot à encaisser au trou de ver.</li>
  <li><b>Mars, colonie :</b> bâtir aux astéroïdes, puis livrer par la Station.</li>
  <li><b>Jupiter, la grande tache :</b> quatre boucles Horizon depuis le flipper du haut.</li>
  <li><b>Saturne, les anneaux :</b> les huit tirs dans l'ordre, de gauche à droite.</li>
 </ul></section>

 <h2>Multiballs et final</h2>
 <section class="card"><ul style="margin-top:12px">
  <li><b>Amarrage, 3 billes :</b> trois verrouillages en Station. Jackpots aux rampes, super au centre.</li>
  <li><b>Singularité, 3 billes :</b> trois plongées dans le trou noir. L'aimant happe les billes pendant qu'on vise les orbites.</li>
  <li><b>Pluie de météores, 2 billes :</b> gagnée aux astéroïdes.</li>
  <li><b>Big Bang :</b> les cinq missions et les deux grands multiballs ouvrent le mode final, tout allumé.</li>
 </ul></section>

 <h2>Adresse et filets</h2>
 <section class="card"><ul style="margin-top:12px">
  <li><b>Trois skill shots :</b> couloir allumé, déplaçable aux flippers ; porte tenue ouverte pour un tour complet ; lancer dosé vers les astéroïdes.</li>
  <li><b>Sauvegarde de début de bille, rétrofusée à gauche, bille supplémentaire et bonus de fin</b> multiplié par les couloirs orbitaux.</li>
 </ul></section>

 <h2>Ce qui reste à prouver</h2>
 <section class="card"><ul style="margin-top:12px">
  <li>Ce contrôle est géométrique : il ne dit pas si un tir est agréable. Chaque tir devra être joué en simulation.</li>
  <li>L'aimant et le disque superposés, les rampes et multiball à trois billes ne sont pas encore essayés ici, ni en version web.</li>
  <li>La borne n'a que deux boutons de flipper : le flipper du haut suivrait le bouton droit.</li>
 </ul></section>
</div></main>
<script>
for(const box of document.querySelectorAll('[data-g]')){const show=()=>{for(const g of document.querySelectorAll('svg .'+box.dataset.g))g.style.display=box.checked?'':'none'};box.onchange=show;show()}
</script></body></html>"""

# --- fabrication ------------------------------------------------------------------
def normal(a, b):
    L = math.dist(a, b)
    return (b[1] - a[1]) / L, -(b[0] - a[0]) / L

def dedupe(pts):
    out = [pts[0]]
    for p in pts[1:]:
        if math.dist(p, out[-1]) > .5: out.append(p)
    return out

def thicken(pts, r=WALL):
    """Contour fermé d'un mur d'épaisseur 2r, bouts arrondis."""
    pts = dedupe(pts)
    left, right = [], []
    for i, p in enumerate(pts):
        n0 = normal(pts[i - 1], p) if i else None
        n1 = normal(p, pts[i + 1]) if i + 1 < len(pts) else None
        a, b = n0 or n1, n1 or n0
        k = r / max(.35, (1 + a[0] * b[0] + a[1] * b[1]))
        m = ((a[0] + b[0]) * k, (a[1] + b[1]) * k)
        left.append((p[0] + m[0], p[1] + m[1])); right.append((p[0] - m[0], p[1] - m[1]))
    def cap(c, start):
        a0 = math.atan2(start[1] - c[1], start[0] - c[0])
        return [(c[0] + r * math.cos(a0 + math.pi * k / 4), c[1] + r * math.sin(a0 + math.pi * k / 4)) for k in (1, 2, 3)]
    return left + cap(pts[-1], left[-1]) + right[::-1] + cap(pts[0], right[0])

def oriented(poly):
    """VPE attend le sens de son mur par défaut (aire signée négative, y vers le bas)."""
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1]))
    return poly if area < 0 else poly[::-1]

def flat(pts): return [round(v, 2) for p in pts for v in p]

def traps(cell=3):
    """Cases libres d'où la bille, qui ne peut que descendre, n'atteint ni le drain ni un trou."""
    W, H = 512 // cell, 1067 // cell
    segs = [(a, b) for n, pts in WALLS + [("h", UPPER), ("g", [(140, 915), (209, 955)]), ("d", [(330, 915), (261, 955)])] for a, b in segments(pts)]
    segs += [((476, 168), (508, 147)), ((4, 652), (40, 684)), ((72, 545), (126, 545)), ((356, 505), (410, 505))]  # porte du lanceur, pieds de rampe
    R = BALL / 2 + WALL - 1
    free = [[True] * W for _ in range(H)]
    for a, b in segs:
        for j in range(max(0, int((min(a[1], b[1]) - R) / cell)), min(H, int((max(a[1], b[1]) + R) / cell) + 2)):
            for i in range(max(0, int((min(a[0], b[0]) - R) / cell)), min(W, int((max(a[0], b[0]) + R) / cell) + 2)):
                if pt_seg((i * cell, j * cell), a, b) < R: free[j][i] = False
    for c in BUMPERS:
        for j in range(H):
            for i in range(W):
                if free[j][i] and math.dist((i * cell, j * cell), c) < BUMPER_R + BALL / 2: free[j][i] = False
    good = [[False] * W for _ in range(H)]
    for j in range(H - 1, -1, -1):
        row = [False] * W
        for i in range(W):
            if not free[j][i]: continue
            if j * cell > 1035 or math.dist((i * cell, j * cell), HOLE) < 20 or math.dist((i * cell, j * cell), SCOOP) < 18 or i * cell > 478: row[i] = True
            elif j + 1 < H: row[i] = any(0 <= i + d < W and good[j + 1][i + d] for d in (-1, 0, 1))
        # Glissement presque à plat, environ 9 degrés au moins.
        for _ in range(6):
            row = [free[j][i] and (row[i] or (i > 0 and row[i - 1]) or (i + 1 < W and row[i + 1])) for i in range(W)]
        good[j] = row
    # Seules comptent les cases où la bille peut aller depuis le milieu de table.
    seen, todo = {(235 // cell, 600 // cell)}, [(235 // cell, 600 // cell)]
    while todo:
        i, j = todo.pop()
        for n in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
            if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and free[n[1]][n[0]]:
                seen.add(n); todo.append(n)
    return sorted((j * cell, i * cell) for i, j in seen if not good[j][i])

def layout():
    heights = {"exterieur": 60, "couloir": 45, "poche": 24, "entonnoir": 40}
    walls = [dict(name=f"Mur_{k:02}_{n.replace(' ', '')}", height=heights.get(n, 27), pts=flat(oriented(thicken(pts))))
             for k, (n, pts) in enumerate(WALLS) if not n.startswith("sling")]
    slings = []
    for name, tri in (("Sling_Gauche", SLING[:3]), ("Sling_Droit", mirror(SLING)[:3])):
        poly = oriented(tri)
        top, low = tri[0], tri[2]
        k = next(i for i in range(3) if {poly[i], poly[(i + 1) % 3]} == {top, low})
        slings.append(dict(name=name, height=27, pts=flat(poly), face=k))
    ramps = [dict(name="Rampe_" + n.replace("è", "e"), w0=w0, w1=w1, pts=flat(p)) for _, n, w0, w1, p in RAMPS]
    return dict(width=514, height=1067, walls=walls, slings=slings, ramps=ramps, bumpers=flat(BUMPERS), bumperRadius=BUMPER_R,
                hole=HOLE, scoop=SCOOP, magnet=MAGNET, discRadius=60, drops=flat([(250, 400), (272, 400), (294, 400)]),
                fronde=[dict(shot=k, angle=round(math.degrees(math.atan2(t[0] - MAGNET[0], MAGNET[1] - t[1])), 1))
                        for k, (n, t, _) in enumerate(SHOTS) if n in FRONDE],
                shots=[dict(name=n, x=t[0], y=t[1]) for n, t, _ in SHOTS])

if __name__ == "__main__":
    import sys
    sys.stdout.reconfigure(encoding="utf-8")
    (ROOT / "Docs" / "Galaxie" / "plan.html").write_text(page(), encoding="utf-8")
    data = ROOT / "Assets" / "Data" / "HorizonLayout.json"
    data.parent.mkdir(exist_ok=True)
    data.write_text(json.dumps(layout(), ensure_ascii=False, indent=1), encoding="utf-8")
    for r in SHOT_ROWS:
        print(f"{'ok ' if r[2] else 'BLOQUE'} {r[0]:16} {r[1]} angle={r[5]:5.0f} marge={r[6] - BALL/2:5.1f}")
    print("pinces:", {k: round(v, 1) for k, v in pinches().items()})
    print("fronde:", len(FRONDE), "/ 8")
    bad = traps()
    print("pièges (y, x):", len(bad), bad[::max(1, len(bad) // 14)])
