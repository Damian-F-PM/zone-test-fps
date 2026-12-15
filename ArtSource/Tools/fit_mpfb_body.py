"""
Ciało gracza z MPFB 2 (MakeHuman dla Blendera, zasoby CC0) dopasowane do szkieletu manekina (SkeletonLayout).
Uruchom:
    python -I fit_mpfb_body.py <MPFB_Body.blend> <katalog_wyjścia>
(moduł bpy; albo blender -b -P fit_mpfb_body.py -- <...>). Wynik: BaseBody_Fitted.blend i BaseBody.fbx.

Źródło: postać z MPFB (obiekt „Human”, rig standard „game_engine” → „Human.rig”). Kroki:
1. Kształt z suwaków MPFB (shape keys) i maska siatki pomocniczej wypalone w siatkę; zostaje ciało i gałki oczne.
2. Obrót o 180° (MPFB patrzy w −Y Blendera, manekin w +Y) i skala do czubka głowy manekina (1,87 m).
3. Kości kończyn riga MPFB ustawione na odcinki kości manekina: staw tam, gdzie zaniósł go rodzic (ciągłość siatki),
   obrót najkrótszą drogą (A-poza → T-poza) i rozciągnięcie do końca odcinka manekina; tułów, szyja i głowa bez zmian.
   Poza wypalona w siatkę.
4. Wagi MPFB przemianowane na nazwy HumanBodyBones, plus kości skrętu (przedramię, ramię), max 4 kości na wierzchołek.
   Pacha i bark: udział ramienia i kości rękawu (<Strona>SleeveRoot) dobrany optymalizacją na 36 pozach ramienia
   (shoulder_weights.py).
5. Głowa i szyja jako osobny obiekt BaseBody_Head (gra ukrywa go przed kamerą FPP).
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix, Quaternion

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mannequin_joints import J, PARENT, TAIL, TWIST
from shoulder_weights import optimize_shoulder_weights

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
src, out_dir = args[0], args[1]
bpy.ops.wm.open_mainfile(filepath=src)

human = bpy.data.objects['Human']
rig = bpy.data.objects['Human.rig']

# --- Mapa kości MPFB (rig game_engine) → manekin. _l = lewa strona postaci.
MAP = {'pelvis': 'Hips', 'spine_01': 'Spine', 'spine_02': 'Chest', 'spine_03': 'UpperChest', 'neck_01': 'Neck', 'head': 'Head'}
FING = {'thumb': 'Thumb', 'index': 'Index', 'middle': 'Middle', 'ring': 'Ring', 'pinky': 'Little'}
SEG = {'01': 'Proximal', '02': 'Intermediate', '03': 'Distal'}
for m, side in (('l', 'Left'), ('r', 'Right')):
    MAP.update({f'clavicle_{m}': side + 'Shoulder', f'upperarm_{m}': side + 'UpperArm', f'lowerarm_{m}': side + 'LowerArm',
                f'hand_{m}': side + 'Hand', f'thigh_{m}': side + 'UpperLeg', f'calf_{m}': side + 'LowerLeg',
                f'foot_{m}': side + 'Foot', f'ball_{m}': side + 'Toes'})
    for f, F in FING.items():
        for s, S in SEG.items():
            MAP[f'{f}_{s}_{m}'] = side + F + S
NO_STRETCH = {'LeftHand', 'RightHand'}  # dłonie w swoim rozmiarze (kość dłoni MPFB jest krótka: rozciągnięcie wydłużało dłoń)
# Tułów, szyja i głowa zostają jak w MPFB: wciśnięcie ich w odcinki manekina (krótka klatka, nisko szyja) gniotło szyję
# i barki. Różnica stawów to kilka cm (szyja MPFB ok. 1,61 m, manekina 1,55 m); BodyMeshBinder ją toleruje.
KEEP = {'Hips', 'Spine', 'Chest', 'UpperChest', 'Neck', 'Head'}

# --- 1. Siatka: shape keys i maska pomocników wypalone, pomocnicze wierzchołki precz (bez oczu).
for pb in rig.pose.bones:
    pb.matrix_basis = Matrix.Identity(4)
bpy.context.view_layer.objects.active = human
for o in bpy.context.selected_objects:
    o.select_set(False)
human.select_set(True)
if human.data.shape_keys:
    bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
for mod in list(human.modifiers):
    human.modifiers.remove(mod)
keep_groups = {'body', 'helper-l-eye', 'helper-r-eye'}
gidx = {g.index: g.name for g in human.vertex_groups}
bm = bmesh.new()
bm.from_mesh(human.data)
bm.verts.ensure_lookup_table()
drop = [bm.verts[v.index] for v in human.data.vertices
        if not any(gidx[g.group] in keep_groups and g.weight > 0.5 for g in v.groups)]
bmesh.ops.delete(bm, geom=drop, context='VERTS')
bm.to_mesh(human.data)
bm.free()
for g in list(human.vertex_groups):
    if g.name not in MAP:
        human.vertex_groups.remove(g)
for mat in list(human.data.materials):
    human.data.materials.clear()
    break
human.parent = None
human.matrix_world = Matrix.Identity(4)

# --- 2. Obrót 180° i skala (czubek głowy manekina).
zs = [v.co.z for v in human.data.vertices]
zmin, zmax = min(zs), max(zs)
scale = J['HeadTop'].z / (zmax - zmin)
M = Matrix.Diagonal((scale, scale, scale, 1.0)) @ Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Translation((0, 0, -zmin))
human.data.transform(M)
rig.matrix_world = M @ rig.matrix_world
bpy.context.view_layer.objects.active = rig
human.select_set(False)
rig.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Kości luźne (bez połączeń i dziedziczenia), żeby każdą ustawić niezależnie w świecie.
bpy.ops.object.mode_set(mode='EDIT')
for eb in rig.data.edit_bones:
    eb.use_connect = False
    eb.inherit_scale = 'NONE'
bpy.ops.object.mode_set(mode='OBJECT')

# --- 3. Poza: każda kość na odcinek manekina.
def target(bone):
    return J[bone], J[TAIL[bone]]

order = [b.name for b in rig.data.bones]  # rodzic przed dzieckiem
for name in order:
    if name not in MAP or MAP[name] in KEEP:
        continue
    bone = rig.data.bones[name]
    pb = rig.pose.bones[name]
    ours = MAP[name]
    a, b = target(ours)
    # Ciągłość: staw kości tam, gdzie zaniósł go rodzic (inaczej siatka między kośćmi rwie się, np. przy obojczyku).
    # Odchyłka od stawu manekina zostaje tylko w rozgałęzieniach (obojczyki, biodra, knykcie), koniec odcinka trafia w manekina.
    if bone.parent is not None and bone.parent.name in MAP:
        ppb = rig.pose.bones[bone.parent.name]
        a = ppb.matrix @ (bone.parent.matrix_local.inverted() @ bone.head_local)
        if ours.endswith(('Proximal', 'Intermediate', 'Distal')):
            b = a + (J[TAIL[ours]] - J[ours])  # palce: kierunek i długość członu jak w manekinie
    rest = bone.matrix_local
    rest_dir = (bone.tail_local - bone.head_local).normalized()
    want = (b - a)
    swing = rest_dir.rotation_difference(want.normalized())
    rot = (swing.to_matrix() @ rest.to_3x3()).to_4x4()
    sy = 1.0 if ours in NO_STRETCH else want.length / bone.length
    pb.matrix = Matrix.Translation(a) @ rot @ Matrix.Diagonal((1.0, sy, 1.0, 1.0))
    bpy.context.view_layer.update()

mod = human.modifiers.new('Armature', 'ARMATURE')
mod.object = rig
bpy.context.view_layer.objects.active = human
rig.select_set(False)
human.select_set(True)
bpy.ops.object.modifier_apply(modifier='Armature')

# --- 4. Wagi: nazwy HumanBodyBones, kości skrętu, max 4 na wierzchołek.
me = human.data
gname = {g.index: MAP[g.name] for g in human.vertex_groups}


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


weights = []
for v in me.vertices:
    w = {}
    for g in v.groups:
        if g.weight > 0:
            n = gname[g.group]
            w[n] = w.get(n, 0.0) + g.weight
    # Skręt: przedramię oddaje część wagi kości skrętu ku nadgarstkowi, ramię ku barkowi (kość skrętu kontruje obrót ramienia).
    for twist, (bone, near_end) in TWIST.items():
        if bone not in w:
            continue
        a, b = J[bone], J[TAIL[bone]]
        t = (v.co - a).dot(b - a) / (b - a).length_squared
        # Ramię: przed barkiem (t < 0: pacha, kark, klatka) udział skrętu gaśnie do zera, inaczej kontra skrętu obracała kark.
        share = smooth(0.2, 1.0, t) if near_end else (1.0 - smooth(0.0, 0.6, t)) * smooth(-0.15, 0.0, t)
        if share > 0:
            w[twist] = w[bone] * share
            w[bone] *= 1.0 - share
    weights.append(w)
# Pacha i bark: wagi MPFB dają pod pachą przejście ramię/tułów zbyt ostre (odwrócone trójkąty, rozciąganie do 2,7×
# przy ręce w przód). Udział ramienia przy barku dobiera optymalizacja na siatce póz ramienia.
weights = optimize_shoulder_weights(me, weights, sleeve=False)  # skóra bez wag kości rękawu: z nimi pacha wyszła gorzej
for i, w in enumerate(weights):
    top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
    s = sum(x for _, x in top)
    weights[i] = {n: x / s for n, x in top if x / s > 0.005} if s > 0 else {'Head': 1.0}
for g in list(human.vertex_groups):
    human.vertex_groups.remove(g)
groups = {}
for i, w in enumerate(weights):
    for n, x in w.items():
        if n not in groups:
            groups[n] = human.vertex_groups.new(name=n)
        groups[n].add([i], x, 'REPLACE')

bpy.data.objects.remove(rig, do_unlink=True)
for o in list(bpy.data.objects):
    if o is not human:
        bpy.data.objects.remove(o, do_unlink=True)

# --- Nowy szkielet = manekin (nazwy HumanBodyBones, T-poza) + kości skrętu i rękawu.
adata = bpy.data.armatures.new('Armature')
arm = bpy.data.objects.new('Armature', adata)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
for name in PARENT:  # rodzic przed dzieckiem
    eb = adata.edit_bones.new(name)
    eb.head, eb.tail, eb.roll = J[name], J[TAIL[name]], 0
for name, p in PARENT.items():
    if p:
        adata.edit_bones[name].parent = adata.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT')
human.parent = arm
mod = human.modifiers.new('Armature', 'ARMATURE')
mod.object = arm

# --- 5. Głowa i szyja osobno.
bm = bmesh.new()
bm.from_mesh(me)
bm.faces.ensure_lookup_table()
hn = {groups[n].index for n in ('Head', 'Neck') if n in groups}


def hw(vi):
    return sum(g.weight for g in me.vertices[vi].groups if g.group in hn)


head_faces = [f.index for f in bm.faces if sum(hw(v.index) for v in f.verts) / len(f.verts) >= 0.5]
bm.free()
bpy.ops.object.select_all(action='DESELECT')
human.select_set(True)
bpy.context.view_layer.objects.active = human
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
for i in head_faces:
    me.polygons[i].select = True
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.separate(type='SELECTED')
bpy.ops.object.mode_set(mode='OBJECT')
human.name = 'BaseBody'
human.data.name = 'BaseBody'
head = [o for o in bpy.data.objects if o.type == 'MESH' and o is not human][0]
head.name = 'BaseBody_Head'
head.data.name = 'BaseBody_Head'
for o in (human, head):
    # Po nazwach: usuwanie po indeksie przesuwa indeksy kolejnych grup (usuwało niewłaściwe grupy, np. skręt ramienia z głowy).
    used = {o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups}
    for name in [g.name for g in o.vertex_groups if g.name not in used]:
        o.vertex_groups.remove(o.vertex_groups[name])
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(o.name, 'verts', len(o.data.vertices), 'tris', tris, 'groups', len(o.vertex_groups))

os.makedirs(out_dir, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, 'BaseBody_Fitted.blend'))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, 'BaseBody.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=True)

# Kontrola: środki grup względem środków odcinków kości (Unity m: x, y w górę, z do przodu).
for o in (human, head):
    gi = {g.index: g.name for g in o.vertex_groups}
    for n in ('Head', 'LeftHand', 'RightHand', 'LeftFoot', 'UpperChest', 'LeftUpperArm', 'LeftLowerArm', 'LeftLowerArmTwist'):
        pts = [v.co for v in o.data.vertices for g in v.groups if gi.get(g.group) == n and g.weight > 0.5]
        if pts and n in TAIL:
            c = sum(pts, Vector()) / len(pts)
            mid = (J[n] + J[TAIL[n]]) / 2
            print(o.name, n, 'srodek', tuple(round(x, 3) for x in (c.x, c.z, c.y)), 'odcinek', tuple(round(x, 3) for x in (mid.x, mid.z, mid.y)))
