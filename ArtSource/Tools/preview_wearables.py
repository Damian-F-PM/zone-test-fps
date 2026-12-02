"""
Podgląd ubrań i kamizelek na ciele: T-poza (przód, bok, tył, 3/4) i pozy kontrolne (ręce z bronią, przysiad, skłon),
plus liczba wierzchołków ubrania, które w pozie wchodzą pod skórę. Uruchom:
    python -I preview_wearables.py <Wearables.blend> <out.png> [nazwa ...]
"""
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
src, out = args[0], args[1]
only = args[2:]
bpy.ops.wm.open_mainfile(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = bpy.data.objects['BaseBody']
head = bpy.data.objects['BaseBody_Head']
wearables = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent == arm and not o.name.startswith('BaseBody')]
items = [o for o in wearables if o.name in only] if only else wearables
cam = C.setup_render((260, 380))
tmp = os.path.join(os.path.dirname(os.path.abspath(out)), '_tmp_preview')
os.makedirs(tmp, exist_ok=True)


def rot_bone(name, axis, deg):
    """Obrót kości w układzie świata (oś Blendera) wokół jej głowy; kolejność: rodzic przed dzieckiem."""
    pb = arm.pose.bones[name]
    bpy.context.view_layer.update()
    M = pb.matrix.copy()
    head_pos = M.to_translation()
    R = Matrix.Rotation(math.radians(deg), 4, axis)
    pb.matrix = Matrix.Translation(head_pos) @ R @ Matrix.Translation(-head_pos) @ M
    bpy.context.view_layer.update()


def reset_pose():
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


POSES = {
    # Jak w grze: obojczyki do przodu (PlayerBuilder: lewy 45°, prawy 15°), ramiona w dół do broni, łokcie zgięte.
    'z bronią': [('Spine', 'X', 8), ('Chest', 'X', 6), ('LeftShoulder', 'Z', -45), ('RightShoulder', 'Z', 15),
                 ('LeftUpperArm', 'Y', -60), ('LeftUpperArm', 'Z', -40), ('LeftLowerArm', 'Z', -70),
                 ('RightUpperArm', 'Y', 70), ('RightUpperArm', 'Z', 20), ('RightLowerArm', 'Z', 90)],
    'przysiad': [('Spine', 'X', 20), ('LeftUpperLeg', 'X', 80), ('RightUpperLeg', 'X', 70), ('LeftLowerLeg', 'X', -110),
                 ('RightLowerLeg', 'X', -100), ('LeftUpperArm', 'Y', -70), ('RightUpperArm', 'Y', 70)],
    'skłon i krok': [('Spine', 'X', 25), ('Chest', 'X', 15), ('UpperChest', 'X', 10), ('LeftUpperLeg', 'X', 35),
                     ('RightUpperLeg', 'X', -20), ('LeftLowerLeg', 'X', -40), ('LeftUpperArm', 'Y', -80), ('RightUpperArm', 'Y', 80)],
}


def evaluated_bvh(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    e = ob.evaluated_get(dg)
    me = e.to_mesh()
    verts = [e.matrix_world @ v.co for v in me.vertices]
    polys = [tuple(p.vertices) for p in me.polygons]
    e.to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys), verts


def inside_count(item):
    """Wierzchołki ubrania pod skórą ciała (najbliższy punkt ciała ma normalną odwróconą od wierzchołka) głębiej niż 3 mm."""
    bvh, _ = evaluated_bvh(body)
    _, verts = evaluated_bvh(item)
    n = 0
    for v in verts:
        loc, nrm, i, d = bvh.find_nearest(v)
        if loc is not None and (v - loc).dot(nrm) < -0.003:
            n += 1
    return n, len(verts)


rows = []
for it in items:
    for o in wearables:
        o.hide_render = o is not it
    reset_pose()
    ps = []
    for k, (yaw, pitch) in enumerate(((0, 5), (90, 0), (180, 5), (35, 15))):
        f = os.path.join(tmp, f'{it.name}_t{k}.png')
        C.render_view(cam, (0, 0, 1.0), yaw, pitch, 2.0, f)
        ps.append(f)
    f = os.path.join(tmp, f'{it.name}_close.png')
    C.render_view(cam, (0, 0, 1.2), 25, 10, 1.0, f)
    ps.append(f)
    notes = []
    for pname, ops in POSES.items():
        reset_pose()
        for b, ax, deg in ops:
            if b in arm.pose.bones:
                rot_bone(b, ax, deg)
        n, total = inside_count(it)
        notes.append(f'{pname}: {n}/{total} pod skórą')
        f = os.path.join(tmp, f'{it.name}_{pname}.png')
        C.render_view(cam, (0, 0, 1.0), 30, 10, 2.0, f)
        ps.append(f)
    reset_pose()
    tris = sum(len(p.vertices) - 2 for p in it.data.polygons)
    rows.append((f'{it.name}: {tris} tris | T-poza: przód, bok, tył, 3/4 | pozy: ' + ', '.join(notes), ps))
    print(rows[-1][0])
C.sheet(rows, out)
