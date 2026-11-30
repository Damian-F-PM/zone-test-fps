"""
Placeholdery plecaków (bez tekstur, średnia szczegółowość) generowane w Blenderze.
Uruchom:  python3 -I make_backpacks.py <katalog_wyjściowy>   (moduł bpy)  albo  blender -b -P make_backpacks.py -- <katalog>

Konwencja (wspólna dla wszystkich modeli oporządzenia na plecach):
- współrzędne podawane w układzie Unity kości Chest gracza: x w prawo, y w górę, z do przodu (m);
- pivot modelu = kość Chest; plecak leży za plecami (z < 0), panel przylega przy z = -0.17
  (za kamizelką greybox);
- sloty materiałów: 0 = tkanina, 1 = taśmy/MOLLE/szelki, 2 = okucia (klamry, stelaż, suwaki).
Każdy plecak trafia do osobnego FBX; Blender (x, y, z) = (xu, zu, yu) (sprawdzone importem w Unity 6.6).
Szelki są osobnym obiektem <nazwa>_Harness (gra chowa je, gdy plecak leży albo jest w rękach).
Worki są tylko lekko wypchnięte (bulge ok. 0.03–0.05): realne proporcje, bez efektu „pompki”.
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

out_dir = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else sys.argv[-1]
BACK = -0.17  # tył kamizelki: tu przylega panel plecaka

def B(p):
    x, y, z = p
    return Vector((x, z, y))

MATS = []
def materials():
    for name, col in (('Fabric', (0.35, 0.33, 0.25, 1)), ('Webbing', (0.18, 0.18, 0.15, 1)), ('Hardware', (0.05, 0.05, 0.05, 1))):
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.diffuse_color = col
        MATS.append(m)

FABRIC, WEB, HW = 0, 1, 2

class Part:
    """Zbiera geometrię jednego plecaka w jednym bmesh z indeksami materiałów."""
    def __init__(self, name):
        self.name = name
        self.main = bmesh.new()
        self.harness_bm = bmesh.new()
        self.bm = self.main

    def _add(self, other, mat):
        tmp = bpy.data.meshes.new('tmp')
        other.to_mesh(tmp)
        for p in tmp.polygons: p.material_index = mat
        self.bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
        other.free()

    def box(self, center, size, mat=FABRIC, bevel=0.008, cuts=0, bulge=0, rot=None):
        """Prostopadłościan (Unity: środek, rozmiar). bulge: wypchnięcie ścian (wypchany worek)."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        if cuts:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
        for v in bm.verts:
            c = v.co.copy()
            if bulge:
                # Środek ścian wypchnięty, krawędzie zostają: współczynnik od odległości od krawędzi.
                for i in range(3):
                    others = [j for j in range(3) if j != i]
                    edge = max(abs(c[j]) * 2 for j in others)
                    if abs(abs(c[i]) - 0.5) < 1e-4:
                        c[i] *= 1 + bulge * (1 - edge ** 2)
            v.co = c
        if bevel and not cuts:
            bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=bevel / max(min(size), 1e-3), segments=1, affect='EDGES')
        su = Vector((size[0], size[2], size[1]))
        r = rot or Matrix.Identity(3)
        for v in bm.verts:
            v.co = (r @ Vector((v.co.x * su.x, v.co.y * su.y, v.co.z * su.z))) + B(center)
        self._add(bm, mat)

    def tube(self, a, b, radius, mat=HW, seg=8):
        a, b = B(a), B(b)
        d = b - a
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=d.length)
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        for v in bm.verts: v.co = q @ v.co + (a + b) / 2
        self._add(bm, mat)

    def strap(self, pts, width, thick, mat=WEB, side=Vector((1, 0, 0))):
        """Płaska taśma wzdłuż łamanej (Unity). Szerokość wzdłuż `side` (Unity), grubość prostopadle."""
        pts = [B(p) for p in pts]
        s = B(side)
        bm = bmesh.new()
        rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            w = (s - t * s.dot(t)).normalized()
            n = t.cross(w).normalized()
            hw, ht = w * width / 2, n * thick / 2
            rings.append([bm.verts.new(p + o) for o in (hw + ht, -hw + ht, -hw - ht, hw - ht)])
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(4):
                bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
        self._add(bm, mat)

    def buckle(self, center, w=0.03, h=0.025, rot=None):
        self.box(center, (w, h, 0.008), HW, bevel=0.002, rot=rot)

    def molle(self, z_face, x0, x1, y_top, rows, toward=-1):
        """Rzędy PALS (taśma 25 mm co 50 mm) na ścianie z = z_face, wystające w stronę `toward`."""
        for r in range(rows):
            y = y_top - 0.0125 - r * 0.05
            self.box(((x0 + x1) / 2, y, z_face + toward * 0.003), (x1 - x0, 0.025, 0.006), WEB, bevel=0.001)
            n = int((x1 - x0) / 0.038)
            for k in range(n + 1):  # przeszycia (bar-tack) co ~38 mm
                x = x0 + (x1 - x0) * k / max(n, 1)
                self.box((x, y, z_face + toward * 0.0065), (0.004, 0.027, 0.002), HW, bevel=0)

    def side_molle(self, x_face, z0, z1, y_top, rows, toward):
        for r in range(rows):
            y = y_top - 0.0125 - r * 0.05
            self.box((x_face + toward * 0.003, y, (z0 + z1) / 2), (0.006, 0.025, abs(z1 - z0)), WEB, bevel=0.001)

    def harness(self, top_y=0.22, bottom_y=-0.15, sternum=True, hip_belt=False):
        """Szelki: z góry panelu przez bark, po przodzie w dół, taśmą do dołu plecaka. Pasują do kamizelki greybox."""
        self.bm = self.harness_bm
        for s in (-1, 1):
            # Szelki nad kamizelką greybox (jej przód ~0.17), żeby były widoczne z oczu gracza.
            pad = [(0.085 * s, top_y, BACK - 0.005), (0.10 * s, 0.315, -0.13), (0.10 * s, 0.345, -0.04), (0.105 * s, 0.33, 0.07),
                   (0.11 * s, 0.26, 0.17), (0.12 * s, 0.14, 0.205), (0.125 * s, 0.01, 0.205)]
            self.strap(pad, 0.07, 0.024, FABRIC)
            web = [(0.125 * s, 0.03, 0.215), (0.15 * s, -0.07, 0.185), (0.185 * s, -0.12, 0.06), (0.19 * s, -0.13, -0.08),
                   (0.15 * s, bottom_y + 0.02, BACK - 0.01)]
            self.strap(web, 0.028, 0.005)
            self.buckle((0.125 * s, 0.015, 0.22), rot=None)
            # Taśma regulacji na górze szelki.
            self.strap([(0.07 * s, top_y + 0.02, BACK - 0.01), (0.095 * s, 0.30, -0.15)], 0.022, 0.004)
        if sternum:
            self.box((0, 0.15, 0.218), (0.20, 0.018, 0.004), WEB, bevel=0)
            self.buckle((0, 0.15, 0.222), 0.035, 0.022)
        if hip_belt:
            for s in (-1, 1):
                self.strap([(0.14 * s, bottom_y + 0.02, BACK - 0.01), (0.19 * s, -0.24, -0.06), (0.17 * s, -0.25, 0.08),
                            (0.08 * s, -0.25, 0.14)], 0.03, 0.005)
            self.buckle((0, -0.25, 0.15), 0.045, 0.03)
        self.bm = self.main

    def zipper(self, pts):
        self.strap(pts, 0.008, 0.004, HW)

    def finish(self):
        objs = []
        for name, bm in ((self.name, self.main), (self.name + '_Harness', self.harness_bm)):
            me = bpy.data.meshes.new(name)
            bm.to_mesh(me)
            bm.free()
            for m in MATS: me.materials.append(m)
            ob = bpy.data.objects.new(name, me)
            bpy.context.scene.collection.objects.link(ob)
            for p in me.polygons: p.use_smooth = False
            objs.append(ob)
        objs[1].parent = objs[0]
        return objs[0]


def alice_large():
    p = Part('Backpack_AliceLarge')
    z0 = BACK - 0.025  # stelaż odsuwa worek od pleców
    # Stelaż aluminiowy: dwie rury, trzy poprzeczki, poduszka nerkowa.
    for s in (-1, 1): p.tube((0.15 * s, -0.31, BACK - 0.012), (0.15 * s, 0.30, BACK - 0.012), 0.011)
    for y in (0.27, 0.02, -0.29): p.tube((-0.15, y, BACK - 0.014), (0.15, y, BACK - 0.014), 0.008)
    p.box((0, -0.27, BACK - 0.002), (0.36, 0.085, 0.03), FABRIC, bevel=0.01)
    p.box((0, 0.22, BACK - 0.004), (0.26, 0.07, 0.01), WEB, bevel=0.002)  # taśma oparcia
    # Worek: wypchany, wisi na górnej części stelaża.
    d = 0.25
    p.box((0, 0.08, z0 - d / 2), (0.45, 0.44, d), FABRIC, cuts=3, bulge=0.048)
    # Klapa z językiem na przodzie.
    p.box((0, 0.31, z0 - d / 2 - 0.01), (0.46, 0.045, d + 0.04), FABRIC, cuts=2, bulge=0.02)
    p.box((0, 0.25, z0 - d - 0.02), (0.44, 0.13, 0.02), FABRIC, bevel=0.006)
    for s in (-1, 1):
        p.strap([(0.14 * s, 0.32, z0 - 0.05), (0.14 * s, 0.335, z0 - d / 2), (0.14 * s, 0.30, z0 - d - 0.035), (0.14 * s, 0.10, z0 - d - 0.025)], 0.025, 0.004)
        p.buckle((0.14 * s, 0.10, z0 - d - 0.03))
    # Trzy duże kieszenie z klapami w dolnym rzędzie.
    for x in (-0.15, 0.0, 0.15):
        p.box((x, -0.02, z0 - d - 0.04), (0.135, 0.17, 0.08), FABRIC, cuts=2, bulge=0.048)
        p.box((x, 0.06, z0 - d - 0.045), (0.14, 0.05, 0.09), FABRIC, bevel=0.005)
        p.strap([(x, 0.08, z0 - d - 0.09), (x, -0.03, z0 - d - 0.085)], 0.02, 0.003)
        p.buckle((x, -0.03, z0 - d - 0.089), 0.022, 0.018)
    # Dwie mniejsze kieszenie po bokach.
    for s in (-1, 1):
        p.box((0.25 * s, 0.10, z0 - d / 2), (0.06, 0.15, 0.12), FABRIC, cuts=2, bulge=0.04)
    # Pętle na wyposażenie (rząd taśm pod klapą).
    for k in range(5):
        p.box((-0.18 + k * 0.09, 0.17, z0 - d - 0.004), (0.03, 0.02, 0.006), WEB, bevel=0)
    p.harness(top_y=0.28, bottom_y=-0.29)
    return p.finish()


def bundeswehr():
    p = Part('Backpack_Bundeswehr')
    d, z = 0.21, BACK - 0.005
    p.box((0, 0.04, z - d / 2), (0.34, 0.50, d), FABRIC, cuts=3, bulge=0.04)
    # Kołnierz ze ściągaczem i klapa (top-loader).
    p.box((0, 0.31, z - d / 2), (0.30, 0.04, d - 0.02), FABRIC, cuts=1, bulge=0.06)
    p.box((0, 0.345, z - d / 2 - 0.01), (0.36, 0.06, d + 0.04), FABRIC, cuts=2, bulge=0.032)
    p.box((0, 0.30, z - d - 0.03), (0.34, 0.08, 0.02), FABRIC, bevel=0.006)
    # Kieszeń przednia i dwie boczne.
    p.box((0, -0.08, z - d - 0.035), (0.26, 0.22, 0.07), FABRIC, cuts=2, bulge=0.048)
    p.box((0, 0.025, z - d - 0.04), (0.27, 0.04, 0.08), FABRIC, bevel=0.005)
    for s in (-1, 1):
        p.box((0.20 * s, -0.08, z - d / 2), (0.07, 0.24, 0.15), FABRIC, cuts=2, bulge=0.048)
        p.box((0.20 * s, 0.045, z - d / 2), (0.075, 0.035, 0.155), FABRIC, bevel=0.005)
        # Pionowe taśmy kompresyjne przez klapę i kieszeń przednią.
        x = 0.09 * s
        p.strap([(x, 0.30, z - 0.04), (x, 0.38, z - d / 2), (x, 0.34, z - d - 0.04), (x, 0.10, z - d - 0.022),
                 (x, -0.17, z - d - 0.075)], 0.025, 0.004)
        p.buckle((x, 0.12, z - d - 0.026))
        # Boczne taśmy ściągające.
        for y in (0.16, -0.03):
            p.strap([(0.17 * s, y, z - 0.02), (0.175 * s, y, z - d - 0.01)], 0.02, 0.004)
    # Uchwyt na górze, pętla na dole.
    p.strap([(-0.05, 0.37, z - 0.03), (0, 0.40, z - 0.03), (0.05, 0.37, z - 0.03)], 0.025, 0.006)
    p.box((0, -0.22, z - d - 0.005), (0.12, 0.025, 0.008), WEB, bevel=0)
    p.harness(top_y=0.26, bottom_y=-0.21)
    return p.finish()


def assault_pack():
    p = Part('Backpack_AssaultPack')
    d, z = 0.17, BACK - 0.005
    p.box((0, 0.06, z - d / 2), (0.28, 0.44, d), FABRIC, cuts=3, bulge=0.032)
    front = z - d - 0.01
    # Suwak dookoła (clamshell) i dwa uchwyty suwaka.
    zl = z - d * 0.35
    p.zipper([(-0.14, -0.15, zl), (-0.145, 0.15, zl), (-0.11, 0.27, zl), (0.11, 0.27, zl), (0.145, 0.15, zl), (0.14, -0.15, zl)])
    for x in (-0.06, 0.06): p.box((x, 0.28, zl), (0.012, 0.03, 0.006), HW, bevel=0)
    # Kieszeń administracyjna u góry.
    p.box((0, 0.20, front - 0.012), (0.22, 0.12, 0.035), FABRIC, cuts=1, bulge=0.06)
    p.zipper([(-0.10, 0.255, front - 0.03), (0.10, 0.255, front - 0.03)])
    # MOLLE na przodzie: 5 rzędów, i po 3 na bokach.
    p.molle(front, -0.12, 0.12, 0.13, 5)
    for s in (-1, 1):
        p.side_molle(0.14 * s + 0.005 * s, z - 0.02, z - d + 0.02, 0.15, 3, s)
        # Boczna taśma kompresyjna z klamrą.
        p.strap([(0.15 * s, -0.05, z - 0.01), (0.155 * s, -0.05, z - d / 2), (0.15 * s, -0.05, front + 0.005)], 0.02, 0.004)
        p.buckle((0.157 * s, -0.05, z - d / 2), 0.008, 0.022)
    # Uchwyt.
    p.strap([(-0.05, 0.27, z - 0.03), (0, 0.305, z - 0.04), (0.05, 0.27, z - 0.03)], 0.025, 0.007)
    p.harness(top_y=0.24, bottom_y=-0.15)
    return p.finish()


def zipperfox():
    p = Part('Backpack_Zipperfox40')
    d, z = 0.22, BACK - 0.005
    p.box((0, 0.04, z - d / 2), (0.32, 0.52, d), FABRIC, cuts=3, bulge=0.032)
    front = z - d - 0.01
    # Zamek „lisi”: kieszeń przednia otwierana dookoła, oraz główny clamshell.
    zl = z - d * 0.3
    p.zipper([(-0.16, -0.20, zl), (-0.165, 0.18, zl), (-0.12, 0.30, zl), (0.12, 0.30, zl), (0.165, 0.18, zl), (0.16, -0.20, zl)])
    p.box((0, 0.0, front - 0.015), (0.27, 0.36, 0.04), FABRIC, cuts=2, bulge=0.04)
    p.zipper([(-0.13, -0.17, front - 0.036), (-0.135, 0.15, front - 0.036), (0.135, 0.15, front - 0.036), (0.13, -0.17, front - 0.036)])
    for x in (-0.04, 0.04): p.box((x, 0.16, front - 0.037), (0.012, 0.03, 0.006), HW, bevel=0)
    # MOLLE: 6 rzędów na kieszeni przedniej, 4 na bokach.
    p.molle(front - 0.035, -0.12, 0.12, 0.12, 6)
    for s in (-1, 1):
        p.side_molle(0.16 * s + 0.005 * s, z - 0.02, z - d + 0.02, 0.20, 4, s)
        for y in (0.22, -0.16):
            p.strap([(0.16 * s, y, z - 0.01), (0.168 * s, y, z - d / 2), (0.16 * s, y, front + 0.002)], 0.02, 0.004)
            p.buckle((0.17 * s, y, z - d / 2), 0.008, 0.022)
    # Uchwyt i pętle na dole.
    p.strap([(-0.05, 0.30, z - 0.03), (0, 0.335, z - 0.04), (0.05, 0.30, z - 0.03)], 0.025, 0.007)
    for x in (-0.08, 0.08): p.box((x, -0.225, front + 0.03), (0.025, 0.02, 0.04), WEB, bevel=0)
    p.harness(top_y=0.25, bottom_y=-0.21, hip_belt=True)
    return p.finish()


if __name__ == '__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials()
    os.makedirs(out_dir, exist_ok=True)
    built = [alice_large(), bundeswehr(), assault_pack(), zipperfox()]
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, 'Backpacks.blend'))
    for ob in built:
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        for ch in ob.children: ch.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, ob.name + '.fbx'), use_selection=True, object_types={'MESH'},
                                 apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                                 mesh_smooth_type='FACE', use_mesh_modifiers=True)
        bb = [o.matrix_world @ Vector(c) for o in (ob, *ob.children) for c in o.bound_box]
        print(ob.name, 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons),
              'Unity x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f' % (min(v.x for v in bb), max(v.x for v in bb), min(v.z for v in bb),
                                                               max(v.z for v in bb), min(v.y for v in bb), max(v.y for v in bb)),
              'mats', sorted({p.material_index for p in ob.data.polygons}))
