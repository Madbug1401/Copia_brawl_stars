"""Inspeciona rigs de personagens: blender --background --python inspect_rig.py -- <fbx> <saida.txt>"""
import bpy, sys
argv = sys.argv[sys.argv.index("--") + 1:]
fbx, out = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
lines = []
for o in bpy.data.objects:
    if o.type == "ARMATURE":
        lines.append("ARMATURE %s bones=%d" % (o.name, len(o.data.bones)))
        for b in o.data.bones:
            lines.append("  bone %s parent=%s" % (b.name, b.parent.name if b.parent else "-"))
    elif o.type == "MESH":
        sk = o.data.shape_keys
        lines.append("MESH %s verts=%d shapekeys=%s mods=%s" % (o.name, len(o.data.vertices), [k.name for k in sk.key_blocks] if sk else None, [m.type for m in o.modifiers]))
lines.append("ACTIONS %s" % [a.name for a in bpy.data.actions])
open(out, "w", encoding="utf-8").write("\n".join(lines))
print("INSPECT_OK")
