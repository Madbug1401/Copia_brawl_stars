"""Barcos de pesca da Bahia, mais detalhados, para o fundo das cutscenes da Cidade Velha.
Executar: blender --background --python make_boat.py -- <saveiro.fbx> <pesqueiro.fbx> <saida.blend>
Gera dois modelos: 'Saveiro' (barco à vela baiano) e 'Pesqueiro' (barco de pesca a motor).
Eixos: proa em +X, Y para cima, ~8.5 m. Materiais por nome (o Unity aplica as cores por barco):
Boat_Hull, Boat_Dark (pintura do fundo / acessórios), Boat_Stripe (faixa branca), Boat_Deck (madeira), Boat_Sail, Boat_Sail2 (painéis), Boat_Accent (boias/detalhes), Boat_Glass.
"""
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out_sav = argv[0] if len(argv) > 0 else "Saveiro.fbx"
out_pes = argv[1] if len(argv) > 1 else "Pesqueiro.fbx"
out_blend = argv[2] if len(argv) > 2 else "Barcos.blend"
bpy.ops.wm.read_factory_settings(use_empty=True)

NAMES = ["Boat_Hull", "Boat_Dark", "Boat_Stripe", "Boat_Deck", "Boat_Sail", "Boat_Sail2", "Boat_Accent", "Boat_Glass"]
COLS = [(0.85, 0.26, 0.22), (0.12, 0.10, 0.13), (0.96, 0.94, 0.88), (0.62, 0.45, 0.28), (0.97, 0.92, 0.80), (0.90, 0.85, 0.72), (1.0, 0.55, 0.15), (0.45, 0.7, 0.85)]
HULL, DARK, STRIPE, DECK, SAIL, SAIL2, ACCENT, GLASS = range(8)
MATS = []
for n, c in zip(NAMES, COLS):
    m = bpy.data.materials.new(n); m.diffuse_color = (*c, 1); MATS.append(m)

DY_C = 0.20


class B:
    def __init__(self):
        self.bm = bmesh.new()

    def face(self, vs, mi, smooth=False):
        try:
            f = self.bm.faces.new(vs); f.material_index = mi; f.smooth = smooth; return f
        except ValueError:
            return None

    def box(self, c, size, mi, rot_z=0.0):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        for v in res["verts"]:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        if rot_z:
            bmesh.ops.rotate(self.bm, verts=res["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(rot_z, 3, "Y"))
        for v in res["verts"]:
            v.co += Vector(c)
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mi

    def cyl(self, p0, p1, r0, r1, mi, segs=8):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=d.length)
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        mid = (p0 + p1) / 2
        for v in res["verts"]:
            v.co = q @ v.co + mid
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mi
            f.smooth = True

    def sphere(self, c, r, mi, segs=8):
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=segs // 2 + 1, radius=r)
        for v in res["verts"]:
            v.co += Vector(c)
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mi
            f.smooth = True

    def sail(self, A, Bp, C, mi_a, mi_b, amp, N=8):
        A, Bp, C = Vector(A), Vector(Bp), Vector(C)
        grid = {}
        for i in range(N + 1):
            for j in range(N + 1 - i):
                a, b = i / N, j / N
                p = A + (Bp - A) * a + (C - A) * b
                p.z += amp * 27.0 * (1 - a - b) * a * b
                grid[(i, j)] = self.bm.verts.new(p)
        for i in range(N):
            for j in range(N - i):
                mi = mi_a if (i + j) % 2 == 0 else mi_b
                tri = [grid[(i, j)], grid[(i + 1, j)], grid[(i, j + 1)]]
                self.face(tri, mi); self.face(tri[::-1], mi)
                if (i + 1, j + 1) in grid:
                    q = [grid[(i + 1, j)], grid[(i + 1, j + 1)], grid[(i, j + 1)]]
                    self.face(q, mi); self.face(q[::-1], mi)

    def build(self, name):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        mesh = bpy.data.meshes.new(name); self.bm.to_mesh(mesh); self.bm.free()
        obj = bpy.data.objects.new(name, mesh); bpy.context.collection.objects.link(obj)
        for m in MATS: obj.data.materials.append(m)
        return obj


def hull(b, L=4.2, ST=28, M=14, beam=1.25):
    def W(u):
        if u >= 0:
            return beam * (1.0 - u ** 2.3) ** 0.78
        return 0.52 + (beam - 0.52) * (1.0 - (-u) ** 2.6) ** 0.75
    def keel(u): return 0.30 * max(u, 0) ** 2.6 + 0.16 * max(-u, 0) ** 3
    def gun(u): return 1.05 + 0.20 * (u * u) * (0.6 if u < 0 else 1.0) + 0.55 * max(u, 0) ** 3
    grid = {}
    us = [(-1.0 + 1.985 * i / (ST - 1)) for i in range(ST)]
    for i, u in enumerate(us):
        for j in range(M + 1):
            s = j / M
            y = keel(u) + (gun(u) - keel(u)) * s
            z = W(u) * (math.sin(s * math.pi / 2) ** 0.75) * (1.0 + 0.10 * s)
            if j % 2 == 1 and 1 < j < M - 1:
                z *= 0.992          # fiadas: sulcos entre tábuas
            for side in (-1, 1):
                grid[(i, j, side)] = b.bm.verts.new((u * L, y, z * side))
    for i in range(ST - 1):
        for j in range(M):
            mi = DARK if j < 2 else (STRIPE if M - 4 <= j < M - 1 else (DECK if j == M - 1 else HULL))
            for side in (1, -1):
                a, bb, c, d = grid[(i, j, side)], grid[(i + 1, j, side)], grid[(i + 1, j + 1, side)], grid[(i, j + 1, side)]
                b.face([a, bb, c, d] if side == 1 else [d, c, bb, a], mi, smooth=True)
    for j in range(M):   # espelho de popa
        mi = DARK if j < 2 else (STRIPE if M - 4 <= j < M - 1 else HULL)
        b.face([grid[(0, j, 1)], grid[(0, j, -1)], grid[(0, j + 1, -1)], grid[(0, j + 1, 1)]], mi)
    deck = {}
    PL = 7
    for i, u in enumerate(us):
        top_z = W(u) * 0.90
        for p in range(PL + 1):
            z = -top_z + 2 * top_z * p / PL
            deck[(i, p)] = b.bm.verts.new((u * L, gun(u) - DY_C, z))
    for i in range(ST - 1):
        for p in range(PL):
            b.face([deck[(i, p)], deck[(i, p + 1)], deck[(i + 1, p + 1)], deck[(i + 1, p)]][::-1], DECK)
        for side, p in ((1, PL), (-1, 0)):
            g0, g1 = grid[(i, M, side)], grid[(i + 1, M, side)]
            d0, d1 = deck[(i, p)], deck[(i + 1, p)]
            b.face([g0, g1, d1, d0] if side == 1 else [d0, d1, g1, g0], HULL)
    return us, W, gun, keel, L


def details_common(b, W, gun, L):
    for u in (-0.55, 0.0, 0.62):
        for side in (-1, 1):
            b.cyl((u * L, gun(u) - 0.12, side * W(u) * 0.8), (u * L, gun(u) + 0.10, side * W(u) * 0.8), 0.05, 0.05, DARK)
    b.cyl((0.96 * L, gun(0.96) - 0.1, 0), (0.96 * L, gun(0.96) + 0.12, 0), 0.06, 0.06, DARK)
    b.box((-L - 0.12, 0.55, 0), (0.07, 0.95, 0.30), DARK)                                     # leme
    b.cyl((-L - 0.05, 1.05, 0), (-L + 0.9, 1.25, 0), 0.025, 0.025, DARK)                    # cana
    for u in (-0.4, 0.15):                                                                     # defensas
        for side in (-1, 1):
            b.sphere((u * L, gun(u) - 0.55, side * (W(u) * 1.09)), 0.17, DARK, segs=8)
    for u, side in ((-0.2, 1), (0.35, -1), (-0.65, -1)):                                       # boias
        b.sphere((u * L, gun(u) + 0.02, side * W(u) * 0.92), 0.14, ACCENT, segs=8)
    for k, (x, z) in enumerate(((-0.3, 0.45), (0.3, -0.5), (0.55, 0.42))):                    # caixas de peixe
        b.box((x * L * 0.5, gun(x * 0.5) - DY_C + 0.14, z * 0.8), (0.55, 0.28, 0.40), ACCENT if k == 1 else DECK, rot_z=0.1 * k)
    b.cyl((0.82 * L, gun(0.82) - 0.1, 0.30), (0.82 * L, gun(0.82) + 0.2, 0.30), 0.03, 0.03, DARK)   # âncora
    b.box((0.82 * L, gun(0.82) + 0.20, 0.30), (0.20, 0.03, 0.03), DARK)


def saveiro():
    b = B()
    us, W, gun, keel, L = hull(b)
    details_common(b, W, gun, L)
    MX = 0.8
    deckY = gun(0.19) - DY_C
    b.cyl((MX, deckY, 0), (MX, 6.6, 0), 0.10, 0.045, DECK, segs=10)
    b.cyl((MX, 2.1, 0), (-3.7, 2.15, 0), 0.05, 0.04, DECK)
    b.cyl((MX, 6.4, 0), (4.9, deckY + 0.5, 0), 0.02, 0.02, DARK, segs=6)
    b.cyl((MX, 6.5, 0.0), (-3.2, 2.2, 0), 0.025, 0.025, DARK, segs=6)
    for side in (-1, 1):
        for k, h in enumerate((4.6, 5.6)):
            b.cyl((MX, h, 0), (MX - 0.5 + 0.6 * k, deckY + 0.3, side * 1.05), 0.012, 0.012, DARK, segs=4)
    b.sail((MX + 0.02, 2.25, 0.07), (MX + 0.02, 6.35, 0.07), (-3.55, 2.3, 0.07), SAIL, SAIL2, 0.35, N=9)
    b.sail((MX + 0.12, 6.0, -0.06), (4.7, deckY + 0.75, -0.06), (MX + 0.12, deckY + 0.55, -0.06), SAIL, SAIL2, -0.22, N=7)
    cx = -1.9
    b.box((cx, deckY + 0.40, 0), (1.55, 0.80, 1.35), HULL)
    b.box((cx, deckY + 0.84, 0), (1.70, 0.10, 1.50), DECK)
    for side in (-1, 1):
        b.box((cx + 0.15, deckY + 0.46, side * 0.69), (0.36, 0.28, 0.03), GLASS)
        b.box((cx - 0.42, deckY + 0.46, side * 0.69), (0.36, 0.28, 0.03), GLASS)
    b.box((cx + 0.8, deckY + 0.36, 0), (0.05, 0.62, 0.50), DARK)
    b.sphere((MX, 6.7, 0), 0.07, ACCENT, segs=6)
    return b.build("Saveiro")


def pesqueiro():
    b = B()
    us, W, gun, keel, L = hull(b, L=4.0, beam=1.35)
    details_common(b, W, gun, L)
    deckY = gun(0.2) - DY_C
    cx = 0.9
    b.box((cx, deckY + 0.75, 0), (1.9, 1.5, 1.75), STRIPE)
    b.box((cx, deckY + 1.55, 0), (2.1, 0.12, 1.95), DARK)
    for side in (-1, 1):
        for k in (-0.5, 0.35):
            b.box((cx + k, deckY + 0.95, side * 0.89), (0.5, 0.42, 0.04), GLASS)
    b.box((cx + 0.97, deckY + 0.95, 0), (0.04, 0.45, 1.3), GLASS)
    b.box((cx - 0.97, deckY + 0.55, 0), (0.05, 0.9, 0.55), DARK)
    b.cyl((cx - 0.2, deckY + 1.6, 0), (cx - 0.2, deckY + 3.1, 0), 0.05, 0.03, DARK, segs=6)
    b.box((cx - 0.2, deckY + 3.1, 0), (0.55, 0.05, 0.10), DARK)
    b.sphere((cx - 0.2, deckY + 3.25, 0), 0.07, ACCENT, segs=6)
    b.cyl((-1.7, deckY, 0), (-1.7, deckY + 2.2, 0), 0.06, 0.04, DARK, segs=6)
    b.cyl((-1.7, deckY + 2.2, 0), (-3.2, deckY + 1.2, 0), 0.03, 0.03, DARK, segs=6)
    for k in range(5):
        b.sphere((-2.2 - 0.2 * k, deckY + 0.14, 0.3 * (k % 2) - 0.15), 0.13, ACCENT, segs=6)
    b.box((-4.0 - 0.25, 0.55, 0), (0.35, 0.55, 0.40), DARK)
    b.cyl((-4.0 - 0.25, 0.25, 0), (-4.0 - 0.25, -0.25, 0), 0.04, 0.04, DARK, segs=6)
    return b.build("Pesqueiro")


def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False, path_mode="COPY", mesh_smooth_type="FACE")


s = saveiro()
p = pesqueiro()
p.location = (0, 0, 20)
bpy.ops.wm.save_as_mainfile(filepath=out_blend)
p.location = (0, 0, 0)
export(s, out_sav)
export(p, out_pes)
print("BOATS_OK", len(s.data.polygons), len(p.data.polygons))
