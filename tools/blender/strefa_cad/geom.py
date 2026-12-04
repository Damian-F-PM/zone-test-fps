# Geometria relacji złożeniowych: elementy odniesienia (płaszczyzna, oś, punkt)
# i rozwiązywanie relacji przez ruch sztywny części.
# Tylko mathutils (bez bpy), żeby dało się testować poza interfejsem.

import math
from mathutils import Matrix, Quaternion, Vector

EPS = 1e-7

# Rodzaje elementów odniesienia
PLANE, AXIS, POINT = "PLANE", "AXIS", "POINT"


def any_perpendicular(v):
    v = Vector(v).normalized()
    other = Vector((1, 0, 0)) if abs(v.x) < 0.9 else Vector((0, 1, 0))
    return v.cross(other).normalized()


def world_ref(matrix_world, kind, loc, direction):
    """Element odniesienia w układzie świata: (punkt, kierunek jednostkowy)."""
    p = matrix_world @ Vector(loc)
    d = Vector(direction)
    if d.length < EPS:
        d = Vector((0, 0, 1))
    if kind == PLANE:
        # normalna przez odwrotną transpozycję (poprawna przy niejednolitej skali)
        n = matrix_world.to_3x3().inverted_safe().transposed() @ d
    else:
        n = matrix_world.to_3x3() @ d
    if n.length < EPS:
        n = Vector((0, 0, 1))
    return p, n.normalized()


def rigid_about(pivot, rotation=None, translation=None):
    """Macierz ruchu sztywnego: obrót wokół punktu `pivot`, potem przesunięcie."""
    m = Matrix.Identity(4)
    if rotation is not None:
        r = rotation.to_matrix().to_4x4()
        m = Matrix.Translation(pivot) @ r @ Matrix.Translation(-Vector(pivot))
    if translation is not None:
        m = Matrix.Translation(translation) @ m
    return m


def _rot_to(src, dst):
    src = src.normalized()
    dst = dst.normalized()
    if src.dot(dst) < -1 + 1e-9:
        # obrót o 180°: oś dowolna prostopadła
        return Quaternion(any_perpendicular(src), math.pi)
    return src.rotation_difference(dst)


def angle_between(a, b):
    return math.acos(max(-1.0, min(1.0, a.normalized().dot(b.normalized()))))


# Typy relacji (identyfikatory zgodne z enumem w assembly.py)
MATE = "MATE"                # przyleganie: płaszczyzny naprzeciw siebie, styk (+ odstęp)
FLUSH = "FLUSH"              # wyrównanie: płaszczyzny w tę samą stronę, w jednej płaszczyźnie
COAXIAL = "COAXIAL"          # współosiowość
COINCIDENT = "COINCIDENT"    # punkt na punkcie
PARALLEL = "PARALLEL"        # równoległość kierunków
PERPENDICULAR = "PERPENDICULAR"
DISTANCE = "DISTANCE"        # odległość (od płaszczyzny wzdłuż normalnej albo między punktami)
ANGLE = "ANGLE"              # kąt między kierunkami

ROTATION_TYPES = {MATE, FLUSH, COAXIAL, PARALLEL, PERPENDICULAR, ANGLE}


def target_direction(rtype, da, db, value, flip):
    """Kierunek, w który ma się obrócić kierunek części ruchomej (db)."""
    if rtype == MATE:
        t = -da
    elif rtype == FLUSH:
        t = da.copy()
    elif rtype in (COAXIAL, PARALLEL):
        t = da.copy() if db.dot(da) >= 0 else -da
    elif rtype == PERPENDICULAR:
        t = db - da * db.dot(da)
        if t.length < 1e-6:
            t = any_perpendicular(da)
        return t.normalized()  # odwrócenie nie ma tu znaczenia
    elif rtype == ANGLE:
        k = da.cross(db)
        if k.length < 1e-6:
            k = any_perpendicular(da)
        t = Quaternion(k.normalized(), value) @ da
        return t.normalized()
    else:
        return None
    return -t if flip else t


def residual(rtype, pa, da, pb, db, value, flip, kind_a=PLANE):
    """Błąd relacji: (błąd położenia w metrach, błąd kąta w radianach)."""
    ang = 0.0
    t = target_direction(rtype, da, db, value, flip)
    if t is not None:
        ang = angle_between(db, t)
    v = pa - pb
    if rtype in (MATE, FLUSH):
        lin = abs(v.dot(da) + value)
    elif rtype == COAXIAL:
        lin = (v - da * v.dot(da)).length
    elif rtype == COINCIDENT:
        lin = v.length
    elif rtype == DISTANCE:
        if kind_a == PLANE:
            lin = abs(abs((pb - pa).dot(da)) - value)
        elif kind_a == AXIS:
            w = pb - pa
            lin = abs((w - da * w.dot(da)).length - value)
        else:
            lin = abs(v.length - value)
    else:
        lin = 0.0
    return lin, ang


def solve_step(rtype, pa, da, pb, db, value, flip, kind_a=PLANE):
    """Ruch sztywny (macierz 4x4 świata) części B, który spełnia relację przy minimalnym ruchu.

    Swobodne stopnie swobody zostają: przyleganie pozwala przesuwać w płaszczyźnie,
    współosiowość pozwala obracać i przesuwać wzdłuż osi itd.
    """
    rot = None
    t = target_direction(rtype, da, db, value, flip)
    if t is not None and angle_between(db, t) > 1e-9:
        rot = _rot_to(db, t)
    # pb nie zmienia się przy obrocie wokół pb
    v = pa - pb
    trans = None
    if rtype in (MATE, FLUSH):
        # płaszczyzna B ma leżeć w płaszczyźnie A przesuniętej o `value` wzdłuż normalnej A
        trans = da * (v.dot(da) + value)
    elif rtype == COAXIAL:
        trans = v - da * v.dot(da)
    elif rtype == COINCIDENT:
        trans = v
    elif rtype == DISTANCE:
        w = pb - pa
        if kind_a == PLANE:
            cur = w.dot(da)
            s = 1.0 if cur >= 0 else -1.0
            if flip:
                s = -s
            trans = da * (s * value - cur)
        else:
            if kind_a == AXIS:
                w = w - da * w.dot(da)
            if w.length < 1e-9:
                w = any_perpendicular(da) * 1e-9
            trans = w.normalized() * (value - w.length)
    if rot is None and (trans is None or trans.length < 1e-12):
        return None
    return rigid_about(pb, rot, trans)


def fit_plane(points):
    """Środek i normalna płaszczyzny najlepiej dopasowanej do punktów (min. 3)."""
    n = len(points)
    c = sum((Vector(p) for p in points), Vector()) / n
    # macierz kowariancji 3x3, najmniejszy wektor własny przez odwrotną iterację potęgową
    cov = Matrix(((0.0,) * 3,) * 3)
    for p in points:
        d = Vector(p) - c
        for i in range(3):
            for j in range(3):
                cov[i][j] += d[i] * d[j]
    tr = cov[0][0] + cov[1][1] + cov[2][2]
    # przesunięcie widma: największy wektor własny (tr*I - cov) = najmniejszy cov
    shifted = Matrix.Identity(3) * (tr + 1e-12) - cov
    v = Vector((0.3, 0.5, 0.8))
    for _ in range(100):
        w = shifted @ v
        if w.length < 1e-15:
            break
        v = w.normalized()
    return c, v.normalized()
