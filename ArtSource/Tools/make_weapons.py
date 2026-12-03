"""
Broń z modułów: rodzina AR-15 (CAR-15, M16A2, M4A1) jako low-poly PSX, każdy moduł w osobnym FBX. Uruchom:
    blender -b --factory-startup -P make_weapons.py -- <katalog_fbx> <katalog_blend_i_podglądu>
(albo python -I make_weapons.py <...> z modułem bpy).

Konwencja (zgodna z WeaponPartCatalogBuilder.Ar15 i ModularWeapon):
- układ Unity: x w prawo, y w górę, z wzdłuż lufy; oś przewodu lufy = y 0 (AR-15 ma kolbę w osi lufy);
- pivot modułu = punkt montażu w slocie rodzica:
  komora dolna (korzeń) i górna: tył komory na osi lufy; lufa i łoże: przednia ściana komory górnej (z = UPPER_LEN);
  urządzenie wylotowe: koniec gwintu; kolba: tył komory (kolba idzie w -z); chwyt: styk z komorą dolną;
  celownik: wierzch szyny górnej nad środkiem szyny; chwyt przedni: spód szyny dolnej łoża RIS;
  magazynek: środek „pudełka” (góra na +0,07, jak klocek magazynka w WeaponBuilder);
- sloty materiałów: 0 = metal (anodowany), 1 = czerń (tworzywo, parkeryzacja), 2 = stal / przyrządy celownicze;
  gra barwi sloty sama (ItemModelComponent.SlotColors).
Wymiary są przybliżone do prawdziwych (lufy 11,5" / 14,5" / 20"), ale nie kopiują żadnego modelu ani gry.
"""
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
FBX_DIR, BLEND_DIR = args[0], args[1]
METAL, BLACK, STEEL = 0, 1, 2

# --- Wymiary wspólne z C# (WeaponPartCatalogBuilder.Ar15) ---
UPPER_LEN = 0.175          # przednia ściana komory górnej (lufa, łoże)
RAIL_Y, RAIL_Z = 0.027, 0.09  # wierzch szyny górnej i jej środek (slot celownika)
GRIP_AT = (0.0, -0.062, 0.045)
MAG_AT = (0.0, -0.095, 0.14)
BARRELS = {'115': 0.255, '145': 0.335, '20': 0.49}       # długość lufy przed komorą
HG_CARBINE, HG_RIFLE = 0.175, 0.31                        # długość łoża = położenie podstawy muszki
RIS_RAIL_Y = -0.03                                        # spód szyny dolnej RIS (slot chwytu przedniego)
RIS_FOREGRIP_Z = 0.09


# ---------- Bryły ----------

def _finish_bm(p, bm, mat):
    """Ściany są już skierowane na zewnątrz (kolejność wierzchołków), więc bez recalc_face_normals (myli się na wklęsłych profilach)."""
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big:
        bmesh.ops.triangulate(bm, faces=big, quad_method='BEAUTY', ngon_method='EAR_CLIP')
    if bm.calc_volume(signed=True) <= 0:
        print('UWAGA: odwrócone ściany w', p.name)
    p._add(bm, mat)


def _area(pts):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, pts[1:] + pts[:1])) / 2


def _ears(pts):
    """Triangulacja wielokąta prostego (2D, przeciwnie do wskazówek zegara) przez obcinanie uszu: listy indeksów trójkątów CCW."""
    idx = list(range(len(pts)))
    out = []
    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    def inside(p, a, b, c):
        return cross(a, b, p) > 1e-12 and cross(b, c, p) > 1e-12 and cross(c, a, p) > 1e-12
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if cross(a, b, c) <= 1e-12:
                continue
            if any(inside(pts[j], a, b, c) for j in idx if j not in (i0, i1, i2)):
                continue
            out.append((i0, i1, i2))
            idx.pop(k)
            break
        else:
            raise RuntimeError('triangulacja: wielokąt nie jest prosty')
    out.append(tuple(idx))
    return out


def slab(p, pts_zy, width, mat, x=0.0):
    """Płyta z profilu bocznego: wielokąt (z, y) wyciągnięty wzdłuż x (szerokość, środek w x)."""
    if _area(pts_zy) < 0:  # profil przeciwnie do wskazówek zegara w płaszczyźnie (z, y): boki na zewnątrz
        pts_zy = pts_zy[::-1]
    bm = bmesh.new()
    a = [bm.verts.new(p.P((x - width / 2, y, z))) for z, y in pts_zy]
    b = [bm.verts.new(p.P((x + width / 2, y, z))) for z, y in pts_zy]
    n = len(pts_zy)
    for t in _ears(pts_zy):
        bm.faces.new([a[i] for i in t[::-1]])
        bm.faces.new([b[i] for i in t])
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    _finish_bm(p, bm, mat)


def prism(p, z0, z1, poly_xy, mat, center=(0.0, 0.0), scale_end=1.0):
    """Graniastosłup wzdłuż z: przekrój (x, y) wokół `center`, na końcu przeskalowany o scale_end."""
    if _area(poly_xy) > 0:  # przekrój zgodnie ze wskazówkami zegara w płaszczyźnie (x, y): boki na zewnątrz
        poly_xy = poly_xy[::-1]
    bm = bmesh.new()
    cx, cy = center
    a = [bm.verts.new(p.P((cx + x, cy + y, z0))) for x, y in poly_xy]
    b = [bm.verts.new(p.P((cx + x * scale_end, cy + y * scale_end, z1))) for x, y in poly_xy]
    n = len(poly_xy)
    rev = list(range(n))[::-1]
    for t in _ears([poly_xy[i] for i in rev]):  # trójkąty CCW na odwróconej liście = CW na oryginale
        t = [rev[i] for i in t]
        bm.faces.new([a[i] for i in t])
        bm.faces.new([b[i] for i in t[::-1]])
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    _finish_bm(p, bm, mat)


def ngon(r, n, ry=None, phase=0.0):
    ry = r if ry is None else ry
    return [(r * math.cos(2 * math.pi * k / n + phase), ry * math.sin(2 * math.pi * k / n + phase)) for k in range(n)]


def zcyl(p, z0, z1, r, mat, n=8, y=0.0, x=0.0, r1=None):
    p.tube((x, y, z0), (x, y, z1), r, mat, seg=n, radius_b=r1)


def xcyl(p, x0, x1, y, z, r, mat, n=6):
    p.tube((x0, y, z), (x1, y, z), r, mat, seg=n)


def rail(p, z0, z1, side, mat=METAL, base=0.006, teeth_h=0.003, half=0.0, width=0.021):
    """Szyna Picatinny na ścianie: side = 'top' | 'bottom' | 'left' | 'right'; half = odległość ściany od osi."""
    length = z1 - z0
    zc = (z0 + z1) / 2
    count = max(2, int(length / 0.0122))
    def box(off, thick, zz, dz):
        if side == 'top':
            p.box((0, half + off, zz), (width, thick, dz), mat)
        elif side == 'bottom':
            p.box((0, -half - off, zz), (width, thick, dz), mat)
        elif side == 'right':
            p.box((half + off, 0, zz), (thick, width, dz), mat)
        else:
            p.box((-half - off, 0, zz), (thick, width, dz), mat)
    box(base / 2, base, zc, length)
    for k in range(count):
        zz = z0 + (k + 0.5) * length / count
        box(base + teeth_h / 2, teeth_h, zz, 0.006)


# ---------- Moduły ----------

def lower():
    """Komora dolna (korzeń): gniazdo magazynka, kabłąk spustu, wieżyczka bufora, przełącznik, zaczep zamka."""
    p = C.Part('AR15_Lower')
    slab(p, [(0.000, -0.012), (0.190, -0.012), (0.190, -0.028), (0.176, -0.034), (0.176, -0.098), (0.104, -0.098),
             (0.104, -0.058), (0.060, -0.058), (0.050, -0.062), (0.020, -0.062), (0.004, -0.050), (0.000, -0.030)], 0.022, METAL)
    slab(p, [(0.104, -0.034), (0.176, -0.034), (0.176, -0.098), (0.104, -0.098)], 0.027, METAL)  # gniazdo magazynka
    p.box((0, -0.0955, 0.140), (0.030, 0.006, 0.076), METAL)
    slab(p, [(-0.012, 0.016), (0.0, 0.016), (0.0, -0.045), (-0.012, -0.040)], 0.026, METAL)        # wieżyczka bufora
    p.box((0, -0.077, 0.083), (0.006, 0.004, 0.046), METAL)                                          # kabłąk
    p.box((0, -0.068, 0.104), (0.006, 0.020, 0.004), METAL)
    p.box((0, -0.065, 0.078), (0.004, 0.016, 0.005), STEEL)                                          # spust
    xcyl(p, -0.011, -0.015, -0.035, 0.040, 0.0055, BLACK)                                            # przełącznik
    p.box((-0.0155, -0.035, 0.033), (0.002, 0.005, 0.016), BLACK)
    xcyl(p, 0.011, 0.0155, -0.045, 0.111, 0.005, BLACK)                                              # zatrzask magazynka
    p.box((-0.0125, -0.030, 0.115), (0.003, 0.018, 0.008), BLACK)                                    # zaczep zamka
    for z in (0.183, 0.008):                                                                         # bolce
        xcyl(p, -0.0125, 0.0125, -0.020, z, 0.003, STEEL)
    return p


def upper(kind):
    """Komora górna: 'a1' (rączka, CAR-15), 'a2' (rączka z bębnami, odbijacz łusek, M16A2), 'flat' (szyna, M4A1)."""
    p = C.Part({'a1': 'AR15_Upper_A1', 'a2': 'AR15_Upper_A2', 'flat': 'AR15_Upper_Flattop'}[kind])
    top = 0.018 if kind == 'flat' else 0.016
    slab(p, [(0.0, -0.012), (UPPER_LEN, -0.012), (UPPER_LEN, top), (0.0, top)], 0.024, METAL)
    p.box((0.0125, 0.0, 0.09), (0.002, 0.016, 0.06), BLACK)                                          # pokrywa okna wyrzutowego
    p.tube((0.013, 0.006, 0.035), (0.024, 0.008, 0.006), 0.006, METAL, seg=8)                        # dosyłacz
    p.tube((0.024, 0.008, 0.006), (0.026, 0.0085, 0.0), 0.0068, BLACK, seg=8)
    p.box((0, top + 0.003, -0.004), (0.030, 0.006, 0.012), BLACK)                                    # rączka napinania
    p.box((0, top + 0.003, 0.02), (0.008, 0.005, 0.04), BLACK)
    zcyl(p, UPPER_LEN - 0.010, UPPER_LEN + 0.005, 0.022, METAL, n=10)                                # pierścień łoża
    if kind == 'flat':
        rail(p, 0.010, 0.170, 'top', half=top - 0.0005)
        return p
    if kind == 'a2':
        slab(p, [(0.0, top), (0.040, top), (0.035, 0.055), (0.0, 0.060)], 0.022, METAL)              # tylny słupek
        slab(p, [(0.045, -0.002), (0.070, -0.002), (0.070, 0.014), (0.050, 0.014)], 0.008, METAL, x=0.016)  # odbijacz łusek
        xcyl(p, 0.011, 0.017, 0.058, 0.012, 0.006, BLACK)                                            # bęben poprawek
        ear_h = 0.014
    else:
        slab(p, [(0.0, top), (0.036, top), (0.032, 0.052), (0.0, 0.056)], 0.018, METAL)
        ear_h = 0.010
    slab(p, [(0.125, top), (0.160, top), (0.150, 0.048), (0.130, 0.048)], 0.016, METAL)            # przedni słupek
    p.box((0, 0.052, 0.085), (0.016, 0.009, 0.150), METAL)                                          # rączka
    for s in (-1, 1):
        p.box((0.0075 * s, 0.060 + ear_h / 2, 0.012), (0.003, ear_h, 0.012), METAL)                 # osłony przeziernika
    p.box((0, 0.066, 0.012), (0.008, 0.009, 0.003), STEEL)                                          # przeziernik
    return p


def barrel(size):
    """Lufa z podstawą muszki (muszka, zaczep bagnetu), rurką gazową i kapslem łoża."""
    L = BARRELS[size]
    f = HG_RIFLE if size == '20' else HG_CARBINE
    p = C.Part('AR15_Barrel_' + size)
    zcyl(p, 0.0, f, 0.0095, BLACK)
    zcyl(p, f, L, 0.0078, BLACK)
    zcyl(p, 0.0, f + 0.006, 0.0025, STEEL, n=6, y=0.012)                                            # rurka gazowa
    zcyl(p, f - 0.006, f, 0.022, BLACK, n=10)                                                       # kapsel łoża
    p.box((0, 0, f + 0.0175), (0.022, 0.026, 0.035), BLACK)                                         # podstawa muszki
    slab(p, [(f + 0.004, 0.012), (f + 0.031, 0.012), (f + 0.025, 0.046), (f + 0.010, 0.046)], 0.012, BLACK)
    for s in (-1, 1):
        p.box((0.0065 * s, 0.055, f + 0.0175), (0.003, 0.018, 0.012), BLACK)                        # osłony muszki
    p.box((0, 0.056, f + 0.0175), (0.0025, 0.020, 0.0025), STEEL)                                   # muszka
    p.box((0, -0.016, f + 0.022), (0.008, 0.010, 0.018), BLACK)                                     # zaczep bagnetu
    zcyl(p, L - 0.012, L, 0.0072, STEEL)                                                            # gwint
    return p


def handguard(kind):
    """Łoże: 'carbine' okrągłe krótkie (M4), 'tri' trójkątne krótkie (CAR-15), 'rifle' okrągłe długie (M16A2), 'ris' z szynami (M4A1)."""
    names = {'carbine': 'AR15_Handguard_Carbine', 'tri': 'AR15_Handguard_Triangle', 'rifle': 'AR15_Handguard_Rifle', 'ris': 'AR15_Handguard_RIS'}
    p = C.Part(names[kind])
    L = HG_RIFLE if kind == 'rifle' else HG_CARBINE
    z0, z1 = 0.006, L - 0.006
    if kind == 'ris':
        o = [(0.021, 0.012), (0.012, 0.021), (-0.012, 0.021), (-0.021, 0.012), (-0.021, -0.012), (-0.012, -0.021), (0.012, -0.021), (0.021, -0.012)]
        prism(p, z0, z1, o, METAL)
        for side in ('top', 'bottom', 'left', 'right'):
            rail(p, z0 + 0.004, z1 - 0.004, side, half=0.0205)
        return p
    if kind == 'tri':
        tri = [(0.0, -0.030), (0.021, 0.004), (0.015, 0.021), (-0.015, 0.021), (-0.021, 0.004)]
        prism(p, z0, z1, tri, BLACK)
        for z in (0.045, 0.09, 0.135):                                                              # przetłoczenia
            prism(p, z - 0.004, z + 0.004, [(x * 1.06, y * 1.06) for x, y in tri], BLACK)
        return p
    rx, ry = (0.026, 0.028) if kind == 'rifle' else (0.024, 0.026)
    prism(p, z0, z1, ngon(rx, 10, ry), BLACK)
    for k in range(10):                                                                             # żeberka wzdłuż
        a = 2 * math.pi * (k + 0.5) / 10
        cx, cy = math.cos(a) * rx, math.sin(a) * ry
        rot = Matrix.Rotation(-a, 3, 'Y')
        p.box((cx, cy, (z0 + z1) / 2), (0.004, 0.004, z1 - z0 - 0.02), BLACK, rot=rot)
    return p


def muzzle(kind):
    """'a2' tłumik płomieni (klatka), 'moderator' długi tłumik płomieni CAR-15, 'suppressor' tłumik dźwięku."""
    names = {'a2': 'AR15_Muzzle_A2', 'moderator': 'AR15_Muzzle_Moderator', 'suppressor': 'Suppressor_556'}
    p = C.Part(names[kind])
    if kind == 'a2':
        prism(p, 0.0, 0.045, ngon(0.0105, 8, phase=math.pi / 8), METAL)
        for a in (90, 0, 180, 45, 135):                                                             # szczeliny (spód zamknięty)
            r = math.radians(a)
            p.box((math.cos(r) * 0.0102, math.sin(r) * 0.0102, 0.027), (0.004, 0.004, 0.022), BLACK, rot=Matrix.Rotation(-r, 3, 'Y'))
    elif kind == 'moderator':
        zcyl(p, 0.0, 0.012, 0.011, BLACK, n=10)
        zcyl(p, 0.012, 0.09, 0.0145, BLACK, n=10)
        zcyl(p, 0.09, 0.11, 0.0145, BLACK, n=10, r1=0.010)
    else:
        zcyl(p, 0.0, 0.012, 0.013, METAL, n=12)
        zcyl(p, 0.012, 0.142, 0.0175, BLACK, n=12)
        zcyl(p, 0.142, 0.150, 0.0175, METAL, n=12, r1=0.012)
    return p


def stock(kind):
    """Kolba: 'a2' stała (M16A2), 'car15' wysuwana aluminiowa (CAR-15), 'm4' teleskopowa (M4A1, środkowa pozycja)."""
    names = {'a2': 'AR15_Stock_A2', 'car15': 'AR15_Stock_CAR15', 'm4': 'AR15_Stock_M4'}
    p = C.Part(names[kind])
    if kind == 'a2':
        slab(p, [(0.0, 0.014), (-0.255, 0.014), (-0.255, -0.092), (-0.235, -0.092), (-0.05, -0.030), (0.0, -0.026)], 0.034, BLACK)
        slab(p, [(-0.255, 0.014), (-0.270, 0.016), (-0.270, -0.094), (-0.255, -0.092)], 0.036, METAL)  # stopka z klapką
        p.box((0, -0.098, -0.245), (0.004, 0.012, 0.020), STEEL)                                        # bączek pasa
        return p
    zcyl(p, -0.012, 0.0, 0.018, STEEL, n=8)                                                            # nakrętka
    tube_end = -0.17 if kind == 'car15' else -0.20
    zcyl(p, tube_end, -0.012, 0.0145, METAL, n=8)                                                      # rura bufora
    if kind == 'car15':
        p.box((0, 0.0, -0.15), (0.032, 0.036, 0.10), BLACK)                                            # tuleja
        slab(p, [(-0.105, -0.015), (-0.122, -0.015), (-0.205, -0.070), (-0.205, -0.086), (-0.190, -0.086)], 0.020, BLACK)
        slab(p, [(-0.200, 0.018), (-0.210, 0.018), (-0.210, -0.086), (-0.200, -0.086)], 0.034, BLACK)  # stopka
        p.box((0, -0.021, -0.115), (0.006, 0.006, 0.025), STEEL)                                       # zatrzask
        return p
    p.box((0, -0.016, -0.10), (0.008, 0.004, 0.18), METAL)                                             # listwa z otworami
    slab(p, [(-0.090, 0.020), (-0.215, 0.020), (-0.215, -0.078), (-0.205, -0.082), (-0.160, -0.040), (-0.120, -0.026), (-0.090, -0.024)], 0.038, BLACK)
    slab(p, [(-0.215, 0.020), (-0.222, 0.020), (-0.222, -0.078), (-0.215, -0.078)], 0.040, BLACK)    # gumowa stopka
    p.box((0, -0.032, -0.11), (0.008, 0.006, 0.03), METAL)                                             # dźwignia
    return p


def grip(kind):
    """Chwyt pistoletowy: 'a1' gładki, 'a2' z wypustką pod palec."""
    p = C.Part('AR15_Grip_' + kind.upper())
    if kind == 'a1':
        pts = [(0.014, 0.0), (0.006, -0.030), (-0.006, -0.070), (-0.014, -0.096), (-0.040, -0.096), (-0.044, -0.084),
               (-0.034, -0.040), (-0.026, -0.006), (-0.024, 0.004)]
        slab(p, pts, 0.026, BLACK)
    else:
        pts = [(0.014, 0.0), (0.007, -0.028), (0.002, -0.046), (0.008, -0.053), (0.0, -0.062), (-0.006, -0.074),
               (-0.014, -0.098), (-0.041, -0.098), (-0.045, -0.085), (-0.035, -0.040), (-0.027, -0.006), (-0.024, 0.004)]
        slab(p, pts, 0.028, BLACK)
    return p


def sight(kind):
    """Celownik na szynę: 'handle' odczepiana rączka z przeziernikiem, 'reddot' kolimator w tubie, 'buis' przeziernik składany."""
    names = {'handle': 'AR15_Sight_CarryHandle', 'reddot': 'AR15_Sight_RedDot', 'buis': 'AR15_Sight_BUIS'}
    p = C.Part(names[kind])
    if kind == 'handle':
        p.box((0, 0.004, -0.0075), (0.024, 0.008, 0.135), METAL)
        slab(p, [(-0.075, 0.008), (-0.040, 0.008), (-0.045, 0.034), (-0.075, 0.038)], 0.022, METAL)
        slab(p, [(0.025, 0.008), (0.060, 0.008), (0.050, 0.030), (0.030, 0.030)], 0.016, METAL)
        p.box((0, 0.032, -0.005), (0.016, 0.008, 0.135), METAL)
        for s in (-1, 1):
            p.box((0.0075 * s, 0.043, -0.065), (0.003, 0.012, 0.012), METAL)
        p.box((0, 0.041, -0.065), (0.008, 0.009, 0.003), STEEL)
        for z in (-0.03, 0.02):
            xcyl(p, -0.012, -0.020, 0.004, z, 0.006, BLACK)                                          # pokrętła mocowania
    elif kind == 'reddot':
        p.box((0, 0.009, 0.0), (0.026, 0.018, 0.040), METAL)                                         # podstawa
        prism(p, -0.06, 0.06, ngon(0.016, 10), BLACK, center=(0.0, 0.034))                           # tuba
        for z0, z1 in ((-0.060, -0.050), (0.050, 0.060)):
            prism(p, z0, z1, ngon(0.018, 10), METAL, center=(0.0, 0.034))
        p.tube((0, 0.050, 0.0), (0, 0.058, 0.0), 0.007, METAL, seg=8)                                # pokrętła
        p.tube((0.016, 0.034, 0.0), (0.024, 0.034, 0.0), 0.007, METAL, seg=8)
        p.box((0, 0.034, 0.0605), (0.020, 0.020, 0.002), STEEL)                                      # soczewka
    else:
        p.box((0, 0.005, -0.068), (0.020, 0.010, 0.025), METAL)
        for s in (-1, 1):
            p.box((0.006 * s, 0.022, -0.070), (0.004, 0.024, 0.004), METAL)
        p.box((0, 0.036, -0.070), (0.016, 0.006, 0.004), METAL)
        p.box((0, 0.030, -0.070), (0.006, 0.006, 0.002), STEEL)
    return p


def foregrip():
    p = C.Part('AR15_Foregrip')
    p.box((0, -0.006, 0.0), (0.026, 0.012, 0.040), METAL)
    p.tube((0, -0.010, 0.0), (0, -0.095, 0.0), 0.0145, BLACK, seg=8, radius_b=0.013)
    p.tube((0, -0.095, 0.0), (0, -0.100, 0.0), 0.015, METAL, seg=8)
    return p


def magazine(rounds):
    """Magazynek STANAG: 30 (wygięty) albo 20 (prosty). Pivot = środek „pudełka”, góra na +0,07."""
    p = C.Part(f'Mag_STANAG{rounds}')
    if rounds == 30:
        slab(p, [(0.030, 0.070), (0.033, 0.000), (0.042, -0.060), (0.058, -0.115), (0.002, -0.125), (-0.012, -0.065),
                 (-0.024, 0.000), (-0.030, 0.070)], 0.022, METAL)
        slab(p, [(0.060, -0.112), (0.062, -0.121), (-0.002, -0.131), (0.000, -0.122)], 0.026, BLACK)  # stopka
    else:
        slab(p, [(0.030, 0.070), (0.030, -0.055), (-0.030, -0.055), (-0.030, 0.070)], 0.022, METAL)
        p.box((0, -0.058, 0.0), (0.026, 0.006, 0.064), BLACK)
    for s in (-1, 1):
        p.box((0.0115 * s, 0.020, 0.0), (0.002, 0.080, 0.012), BLACK)                               # przetłoczenia
    p.box((0, 0.073, -0.005), (0.010, 0.006, 0.050), STEEL)                                          # nabój w wargach
    return p


MODULES = {
    'lower': lower, 'upper_a1': lambda: upper('a1'), 'upper_a2': lambda: upper('a2'), 'upper_flat': lambda: upper('flat'),
    'barrel_115': lambda: barrel('115'), 'barrel_145': lambda: barrel('145'), 'barrel_20': lambda: barrel('20'),
    'hg_carbine': lambda: handguard('carbine'), 'hg_tri': lambda: handguard('tri'), 'hg_rifle': lambda: handguard('rifle'),
    'hg_ris': lambda: handguard('ris'),
    'mz_a2': lambda: muzzle('a2'), 'mz_moderator': lambda: muzzle('moderator'), 'mz_suppressor': lambda: muzzle('suppressor'),
    'stock_a2': lambda: stock('a2'), 'stock_car15': lambda: stock('car15'), 'stock_m4': lambda: stock('m4'),
    'grip_a1': lambda: grip('a1'), 'grip_a2': lambda: grip('a2'),
    'sight_handle': lambda: sight('handle'), 'sight_reddot': lambda: sight('reddot'), 'sight_buis': lambda: sight('buis'),
    'foregrip': foregrip, 'mag30': lambda: magazine(30), 'mag20': lambda: magazine(20),
}

# Konfiguracje do podglądu (te same ścieżki co presety w C#): (moduł, położenie pivotu w układzie korzenia).
def preset(upper_k, barrel_k, hg_k, mz_k, stock_k, grip_k, sight_k=None, fg=False, mag='mag30'):
    L = BARRELS[barrel_k.split('_')[1]]
    out = [('lower', (0, 0, 0)), (upper_k, (0, 0, 0)), (barrel_k, (0, 0, UPPER_LEN)), (hg_k, (0, 0, UPPER_LEN)),
           (mz_k, (0, 0, UPPER_LEN + L)), (stock_k, (0, 0, 0)), (grip_k, GRIP_AT), (mag, MAG_AT)]
    if sight_k:
        out.append((sight_k, (0, RAIL_Y, RAIL_Z)))
    if fg:
        out.append(('foregrip', (0, RIS_RAIL_Y, UPPER_LEN + RIS_FOREGRIP_Z)))
    return out


PRESETS = [
    ('CAR-15', preset('upper_a1', 'barrel_115', 'hg_tri', 'mz_moderator', 'stock_car15', 'grip_a1', mag='mag20')),
    ('M16A2', preset('upper_a2', 'barrel_20', 'hg_rifle', 'mz_a2', 'stock_a2', 'grip_a2')),
    ('M4A1', preset('upper_flat', 'barrel_145', 'hg_ris', 'mz_a2', 'stock_m4', 'grip_a2', sight_k='sight_reddot', fg=True)),
]



def sort_slots(ob):
    """Ściany posortowane po materiale: kolejność podsiatek w FBX = kolejność slotów. Zwraca użyte sloty (METAL, BLACK, STEEL)."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.sort(key=lambda f: f.material_index)
    bm.to_mesh(me)
    bm.free()
    return sorted({p.material_index for p in me.polygons})

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(FBX_DIR, exist_ok=True)
    os.makedirs(BLEND_DIR, exist_ok=True)
    mats = C.slot_materials((0.20, 0.20, 0.21), (0.06, 0.06, 0.06), (0.50, 0.48, 0.44), prefix='AR15_')
    col = bpy.data.collections.new('Modules')
    bpy.context.scene.collection.children.link(col)
    objs = {}
    slots = []
    LF = chr(10)
    total = 0
    for key, make in MODULES.items():
        ob = make().finish(mats, col)
        slots.append('%s: %s' % (ob.name, ' '.join(str(i) for i in sort_slots(ob))))
        objs[key] = ob
        C.export_rigid(ob, os.path.join(FBX_DIR, ob.name + '.fbx'))
        n = C.tris(ob)
        total += n
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        print('%-24s %4d tris  Unity x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f' % (ob.name, n, min(v.x for v in bb), max(v.x for v in bb),
              min(v.z for v in bb), max(v.z for v in bb), min(v.y for v in bb), max(v.y for v in bb)))
    print('razem', total, 'tris w', len(objs), 'modułach')
    # Mapa sloty FBX -> sloty materiałów (Unity pomija nieużyte sloty, więc kolory przypisuje się według tej listy).
    with open(os.path.join(FBX_DIR, 'AR15_Slots.txt'), 'w', encoding='utf-8', newline=LF) as f:
        f.write(LF.join(slots) + LF)

    # Złożone konfiguracje (kopie modułów) do podglądu, jedna nad drugą.
    show = bpy.data.collections.new('Presets')
    bpy.context.scene.collection.children.link(show)
    for row, (name, parts) in enumerate(PRESETS):
        for key, at in parts:
            src = objs[key]
            dup = src.copy()
            dup.data = src.data
            dup.location = C.B(Vector(at)) + Vector((0, 0, -0.3 * row))
            show.objects.link(dup)
    col.hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, 'Weapons_AR15.blend'))

    cam = C.setup_render((960, 820))
    # Bok prawy (okno wyrzutowe): kamera od +x Unity patrzy w -x; lufa w prawo obrazu.
    C.render_view(cam, (0.0, 0.33, -0.33), 90, 0, 1.25, os.path.join(BLEND_DIR, 'Weapons_AR15_Preview.png'))
    C.render_view(cam, (0.0, 0.33, -0.33), 60, 22, 1.25, os.path.join(BLEND_DIR, 'Weapons_AR15_Preview34.png'))
    print('Gotowe:', ', '.join(n for n, _ in PRESETS))


if __name__ == '__main__':
    main()
