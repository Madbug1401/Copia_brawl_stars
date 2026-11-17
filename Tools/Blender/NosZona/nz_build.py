"""NOS Zona (NZS) — constrói o mapa 3D a partir do nz_layout.pkl e exporta os FBX para o GemMapBuilder.

Uso (Blender ≥ 4.2 ou módulo bpy):  python nz_build.py out_dir [--render]
Gera: out_dir/FBX/NosZona_Static.fbx, NosZona_GemGenerator.fbx, NosZona.blend e pré-visualizações.

Convenções (iguais às dos outros mapas): COL_Box_* / COL_Tri_* colisores, SPAWN_Blue_/SPAWN_Red_, WP_ (bots),
GEM_Spawn, GEM_Land_* (aqui: esconderijos possíveis da gema), GEN_* emissor, GRD_* sem sombra.
Blender: X/Y no chão, Z para cima, metros. Edifícios são VOLUMES APROXIMADOS (a planta só tem lotes e tipos).
"""
import sys, os, math, pickle, random
import bpy, bmesh
import shapely
from shapely.geometry import Polygon, box
from shapely.geometry.polygon import orient

OUT = sys.argv[1]
RENDER = "--render" in sys.argv
D = pickle.load(open(os.path.join(OUT, "nz_layout.pkl"), "rb"))
HX, HY = D["half"]

COLORS = {
    "MAT_Terreno": (0.76, 0.66, 0.50), "MAT_Asfalto": (0.33, 0.34, 0.37), "MAT_Marcacao": (0.95, 0.95, 0.92),
    "MAT_Ciclovia": (0.72, 0.33, 0.25), "MAT_Passeio": (0.82, 0.80, 0.74), "MAT_Praca": (0.88, 0.82, 0.68),
    "MAT_Lote": (0.86, 0.80, 0.66), "MAT_Relva": (0.45, 0.72, 0.36), "MAT_Relva_Escura": (0.32, 0.60, 0.38),
    "MAT_Parede_Amarela": (0.96, 0.80, 0.36), "MAT_Parede_Rosa": (0.94, 0.60, 0.55), "MAT_Parede_Azul": (0.45, 0.70, 0.90),
    "MAT_Parede_Branca": (0.95, 0.93, 0.88), "MAT_Parede_Verde": (0.55, 0.80, 0.65), "MAT_Parede_Laranja": (0.95, 0.55, 0.30),
    "MAT_Telhado": (0.75, 0.40, 0.30), "MAT_Telhado_Cinza": (0.60, 0.60, 0.62), "MAT_Vidro": (0.20, 0.35, 0.50),
    "MAT_Tronco": (0.45, 0.32, 0.22), "MAT_Copa": (0.25, 0.55, 0.25), "MAT_Copa_Clara": (0.38, 0.66, 0.28),
    "MAT_Gerador": (0.60, 0.40, 0.90), "MAT_Colisor": (1.0, 0.2, 0.6),
    # Pedonal ODS
    "MAT_Pedonal": (0.93, 0.80, 0.66), "MAT_Pedonal_Linha": (0.96, 0.74, 0.28), "MAT_Canteiro": (0.80, 0.76, 0.70),
    "MAT_Flores_Rosa": (0.93, 0.33, 0.56), "MAT_Flores_Amarelas": (0.98, 0.80, 0.22), "MAT_ODS_Moldura": (0.16, 0.18, 0.22),
    "MAT_Madeira": (0.60, 0.42, 0.26), "MAT_Metal": (0.30, 0.32, 0.36),
    "MAT_Flamboyant": (0.90, 0.16, 0.10), "MAT_Flamboyant_Claro": (0.98, 0.42, 0.14),
}
TEXTURED = {f"MAT_ODS_{i:02d}": f"T_ODS_{i:02d}" for i in range(1, 18)}
TEXTURED["MAT_ODS_Portal"] = "T_ODS_Portal"
WALLS = {
    "casa": ["MAT_Parede_Amarela", "MAT_Parede_Rosa", "MAT_Parede_Azul", "MAT_Parede_Branca"],
    "multi": ["MAT_Parede_Azul", "MAT_Parede_Branca", "MAT_Parede_Verde", "MAT_Parede_Amarela"],
    "equip": ["MAT_Parede_Branca"] * 4,
    "comercio": ["MAT_Parede_Laranja"] * 4,
}
FLOOR_H = 3.2

# ------------------------------------------------------------------ cena limpa
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'
MAT = {}
for n, c in COLORS.items():
    m = bpy.data.materials.new(n)
    m.diffuse_color = (*c, 1.0)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*c, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.55
    MAT[n] = m
for n, tex in TEXTURED.items():                           # materiais com textura (no Unity: Textures/<tex>.png)
    m = bpy.data.materials.new(n)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    path = os.path.join(OUT, "Textures", tex + ".png")
    if bsdf and os.path.exists(path):
        node = m.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(path)
        m.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.9
    MAT[n] = m


def coll(name):
    c = bpy.data.collections.new(name)
    sc.collection.children.link(c)
    return c


C = {n: coll(n) for n in ("Ground", "Buildings", "Trees", "Pedonal", "Collision", "Markers", "GemGenerator")}


class MB:
    """Acumulador de malha (faces soltas, sombreado plano)."""
    def __init__(self, name, mats):
        self.name, self.mats = name, mats
        self.v, self.f, self.mi, self.uv = [], [], [], []

    def face(self, pts, mat=0, uv=None):
        i = len(self.v)
        self.v.extend(pts)
        self.f.append(tuple(range(i, i + len(pts))))
        self.mi.append(mat)
        self.uv.append(uv)

    def build(self, collection):
        if not self.f: return None
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.v, [], self.f)
        for m in self.mats: me.materials.append(MAT[m])
        me.polygons.foreach_set("material_index", self.mi)
        if any(u is not None for u in self.uv):
            layer = me.uv_layers.new(name="UVMap")
            for poly, uv in zip(me.polygons, self.uv):
                for k, li in enumerate(poly.loop_indices):
                    layer.data[li].uv = uv[k] if uv is not None else (0.0, 0.0)
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        collection.objects.link(ob)
        return ob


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


def top(mb, p, z, mat=0):
    for t in tris(p):
        mb.face([(x, y, z) for x, y in t], mat)


def walls(mb, p, z0, z1, mat=0):
    for r in rings(p):
        for (ax, ay), (bx, by) in zip(r[:-1], r[1:]):
            if (ax - bx) ** 2 + (ay - by) ** 2 < 1e-8: continue
            mb.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], mat)


def surface(name, geom, z, mat, skirt=True, tol=0.08):
    mb = MB(name, [mat])
    for p in polys(geom):
        p = p.simplify(tol)
        if p.is_empty or p.area < 0.5: continue
        for q in polys(p):
            top(mb, q, z)
            if skirt: walls(mb, q, -0.02, z)
    return mb.build(C["Ground"])


# ------------------------------------------------------------------ chão
mb = MB("GRD_Terreno", ["MAT_Terreno"])
S = 520.0
mb.face([(-S, -S, -0.05), (S, -S, -0.05), (S, S, -0.05), (-S, S, -0.05)])
mb.build(C["Ground"])
surface("Chao_Asfalto", D["asphalt"], 0.0, "MAT_Asfalto", skirt=False)
surface("Chao_Ciclovia", D["cycle"], 0.03, "MAT_Ciclovia")
surface("Chao_Praca", D["plaza"], 0.05, "MAT_Praca")
surface("Chao_Lotes", D["lot_ground"], 0.05, "MAT_Lote")
surface("Chao_Passeio", D["sidewalk"], 0.06, "MAT_Passeio")
surface("Chao_Relva", D["green"], 0.09, "MAT_Relva")
surface("Chao_Parque", D["sport"], 0.09, "MAT_Relva_Escura")
surface("Chao_Pedonal", D["pedonal"], 0.07, "MAT_Pedonal")

mb = MB("Chao_Marcacoes", ["MAT_Marcacao"])
W = 0.07
for ls in D["marks"]:
    cs = list(ls.coords)
    for (ax, ay), (bx, by) in zip(cs[:-1], cs[1:]):
        L = math.hypot(bx - ax, by - ay)
        if L < 0.05: continue
        nx, ny = -(by - ay) / L * W, (bx - ax) / L * W
        mb.face([(ax - nx, ay - ny, 0.02), (bx - nx, by - ny, 0.02), (bx + nx, by + ny, 0.02), (ax + nx, ay + ny, 0.02)])
mb.build(C["Ground"])

# ------------------------------------------------------------------ edifícios
col_b = MB("COL_Tri_Edificios", ["MAT_Colisor"])
nwin = 0
for i, b in enumerate(D["buildings"]):
    p, h, floors, group = b["poly"], b["h"], b["floors"], b["group"]
    wall = WALLS[group][b["tint"]]
    roof = "MAT_Telhado" if group == "casa" else "MAT_Telhado_Cinza"
    mb = MB(f"Edif_{i:02d}_{group}", [wall, roof, "MAT_Vidro"])
    walls(mb, p, 0.0, h, 0)
    top(mb, p, h - 0.5, 1)
    walls(col_b, p, 0.0, h)
    top(col_b, p, h - 0.5)
    for r in rings(p):                                    # janelas: quads a 5 cm da parede
        for (ax, ay), (bx, by) in zip(r[:-1], r[1:]):
            L = math.hypot(bx - ax, by - ay)
            if L < 3.2: continue
            ux, uy = (bx - ax) / L, (by - ay) / L
            ox, oy = uy * 0.05, -ux * 0.05
            n = max(1, int((L - 0.8) // 2.8))
            sp = L / n
            for k in range(n):
                c = (k + 0.5) * sp
                for f in range(floors):
                    shop = group == "comercio" and f == 0
                    hw = (sp / 2 - 0.35) if shop else 0.75
                    z0 = f * FLOOR_H + (0.4 if shop else 1.0)
                    z1 = f * FLOOR_H + (2.6 if shop else 2.4)
                    x0, y0 = ax + ux * (c - hw) + ox, ay + uy * (c - hw) + oy
                    x1, y1 = ax + ux * (c + hw) + ox, ay + uy * (c + hw) + oy
                    mb.face([(x0, y0, z0), (x1, y1, z0), (x1, y1, z1), (x0, y0, z1)], 2)
                    nwin += 1
    mb.build(C["Buildings"])
col_b.build(C["Collision"])

# ------------------------------------------------------------------ árvores
def ico(sub):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    bm.verts.ensure_lookup_table()
    v = [tuple(x.co) for x in bm.verts]
    f = [tuple(x.index for x in fc.verts) for fc in bm.faces]
    bm.free()
    return v, f


ICO = {1: ico(1), 2: ico(2)}
rnd = random.Random(42)
CH = 90.0
chunks = {}
col_t = MB("COL_Tri_Arvores", ["MAT_Colisor"])
for x, y, r in D["trees"]:
    key = (int((x + HX) // CH), int((y + HY) // CH))
    mb = chunks.setdefault(key, MB(f"Arvores_{key[0]}_{key[1]}", ["MAT_Tronco", "MAT_Copa", "MAT_Copa_Clara"]))
    r *= rnd.uniform(0.9, 1.1)
    th = 1.9 + 0.55 * r
    tr = 0.10 + 0.05 * r
    a0 = rnd.uniform(0, math.tau)
    ring = [(x + tr * math.cos(a0 + k * math.tau / 6), y + tr * math.sin(a0 + k * math.tau / 6)) for k in range(6)]
    for k in range(6):
        (ax, ay), (bx, by) = ring[k], ring[(k + 1) % 6]
        mb.face([(ax, ay, 0.0), (bx, by, 0.0), (bx, by, th), (ax, ay, th)], 0)
    v, f = ICO[2 if r >= 1.6 else 1]
    cz = th + r * 0.62
    cm = 1 + (rnd.random() < 0.4)
    ca, sa = math.cos(a0), math.sin(a0)
    for fc in f:
        mb.face([(x + (v[j][0] * ca - v[j][1] * sa) * r, y + (v[j][0] * sa + v[j][1] * ca) * r, cz + v[j][2] * r * 0.82) for j in fc], cm)
    cr = max(0.22, tr + 0.08)                                # colisor: só o tronco
    bx_ = [(x - cr, y - cr), (x + cr, y - cr), (x + cr, y + cr), (x - cr, y + cr)]
    for k in range(4):
        (ax, ay), (bx, by) = bx_[k], bx_[(k + 1) % 4]
        col_t.face([(ax, ay, 0.0), (bx, by, 0.0), (bx, by, th), (ax, ay, th)])
for mb in chunks.values(): mb.build(C["Trees"])
col_t.build(C["Collision"])

# ------------------------------------------------------------------ Pedonal ODS
ODS = D.get("ods") or {}
if ODS.get("axis"):
    ux, uy, nx, ny, half, Lp = ODS["axis"]
    ox, oy = ODS["origin"]
    col_p = MB("COL_Tri_Pedonal", ["MAT_Colisor"])

    def obox(mb, cx, cy, lu, ln, z0, z1, mat=0, top=True):
        """Caixa alinhada com a rua: lu ao longo da rua, ln na perpendicular (para o lado do passeio)."""
        c = [(cx + ux * a * lu / 2 + nx * b * ln / 2, cy + uy * a * lu / 2 + ny * b * ln / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1]) < 0: c.reverse()
        for k in range(4):
            (ax, ay), (bx, by) = c[k], c[(k + 1) % 4]
            mb.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], mat)
        if top: mb.face([(x, y, z1) for x, y in c], mat)

    def board(mb, cx, cy, width, z0, z1, mat, thick=0.08, frame=2):
        """Painel de duas faces paralelo à rua: a frente dá para a rua pedonal, o verso para o passeio."""
        obox(mb, cx, cy, width + 0.06, thick, z0 - 0.03, z1 + 0.03, frame)
        for sgn in (-1, 1):                                  # -1 = face virada para a rua
            px, py = cx + nx * sgn * (thick / 2 + 0.012), cy + ny * sgn * (thick / 2 + 0.012)
            lx, ly = -sgn * -ux * width / 2, -sgn * -uy * width / 2     # do lado esquerdo de quem olha
            a, b = (px - sgn * -ux * width / 2 * -1, py - sgn * -uy * width / 2 * -1), None
            left = (px + sgn * ux * width / 2, py + sgn * uy * width / 2)
            right = (px - sgn * ux * width / 2, py - sgn * uy * width / 2)
            mb.face([(left[0], left[1], z0), (right[0], right[1], z0), (right[0], right[1], z1), (left[0], left[1], z1)], mat,
                    uv=[(0, 0), (1, 0), (1, 1), (0, 1)])

    # linha guia ao centro e faixa da cor de cada ODS no chão
    mb = MB("Chao_Pedonal_Linha", ["MAT_Pedonal_Linha"])
    cxm, cym = ox + ux * Lp / 2, oy + uy * Lp / 2
    c = [(cxm + ux * a * (Lp - 2) / 2 + nx * b * 0.12, cym + uy * a * (Lp - 2) / 2 + ny * b * 0.12) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1]) < 0: c.reverse()
    mb.face([(x, y, 0.078) for x, y in c])
    mb.build(C["Pedonal"])

    for i, x, y in ODS["signs"]:
        mats = ["MAT_Canteiro", "MAT_Flores_Rosa" if i % 2 else "MAT_Flores_Amarelas", "MAT_ODS_Moldura", f"MAT_ODS_{i:02d}", "MAT_Copa"]
        mb = MB(f"ODS_Placa_{i:02d}", mats)
        obox(mb, x, y, 1.9, 1.1, 0.0, 0.42, 0)                              # canteiro
        obox(mb, x, y, 1.7, 0.9, 0.42, 0.50, 4)                              # folhagem
        for k, (du, dn) in enumerate(((-0.6, -0.25), (-0.2, 0.25), (0.25, -0.28), (0.62, 0.22), (-0.62, 0.28), (0.0, -0.05))):
            obox(mb, x + ux * du + nx * dn, y + uy * du + ny * dn, 0.26, 0.26, 0.50, 0.62 + 0.05 * (k % 2), 1)   # flores
        obox(mb, x, y, 0.10, 0.10, 0.42, 0.75, 2)                            # pé da placa
        board(mb, x, y, 1.0, 0.75, 2.0, 3)
        # faixa da cor do ODS a atravessar a rua pedonal (um ponto liso da textura)
        t = (x - ox) * ux + (y - oy) * uy
        bx, by = ox + ux * t, oy + uy * t
        q = [(bx + ux * a * 0.35 + nx * b * (half - 0.15), by + uy * a * 0.35 + ny * b * (half - 0.15)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        if (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1]) < 0: q.reverse()
        mb.face([(px, py, 0.08) for px, py in q], 3, uv=[(0.95, 0.30)] * 4)
        mb.build(C["Pedonal"])
        obox(col_p, x, y, 1.9, 1.1, 0.0, 2.0)

    for k, (x, y) in enumerate(ODS["portals"]):
        mb = MB(f"ODS_Portal_{k}", ["MAT_Metal", "MAT_ODS_Portal", "MAT_ODS_Moldura"])
        for a in (-1, 1):
            obox(mb, x + ux * a * 1.75, y + uy * a * 1.75, 0.16, 0.16, 0.0, 3.5, 0)
            obox(col_p, x + ux * a * 1.75, y + uy * a * 1.75, 0.3, 0.3, 0.0, 3.5)
        board(mb, x, y, 3.3, 1.75, 3.4, 1, thick=0.10)
        mb.build(C["Pedonal"])

    for k, (x, y) in enumerate(ODS["benches"]):
        mb = MB(f"ODS_Banco_{k:02d}", ["MAT_Madeira", "MAT_Metal"])
        obox(mb, x, y, 1.7, 0.5, 0.40, 0.48, 0)                                  # assento
        obox(mb, x + nx * 0.25, y + ny * 0.25, 1.7, 0.07, 0.48, 0.92, 0)          # encosto (do lado do passeio)
        for a in (-0.7, 0.7):
            obox(mb, x + ux * a, y + uy * a, 0.08, 0.46, 0.0, 0.40, 1)
        mb.build(C["Pedonal"])
        obox(col_p, x, y, 1.7, 0.6, 0.0, 0.92)

    # flamboyants: copa larga e baixa, vermelha, com um toque laranja e folhagem verde por baixo
    rf = random.Random(17)
    mb = MB("ODS_Flamboyants", ["MAT_Tronco", "MAT_Flamboyant", "MAT_Flamboyant_Claro", "MAT_Copa"])
    v2, f2 = ICO[2]
    def blob(cx, cy, cz, rx, rz, mat, a0):
        ca, sa = math.cos(a0), math.sin(a0)
        for fc in f2:
            mb.face([(cx + (v2[j][0] * ca - v2[j][1] * sa) * rx, cy + (v2[j][0] * sa + v2[j][1] * ca) * rx, cz + v2[j][2] * rz) for j in fc], mat)
    for x, y in ODS["trees"]:
        h = rf.uniform(3.0, 3.6); a0 = rf.uniform(0, math.tau); r = rf.uniform(3.4, 4.2)
        ring = [(x + 0.22 * math.cos(a0 + k * math.tau / 6), y + 0.22 * math.sin(a0 + k * math.tau / 6)) for k in range(6)]
        for k in range(6):
            (ax, ay), (bx, by) = ring[k], ring[(k + 1) % 6]
            mb.face([(ax, ay, 0.0), (bx, by, 0.0), (bx, by, h + 0.6), (ax, ay, h + 0.6)], 0)
        blob(x, y, h + 0.5, r * 0.8, 0.9, 3, a0)
        blob(x, y, h + 1.2, r, 1.25, 1, a0 + 0.5)
        blob(x + rf.uniform(-1, 1), y + rf.uniform(-1, 1), h + 1.9, r * 0.55, 0.9, 2, a0 + 1.1)
        obox(col_p, x, y, 0.5, 0.5, 0.0, h)
    mb.build(C["Pedonal"])
    col_p.build(C["Collision"])

# ------------------------------------------------------------------ colisores de chão e limites
def cbox(name, x0, y0, x1, y1, z0, z1):
    mb = MB(name, ["MAT_Colisor"])
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        mb.face([v[k] for k in q])
    return mb.build(C["Collision"])


cbox("COL_Box_Chao", -HX, -HY, HX, HY, -1.0, 0.0)
T, WH = 1.0, 40.0
cbox("COL_Box_Limite_N", -HX - T, HY, HX + T, HY + T, 0.0, WH)
cbox("COL_Box_Limite_S", -HX - T, -HY - T, HX + T, -HY, 0.0, WH)
cbox("COL_Box_Limite_E", HX, -HY, HX + T, HY, 0.0, WH)
cbox("COL_Box_Limite_O", -HX - T, -HY, -HX, HY, 0.0, WH)

# ------------------------------------------------------------------ marcadores
def marker(name, loc, collection, size=0.5, shape='ARROWS'):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_type = shape
    ob.empty_display_size = size
    ob.location = loc
    collection.objects.link(ob)
    return ob


for n, x, y in D["spawns"]:
    marker(n, (x, y, 0.05), C["Markers"], 0.8)
for i, (x, y) in enumerate(D["wps"]):
    marker(f"WP_{i:02d}", (x, y, 0.1), C["Markers"], 0.3, 'PLAIN_AXES')

# gerador (compatível com o Pique-Gemas): pedestal no centro; GEM_Land_* = esconderijos possíveis
mb = MB("GEN_Emissor_Base", ["MAT_Gerador"])
N = 10
for k in range(N):
    a, b2 = k * math.tau / N, (k + 1) * math.tau / N
    p0, p1 = (0.7 * math.cos(a), 0.7 * math.sin(a)), (0.7 * math.cos(b2), 0.7 * math.sin(b2))
    q0, q1 = (0.45 * math.cos(a), 0.45 * math.sin(a)), (0.45 * math.cos(b2), 0.45 * math.sin(b2))
    mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (q1[0], q1[1], 0.5), (q0[0], q0[1], 0.5)])
    mb.face([(0, 0, 0.5), (q0[0], q0[1], 0.5), (q1[0], q1[1], 0.5)])
mb.build(C["GemGenerator"])
marker("GEM_Spawn", (0, 0, 1.3), C["GemGenerator"], 0.4, 'SPHERE')
for i, (x, y) in enumerate(D["hides"]):
    marker(f"GEM_Land_{i:02d}", (x, y, 0.6), C["GemGenerator"], 0.3, 'SINGLE_ARROW')

# ------------------------------------------------------------------ exportação
def export_fbx(path, objs):
    vl = bpy.context.view_layer
    vl.update()
    for ob in vl.objects: ob.select_set(False)
    for ob in objs: ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0,
        bake_space_transform=True, axis_forward='-Z', axis_up='Y',
        use_mesh_modifiers=True, mesh_smooth_type='FACE', use_tspace=False,
        add_leaf_bones=False, path_mode='STRIP', embed_textures=False, bake_anim=False)
    for ob in vl.objects: ob.select_set(False)


fbx = os.path.join(OUT, "FBX")
os.makedirs(fbx, exist_ok=True)
static = [o for n in ("Ground", "Buildings", "Trees", "Pedonal", "Markers", "Collision") for o in C[n].all_objects]
export_fbx(os.path.join(fbx, "NosZona_Static.fbx"), static)
export_fbx(os.path.join(fbx, "NosZona_GemGenerator.fbx"), list(C["GemGenerator"].all_objects))

tri_count = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for n in ("Ground", "Buildings", "Trees", "Pedonal") for o in C[n].all_objects)
print(f"[NZ] objetos={len(static)} triangulos_visiveis={tri_count} janelas={nwin} edificios={len(D['buildings'])} arvores={len(D['trees'])}")

# ------------------------------------------------------------------ .blend e pré-visualizações
for o in [bpy.data.objects[n] for n in [x.name for x in C["Collision"].all_objects]]: o.hide_render = True
print("[NZ] a renderizar", flush=True)

if RENDER:
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.cycles.samples = 48
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.78, 0.95, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
    sun.data.energy = 2.6; sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(48), 0, math.radians(-35))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.clip_end = 2000
    sc.collection.objects.link(cam); sc.camera = cam
    from mathutils import Vector

    def shot(name, pos, target, lens=28):
        cam.location = pos
        cam.data.lens = lens
        cam.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(OUT, name)
        bpy.ops.render.render(write_still=True)

    shot("preview_aerea.png", (-150, -330, 230), (0, -10, 0), 30)
    shot("preview_rua.png", (6, 4, 1.7), (40, -55, 4), 20)
    shot("preview_rotunda.png", (-60, 60, 14), (-100, 150, 2), 22)
    if ODS.get("axis"):
        s3 = ODS["signs"][2]; s9 = ODS["signs"][9]
        bx, by = s3[1] - nx * 2.6 - ux * 9, s3[2] - ny * 2.6 - uy * 9
        shot("preview_pedonal.png", (bx, by, 1.7), (s3[1] + ux * 30 - nx * 1.0, s3[2] + uy * 30 - ny * 1.0, 1.6), 24)
        shot("preview_pedonal_placa.png", (s9[1] - nx * 4.2 - ux * 1.5, s9[2] - ny * 4.2 - uy * 1.5, 1.6), (s9[1], s9[2], 1.3), 30)
        shot("preview_pedonal_aerea.png", (ox + ux * 40 - nx * 60, oy + uy * 40 - ny * 60, 55), (ox + ux * 110, oy + uy * 110, 0), 30)

print("[NZ] a gravar .blend", flush=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "NosZona.blend"), check_existing=False, copy=False)
print("[NZ] fim", flush=True)
