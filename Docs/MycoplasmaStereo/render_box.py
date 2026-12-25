"""Renders the empty mixed reality box the Mycoplasma cell turns in, once for each eye.

Run in Blender without its window (it builds its own scene and saves nothing):
  Blender -b --factory-startup -P render_box.py -- OUT_DIR [SAMPLES]

The box looks like the Tunnel's MR box (Assets/Tunnel/Editor/ContainerBuilder.cs): dark slate-grey walls inside,
light metal rods along every edge with balls at the corners, and an open window set into a blue-grey tunnel wall.
The cell is not in this scene: make_stereo.py lays the movie's frames between the two layers rendered here.

Units are the cell's radius on screen in the movie (its silhouette, surface proteins included) = 1. The movie's
camera was 3.72 of these from the cell's centre (measured from the full 360 degree turn; see README.md), so the two
eyes here sit at that distance, turned the same small angle either way about the cell as the movie's frames are
apart, and aimed at the cell's centre, as the movie's camera was.

For each eye it writes three layers, transparent where they have nothing: back_L.png (everything behind the cell:
walls, floor, ceiling, back and side rods), front_L.png (the window's rods) and wall_L.png (the tunnel wall around
the window, left out of the see-through version); the same for R; and box.json with where the cell's
centre falls in each eye's picture and how many pixels one unit is at the cell's distance.
"""
import json, math, os, sys
import bpy
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0] if ARGS else "."
SAMPLES = int(ARGS[1]) if len(ARGS) > 1 else 256  # fewer for a quick look
os.makedirs(OUT, exist_ok=True)

SIZE = 1920               # each eye's picture is SIZE x SIZE
CAM_DIST = 3.72           # the movie camera's distance from the cell's centre
HALF_ANGLE = 2.88         # each eye's turn about the cell (degrees): half the movie's 6, times cos(camera height 16)
HALF_FOV = 31.0           # half the field of view (degrees): the window and some tunnel wall around it
BOX = 1.15                # half the box's inside size; the cell (radius 1) has a little room all round
ROD = 0.022               # edge rod radius
BALL = 0.04               # corner ball radius


def srgb(c):
    """Unity colours are sRGB; Blender's are linear."""
    return tuple(((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c) + (1.0,)


def principled(name, color, metallic=0.0, roughness=0.5):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = srgb(color)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    return m, b


scene = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

try:
    scene.render.engine = "CYCLES"
except TypeError:
    pass
scene.cycles.samples = SAMPLES
# The Mac's GPU (Metal) when Blender finds one; otherwise the CPU.
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = True
    scene.cycles.device = "GPU"
except Exception as e:
    print("[Mycoplasma] rendering on the CPU:", e)
scene.cycles.use_denoising = True
scene.render.resolution_x = scene.render.resolution_y = SIZE
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"

world = bpy.data.worlds.new("World")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = srgb((0.55, 0.58, 0.62))
bg.inputs["Strength"].default_value = 0.6

# Materials, as ContainerBuilder sets them.
wall_mat, _ = principled("ContainerMRWall", (0.2, 0.22, 0.27), 0.0, 0.85)
edge_mat, _ = principled("ContainerEdge", (0.78, 0.82, 0.88), 0.5, 0.3)
tunnel_mat, tb = principled("TunnelWall", (0.42, 0.47, 0.55), 0.0, 0.9)
# A concrete-like speckle on the tunnel wall.
nt = tunnel_mat.node_tree
noise = nt.nodes.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value = 160.0
noise.inputs["Detail"].default_value = 12.0
ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.35
ramp.color_ramp.elements[0].color = srgb((0.33, 0.37, 0.44))
ramp.color_ramp.elements[1].position = 0.7
ramp.color_ramp.elements[1].color = srgb((0.52, 0.57, 0.65))
nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], tb.inputs["Base Color"])

back_coll = bpy.data.collections.new("Back")
front_coll = bpy.data.collections.new("Front")
wall_coll = bpy.data.collections.new("Wall")
scene.collection.children.link(back_coll)
scene.collection.children.link(front_coll)
scene.collection.children.link(wall_coll)


def add(obj, coll, mat):
    coll.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def quad(name, verts, coll, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], [list(range(len(verts)))])
    return add(bpy.data.objects.new(name, me), coll, mat)


# Blender axes: the camera looks along +Y at the cell at the origin; Z is up. The window is the face at y = -BOX.
B = BOX
quad("Back wall", [(-B, B, -B), (B, B, -B), (B, B, B), (-B, B, B)], back_coll, wall_mat)
quad("Floor", [(-B, -B, -B), (B, -B, -B), (B, B, -B), (-B, B, -B)], back_coll, wall_mat)
quad("Ceiling", [(-B, -B, B), (-B, B, B), (B, B, B), (B, -B, B)], back_coll, wall_mat)
quad("Left wall", [(-B, -B, -B), (-B, B, -B), (-B, B, B), (-B, -B, B)], back_coll, wall_mat)
quad("Right wall", [(B, -B, -B), (B, -B, B), (B, B, B), (B, B, -B)], back_coll, wall_mat)

# The tunnel wall the box is set into: a big plane at the window with a square hole.
big = 6.0
me = bpy.data.meshes.new("Tunnel wall")
v = [(-big, -B, -big), (big, -B, -big), (big, -B, big), (-big, -B, big),
     (-B, -B, -B), (B, -B, -B), (B, -B, B), (-B, -B, B)]
f = [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
me.from_pydata(v, [], f)
tw = add(bpy.data.objects.new("Tunnel wall", me), wall_coll, tunnel_mat)


def rod(a, b, coll):
    a, b = Vector(a), Vector(b)
    bpy.ops.mesh.primitive_cylinder_add(radius=ROD, depth=(b - a).length, location=(a + b) / 2, vertices=32)
    o = bpy.context.active_object
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(b - a)
    for c in o.users_collection:
        c.objects.unlink(o)
    coll.objects.link(o)
    o.data.materials.append(edge_mat)
    bpy.ops.object.shade_smooth()


def ball(p, coll):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=BALL, location=p, segments=32, ring_count=16)
    o = bpy.context.active_object
    for c in o.users_collection:
        c.objects.unlink(o)
    coll.objects.link(o)
    o.data.materials.append(edge_mat)
    bpy.ops.object.shade_smooth()


corners = [(x, y, z) for x in (-B, B) for y in (-B, B) for z in (-B, B)]
for i, a in enumerate(corners):
    for b in corners[i + 1:]:
        if sum(1 for p, q in zip(a, b) if p != q) == 1:  # an edge of the cube
            front = a[1] == -B and b[1] == -B
            rod(a, b, front_coll if front else back_coll)
for c in corners:
    ball(c, front_coll if c[1] == -B else back_coll)

# Light from in front, a little above, as the tunnel's light falls into a box in its wall.
bpy.ops.object.light_add(type="AREA", location=(0.0, -4.0, 2.6))
key = bpy.context.active_object
key.data.energy = 220.0
key.data.size = 3.0
key.rotation_euler = (math.radians(58), 0, 0)
bpy.ops.object.light_add(type="AREA", location=(-2.0, -3.0, -0.5))
fill = bpy.context.active_object
fill.data.energy = 50.0
fill.data.size = 3.0
fill.rotation_euler = (math.radians(95), 0, math.radians(-35))

# The two eyes.
result = {"size": SIZE, "cam_dist": CAM_DIST, "half_angle": HALF_ANGLE, "half_fov": HALF_FOV, "box": BOX, "eyes": {}}
focal_px = (SIZE / 2) / math.tan(math.radians(HALF_FOV))
result["focal_px"] = focal_px
result["px_per_unit_at_cell"] = focal_px / CAM_DIST
for eye, sign in (("L", -1), ("R", 1)):
    a = math.radians(HALF_ANGLE) * sign
    cam_data = bpy.data.cameras.new("Eye " + eye)
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.angle = 2 * math.radians(HALF_FOV)
    cam = bpy.data.objects.new("Eye " + eye, cam_data)
    scene.collection.objects.link(cam)
    cam.location = (CAM_DIST * math.sin(a), -CAM_DIST * math.cos(a), 0.0)
    direction = Vector((0, 0, 0)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    bpy.context.view_layer.update()
    # Lens shift so the window's centre falls in the middle of both eyes' pictures: the window sits at the
    # screen's depth and the box goes back from it.
    u = world_to_camera_view(scene, cam, Vector((0, -B, 0))).x
    cam_data.shift_x = u - 0.5
    bpy.context.view_layer.update()
    c = world_to_camera_view(scene, cam, Vector((0, 0, 0)))
    w = world_to_camera_view(scene, cam, Vector((0, -B, 0)))
    bk = world_to_camera_view(scene, cam, Vector((0, B, 0)))
    result["eyes"][eye] = {"cell_center_px": [c.x * SIZE, (1 - c.y) * SIZE],
                           "window_center_px": [w.x * SIZE, (1 - w.y) * SIZE],
                           "back_center_px": [bk.x * SIZE, (1 - bk.y) * SIZE],
                           "shift_x": cam_data.shift_x}

    layers = {"back": back_coll, "front": front_coll, "wall": wall_coll}
    for layer, shown in layers.items():
        # The others are hidden from the camera only, so the tunnel wall still shades the box's inside and the walls
        # still light it.
        for coll in layers.values():
            for o in coll.objects:
                o.visible_camera = coll is shown
        scene.render.film_transparent = True
        scene.render.filepath = os.path.join(OUT, f"{layer}_{eye}.png")
        bpy.ops.render.render(write_still=True)
        print(f"[Mycoplasma] rendered {layer}_{eye}")

json.dump(result, open(os.path.join(OUT, "box.json"), "w"), indent=2)
print("[Mycoplasma] box.json", json.dumps(result["eyes"]))
