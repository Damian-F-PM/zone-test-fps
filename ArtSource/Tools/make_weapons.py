"""
AR-15 z komponentów (CAR-15, M16A2, M4A1) jako low-poly PSX. Każdy komponent jest osobnym modelem: osobny FBX,
osobny plik .blend i osobny podgląd. Uruchom:
    blender -b --factory-startup -P make_weapons.py -- <katalog_fbx> <katalog_blend_i_podglądu>

Podział jak w prawdziwej broni (i w grach z warsztatem części): komora dolna, komora górna, rączka przeładowania,
lufa (z nakrętką i pierścieniem łoża), podstawa muszki z blokiem gazowym, łoże, rura bufora, kolba, chwyt pistoletowy,
urządzenie wylotowe, celowniki na szynę, chwyt przedni, magazynki. Mechanika inspirowana warsztatami z gier, kształty
z wymiarów prawdziwego AR-15 (przybliżonych), bez kopiowania modeli żadnej gry.

Konwencja (zgodna z WeaponPartCatalogBuilder.Ar15 i ModularWeapon):
- układ Unity: x w prawo, y w górę, z wzdłuż lufy; oś przewodu lufy = y 0 (rura bufora w osi lufy);
- pivot komponentu = punkt montażu w slocie rodzica (stałe niżej, te same w C#):
  komora dolna (korzeń) i górna: tył komory górnej na osi lufy; rączka przeładowania: wycięcie z tyłu komory górnej;
  lufa: przednia ściana komory górnej; podstawa muszki: środek czopa gazowego na lufie; łoże: przód pierścienia łoża;
  urządzenie wylotowe: koniec lufy; rura bufora i kolba: przód wieżyczki bufora (idą w -z); chwyt: styk z komorą dolną;
  celownik: wierzch szyny nad jej środkiem; chwyt przedni: spód szyny dolnej RIS; magazynek: środek, góra na +0,07;
- sloty materiałów: 0 = metal (anodowany), 1 = czerń (tworzywo, parkeryzacja), 2 = stal / przyrządy celownicze.
  Ściany są posortowane po materiale, a nieużyte sloty Unity pomija: mapa w AR15_Slots.txt (czyta ją C#).
"""
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
FBX_DIR, BLEND_DIR = args[0], args[1]
METAL, BLACK, STEEL = 0, 1, 2

# --- Wymiary wspólne z C# (WeaponPartCatalogBuilder.Ar15), metry ---
UPPER_LEN = 0.180                    # tył -> przednia ściana komory górnej (lufa)
RAIL_TOP, RAIL_Z = 0.031, 0.090      # wierzch szyny komory płaskiej i jej środek (slot celownika)
CH_AT = (0.0, 0.013, 0.0)            # rączka przeładowania
GRIP_AT = (0.0, -0.048, 0.040)       # chwyt (styk z komorą dolną)
MAG_AT = (0.0, -0.095, 0.141)        # magazynek (środek, góra na +0,07)
BARRELS = {'115': 0.258, '145': 0.334, '20': 0.472}       # lufa przed komorą (11,5" / 14,5" / 20" od czoła zamka)
GAS_Z = {'115': 0.188, '145': 0.188, '20': 0.335}         # środek podstawy muszki (system gazowy karabinka / karabinu)
HG_AT = 0.022                                             # przód pierścienia łoża na lufie (początek łoża)
HG_LEN = {'carbine': 0.153, 'rifle': 0.299}               # łoże do kapturka podstawy muszki
RIS_RAIL_Y, RIS_FOREGRIP_Z = -0.026, 0.085                # spód szyny dolnej RIS i chwyt przedni na niej
BUFFER = {'carbine': 0.185, 'rifle': 0.250}               # długość rury bufora za wieżyczką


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


def slab(p, pts_zy, width, mat, x=0.0, width_b=None):
    """Płyta z profilu bocznego: wielokąt (z, y) wyciągnięty wzdłuż x (środek w x). width_b: szerokość na dole profilu (zwężenie)."""
    if _area(pts_zy) < 0:
        pts_zy = pts_zy[::-1]
    ys = [y for _, y in pts_zy]
    y0, y1 = min(ys), max(ys)
    def w(y):
        if width_b is None or y1 == y0:
            return width / 2
        t = (y - y0) / (y1 - y0)
        return (width_b + (width - width_b) * t) / 2
    bm = bmesh.new()
    a = [bm.verts.new(p.P((x - w(y), y, z))) for z, y in pts_zy]
    b = [bm.verts.new(p.P((x + w(y), y, z))) for z, y in pts_zy]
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
    if _area(poly_xy) > 0:
        poly_xy = poly_xy[::-1]
    bm = bmesh.new()
    cx, cy = center
    a = [bm.verts.new(p.P((cx + x, cy + y, z0))) for x, y in poly_xy]
    b = [bm.verts.new(p.P((cx + x * scale_end, cy + y * scale_end, z1))) for x, y in poly_xy]
    n = len(poly_xy)
    rev = list(range(n))[::-1]
    for t in _ears([poly_xy[i] for i in rev]):
        t = [rev[i] for i in t]
        bm.faces.new([a[i] for i in t])
        bm.faces.new([b[i] for i in t[::-1]])
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    _finish_bm(p, bm, mat)


def prism_y(p, y0, y1, poly_xz, mat):
    """Graniastosłup pionowy: przekrój (x, z) od y0 do y1."""
    bm = bmesh.new()
    a = [bm.verts.new(p.P((x, y0, z))) for x, z in poly_xz]
    b = [bm.verts.new(p.P((x, y1, z))) for x, z in poly_xz]
    pts = poly_xz if _area(poly_xz) > 0 else poly_xz[::-1]
    order = list(range(len(poly_xz))) if _area(poly_xz) > 0 else list(range(len(poly_xz)))[::-1]
    for t in _ears(pts):
        t = [order[i] for i in t]
        bm.faces.new([a[i] for i in t])
        bm.faces.new([b[i] for i in t[::-1]])
    n = len(poly_xz)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[j], a[i], b[i], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    p._add(bm, mat)


def lathe(p, profile_zr, mat, n=10, y=0.0, x=0.0, phase=0.0):
    """Bryła obrotowa wzdłuż z: profil [(z, r)] od tyłu do przodu (r > 0), z zamkniętymi końcami."""
    bm = bmesh.new()
    rings = []
    for z, r in profile_zr:
        rings.append([bm.verts.new(p.P((x + r * math.cos(2 * math.pi * k / n + phase), y + r * math.sin(2 * math.pi * k / n + phase), z)))
                      for k in range(n)])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(n):
            j = (k + 1) % n
            bm.faces.new((r0[k], r1[k], r1[j], r0[j]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    p._add(bm, mat)


def lathe_y(p, profile_yr, mat, n=10):
    """Bryła obrotowa pionowa: kolejne odcinki profilu [(y, r)] jako stożki ścięte."""
    for (y0, r0), (y1, r1) in zip(profile_yr, profile_yr[1:]):
        p.tube((0, y0, 0.0), (0, y1, 0.0), r0, mat, seg=n, radius_b=r1)


def ngon(r, n, ry=None, phase=0.0):
    ry = r if ry is None else ry
    return [(r * math.cos(2 * math.pi * k / n + phase), ry * math.sin(2 * math.pi * k / n + phase)) for k in range(n)]


def star(r_out, r_in, n, phase=0.0):
    """Przekrój żebrowany: n żeber (na przemian promień zewnętrzny i wewnętrzny)."""
    return [((r_out if k % 2 == 0 else r_in) * math.cos(math.pi * k / n + phase),
             (r_out if k % 2 == 0 else r_in) * math.sin(math.pi * k / n + phase)) for k in range(2 * n)]


def zcyl(p, z0, z1, r, mat, n=8, y=0.0, x=0.0, r1=None):
    p.tube((x, y, z0), (x, y, z1), r, mat, seg=n, radius_b=r1)


def xcyl(p, x0, x1, y, z, r, mat, n=6):
    p.tube((x0, y, z), (x1, y, z), r, mat, seg=n)


def rail(p, z0, z1, side, mat=METAL, base=0.006, teeth_h=0.0035, half=0.0, width=0.021, y=0.0):
    """Szyna Picatinny: side = 'top' | 'bottom' | 'left' | 'right'; half = odległość podstawy od osi."""
    length = z1 - z0
    zc = (z0 + z1) / 2
    count = max(2, int(length / 0.01))
    def box(off, thick, w, zz, dz):
        if side == 'top':
            p.box((0, y + half + off, zz), (w, thick, dz), mat)
        elif side == 'bottom':
            p.box((0, y - half - off, zz), (w, thick, dz), mat)
        elif side == 'right':
            p.box((half + off, y, zz), (thick, w, dz), mat)
        else:
            p.box((-half - off, y, zz), (thick, w, dz), mat)
    box(base / 2, base, width * 0.8, zc, length)
    for k in range(count):
        zz = z0 + (k + 0.5) * length / count
        box(base + teeth_h / 2, teeth_h, width, zz, 0.0052)


def mirror_x(fn):
    for s in (-1, 1):
        fn(s)


# ---------- Komora dolna ----------

def lower():
    """Komora dolna (korzeń): gniazdo magazynka z kołnierzem, kabłąk, spust, wieżyczka bufora, przełącznik, zatrzask, zaczep, bolce."""
    p = C.Part('AR15_Lower')
    # Korpus: górna krawędź = linia podziału komór (y -0,010); z przodu ucho bolca przedniego.
    slab(p, [(0.004, -0.010), (0.176, -0.010), (0.176, -0.015), (0.196, -0.015), (0.198, -0.022), (0.190, -0.030),
             (0.176, -0.032), (0.102, -0.032), (0.100, -0.050), (0.026, -0.050), (0.012, -0.046), (0.004, -0.036),
             (0.001, -0.022)], 0.0215, METAL)
    # Gniazdo magazynka (szersze, przód lekko pochylony) i kołnierz u dołu.
    slab(p, [(0.100, -0.024), (0.178, -0.024), (0.181, -0.088), (0.100, -0.088)], 0.0265, METAL)
    slab(p, [(0.097, -0.086), (0.184, -0.086), (0.186, -0.096), (0.094, -0.096)], 0.0300, METAL)
    # Żeberka osłony zatrzasku magazynka (prawa strona) i wybranie pod zaczep zamka (lewa).
    for z in (0.094, 0.120):
        p.box((0.0140, -0.042, z), (0.003, 0.020, 0.005), METAL)
    p.box((-0.0115, -0.024, 0.108), (0.002, 0.014, 0.018), METAL)
    # Wieżyczka bufora: pierścień wokół rury (oś lufy) zrośnięty z korpusem.
    lathe(p, [(-0.004, 0.0178), (0.010, 0.0178), (0.014, 0.0150)], METAL, n=12)
    slab(p, [(-0.004, 0.000), (0.014, 0.000), (0.018, -0.012), (0.004, -0.036), (-0.004, -0.020)], 0.022, METAL)
    # Występ pod chwyt (za kabłąkiem): chwyt go zakrywa.
    p.box((0, -0.053, 0.040), (0.016, 0.008, 0.022), METAL)
    # Kabłąk spustu: dwa słupki i dolna belka.
    p.box((0, -0.0575, 0.098), (0.007, 0.015, 0.006), METAL)
    p.box((0, -0.0665, 0.074), (0.009, 0.005, 0.050), METAL)
    p.box((0, -0.0590, 0.054), (0.007, 0.012, 0.006), METAL)
    # Spust (zagięty) i bolce mechanizmu.
    slab(p, [(0.075, -0.050), (0.081, -0.050), (0.080, -0.056), (0.076, -0.063), (0.071, -0.064), (0.074, -0.057)], 0.0045, STEEL)
    for z, y in ((0.060, -0.030), (0.083, -0.030)):
        xcyl(p, -0.0115, 0.0115, y, z, 0.0022, STEEL)
    # Przełącznik ognia (lewa strona) z dźwignią.
    xcyl(p, -0.0108, -0.0150, -0.030, 0.034, 0.0055, BLACK, n=8)
    slab(p, [(0.026, -0.028), (0.044, -0.031), (0.045, -0.036), (0.034, -0.035)], 0.003, BLACK, x=-0.0160)
    # Zatrzask magazynka (prawa), zaczep zamka (lewa, łopatka).
    xcyl(p, 0.0130, 0.0175, -0.042, 0.107, 0.0050, BLACK, n=8)
    slab(p, [(0.106, -0.014), (0.118, -0.014), (0.120, -0.030), (0.108, -0.034)], 0.0030, BLACK, x=-0.0135)
    # Bolce: przedni (ucho) i tylny.
    for z, y in ((0.191, -0.021), (0.010, -0.018)):
        xcyl(p, -0.0125, 0.0125, y, z, 0.0032, STEEL, n=8)
    return p


# ---------- Komory górne i rączki przeładowania ----------

def upper(kind):
    """Komora górna: 'a1' (rączka, CAR-15), 'a2' (rączka z bębnami, odbijacz łusek, M16A2), 'flat' (szyna, M4A1).
    Okno wyrzutowe z osłoną, popychacz zamka, czoło z gwintem pod nakrętkę lufy; wycięcie na rączkę przeładowania z tyłu."""
    p = C.Part({'a1': 'AR15_Upper_A1', 'a2': 'AR15_Upper_A2', 'flat': 'AR15_Upper_Flattop'}[kind])
    top = 0.020
    body = [(-0.0118, -0.010), (0.0118, -0.010), (0.0118, 0.012), (0.0090, top - 0.001), (0.0040, top), (-0.0040, top),
            (-0.0090, top - 0.001), (-0.0118, 0.012)]
    prism(p, 0.004, UPPER_LEN - 0.006, body, METAL)
    prism(p, 0.0, 0.004, [(x * 0.96, y * 0.96) for x, y in body], METAL)                      # tylna ściana
    lathe(p, [(UPPER_LEN - 0.006, 0.0150), (UPPER_LEN, 0.0150)], METAL, n=12)                # czoło z gwintem nakrętki
    p.box((0, 0.0135, 0.002), (0.012, 0.008, 0.006), BLACK)                                  # wycięcie na rączkę przeładowania
    # Okno wyrzutowe (prawa) z osłoną przeciwpyłową na zawiasie.
    p.box((0.0121, 0.004, 0.105), (0.0008, 0.016, 0.050), BLACK)
    p.box((0.0127, 0.004, 0.105), (0.0010, 0.015, 0.052), STEEL)
    xcyl(p, 0.0120, 0.0135, -0.006, 0.105, 0.0015, STEEL)
    p.tube((0.0135, -0.0065, 0.078), (0.0135, -0.0065, 0.132), 0.0013, STEEL, seg=4)          # zawias
    # Popychacz zamka (prawa, za oknem): obudowa skośna i grzybek.
    p.tube((0.0105, 0.004, 0.072), (0.0190, 0.010, 0.040), 0.0068, METAL, seg=8)
    p.tube((0.0190, 0.010, 0.040), (0.0215, 0.0118, 0.033), 0.0062, BLACK, seg=8)
    if kind != 'a1':
        slab(p, [(0.066, 0.000), (0.082, 0.000), (0.080, 0.016), (0.070, 0.018), (0.064, 0.010)], 0.008, METAL, x=0.0145)  # odbijacz łusek
    if kind == 'flat':
        rail(p, 0.0, UPPER_LEN - 0.002, 'top', half=top - 0.001, base=0.0075, teeth_h=0.0035)
        return p
    # Rączka transportowa z tylnym celownikiem (jedna część z komorą).
    slab(p, [(0.000, top), (0.050, top), (0.050, 0.046), (0.046, 0.060), (0.030, 0.064), (0.012, 0.064), (0.002, 0.058)],
         0.020, METAL)                                                                       # obudowa przeziernika
    slab(p, [(0.130, top), (0.162, top), (0.158, 0.046), (0.140, 0.050), (0.132, 0.040)], 0.016, METAL)  # słupek przedni
    slab(p, [(0.046, 0.046), (0.150, 0.046), (0.150, 0.054), (0.046, 0.056)], 0.018, METAL, width_b=0.014)  # belka rączki
    p.box((0, 0.0560, 0.095), (0.006, 0.0015, 0.080), BLACK)                                 # rowek na wierzchu rączki
    mirror_x(lambda s: p.box((0.0075 * s, 0.069, 0.020), (0.004, 0.010, 0.018), METAL))       # osłony przeziernika
    p.box((0, 0.066, 0.021), (0.010, 0.012, 0.0025), STEEL)                                  # przeziernik
    p.box((0, 0.066, 0.0195), (0.0035, 0.0035, 0.003), BLACK)                                # otwór
    if kind == 'a2':
        xcyl(p, -0.0128, 0.0128, 0.040, 0.030, 0.0105, METAL, n=12)                          # bęben nastawy wysokości
        xcyl(p, 0.0100, 0.0175, 0.060, 0.022, 0.0058, METAL, n=10)                           # pokrętło poprawek bocznych
    else:
        xcyl(p, 0.0100, 0.0150, 0.058, 0.022, 0.0045, METAL, n=8)
    return p


def charging_handle(kind):
    """Rączka przeładowania: uchwyt T za komorą górną ('std' mały zaczep, 'ext' duży zaczep z lewej). Pivot = wycięcie w komorze."""
    p = C.Part('AR15_ChargingHandle' + ('_Ext' if kind == 'ext' else ''))
    p.box((0, 0.0, 0.010), (0.010, 0.006, 0.022), BLACK)                                     # trzon (wchodzi w komorę)
    t = [(-0.025, -0.018), (-0.018, -0.010), (-0.006, -0.006), (0.006, -0.006), (0.018, -0.010), (0.025, -0.018),
         (0.022, -0.022), (0.006, -0.016), (-0.006, -0.016), (-0.022, -0.022)]               # (x, z), widok z góry
    prism_y(p, -0.004, 0.004, t, METAL)
    if kind == 'ext':
        prism_y(p, -0.005, 0.005, [(-0.022, -0.020), (-0.038, -0.024), (-0.040, -0.014), (-0.024, -0.010)], BLACK)
    else:
        p.box((-0.024, 0.0, -0.016), (0.006, 0.006, 0.010), BLACK)
    return p


# ---------- Lufy i podstawa muszki ----------

def barrel(size):
    """Lufa z nakrętką i pierścieniem łoża, czopem gazowym, profilem rządowym, wcięciem pod granatnik (14,5") i gwintem."""
    L, g = BARRELS[size], GAS_Z[size]
    p = C.Part('AR15_Barrel_' + size)
    zcyl(p, 0.0, 0.013, 0.0175, BLACK, n=12)                                                 # nakrętka lufy
    for k in range(6):                                                                       # zęby nakrętki
        a = k * math.pi / 3
        p.box((math.cos(a) * 0.0178, math.sin(a) * 0.0178, 0.004), (0.004, 0.004, 0.006), BLACK, rot=Matrix.Rotation(-a, 3, 'Y'))
    lathe(p, [(0.006, 0.0215), (0.016, 0.0225), (HG_AT, 0.0215)], METAL, n=12)               # pierścień łoża (delta)
    r_in, r_out = 0.0080, 0.0094                                                              # pod łożem / przed muszką
    prof = [(0.012, 0.0105), (0.030, r_in), (g - 0.020, r_in), (g - 0.020, 0.0096), (g + 0.020, 0.0096), (g + 0.020, r_out)]
    if size == '145':
        cut = g + 0.050
        prof += [(cut, r_out), (cut, 0.0078), (cut + 0.012, 0.0078), (cut + 0.012, r_out)]
    prof += [(L - 0.014, r_out * 0.96), (L - 0.014, 0.0063), (L, 0.0063)]                    # gwint pod urządzenie wylotowe
    lathe(p, prof, BLACK, n=10)
    p.box((0, 0.0105, g), (0.003, 0.003, 0.012), STEEL)                                      # otwór gazowy (znak)
    return p


def front_sight_base():
    """Podstawa muszki A2 z blokiem gazowym: obejma na lufie, trójkątny słupek z osłonami i muszką, zaczep bagnetu,
    strzemię pasa, kapturek łoża z tyłu. Pivot = środek czopa gazowego."""
    p = C.Part('AR15_FrontSightBase')
    prism(p, -0.016, 0.016, ngon(0.0128, 12), BLACK)                                         # obejma
    lathe(p, [(-0.026, 0.0115), (-0.026, 0.0205), (-0.022, 0.0215), (-0.016, 0.0150)], BLACK, n=12)  # kapturek łoża
    slab(p, [(-0.014, 0.008), (0.014, 0.008), (0.006, 0.050), (-0.006, 0.050)], 0.016, BLACK, width_b=0.020)  # trójkąt
    mirror_x(lambda s: p.box((0.0065 * s, 0.058, 0.0), (0.0030, 0.018, 0.010), BLACK))       # osłony muszki
    p.box((0, 0.050, 0.0), (0.016, 0.004, 0.010), BLACK)
    p.box((0, 0.059, 0.0), (0.0024, 0.014, 0.0024), STEEL)                                   # muszka
    slab(p, [(0.000, -0.010), (0.016, -0.010), (0.016, -0.022), (0.006, -0.022)], 0.0060, BLACK)  # zaczep bagnetu
    p.tube((0.0, -0.016, -0.010), (0.0, -0.026, -0.010), 0.0012, STEEL, seg=4)               # strzemię pasa
    p.box((0, -0.027, -0.010), (0.012, 0.0024, 0.0024), STEEL)
    xcyl(p, -0.0135, 0.0135, 0.003, 0.010, 0.0016, STEEL)                                    # kołki
    xcyl(p, -0.0135, 0.0135, 0.003, -0.010, 0.0016, STEEL)
    return p


# ---------- Łoża ----------

def handguard(kind):
    """Łoże od pierścienia do kapturka podstawy muszki: 'carbine' okrągłe (M4), 'tri' trójkątne (CAR-15),
    'rifle' długie żebrowane (M16A2), 'ris' z czterema szynami (M4A1)."""
    names = {'carbine': 'AR15_Handguard_Carbine', 'tri': 'AR15_Handguard_Triangle', 'rifle': 'AR15_Handguard_Rifle', 'ris': 'AR15_Handguard_RIS'}
    p = C.Part(names[kind])
    L = HG_LEN['rifle' if kind == 'rifle' else 'carbine']
    def vents(count, x, y, dy, dz, margin):
        for k in range(count):
            z = margin + k * (L - 2 * margin) / (count - 1)
            mirror_x(lambda s: p.box((x * s, y, z), (0.002, dy, dz), METAL, rot=Matrix.Rotation(-0.55 * s, 3, 'Y')))
    if kind == 'carbine':
        prism(p, -0.004, L, star(0.0208, 0.0196, 12), BLACK, scale_end=0.94)
        vents(6, 0.0172, 0.0100, 0.005, 0.010, 0.020)
        p.box((0, -0.019, L * 0.5), (0.010, 0.002, L * 0.85), BLACK)                         # szew połówek
    elif kind == 'rifle':
        prism(p, -0.004, L, star(0.0225, 0.0205, 18), BLACK, scale_end=0.90)
        vents(9, 0.0180, 0.0110, 0.005, 0.012, 0.025)
    elif kind == 'tri':
        tri = [(0.0, -0.0225), (0.0105, -0.0185), (0.0190, 0.0030), (0.0175, 0.0120), (0.0090, 0.0190), (-0.0090, 0.0190),
               (-0.0175, 0.0120), (-0.0190, 0.0030), (-0.0105, -0.0185)]
        prism(p, -0.004, L, tri, BLACK, scale_end=0.92)
        vents(6, 0.0165, 0.0085, 0.006, 0.008, 0.020)
    else:
        prism(p, -0.004, L, ngon(0.0185, 8, phase=math.pi / 8), BLACK)                      # rdzeń
        for side in ('top', 'bottom', 'left', 'right'):
            rail(p, 0.010, L - 0.008, side, mat=BLACK, half=0.0160, base=0.0045, teeth_h=0.0040, width=0.0200)
        p.box((0, -0.012, L - 0.003), (0.024, 0.008, 0.006), METAL)                          # spinka
    return p


# ---------- Urządzenia wylotowe ----------

def muzzle(kind):
    """'a2' tłumik płomieni (klatka, spód zamknięty), 'moderator' długi tłumik płomieni CAR-15, 'brake' hamulec,
    'suppressor' tłumik dźwięku. Pivot = koniec lufy (gwint chowa się w środku)."""
    names = {'a2': 'AR15_Muzzle_A2', 'moderator': 'AR15_Muzzle_Moderator', 'brake': 'Muzzle_Brake', 'suppressor': 'Suppressor_556'}
    p = C.Part(names[kind])
    if kind == 'a2':
        zcyl(p, -0.016, -0.012, 0.0100, METAL, n=8)                                          # podkładka
        lathe(p, [(-0.012, 0.0108), (0.030, 0.0110), (0.042, 0.0104)], METAL, n=10)
        for a in (90, 30, 150, 60, 120):                                                     # szczeliny (spód zamknięty)
            r = math.radians(a)
            p.box((math.cos(r) * 0.0105, math.sin(r) * 0.0105, 0.020), (0.0035, 0.0025, 0.026), BLACK, rot=Matrix.Rotation(-r + math.pi / 2, 3, 'Y'))
    elif kind == 'moderator':
        lathe(p, [(-0.014, 0.0110), (-0.004, 0.0118), (0.000, 0.0148), (0.082, 0.0148), (0.090, 0.0130), (0.094, 0.0105)], BLACK, n=12)
        for z in (0.010, 0.040, 0.070):
            zcyl(p, z, z + 0.003, 0.0152, METAL, n=12)
    elif kind == 'brake':
        lathe(p, [(-0.014, 0.0110), (0.050, 0.0115), (0.058, 0.0100)], METAL, n=10)
        for z in (0.012, 0.026, 0.040):
            mirror_x(lambda s: p.box((0.0105 * s, 0.002, z), (0.003, 0.010, 0.006), BLACK))
    else:
        lathe(p, [(-0.014, 0.0125), (0.000, 0.0125), (0.004, 0.0170), (0.140, 0.0175), (0.148, 0.0130)], BLACK, n=12)
        zcyl(p, -0.014, -0.006, 0.0135, METAL, n=12)
    return p


# ---------- Rury bufora i kolby ----------

def buffer_tube(kind):
    """Rura bufora: 'carbine' z prowadnicą kolby i nakrętką z płytką, 'rifle' gładka, dłuższa. Pivot = przód wieżyczki (idzie w -z)."""
    L = BUFFER[kind]
    p = C.Part('AR15_BufferTube_' + kind.capitalize())
    r = 0.0146 if kind == 'carbine' else 0.0160
    zcyl(p, -L, -0.004, r, BLACK, n=12)
    zcyl(p, -L - 0.003, -L, r * 0.85, BLACK, n=12)
    if kind == 'carbine':
        p.box((0, -r - 0.002, -L * 0.55), (0.007, 0.005, L * 0.78), BLACK)                   # prowadnica z otworami
        for k in range(6):
            p.box((0, -r - 0.0045, -L * 0.25 - k * 0.022), (0.004, 0.002, 0.004), METAL)
        lathe(p, [(-0.012, 0.0185), (-0.004, 0.0185)], METAL, n=12)                          # nakrętka zamkowa
        slab(p, [(-0.004, 0.019), (0.000, 0.019), (0.000, -0.026), (-0.004, -0.026)], 0.022, METAL)  # płytka z uchem pasa
        p.tube((0.012, -0.010, -0.002), (0.012, -0.020, -0.002), 0.003, METAL, seg=6)
    else:
        zcyl(p, -0.014, -0.004, 0.0185, METAL, n=12)
    return p


def stock(kind):
    """Kolba: 'a2' stała na rurę karabinową, 'car15' aluminiowa wysuwana, 'm4' teleskopowa (obie na rurę karabinka).
    Pivot = przód wieżyczki bufora; kolby wysuwane w środkowej pozycji."""
    names = {'a2': 'AR15_Stock_A2', 'car15': 'AR15_Stock_CAR15', 'm4': 'AR15_Stock_M4'}
    p = C.Part(names[kind])
    if kind == 'a2':
        slab(p, [(-0.012, 0.019), (-0.282, 0.020), (-0.282, -0.094), (-0.262, -0.094), (-0.150, -0.055), (-0.050, -0.030),
                 (-0.012, -0.024)], 0.036, BLACK, width_b=0.030)
        slab(p, [(-0.282, 0.022), (-0.292, 0.022), (-0.292, -0.096), (-0.282, -0.096)], 0.038, METAL)   # stopka z klapką
        p.box((0.0193, -0.040, -0.287), (0.001, 0.040, 0.006), BLACK)
        p.tube((0, -0.085, -0.240), (0, -0.099, -0.240), 0.0022, STEEL, seg=4)               # strzemię pasa
        p.box((0, -0.100, -0.240), (0.016, 0.003, 0.003), STEEL)
        mirror_x(lambda s: p.box((0.0185 * s, -0.010, -0.150), (0.0015, 0.012, 0.18), BLACK))
        return p
    if kind == 'car15':
        prism(p, -0.180, -0.070, [(0.016, 0.017), (-0.016, 0.017), (-0.016, -0.017), (-0.008, -0.022), (0.008, -0.022), (0.016, -0.017)], METAL)
        slab(p, [(-0.070, -0.016), (-0.090, -0.016), (-0.205, -0.078), (-0.205, -0.092), (-0.190, -0.092), (-0.078, -0.026)], 0.018, METAL)
        slab(p, [(-0.200, 0.019), (-0.214, 0.019), (-0.214, -0.094), (-0.200, -0.094)], 0.034, BLACK)   # stopka gumowa
        p.box((0, 0.018, -0.190), (0.020, 0.004, 0.022), METAL)
        p.box((0, -0.026, -0.090), (0.006, 0.006, 0.020), STEEL)                             # zatrzask
        return p
    slab(p, [(-0.095, 0.022), (-0.222, 0.022), (-0.222, -0.084), (-0.210, -0.088), (-0.168, -0.048), (-0.120, -0.030),
             (-0.095, -0.026)], 0.038, BLACK, width_b=0.030)
    for s in (-1, 1):
        for k in range(4):
            p.box((0.0192 * s, -0.004, -0.120 - k * 0.022), (0.002, 0.030, 0.006), BLACK)    # żebra
    p.box((0, -0.026, -0.108), (0.008, 0.008, 0.028), BLACK)                                 # dźwignia regulacji
    slab(p, [(-0.222, 0.024), (-0.232, 0.024), (-0.232, -0.088), (-0.222, -0.088)], 0.040, BLACK)  # stopka
    xcyl(p, -0.021, 0.021, -0.060, -0.205, 0.004, METAL)                                     # gniazdo pasa
    return p


# ---------- Chwyty ----------

def grip(kind):
    """Chwyt pistoletowy (pochylony ok. 23°): 'a1' gładki, 'a2' z wypustką pod palec. Pivot = styk z komorą dolną."""
    p = C.Part('AR15_Grip_' + kind.upper())
    if kind == 'a2':
        pts = [(0.016, 0.0), (0.013, -0.018), (0.009, -0.027), (0.013, -0.033), (0.006, -0.040), (0.000, -0.068),
               (-0.004, -0.088), (-0.012, -0.096), (-0.030, -0.097), (-0.044, -0.090), (-0.040, -0.068), (-0.030, -0.034),
               (-0.022, -0.010), (-0.020, 0.0)]
    else:
        pts = [(0.016, 0.0), (0.011, -0.025), (0.003, -0.060), (-0.004, -0.088), (-0.012, -0.096), (-0.030, -0.096),
               (-0.042, -0.088), (-0.036, -0.060), (-0.026, -0.026), (-0.020, -0.008), (-0.020, 0.0)]
    slab(p, pts, 0.026, BLACK, width_b=0.028)
    p.box((0, -0.0965, -0.021), (0.024, 0.003, 0.030), BLACK)                                # stopka
    return p


# ---------- Celowniki, chwyt przedni ----------

def sight(kind):
    """Celownik na szynę: 'handle' odczepiana rączka z przeziernikiem, 'reddot' kolimator w tubie, 'buis' przeziernik składany.
    Pivot = wierzch szyny nad jej środkiem; linia celowania ok. 0,066 m nad osią lufy (jak przy rączce stałej)."""
    names = {'handle': 'AR15_Sight_CarryHandle', 'reddot': 'AR15_Sight_RedDot', 'buis': 'AR15_Sight_BUIS'}
    p = C.Part(names[kind])
    los = 0.066 - RAIL_TOP                                                                   # linia celowania nad szyną
    if kind == 'handle':
        p.box((0, 0.0035, -0.010), (0.022, 0.007, 0.140), METAL)                             # stopa na szynę
        slab(p, [(-0.090, 0.006), (-0.044, 0.006), (-0.044, 0.016), (-0.050, 0.028), (-0.066, 0.034), (-0.084, 0.034),
                 (-0.090, 0.028)], 0.020, METAL)
        slab(p, [(0.020, 0.006), (0.055, 0.006), (0.050, 0.020), (0.030, 0.022)], 0.016, METAL)
        slab(p, [(-0.050, 0.016), (0.040, 0.016), (0.040, 0.024), (-0.050, 0.026)], 0.018, METAL, width_b=0.014)
        mirror_x(lambda s: p.box((0.0075 * s, los + 0.003, -0.068), (0.004, 0.010, 0.018), METAL))
        p.box((0, los, -0.067), (0.010, 0.012, 0.0025), STEEL)
        xcyl(p, -0.0128, 0.0128, 0.012, -0.062, 0.0100, METAL, n=12)                         # bęben wysokości
        for z in (-0.030, 0.020):
            xcyl(p, -0.011, -0.020, 0.004, z, 0.0055, BLACK, n=8)                            # pokrętła mocowania
    elif kind == 'reddot':
        p.box((0, 0.004, 0.0), (0.026, 0.008, 0.040), METAL)                                 # obejma szyny
        slab(p, [(-0.016, 0.008), (0.016, 0.008), (0.012, los - 0.010), (-0.012, los - 0.010)], 0.016, METAL)
        xcyl(p, 0.013, 0.022, 0.004, 0.0, 0.005, METAL, n=8)                                 # nakrętka obejmy
        lathe(p, [(-0.062, 0.0190), (-0.054, 0.0190), (-0.052, 0.0160), (0.050, 0.0160), (0.052, 0.0195), (0.062, 0.0195)],
              BLACK, n=12, y=los)
        p.tube((0, los + 0.015, 0.006), (0, los + 0.024, 0.006), 0.0075, BLACK, seg=8)       # pokrętła
        p.tube((0.015, los, 0.006), (0.024, los, 0.006), 0.0075, BLACK, seg=8)
        p.box((0, los, 0.0625), (0.024, 0.024, 0.001), STEEL)                                # soczewka
    else:
        p.box((0, 0.006, -0.070), (0.020, 0.012, 0.028), METAL)                              # podstawa z zaciskiem
        xcyl(p, 0.010, 0.016, 0.004, -0.070, 0.004, METAL, n=6)
        mirror_x(lambda s: p.box((0.0065 * s, los * 0.6, -0.074), (0.0035, los, 0.006), METAL))  # osłony
        p.box((0, los, -0.074), (0.012, 0.010, 0.003), STEEL)                                # przeziernik
        p.box((0, los, -0.0755), (0.0035, 0.0035, 0.001), BLACK)
    return p


def foregrip():
    """Chwyt przedni na szynę dolną: zacisk, rękojeść (lekko zwężona), zaślepka."""
    p = C.Part('AR15_Foregrip')
    p.box((0, -0.006, 0.0), (0.024, 0.012, 0.040), METAL)
    xcyl(p, -0.014, 0.014, -0.006, 0.0, 0.0035, METAL)
    lathe_y(p, [(-0.012, 0.0150), (-0.060, 0.0140), (-0.094, 0.0135), (-0.100, 0.0150), (-0.104, 0.0120)], BLACK)
    return p


# ---------- Magazynki ----------

def magazine(rounds):
    """Magazynek STANAG: 30 (wygięty) albo 20 (prosty), przetłoczenia na bokach, stopka. Pivot = środek, góra na +0,07."""
    p = C.Part(f'Mag_STANAG{rounds}')
    if rounds == 30:
        slab(p, [(0.031, 0.070), (0.033, 0.010), (0.040, -0.040), (0.052, -0.090), (0.060, -0.112), (0.006, -0.124),
                 (-0.004, -0.098), (-0.014, -0.050), (-0.024, 0.000), (-0.031, 0.070)], 0.0215, METAL)
        slab(p, [(0.063, -0.108), (0.066, -0.118), (0.004, -0.132), (0.002, -0.122)], 0.026, BLACK)
        rib = [(0.024, 0.040), (0.024, -0.020), (0.032, -0.070), (0.026, -0.072), (0.016, -0.020), (0.016, 0.040)]
    else:
        slab(p, [(0.031, 0.070), (0.032, -0.048), (-0.031, -0.048), (-0.031, 0.070)], 0.0215, METAL)
        p.box((0, -0.051, 0.0), (0.026, 0.006, 0.066), BLACK)
        rib = [(0.022, 0.040), (0.022, -0.030), (0.014, -0.030), (0.014, 0.040)]
    for s in (-1, 1):
        slab(p, rib, 0.0015, METAL, x=0.0112 * s)                                             # przetłoczenia
    p.box((0, 0.0725, -0.004), (0.0095, 0.006, 0.048), STEEL)                                # nabój w wargach
    p.box((0, 0.0705, 0.0), (0.020, 0.003, 0.058), METAL)                                    # wargi
    return p


MODULES = {
    'lower': lower,
    'upper_a1': lambda: upper('a1'), 'upper_a2': lambda: upper('a2'), 'upper_flat': lambda: upper('flat'),
    'ch_std': lambda: charging_handle('std'), 'ch_ext': lambda: charging_handle('ext'),
    'barrel_115': lambda: barrel('115'), 'barrel_145': lambda: barrel('145'), 'barrel_20': lambda: barrel('20'),
    'fsb': front_sight_base,
    'hg_carbine': lambda: handguard('carbine'), 'hg_tri': lambda: handguard('tri'), 'hg_rifle': lambda: handguard('rifle'),
    'hg_ris': lambda: handguard('ris'),
    'mz_a2': lambda: muzzle('a2'), 'mz_moderator': lambda: muzzle('moderator'), 'mz_brake': lambda: muzzle('brake'),
    'mz_suppressor': lambda: muzzle('suppressor'),
    'buf_carbine': lambda: buffer_tube('carbine'), 'buf_rifle': lambda: buffer_tube('rifle'),
    'stock_a2': lambda: stock('a2'), 'stock_car15': lambda: stock('car15'), 'stock_m4': lambda: stock('m4'),
    'grip_a1': lambda: grip('a1'), 'grip_a2': lambda: grip('a2'),
    'sight_handle': lambda: sight('handle'), 'sight_reddot': lambda: sight('reddot'), 'sight_buis': lambda: sight('buis'),
    'foregrip': foregrip, 'mag30': lambda: magazine(30), 'mag20': lambda: magazine(20),
}

# Wiersze planszy komponentów.
GROUPS = [
    ('Komory i rączki przeładowania', ['lower', 'upper_a1', 'upper_a2', 'upper_flat', 'ch_std', 'ch_ext']),
    ('Lufy i podstawa muszki', ['barrel_115', 'barrel_145', 'barrel_20', 'fsb']),
    ('Łoża', ['hg_carbine', 'hg_tri', 'hg_rifle', 'hg_ris']),
    ('Rury bufora, kolby, chwyty', ['buf_carbine', 'buf_rifle', 'stock_a2', 'stock_car15', 'stock_m4', 'grip_a1', 'grip_a2']),
    ('Urządzenia wylotowe', ['mz_a2', 'mz_moderator', 'mz_brake', 'mz_suppressor']),
    ('Celowniki, chwyt przedni, magazynki', ['sight_handle', 'sight_reddot', 'sight_buis', 'foregrip', 'mag30', 'mag20']),
]


def preset(upper_k, ch_k, barrel_k, hg_k, mz_k, buf_k, stock_k, grip_k, sight_k=None, fg=False, mag='mag30'):
    size = barrel_k.split('_')[1]
    L, g = BARRELS[size], GAS_Z[size]
    out = [('lower', (0, 0, 0)), (upper_k, (0, 0, 0)), (ch_k, CH_AT), (barrel_k, (0, 0, UPPER_LEN)),
           ('fsb', (0, 0, UPPER_LEN + g)), (hg_k, (0, 0, UPPER_LEN + HG_AT)), (mz_k, (0, 0, UPPER_LEN + L)),
           (buf_k, (0, 0, 0)), (stock_k, (0, 0, 0)), (grip_k, GRIP_AT), (mag, MAG_AT)]
    if sight_k:
        out.append((sight_k, (0, RAIL_TOP, RAIL_Z)))
    if fg:
        out.append(('foregrip', (0, RIS_RAIL_Y, UPPER_LEN + HG_AT + RIS_FOREGRIP_Z)))
    return out


PRESETS = [
    ('CAR-15', preset('upper_a1', 'ch_std', 'barrel_115', 'hg_tri', 'mz_moderator', 'buf_carbine', 'stock_car15', 'grip_a1', mag='mag20')),
    ('M16A2', preset('upper_a2', 'ch_std', 'barrel_20', 'hg_rifle', 'mz_a2', 'buf_rifle', 'stock_a2', 'grip_a2')),
    ('M4A1', preset('upper_flat', 'ch_ext', 'barrel_145', 'hg_ris', 'mz_a2', 'buf_carbine', 'stock_m4', 'grip_a2', sight_k='sight_reddot', fg=True)),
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


def center_of(ob):
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    size = max(max(v[i] for v in bb) - min(v[i] for v in bb) for i in range(3))
    return sum(bb, Vector()) / 8, size


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(FBX_DIR, exist_ok=True)
    part_dir = os.path.join(BLEND_DIR, 'AR15')
    os.makedirs(part_dir, exist_ok=True)
    mats = C.slot_materials((0.20, 0.20, 0.21), (0.06, 0.06, 0.06), (0.50, 0.48, 0.44), prefix='AR15_')
    col = bpy.data.collections.new('Modules')
    bpy.context.scene.collection.children.link(col)
    objs, slots, total = {}, [], 0
    LF = chr(10)
    for key, make in MODULES.items():
        ob = make().finish(mats, col)
        slots.append('%s: %s' % (ob.name, ' '.join(str(i) for i in sort_slots(ob))))
        objs[key] = ob
        C.export_rigid(ob, os.path.join(FBX_DIR, ob.name + '.fbx'))
        # Każdy komponent osobno: własny plik .blend (ten obiekt, jego siatka i materiały).
        bpy.data.libraries.write(os.path.join(part_dir, ob.name + '.blend'), {ob, ob.data, *mats}, fake_user=True)
        n = C.tris(ob)
        total += n
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        print('%-26s %4d tris  Unity x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f' % (ob.name, n, min(v.x for v in bb), max(v.x for v in bb),
              min(v.z for v in bb), max(v.z for v in bb), min(v.y for v in bb), max(v.y for v in bb)))
    print('razem', total, 'tris w', len(objs), 'komponentach')
    with open(os.path.join(FBX_DIR, 'AR15_Slots.txt'), 'w', encoding='utf-8', newline=LF) as f:
        f.write(LF.join(slots) + LF)

    # Złożone konfiguracje (kopie komponentów) do podglądu, jedna nad drugą.
    show = bpy.data.collections.new('Presets')
    bpy.context.scene.collection.children.link(show)
    for row, (name, parts) in enumerate(PRESETS):
        for key, at in parts:
            src = objs[key]
            dup = src.copy()
            dup.data = src.data
            dup.location = C.B(Vector(at)) + Vector((0, 0, -0.28 * row))
            show.objects.link(dup)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, 'Weapons_AR15.blend'))

    # Podgląd każdego komponentu osobno (3/4 z prawej) i plansza komponentów.
    cam = C.setup_render((300, 220))
    for o in show.objects:
        o.hide_render = True
    for o in col.objects:
        o.hide_render = True
    shots = {}
    for key, ob in objs.items():
        ob.hide_render = False
        c, size = center_of(ob)
        path = os.path.join(part_dir, ob.name + '.png')
        C.render_view(cam, c, 62, 20, max(0.05, size * 1.3), path)
        shots[key] = path
        ob.hide_render = True
    rows = [(title, [shots[k] for k in keys]) for title, keys in GROUPS]
    try:
        C.sheet(rows, os.path.join(BLEND_DIR, 'Weapons_AR15_Parts.png'))
    except ImportError:  # Blender bez PIL: plansza z osobnych podglądów skryptem sheet_ar15.py
        print('Plansza komponentów: brak PIL w Blenderze, uruchom ArtSource/Tools/sheet_ar15.py')

    for o in show.objects:
        o.hide_render = False
    cam = C.setup_render((1100, 860))
    # Bok prawy (okno wyrzutowe): kamera od +x Unity; lufa w prawo obrazu.
    C.render_view(cam, (0.0, 0.25, -0.30), 90, 0, 1.12, os.path.join(BLEND_DIR, 'Weapons_AR15_Preview.png'))
    C.render_view(cam, (0.0, 0.25, -0.30), 58, 20, 1.12, os.path.join(BLEND_DIR, 'Weapons_AR15_Preview34.png'))
    print('Gotowe:', ', '.join(n for n, _ in PRESETS))


if __name__ == '__main__':
    main()
