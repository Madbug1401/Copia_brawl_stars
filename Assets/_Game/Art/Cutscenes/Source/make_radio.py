"""Rádio de campo da Lince (C1). Executar: blender --background --python make_radio.py -- <saida.fbx> <saida.blend>
Convenção do modelo: X = largura, Y = altura, Z = espessura; o ecrã e os botões estão em -Z (face frontal).
Materiais (por nome): Radio_Body, Radio_Screen, Radio_Dark, Radio_Accent. O Unity atribui os materiais toon por nome.
"""
import bpy, bmesh, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out_fbx = argv[0] if len(argv) > 0 else "Radio.fbx"
out_blend = argv[1] if len(argv) > 1 else "Radio.blend"

bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, color):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1)
    m.diffuse_color = (*color, 1)
    return m

M_BODY = mat("Radio_Body", (0.16, 0.17, 0.30))
M_SCREEN = mat("Radio_Screen", (0.45, 0.95, 1.0))
M_DARK = mat("Radio_Dark", (0.06, 0.06, 0.10))
M_ACCENT = mat("Radio_Accent", (1.0, 0.62, 0.22))
mats = [M_BODY, M_SCREEN, M_DARK, M_ACCENT]

bm = bmesh.new()

def box(center, size, mi, bevel=0.0):
    sx, sy, sz = size
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    for v in verts:
        v.co.x = v.co.x * sx + center[0]
        v.co.y = v.co.y * sy + center[1]
        v.co.z = v.co.z * sz + center[2]
    faces = {f for v in verts for f in v.link_faces}
    for f in faces:
        f.material_index = mi
    if bevel > 0:
        edges = {e for v in verts for e in v.link_edges}
        r = bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=2, affect="EDGES")
        for f in r["faces"]:
            f.material_index = mi
    return verts

def cyl(center, radius, depth, mi, axis="Y", segs=12):
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=radius, depth=depth)
    verts = res["verts"]
    for v in verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        if axis == "Y":
            v.co = Vector((x, z, -y))  # eixo do cone (Z) -> Y
        elif axis == "Z":
            v.co = Vector((x, y, z))
        v.co += Vector(center)
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mi
    return verts

# walkie-talkie vertical (0.058 x 0.105 x 0.032 m), origem no centro do corpo
box((0, 0, 0), (0.058, 0.105, 0.032), 0, bevel=0.006)
# ecrã na parte de cima da frente (-Z) + moldura
box((0, 0.024, -0.0165), (0.040, 0.026, 0.004), 1)
box((0, 0.024, -0.0155), (0.046, 0.032, 0.003), 2)
# grelha do altifalante: ranhuras horizontais
for i in range(5):
    box((0, -0.006 - i * 0.0085, -0.0163), (0.036, 0.0032, 0.003), 2)
# botão PTT (laranja) na lateral esquerda + botões pequenos
box((-0.0305, 0.008, 0), (0.004, 0.026, 0.014), 3, bevel=0.0012)
box((-0.0300, -0.018, 0), (0.003, 0.010, 0.010), 2)
# knob e antena no topo
cyl((-0.012, 0.0525 + 0.006, 0.0), 0.0065, 0.012, 3, axis="Y")
cyl((0.016, 0.0525 + 0.045, 0.0), 0.0045, 0.09, 2, axis="Y", segs=10)
cyl((0.016, 0.0525 + 0.092, 0.0), 0.0055, 0.008, 3, axis="Y", segs=10)
# clip traseiro e base
box((0, 0.012, 0.0185), (0.026, 0.050, 0.005), 2, bevel=0.0015)
box((0, -0.054, 0), (0.054, 0.006, 0.030), 2, bevel=0.002)

mesh = bpy.data.meshes.new("Radio")
bm.to_mesh(mesh)
bm.free()
obj = bpy.data.objects.new("Radio", mesh)
bpy.context.collection.objects.link(obj)
for m in mats:
    obj.data.materials.append(m)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.shade_smooth()

bpy.ops.wm.save_as_mainfile(filepath=out_blend)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", add_leaf_bones=False,
    path_mode="COPY", embed_textures=False)
print("RADIO_OK", len(mesh.polygons), "faces")
