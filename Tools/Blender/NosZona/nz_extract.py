"""NOS Zona (NZS) — extrai da planta DXF a zona escolhida e prepara o layout do mapa (metros, origem no centro).

Uso: python nz_extract.py PLANTA.dxf saida_dir
Gera: nz_layout.pkl (geometria para o nz_build.py), nz_layout.png (verificação vista de cima).
"""
import sys, os, math, pickle, random, collections
import ezdxf
from ezdxf import path as ezpath
from shapely.geometry import Polygon, MultiPolygon, LineString, Point, box
from shapely.ops import unary_union, polygonize
from shapely.validation import make_valid
from shapely import affinity
import shapely

# ---------------------------------------------------------------- zona (coordenadas da planta, metros)
CX, CY = 220121.0, 38070.0          # centro → origem do mapa (em cima da avenida diagonal)
HALF_X, HALF_Y = 180.0, 200.0       # 360 × 400 m
RECT = box(CX - HALF_X, CY - HALF_Y, CX + HALF_X, CY + HALF_Y)

# tipo de lote (layer do hatch) → (pisos, grupo de cor)
TYPES = {
    "22_URB_ HATCH HAB MULTI": (4, "multi"), "23_URB_HATCH EQUIPA": (2, "equip"),
    "20_URB_HATCH HABITAT UNI": (2, "casa"), "21_URB_ HATCH HAB MISTA": (3, "multi"),
    "BLOCOS APART T1": (3, "multi"), "DUPLEX 15x20": (2, "casa"), "DUPLEX 20x25": (2, "casa"),
    "Duplex J1": (2, "casa"), "Duplex J2": (2, "casa"), "Duplex J3": (2, "casa"),
    "R.CHAO 20x25": (1, "casa"), "R.CHAO 15x20": (1, "casa"), "R.CHAO 15x25": (1, "casa"), "R.CHAO 8X15": (1, "casa"),
    "Moradia T1": (1, "casa"), "ZONA COMERCIAL": (2, "comercio"), "URB 6 PISOS": (6, "multi"),
    "Escritórios": (4, "equip"), "Smart Scoll": (2, "equip"), "DORMITÓRIO_ERVIÇOS": (3, "equip"),
    "Hotel": (5, "comercio"), "Condominio Privado": (2, "casa"), "CAMPISMO_DESPORTO": (0, "desporto"),
}
FLOOR_H = 3.2


def polys(g):
    if g is None or g.is_empty: return []
    if g.geom_type == "Polygon": return [g]
    if hasattr(g, "geoms"): return [p for s in g.geoms for p in polys(s)]
    return []


def clean(g, min_area=1.0):
    g = make_valid(g) if not g.is_valid else g
    ps = [p for p in polys(g) if p.area >= min_area]
    return unary_union(ps) if ps else Polygon()


def hatch_geom(e):
    """Contornos do hatch combinados par-ímpar (buracos ficam buracos)."""
    parts = []
    for p in ezpath.from_hatch(e):
        pts = [(v.x, v.y) for v in p.flattening(0.15)]
        if len(pts) > 2:
            g = make_valid(Polygon(pts))
            if not g.is_empty: parts.append(g)
    parts.sort(key=lambda g: -g.area)
    out = Polygon()
    for g in parts:
        out = out.symmetric_difference(g)
    return out


def main(dxf, out):
    doc = ezdxf.readfile(dxf)
    msp = doc.modelspace()
    hat = collections.defaultdict(list)
    closed = collections.defaultdict(list)
    lines = collections.defaultdict(list)
    trees = []
    for e in msp:
        L, t = e.dxf.layer, e.dxftype()
        try:
            if t == "HATCH":
                g = hatch_geom(e)
                if g.intersects(RECT): hat[L].append(g)
            elif t in ("LWPOLYLINE", "LINE", "ARC", "POLYLINE", "CIRCLE"):
                pts = [(v.x, v.y) for v in ezpath.make_path(e).flattening(0.15)]
                if len(pts) < 2: continue
                ls = LineString(pts)
                if not ls.intersects(RECT): continue
                lines[L].append(ls)
                if t == "LWPOLYLINE" and e.closed and len(pts) > 3:
                    closed[L].append(make_valid(Polygon(pts)))
            elif t == "INSERT" and L == "50_URB_ ARVORES 2":
                p = Point(e.dxf.insert.x, e.dxf.insert.y)
                if RECT.contains(p):
                    trees.append((p.x, p.y, 2.0 * abs(e.dxf.xscale)))
        except Exception:
            pass

    U = lambda layer: clean(unary_union(hat.get(layer, [])).intersection(RECT))

    # ---------------- lotes: células mais finas do desenho LOTES + QUARTEIRAO
    lot_lines = lines["LOTES"] + lines["QUARTEIRAO"]
    cells = list(polygonize(unary_union(lot_lines)))
    type_union = clean(unary_union([g for L in TYPES for g in hat.get(L, [])]))
    lot_closed = clean(unary_union(closed["LOTES"] + closed["QUARTEIRAO"]))
    lot_area = unary_union([lot_closed, type_union])
    lots = [c for c in cells if 60 < c.area < 30000 and lot_area.contains(c.representative_point())]
    covered = unary_union(lots) if lots else Polygon()
    for p in polys(type_union.difference(covered.buffer(0.5))):     # tipos sem lote desenhado
        if p.area > 150: lots.append(p)
    lots = [clean(l.intersection(RECT)) for l in lots]
    lots = [p for l in lots for p in polys(l) if p.area > 60]

    def lot_type(l):
        best, ba = None, 0.0
        for L in TYPES:
            for g in hat.get(L, []):
                a = g.intersection(l).area
                if a > ba: best, ba = L, a
        return best if ba > 0.3 * l.area else None

    # ---------------- superfícies
    green = clean(unary_union([U("VERDE URBANO"), U("19-JARDINERIA"), U("30_URB_HATCH V URB"),
                               clean(unary_union(closed["Ilha"] + closed["VERDE URBANO"]).intersection(RECT))]))
    sidewalk = U(".Hatch passeio")
    cycle = U(".Hatch Ciclovia")
    plaza = U("SUB_ZONA 03")
    pedonal = U("URB_VIA PEDONAL")            # rua pedonal → "Pedonal ODS"
    lots_u = unary_union(lots)
    green = clean(green.difference(lots_u))
    sidewalk = clean(sidewalk.difference(unary_union([lots_u, green])))
    cycle = clean(cycle.difference(unary_union([lots_u, green, sidewalk])), 4.0)
    pedonal = clean(pedonal.difference(unary_union([lots_u, green])), 4.0)
    sidewalk = clean(sidewalk.difference(pedonal))
    cycle = clean(cycle.difference(pedonal), 4.0)
    plaza = clean(plaza.difference(unary_union([lots_u, green, sidewalk, cycle, pedonal])), 4.0)
    urban = unary_union([lots_u, green, sidewalk, cycle, plaza, pedonal])
    asphalt = clean(urban.buffer(16, join_style=2).buffer(-16, join_style=2).intersection(RECT))
    road = clean(asphalt.difference(urban.buffer(-0.01)))

    # ---------------- edifícios
    rnd = random.Random(2026)
    buildings, lot_ground, sport = [], [], []
    for l in lots:
        ty = lot_type(l)
        floors, group = TYPES.get(ty, (2, "casa"))
        if group == "desporto":
            sport.append(l); continue
        inset = 2.0 if l.area < 500 else (3.0 if l.area < 2500 else 5.0)
        fp = l.buffer(-inset, join_style=2)
        if l.area >= 1800:                                     # lote grande: edifício em anel com pátio e 2 passagens
            inner = fp.buffer(-11, join_style=2)
            if inner.area > 200:
                ring = fp.difference(inner)
                mrr = fp.minimum_rotated_rectangle
                xs, ys = mrr.exterior.coords.xy
                e0 = math.hypot(xs[1] - xs[0], ys[1] - ys[0]); e1 = math.hypot(xs[2] - xs[1], ys[2] - ys[1])
                ang = math.degrees(math.atan2(ys[1] - ys[0], xs[1] - xs[0])) + (0 if e0 >= e1 else 90)
                c = inner.centroid
                strip = affinity.rotate(box(c.x - 400, c.y - 3.5, c.x + 400, c.y + 3.5), ang, origin=(c.x, c.y))
                fp = ring.difference(strip)
        for p in polys(fp):
            p = p.simplify(0.25)
            if p.area < 25 or not p.is_valid: continue
            h = floors * FLOOR_H + 0.6
            buildings.append(dict(poly=p, floors=floors, h=h, group=group, tint=rnd.randrange(4), type=ty))
        lot_ground.append(l)
    bu = unary_union([b["poly"] for b in buildings])
    lot_ground_u = clean(unary_union(lot_ground).difference(bu.buffer(-0.05)))
    sport_u = clean(unary_union(sport)) if sport else Polygon()

    # ---------------- Pedonal ODS: 17 placas, flamboyants, bancos e portais ao longo da rua pedonal
    ods = dict(signs=[], trees=[], benches=[], portals=[], axis=None)
    ped_axis = None
    if not pedonal.is_empty:
        main = max(polys(pedonal), key=lambda p: p.area)
        cs = list(main.minimum_rotated_rectangle.exterior.coords)[:4]
        e = [(cs[i], cs[(i + 1) % 4]) for i in range(4)]
        e.sort(key=lambda ab: math.hypot(ab[1][0] - ab[0][0], ab[1][1] - ab[0][1]))
        mid = lambda ab: ((ab[0][0] + ab[1][0]) / 2, (ab[0][1] + ab[1][1]) / 2)
        A, B = mid(e[0]), mid(e[1])
        if A[1] < B[1]: A, B = B, A                               # A = extremo norte (rotunda)
        half = math.hypot(e[0][1][0] - e[0][0][0], e[0][1][1] - e[0][0][1]) / 2
        Lp = math.hypot(B[0] - A[0], B[1] - A[1])
        ux, uy = (B[0] - A[0]) / Lp, (B[1] - A[1]) / Lp
        P = lambda t, off, s=1: Point(A[0] + ux * t + s * -uy * off, A[1] + uy * t + s * ux * off)
        # lado das placas: o do passeio, o mais longe possível da ciclovia
        side = max((1, -1), key=lambda sg: sum(cycle.distance(P(t, half + 0.8, sg)) for t in range(10, int(Lp) - 10, 10)))
        nx, ny = side * -uy, side * ux
        ped_axis = (A[0], A[1], ux, uy, nx, ny, half, Lp)
        line_off = half + 0.8                                       # eixo das placas, já em cima do passeio
        walk = unary_union([sidewalk, pedonal]).buffer(0.25)
        def ok_sign(t):
            p = P(t, line_off, side)
            return (walk.contains(p) and cycle.distance(p) >= 2.0 and road.distance(p) >= 2.0 and bu.distance(p) >= 1.5
                    and walk.contains(P(t, line_off + 0.6, side)))
        V = [t for t in range(4, int(Lp) - 3) if ok_sign(t)]
        if len(V) >= 40:
            ods["portals"] = [(P(V[2], line_off, side).x, P(V[2], line_off, side).y), (P(V[-3], line_off, side).x, P(V[-3], line_off, side).y)]
            body = V[9:-9]
            idx = [round(k * (len(body) - 1) / 16) for k in range(17)]
            ts = [body[i] for i in idx]
            ods["signs"] = [(k + 1, P(t, line_off, side).x, P(t, line_off, side).y) for k, t in enumerate(ts)]
            mids = [(a + b) / 2 for a, b in zip(ts[:-1], ts[1:]) if b - a < 25]
            for k, t in enumerate(mids):
                if ok_sign(int(t)) or ok_sign(int(t) + 1):
                    p = P(t, line_off + 0.15, side)
                    ods["trees"].append((p.x, p.y))
            # bancos: entre a placa e a árvore, virados para a rua
            for k, (a, b) in enumerate(zip(ts[:-1], ts[1:])):
                t = a + (b - a) * 0.25
                if k % 2 == 0 and b - a < 25 and ok_sign(int(t)):
                    p = P(t, line_off + 0.25, side)
                    ods["benches"].append((p.x, p.y))
            # lado da ciclovia: só árvores, no passeio para lá dela
            for t in ts:
                for off in (3.0, 3.5, 4.0, 4.5, 5.0, 5.5, 6.0, 6.5, 7.0, 7.5, 8.0):
                    p = P(t, half + off, -side)
                    if sidewalk.contains(p) and cycle.distance(p) >= 1.2 and road.distance(p) >= 1.2 and bu.distance(p) >= 2.0:
                        ods["trees"].append((p.x, p.y)); break
        print(f"pedonal: comprimento={Lp:.0f} m largura={2*half:.1f} m lado_placas={'este' if nx > 0 else 'oeste'} validos={len(V)} "
              f"placas={len(ods['signs'])} flamboyants={len(ods['trees'])} bancos={len(ods['benches'])} portais={len(ods['portals'])}")
        if ods["signs"]:
            dmin = min(cycle.distance(Point(x, y)) for _, x, y in ods["signs"])
            inside = sum(sidewalk.buffer(0.3).contains(Point(x, y)) for _, x, y in ods["signs"])
            print(f"pedonal: distancia minima placa-ciclovia={dmin:.1f} m; placas em cima do passeio={inside}/17")

    # ---------------- árvores (fora dos edifícios)
    blocked = bu.buffer(0.6)
    trees = [t for t in trees if not blocked.contains(Point(t[0], t[1]))]
    if ped_axis:                                                  # a pedonal fica só com os flamboyants
        axis_line = LineString([(ped_axis[0], ped_axis[1]), (ped_axis[0] + ped_axis[2] * ped_axis[7], ped_axis[1] + ped_axis[3] * ped_axis[7])])
        trees = [t for t in trees if axis_line.distance(Point(t[0], t[1])) > ped_axis[6] + 9.0]
    tree_pts = unary_union([Point(x, y).buffer(0.45) for x, y, _ in trees]) if trees else Polygon()

    # ---------------- marcações (linhas finas)
    def clip_lines(layer, min_len=0.4):
        out = []
        for ls in lines.get(layer, []):
            g = ls.intersection(asphalt)
            for s in (g.geoms if hasattr(g, "geoms") else [g]):
                if s.geom_type == "LineString" and s.length >= min_len: out.append(s)
        return out
    parking = clip_lines("ESTACIONAMENTO")
    centerlines = clip_lines("01.01-Centreline")
    marks = parking + centerlines

    # ---------------- marcadores de jogo
    furniture = [Point(x, y).buffer(1.6) for _, x, y in ods["signs"]] + [Point(x, y).buffer(1.3) for x, y in ods["trees"] + ods["benches"]] + \
                [Point(x, y).buffer(2.2) for x, y in ods["portals"]]
    solid = unary_union([bu.buffer(1.4), tree_pts.buffer(0.8)] + furniture)
    free = clean(RECT.buffer(-6).difference(solid))
    walk_open = clean(unary_union([road, sidewalk, cycle, plaza, pedonal]).intersection(free))
    hide_zone = clean(unary_union([lot_ground_u, green, sport_u]).intersection(free))

    def sample(area, n, seed, min_d, avoid=(), avoid_d=0.0, grid=4.0):
        r = random.Random(seed)
        minx, miny, maxx, maxy = area.bounds
        cand = []
        y = miny
        while y < maxy:
            x = minx
            while x < maxx:
                p = Point(x + r.uniform(-1, 1), y + r.uniform(-1, 1))
                if area.contains(p): cand.append(p)
                x += grid
            y += grid
        chosen = []
        pool = [p for p in cand if all(p.distance(a) >= avoid_d for a in avoid)]
        if not pool: return chosen
        chosen.append(max(pool, key=lambda p: p.distance(Point(CX, CY))))
        while len(chosen) < n:
            best = max(pool, key=lambda p: min(p.distance(c) for c in chosen))
            if min(best.distance(c) for c in chosen) < min_d: break
            chosen.append(best)
        return chosen

    o = Point(CX, CY)
    # spawns: todos perto do centro, em rua/passeio livre; azul de um lado, vermelho do outro
    near = clean(walk_open.buffer(-1.5).intersection(o.buffer(30)))
    pts = sample(near, 10, 3, 3.0, grid=2.0)
    pts.sort(key=lambda p: (p.x - CX) + (p.y - CY))
    spawns = [(f"SPAWN_{'Blue' if i < len(pts) // 2 else 'Red'}_{i % max(1, len(pts) // 2):02d}", p.x, p.y) for i, p in enumerate(pts)]
    hides = sample(hide_zone.buffer(-0.8), 14, 7, 35.0, avoid=[o], avoid_d=45.0, grid=3.0)
    wps = sample(walk_open.buffer(-1.5), 48, 11, 22.0, grid=5.0)

    loc = lambda g: affinity.translate(g, -CX, -CY)
    data = dict(
        half=(HALF_X, HALF_Y), center=(CX, CY),
        road=loc(road), asphalt=loc(asphalt), sidewalk=loc(sidewalk), cycle=loc(cycle), plaza=loc(plaza), green=loc(green),
        lot_ground=loc(lot_ground_u), sport=loc(sport_u), pedonal=loc(pedonal),
        ods=dict(signs=[(i, x - CX, y - CY) for i, x, y in ods["signs"]], trees=[(x - CX, y - CY) for x, y in ods["trees"]],
                 benches=[(x - CX, y - CY) for x, y in ods["benches"]], portals=[(x - CX, y - CY) for x, y in ods["portals"]],
                 axis=(ped_axis[2:8] if ped_axis else None), origin=((ped_axis[0] - CX, ped_axis[1] - CY) if ped_axis else None)),
        buildings=[dict(b, poly=loc(b["poly"])) for b in buildings],
        trees=[(x - CX, y - CY, r) for x, y, r in trees],
        marks=[loc(m) for m in marks],
        parking=[loc(m) for m in parking], centerlines=[loc(m) for m in centerlines], buildings_u=loc(bu),
        spawns=[(n, x - CX, y - CY) for n, x, y in spawns],
        hides=[(p.x - CX, p.y - CY) for p in hides],
        wps=[(p.x - CX, p.y - CY) for p in wps],
    )
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "nz_layout.pkl"), "wb") as f:
        pickle.dump(data, f)

    # ---------------- verificação
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, ax = plt.subplots(figsize=(15, 16.5))
    def fill(g, c, z, **k):
        for p in polys(g):
            ax.add_patch(matplotlib.patches.PathPatch(matplotlib.path.Path.make_compound_path(
                matplotlib.path.Path(list(p.exterior.coords)), *[matplotlib.path.Path(list(i.coords)) for i in p.interiors]),
                fc=c, ec="none", zorder=z, **k))
    ax.set_facecolor("#c9b28f")
    fill(data["asphalt"], "#5b5f66", 1); fill(data["sidewalk"], "#d9d4c8", 2); fill(data["cycle"], "#c9624a", 2)
    fill(data["pedonal"], "#f2b6a0", 4); fill(data["plaza"], "#e6d8b8", 2); fill(data["green"], "#7fbf6a", 3); fill(data["lot_ground"], "#e9dfc6", 3)
    fill(data["sport"], "#4fa56b", 3)
    gc = dict(casa="#f2c14e", multi="#5aa9e6", equip="#f4f1ea", comercio="#ef8354")
    for b in data["buildings"]:
        fill(b["poly"], gc[b["group"]], 5, lw=0)
        c = b["poly"].representative_point(); ax.text(c.x, c.y, str(b["floors"]), fontsize=6, ha="center", va="center", zorder=9)
    for m in data["marks"]: ax.plot(*m.xy, color="white", lw=0.4, zorder=4)
    ax.scatter([t[0] for t in data["trees"]], [t[1] for t in data["trees"]], s=[8 * t[2] ** 2 for t in data["trees"]], c="#2e7d32", zorder=6)
    ax.scatter([p[1] for p in data["ods"]["signs"]], [p[2] for p in data["ods"]["signs"]], s=30, c="#111", marker="s", zorder=11, label="placas ODS")
    ax.scatter([p[0] for p in data["ods"]["trees"]], [p[1] for p in data["ods"]["trees"]], s=110, c="#e53935", zorder=7, label="flamboyants")
    ax.scatter([h[0] for h in data["hides"]], [h[1] for h in data["hides"]], s=160, c="#b14cff", marker="D", ec="k", zorder=10, label="esconderijos da gema")
    ax.scatter([w[0] for w in data["wps"]], [w[1] for w in data["wps"]], s=14, c="cyan", ec="k", lw=0.3, zorder=8, label="waypoints (bots)")
    for n, x, y in data["spawns"]:
        ax.scatter([x], [y], s=60, c="#2f6fed" if "Blue" in n else "#e53935", ec="k", zorder=10)
    ax.set_xlim(-HALF_X, HALF_X); ax.set_ylim(-HALF_Y, HALF_Y); ax.set_aspect("equal"); ax.grid(True, lw=0.2); ax.legend(loc="upper right")
    plt.tight_layout(); plt.savefig(os.path.join(out, "nz_layout.png"), dpi=80)

    fl = collections.Counter(b["floors"] for b in buildings)
    print(f"lotes={len(lots)} edificios={len(buildings)} pisos={dict(fl)} arvores={len(trees)} marcacoes={len(marks)} "
          f"spawns={len(spawns)} esconderijos={len(hides)} waypoints={len(wps)}")
    print("tipos:", collections.Counter(b["type"] for b in buildings))
    print(f"areas: estrada={road.area:.0f} passeio={sidewalk.area:.0f} ciclovia={cycle.area:.0f} verde={green.area:.0f} "
          f"lotes={lot_ground_u.area:.0f} praca={plaza.area:.0f} desporto={sport_u.area:.0f} origem_livre={free.contains(o)}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
