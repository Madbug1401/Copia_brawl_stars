"""NOS Zona (NZS) — constrói o mapa 3D a partir do nz_layout.pkl e exporta os FBX para o GemMapBuilder.

Uso (Blender ≥ 4.2 ou módulo bpy):  python nz_build.py out_dir [--render] [--cs caminho/NosZonaMaterials.g.cs]
Gera: out_dir/FBX/NosZona_Static.fbx, NosZona_GemGenerator.fbx, NosZona.blend, out_dir/NosZonaMaterials.g.cs.

Versão "smart city": chão texturizado (calçada portuguesa na pedonal), edifícios com janelas, varandas, montras,
portadas, platibandas e coberturas com painéis solares/depósitos/telhados verdes; três espécies de árvores
(amendoeira, acácia, palmeira); candeeiros inteligentes, ecopontos, paragens com ecrã, carros e postos de
carregamento nos lugares de estacionamento da planta, estações de bicicletas, passadeiras, escultura central
com anéis animados, turbinas e drones (objetos GEN_Spin_Y<graus/s>_*: o Unity põe-lhes um Spinner).

Convenções (iguais às dos outros mapas): COL_Box_* / COL_Tri_* colisores, SPAWN_Blue_/SPAWN_Red_, WP_ (bots),
GEM_Spawn, GEM_Land_* (esconderijos possíveis da gema), GEN_* sem sombra e não estáticos.
Blender: X/Y no chão, Z para cima, metros. Os edifícios continuam a ser volumes aproximados (a planta só tem lotes).
"""
import sys, os, math, pickle, random
import bpy, bmesh
import shapely
from shapely.geometry import Polygon, Point, LineString, MultiPolygon
from shapely.ops import unary_union, nearest_points
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import nz_city as city
from nz_city import Geo, polys, tris, rings, flat, walls_uv

OUT = sys.argv[1]
RENDER = "--render" in sys.argv
CS_OUT = sys.argv[sys.argv.index("--cs") + 1] if "--cs" in sys.argv else os.path.join(OUT, "NosZonaMaterials.g.cs")
D = pickle.load(open(os.path.join(OUT, "nz_layout.pkl"), "rb"))
HX, HY = D["half"]
rnd = random.Random(2026)

# materiais que não estão no nz_city (pedonal ODS, gerador, colisores)
EXTRA = {
    "MAT_Gerador": ((0.60, 0.40, 0.90), None, False, (0.15, 0.08, 0.25), 0.0),
    "MAT_Colisor": ((1.0, 0.2, 0.6), None, False, None, 0.0),
    "MAT_Canteiro": ((0.80, 0.76, 0.70), None, True, None, 0.0),
    "MAT_Flores_Rosa": ((0.93, 0.33, 0.56), None, False, None, 0.25),
    "MAT_Flores_Amarelas": ((0.98, 0.80, 0.22), None, False, None, 0.25),
    "MAT_ODS_Moldura": ((0.16, 0.18, 0.22), None, False, None, 0.0),
    "MAT_Madeira": ((0.60, 0.42, 0.26), None, True, None, 0.0),
    "MAT_ODS_Portal": ((1.0, 1.0, 1.0), "T_ODS_Portal", False, None, 0.0),
}
for i in range(1, 18):
    EXTRA[f"MAT_ODS_{i:02d}"] = ((1.0, 1.0, 1.0), f"T_ODS_{i:02d}", False, None, 0.0)
ALL_MATS = dict(city.MATS)
ALL_MATS.update(EXTRA)
import nz_praca as praca
ALL_MATS.update(praca.MATS)

# ------------------------------------------------------------------ Praça Smart (centro da rotunda): zona, palco e limpeza do chão
PC = Point(-98.4, 147.7)
PR_BLOCK = unary_union([D["buildings_u"], D["lot_ground"]])
_z = PC.buffer(42.3, 128).difference(D["buildings_u"].buffer(0.3)).difference(D["lot_ground"])
PZ = max(polys(_z), key=lambda p: p.area if p.contains(PC) else 0).buffer(0)
_ped = math.atan2(D["ods"]["origin"][1] - PC.y, D["ods"]["origin"][0] - PC.x) if D.get("ods") else math.radians(-54)
PF, POFF = None, None
for off in (11.5, 11.0, 12.0, 10.5, 12.5, 10.0, 9.0):
    for dang in (0, 5, -5, 10, -10, 15, -15, 20, -20):
        a = _ped + math.radians(dang)
        f = (math.cos(a), math.sin(a))
        fp = praca.footprint(PC, f, off)
        if PZ.buffer(-0.6).contains(fp) and PR_BLOCK.distance(fp) >= 1.2:
            PF, POFF = f, off
            break
    if PF: break
if PF is None:
    PF, POFF = (math.cos(_ped), math.sin(_ped)), 10.0
PSTAGE = praca.footprint(PC, PF, POFF)
# a praça substitui passeio, relva e o resto de estrada fechada que havia lá dentro
for k in ("sidewalk", "green", "road", "plaza", "sport"):
    D[k] = D[k].difference(PZ)
def _lines(g):
    if g.is_empty: return []
    if g.geom_type == "LineString": return [g]
    return [x for sub in getattr(g, "geoms", []) for x in _lines(sub)]


D["marks"] = [g for m in D["marks"] for g in _lines(m.difference(PZ.buffer(0.3))) if g.length > 0.05]
# waypoints dos bots que caíam em cima do palco passam para a frente dele
_wps = []
for x, y in D["wps"]:
    p = Point(x, y)
    if PSTAGE.buffer(1.2).contains(p):
        q = nearest_points(PSTAGE.buffer(2.0).exterior, p)[0]
        x, y = q.x, q.y
    _wps.append((x, y))
D["wps"] = _wps
print(f"[NZ] praca: area={PZ.area:.0f} m2 palco off={POFF} f=({PF[0]:.2f},{PF[1]:.2f})")

# ------------------------------------------------------------------ cena limpa e materiais
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'
MAT = {}
for n, (c, tex, outline, emi, topl) in ALL_MATS.items():
    m = bpy.data.materials.new(n)
    m.diffuse_color = (*c, 1.0)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*c, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.6
        path = os.path.join(OUT, "Textures", (tex or "") + ".png")
        if tex and os.path.exists(path):
            node = m.node_tree.nodes.new("ShaderNodeTexImage")
            node.image = bpy.data.images.load(path)
            mix = m.node_tree.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
            mix.inputs["Factor"].default_value = 1.0
            mix.inputs[7].default_value = (*c, 1.0)
            m.node_tree.links.new(node.outputs["Color"], mix.inputs[6])
            m.node_tree.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        if emi:
            bsdf.inputs["Emission Color"].default_value = (*emi, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 2.0
    MAT[n] = m


def coll(name):
    c = bpy.data.collections.new(name)
    sc.collection.children.link(c)
    return c


C = {n: coll(n) for n in ("Ground", "Buildings", "Trees", "Pedonal", "Props", "Animated", "Collision", "Markers", "GemGenerator")}


class MB:
    """Acumulador de malha (faces soltas, sombreado plano)."""
    def __init__(self, name, mats):
        self.name, self.mats = name, list(mats)
        self.v, self.f, self.mi, self.uv = [], [], [], []

    def face(self, pts, mat=0, uv=None):
        i = len(self.v)
        self.v.extend(pts)
        self.f.append(tuple(range(i, i + len(pts))))
        self.mi.append(mat)
        self.uv.append(uv)

    def build(self, collection, origin=None):
        if not self.f: return None
        verts = self.v
        if origin:
            verts = [(x - origin[0], y - origin[1], z - origin[2]) for x, y, z in self.v]
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(verts, [], self.f)
        used = sorted(set(self.mi))                         # só os materiais usados (menos slots no Unity)
        remap = {old: new for new, old in enumerate(used)}
        for k in used: me.materials.append(MAT[self.mats[k]])
        me.polygons.foreach_set("material_index", [remap[k] for k in self.mi])
        if any(u is not None for u in self.uv):
            layer = me.uv_layers.new(name="UVMap")
            for poly, uv in zip(me.polygons, self.uv):
                for k, li in enumerate(poly.loop_indices):
                    layer.data[li].uv = uv[k] if uv is not None else (0.0, 0.0)
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        if origin: ob.location = origin
        collection.objects.link(ob)
        return ob


def ico(sub):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    bm.verts.ensure_lookup_table()
    v = [tuple(x.co) for x in bm.verts]
    f = [tuple(x.index for x in fc.verts) for fc in bm.faces]
    bm.free()
    return v, f


ICO = {1: ico(1), 2: ico(2)}
city.ICO_CACHE.update(ICO)
ALLM = list(ALL_MATS.keys())


def geo(name):
    mb = MB(name, ALLM)
    return mb, Geo(mb)


def colbox(G, x, y, ux, uy, lu, lv, z0, z1):
    G.obox(x, y, ux, uy, lu, lv, z0, z1, "MAT_Colisor", bottom=True)


# ------------------------------------------------------------------ zonas a evitar (jogo)
hides = [Point(x, y) for x, y in D["hides"]]
spawns = [Point(x, y) for _, x, y in D["spawns"]]
wps = [Point(x, y) for x, y in D["wps"]]
bu = D["buildings_u"]
tree_pts = [Point(x, y) for x, y, _ in D["trees"]]
ODS = D.get("ods") or {}
ods_pts = [Point(x, y) for _, x, y in ODS.get("signs", [])] + [Point(x, y) for x, y in ODS.get("portals", []) + ODS.get("trees", []) + ODS.get("benches", [])]
placed = []                                                     # props já colocados (ponto, raio)


def clear_of(p, r, tree_r=1.0):
    if PZ.buffer(r + 0.5).contains(p): return False
    if bu.distance(p) < r + 0.4: return False
    if any(p.distance(h) < r + 2.6 for h in hides): return False
    if any(p.distance(s) < r + 3.2 for s in spawns): return False
    if any(p.distance(w) < r + 1.0 for w in wps): return False
    if any(p.distance(t) < r + tree_r for t in tree_pts): return False
    if any(p.distance(o) < r + 1.8 for o in ods_pts): return False
    if any(p.distance(q) < r + rq for q, rq in placed): return False
    return True


# ------------------------------------------------------------------ chão (texturizado; UV planar no mundo)
def surface(name, geom, z, mat, tile, skirt=None, tol=0.08):
    mb = MB(name, [mat] + ([skirt] if skirt else []))
    for p in polys(geom):
        p = p.simplify(tol)
        if p.is_empty or p.area < 0.5: continue
        for q in polys(p):
            flat(mb, q, z, 0, tile)
            if skirt: walls_uv(mb, q, -0.02, z, 1)
    return mb.build(C["Ground"])


mb = MB("GRD_Terreno", ["MAT_Terreno"])
S = 520.0
mb.face([(-S, -S, -0.05), (S, -S, -0.05), (S, S, -0.05), (-S, S, -0.05)], 0, [(-S / 8, -S / 8), (S / 8, -S / 8), (S / 8, S / 8), (-S / 8, S / 8)])
mb.build(C["Ground"])
surface("Chao_Asfalto", D["asphalt"], 0.0, "MAT_Asfalto", 4.0)
surface("Chao_Ciclovia", D["cycle"], 0.03, "MAT_Ciclovia", 3.0, "MAT_Lancil")
surface("Chao_Praca", D["plaza"], 0.10, "MAT_Praca", 2.0, "MAT_Lancil")
surface("Chao_Lotes", D["lot_ground"], 0.10, "MAT_Lote", 2.0, "MAT_Lancil")
surface("Chao_Passeio", D["sidewalk"], 0.12, "MAT_Passeio", 2.0, "MAT_Lancil")
surface("Chao_Relva", D["green"], 0.14, "MAT_Relva", 3.0, "MAT_Lancil")
surface("Chao_Parque", D["sport"], 0.14, "MAT_Relva_Escura", 3.0, "MAT_Lancil")
surface("Chao_Pedonal", D["pedonal"], 0.13, "MAT_Pedonal", 3.5, "MAT_Lancil")
surface("Chao_Praca_Smart", PZ, 0.11, "MAT_Praca_Eventos", 4.0, "MAT_Lancil", tol=0.02)

# marcações: linhas da planta + passadeiras + atravessamentos de ciclovia
mb = MB("Chao_Marcacoes", ["MAT_Marcacao", "MAT_Ciclovia"])
W = 0.07
for ls in D["marks"]:
    cs = list(ls.coords)
    for (ax, ay), (bx, by) in zip(cs[:-1], cs[1:]):
        L = math.hypot(bx - ax, by - ay)
        if L < 0.05: continue
        nx, ny = -(by - ay) / L * W, (bx - ax) / L * W
        mb.face([(ax - nx, ay - ny, 0.02), (bx - nx, by - ny, 0.02), (bx + nx, by + ny, 0.02), (ax + nx, ay + ny, 0.02)], 0)
road = D["road"]
n_zebra = 0
if ODS.get("axis"):
    ux, uy, nx, ny, half, Lp = ODS["axis"]
    ox, oy = ODS["origin"]
    axis = LineString([(ox - ux * 20, oy - uy * 20), (ox + ux * (Lp + 20), oy + uy * (Lp + 20))])
    for seg in [g for g in getattr(axis.intersection(road), "geoms", [axis.intersection(road)]) if g.geom_type == "LineString"]:
        if not 3.0 < seg.length < 25: continue
        (sx, sy), (ex, ey) = seg.coords[0], seg.coords[-1]
        L = seg.length
        k = 0.4
        while k + 0.5 < L - 0.3:
            cx, cy = sx + (ex - sx) * (k + 0.25) / L, sy + (ey - sy) * (k + 0.25) / L
            c = [(cx + ux * a * 0.25 + -uy * b * 2.0, cy + uy * a * 0.25 + ux * b * 2.0) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1]) < 0: c.reverse()
            mb.face([(x, y, 0.025) for x, y in c], 0)
            k += 1.0
        n_zebra += 1
cyc = D["cycle"]
cross = cyc.buffer(4.0).buffer(-4.0).difference(cyc.buffer(0.05)).intersection(road)
n_bikecross = 0
for p in polys(cross):
    if p.area < 4 or p.area > 120: continue
    for t in tris(p.simplify(0.1)):
        mb.face([(x, y, 0.028) for x, y in t], 1, [(x / 3, y / 3) for x, y in t])
    n_bikecross += 1
mb.build(C["Ground"])

# ------------------------------------------------------------------ edifícios
extras = dict(janelas=0, montras=0, varandas=0, paineis=0, telhados_verdes=0, turbinas=[])
tall = sorted(range(len(D["buildings"])), key=lambda k: -D["buildings"][k]["floors"] * D["buildings"][k]["poly"].area)
turbine_ids = set(tall[:7])
col_b = MB("COL_Tri_Edificios", ["MAT_Colisor"])
for i, b in enumerate(D["buildings"]):
    b = dict(b)
    b["turbine"] = i in turbine_ids and b["group"] != "casa"
    mb, G = geo(f"Edif_{i:02d}_{b['group']}")
    h = city.building(G, b, i, random.Random(1000 + i), None, extras)
    mb.build(C["Buildings"])
    walls_uv(col_b, b["poly"], 0.0, h + 0.9, 0)
    flat(col_b, b["poly"], h + 0.9, 0)
col_b.build(C["Collision"])
for k, (x, y, z) in enumerate(extras["turbinas"]):
    mb, G = geo(f"GEN_Spin_Y{110 + 15 * k}_Turbina_{k:02d}")
    city.turbine_rotor(G, x, y, z)
    mb.build(C["Animated"], origin=(x, y, z))

# ------------------------------------------------------------------ árvores (amendoeira, acácia, palmeira)
CH = 90.0
chunks = {}
col_t = MB("COL_Tri_Arvores", ["MAT_Colisor"])
GT = Geo(col_t)
kinds = {"amendoeira": 0, "acacia": 0, "palmeira": 0}
for x, y, r in D["trees"]:
    key = (int((x + HX) // CH), int((y + HY) // CH))
    if key not in chunks: chunks[key] = geo(f"Arvores_{key[0]}_{key[1]}")
    mb, G = chunks[key]
    tr = random.Random(int(x * 1000) * 7919 + int(y * 1000))
    roll = tr.random()
    if roll < 0.32:
        th = city.tree_palm(G, x, y, r, tr, ICO[1]); kinds["palmeira"] += 1
    elif roll < 0.55:
        th = city.tree_acacia(G, x, y, r, tr, ICO[1]); kinds["acacia"] += 1
    else:
        th = city.tree_broadleaf(G, x, y, r, tr, ICO[1]); kinds["amendoeira"] += 1
    GT.obox(x, y, 1, 0, 0.5, 0.5, 0.0, min(th, 3.0), "MAT_Colisor", bottom=True)
for mb, G in chunks.values(): mb.build(C["Trees"])
col_t.build(C["Collision"])

# ------------------------------------------------------------------ Pedonal ODS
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
        for sgn in (-1, 1):
            px, py = cx + nx * sgn * (thick / 2 + 0.012), cy + ny * sgn * (thick / 2 + 0.012)
            left = (px + sgn * ux * width / 2, py + sgn * uy * width / 2)
            right = (px - sgn * ux * width / 2, py - sgn * uy * width / 2)
            mb.face([(left[0], left[1], z0), (right[0], right[1], z0), (right[0], right[1], z1), (left[0], left[1], z1)], mat,
                    uv=[(0, 0), (1, 0), (1, 1), (0, 1)])

    mb = MB("Chao_Pedonal_Linha", ["MAT_Pedonal_Linha"])
    cxm, cym = ox + ux * Lp / 2, oy + uy * Lp / 2
    c = [(cxm + ux * a * (Lp - 2) / 2 + nx * b * 0.12, cym + uy * a * (Lp - 2) / 2 + ny * b * 0.12) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[2][0] - c[0][0]) * (c[1][1] - c[0][1]) < 0: c.reverse()
    mb.face([(x, y, 0.138) for x, y in c])
    mb.build(C["Pedonal"])

    for i, x, y in ODS["signs"]:
        mats = ["MAT_Canteiro", "MAT_Flores_Rosa" if i % 2 else "MAT_Flores_Amarelas", "MAT_ODS_Moldura", f"MAT_ODS_{i:02d}", "MAT_Copa"]
        mb = MB(f"ODS_Placa_{i:02d}", mats)
        obox(mb, x, y, 1.9, 1.1, 0.0, 0.48, 0)
        obox(mb, x, y, 1.7, 0.9, 0.48, 0.56, 4)
        for k, (du, dn) in enumerate(((-0.6, -0.25), (-0.2, 0.25), (0.25, -0.28), (0.62, 0.22), (-0.62, 0.28), (0.0, -0.05))):
            obox(mb, x + ux * du + nx * dn, y + uy * du + ny * dn, 0.26, 0.26, 0.56, 0.68 + 0.05 * (k % 2), 1)
        obox(mb, x, y, 0.10, 0.10, 0.48, 0.80, 2)
        board(mb, x, y, 1.0, 0.80, 2.05, 3)
        t = (x - ox) * ux + (y - oy) * uy
        bx, by = ox + ux * t, oy + uy * t
        q = [(bx + ux * a * 0.35 + nx * b * (half - 0.15), by + uy * a * 0.35 + ny * b * (half - 0.15)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        if (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1]) < 0: q.reverse()
        mb.face([(px, py, 0.14) for px, py in q], 3, uv=[(0.95, 0.30)] * 4)
        mb.build(C["Pedonal"])
        obox(col_p, x, y, 1.9, 1.1, 0.0, 2.0)

    for k, (x, y) in enumerate(ODS["portals"]):
        mb = MB(f"ODS_Portal_{k}", ["MAT_Metal", "MAT_ODS_Portal", "MAT_ODS_Moldura", "MAT_LED_Ciano"])
        for a in (-1, 1):
            obox(mb, x + ux * a * 1.75, y + uy * a * 1.75, 0.16, 0.16, 0.0, 3.5, 0)
            obox(col_p, x + ux * a * 1.75, y + uy * a * 1.75, 0.3, 0.3, 0.0, 3.5)
        board(mb, x, y, 3.3, 1.75, 3.4, 1, thick=0.10)
        obox(mb, x, y, 3.6, 0.16, 3.46, 3.56, 3)
        mb.build(C["Pedonal"])

    for k, (x, y) in enumerate(ODS["benches"]):
        mb = MB(f"ODS_Banco_{k:02d}", ["MAT_Madeira", "MAT_Metal"])
        obox(mb, x, y, 1.7, 0.5, 0.40, 0.48, 0)
        obox(mb, x + nx * 0.25, y + ny * 0.25, 1.7, 0.07, 0.48, 0.92, 0)
        for a in (-0.7, 0.7):
            obox(mb, x + ux * a, y + uy * a, 0.08, 0.46, 0.0, 0.40, 1)
        mb.build(C["Pedonal"])
        obox(col_p, x, y, 1.7, 0.6, 0.0, 0.92)

    # flamboyants: copa larga em vários "cachos" vermelhos e laranja com folhagem por baixo
    mb, G = geo("ODS_Flamboyants")
    rf = random.Random(17)
    for x, y in ODS["trees"]:
        h = rf.uniform(3.0, 3.6); a0 = rf.uniform(0, math.tau); r = rf.uniform(3.4, 4.2)
        G.seg_cyl((x, y, 0.0), (x + rf.uniform(-0.2, 0.2), y + rf.uniform(-0.2, 0.2), h + 0.4), 0.22, 0.14, 6, "MAT_Tronco")
        for k in range(3):
            b = a0 + k * math.tau / 3
            G.seg_cyl((x, y, h * 0.75), (x + math.cos(b) * r * 0.5, y + math.sin(b) * r * 0.5, h + 0.9), 0.1, 0.05, 5, "MAT_Tronco")
        G.blob(x, y, h + 0.6, r * 0.85, r * 0.85, 0.8, "MAT_Copa", ICO[1], rf.randrange(1 << 30), 0.12)
        for k in range(5):
            b = a0 + k * math.tau / 5
            d = r * (0.45 if k else 0.0)
            G.blob(x + math.cos(b) * d, y + math.sin(b) * d, h + 1.25 + rf.uniform(0, 0.4), r * 0.5, r * 0.5, 0.75,
                   "MAT_Flamboyant" if k % 2 == 0 else "MAT_Flamboyant_Claro", ICO[1], rf.randrange(1 << 30), 0.15)
        obox(col_p, x, y, 0.5, 0.5, 0.0, h)
    mb.build(C["Pedonal"])
    col_p.build(C["Collision"])

# ------------------------------------------------------------------ mobiliário smart
col_x = MB("COL_Tri_Mobiliario", ["MAT_Colisor"])
GX = Geo(col_x)
sidewalk = D["sidewalk"]
walk_in = sidewalk.buffer(-0.15)
props_chunks = {}


def props_geo(x, y):
    key = (int((x + HX) // CH), int((y + HY) // CH))
    if key not in props_chunks: props_chunks[key] = geo(f"Mobiliario_{key[0]}_{key[1]}")
    return props_chunks[key][1]


# --- candeeiros ao longo das estradas (ponto no lancil, poste 0,55 m dentro do passeio)
lamp_cands = []
for rp in polys(road):
    for r in rings(rp.simplify(0.3)):
        ls = LineString(r)
        L = ls.length
        s = 6.0
        while s < L - 2:
            q = ls.interpolate(s); q2 = ls.interpolate(min(L, s + 0.8))
            tx, ty = q2.x - q.x, q2.y - q.y
            tl = math.hypot(tx, ty) or 1
            tx, ty = tx / tl, ty / tl
            for sgn in (1, -1):
                nxx, nyy = -ty * sgn, tx * sgn
                p = Point(q.x + nxx * 0.6, q.y + nyy * 0.6)
                if walk_in.contains(p) and not road.contains(p):
                    lamp_cands.append((p, (q.x, q.y), (tx, ty), (nxx, nyy)))
                    break
            s += 4.0
rnd.shuffle(lamp_cands)
lamp_cands.sort(key=lambda c: 0)
lamps, bins = [], 0

# paragens primeiro (precisam de passeio largo e reto)
stops = []
for p, q, (tx, ty), (nxx, nyy) in lamp_cands:
    if len(stops) >= 4: break
    ctr = Point(q[0] + nxx * 1.75, q[1] + nyy * 1.75)
    foot = Polygon([(ctr.x + tx * a * 2.6 + nxx * b * 1.1, ctr.y + ty * a * 2.6 + nyy * b * 1.1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    if not walk_in.contains(foot) or not clear_of(ctr, 2.8): continue
    if any(ctr.distance(s) < 90 for s in stops): continue
    # paragem: v (esquerda de u) tem de apontar para fora da estrada
    ux_, uy_ = (tx, ty) if (-ty * nxx + tx * nyy) > 0 else (-tx, -ty)
    G = props_geo(ctr.x, ctr.y)
    city.bus_stop(G, ctr.x, ctr.y, ux_, uy_)
    vx, vy = -uy_, ux_
    for sgn in (-1, 1):
        colbox(GX, ctr.x + ux_ * sgn * 2.0 + vx * 0.68, ctr.y + uy_ * sgn * 2.0 + vy * 0.68, ux_, uy_, 0.2, 0.2, 0.0, 2.7)
    colbox(GX, ctr.x + vx * 0.76, ctr.y + vy * 0.76, ux_, uy_, 4.2, 0.1, 0.0, 2.4)
    colbox(GX, ctr.x + ux_ * 2.2, ctr.y + uy_ * 2.2, ux_, uy_, 0.15, 1.2, 0.0, 2.4)
    stops.append(ctr)
    placed.append((ctr, 3.2))

for p, q, (tx, ty), (nxx, nyy) in lamp_cands:
    if not clear_of(p, 0.4, tree_r=2.0): continue
    if any(p.distance(l) < 22 for l in lamps): continue
    G = props_geo(p.x, p.y)
    city.street_lamp(G, p.x, p.y, -nxx, -nyy)
    colbox(GX, p.x, p.y, 1, 0, 0.3, 0.3, 0.0, 3.0)
    lamps.append(p)
    placed.append((p, 0.6))
    if len(lamps) % 3 == 0:
        bp = Point(p.x + tx * 2.0 + nxx * 0.45, p.y + ty * 2.0 + nyy * 0.45)
        if walk_in.contains(bp.buffer(0.35)) and clear_of(bp, 0.9, tree_r=1.2):
            city.smart_bins(G, bp.x, bp.y, tx, ty)
            colbox(GX, bp.x, bp.y, tx, ty, 1.9, 0.6, 0.0, 1.1)
            placed.append((bp, 1.0))
            bins += 1

# --- carros e postos de carregamento nos lugares de estacionamento da planta
stripes = []
for ls in D["parking"]:
    if 4.2 <= ls.length <= 5.8:
        (ax, ay), (bx, by) = ls.coords[0], ls.coords[-1]
        L = ls.length
        stripes.append(((ax + bx) / 2, (ay + by) / 2, (bx - ax) / L, (by - ay) / L, (ax, ay), (bx, by)))
slots = []
for i, (mx, my, dx, dy, a, b) in enumerate(stripes):
    for j in range(i + 1, len(stripes)):
        mx2, my2, dx2, dy2, _, _ = stripes[j]
        if abs(dx * dy2 - dy * dx2) > 0.17: continue
        ex, ey = mx2 - mx, my2 - my
        perp = abs(-dy * ex + dx * ey); along = abs(dx * ex + dy * ey)
        if 2.1 <= perp <= 3.1 and along < 0.8:
            c = Point((mx + mx2) / 2, (my + my2) / 2)
            if all(c.distance(s[0]) > 1.2 for s in slots):
                slots.append((c, dx, dy, a, b))
n_cars = n_ev = 0
rc = random.Random(77)
for c, dx, dy, a, b in slots:
    if rc.random() > 0.55: continue
    if not road.buffer(0.3).contains(c.buffer(1.0)) or not clear_of(c, 2.2, tree_r=0.6): continue
    fx, fy = (dx, dy) if rc.random() < 0.5 else (-dx, -dy)
    G = props_geo(c.x, c.y)
    paint = city.CAR_PAINTS[rc.randrange(len(city.CAR_PAINTS))]
    city.car(G, c.x, c.y, fx, fy, paint, rc)
    colbox(GX, c.x, c.y, fx, fy, 4.1, 1.75, 0.0, 1.4)
    placed.append((c, 2.3))
    n_cars += 1
    if rc.random() < 0.3:
        # posto no topo do lugar virado para o passeio
        ends = [Point(c.x + dx * 2.75, c.y + dy * 2.75), Point(c.x - dx * 2.75, c.y - dy * 2.75)]
        e = min(ends, key=lambda p: sidewalk.distance(p))
        if sidewalk.buffer(0.6).contains(e) and clear_of(e, 0.3, tree_r=0.8):
            tx, ty = (c.x - e.x) / 2.75, (c.y - e.y) / 2.75
            city.ev_charger(G, e.x, e.y, tx, ty)
            colbox(GX, e.x, e.y, tx, ty, 0.3, 0.45, 0.0, 1.6)
            placed.append((e, 0.5))
            n_ev += 1

# --- estações de bicicletas partilhadas junto à ciclovia
stations = []
for cp in polys(cyc):
    ls = LineString(rings(cp)[0])
    s = 5.0
    while s < ls.length - 5 and len(stations) < 3:
        q = ls.interpolate(s); q2 = ls.interpolate(s + 1.0)
        tx, ty = q2.x - q.x, q2.y - q.y
        tl = math.hypot(tx, ty) or 1; tx, ty = tx / tl, ty / tl
        for sgn in (1, -1):
            nxx, nyy = -ty * sgn, tx * sgn
            ctr = Point(q.x + nxx * 1.4, q.y + nyy * 1.4)
            foot = Polygon([(ctr.x + tx * a * 3.4 + nxx * (b * 1.3 + 1.0), ctr.y + ty * a * 3.4 + nyy * (b * 1.3 + 1.0)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
            if walk_in.contains(foot) and clear_of(ctr, 3.0) and all(ctr.distance(o) > 70 for o in stations):
                ux_, uy_ = (tx, ty) if (-ty * nxx + tx * nyy) > 0 else (-tx, -ty)
                G = props_geo(ctr.x, ctr.y)
                city.bike_station(G, ctr.x, ctr.y, ux_, uy_)
                colbox(GX, ctr.x, ctr.y, ux_, uy_, 4.4, 0.3, 0.0, 0.9)
                colbox(GX, ctr.x + ux_ * 3.0, ctr.y + uy_ * 3.0, ux_, uy_, 1.0, 0.3, 0.0, 2.3)
                stations.append(ctr)
                placed.append((ctr, 3.4))
                break
        s += 6.0

# --- Praça Smart: palco coberto, telemóvel comunitário, luzes, palmeiras, bancos e totens
mb_p, G_p = geo("Praca_Smart")
avoid = [(h, 2.6) for h in hides] + [(Point(x, y), 1.0) for x, y in D["wps"]] + [(s_, 3.2) for s_ in spawns]
pstage, pextras, phides, _ = praca.build(G_p, GX, PC, PF, PZ, PR_BLOCK, random.Random(5), ICO[1], off=POFF, avoid=avoid)
mb_p.build(C["Props"])
spire_c = None
# --- drones de entrega a voar em círculo
for k, (cx, cy, z, R, spd) in enumerate(((0, 0, 27, 55, 9), (-98, 148, 21, 16, 14), (85, -85, 31, 35, 11))):
    mb, G = geo(f"GEN_Spin_Y{spd}_Drone_{k}")
    city.drone(G, cx, cy, z, R)
    mb.build(C["Animated"], origin=(cx, cy, z))

for mb, G in props_chunks.values(): mb.build(C["Props"])
col_x.build(C["Collision"])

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
for j, (x, y, z) in enumerate(phides):
    marker(f"GEM_Land_{len(D['hides']) + j:02d}", (x, y, z), C["GemGenerator"], 0.3, 'SINGLE_ARROW')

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
static = [o for n in ("Ground", "Buildings", "Trees", "Pedonal", "Props", "Animated", "Markers", "Collision") for o in C[n].all_objects]
export_fbx(os.path.join(fbx, "NosZona_Static.fbx"), static)
export_fbx(os.path.join(fbx, "NosZona_GemGenerator.fbx"), list(C["GemGenerator"].all_objects))


def tri_of(names):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for n in names for o in C[n].all_objects if o.type == 'MESH')


print("[NZ] triangulos: " + "  ".join(f"{n}={tri_of([n])}" for n in ("Ground", "Buildings", "Trees", "Pedonal", "Props", "Animated")) +
      f"  TOTAL={tri_of(['Ground', 'Buildings', 'Trees', 'Pedonal', 'Props', 'Animated'])}")
print(f"[NZ] edificios={len(D['buildings'])} janelas={extras['janelas']} montras={extras['montras']} varandas={extras['varandas']} "
      f"paineis={extras['paineis']} telhados_verdes={extras['telhados_verdes']} turbinas={len(extras['turbinas'])}")
print(f"[NZ] arvores={kinds} candeeiros={len(lamps)} ecopontos={bins} paragens={len(stops)} lugares={len(slots)} carros={n_cars} "
      f"postos_EV={n_ev} estacoes_bike={len(stations)} passadeiras={n_zebra} cruzamentos_ciclovia={n_bikecross} "
      f"escultura={'sim' if spire_c else 'nao'} objetos={len(static)}")
print("[NZ] paragens", [(round(s.x,1), round(s.y,1)) for s in stops], "bikes", [(round(s.x,1), round(s.y,1)) for s in stations])
print("[NZ] praca smart:", pextras)
if spire_c is not None: print(f"[NZ] escultura em ({spire_c.x:.1f},{spire_c.y:.1f}); esconderijo mais perto a {near_hide:.1f} m")

# ------------------------------------------------------------------ materiais para o Unity (NosZonaMaterials.g.cs)
def cs_color(c): return f"new Color({c[0]:.3f}f, {c[1]:.3f}f, {c[2]:.3f}f)"


lines = []
for n, (c, tex, outline, emi, topl) in ALL_MATS.items():
    texs = f'"{tex}"' if tex else "null"
    lines.append(f'            new GemMapMat("{n}", {texs}, {cs_color(c)}, {"true" if outline else "false"}, '
                 f'{cs_color(emi) if emi else "default"}, {topl:.2f}f),')
cs = ("// Gerado por Tools/Blender/NosZona/nz_build.py — não editar à mão.\n"
      "using UnityEngine;\n\nnamespace FPSLAN.EditorTools\n{\n    public static class NosZonaMaterials\n    {\n"
      "        public static readonly GemMapMat[] All =\n        {\n" + "\n".join(lines) + "\n        };\n    }\n}\n")
open(CS_OUT, "w", encoding="utf-8").write(cs)
print("[NZ] materiais:", len(ALL_MATS), "->", CS_OUT)

# ------------------------------------------------------------------ .blend e pré-visualização (opcional)
for o in [bpy.data.objects[n] for n in [x.name for x in C["Collision"].all_objects]]: o.hide_render = True
if RENDER:
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 16
    sc.cycles.use_denoising = False
    sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 675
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
    cam.location = (-150, -330, 230); cam.data.lens = 30
    cam.rotation_euler = (Vector((0, -10, 0)) - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, "preview_aerea.png")
    bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "NosZona.blend"), check_existing=False, copy=False)
print("[NZ] fim", flush=True)
