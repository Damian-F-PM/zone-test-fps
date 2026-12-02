"""
Placeholdery plecaków w stylu PSX (płaskie kolory, bez tekstur) generowane w Blenderze. Uruchom:
    python -I make_backpacks.py <katalog_wyjściowy> [BaseBody_Fitted.blend]
(moduł bpy; albo blender -b -P make_backpacks.py -- <katalog> [ciało]). Z ciałem szelki są prowadzone po jego
powierzchni (promienie), bez niego po zapisanej ścieżce przybliżonej.

Konwencja (wspólna dla wszystkich modeli oporządzenia na plecach):
- współrzędne w układzie Unity kości Chest gracza: x w prawo, y w górę, z do przodu (m);
- pivot modelu = kość Chest; plecak leży za plecami (z < 0), panel przylega przy z = BACK = -0.17
  (za tyłem plate carriera, Gear_PlateCarrier);
- sloty materiałów: 0 = tkanina, 1 = taśmy/MOLLE/szelki, 2 = okucia (klamry, stelaż, suwaki);
- każdy plecak w osobnym FBX; Blender (x, y, z) = (xu, zu, yu) (sprawdzone importem w Unity 6.6);
- szelki są osobnym obiektem <nazwa>_Harness (gra chowa je, gdy plecak leży albo jest w rękach); z przodu leżą
  na przodzie plate carriera (z ok. 0.22), przez bark nad jego szelkami;
- worki tylko lekko wypchnięte (realne proporcje), zwężone ku górze; kieszenie z klapami i klamrami.
"""
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from psx_common import FABRIC, WEB, HW
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
out_dir = args[0]
BODY_BLEND = args[1] if len(args) > 1 else None
BACK = -0.17  # tył plate carriera: tu przylega panel plecaka
CHEST_Y = 1.25  # wysokość kości Chest nad ziemią (manekin)

_body_bvh = None


def body_point(x, ang, clearance, cz=0.15):
    """
    Punkt na łuku przez bark w płaszczyźnie x = const (Unity, względem Chest): kąt 0 = przód, 90 = góra, 180 = tył,
    odsunięty od skóry o clearance. Bez ciała: elipsa przybliżająca tułów.
    """
    a = math.radians(ang)
    if _body_bvh is not None:
        d = Vector((0, math.cos(a), math.sin(a)))
        c = Vector((x, 0.0, CHEST_Y + cz))
        loc, nrm, i, dist = _body_bvh.ray_cast(c + d * 0.6, -d, 1.0)
        if loc is not None:
            q = loc + d * clearance
            return (q.x, q.z - CHEST_Y, q.y)
    r_front, r_back, r_top = 0.14, 0.11, 0.17
    r = r_front if math.cos(a) > 0 else r_back
    return (x, cz + math.sin(a) * (r_top + clearance), math.cos(a) * (r + clearance))


def harness(p, top_y, bottom_y, bottom_x=0.15, sternum=True, hip_belt=False, pad_w=0.065):
    """Szelki: z górnej krawędzi panelu przez bark (nad szelkami kamizelki), po przodzie kamizelki w dół, taśmą pod pachą do dołu plecaka."""
    p.target('_Harness')
    for s in (-1, 1):
        x = 0.105 * s
        arc = [body_point(x, ang, 0.055) for ang in (150, 120, 90, 60, 30)]
        front_z = 0.222
        pad = [(0.085 * s, top_y, BACK - 0.008)] + arc + [(0.11 * s, 0.17, front_z), (0.115 * s, 0.06, front_z), (0.12 * s, -0.04, front_z - 0.004)]
        prof = [(pad_w / 2, 0.009), (-pad_w / 2, 0.009), (-pad_w / 2 * 0.8, -0.009), (pad_w / 2 * 0.8, -0.009)]
        p.sweep(pad, prof, FABRIC, side=Vector((1, 0, 0)))
        # Taśma z regulacją: od dołu szelki pod pachą do dolnego rogu plecaka.
        web = [(0.12 * s, -0.035, front_z - 0.002), (0.15 * s, -0.08, 0.19), (0.19 * s, -0.11, 0.07), (0.20 * s, -0.12, -0.07),
               (bottom_x * s, bottom_y + 0.02, BACK - 0.012)]
        p.strap(web, 0.026, 0.005)
        p.buckle((0.12 * s, -0.045, front_z + 0.004))
        # Taśma podciągania na górze szelki (load lifter).
        p.strap([(0.07 * s, top_y + 0.02, BACK - 0.012), arc[0]], 0.022, 0.004)
    if sternum:
        p.box((0, 0.13, front_z + 0.006), (0.20, 0.018, 0.004), WEB)
        p.buckle((0, 0.13, front_z + 0.01), 0.035, 0.022)
    if hip_belt:
        for s in (-1, 1):
            p.sweep([(0.15 * s, bottom_y + 0.01, BACK - 0.015), (0.20 * s, -0.27, -0.08), (0.18 * s, -0.29, 0.05), (0.09 * s, -0.30, 0.13)],
                    [(0.0, 0.035), (0.0, -0.035), (0.012, -0.035), (0.012, 0.035)], FABRIC, side=Vector((0, 1, 0)))
        p.box((0, -0.30, 0.145), (0.12, 0.025, 0.006), WEB)
        p.buckle((0, -0.30, 0.15), 0.05, 0.032)
    p.target(None)


def flap_pocket(p, x, y, z_back, w, h, d, strap=True, mat_flap=FABRIC):
    """Kieszeń zewnętrzna na ścianie z = z_back (wystaje w -z): worek, klapa na górze, taśma z klamrą."""
    p.box((x, y, z_back - d / 2), (w, h, d), FABRIC, cuts=2, bulge=0.05)
    p.box((x, y + h / 2 - 0.02, z_back - d / 2 - 0.004), (w + 0.01, 0.05, d + 0.012), mat_flap, taper=(1.0, 0.92))
    if strap:
        p.strap([(x, y + h / 2 + 0.005, z_back - d - 0.008), (x, y - h * 0.1, z_back - d - 0.012)], 0.02, 0.003)
        p.buckle((x, y - h * 0.1, z_back - d - 0.015), 0.024, 0.018)


def alice_large():
    """ALICE duży na stelażu LC-1: stelaż z rurek i nerkowcem, worek zwężony ku górze, klapa z taśmami,
    3 duże kieszenie w dolnym rzędzie i 3 małe nad nimi, kieszenie boczne, troki pod spodem."""
    p = C.Part('Backpack_AliceLarge')
    zf = BACK - 0.012  # oś rur stelaża
    for s in (-1, 1):
        p.sweep([(0.15 * s, -0.36, zf + 0.004), (0.155 * s, -0.20, zf), (0.15 * s, 0.10, zf - 0.006), (0.14 * s, 0.30, zf - 0.004),
                 (0.12 * s, 0.33, zf)], [(0.011 * math.cos(a * math.pi / 3), 0.011 * math.sin(a * math.pi / 3)) for a in range(6)], HW)
    for y in (0.27, 0.04):
        p.tube((-0.15, y, zf - 0.004), (0.15, y, zf - 0.004), 0.008)
    # Półka dolna (wyprofilowana), na niej stoi worek.
    p.box((0, -0.36, zf - 0.05), (0.31, 0.012, 0.10), HW)
    p.box((0, 0.20, BACK - 0.004), (0.27, 0.10, 0.008), WEB)  # taśma oparcia
    p.box((0, -0.29, BACK - 0.0), (0.38, 0.09, 0.035), FABRIC, cuts=1, bulge=0.12)  # nerkowiec
    p.strap([(-0.19, -0.29, BACK + 0.005), (-0.20, -0.30, BACK - 0.04), (-0.17, -0.30, zf - 0.03)], 0.03, 0.004)
    p.strap([(0.19, -0.29, BACK + 0.005), (0.20, -0.30, BACK - 0.04), (0.17, -0.30, zf - 0.03)], 0.03, 0.004)
    # Worek: wisi na stelażu, dół nad nerkowcem.
    z0, d = BACK - 0.028, 0.24
    p.box((0, 0.06, z0 - d / 2), (0.42, 0.50, d), FABRIC, cuts=3, bulge=0.05, taper=(0.86, 0.9))
    front = z0 - d
    # Ściągacz u góry i klapa z językiem na przód.
    p.box((0, 0.33, z0 - d / 2), (0.32, 0.04, d * 0.8), FABRIC, cuts=1, bulge=0.08)
    p.box((0, 0.335, z0 - d / 2 - 0.012), (0.40, 0.05, d + 0.05), FABRIC, cuts=2, bulge=0.03, taper=(0.96, 0.96))
    p.box((0, 0.24, front - 0.03), (0.38, 0.16, 0.022), FABRIC, taper=(1.02, 1.0))
    for s in (-1, 1):
        x = 0.12 * s
        p.strap([(x, 0.34, z0 - 0.06), (x, 0.365, z0 - d / 2), (x, 0.33, front - 0.045), (x, 0.17, front - 0.04),
                 (x, 0.085, front - 0.075)], 0.025, 0.004)
        p.buckle((x, 0.10, front - 0.08))
    # Trzy małe kieszenie (górny rząd, pod klapą) i trzy duże (dolny rząd).
    for x in (-0.13, 0.0, 0.13):
        flap_pocket(p, x, 0.07, front, 0.11, 0.10, 0.045, strap=False, mat_flap=FABRIC)
    for x in (-0.14, 0.0, 0.14):
        flap_pocket(p, x, -0.08, front, 0.13, 0.17, 0.085)
    # Pętle (D-ringi) nad kieszeniami.
    for k in range(5):
        p.box((-0.16 + k * 0.08, 0.135, front - 0.004), (0.028, 0.018, 0.006), WEB)
    # Kieszenie boczne.
    for s in (-1, 1):
        p.box((0.225 * s, 0.03, z0 - d / 2), (0.06, 0.16, 0.13), FABRIC, cuts=2, bulge=0.05)
        p.box((0.225 * s, 0.10, z0 - d / 2), (0.066, 0.04, 0.136), FABRIC)
        # Troki pod spodem (na karimatę).
        p.strap([(0.10 * s, -0.19, front + 0.03), (0.10 * s, -0.25, front + 0.02), (0.10 * s, -0.27, z0 - d / 2),
                 (0.10 * s, -0.24, z0 - 0.01)], 0.025, 0.004)
        p.buckle((0.10 * s, -0.255, front + 0.015))
    harness(p, top_y=0.28, bottom_y=-0.33, bottom_x=0.16, hip_belt=False)
    return p


def bundeswehr():
    """Plecak bojowy Bundeswehry (Flecktarn): top-loader z klapą, dwie duże kieszenie boczne z klapami
    (charakterystyczna sylwetka „z uszami”), kieszeń przednia, pionowe taśmy kompresyjne."""
    p = C.Part('Backpack_Bundeswehr')
    d, z = 0.20, BACK - 0.005
    p.box((0, 0.04, z - d / 2), (0.32, 0.52, d), FABRIC, cuts=3, bulge=0.045, taper=(0.92, 0.92))
    front = z - d
    # Kołnierz ze ściągaczem i klapa z kieszonką na suwak.
    p.box((0, 0.31, z - d / 2), (0.27, 0.04, d - 0.03), FABRIC, cuts=1, bulge=0.07)
    p.box((0, 0.335, z - d / 2 - 0.012), (0.33, 0.06, d + 0.05), FABRIC, cuts=2, bulge=0.04)
    p.box((0, 0.29, front - 0.03), (0.31, 0.09, 0.02), FABRIC)
    p.zipper([(-0.12, 0.345, front - 0.025), (0.12, 0.345, front - 0.025)])
    # Kieszeń przednia z klapą.
    flap_pocket(p, 0, -0.09, front, 0.24, 0.22, 0.07, strap=False)
    for s in (-1, 1):
        # Duże kieszenie boczne: wysokie, zaokrąglone u góry, z klapą i klamrą.
        cx = 0.195 * s
        p.box((cx, -0.05, z - d / 2 - 0.01), (0.085, 0.32, 0.16), FABRIC, cuts=2, bulge=0.06, taper=(0.9, 0.85))
        p.box((cx, 0.10, z - d / 2 - 0.01), (0.092, 0.05, 0.155), FABRIC, cuts=1, bulge=0.05)
        p.strap([(cx + 0.045 * s, 0.11, z - d / 2 - 0.01), (cx + 0.048 * s, 0.00, z - d / 2 - 0.01)], 0.02, 0.003, side=Vector((0, 0, 1)))
        p.buckle((cx + 0.05 * s, 0.0, z - d / 2 - 0.01), rot=None)
        # Pionowe taśmy kompresyjne przez klapę i kieszeń przednią.
        x = 0.085 * s
        p.strap([(x, 0.31, z - 0.04), (x, 0.375, z - d / 2), (x, 0.33, front - 0.045), (x, 0.15, front - 0.022),
                 (x, -0.18, front - 0.08)], 0.025, 0.004)
        p.buckle((x, 0.13, front - 0.026))
        # Boczne taśmy ściągające nad kieszeniami.
        p.strap([(0.155 * s, 0.20, z - 0.02), (0.165 * s, 0.20, front + 0.01)], 0.02, 0.004, side=Vector((0, 1, 0)))
    # Uchwyt na górze, pętla na dole.
    p.strap([(-0.05, 0.36, z - 0.03), (0, 0.39, z - 0.03), (0.05, 0.36, z - 0.03)], 0.025, 0.006)
    p.box((0, -0.22, front + 0.01), (0.12, 0.025, 0.01), WEB)
    harness(p, top_y=0.27, bottom_y=-0.21)
    return p


def assault_pack():
    """Mały assault pack (~25 l): zaokrąglona góra, suwak dookoła (clamshell), kieszeń organizacyjna, MOLLE z przodu i na bokach."""
    p = C.Part('Backpack_AssaultPack')
    d, z = 0.17, BACK - 0.005
    p.box((0, 0.05, z - d / 2), (0.28, 0.42, d), FABRIC, cuts=3, bulge=0.04, taper=(0.9, 0.85))
    p.box((0, 0.27, z - d / 2), (0.25, 0.04, d * 0.85), FABRIC, cuts=2, bulge=0.12)  # zaokrąglona góra
    front = z - d - 0.006
    zl = z - d * 0.35
    p.zipper([(-0.145, -0.15, zl), (-0.145, 0.15, zl), (-0.115, 0.27, zl), (0.0, 0.295, zl), (0.115, 0.27, zl), (0.145, 0.15, zl),
              (0.145, -0.15, zl)], side=Vector((0, 0, 1)))
    for x in (-0.05, 0.05):
        p.box((x, 0.295, zl), (0.012, 0.03, 0.006), HW)
    # Kieszeń organizacyjna u góry.
    p.box((0, 0.19, front - 0.012), (0.22, 0.12, 0.03), FABRIC, cuts=1, bulge=0.08)
    p.zipper([(-0.10, 0.245, front - 0.027), (0.10, 0.245, front - 0.027)])
    p.molle(front, -0.12, 0.12, 0.12, 5)
    for s in (-1, 1):
        p.side_molle(0.143 * s, z - 0.02, z - d + 0.02, 0.15, 3, s)
        p.strap([(0.145 * s, -0.06, z - 0.01), (0.152 * s, -0.06, z - d / 2), (0.145 * s, -0.06, front + 0.005)], 0.02, 0.004,
                side=Vector((0, 1, 0)))
        p.buckle((0.155 * s, -0.06, z - d / 2), 0.008, 0.022)
    p.strap([(-0.05, 0.285, z - 0.03), (0, 0.32, z - 0.045), (0.05, 0.285, z - 0.03)], 0.025, 0.007)
    harness(p, top_y=0.24, bottom_y=-0.15, bottom_x=0.13)
    return p


def zipperfox():
    """Zipperfox 40 l: przód otwierany suwakiem dookoła (clamshell), MOLLE na przodzie i bokach, taśmy kompresyjne, pas biodrowy."""
    p = C.Part('Backpack_Zipperfox40')
    d, z = 0.22, BACK - 0.005
    p.box((0, 0.04, z - d / 2), (0.32, 0.52, d), FABRIC, cuts=3, bulge=0.035, taper=(0.9, 0.9))
    p.box((0, 0.30, z - d / 2), (0.28, 0.04, d * 0.85), FABRIC, cuts=2, bulge=0.1)
    front = z - d - 0.006
    # Panel przedni (zamek dookoła): lekko wypukły, obwiedziony suwakiem z dwoma suwakami u góry.
    p.box((0, 0.02, front - 0.012), (0.29, 0.44, 0.024), FABRIC, cuts=2, bulge=0.06)
    zl = front - 0.004
    loop = [(-0.145, -0.20, zl), (-0.150, 0.16, zl), (-0.12, 0.235, zl), (0.12, 0.235, zl), (0.150, 0.16, zl), (0.145, -0.20, zl),
            (-0.145, -0.20, zl)]
    p.zipper(loop, side=Vector((0, 0, 1)))
    for x in (-0.03, 0.03):
        p.box((x, 0.245, zl - 0.004), (0.012, 0.03, 0.006), HW)
    p.molle(front - 0.024, -0.12, 0.12, 0.16, 7)
    for s in (-1, 1):
        p.side_molle(0.158 * s, z - 0.02, z - d + 0.02, 0.22, 5, s)
        for y in (0.20, -0.14):
            p.strap([(0.16 * s, y, z - 0.01), (0.168 * s, y, z - d / 2), (0.16 * s, y, front + 0.002)], 0.02, 0.004, side=Vector((0, 1, 0)))
            p.buckle((0.172 * s, y, z - d / 2), 0.008, 0.022)
    p.strap([(-0.05, 0.31, z - 0.03), (0, 0.345, z - 0.045), (0.05, 0.31, z - 0.03)], 0.025, 0.007)
    for x in (-0.08, 0.08):
        p.box((x, -0.225, front + 0.03), (0.025, 0.02, 0.04), WEB)
    harness(p, top_y=0.25, bottom_y=-0.21, hip_belt=True)
    return p


def main():
    global _body_bvh
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if BODY_BLEND:
        from mathutils.bvhtree import BVHTree
        arm, body, head = C.load_body(BODY_BLEND)
        _body_bvh = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
        for o in (arm, body, head):
            bpy.data.objects.remove(o, do_unlink=True)
    os.makedirs(out_dir, exist_ok=True)
    # Kolory tylko do podglądu (jak GreyboxColor w ItemCatalogBuilder); gra barwi sloty sama (GearModel.SlotColor).
    colors = {alice_large: (0.33, 0.34, 0.24), bundeswehr: (0.30, 0.32, 0.24), assault_pack: (0.36, 0.33, 0.24),
              zipperfox: (0.31, 0.31, 0.27)}
    built = []
    for f, col in colors.items():
        p = f()
        built.append(p.finish(C.slot_materials(col, tuple(c * 0.55 for c in col), (0.06, 0.06, 0.06), prefix=p.name + '_')))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, 'Backpacks.blend'))
    for ob in built:
        C.export_rigid(ob, os.path.join(out_dir, ob.name + '.fbx'))
        bb = [o.matrix_world @ Vector(c) for o in (ob, *ob.children) for c in o.bound_box]
        print(ob.name, 'tris', C.tris(ob) + sum(C.tris(c) for c in ob.children),
              'Unity x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f' % (min(v.x for v in bb), max(v.x for v in bb), min(v.z for v in bb),
                                                               max(v.z for v in bb), min(v.y for v in bb), max(v.y for v in bb)),
              'mats', sorted({p.material_index for p in ob.data.polygons}))


if __name__ == '__main__':
    main()
