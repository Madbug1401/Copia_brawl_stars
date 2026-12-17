"""Bote de remos baiano (clinker, pintado à mão) para as praias da Cidade Velha.
Executar: blender --background --python make_bote.py -- <Bote.fbx> <Bote.blend>
Proa em +X, Y para cima, ~5.4 m. Materiais por nome (o Unity define a cor do casco por bote):
Boat_Hull (pintura), Boat_Stripe (friso/borda), Boat_Deck (madeira), Boat_Dark (ferragens/sombra), Boat_Sail (corda), Boat_Accent (lanterna/boia), Boat_Glass.
"""
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out_fbx = argv[0] if len(argv) > 0 else "Bote.fbx"
out_blend = argv[1] if len(argv) > 1 else "Bote.blend"
bpy.ops.wm.read_factory_settings(use_empty=True)

NAMES = ["Boat_Hull", "Boat_Dark", "Boat_Stripe", "Boat_Deck", "Boat_Sail", "Boat_Sail2", "Boat_Accent", "Boat_Glass"]
COLS = [(0.2, 0.55, 0.8), (0.12, 0.10, 0.13), (0.96, 0.94, 0.88), (0.62, 0.45, 0.28), (0.9, 0.84, 0.68), (0.9, 0.85, 0.72), (1.0, 0.6, 0.2), (0.6, 0.8, 0.9)]
HULL, DARK, STRIPE, DECK, ROPE, _S2, ACCENT, GLASS = range(8)
MATS = []
for n, c in zip(NAMES, COLS):
    m = bpy.data.materials.new(n); m.diffuse_color = (*c, 1); MATS.append(m)

bm = bmesh.new()


def face(vs, mi, smooth=False):
    try:
        f = bm.faces.new(vs); f.material_index = mi; f.smooth = smooth; return f
    except ValueError:
        return None


def box(c, size, mi, ry=0.0, rz=0.0):
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res["verts"]:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if ry:
        bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(ry, 3, "Y"))
    if rz:
        bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(rz, 3, "Z"))
    for v in res["verts"]:
        v.co += Vector(c)
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mi


def cyl(p0, p1, r0, r1, mi, segs=8):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    mid = (p0 + p1) / 2
    for v in res["verts"]:
        v.co = q @ v.co + mid
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mi; f.smooth = True


def sphere(c, r, mi, segs=8, sq=(1, 1, 1)):
    res = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=segs // 2 + 1, radius=r)
    for v in res["verts"]:
        v.co = Vector((v.co.x * sq[0], v.co.y * sq[1], v.co.z * sq[2])) + Vector(c)
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mi; f.smooth = True


def torus_ring(c, R, r, mi, axis="Y", n=14, m=6):
    verts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        ring = []
        for j in range(m):
            b = 2 * math.pi * j / m
            x, y = (R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a)
            z = r * math.sin(b)
            p = Vector((x, z, y)) if axis == "Y" else Vector((x, y, z))
            ring.append(bm.verts.new(p + Vector(c)))
        verts.append(ring)
    for i in range(n):
        for j in range(m):
            face([verts[i][j], verts[(i + 1) % n][j], verts[(i + 1) % n][(j + 1) % m], verts[i][(j + 1) % m]], mi, True)


L = 2.7          # meio comprimento
ST = 30
P = 5            # tábuas por bordo
BEAM = 0.98


def W(u):
    return (0.34 + (BEAM - 0.34) * (1.0 - (-u) ** 2.4) ** 0.8) if u < 0 else BEAM * (1.0 - u ** 2.2) ** 0.8
def keel(u): return 0.18 * max(u, 0) ** 2.0 + 0.06 * max(-u, 0) ** 2
def gun(u): return 0.66 + 0.10 * u * u * (0.5 if u < 0 else 1.0) + 0.42 * max(u, 0) ** 3.5


def prof(s):  # secção em U arredondada
    return math.sin(s * math.pi / 2) ** 0.7


us = [-1.0 + 1.99 * i / (ST - 1) for i in range(ST)]
# casco exterior em tábuas sobrepostas (clinker)
for k in range(P):
    s0, s1 = k / P, (k + 1) / P
    mi = HULL
    rows = {}
    for i, u in enumerate(us):
        for e, s in enumerate((s0, s1)):
            y = keel(u) + (gun(u) - keel(u)) * s
            z = W(u) * prof(s) * (1.0 + 0.10 * s)
            z *= 1.028 if e == 0 else 1.0          # aresta inferior sobressai: sobreposição
            for side in (-1, 1):
                rows[(i, e, side)] = bm.verts.new((u * L, y, z * side))
    for i in range(ST - 1):
        for side in (1, -1):
            a, b2, c, d = rows[(i, 0, side)], rows[(i + 1, 0, side)], rows[(i + 1, 1, side)], rows[(i, 1, side)]
            face([a, b2, c, d] if side == 1 else [d, c, b2, a], DARK if k == 0 else HULL, True)
    # espelho de popa (primeira estação)
    face([rows[(0, 0, 1)], rows[(0, 0, -1)], rows[(0, 1, -1)], rows[(0, 1, 1)]], HULL)
# friso/borda superior (gunwale): tira por cima, exterior -> interior
IN = 0.07
tops = {}
for i, u in enumerate(us):
    y = gun(u)
    zo = W(u) * prof(1.0) * 1.10
    for side in (-1, 1):
        tops[(i, 0, side)] = bm.verts.new((u * L, y, zo * side))
        tops[(i, 1, side)] = bm.verts.new((u * L, y + 0.012, (zo - IN) * side))
for i in range(ST - 1):
    for side in (1, -1):
        a, b2, c, d = tops[(i, 0, side)], tops[(i + 1, 0, side)], tops[(i + 1, 1, side)], tops[(i, 1, side)]
        face([a, b2, c, d] if side == 1 else [d, c, b2, a], STRIPE, True)
# interior em madeira clara
inner = {}
for i, u in enumerate(us):
    for e, s in enumerate((0.0, 0.5, 1.0)):
        y = keel(u) + 0.05 + (gun(u) - keel(u) - 0.05) * s
        z = max(0.02, W(u) * prof(s) * (1.0 + 0.10 * s) * 1.10 - IN - 0.02)
        for side in (-1, 1):
            inner[(i, e, side)] = bm.verts.new((u * L, y, z * side))
for i in range(ST - 1):
    for e in range(2):
        for side in (1, -1):
            a, b2, c, d = inner[(i, e, side)], inner[(i + 1, e, side)], inner[(i + 1, e + 1, side)], inner[(i, e + 1, side)]
            face([d, c, b2, a] if side == 1 else [a, b2, c, d], DECK, True)
    # ligação borda interior -> interior
    for side in (1, -1):
        a, b2 = tops[(i, 1, side)], tops[(i + 1, 1, side)]
        c, d = inner[(i + 1, 2, side)], inner[(i, 2, side)]
        face([a, b2, c, d] if side == 1 else [d, c, b2, a], DECK)
# proa: remate e cabeça de proa
box((L * 0.985, gun(0.985) + 0.05, 0), (0.18, 0.34, 0.07), STRIPE)
torus_ring((L * 0.99, gun(0.99) - 0.04, 0.0), 0.075, 0.022, DARK, axis="Y", n=12, m=5)   # argola da proa
# bancos (travessas) e quartéis
for u, h in ((-0.42, 0.34), (0.02, 0.36), (0.44, 0.38)):
    sh = (h - keel(u)) / (gun(u) - keel(u))
    hw = W(u) * prof(max(0.05, sh)) * 1.10 - IN - 0.03     # meia-largura interior nessa altura
    box((u * L, h, 0), (0.30, 0.055, 2 * hw), DECK)
    for side in (-1, 1):
        box((u * L, h - 0.075, side * (hw - 0.05)), (0.18, 0.10, 0.05), DECK)   # cunhas de apoio, por dentro do casco
# tabuado do fundo
for u in (-0.75, -0.25, 0.25, 0.7):
    box((u * L, keel(u) + 0.08, 0), (0.45, 0.02, W(u) * 1.2), DECK)
# toletes e remos (um a bordo, outro repousado)
for u, side in ((-0.2, 1), (-0.2, -1), (0.25, 1), (0.25, -1)):
    cyl((u * L, gun(u) + 0.0, side * W(u) * 1.07), (u * L, gun(u) + 0.14, side * W(u) * 1.07), 0.02, 0.016, DARK, segs=6)
cyl((-0.25 * L, 0.72, 0.0), (0.0, 0.58, 1.75), 0.022, 0.022, DECK, segs=6)    # remo para fora, estibordo
box((0.0, 0.58, 1.95), (0.55, 0.012, 0.16), STRIPE)
cyl((0.30 * L, 0.55, 0.0), (0.04 * L, 0.55, -1.7), 0.022, 0.022, DECK, segs=6)
box((0.04 * L - 0.05, 0.55, -1.9), (0.16, 0.012, 0.5), STRIPE)
# cabo enrolado e cunho à proa, lanterna de popa, cesto de pesca, rede
torus_ring((L * 0.70, 0.34, 0.0), 0.15, 0.028, ROPE, axis="Y", n=14, m=5)
torus_ring((L * 0.70, 0.37, 0.0), 0.12, 0.028, ROPE, axis="Y", n=14, m=5)
cyl((L * 0.70, 0.30, 0.0), (L * 0.92, gun(0.92) - 0.02, 0.0), 0.018, 0.018, ROPE, segs=5)
sphere((-L * 0.86, 0.50, 0.0), 0.055, ACCENT, segs=8)
box((-L * 0.86, 0.43, 0.0), (0.12, 0.035, 0.12), DARK)
cyl((-L * 0.86, 0.45, 0.0), (-L * 0.86, 0.58, 0.0), 0.035, 0.035, GLASS, segs=8)
sphere((-L * 0.55, 0.30, -0.35), 0.17, DECK, segs=10, sq=(1.0, 0.8, 1.0))                       # cesto
sphere((-L * 0.30, 0.19, 0.26), 0.20, ROPE, segs=8, sq=(1.6, 0.4, 1.2))                         # rede
# leme de popa (remo de popa) e friso pintado
box((-L - 0.05, 0.38, 0), (0.05, 0.26, 0.30), DARK)
# boias presas ao costado
sphere((0.1 * L, gun(0.1) - 0.1, W(0.1) * 1.18), 0.09, ACCENT, segs=8)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
mesh = bpy.data.meshes.new("Bote"); bm.to_mesh(mesh); bm.free()
obj = bpy.data.objects.new("Bote", mesh); bpy.context.collection.objects.link(obj)
for m in MATS: obj.data.materials.append(m)
bpy.context.view_layer.objects.active = obj; obj.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=out_blend)
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", add_leaf_bones=False, path_mode="COPY", mesh_smooth_type="FACE")
print("BOTE_OK", len(mesh.polygons))
