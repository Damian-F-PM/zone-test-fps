"""
Wspólny moduł skryptów placeholderów w stylu PSX (Blender, moduł bpy albo `blender -b -P`).

Zawiera:
- konwersję współrzędnych Unity -> Blender (x, y, z) -> (x, z, y): x w prawo, y w górę, z do przodu postaci;
- budowniczego siatki `Part` (prostopadłościany, rury, taśmy, MOLLE, suwaki) zbierającego geometrię w jednym bmesh
  z indeksami materiałów (sloty: 0 tkanina/farba, 1 taśmy/druga barwa, 2 okucia/stal);
- eksport FBX sztywnego (oporządzenie na kości, narzędzia) i skórowanego (ubrania, kamizelki na szkielecie BaseBody);
- render podglądów (Cycles na CPU, rzuty ortogonalne) sklejanych w jedną planszę PNG.

Skrypty w tym katalogu importują go po `sys.path.insert(0, katalog_skryptu)` (python -I nie dodaje katalogu skryptu).
"""
import bpy, bmesh, os, math
from mathutils import Vector, Matrix

FABRIC, WEB, HW = 0, 1, 2


def B(p):
    """Punkt Unity (x prawo, y góra, z przód) -> Blender."""
    x, y, z = p
    return Vector((x, z, y))


def material(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    if bsdf:
        bsdf.inputs['Base Color'].default_value = (*rgb, 1)
        bsdf.inputs['Roughness'].default_value = 0.9
    return m


def slot_materials(fabric=(0.35, 0.33, 0.25), web=(0.18, 0.18, 0.15), hw=(0.05, 0.05, 0.05), prefix=''):
    """Trzy sloty jak w grze (GearModel.SlotColor): kolor podglądu tylko w Blenderze, gra barwi po slotach."""
    return [material(prefix + 'Fabric', fabric), material(prefix + 'Webbing', web), material(prefix + 'Hardware', hw)]


class Part:
    """Zbiera geometrię jednego modelu w bmesh z indeksami materiałów. Wymiary i punkty w układzie Unity (m)."""

    def __init__(self, name, origin=(0, 0, 0)):
        self.name = name
        self.main = bmesh.new()
        self.extra = {}
        self.bm = self.main
        self.origin = Vector(origin)  # przesunięcie (Unity), np. wysokość kości Chest dla modeli na postaci

    def target(self, key=None):
        """Przełącza zbieranie geometrii do osobnego obiektu <nazwa><key> (np. '_Harness')."""
        if key is None:
            self.bm = self.main
        else:
            self.bm = self.extra.setdefault(key, bmesh.new())

    def P(self, p):
        return B(Vector(p) + self.origin)

    def _add(self, other, mat):
        tmp = bpy.data.meshes.new('tmp')
        other.to_mesh(tmp)
        for p in tmp.polygons:
            p.material_index = mat
        self.bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
        other.free()

    def box(self, center, size, mat=FABRIC, bevel=0.0, cuts=0, bulge=0.0, rot=None, taper=None):
        """Prostopadłościan (Unity: środek, rozmiar). bulge: wypchnięcie ścian. taper=(sx, sz): skala górnej ściany (y+)."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        if cuts:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
        for v in bm.verts:
            c = v.co.copy()  # Blender: x, y(=Unity z), z(=Unity y)
            if bulge:
                for i in range(3):
                    others = [j for j in range(3) if j != i]
                    edge = max(abs(c[j]) * 2 for j in others)
                    if abs(abs(c[i]) - 0.5) < 1e-4:
                        c[i] *= 1 + bulge * (1 - edge ** 2)
            if taper:
                t = c.z + 0.5  # 0 dół, 1 góra
                c.x *= 1 + (taper[0] - 1) * t
                c.y *= 1 + (taper[1] - 1) * t
            v.co = c
        if bevel and not cuts:
            bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=bevel / max(min(size), 1e-3), segments=1, affect='EDGES')
        su = Vector((size[0], size[2], size[1]))
        r = rot or Matrix.Identity(3)
        for v in bm.verts:
            v.co = (r @ Vector((v.co.x * su.x, v.co.y * su.y, v.co.z * su.z))) + self.P(center)
        self._add(bm, mat)

    def tube(self, a, b, radius, mat=HW, seg=6, radius_b=None):
        a, b = self.P(a), self.P(b)
        d = b - a
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius if radius_b is None else radius_b, depth=d.length)
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        for v in bm.verts:
            v.co = q @ v.co + (a + b) / 2
        self._add(bm, mat)

    def sweep(self, pts, profile, mat=FABRIC, side=Vector((1, 0, 0)), caps=True, scales=None):
        """Wyciągnięcie profilu (lista (u, v) w metrach: u wzdłuż `side`, v prostopadle) wzdłuż łamanej (Unity)."""
        P = [self.P(p) for p in pts]
        s = B(side)
        bm = bmesh.new()
        rings = []
        for i, p in enumerate(P):
            t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            w = (s - t * s.dot(t)).normalized()
            n = t.cross(w).normalized()
            k = scales[i] if scales else 1.0
            rings.append([bm.verts.new(p + w * u * k + n * v * k) for u, v in profile])
        m = len(profile)
        for r0, r1 in zip(rings, rings[1:]):
            for j in range(m):
                bm.faces.new((r0[j], r0[(j + 1) % m], r1[(j + 1) % m], r1[j]))
        if caps:
            bm.faces.new(rings[0][::-1])
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        self._add(bm, mat)

    def strap(self, pts, width, thick, mat=WEB, side=Vector((1, 0, 0))):
        """Płaska taśma wzdłuż łamanej (Unity). Szerokość wzdłuż `side`, grubość prostopadle."""
        w, t = width / 2, thick / 2
        self.sweep(pts, [(w, t), (-w, t), (-w, -t), (w, -t)], mat, side)

    def buckle(self, center, w=0.03, h=0.025, rot=None):
        self.box(center, (w, h, 0.008), HW, rot=rot)

    def molle(self, z_face, x0, x1, y_top, rows, toward=-1, tacks=True):
        """Rzędy PALS (taśma 25 mm co 50 mm) na ścianie z = z_face, wystające w stronę `toward` (±z)."""
        for r in range(rows):
            y = y_top - 0.0125 - r * 0.05
            self.box(((x0 + x1) / 2, y, z_face + toward * 0.003), (x1 - x0, 0.025, 0.006), WEB)
            if not tacks:
                continue
            n = int((x1 - x0) / 0.038)
            for k in range(n + 1):  # przeszycia co ~38 mm
                x = x0 + (x1 - x0) * k / max(n, 1)
                self.box((x, y, z_face + toward * 0.0065), (0.004, 0.027, 0.002), HW)

    def side_molle(self, x_face, z0, z1, y_top, rows, toward):
        for r in range(rows):
            y = y_top - 0.0125 - r * 0.05
            self.box((x_face + toward * 0.003, y, (z0 + z1) / 2), (0.006, 0.025, abs(z1 - z0)), WEB)

    def zipper(self, pts, side=Vector((1, 0, 0))):
        self.strap(pts, 0.008, 0.004, HW, side)

    def finish(self, mats, collection=None):
        """Tworzy obiekty: główny + dodatkowe (dzieci głównego). Płaskie cieniowanie (PSX)."""
        objs = []
        for key, bm in [('', self.main)] + list(self.extra.items()):
            name = self.name + key
            me = bpy.data.meshes.new(name)
            bm.to_mesh(me)
            bm.free()
            for m in mats:
                me.materials.append(m)
            ob = bpy.data.objects.new(name, me)
            (collection or bpy.context.scene.collection).objects.link(ob)
            for p in me.polygons:
                p.use_smooth = False
            objs.append(ob)
        for o in objs[1:]:
            o.parent = objs[0]
        return objs[0]


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def export_rigid(ob, path):
    """FBX sztywny (jak plecaki): obiekt z dziećmi, oś przód -Z, góra Y, skala zapieczona."""
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    for ch in ob.children:
        ch.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_mesh_modifiers=True)


def export_skinned(arm, meshes, path):
    """FBX skórowany (jak BaseBody.fbx z fit_mpfb_body.py): szkielet + siatki z grupami wag o nazwach HumanBodyBones."""
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', use_armature_deform_only=True)


# --- Podglądy ---

def setup_render(res=(360, 440)):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 12
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 2
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    if sc.world is None:
        sc.world = bpy.data.worlds.new('World')
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value = (0.82, 0.83, 0.85, 1)
    bg.inputs[1].default_value = 0.35
    for name, rot, energy in (('KeySun', (math.radians(50), math.radians(10), math.radians(35)), 2.2),
                              ('FillSun', (math.radians(60), 0, math.radians(-150)), 0.7)):
        if name in bpy.data.objects:
            continue
        L = bpy.data.lights.new(name, 'SUN')
        L.energy = energy
        L.angle = math.radians(8)
        o = bpy.data.objects.new(name, L)
        o.rotation_euler = rot
        sc.collection.objects.link(o)
    cam = bpy.data.objects.get('PreviewCam')
    if cam is None:
        cam = bpy.data.objects.new('PreviewCam', bpy.data.cameras.new('PreviewCam'))
        sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def render_view(cam, target, yaw_deg, pitch_deg, scale, path, persp=False, dist=4.0, lens=50):
    """Kamera wokół punktu `target` (Blender). yaw 0 = z przodu postaci (postać patrzy w +Y Blendera), 180 = z tyłu."""
    yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(yaw) * math.cos(pitch), math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam.data.type = 'PERSP' if persp else 'ORTHO'
    cam.data.ortho_scale = scale
    cam.data.lens = lens
    cam.data.clip_start = 0.01
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def sheet(rows, out, label_h=22):
    """Skleja wiersze obrazów [(tytuł, [ścieżki])] w jedną planszę PNG z podpisami."""
    from PIL import Image, ImageDraw, ImageFont
    font = None
    try:  # czcionka z polskimi znakami (matplotlib ma DejaVu Sans)
        import matplotlib
        font = ImageFont.truetype(os.path.join(os.path.dirname(matplotlib.__file__), 'mpl-data', 'fonts', 'ttf', 'DejaVuSans.ttf'), 13)
    except Exception:
        font = ImageFont.load_default()
    imgs = [[Image.open(p).convert('RGB') for p in ps] for _, ps in rows]
    w = max(sum(i.width for i in r) for r in imgs)
    h = sum(max(i.height for i in r) + label_h for r in imgs)
    out_img = Image.new('RGB', (w, h), (255, 255, 255))
    dr = ImageDraw.Draw(out_img)
    y = 0
    for (title, _), r in zip(rows, imgs):
        dr.text((6, y + 4), title, fill=(0, 0, 0), font=font)
        x = 0
        for i in r:
            out_img.paste(i, (x, y + label_h))
            x += i.width
        y += max(i.height for i in r) + label_h
    out_img.save(out)
    for r in imgs:
        for i in r:
            i.close()


def load_body(path, collection_name='Body'):
    """Dołącza BaseBody_Fitted.blend (szkielet + ciało + głowa) do bieżącej sceny. Zwraca (armatura, ciało, głowa)."""
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = [n for n in src.objects]
    col = bpy.data.collections.new(collection_name)
    bpy.context.scene.collection.children.link(col)
    arm = body = head = None
    for o in dst.objects:
        if o is None:
            continue
        col.objects.link(o)
        if o.type == 'ARMATURE':
            arm = o
        elif o.name.startswith('BaseBody_Head'):
            head = o
        elif o.name.startswith('BaseBody'):
            body = o
    skin = material('Skin', (0.80, 0.62, 0.50))
    for o in (body, head):
        o.data.materials.clear()
        o.data.materials.append(skin)
    return arm, body, head
