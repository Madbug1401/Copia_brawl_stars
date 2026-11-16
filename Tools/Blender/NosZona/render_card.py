import bpy, math
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath="out/NosZona.blend")
sc = bpy.context.scene
for o in bpy.data.objects:
    if o.name.startswith("COL_"): o.hide_render = True
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 96; sc.cycles.use_denoising = False
sc.render.resolution_x, sc.render.resolution_y = 960, 720
sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 90
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.5, 0.72, 0.98, 1); bg.inputs[1].default_value = 0.45
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
sun.data.energy = 1.7; sun.data.color = (1.0, 0.86, 0.68); sun.data.angle = math.radians(2)
sun.rotation_euler = (math.radians(55), 0, math.radians(-140)); sc.collection.objects.link(sun)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); cam.data.clip_end = 3000; cam.data.lens = 34
sc.collection.objects.link(cam); sc.camera = cam
pos, target = Vector((100, -110, 150)), Vector((-28, 42, 0))
cam.location = pos; cam.rotation_euler = (target - pos).to_track_quat('-Z', 'Y').to_euler()
sc.render.filepath = "out/map_noszona.jpg"
bpy.ops.render.render(write_still=True)
