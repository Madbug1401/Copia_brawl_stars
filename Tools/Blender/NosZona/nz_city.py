"""NOS Zona — detalhe da cidade: edifícios, árvores e mobiliário urbano "smart city" (tudo procedural).

Importado pelo nz_build.py. Cada função recebe o acumulador de malha MB (faces soltas, sombreado plano) e escreve
geometria em coordenadas do mapa (Blender: X/Y no chão, Z para cima, metros).

Materiais: MATS é a fonte única. O nz_build cria-os no Blender e gera o NosZonaMaterials.g.cs para o Unity.
"""
import math, random
import shapely
from shapely.geometry import Polygon, Point, LineString, box as sbox
from shapely.geometry.polygon import orient
from shapely.ops import unary_union
from shapely import affinity

FLOOR_H = 3.2

# nome → (cor RGB, textura ou None, contorno, emissão RGB ou None, topo mais claro)
MATS = {
    # chão
    "MAT_Terreno": ((0.82, 0.80, 0.78), "T_NZ_Terra", False, None, 0.0),
    "MAT_Asfalto": ((0.58, 0.59, 0.62), "T_NZ_Asfalto", False, None, 0.0),
    "MAT_Marcacao": ((0.95, 0.95, 0.92), None, False, None, 0.0),
    "MAT_Ciclovia": ((0.80, 0.74, 0.72), "T_NZ_Ciclovia", False, None, 0.0),
    "MAT_Passeio": ((0.60, 0.59, 0.58), "T_NZ_Passeio", False, None, 0.0),
    "MAT_Lancil": ((0.62, 0.62, 0.62), None, False, None, 0.0),
    "MAT_Praca": ((0.60, 0.58, 0.54), "T_NZ_Lote", False, None, 0.0),
    "MAT_Lote": ((0.62, 0.60, 0.56), "T_NZ_Lote", False, None, 0.0),
    "MAT_Relva": ((0.80, 0.86, 0.78), "T_NZ_Relva", False, None, 0.0),
    "MAT_Relva_Escura": ((0.66, 0.78, 0.70), "T_NZ_Relva", False, None, 0.0),
    "MAT_Pedonal": ((0.64, 0.62, 0.58), "T_NZ_Calcada", False, None, 0.0),
    "MAT_Pedonal_Linha": ((0.96, 0.74, 0.28), None, False, None, 0.0),
    # fachadas (textura de reboco quase branca, tingida pela cor)
    "MAT_Parede_Amarela": ((0.98, 0.82, 0.42), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Rosa": ((0.95, 0.62, 0.58), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Azul": ((0.52, 0.74, 0.92), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Branca": ((0.97, 0.96, 0.93), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Verde": ((0.58, 0.83, 0.70), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Laranja": ((0.97, 0.62, 0.36), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Lilas": ((0.76, 0.68, 0.90), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Parede_Terracota": ((0.84, 0.48, 0.36), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Embasamento": ((0.62, 0.60, 0.58), "T_NZ_Reboco", True, None, 0.0),
    "MAT_Friso": ((0.99, 0.98, 0.96), None, True, None, 0.2),
    "MAT_Laje": ((0.58, 0.57, 0.56), "T_NZ_Laje", False, None, 0.0),
    "MAT_Vidro": ((1.0, 1.0, 1.0), "T_NZ_Vidro", False, (0.03, 0.05, 0.08), 0.0),
    "MAT_Vidro_Montra": ((0.85, 0.95, 1.0), "T_NZ_Vidro", False, (0.10, 0.09, 0.06), 0.0),
    "MAT_Caixilho": ((0.22, 0.24, 0.28), None, False, None, 0.0),
    "MAT_Porta": ((0.40, 0.25, 0.16), None, True, None, 0.0),
    "MAT_Portada_Verde": ((0.20, 0.55, 0.42), None, False, None, 0.0),
    "MAT_Portada_Azul": ((0.18, 0.42, 0.70), None, False, None, 0.0),
    "MAT_Portada_Vermelha": ((0.72, 0.22, 0.20), None, False, None, 0.0),
    "MAT_Toldo_Teal": ((0.10, 0.62, 0.66), "T_NZ_Toldo", True, None, 0.0),
    "MAT_Toldo_Coral": ((0.95, 0.42, 0.36), "T_NZ_Toldo", True, None, 0.0),
    "MAT_Toldo_Amarelo": ((0.98, 0.76, 0.18), "T_NZ_Toldo", True, None, 0.0),
    "MAT_Lamina": ((0.88, 0.89, 0.90), None, True, None, 0.2),
    "MAT_Solar": ((1.0, 1.0, 1.0), "T_NZ_Solar", False, (0.02, 0.03, 0.06), 0.0),
    "MAT_Metal": ((0.42, 0.45, 0.50), None, False, None, 0.15),
    "MAT_Metal_Claro": ((0.80, 0.82, 0.85), None, False, None, 0.2),
    "MAT_Deposito": ((0.16, 0.18, 0.20), None, True, None, 0.0),
    "MAT_Telhado_Verde": ((0.78, 0.86, 0.76), "T_NZ_Relva", False, None, 0.0),
    # árvores
    "MAT_Tronco": ((0.45, 0.32, 0.22), None, True, None, 0.0),
    "MAT_Tronco_Palmeira": ((0.62, 0.50, 0.36), None, True, None, 0.0),
    "MAT_Copa": ((0.24, 0.52, 0.24), None, False, None, 0.3),
    "MAT_Copa_Clara": ((0.40, 0.66, 0.26), None, False, None, 0.3),
    "MAT_Copa_Acacia": ((0.44, 0.58, 0.24), None, False, None, 0.3),
    "MAT_Palma": ((0.30, 0.62, 0.22), None, False, None, 0.25),
    "MAT_Coco": ((0.50, 0.38, 0.18), None, False, None, 0.0),
    "MAT_Flamboyant": ((0.90, 0.16, 0.10), None, False, None, 0.3),
    "MAT_Flamboyant_Claro": ((0.98, 0.42, 0.14), None, False, None, 0.3),
    # mobiliário smart
    "MAT_LED": ((0.85, 0.97, 1.0), None, False, (0.75, 0.90, 1.00), 0.0),
    "MAT_LED_Ciano": ((0.30, 0.90, 1.0), None, False, (0.20, 0.75, 0.95), 0.0),
    "MAT_LED_Verde": ((0.35, 1.0, 0.65), None, False, (0.20, 0.85, 0.45), 0.0),
    "MAT_Ecra_Paragem": ((1.0, 1.0, 1.0), "T_NZ_Ecra_Paragem", False, (0.10, 0.10, 0.10), 0.0),
    "MAT_Ecra_Totem": ((1.0, 1.0, 1.0), "T_NZ_Totem", False, (0.10, 0.10, 0.10), 0.0),
    "MAT_Ecra_EV": ((1.0, 1.0, 1.0), "T_NZ_Ecra_EV", False, (0.08, 0.08, 0.08), 0.0),
    "MAT_Faixa": ((1.0, 1.0, 1.0), "T_NZ_Faixa", False, (0.12, 0.12, 0.12), 0.0),
    "MAT_Vidro_Paragem": ((0.36, 0.56, 0.62), None, False, (0.03, 0.06, 0.08), 0.0),
    "MAT_Lixo_Azul": ((0.15, 0.45, 0.85), None, True, None, 0.0),
    "MAT_Lixo_Amarelo": ((0.98, 0.80, 0.15), None, True, None, 0.0),
    "MAT_Lixo_Verde": ((0.20, 0.65, 0.30), None, True, None, 0.0),
    "MAT_Bicicleta": ((0.10, 0.65, 0.72), None, False, None, 0.0),
    "MAT_Pneu": ((0.10, 0.10, 0.11), None, False, None, 0.0),
    "MAT_Agua": ((0.35, 0.80, 0.95), None, False, (0.06, 0.22, 0.30), 0.0),
    "MAT_Pedra": ((0.74, 0.72, 0.68), None, True, None, 0.0),
    # carros
    "MAT_Carro_Branco": ((0.93, 0.93, 0.92), None, True, None, 0.25),
    "MAT_Carro_Prata": ((0.68, 0.70, 0.73), None, True, None, 0.25),
    "MAT_Carro_Azul": ((0.18, 0.38, 0.72), None, True, None, 0.25),
    "MAT_Carro_Vermelho": ((0.80, 0.18, 0.16), None, True, None, 0.25),
    "MAT_Carro_Amarelo": ((0.98, 0.78, 0.15), None, True, None, 0.25),
    "MAT_Carro_Teal": ((0.12, 0.62, 0.62), None, True, None, 0.25),
    "MAT_Carro_Preto": ((0.16, 0.17, 0.19), None, True, None, 0.25),
    "MAT_Farol": ((1.0, 0.97, 0.85), None, False, (0.6, 0.58, 0.5), 0.0),
    "MAT_Farolim": ((0.85, 0.12, 0.10), None, False, (0.4, 0.05, 0.04), 0.0),
}

WALL_PALETTE = {
    "casa": ["MAT_Parede_Amarela", "MAT_Parede_Rosa", "MAT_Parede_Azul", "MAT_Parede_Verde", "MAT_Parede_Lilas",
             "MAT_Parede_Laranja", "MAT_Parede_Branca", "MAT_Parede_Terracota"],
    "multi": ["MAT_Parede_Azul", "MAT_Parede_Branca", "MAT_Parede_Verde", "MAT_Parede_Amarela", "MAT_Parede_Rosa",
              "MAT_Parede_Lilas"],
    "equip": ["MAT_Parede_Branca"],
    "comercio": ["MAT_Parede_Laranja", "MAT_Parede_Branca"],
}
SHUTTERS = ["MAT_Portada_Verde", "MAT_Portada_Azul", "MAT_Portada_Vermelha"]
AWNINGS = ["MAT_Toldo_Teal", "MAT_Toldo_Coral", "MAT_Toldo_Amarelo"]
CAR_PAINTS = ["MAT_Carro_Branco", "MAT_Carro_Branco", "MAT_Carro_Prata", "MAT_Carro_Prata", "MAT_Carro_Preto",
              "MAT_Carro_Azul", "MAT_Carro_Vermelho", "MAT_Carro_Amarelo", "MAT_Carro_Teal"]


# ================================================================== primitivas

class Geo:
    """Primitivas sobre um MB. mat = nome do material (o MB é criado com a lista mats)."""

    def __init__(self, mb):
        self.mb = mb
        self.idx = {m: i for i, m in enumerate(mb.mats)}

    def m(self, name):
        return self.idx[name]

    def quad(self, pts, mat, uv=None, two=False):
        self.mb.face(pts, self.m(mat), uv)
        if two:
            self.mb.face(list(reversed(pts)), self.m(mat), list(reversed(uv)) if uv else None)

    def tri(self, pts, mat, two=False):
        self.mb.face(pts, self.m(mat))
        if two: self.mb.face(list(reversed(pts)), self.m(mat))

    def obox(self, cx, cy, ux, uy, lu, lv, z0, z1, mat, top=True, bottom=False, side_mats=None, top_mat=None, top_uv=None):
        """Caixa orientada: lu ao longo de (ux,uy), lv na perpendicular à esquerda."""
        vx, vy = -uy, ux
        c = [(cx + ux * a * lu / 2 + vx * b * lv / 2, cy + uy * a * lu / 2 + vy * b * lv / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for k in range(4):
            (ax, ay), (bx, by) = c[k], c[(k + 1) % 4]
            sm = side_mats[k] if side_mats else mat
            self.mb.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], self.m(sm))
        if top: self.mb.face([(x, y, z1) for x, y in c], self.m(top_mat or mat), top_uv)
        if bottom: self.mb.face([(x, y, z0) for x, y in reversed(c)], self.m(mat))
        return c

    def cyl(self, x, y, z0, z1, r0, r1, n, mat, top=True, a0=0.0, top_mat=None):
        ring0 = [(x + r0 * math.cos(a0 + k * math.tau / n), y + r0 * math.sin(a0 + k * math.tau / n)) for k in range(n)]
        ring1 = [(x + r1 * math.cos(a0 + k * math.tau / n), y + r1 * math.sin(a0 + k * math.tau / n)) for k in range(n)]
        for k in range(n):
            j = (k + 1) % n
            self.mb.face([(*ring0[k], z0), (*ring0[j], z0), (*ring1[j], z1), (*ring1[k], z1)], self.m(mat))
        if top and r1 > 0.001:
            self.mb.face([(*p, z1) for p in ring1], self.m(top_mat or mat))

    def seg_cyl(self, p0, p1, r0, r1, n, mat):
        """Cilindro entre dois pontos 3D (galhos, troncos inclinados, braços)."""
        dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        L = math.sqrt(dx * dx + dy * dy + dz * dz) or 1e-6
        w = (dx / L, dy / L, dz / L)
        a = (0, 0, 1) if abs(w[2]) < 0.9 else (1, 0, 0)
        u = cross(a, w); u = norm(u); v = cross(w, u)
        r0s = [tuple(p0[i] + r0 * (math.cos(k * math.tau / n) * u[i] + math.sin(k * math.tau / n) * v[i]) for i in range(3)) for k in range(n)]
        r1s = [tuple(p1[i] + r1 * (math.cos(k * math.tau / n) * u[i] + math.sin(k * math.tau / n) * v[i]) for i in range(3)) for k in range(n)]
        for k in range(n):
            j = (k + 1) % n
            self.mb.face([r0s[k], r0s[j], r1s[j], r1s[k]], self.m(mat))
        if r1 > 0.001: self.mb.face(list(r1s), self.m(mat))

    def blob(self, cx, cy, cz, rx, ry, rz, mat, ico, seed, rough=0.14):
        v, f = ico
        rr = random.Random(seed)
        jit = [1.0 + rough * (rr.random() - 0.5) * 2 for _ in v]
        a0 = rr.random() * math.tau
        ca, sa = math.cos(a0), math.sin(a0)
        P = []
        for k, (x, y, z) in enumerate(v):
            s = jit[k]
            P.append((cx + (x * ca - y * sa) * rx * s, cy + (x * sa + y * ca) * ry * s, cz + z * rz * s))
        for fc in f:
            self.mb.face([P[j] for j in fc], self.m(mat))


def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def norm(a):
    L = math.sqrt(sum(x * x for x in a)) or 1e-6
    return tuple(x / L for x in a)


def polys(g):
    if g is None or g.is_empty: return []
    if g.geom_type == "Polygon": return [g]
    if hasattr(g, "geoms"): return [p for s in g.geoms for p in polys(s)]
    return []


def tris(p):
    out = []
    for t in shapely.constrained_delaunay_triangles(p).geoms:
        c = list(t.exterior.coords)[:3]
        a = (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1])
        if abs(a) < 1e-7: continue
        out.append(c if a > 0 else [c[0], c[2], c[1]])
    return out


def rings(p):
    p = orient(p, 1.0)
    return [list(p.exterior.coords)] + [list(i.coords) for i in p.interiors]


def flat(mb, p, z, mat_i, tile=None, rot=None):
    """Superfície horizontal triangulada; UV planar no mundo (tile = metros por repetição)."""
    for t in tris(p):
        uv = None
        if tile:
            uv = [(x / tile, y / tile) for x, y in t]
        mb.face([(x, y, z) for x, y in t], mat_i, uv)


def walls_uv(mb, p, z0, z1, mat_i, tile=None, outward=True):
    for r in rings(p):
        acc = 0.0
        for (ax, ay), (bx, by) in zip(r[:-1], r[1:]):
            L = math.hypot(bx - ax, by - ay)
            if L < 1e-4: continue
            uv = [(acc / tile, z0 / tile), ((acc + L) / tile, z0 / tile), ((acc + L) / tile, z1 / tile), (acc / tile, z1 / tile)] if tile else None
            pts = [(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)]
            if not outward:
                pts = list(reversed(pts)); uv = list(reversed(uv)) if uv else None
            mb.face(pts, mat_i, uv)
            acc += L


def ring_band(mb, p, z0, z1, d, mat_i):
    """Friso horizontal saliente (d metros para fora) à volta do polígono, com tampa por cima e por baixo."""
    outer = p.buffer(d, join_style=2, mitre_limit=3.0)
    band = outer.difference(p.buffer(-0.01, join_style=2))
    for q in polys(outer):
        walls_uv(mb, Polygon(q.exterior), z0, z1, mat_i)
        for hole in q.interiors:                                  # pátios: o friso também corre por dentro
            walls_uv(mb, Polygon(hole), z0, z1, mat_i, outward=False)
    for q in polys(band):
        flat(mb, q, z1, mat_i)
        for t in tris(q):
            mb.face([(x, y, z0) for x, y in reversed(t)], mat_i)


def mrr_dir(p):
    """Direção do lado mais comprido do retângulo mínimo (para alinhar painéis, grelhas, etc.)."""
    cs = list(p.minimum_rotated_rectangle.exterior.coords)
    e = max(((cs[i], cs[i + 1]) for i in range(4)), key=lambda ab: math.hypot(ab[1][0] - ab[0][0], ab[1][1] - ab[0][1]))
    L = math.hypot(e[1][0] - e[0][0], e[1][1] - e[0][1]) or 1.0
    return (e[1][0] - e[0][0]) / L, (e[1][1] - e[0][1]) / L


def grid_in(region, ux, uy, su, sv, margin=0.0):
    """Pontos de uma grelha alinhada com (ux,uy) que cabem na região."""
    if region.is_empty: return []
    c = region.centroid
    vx, vy = -uy, ux
    R = max(region.bounds[2] - region.bounds[0], region.bounds[3] - region.bounds[1])
    out = []
    nu, nv = int(R / su) + 2, int(R / sv) + 2
    for i in range(-nu, nu + 1):
        for j in range(-nv, nv + 1):
            x = c.x + ux * i * su + vx * j * sv
            y = c.y + uy * i * su + vy * j * sv
            if region.contains(Point(x, y).buffer(margin) if margin else Point(x, y)):
                out.append((x, y))
    return out


# ================================================================== edifícios

def building(G, b, i, rnd, smart, extras):
    """Um edifício detalhado. G: Geo do pedaço; smart: lista onde ficam turbinas (objetos animados à parte).
    extras: dict com contadores."""
    p, floors, group = b["poly"], max(1, b["floors"]), b["group"]
    ty = b.get("type") or ""
    modern = group == "equip" or ty in ("Escritórios", "Hotel")
    h = floors * FLOOR_H + 0.4
    para = 0.9
    pal = WALL_PALETTE[group]
    wall = pal[(b["tint"] + i) % len(pal)]
    base = "MAT_Embasamento" if group in ("multi", "comercio") and floors >= 3 else wall
    shops = group == "comercio" or (group == "multi" and floors >= 3 and rnd.random() < 0.55)
    plinth_h = 3.6 if (base != wall or shops) else 0.0

    # paredes (embasamento + corpo) com UV de reboco
    if plinth_h:
        walls_uv(G.mb, p, 0.0, plinth_h, G.m(base), 3.0)
        walls_uv(G.mb, p, plinth_h, h + para, G.m(wall), 3.0)
    else:
        walls_uv(G.mb, p, 0.0, h + para, G.m(wall), 3.0)

    # platibanda: parede interior, capeamento e laje
    inner = p.buffer(-0.25, join_style=2)
    for q in polys(inner):
        walls_uv(G.mb, Polygon(q.exterior), h, h + para, G.m(wall), 3.0, outward=False)
        for hole in q.interiors:
            walls_uv(G.mb, Polygon(hole), h, h + para, G.m(wall), 3.0)
        flat(G.mb, q, h, G.m("MAT_Laje"), 4.0)
    for q in polys(p.difference(inner)):
        flat(G.mb, q, h + para, G.m("MAT_Friso"))

    # frisos entre pisos (linhas horizontais que dão escala)
    if not modern:
        for f in range(1, floors):
            z = f * FLOOR_H + 0.25
            ring_band(G.mb, p, z, z + 0.16, 0.07, G.m("MAT_Friso"))
    ring_band(G.mb, p, h + para, h + para + 0.08, 0.06, G.m("MAT_Friso"))

    # fachadas: janelas, montras, portas, varandas, lâminas
    door_done = False
    shutter = SHUTTERS[i % len(SHUTTERS)]
    awn = AWNINGS[i % len(AWNINGS)]
    for ri, r in enumerate(rings(p)):
        courtyard = ri > 0
        edges = []
        for (ax, ay), (bx, by) in zip(r[:-1], r[1:]):
            L = math.hypot(bx - ax, by - ay)
            if L >= 2.6: edges.append((ax, ay, bx, by, L))
        if not edges: continue
        longest = max(edges, key=lambda e: e[4])
        for (ax, ay, bx, by, L) in edges:
            ux, uy = (bx - ax) / L, (by - ay) / L
            nx, ny = uy, -ux                                     # normal para fora da parede
            bay = 3.4 if modern else (3.0 if group == "casa" else 3.2)
            n = max(1, int((L - 0.6) // bay))
            sp = L / n

            def P(t, out, z):
                return (ax + ux * t + nx * out, ay + uy * t + ny * out, z)

            if modern:
                # fitas de vidro contínuas + lâminas verticais (brise-soleil)
                for f in range(floors):
                    z0, z1 = f * FLOOR_H + 0.9, f * FLOOR_H + 2.85
                    G.quad([P(0.35, 0.03, z0), P(L - 0.35, 0.03, z0), P(L - 0.35, 0.03, z1), P(0.35, 0.03, z1)], "MAT_Vidro",
                           uv=[(0, 0), (L / 3, 0), (L / 3, 1), (0, 1)])
                    G.quad([P(0.2, 0.18, z0 - 0.08), P(L - 0.2, 0.18, z0 - 0.08), P(L - 0.2, 0.0, z0 - 0.08), P(0.2, 0.0, z0 - 0.08)], "MAT_Lamina")
                nf = max(2, int(L / 1.4))
                for k in range(1, nf):
                    t = k * L / nf
                    G.obox(*P(t, 0.25, 0)[:2], nx, ny, 0.5, 0.08, 0.6, h + 0.2, "MAT_Lamina")
                extras["janelas"] += floors
                continue

            for k in range(n):
                c = (k + 0.5) * sp
                for f in range(floors):
                    zf = f * FLOOR_H
                    if f == 0 and shops and not courtyard:
                        # montra no rés-do-chão
                        hw = sp / 2 - 0.25
                        G.quad([P(c - hw, 0.04, 0.15), P(c + hw, 0.04, 0.15), P(c + hw, 0.04, 2.9), P(c - hw, 0.04, 2.9)], "MAT_Caixilho")
                        G.quad([P(c - hw + 0.08, 0.06, 0.25), P(c + hw - 0.08, 0.06, 0.25), P(c + hw - 0.08, 0.06, 2.8), P(c - hw + 0.08, 0.06, 2.8)],
                               "MAT_Vidro_Montra", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
                        # toldo inclinado com sanefa
                        a0, a1 = P(c - hw, 0.05, 3.25), P(c + hw, 0.05, 3.25)
                        b0, b1 = P(c - hw, 1.15, 2.85), P(c + hw, 1.15, 2.85)
                        G.quad([b0, b1, a1, a0], awn, uv=[(0, 0), (hw * 2 / 1.0, 0), (hw * 2 / 1.0, 1), (0, 1)], two=True)
                        G.quad([(b0[0], b0[1], 2.65), (b1[0], b1[1], 2.65), b1, b0], awn, uv=[(0, 0), (hw * 2, 0), (hw * 2, 1), (0, 1)], two=True)
                        extras["montras"] += 1
                        continue
                    is_door = (not door_done and f == 0 and not courtyard and (ax, ay, bx, by, L) == longest and k == n // 2)
                    if is_door:
                        G.quad([P(c - 0.6, 0.04, 0.0), P(c + 0.6, 0.04, 0.0), P(c + 0.6, 0.04, 2.35), P(c - 0.6, 0.04, 2.35)], "MAT_Friso")
                        G.quad([P(c - 0.5, 0.06, 0.0), P(c + 0.5, 0.06, 0.0), P(c + 0.5, 0.06, 2.25), P(c - 0.5, 0.06, 2.25)], "MAT_Porta")
                        G.obox(*P(c, 0.45, 0)[:2], ux, uy, 1.7, 0.9, 2.55, 2.68, "MAT_Friso", bottom=True)   # pala
                        door_done = True
                        continue
                    hw = 0.62 if group == "casa" else 0.72
                    z0, z1 = zf + 1.0, zf + 2.35
                    # aro (claro) + vidro com reflexo + peitoril
                    G.quad([P(c - hw - 0.1, 0.03, z0 - 0.1), P(c + hw + 0.1, 0.03, z0 - 0.1), P(c + hw + 0.1, 0.03, z1 + 0.1), P(c - hw - 0.1, 0.03, z1 + 0.1)], "MAT_Friso")
                    G.quad([P(c - hw, 0.05, z0), P(c + hw, 0.05, z0), P(c + hw, 0.05, z1), P(c - hw, 0.05, z1)], "MAT_Vidro",
                           uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
                    G.obox(*P(c, 0.1, 0)[:2], ux, uy, hw * 2 + 0.3, 0.2, z0 - 0.16, z0 - 0.08, "MAT_Friso")
                    extras["janelas"] += 1
                    if group == "casa" and not courtyard:
                        # portadas coloridas (estilo cabo-verdiano)
                        for s in (-1, 1):
                            x0 = c + s * (hw + 0.12); x1 = c + s * (hw + 0.12 + 0.55)
                            lo, hi = (x0, x1) if s > 0 else (x1, x0)
                            G.quad([P(lo, 0.06, z0 - 0.05), P(hi, 0.06, z0 - 0.05), P(hi, 0.06, z1 + 0.05), P(lo, 0.06, z1 + 0.05)], shutter)
                    elif group in ("multi", "comercio") and f >= 1 and not courtyard and k % 2 == 0 and sp >= 3.0 and L >= 7:
                        # varanda: laje + guarda de vidro
                        bw = min(sp - 0.4, 2.8)
                        G.obox(*P(c, 0.55, 0)[:2], ux, uy, bw, 1.1, zf + 0.85, zf + 1.0, "MAT_Friso", bottom=True)
                        G.quad([P(c - bw / 2, 1.1, zf + 1.0), P(c + bw / 2, 1.1, zf + 1.0), P(c + bw / 2, 1.1, zf + 1.95), P(c - bw / 2, 1.1, zf + 1.95)], "MAT_Vidro_Paragem", two=True)
                        G.obox(*P(c, 1.1, 0)[:2], ux, uy, bw, 0.06, zf + 1.95, zf + 2.0, "MAT_Metal")
                        for s in (-1, 1):
                            G.quad([P(c + s * bw / 2, 0.0, zf + 1.0), P(c + s * bw / 2, 1.1, zf + 1.0), P(c + s * bw / 2, 1.1, zf + 1.95), P(c + s * bw / 2, 0.0, zf + 1.95)][::s], "MAT_Vidro_Paragem", two=True)
                        extras["varandas"] += 1

    # ---------------- cobertura: painéis solares, depósitos, AVAC, telhado verde, turbinas
    roof = p.buffer(-1.3, join_style=2)
    if roof.is_empty or roof.area < 6: return h
    ux, uy = mrr_dir(p)
    used = []
    if group == "equip" or ty == "Smart Scoll":
        for q in polys(roof.buffer(-0.4, join_style=2)):
            flat(G.mb, q, h + 0.14, G.m("MAT_Telhado_Verde"), 3.0)
            walls_uv(G.mb, q, h, h + 0.14, G.m("MAT_Laje"))
        extras["telhados_verdes"] += 1
        sol_region = affinity.scale(roof, 0.5, 0.5) if roof.area > 300 else Polygon()
    else:
        sol_region = roof
    if b.get("turbine"):
        spot = roof.buffer(-1.6, join_style=2)
        if not spot.is_empty:
            q = spot.representative_point()
            G.cyl(q.x, q.y, h, h + 1.3, 0.14, 0.1, 6, "MAT_Metal")
            extras["turbinas"].append((q.x, q.y, h + 1.35))
            used.append(q.buffer(1.6))
    # depósitos de água (casas cabo-verdianas) e máquinas de AVAC
    if group == "casa":
        for k in range(1 + (rnd.random() < 0.4)):
            pts = grid_in(roof.buffer(-0.7), ux, uy, 2.0, 2.0)
            if not pts: break
            x, y = pts[rnd.randrange(len(pts))]
            G.cyl(x, y, h, h + 0.25, 0.55, 0.55, 8, "MAT_Laje")
            G.cyl(x, y, h + 0.25, h + 1.45, 0.62, 0.62, 10, "MAT_Deposito")
            used.append(Point(x, y).buffer(1.1))
    else:
        for k in range(rnd.randint(1, 3)):
            pts = grid_in(roof.buffer(-0.9), ux, uy, 2.4, 2.4)
            if not pts: break
            x, y = pts[rnd.randrange(len(pts))]
            G.obox(x, y, ux, uy, 1.4, 1.0, h, h + 1.0, "MAT_Metal_Claro")
            G.cyl(x, y, h + 1.0, h + 1.05, 0.38, 0.38, 8, "MAT_Metal")
            used.append(Point(x, y).buffer(1.4))
    # painéis solares (inclinados 18°, em filas)
    if group != "casa" or rnd.random() < 0.6:
        free = sol_region.difference(unary_union(used)) if used else sol_region
        free = free.buffer(-0.2)
        tilt = math.radians(18)
        pw, pl = 1.0, 1.7                                        # painel: 1,0 ao longo da fila x 1,7 inclinado
        cnt = 0
        vx, vy = -uy, ux
        for (x, y) in grid_in(free, ux, uy, 1.05, 2.3, margin=0.9):
            if cnt >= 70: break
            dz = math.sin(tilt) * pl
            hd = math.cos(tilt) * pl / 2
            z0 = h + 0.35
            lo = [(x - ux * pw / 2 - vx * hd, y - uy * pw / 2 - vy * hd, z0), (x + ux * pw / 2 - vx * hd, y + uy * pw / 2 - vy * hd, z0)]
            hi = [(x + ux * pw / 2 + vx * hd, y + uy * pw / 2 + vy * hd, z0 + dz), (x - ux * pw / 2 + vx * hd, y - uy * pw / 2 + vy * hd, z0 + dz)]
            G.quad([lo[0], lo[1], hi[0], hi[1]], "MAT_Solar", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
            # costas e suportes
            back = [(hi[0][0], hi[0][1], h), (hi[1][0], hi[1][1], h)]
            G.quad([hi[1], hi[0], back[0], back[1]], "MAT_Metal")
            G.tri([lo[1], back[0], hi[0]], "MAT_Metal", two=True)
            G.tri([lo[0], hi[1], back[1]], "MAT_Metal", two=True)
            G.quad([(lo[0][0], lo[0][1], h), (lo[1][0], lo[1][1], h), lo[1], lo[0]], "MAT_Metal")
            cnt += 1
        extras["paineis"] += cnt
    return h


# ================================================================== árvores

def tree_broadleaf(G, x, y, r, rnd, ico):
    th = 1.8 + 0.45 * r
    lean = (rnd.uniform(-0.25, 0.25), rnd.uniform(-0.25, 0.25))
    top = (x + lean[0], y + lean[1], th)
    G.seg_cyl((x, y, 0.0), top, 0.12 + 0.04 * r, 0.07 + 0.02 * r, 6, "MAT_Tronco")
    for k in range(2):                                            # dois ramos curtos
        a = rnd.uniform(0, math.tau)
        G.seg_cyl(top, (top[0] + math.cos(a) * r * 0.5, top[1] + math.sin(a) * r * 0.5, th + 0.7 * r * 0.5), 0.06, 0.03, 5, "MAT_Tronco")
    n = 3 + (r > 1.6)
    for k in range(n):
        a = k * math.tau / n + rnd.uniform(-0.4, 0.4)
        d = r * 0.42 if k else 0.0
        rr = r * rnd.uniform(0.58, 0.72)
        G.blob(top[0] + math.cos(a) * d, top[1] + math.sin(a) * d, th + r * 0.55 + rnd.uniform(-0.15, 0.25) * r,
               rr, rr, rr * 0.8, "MAT_Copa" if k % 2 == 0 else "MAT_Copa_Clara", ico, rnd.randrange(1 << 30))
    return th


def tree_acacia(G, x, y, r, rnd, ico):
    r *= 1.15
    th = 2.6 + 0.4 * r
    a = rnd.uniform(0, math.tau)
    fork = (x + math.cos(a) * 0.25, y + math.sin(a) * 0.25, th * 0.45)
    G.seg_cyl((x, y, 0.0), fork, 0.14, 0.11, 6, "MAT_Tronco")
    tops = []
    for s in (-1, 1):
        b = a + s * 0.9
        t = (fork[0] + math.cos(b) * r * 0.45, fork[1] + math.sin(b) * r * 0.45, th)
        G.seg_cyl(fork, t, 0.09, 0.05, 5, "MAT_Tronco")
        tops.append(t)
    cx = sum(t[0] for t in tops) / 2; cy = sum(t[1] for t in tops) / 2
    G.blob(cx, cy, th + 0.35, r * 1.05, r * 0.95, r * 0.32, "MAT_Copa_Acacia", ico, rnd.randrange(1 << 30), 0.18)
    for t in tops:
        G.blob(t[0], t[1], th + 0.55, r * 0.6, r * 0.6, r * 0.26, "MAT_Copa_Clara", ico, rnd.randrange(1 << 30), 0.18)
    return th


def tree_palm(G, x, y, r, rnd, ico_small):
    H = rnd.uniform(5.0, 7.5)
    a = rnd.uniform(0, math.tau)
    bend = rnd.uniform(0.6, 1.6)
    pts = []
    N = 7
    for k in range(N + 1):
        t = k / N
        off = bend * t * t
        pts.append((x + math.cos(a) * off, y + math.sin(a) * off, H * t))
    for k in range(N):
        G.seg_cyl(pts[k], pts[k + 1], 0.20 - 0.08 * k / N, 0.20 - 0.08 * (k + 1) / N, 5, "MAT_Tronco_Palmeira")
    tx, ty, tz = pts[-1]
    G.blob(tx, ty, tz + 0.05, 0.35, 0.35, 0.3, "MAT_Palma", ico_small, rnd.randrange(1 << 30), 0.05)
    nf = 9
    for k in range(nf):
        b = k * math.tau / nf + rnd.uniform(-0.15, 0.15)
        L = rnd.uniform(2.3, 3.1)
        droop = rnd.uniform(0.9, 1.5)
        dx, dy = math.cos(b), math.sin(b)
        px, py = -dy, dx
        seg = 5
        prev = None
        for j in range(seg + 1):
            t = j / seg
            cx_ = tx + dx * L * t; cy_ = ty + dy * L * t
            cz_ = tz + 0.35 * t * L * 0.4 - droop * t * t * 1.4
            w = 0.38 * math.sin(math.pi * min(1.0, t * 1.1 + 0.08)) + 0.03
            cur = ((cx_ - px * w, cy_ - py * w, cz_ - 0.05), (cx_ + px * w, cy_ + py * w, cz_ - 0.05), (cx_, cy_, cz_ + 0.06))
            if prev:
                G.quad([prev[0], cur[0], cur[2], prev[2]], "MAT_Palma", two=True)
                G.quad([prev[2], cur[2], cur[1], prev[1]], "MAT_Palma", two=True)
            prev = cur
    for k in range(3):                                            # cocos
        b = rnd.uniform(0, math.tau)
        G.blob(tx + math.cos(b) * 0.28, ty + math.sin(b) * 0.28, tz - 0.25, 0.14, 0.14, 0.14, "MAT_Coco", ico_small, rnd.randrange(1 << 30), 0.0)
    return H


# ================================================================== mobiliário smart

def street_lamp(G, x, y, dx, dy):
    """Candeeiro inteligente: coluna, braço sobre a estrada, LED, sensor ciano e mini painel solar."""
    G.cyl(x, y, 0.0, 0.5, 0.17, 0.14, 8, "MAT_Metal")
    G.cyl(x, y, 0.5, 6.6, 0.09, 0.07, 6, "MAT_Metal_Claro")
    G.cyl(x, y, 3.0, 3.14, 0.12, 0.12, 8, "MAT_LED_Ciano")          # anel de sensor / Wi-Fi
    ex, ey = x + dx * 1.5, y + dy * 1.5
    G.seg_cyl((x, y, 6.45), (ex, ey, 6.75), 0.05, 0.04, 5, "MAT_Metal_Claro")
    G.obox(ex, ey, dx, dy, 0.75, 0.30, 6.62, 6.76, "MAT_Metal_Claro", bottom=False)
    vx, vy = -dy, dx
    c = [(ex + dx * a * 0.34 + vx * b * 0.12, ey + dy * a * 0.34 + vy * b * 0.12) for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
    G.quad([(px, py, 6.61) for px, py in c], "MAT_LED")
    # painel solar no topo
    t = math.radians(25)
    G.quad([(x - dx * 0.3 - vx * 0.25, y - dy * 0.3 - vy * 0.25, 6.7), (x - dx * 0.3 + vx * 0.25, y - dy * 0.3 + vy * 0.25, 6.7),
            (x + dx * 0.3 + vx * 0.25, y + dy * 0.3 + vy * 0.25, 6.7 + 0.6 * math.sin(t)), (x + dx * 0.3 - vx * 0.25, y + dy * 0.3 - vy * 0.25, 6.7 + 0.6 * math.sin(t))],
           "MAT_Solar", uv=[(0, 0), (1, 0), (1, 1), (0, 1)], two=True)


def smart_bins(G, x, y, ux, uy):
    for k, mat in enumerate(("MAT_Lixo_Azul", "MAT_Lixo_Amarelo", "MAT_Lixo_Verde")):
        cx, cy = x + ux * (k - 1) * 0.62, y + uy * (k - 1) * 0.62
        G.obox(cx, cy, ux, uy, 0.55, 0.55, 0.0, 1.05, mat)
        G.obox(cx, cy, ux, uy, 0.58, 0.58, 1.05, 1.12, "MAT_Metal")
        G.obox(cx - uy * 0.29, cy + ux * 0.29, ux, uy, 0.2, 0.02, 0.85, 0.95, "MAT_LED_Verde")


def bus_stop(G, x, y, ux, uy):
    """Paragem: (ux,uy) ao longo do lancil; o lado +v aponta para fora da estrada (costas)."""
    vx, vy = -uy, ux
    L, Dp = 4.2, 1.7
    for s in (-1, 1):                                             # pilares
        for t in (0.75,):
            G.obox(x + ux * s * (L / 2 - 0.1) + vx * Dp * 0.4, y + uy * s * (L / 2 - 0.1) + vy * Dp * 0.4, ux, uy, 0.12, 0.12, 0.0, 2.7, "MAT_Metal")
    # costas de vidro
    bx, by = x + vx * Dp * 0.45, y + vy * Dp * 0.45
    G.quad([(bx - ux * L / 2, by - uy * L / 2, 0.15), (bx + ux * L / 2, by + uy * L / 2, 0.15),
            (bx + ux * L / 2, by + uy * L / 2, 2.4), (bx - ux * L / 2, by - uy * L / 2, 2.4)], "MAT_Vidro_Paragem", two=True)
    # cobertura com painéis solares
    G.obox(x, y, ux, uy, L + 0.3, Dp + 0.5, 2.7, 2.85, "MAT_Metal_Claro", bottom=True)
    c = [(x + ux * a * (L / 2) + vx * b * (Dp / 2 + 0.15), y + uy * a * (L / 2) + vy * b * (Dp / 2 + 0.15)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    G.quad([(px, py, 2.86) for px, py in c], "MAT_Solar", uv=[(0, 0), (3, 0), (3, 1), (0, 1)])
    G.obox(x - vx * (Dp / 2 + 0.25), y - vy * (Dp / 2 + 0.25), ux, uy, L + 0.3, 0.05, 2.62, 2.7, "MAT_LED_Ciano")
    # banco
    G.obox(x + vx * Dp * 0.25, y + vy * Dp * 0.25, ux, uy, L * 0.6, 0.45, 0.42, 0.5, "MAT_Porta")
    for s in (-1, 1):
        G.obox(x + ux * s * L * 0.25 + vx * Dp * 0.25, y + uy * s * L * 0.25 + vy * Dp * 0.25, ux, uy, 0.08, 0.4, 0.0, 0.42, "MAT_Metal")
    # ecrã digital (duas faces) numa das pontas
    ex, ey = x + ux * (L / 2 + 0.1), y + uy * (L / 2 + 0.1)
    G.obox(ex, ey, ux, uy, 0.12, 1.2, 0.2, 2.4, "MAT_Metal")
    for s in (1, -1):
        px, py = ex + ux * s * 0.065, ey + uy * s * 0.065
        q = [(px - vx * 0.55 * s, py - vy * 0.55 * s, 0.6), (px + vx * 0.55 * s, py + vy * 0.55 * s, 0.6),
             (px + vx * 0.55 * s, py + vy * 0.55 * s, 2.25), (px - vx * 0.55 * s, py - vy * 0.55 * s, 2.25)]
        G.quad(q, "MAT_Ecra_Paragem", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])


def info_totem(G, x, y, ux, uy):
    vx, vy = -uy, ux
    G.obox(x, y, ux, uy, 0.95, 0.28, 0.0, 2.3, "MAT_Metal_Claro")
    G.obox(x, y, ux, uy, 0.99, 0.32, 2.3, 2.38, "MAT_LED_Ciano")
    for s in (1, -1):
        px, py = x + vx * s * 0.145, y + vy * s * 0.145
        q = [(px + ux * 0.4 * s, py + uy * 0.4 * s, 0.55), (px - ux * 0.4 * s, py - uy * 0.4 * s, 0.55),
             (px - ux * 0.4 * s, py - uy * 0.4 * s, 2.15), (px + ux * 0.4 * s, py + uy * 0.4 * s, 2.15)]
        G.quad(q, "MAT_Ecra_Totem", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])


def ev_charger(G, x, y, ux, uy):
    """Posto de carregamento; (ux,uy) aponta para o carro."""
    vx, vy = -uy, ux
    G.obox(x, y, ux, uy, 0.28, 0.42, 0.0, 1.55, "MAT_Metal_Claro")
    G.obox(x, y, ux, uy, 0.3, 0.44, 1.55, 1.62, "MAT_LED_Verde")
    px, py = x + ux * 0.145, y + uy * 0.145
    G.quad([(px - vx * 0.17, py - vy * 0.17, 0.95), (px + vx * 0.17, py + vy * 0.17, 0.95),
            (px + vx * 0.17, py + vy * 0.17, 1.4), (px - vx * 0.17, py - vy * 0.17, 1.4)], "MAT_Ecra_EV", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
    G.seg_cyl((px, py, 0.9), (px + ux * 0.25, py + uy * 0.25, 0.5), 0.03, 0.03, 4, "MAT_Pneu")


def car(G, x, y, ux, uy, paint, rnd):
    """Carro estilizado (~170 triângulos). (ux,uy) = frente."""
    vx, vy = -uy, ux
    Lh, Wh = 2.05, 0.88

    def W(a, b, z): return (x + ux * a + vx * b, y + uy * a + vy * b, z)

    # carroçaria inferior (com chanfro em cima)
    lo, mid, top = 0.32, 0.72, 0.88
    ring = [(-Lh, -Wh), (Lh, -Wh), (Lh, Wh), (-Lh, Wh)]
    ring2 = [(-Lh + 0.12, -Wh + 0.06), (Lh - 0.25, -Wh + 0.06), (Lh - 0.25, Wh - 0.06), (-Lh + 0.12, Wh - 0.06)]
    for k in range(4):
        j = (k + 1) % 4
        G.quad([W(*ring[k], lo), W(*ring[j], lo), W(*ring[j], mid), W(*ring[k], mid)], paint)
        G.quad([W(*ring[k], mid), W(*ring[j], mid), W(*ring2[j], top), W(*ring2[k], top)], paint)
    G.quad([W(*q, top) for q in ring2], paint)
    G.quad([W(*q, lo) for q in reversed(ring)], "MAT_Pneu")
    # habitáculo (trapézio): vidros dos lados, frente e trás; tejadilho pintado
    b = [(-1.35, -0.78), (0.75, -0.78), (0.75, 0.78), (-1.35, 0.78)]
    t = [(-1.05, -0.66), (0.15, -0.66), (0.15, 0.66), (-1.05, 0.66)]
    z0, z1 = top - 0.01, 1.42
    for k in range(4):
        j = (k + 1) % 4
        G.quad([W(*b[k], z0), W(*b[j], z0), W(*t[j], z1), W(*t[k], z1)], "MAT_Vidro", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
    G.quad([W(*q, z1) for q in t], paint)
    # pilares (riscas pintadas sobre os vidros laterais)
    for s in (-1, 1):
        for a in (-0.3,):
            G.quad([W(a - 0.06, s * 0.79, z0), W(a + 0.06, s * 0.79, z0), W(a + 0.06, s * 0.67, z1), W(a - 0.06, s * 0.67, z1)], paint, two=True)
    # faróis e farolins
    for s in (-1, 1):
        G.quad([W(Lh + 0.01, s * 0.62 - 0.18, 0.55), W(Lh + 0.01, s * 0.62 + 0.18, 0.55), W(Lh + 0.01, s * 0.62 + 0.18, 0.68), W(Lh + 0.01, s * 0.62 - 0.18, 0.68)], "MAT_Farol", two=True)
        G.quad([W(-Lh - 0.01, s * 0.62 + 0.18, 0.58), W(-Lh - 0.01, s * 0.62 - 0.18, 0.58), W(-Lh - 0.01, s * 0.62 - 0.18, 0.7), W(-Lh - 0.01, s * 0.62 + 0.18, 0.7)], "MAT_Farolim", two=True)
    # rodas
    for a in (-1.3, 1.3):
        for s in (-1, 1):
            cx, cy = x + ux * a + vx * s * (Wh - 0.08), y + uy * a + vy * s * (Wh - 0.08)
            G.seg_cyl((cx - vx * 0.11, cy - vy * 0.11, 0.33), (cx + vx * 0.11, cy + vy * 0.11, 0.33), 0.33, 0.33, 8, "MAT_Pneu")


def bike(G, x, y, ux, uy):
    """Bicicleta partilhada; (ux,uy) = frente. Rodas como anéis planos (duas faces)."""
    vx, vy = -uy, ux

    def wheel(cx, cy):
        n, r0, r1 = 10, 0.33, 0.27
        for k in range(n):
            a, b = k * math.tau / n, (k + 1) * math.tau / n
            p = lambda ang, r: (cx + ux * math.cos(ang) * r, cy + uy * math.cos(ang) * r, 0.34 + math.sin(ang) * r)
            G.quad([p(a, r0), p(b, r0), p(b, r1), p(a, r1)], "MAT_Pneu", two=True)

    wheel(x - ux * 0.52, y - uy * 0.52)
    wheel(x + ux * 0.52, y + uy * 0.52)
    seat = (x - ux * 0.2, y - uy * 0.2, 0.92)
    bar = (x + ux * 0.38, y + uy * 0.38, 1.0)
    bb = (x, y, 0.38)
    G.seg_cyl((x - ux * 0.52, y - uy * 0.52, 0.34), bb, 0.025, 0.025, 4, "MAT_Bicicleta")
    G.seg_cyl(bb, seat, 0.03, 0.03, 4, "MAT_Bicicleta")
    G.seg_cyl(seat, bar, 0.03, 0.03, 4, "MAT_Bicicleta")
    G.seg_cyl(bb, bar, 0.03, 0.03, 4, "MAT_Bicicleta")
    G.seg_cyl(bar, (x + ux * 0.52, y + uy * 0.52, 0.34), 0.025, 0.025, 4, "MAT_Bicicleta")
    G.seg_cyl((bar[0] - vx * 0.28, bar[1] - vy * 0.28, 1.02), (bar[0] + vx * 0.28, bar[1] + vy * 0.28, 1.02), 0.02, 0.02, 4, "MAT_Pneu")
    G.obox(seat[0], seat[1], ux, uy, 0.26, 0.12, 0.93, 0.98, "MAT_Pneu")
    G.obox(bar[0] + ux * 0.12, bar[1] + uy * 0.12, ux, uy, 0.22, 0.26, 0.78, 0.92, "MAT_Bicicleta")   # cesto


def bike_station(G, x, y, ux, uy, n=5):
    """(ux,uy) ao longo da doca; bicicletas perpendiculares."""
    vx, vy = -uy, ux
    L = n * 0.75 + 0.6
    G.obox(x, y, ux, uy, L, 0.25, 0.0, 0.10, "MAT_Metal")
    G.obox(x, y, ux, uy, L, 0.27, 0.10, 0.13, "MAT_LED_Ciano")
    for k in range(n):
        t = (k - (n - 1) / 2) * 0.75
        G.obox(x + ux * t, y + uy * t, ux, uy, 0.12, 0.16, 0.13, 0.85, "MAT_Metal_Claro")
        G.obox(x + ux * t, y + uy * t, ux, uy, 0.13, 0.17, 0.85, 0.9, "MAT_LED_Verde")
        bike(G, x + ux * t + vx * 0.55, y + uy * t + vy * 0.55, vx, vy)
    info_totem(G, x + ux * (L / 2 + 0.7), y + uy * (L / 2 + 0.7), ux, uy)


def turbine_rotor(G, cx, cy, z0, H=2.4, R=0.7):
    """Turbina eólica de eixo vertical (helicoidal) — objeto à parte, roda no Unity (Spinner)."""
    for k in range(3):
        base = k * math.tau / 3
        seg = 8
        for j in range(seg):
            t0, t1 = j / seg, (j + 1) / seg
            a0, a1 = base + t0 * math.radians(120), base + t1 * math.radians(120)
            w = math.radians(16)
            p = lambda a, t, rr: (cx + math.cos(a) * rr, cy + math.sin(a) * rr, z0 + t * H)
            G.quad([p(a0, t0, R), p(a1, t1, R), p(a1 + w, t1, R), p(a0 + w, t0, R)], "MAT_Metal_Claro", two=True)
    for z in (z0, z0 + H):
        for k in range(3):
            a = k * math.tau / 3
            G.seg_cyl((cx, cy, z), (cx + math.cos(a) * R, cy + math.sin(a) * R, z), 0.025, 0.025, 4, "MAT_Metal")
    G.cyl(cx, cy, z0 - 0.05, z0 + H + 0.05, 0.05, 0.05, 6, "MAT_Metal")


def drone(G, ox, oy, oz, R):
    """Drone de entregas a voar em círculo: a malha está a R metros do pivô (que roda no Unity)."""
    x, y, z = ox + R, oy, oz
    G.obox(x, y, 1, 0, 0.6, 0.6, z, z + 0.22, "MAT_Metal_Claro", bottom=True)
    G.obox(x, y, 1, 0, 0.4, 0.4, z - 0.32, z, "MAT_Lixo_Amarelo", bottom=True)        # caixa de encomenda
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        ex, ey = x + math.cos(r) * 0.65, y + math.sin(r) * 0.65
        G.seg_cyl((x, y, z + 0.15), (ex, ey, z + 0.18), 0.03, 0.03, 4, "MAT_Metal")
        G.cyl(ex, ey, z + 0.2, z + 0.23, 0.28, 0.28, 10, "MAT_Pneu")
    G.obox(x, y, 1, 0, 0.62, 0.62, z + 0.22, z + 0.25, "MAT_LED_Ciano")


def spire(G, cx, cy):
    """Escultura central "NOS ZONA Smart Spire": fonte + torre com anéis luminosos."""
    # fonte
    G.cyl(cx, cy, 0.0, 0.55, 5.2, 5.2, 28, "MAT_Pedra", top=False)
    inner = [(cx + 4.8 * math.cos(k * math.tau / 28), cy + 4.8 * math.sin(k * math.tau / 28)) for k in range(28)]
    outer = [(cx + 5.2 * math.cos(k * math.tau / 28), cy + 5.2 * math.sin(k * math.tau / 28)) for k in range(28)]
    for k in range(28):
        j = (k + 1) % 28
        G.quad([(*outer[k], 0.55), (*outer[j], 0.55), (*inner[j], 0.55), (*inner[k], 0.55)], "MAT_Pedra")
        G.quad([(*inner[j], 0.0), (*inner[k], 0.0), (*inner[k], 0.55), (*inner[j], 0.55)], "MAT_Pedra")
    G.mb.face([(cx + 4.8 * math.cos(k * math.tau / 28), cy + 4.8 * math.sin(k * math.tau / 28), 0.38) for k in range(28)], G.m("MAT_Agua"))
    # torre: prisma hexagonal afunilado com riscas de LED
    G.cyl(cx, cy, 0.0, 1.2, 1.3, 1.1, 6, "MAT_Pedra")
    segs = 6
    for k in range(segs):
        z0, z1 = 1.2 + k * 2.6, 1.2 + (k + 1) * 2.6
        r0, r1 = 0.85 - 0.1 * k, 0.85 - 0.1 * (k + 1)
        G.cyl(cx, cy, z0, z1 - 0.18, r0, r1 + 0.02, 6, "MAT_Metal_Claro", top=False, a0=k * 0.35)
        G.cyl(cx, cy, z1 - 0.18, z1, r1 + 0.02, r1, 6, "MAT_LED_Ciano", top=False, a0=k * 0.35)
    G.blob(cx, cy, 1.2 + segs * 2.6 + 0.6, 0.65, 0.65, 0.65, "MAT_LED", ICO_CACHE[1], 7, 0.0)


def spire_ring(G, cx, cy, z, R, h=0.9):
    """Anel com a faixa "NOS ZONA · SMART CITY" (roda no Unity). Duas faces, texto legível de fora."""
    n = 32
    for k in range(n):
        a0, a1 = k * math.tau / n, (k + 1) * math.tau / n
        p = lambda a, zz: (cx + R * math.cos(a), cy + R * math.sin(a), zz)
        u0, u1 = 2.0 * k / n, 2.0 * (k + 1) / n
        G.quad([p(a1, z), p(a0, z), p(a0, z + h), p(a1, z + h)], "MAT_Faixa", uv=[(1 - u1, 0), (1 - u0, 0), (1 - u0, 1), (1 - u1, 1)])
        G.quad([p(a0, z), p(a1, z), p(a1, z + h), p(a0, z + h)], "MAT_Faixa", uv=[(u0, 0), (u1, 0), (u1, 1), (u0, 1)])
    for k in range(4):
        a = k * math.tau / 4 + 0.4
        G.seg_cyl((cx, cy, z + h / 2), (cx + R * math.cos(a), cy + R * math.sin(a), z + h / 2), 0.04, 0.04, 4, "MAT_Metal")


ICO_CACHE = {}
