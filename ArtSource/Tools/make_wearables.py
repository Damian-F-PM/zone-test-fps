"""
Ubrania i kamizelki (placeholdery PSX) skórowane na szkielecie BaseBody: koszula, kurtka, spodnie, ogrodniczki,
plate carrier, chest rig. Uruchom:
    python -I make_wearables.py <BaseBody_Fitted.blend> <katalog_fbx> <katalog_blend>
(moduł bpy; albo blender -b -P make_wearables.py -- <...>).

Jak powstają:
- ubrania to powłoka z siatki ciała: kopia trójkątów ze stref, które ubranie zakrywa, przycięta płaszczyznami
  (dół, mankiety, pas) i odsunięta od skóry wzdłuż normalnej o grubość warstwy (jak ClothingShell w grze, ale w Blenderze,
  z detalami: kołnierz, mankiety, listwa, kieszenie, pas, klamry);
- kamizelki to bryły modelowane wokół tułowia (pomiary promieniami do ciała), bez ładownic na slotach (te dokłada gra);
- wagi wszystkich wierzchołków przenoszone z ciała: najbliższy punkt powierzchni ciała, interpolacja wag trójkąta
  (jak Data Transfer „Nearest Face Interpolated”), max 4 kości na wierzchołek; kamizelki tylko z kości tułowia i obojczyków.
Każdy FBX ma pełny szkielet (te same kości co BaseBody.fbx) i jedną siatkę; gra przepina ją na szkielet manekina
(Editor: WearableModelBinder), więc ubranie idzie za animacją.

Grubości warstw (od skóry, m): koszula 0.010, spodnie 0.013, ogrodniczki 0.016, kurtka 0.024,
plate carrier od 0.030 (miejsce na kurtkę), chest rig od 0.030.
Sloty materiałów jak w grze: 0 tkanina (GreyboxColor definicji), 1 ciemniej (szwy, mankiety, taśmy), 2 okucia (guziki, suwaki, klamry).
"""
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
BODY_BLEND, FBX_DIR, BLEND_DIR = args[0], args[1], args[2]

TORSO = {'Hips', 'Spine', 'Chest', 'UpperChest', 'LeftShoulder', 'RightShoulder'}


# ---------------------------------------------------------------- ciało

class Body:
    def __init__(self, ob):
        self.ob = ob
        me = ob.data
        self.me = me
        self.groups = {g.index: g.name for g in ob.vertex_groups}
        self.vw = [{self.groups[g.group]: g.weight for g in v.groups if g.weight > 0} for v in me.vertices]
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        self.tri = [[v.index for v in f.verts] for f in bm.faces]
        self.co = [v.co.copy() for v in bm.verts]
        self.bvh = BVHTree.FromBMesh(bm)
        bm.free()

    def weights_at(self, p, allowed=None):
        loc, nrm, fi, d = self.bvh.find_nearest(p)
        ids = self.tri[fi]
        bary = poly_3d_calc([self.co[i] for i in ids], loc)
        w = {}
        for i, b in zip(ids, bary):
            for n, x in self.vw[i].items():
                if allowed is not None and n not in allowed:
                    continue
                w[n] = w.get(n, 0.0) + x * b
        if not w and allowed is not None:  # nic z dozwolonych: najbliższa kość tułowia po wysokości
            z = p.z
            w = {'Hips': 1.0} if z < 1.1 else {'Spine': 1.0} if z < 1.25 else {'Chest': 1.0} if z < 1.4 else {'UpperChest': 1.0}
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        s = sum(x for _, x in top)
        return {n: x / s for n, x in top if x / s > 0.01}

    def surface(self, origin, direction, max_dist=2.0):
        """Promień do ciała (Blender): punkt i normalna albo (None, None)."""
        loc, nrm, fi, d = self.bvh.ray_cast(Vector(origin), Vector(direction).normalized(), max_dist)
        return loc, nrm

    def radial(self, z, angle_deg, cx=0.0, cy=0.0, clearance=0.0):
        """Punkt powierzchni tułowia na wysokości z w kierunku kąta (0 = przód +Y, 90 = prawa +X), odsunięty o clearance."""
        a = math.radians(angle_deg)
        d = Vector((math.sin(a), math.cos(a), 0))
        origin = Vector((cx, cy, z)) + d * 0.6
        loc, nrm = self.surface(origin, -d, 1.0)
        if loc is None:
            return Vector((cx, cy, z)) + d * (0.12 + clearance)
        return loc + d * clearance


def skin(ob, body, arm, allowed=None, shell_weights=()):
    """
    Wagi + modyfikator Armature, rodzic = szkielet. Wierzchołki powłoki (pierwsze w siatce) mają wagi skopiowane z ciała
    (te same wierzchołki, przecięcia interpolowane), reszta (detale) z najbliższego punktu ciała.
    """
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = {}
    mw = ob.matrix_world
    for v in ob.data.vertices:
        w = shell_weights[v.index] if v.index < len(shell_weights) else body.weights_at(mw @ v.co, allowed)
        for n, x in w.items():
            if n not in groups:
                groups[n] = ob.vertex_groups.new(name=n)
            groups[n].add([v.index], x, 'REPLACE')
    ob.parent = arm
    m = ob.modifiers.new('Armature', 'ARMATURE')
    m.object = arm


# ---------------------------------------------------------------- powłoka z ciała

def shell_from_body(body, keep_face, planes, offset, part=None):
    """
    Kopia siatki ciała: przecięcia płaszczyznami (co, no): zostaje strona przeciwna do normalnej, potem
    usunięte trójkąty, dla których keep_face(środek) == False, i odsunięcie wzdłuż normalnej (stała grubość).
    Wagi wierzchołków powłoki (z ciała, przed odsunięciem) trafiają do part.shell_weights w kolejności wierzchołków.
    """
    bm = bmesh.new()
    bm.from_mesh(body.me)
    for co, no in planes:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(co), plane_no=Vector(no), clear_outer=True)
    bad = [f for f in bm.faces if not keep_face(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=bad, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    # Przepisanie do świeżego bmesh: po usuwaniu nowe elementy zajmowałyby wolne miejsca w puli i mieszały kolejność
    # wierzchołków (a wagi powłoki są zapisane po kolejności).
    tmp = bpy.data.meshes.new('tmp_shell')
    bm.to_mesh(tmp)
    bm.free()
    bm = bmesh.new()
    bm.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)
    # Wagi przed odsunięciem: wierzchołek leży na powierzchni ciała, więc interpolacja z trójkąta daje dokładnie wagi
    # wierzchołka ciała (albo interpolację na krawędzi dla wierzchołków z przecięć; bisect nie interpoluje warstwy deform).
    if part is not None:
        part.shell_weights = [body.weights_at(v.co) for v in bm.verts]
    for layer in list(bm.verts.layers.deform.values()):
        bm.verts.layers.deform.remove(layer)
    inflate(bm, offset)
    for f in bm.faces:
        f.material_index = C.FABRIC
    return bm


def inflate(bm, offset):
    bm.normal_update()
    moves = []
    for v in bm.verts:
        n = Vector()
        for f in v.link_faces:
            n += f.normal * f.calc_area()
        if n.length < 1e-9:
            moves.append(Vector())
            continue
        n.normalize()
        c = max(0.55, min(n.dot(f.normal) for f in v.link_faces))
        off = offset(v.co) if callable(offset) else offset
        moves.append(n * off / c)
    for v, m in zip(bm.verts, moves):
        v.co += m


def boundary_loops(bm):
    edges = {e for e in bm.edges if e.is_boundary}
    loops = []
    while edges:
        e = edges.pop()
        loop = [e.verts[0], e.verts[1]]
        while True:
            nxt = [x for x in loop[-1].link_edges if x in edges]
            if not nxt:
                break
            x = nxt[0]
            edges.discard(x)
            v = x.other_vert(loop[-1])
            if v is loop[0]:
                break
            loop.append(v)
        loops.append(loop)
    return loops


def band(part_bm, loop, width, thick, mat, outward=False, lean=0.0, inset=0.002):
    """Opaska wzdłuż brzegu (mankiet, pas, kołnierz). outward: wychodzi poza brzeg (kołnierz)."""
    pts, frames = [], []
    for i, v in enumerate(loop):
        n = v.normal.copy() if v.normal.length > 0 else Vector((0, 0, 1))
        inner = [e.other_vert(v) for e in v.link_edges if not e.is_boundary]
        u = Vector()
        for w in inner:
            u += (w.co - v.co)
        u = (u - n * u.dot(n))
        u = u.normalized() if u.length > 1e-6 else Vector((0, 0, -1))
        if outward:
            u = (-u + n * lean).normalized()
        pts.append(v.co.copy())
        frames.append((n, u))
    bm = bmesh.new()
    rings = []
    for p, (n, u) in zip(pts, frames):
        rings.append([bm.verts.new(p - n * inset), bm.verts.new(p + n * thick), bm.verts.new(p + u * width + n * thick),
                      bm.verts.new(p + u * width - n * inset)])
    m = len(rings)
    for i in range(m):
        r0, r1 = rings[i], rings[(i + 1) % m]
        for k in range(4):
            try:
                bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    merge(part_bm, bm, mat)


def merge(dst, src, mat):
    tmp = bpy.data.meshes.new('tmp')
    src.to_mesh(tmp)
    for p in tmp.polygons:
        p.material_index = mat
    dst.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)
    src.free()


def on_surface(body, p_unity, toward_unity=None, gap=0.0):
    """Punkt Unity rzutowany na ciało wzdłuż kierunku (domyślnie od osi tułowia/kończyny w stronę punktu)."""
    p = C.B(p_unity)
    if toward_unity is None:
        d = Vector((p.x, p.y, 0))  # od pionowej osi tułowia
    else:
        d = C.B(toward_unity)  # kierunek, w który patrzy powierzchnia (na zewnątrz)
    d = d.normalized()
    loc, nrm = body.surface(p + d * 0.4, -d, 1.0)
    if loc is None:
        return p, d
    return loc + nrm * gap, nrm


def patch(part, body, at, size, normal_gap, mat=C.FABRIC, flap=None, button=True, up=None, toward=None):
    """Kieszeń naszyta: płaski klocek na powierzchni ciała (Unity: środek, rozmiar w, h, grubość), z klapą i guzikiem."""
    loc, nrm = on_surface(body, at, toward, gap=normal_gap)
    n = nrm.normalized()
    upv = Vector((0, 0, 1)) if up is None else C.B(up)
    x = upv.cross(n).normalized()
    y = n.cross(x).normalized()
    R = Matrix((x, y, n)).transposed()  # kolumny: szerokość, wysokość, grubość (Blender)
    w, h, t = size

    def blk(center_local, sz, m, bulge=0.0, cuts=0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        if cuts:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
        for v in bm.verts:
            c = v.co
            if bulge and c.z > 0.49:
                c.z *= 1 + bulge * (1 - max(abs(c.x), abs(c.y)) * 2)
            v.co = loc + R @ Vector((c.x * sz[0] + center_local[0], c.y * sz[1] + center_local[1], c.z * sz[2] + center_local[2]))
        merge(part.bm, bm, m)

    blk((0, 0, t / 2), (w, h, t), mat, bulge=0.5, cuts=1)
    if flap:
        fh = h * 0.32
        blk((0, h / 2 - fh / 2 + 0.006, t + 0.003), (w + 0.008, fh, 0.006), flap)
        if button:
            blk((0, h / 2 - fh + 0.008, t + 0.007), (0.012, 0.012, 0.005), C.HW)


# ---------------------------------------------------------------- ubrania

def dominant(body, p):
    w = body.weights_at(p)
    return max(w.items(), key=lambda kv: kv[1])[0] if w else ''


def shirt(body, mats):
    p = C.Part('Clothing_Shirt')
    off = 0.010
    keep = lambda c: dominant(body, c) not in ('Neck', 'Head') and not dominant(body, c).endswith('Hand')
    bm = shell_from_body(body, keep, [((0, 0, 0.95), (0, 0, -1)), ((0.70, 0, 0), (1, 0, 0)), ((-0.70, 0, 0), (-1, 0, 0))], off, p)
    p.main.free()
    p.main = p.bm = bm
    for loop in boundary_loops(bm):
        zs = [v.co.z for v in loop]
        xs = [abs(v.co.x) for v in loop]
        if min(zs) > 1.45 and max(xs) < 0.2:  # dekolt: kołnierz wyłożony
            band(bm, loop, 0.03, 0.006, C.WEB, outward=True, lean=0.5)
        elif max(xs) > 0.6:  # mankiety
            band(bm, loop, 0.045, 0.005, C.WEB)
        else:  # dół koszuli (schowany w spodniach)
            band(bm, loop, 0.02, 0.004, C.FABRIC)
    # Listwa z guzikami na środku przodu.
    for z0, z1 in ((0.96, 1.52),):
        pts = []
        for k in range(8):
            z = z0 + (z1 - z0) * k / 7
            loc, nrm = on_surface(body, (0, z, 0.3), (0, 0, 1), gap=off + 0.002)
            pts.append((loc.x, loc.z, loc.y))
        p.strap(pts, 0.03, 0.004, C.WEB, side=Vector((1, 0, 0)))
        for k in range(1, 7):
            z = z0 + (z1 - z0) * k / 7
            loc, nrm = on_surface(body, (0, z, 0.3), (0, 0, 1), gap=off + 0.006)
            p.box((loc.x, loc.z, loc.y), (0.01, 0.01, 0.004), C.HW)
    # Kieszeń na piersi (ItemCatalogBuilder: Chest -0.08, 0.12, 0.14 => świat y 1.37).
    patch(p, body, (-0.08, 1.38, 0.14), (0.10, 0.12, 0.012), off, C.FABRIC, flap=C.WEB)
    # Pagony.
    for s in (-1, 1):
        loc, nrm = on_surface(body, (0.17 * s, 1.60, 0.0), (0, 1, 0), gap=off + 0.002)
        p.box((loc.x, loc.z, loc.y), (0.11, 0.006, 0.035), C.WEB)
    return p


def jacket(body, mats):
    p = C.Part('Clothing_Jacket')
    off = 0.024
    keep = lambda c: dominant(body, c) not in ('Neck', 'Head') and not dominant(body, c).endswith('Hand')
    # Tułów ucięty nad kroczem, niżej poła kurtki jako rura wyciągnięta z brzegu (nie obciska nóg).
    bm = shell_from_body(body, keep, [((0, 0, 0.98), (0, 0, -1)), ((0.71, 0, 0), (1, 0, 0)), ((-0.71, 0, 0), (-1, 0, 0))],
                         lambda co: off + (0.010 if co.z < 1.08 else 0.0), p)
    p.main.free()
    p.main = p.bm = bm
    hem = [l for l in boundary_loops(bm) if max(v.co.z for v in l) < 1.05]
    for loop in hem:
        c = sum((v.co for v in loop), Vector()) / len(loop)
        new = []
        for v in loop:
            r = Vector((v.co.x - c.x, v.co.y - c.y, 0))
            new.append(bm.verts.new(v.co + r.normalized() * 0.012 + Vector((0, 0, -0.13))))
        for i in range(len(loop)):
            j = (i + 1) % len(loop)
            try:
                f = bm.faces.new((loop[i], loop[j], new[j], new[i]))
                f.material_index = C.FABRIC
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    for loop in boundary_loops(bm):
        zs = [v.co.z for v in loop]
        xs = [abs(v.co.x) for v in loop]
        if min(zs) > 1.45 and max(xs) < 0.2:  # stójka
            band(bm, loop, 0.045, 0.010, C.FABRIC, outward=True, lean=0.15)
        elif max(xs) > 0.6:  # mankiety ze ściągaczem
            band(bm, loop, 0.05, 0.008, C.WEB)
        else:  # dół ze ściągaczem
            band(bm, loop, 0.04, 0.008, C.WEB)
    # Zamek główny i kryta listwa.
    pts = []
    for k in range(10):
        z = 0.86 + (1.60 - 0.86) * k / 9
        loc, nrm = on_surface(body, (0, z, 0.3), (0, 0, 1), gap=off + 0.003)
        pts.append((loc.x - 0.012, loc.z, loc.y))
    p.strap(pts, 0.04, 0.006, C.FABRIC)
    p.zipper([(x + 0.03, y, z + 0.001) for x, y, z in pts])
    p.box((pts[-1][0] + 0.03, pts[-1][1] - 0.04, pts[-1][2] + 0.004), (0.012, 0.035, 0.006), C.HW)
    # Kieszenie: dwie na brzuchu (Abdomen ±0.09, 0.04, 0.14 => y 1.14), piersiowa prawa (Chest 0.08, 0.18 => y 1.43).
    for s in (-1, 1):
        patch(p, body, (0.10 * s, 1.06, 0.14), (0.15, 0.17, 0.016), off, C.FABRIC, flap=C.FABRIC)
    patch(p, body, (0.09, 1.40, 0.16), (0.11, 0.13, 0.016), off, C.FABRIC, flap=C.FABRIC)
    # Kieszeń na rękawie (lewe ramię) i nałokietniki.
    for s in (-1, 1):
        patch(p, body, (0.30 * s, 1.50, 0.0), (0.08, 0.09, 0.012), off, C.FABRIC, flap=C.WEB, up=(-s, 0, 0), toward=(0, 0.3, 1))
        patch(p, body, (0.46 * s, 1.50, 0.0), (0.10, 0.09, 0.008), off, C.WEB, up=(-s, 0, 0), button=False, toward=(0, 0, -1))
    # Pagony.
    for s in (-1, 1):
        loc, nrm = on_surface(body, (0.17 * s, 1.62, 0.0), (0, 1, 0), gap=off + 0.003)
        p.box((loc.x, loc.z, loc.y), (0.12, 0.008, 0.04), C.WEB)
    return p


def legs_keep(body, top):
    def k(c):
        d = dominant(body, c)
        return c.z < top and not d.endswith('Foot') and not d.endswith('Toes') and ('Leg' in d or d == 'Hips' or d == 'Spine')
    return k


def pants(body, mats):
    p = C.Part('Clothing_PantsCargo')
    off = 0.013
    bm = shell_from_body(body, legs_keep(body, 1.06), [((0, 0, 1.05), (0, 0, 1)), ((0, 0, 0.11), (0, 0, -1))],
                         lambda co: off + (0.008 if 0.45 < co.z < 0.92 else 0.0), p)  # nogawki luźniejsze
    p.main.free()
    p.main = p.bm = bm
    for loop in boundary_loops(bm):
        zs = [v.co.z for v in loop]
        if min(zs) > 0.95:  # pas
            band(bm, loop, 0.045, 0.006, C.FABRIC)
            band(bm, loop, 0.032, 0.012, C.WEB, inset=-0.004)  # pasek
        else:  # dół nogawki (ściągacz)
            band(bm, loop, 0.04, 0.007, C.WEB)
    # Klamra paska i rozporek.
    loc, nrm = on_surface(body, (0, 1.035, 0.3), (0, 0, 1), gap=off + 0.016)
    p.box((loc.x, loc.z, loc.y), (0.05, 0.04, 0.008), C.HW)
    pts = []
    for k in range(4):
        z = 0.90 + 0.11 * k / 3
        loc, nrm = on_surface(body, (0.02, z, 0.3), (0, 0, 1), gap=off + 0.002)
        pts.append((loc.x, loc.z, loc.y))
    p.strap(pts, 0.03, 0.003, C.WEB)
    # Kieszenie biodrowe (Hips ±0.17, 0.03, 0.04): skośne wejście jako taśma.
    for s in (-1, 1):
        a, _ = on_surface(body, (0.11 * s, 1.03, 0.10), (0.4 * s, 0, 1), gap=off + 0.002)
        b, _ = on_surface(body, (0.16 * s, 0.92, 0.06), (1 * s, 0, 0.5), gap=off + 0.002)
        p.strap([(a.x, a.z, a.y), (b.x, b.z, b.y)], 0.012, 0.004, C.WEB)
        # Cargo na udzie z boku (LeftUpperLeg -0.10, -0.20, 0.02 => świat x -0.20, y 0.75).
        patch(p, body, (0.17 * s, 0.70, 0.02), (0.14, 0.17, 0.02), off + 0.006, C.FABRIC, flap=C.WEB, up=(0, 1, 0))
        # Wzmocnienia kolan.
        patch(p, body, (0.10 * s, 0.50, 0.08), (0.11, 0.14, 0.006), off + 0.004, C.WEB, button=False)
        # Kieszonka tylna.
        patch(p, body, (0.08 * s, 0.94, -0.12), (0.12, 0.13, 0.008), off, C.FABRIC, flap=C.WEB)
    return p


def overalls(body, mats):
    p = C.Part('Clothing_Overalls')
    off = 0.016

    def keep(c):
        d = dominant(body, c)
        if c.z < 1.05:
            return legs_keep(body, 1.06)(c)
        return c.z < 1.40 and abs(c.x) < 0.125 and c.y > 0.02 and d in ('Spine', 'Chest', 'Hips')  # śliniak z przodu

    bm = shell_from_body(body, keep, [((0, 0, 0.11), (0, 0, -1))],
                         lambda co: off + (0.008 if 0.45 < co.z < 0.92 else 0.0), p)
    p.main.free()
    p.main = p.bm = bm
    for loop in boundary_loops(bm):
        zs = [v.co.z for v in loop]
        if max(zs) < 0.3:
            band(bm, loop, 0.035, 0.006, C.WEB)
        else:
            band(bm, loop, 0.022, 0.005, C.WEB)  # obszycie śliniaka i pasa z tyłu
    # Kieszeń na brzuchu (Abdomen 0, 0.07, 0.13) i kieszonka na piersi (Chest -0.08, 0.18).
    patch(p, body, (0, 1.17, 0.13), (0.17, 0.12, 0.012), off, C.FABRIC, flap=None)
    patch(p, body, (-0.06, 1.31, 0.14), (0.07, 0.08, 0.008), off + 0.012, C.WEB, button=False)
    # Szelki: od rogów śliniaka przez bark, krzyż na plecach, do pasa z tyłu.
    for s in (-1, 1):
        pts = []
        for ang, x in ((0, 0.09), (30, 0.095), (60, 0.10), (90, 0.10), (120, 0.10), (150, 0.08)):
            q = shoulder_arc(body, x * s, ang, off + 0.006)
            if q is not None:
                pts.append(to_u(q))
        for z, x in ((1.36, 0.04), (1.22, -0.03), (1.08, -0.09)):
            q = body.radial(z, 180, cx=x * s, clearance=off + 0.006)
            pts.append(to_u(Vector((x * s, q.y, z))))
        p.strap(pts, 0.04, 0.005, C.FABRIC)
        loc, nrm = on_surface(body, (0.09 * s, 1.37, 0.3), (0, 0, 1), gap=off + 0.012)
        p.box((loc.x, loc.z, loc.y), (0.045, 0.035, 0.008), C.HW)
    # Kieszenie biodrowe.
    for s in (-1, 1):
        patch(p, body, (0.15 * s, 0.98, 0.06), (0.12, 0.14, 0.008), off, C.FABRIC, up=(0, 1, 0))
        patch(p, body, (0.10 * s, 0.50, 0.08), (0.11, 0.15, 0.006), off + 0.004, C.WEB, button=False)
    return p


# ---------------------------------------------------------------- kamizelki

def shoulder_arc(body, x, ang, clearance, cz=1.40):
    """Punkt na łuku przez bark w płaszczyźnie x = const: kąt 0 = przód, 90 = góra, 180 = tył (Blender)."""
    a = math.radians(ang)
    d = Vector((0, math.cos(a), math.sin(a)))
    c = Vector((x, 0.0, cz))
    loc, nrm = body.surface(c + d * 0.6, -d, 1.0)
    return None if loc is None else loc + d * clearance


def torso_ring(body, z, clearance, a0, a1, n, cx=0.0, cy=0.0):
    return [body.radial(z, a0 + (a1 - a0) * i / (n - 1), cx, cy, clearance) for i in range(n)]


def to_u(v):
    return (v.x, v.z, v.y)


def plate_bag(p, body, front, z0, z1, w, inner_gap, thick, shooters=0.035):
    """Torba na płytę: płyta „shooter's cut” (ścięte górne rogi), lekko odchylona wg ciała. front: +1 przód, -1 tył."""
    zc = (z0 + z1) / 2
    ang = 0 if front > 0 else 180
    surf = max((body.radial(z, ang, clearance=0).y * front for z in (z0 + 0.03, zc, z1 - 0.06)))
    yi = (surf + inner_gap) * front
    yo = yi + thick * front
    h = z1 - z0
    # Obrys płyty (x, z) z ściętymi górnymi rogami.
    outline = [(-w / 2, z0), (w / 2, z0), (w / 2, z1 - shooters * 1.4), (w / 2 - shooters, z1), (-w / 2 + shooters, z1), (-w / 2, z1 - shooters * 1.4)]
    bm = bmesh.new()
    a = [bm.verts.new((x, yi, z)) for x, z in outline]
    b = [bm.verts.new((x * 0.97, yo, z0 + (z - z0) * 0.985 + 0.002)) for x, z in outline]
    bm.faces.new(a[::-1] if front > 0 else a)
    bm.faces.new(b if front > 0 else b[::-1])
    for i in range(len(a)):
        j = (i + 1) % len(a)
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    merge(p.bm, bm, C.FABRIC)
    return yi, yo


def plate_carrier(body, mats):
    p = C.Part('Gear_PlateCarrier')
    w = 0.27
    yf_i, yf_o = plate_bag(p, body, +1, 1.13, 1.47, w, 0.028, 0.030)
    yb_i, yb_o = plate_bag(p, body, -1, 1.10, 1.47, w + 0.01, 0.022, 0.020)  # tył cieńszy: plecak przylega przy z = -0.17
    # MOLLE: przód 4 rzędy pod panelem administracyjnym, tył 6 rzędów (Unity: z = y Blendera).
    p.molle(yf_o, -0.12, 0.12, 1.30, 4, toward=+1)
    p.box((0, 1.38, yf_o + 0.004), (0.20, 0.10, 0.008), C.WEB)  # rzep / panel admin
    p.molle(yb_o, -0.125, 0.125, 1.40, 6, toward=-1)
    # Uchwyt ewakuacyjny na górze pleców.
    p.strap([(-0.05, 1.47, yb_o + 0.004), (0, 1.49, yb_o - 0.002), (0.05, 1.47, yb_o + 0.004)], 0.03, 0.008, C.WEB)
    # Pas (cummerbund) od krawędzi przodu do tyłu, po bokach tułowia, z MOLLE.
    for s in (-1, 1):
        ring = [body.radial(1.19, a, clearance=0.032) for a in range(int(45 * s), int(150 * s), int(15 * s))]
        pts = [Vector((w / 2 * s - 0.01 * s, yf_i + 0.015, 1.19))] + ring + [Vector(((w + 0.01) / 2 * s - 0.01 * s, yb_i - 0.012, 1.19))]
        prof = [(0.0, 0.085), (0.0, -0.085), (0.012, -0.085), (0.012, 0.085)]
        p.sweep([to_u(v) for v in pts], [(u, v) for v, u in prof], C.FABRIC, side=Vector((0, 1, 0)))
        for k, zz in enumerate((1.24, 1.19, 1.14)):
            r2 = [body.radial(zz, a, clearance=0.047) for a in range(int(60 * s), int(140 * s), int(16 * s))]
            p.sweep([to_u(v) for v in r2], [(0.0125, 0.003), (-0.0125, 0.003), (-0.0125, -0.003), (0.0125, -0.003)], C.WEB,
                    side=Vector((0, 1, 0)))
        # Szelki z podkładką: od górnych rogów przodu przez bark do tyłu.
        pts = []
        for ang in (0, 30, 60, 90, 120, 150, 180):
            a = math.radians(ang)
            d = Vector((0, math.cos(a), math.sin(a)))
            c = Vector((0.095 * s, 0.0, 1.40))
            loc, nrm = body.surface(c + d * 0.6, -d, 1.0)
            if loc is None:
                continue
            q = loc + d * (0.03 if 30 <= ang <= 150 else 0.0)
            if ang == 0:
                q = Vector((0.095 * s, yf_i + 0.01, 1.46))
            if ang == 180:
                q = Vector((0.095 * s, yb_i - 0.01, 1.46))
            pts.append(to_u(q))
        p.sweep(pts, [(0.035, 0.008), (-0.035, 0.008), (-0.035, -0.008), (0.035, -0.008)], C.FABRIC, side=Vector((1, 0, 0)))
        p.strap([(x, y, z) for x, y, z in pts[1:-1]], 0.025, 0.022, C.WEB)
        # Klamra pasa z przodu.
        p.box((w / 2 * s + 0.01 * s, 1.19, yf_i + 0.01), (0.03, 0.05, 0.03), C.HW)
    return p


def chest_rig(body, mats):
    p = C.Part('Gear_ChestRig')
    # Panel: góra pod mostkiem, dół na brzuchu; przylega z zapasem na kurtkę.
    pz0, pz1, pw = 1.08, 1.40, 0.34
    rows = [body.radial(z, 0, clearance=0.030).y for z in (pz0, 1.2, 1.3, pz1)]
    yi = max(rows)
    yo = yi + 0.014
    p.box((0, (pz0 + pz1) / 2, (yi + yo) / 2), (pw, pz1 - pz0, yo - yi), C.FABRIC, rot=None)
    # Trzy ładownice na magazynki (anchor: Chest ±0.10/0, 0.07, 0.19 => środek y 1.32).
    for x in (-0.10, 0.0, 0.10):
        p.box((x, 1.30, yo + 0.03), (0.085, 0.15, 0.06), C.FABRIC, cuts=1, bulge=0.05)
        p.box((x, 1.37, yo + 0.032), (0.088, 0.02, 0.064), C.WEB)  # obszycie
        for k in (-0.02, 0.02):  # wystające magazynki
            p.box((x + k, 1.395, yo + 0.03), (0.022, 0.03, 0.055), C.HW)
        p.box((x, 1.40, yo + 0.03), (0.06, 0.008, 0.066), C.WEB)  # gumka
    # Dwie małe kieszonki niżej (Abdomen ±0.09, 0.06, 0.16 => y 1.16).
    for s in (-1, 1):
        p.box((0.11 * s, 1.15, yo + 0.022), (0.10, 0.08, 0.044), C.FABRIC, cuts=1, bulge=0.05)
        p.box((0.11 * s, 1.185, yo + 0.046), (0.104, 0.028, 0.006), C.WEB)
        p.box((0.11 * s, 1.172, yo + 0.05), (0.012, 0.012, 0.004), C.HW)
    # Szelki X: od górnych rogów panelu przez barki, krzyż na plecach, do pasa.
    for s in (-1, 1):
        pts = [(0.15 * s, pz1 - 0.01, yi + 0.006)]
        for ang in (30, 60, 90, 120, 150):
            a = math.radians(ang)
            d = Vector((0, math.cos(a), math.sin(a)))
            c = Vector((0.12 * s, 0.0, 1.40))
            loc, nrm = body.surface(c + d * 0.6, -d, 1.0)
            if loc is not None:
                pts.append(to_u(loc + d * 0.032))
        for z, x in ((1.40, 0.07), (1.28, 0.0), (1.16, -0.08), (1.10, -0.13)):
            q = body.radial(z, 180 - 0 * s, cx=x * s, clearance=0.032)
            pts.append(to_u(Vector((x * s, q.y, z))))
        p.strap(pts, 0.04, 0.008, C.WEB)
        # Pas dookoła pleców na wysokości dołu panelu.
        ring = [body.radial(1.12, a, clearance=0.03) for a in range(int(70 * s), int(181 * s), int(22 * s))]
        p.strap([(pw / 2 * s, 1.12, yi + 0.005)] + [to_u(v) for v in ring], 0.035, 0.006, C.WEB, side=Vector((0, 1, 0)))
        p.box((pw / 2 * s, 1.12, yi + 0.008), (0.03, 0.04, 0.02), C.HW)
    return p


# ---------------------------------------------------------------- budowa

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm, body_ob, head = C.load_body(BODY_BLEND)
    body = Body(body_ob)
    os.makedirs(FBX_DIR, exist_ok=True)
    os.makedirs(BLEND_DIR, exist_ok=True)
    colors = {  # jak GreyboxColor w ItemCatalogBuilder (podgląd); gra barwi sloty sama
        'Clothing_Shirt': (0.55, 0.52, 0.42), 'Clothing_Jacket': (0.30, 0.33, 0.24), 'Clothing_PantsCargo': (0.33, 0.36, 0.27),
        'Clothing_Overalls': (0.22, 0.30, 0.45), 'Gear_PlateCarrier': (0.26, 0.28, 0.22), 'Gear_ChestRig': (0.40, 0.36, 0.26),
    }
    built = []
    for fn, allowed in ((shirt, None), (jacket, None), (pants, None), (overalls, None), (plate_carrier, TORSO), (chest_rig, TORSO)):
        part = fn(body, None)
        col = colors[part.name]
        mats = C.slot_materials(col, tuple(c * 0.55 for c in col), (0.06, 0.06, 0.06), prefix=part.name + '_')
        ob = part.finish(mats)
        skin(ob, body, arm, allowed, getattr(part, 'shell_weights', ()))
        built.append(ob)
        print(part.name, 'tris', C.tris(ob), 'groups', len(ob.vertex_groups))
        if part.name == 'Gear_PlateCarrier':
            back = [v.co.y for v in ob.data.vertices if abs(v.co.x) < 0.12]
            print('  przód płyty (Unity z):', round(max(v.co.y for v in ob.data.vertices), 3), 'tył (środek):', round(min(back), 3))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, 'Wearables.blend'))
    # Osobny FBX na element: szkielet + jedna siatka (ciało i głowa nie idą do pliku).
    for ob in built:
        C.export_skinned(arm, [ob], os.path.join(FBX_DIR, ob.name + '.fbx'))


if __name__ == '__main__':
    main()
