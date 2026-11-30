"""Dopasowanie LowPolyBaseBody do szkieletu manekina (MannequinBuilder). Uruchom: python3 -I fit.py in.blend out_dir"""
import bpy, bmesh, sys, os
from mathutils import Vector

src, out_dir = sys.argv[1], sys.argv[2]
bpy.ops.wm.open_mainfile(filepath=src)

# --- Stawy manekina (Unity: x prawo, y góra, z przód) -> Blender (x, z, y); postać patrzy w +Y Blendera.
def U(x, y, z): return Vector((x, z, y))
J = {}
J['Hips'] = U(0, 1.00, 0); J['Spine'] = U(0, 1.10, 0); J['Chest'] = U(0, 1.25, 0)
J['UpperChest'] = U(0, 1.40, 0); J['Neck'] = U(0, 1.55, 0); J['Head'] = U(0, 1.65, 0); J['HeadTop'] = U(0, 1.87, 0)
FINGERS = {  # knykieć względem dłoni (Unity, s=+1), kierunek, długości
    'Thumb': ((0.02, -0.01, 0.035), (0.6, 0, 0.8), (0.035, 0.030, 0.025)),
    'Index': ((0.09, 0, 0.03), (1, 0, 0), (0.040, 0.025, 0.020)),
    'Middle': ((0.095, 0, 0.01), (1, 0, 0), (0.045, 0.028, 0.022)),
    'Ring': ((0.09, 0, -0.01), (1, 0, 0), (0.040, 0.025, 0.020)),
    'Little': ((0.08, 0, -0.03), (1, 0, 0), (0.032, 0.020, 0.018)),
}
for side, s in (('Left', -1), ('Right', 1)):
    J[side + 'Shoulder'] = U(0.04 * s, 1.50, 0); J[side + 'UpperArm'] = U(0.16 * s, 1.50, 0)
    J[side + 'LowerArm'] = U(0.46 * s, 1.50, 0); J[side + 'Hand'] = U(0.74 * s, 1.50, 0)
    hx = 0.74 * s
    for f, (k, d, ls) in FINGERS.items():
        dv = Vector((d[0] * s, d[1], d[2])).normalized()
        p = Vector((hx + k[0] * s, 1.50 + k[1], k[2]))
        for seg, l in zip(('Proximal', 'Intermediate', 'Distal'), ls):
            J[side + f + seg] = U(*p); p = p + dv * l
        J[side + f + 'Tip'] = U(*p)
    J[side + 'UpperLeg'] = U(0.10 * s, 0.95, 0); J[side + 'LowerLeg'] = U(0.10 * s, 0.50, 0)
    J[side + 'Foot'] = U(0.10 * s, 0.08, 0); J[side + 'Toes'] = U(0.10 * s, 0.02, 0.10); J[side + 'ToeTip'] = U(0.10 * s, 0.02, 0.18)

arm = bpy.data.objects['Armature']; body = bpy.data.objects['Cube']
# Skala jednolita: postać od podeszwy do czubka głowy = 1.87 m (jak manekin).
ws = [body.matrix_world @ v.co for v in body.data.vertices]
zmin, zmax = min(w.z for w in ws), max(w.z for w in ws)
scale = (J['HeadTop'].z - 0.0) / (zmax - zmin)
arm.scale = (scale,) * 3
arm.location = Vector((0, 0, (arm.location.z - zmin) * scale))
bpy.context.view_layer.update()

# Kości bez połączeń i bez dziedziczenia skali, żeby Stretch To działał niezależnie.
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
for eb in arm.data.edit_bones:
    eb.use_connect = False
    eb.inherit_scale = 'NONE'
bpy.ops.object.mode_set(mode='OBJECT')

def empty(name, pos):
    e = bpy.data.objects.new('T_' + name, None); e.location = pos
    bpy.context.scene.collection.objects.link(e); return e

def fit(bone, a, b):
    pb = arm.pose.bones[bone]
    c = pb.constraints.new('COPY_LOCATION'); c.target = empty(bone + '_a', J[a])
    c = pb.constraints.new('STRETCH_TO'); c.target = empty(bone + '_b', J[b]); c.volume = 'NO_VOLUME'

# Kości modelu z sufiksem .L leżą na +X Blendera, czyli po PRAWEJ postaci (patrzy w +Y).
for m, side in (('R', 'Left'), ('L', 'Right')):
    fit('shoulder.' + m, side + 'Shoulder', side + 'UpperArm')
    fit('uppperArm.' + m, side + 'UpperArm', side + 'LowerArm')
    fit('foreArm.' + m, side + 'LowerArm', side + 'Hand')
    fit('hand.' + m, side + 'Hand', side + 'MiddleProximal')
    fit('hand2.' + m, side + 'MiddleProximal', side + 'MiddleIntermediate')
    fit('hand3.' + m, side + 'MiddleIntermediate', side + 'MiddleDistal')
    fit('hand4.' + m, side + 'MiddleDistal', side + 'MiddleTip')
    fit('thumb.' + m, side + 'ThumbProximal', side + 'ThumbIntermediate')
    fit('thumb2.' + m, side + 'ThumbIntermediate', side + 'ThumbTip')
    fit('thigh.' + m, side + 'UpperLeg', side + 'LowerLeg')
    fit('lowerLeg.' + m, side + 'LowerLeg', side + 'Foot')
    fit('foot.' + m, side + 'Foot', side + 'ToeTip')
# Szyja i głowa: tylko przesunięcie do stawów manekina (bez rozciągania); tułów zostaje sztywny i dostaje nowe wagi.
for bone, a in (('neck', 'Neck'), ('head', 'Head')):
    c = arm.pose.bones[bone].constraints.new('COPY_LOCATION'); c.target = empty(bone + '_a', J[a])
bpy.context.view_layer.update()

# Wypalenie pozy w mesh.
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.modifier_apply(modifier='Armature')
body.parent = None
body.matrix_world = body.matrix_world.copy()
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# --- Nowe wagi pod nazwy HumanBodyBones.
me = body.data
gname = {g.index: g.name for g in body.vertex_groups}
direct = {'neck': 'Neck', 'head': 'Head'}
for m, side in (('R', 'Left'), ('L', 'Right')):
    direct.update({'shoulder.' + m: side + 'Shoulder', 'uppperArm.' + m: side + 'UpperArm', 'foreArm.' + m: side + 'LowerArm',
                   'hand.' + m: side + 'Hand', 'thumb.' + m: side + 'ThumbProximal', 'thumb2.' + m: side + 'ThumbIntermediate',
                   'thigh.' + m: side + 'UpperLeg', 'lowerLeg.' + m: side + 'LowerLeg', 'foot.' + m: side + 'Foot'})
torso_src = {'spine', 'spine2', 'spine3', 'spine4'}
torso_bones = [('Hips', 1.00), ('Spine', 1.175), ('Chest', 1.325), ('UpperChest', 1.475)]  # środek odcinka (wys. Unity)
seg_of = {'hand2': 'Proximal', 'hand3': 'Intermediate', 'hand4': 'Distal'}

def tent(value, points):
    """Rozdział 1.0 między dwa sąsiednie punkty (liniowo), na krańcach całość do skrajnego."""
    pts = sorted(points, key=lambda p: p[1])
    if value <= pts[0][1]: return {pts[0][0]: 1.0}
    if value >= pts[-1][1]: return {pts[-1][0]: 1.0}
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if va <= value <= vb:
            t = (value - va) / (vb - va); return {a: 1 - t, b: t}

weights = []
for v in me.vertices:
    w = {}
    def add(n, x): w[n] = w.get(n, 0.0) + x
    for g in v.groups:
        src_name = gname[g.group]
        if g.weight <= 0: continue
        if src_name in torso_src:
            for n, x in tent(v.co.z, torso_bones).items(): add(n, g.weight * x)
        elif src_name in direct:
            add(direct[src_name], g.weight)
        elif src_name.split('.')[0] in seg_of:
            base, m = src_name.split('.')
            side = 'Left' if m == 'R' else 'Right'
            # Dłoń modelu to "rękawica": całość idzie za palcem środkowym. Rozkład na kilka palców rozrywał ją
            # w szpice, gdy palce zginają się różnie (np. wskazujący na spuście).
            add(side + 'Middle' + seg_of[base], g.weight)
        else:
            print('POMINIĘTA GRUPA', src_name)
    total = sum(w.values())
    weights.append({k: x / total for k, x in w.items()} if total > 0 else {'Hips': 1.0})
for g in list(body.vertex_groups): body.vertex_groups.remove(g)
groups = {}
for i, w in enumerate(weights):
    for n, x in w.items():
        if n not in groups: groups[n] = body.vertex_groups.new(name=n)
        groups[n].add([i], x, 'REPLACE')

# Usunięcie starego riga i celów.
for o in list(bpy.data.objects):
    if o is not body: bpy.data.objects.remove(o, do_unlink=True)

# --- Nowy szkielet = manekin (nazwy HumanBodyBones, T-poza).
PARENT = {'Hips': None, 'Spine': 'Hips', 'Chest': 'Spine', 'UpperChest': 'Chest', 'Neck': 'UpperChest', 'Head': 'Neck'}
TAIL = {'Hips': 'Spine', 'Spine': 'Chest', 'Chest': 'UpperChest', 'UpperChest': 'Neck', 'Neck': 'Head', 'Head': 'HeadTop'}
for side in ('Left', 'Right'):
    PARENT.update({side + 'Shoulder': 'UpperChest', side + 'UpperArm': side + 'Shoulder', side + 'LowerArm': side + 'UpperArm',
                   side + 'Hand': side + 'LowerArm', side + 'UpperLeg': 'Hips', side + 'LowerLeg': side + 'UpperLeg',
                   side + 'Foot': side + 'LowerLeg', side + 'Toes': side + 'Foot'})
    TAIL.update({side + 'Shoulder': side + 'UpperArm', side + 'UpperArm': side + 'LowerArm', side + 'LowerArm': side + 'Hand',
                 side + 'Hand': side + 'MiddleProximal', side + 'UpperLeg': side + 'LowerLeg', side + 'LowerLeg': side + 'Foot',
                 side + 'Foot': side + 'Toes', side + 'Toes': side + 'ToeTip'})
    for f in FINGERS:
        PARENT[side + f + 'Proximal'] = side + 'Hand'; TAIL[side + f + 'Proximal'] = side + f + 'Intermediate'
        PARENT[side + f + 'Intermediate'] = side + f + 'Proximal'; TAIL[side + f + 'Intermediate'] = side + f + 'Distal'
        PARENT[side + f + 'Distal'] = side + f + 'Intermediate'; TAIL[side + f + 'Distal'] = side + f + 'Tip'
assert len(PARENT) == 52, len(PARENT)

adata = bpy.data.armatures.new('Armature'); rig = bpy.data.objects.new('Armature', adata)
bpy.context.scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for name in PARENT:  # słownik w kolejności rodzic przed dzieckiem
    eb = adata.edit_bones.new(name); eb.head = J[name]; eb.tail = J[TAIL[name]]
    eb.roll = 0
for name, p in PARENT.items():
    if p: adata.edit_bones[name].parent = adata.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT')
body.parent = rig
mod = body.modifiers.new('Armature', 'ARMATURE'); mod.object = rig

# --- Głowa i szyja jako osobny obiekt (ukrywany przed kamerą FPP, cień zostaje).
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
hn = {groups[n].index for n in ('Head', 'Neck') if n in groups}
def hw(vi): return sum(g.weight for g in me.vertices[vi].groups if g.group in hn)
head_faces = [f.index for f in bm.faces if sum(hw(v.index) for v in f.verts) / len(f.verts) >= 0.5]
bm.free()
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
for i in head_faces: me.polygons[i].select = True
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
body.name = 'BaseBody'; body.data.name = 'BaseBody'
head = [o for o in bpy.data.objects if o.type == 'MESH' and o is not body][0]
head.name = 'BaseBody_Head'; head.data.name = 'BaseBody_Head'
for o in (body, head):
    for g in list(o.vertex_groups):  # puste grupy precz
        if not any(g.index in [x.group for x in v.groups] for v in o.data.vertices): o.vertex_groups.remove(g)
    print(o.name, 'verts', len(o.data.vertices), 'faces', len(o.data.polygons), 'groups', len(o.vertex_groups))

os.makedirs(out_dir, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, 'BaseBody_Fitted.blend'))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, 'BaseBody.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=True)
# Kontrola: środki grup względem stawów (Unity m).
for o in (body, head):
    gi = {g.index: g.name for g in o.vertex_groups}
    for n in ('Head', 'LeftHand', 'RightHand', 'LeftFoot', 'UpperChest', 'LeftUpperArm'):
        pts = [v.co for v in o.data.vertices for g in v.groups if gi.get(g.group) == n and g.weight > 0.5]
        if pts:
            c = sum(pts, Vector()) / len(pts); print(o.name, n, 'srodek', tuple(round(x, 3) for x in (c.x, c.z, c.y)), 'staw', tuple(round(x, 3) for x in (J[n].x, J[n].z, J[n].y)))
