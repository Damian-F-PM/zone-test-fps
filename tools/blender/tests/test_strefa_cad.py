# Testy dodatku Strefa CAD bez interfejsu.
# Uruchamianie:
#   python_z_bpy tools/blender/tests/test_strefa_cad.py        (pip install bpy)
#   blender -b --factory-startup -P tools/blender/tests/test_strefa_cad.py
import math
import os
import sys
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import bpy  # noqa: E402  (przed bmesh/mathutils)
import bmesh  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

import strefa_cad  # noqa: E402
from strefa_cad import assembly, expr, features, geom, params  # noqa: E402

MM = 0.001
TESTS = []


def test(f):
    TESTS.append(f)
    return f


def close(a, b, tol=1e-6, msg=""):
    assert abs(a - b) <= tol, f"{msg}: {a} != {b}"


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if not hasattr(bpy.types.Scene, "strefa_cad"):
        strefa_cad.register()
    # jak w zwykłym Blenderze: bez auto-uruchamiania skryptów (sterowniki muszą być „proste”)
    bpy.context.preferences.filepaths.use_scripts_auto_execute = False


def update():
    bpy.context.view_layer.update()


def dims(ob):
    update()
    deps = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    xs = [v.co for v in me.vertices]
    lo = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs)))
    hi = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
    closed = all(len(lk) == 2 for lk in _edge_faces(me))
    nf = len(me.polygons)
    ev.to_mesh_clear()
    return hi - lo, lo, closed, nf


def _edge_faces(me):
    cnt = {}
    for p in me.polygons:
        for ek in p.edge_keys:
            cnt.setdefault(ek, []).append(p.index)
    return cnt.values()


def add_param(name, expression, unit="MM"):
    p = bpy.context.scene.strefa_cad.params.add()
    p.name = name
    p.unit = unit
    p.expression = expression
    return p


def primitive(kind):
    with bpy.context.temp_override(**_ctx()):
        bpy.ops.strefa_cad.primitive(kind=kind)
    return bpy.context.view_layer.objects.active


def _ctx():
    return {}


# ---------------------------------------------------------------- wyrażenia

@test
def wyrazenia_kolejnosc_cykle_i_bledy():
    vals, errs = expr.evaluate_all({"b": "a*2 + sin(30)", "a": "10", "c": "d", "d": "c", "e": "12,5"})
    close(vals["a"], 10)
    close(vals["b"], 20.5)
    close(vals["e"], 12.5)
    assert "c" in errs and "d" in errs
    for bad in ("__import__('os')", "a.b", "x[0]", "'tekst'", "lambda: 1"):
        try:
            expr.names(bad)
        except expr.ExprError:
            continue
        raise AssertionError(f"przepuszczone: {bad}")


# ---------------------------------------------------------------- parametry i wymiary

@test
def parametr_steruje_wymiarem_bryly():
    reset()
    add_param("szer", "40")
    add_param("wys", "szer/4")
    ob = primitive("BOX")
    mod = ob.modifiers[0]
    sid = features.socket_id(mod.node_group, "Szerokość X")
    assert params.detect_unit(ob, features.input_path(mod, sid)) == "LENGTH"
    err = params.bind(bpy.context.scene, ob, features.input_path(mod, sid), -1, "szer")
    assert err is None, err
    sz = features.socket_id(mod.node_group, "Wysokość Z")
    assert params.bind(bpy.context.scene, ob, features.input_path(mod, sz), -1, "wys + 2") is None
    params.recompute(bpy.context.scene)
    d, lo, closed, _ = dims(ob)
    close(d.x, 0.040, 1e-6, "szerokość")
    close(d.z, 0.012, 1e-6, "wysokość")
    close(lo.z, 0.0, 1e-6, "od podstawy")
    assert closed
    bpy.context.scene.strefa_cad.params["szer"].expression = "60"
    d, *_ = dims(ob)
    close(d.x, 0.060, 1e-6, "po zmianie parametru")
    close(d.z, 0.017, 1e-6, "parametr zależny")
    rows = list(params.iter_bindings(bpy.context.scene))
    assert len(rows) == 2
    assert all(fc.driver.is_simple_expression for _i, fc in rows), "sterownik wymaga skryptów"


@test
def wymiar_pola_rna_i_kat():
    reset()
    add_param("kat", "30", "DEG")
    add_param("l", "25")
    ob = primitive("CYLINDER")
    assert params.detect_unit(ob, "location") == "LENGTH"
    assert params.detect_unit(ob, "rotation_euler") == "ROTATION"
    scene = bpy.context.scene
    assert params.bind(scene, ob, "rotation_euler", 2, "kat") is None
    assert params.bind(scene, ob, "location", 0, "l*2") is None
    params.recompute(scene)
    update()
    close(ob.rotation_euler.z, math.radians(30), 1e-6)
    close(ob.location.x, 0.050, 1e-6)
    e, unit = params.unwrap(ob.animation_data.drivers.find("location", index=0).driver.expression)
    assert e == "l*2" and unit == "LENGTH", (e, unit)


@test
def zmiana_nazwy_parametru_poprawia_odwolania():
    reset()
    p = add_param("a", "10")
    add_param("b", "a*3")
    ob = primitive("BOX")
    scene = bpy.context.scene
    assert params.bind(scene, ob, "location", 2, "a + b") is None
    params.rename_param(scene, p, "baza")
    assert scene.strefa_cad.params["b"].expression == "baza*3"
    scene.strefa_cad.params["baza"].expression = "5"
    update()
    close(ob.location.z, 0.020, 1e-6)


# ---------------------------------------------------------------- bryły

@test
def walec_i_rura_maja_wymiary_z_pol():
    reset()
    cyl = primitive("CYLINDER")
    d, lo, closed, nf = dims(cyl)
    close(d.z, 0.030, 1e-6)
    close(d.x, 0.020, 1e-5)
    assert closed and nf == 12 + 2, nf
    tube = primitive("TUBE")
    m = tube.modifiers[0]
    features.set_input(m, "Średnica zewn.", 0.030)
    features.set_input(m, "Średnica wewn.", 0.020)
    features.set_input(m, "Wysokość", 0.050)
    tube.update_tag()
    d, lo, closed, _ = dims(tube)
    close(d.z, 0.050, 1e-6, "wysokość rury")
    close(d.x, 0.030, 1e-5, "średnica rury")
    close(lo.z, 0.0, 1e-6)
    assert closed


@test
def wyciagniecie_plaskiej_sciany_daje_zamknieta_bryle():
    reset()
    me = bpy.data.meshes.new("szkic")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.01)
    bm.to_mesh(me)
    ob = bpy.data.objects.new("szkic", me)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.strefa_cad.extrude(distance=0.015)
    d, lo, closed, nf = dims(ob)
    close(d.z, 0.015, 1e-6)
    close(d.x, 0.020, 1e-6)
    assert closed and nf == 6, nf
    features.set_input(ob.modifiers[0], "Symetrycznie", True)
    ob.update_tag()
    d, lo, closed, _ = dims(ob)
    close(lo.z, -0.0075, 1e-6, "symetrycznie")


@test
def wyciagniecie_krzywej():
    reset()
    cu = bpy.data.curves.new("szkic", "CURVE")
    sp = cu.splines.new("POLY")
    sp.points.add(3)
    for i, (x, y) in enumerate(((0, 0), (0.02, 0), (0.02, 0.01), (0, 0.01))):
        sp.points[i].co = (x, y, 0, 1)
    sp.use_cyclic_u = True
    ob = bpy.data.objects.new("szkic", cu)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.strefa_cad.extrude(distance=0.005)
    d, lo, closed, _ = dims(ob)
    close(d.z, 0.005, 1e-6)
    close(d.x, 0.020, 1e-6)
    assert closed


@test
def operacje_dodaja_modyfikatory():
    reset()
    ob = primitive("BOX")
    for k in ("CHAMFER", "SHELL", "PATTERN_LINE", "PATTERN_CIRC", "MIRROR"):
        bpy.ops.strefa_cad.modify(kind=k, count=6)
    types = [m.type for m in ob.modifiers]
    assert types == ["NODES", "BEVEL", "SOLIDIFY", "ARRAY", "ARRAY", "MIRROR"], types
    axis = ob.modifiers[4].offset_object
    update()
    close(axis.rotation_euler.z, 2 * math.pi / 6, 1e-6, "szyk kołowy 6×")
    assert axis.animation_data.drivers[0].driver.is_simple_expression


# ---------------------------------------------------------------- złożenie (geometria)

def _box(name, loc, rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=0.02)
    bm.to_mesh(me)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = Euler(rot)
    return ob


def _rel(rtype, a, b, ra, rb, **kw):
    scene = bpy.context.scene
    rel = scene.strefa_cad.relations.add()
    rel["type"] = [i[0] for i in assembly.REL_ITEMS].index(rtype)
    assembly._set_ref(rel.a, a, ra)
    assembly._set_ref(rel.b, b, rb)
    for k, v in kw.items():
        rel[k] = v
    return rel


@test
def przyleganie_sciana_do_sciany_z_odstepem():
    reset()
    a = _box("A", (0, 0, 0))
    b = _box("B", (0.05, 0.03, 0.04), (0.3, -0.5, 1.1))
    # górna ściana A (z=+1cm, normalna +Z), dolna ściana B (z=-1cm, normalna -Z)
    _rel(geom.MATE, a, b, (geom.PLANE, (0, 0, 0.01), (0, 0, 1), "A"),
         (geom.PLANE, (0, 0, -0.01), (0, 0, -1), "B"), distance=0.002)
    bad = assembly.solve(bpy.context.scene)
    assert bad == 0, bpy.context.scene.strefa_cad.relations[0].status
    update()
    pb = b.matrix_world @ Vector((0, 0, -0.01))
    nb = (b.matrix_world.to_3x3() @ Vector((0, 0, -1))).normalized()
    close(pb.z, 0.012, 1e-6, "styk z odstępem 2 mm")
    close(nb.z, -1.0, 1e-6, "ściany naprzeciw siebie")
    assert a.location.length < 1e-9, "odniesienie się nie rusza"


@test
def wspolosiowosc_zostawia_obrot_i_przesuw_wzdluz_osi():
    reset()
    a = _box("Wal", (0.1, 0, 0), (0, math.pi / 2, 0))   # oś lokalna Z wzdłuż świata X
    b = _box("Tuleja", (0.3, 0.05, -0.02), (0.2, 0.1, 0.4))
    _rel(geom.COAXIAL, a, b, (geom.AXIS, (0, 0, 0), (0, 0, 1), "A"), (geom.AXIS, (0, 0, 0), (0, 0, 1), "B"))
    assert assembly.solve(bpy.context.scene) == 0
    update()
    pb = b.matrix_world.translation
    db = (b.matrix_world.to_3x3() @ Vector((0, 0, 1))).normalized()
    close(abs(db.x), 1.0, 1e-6, "oś równoległa do X")
    close(pb.y, 0.0, 1e-6)
    close(pb.z, 0.0, 1e-6)
    close(pb.x, 0.3, 1e-6, "przesuw wzdłuż osi zachowany (minimalny ruch)")


@test
def kat_prostopadlosc_odleglosc_punkt():
    reset()
    a = _box("A", (0, 0, 0))
    b = _box("B", (0.1, 0.0, 0.0), (0.4, 0.2, 0))
    rel = _rel(geom.ANGLE, a, b, (geom.AXIS, (0, 0, 0), (0, 0, 1), "A"),
               (geom.AXIS, (0, 0, 0), (0, 0, 1), "B"), angle=math.radians(35))
    assert assembly.solve(bpy.context.scene) == 0
    update()
    db = b.matrix_world.to_3x3() @ Vector((0, 0, 1))
    close(math.degrees(db.angle(Vector((0, 0, 1)))), 35, 1e-4)
    rel["type"] = [i[0] for i in assembly.REL_ITEMS].index(geom.PERPENDICULAR)
    assert assembly.solve(bpy.context.scene) == 0
    update()
    db = b.matrix_world.to_3x3() @ Vector((0, 0, 1))
    close(db.normalized().z, 0.0, 1e-6)
    bpy.context.scene.strefa_cad.relations.clear()
    _rel(geom.DISTANCE, a, b, (geom.POINT, (0, 0, 0), (0, 0, 1), "A"),
         (geom.POINT, (0, 0, 0), (0, 0, 1), "B"), distance=0.07)
    assert assembly.solve(bpy.context.scene) == 0
    update()
    close(b.matrix_world.translation.length, 0.07, 1e-6)
    bpy.context.scene.strefa_cad.relations.clear()
    _rel(geom.COINCIDENT, a, b, (geom.POINT, (0.01, 0.01, 0.01), (0, 0, 1), "A"),
         (geom.POINT, (-0.01, -0.01, -0.01), (0, 0, 1), "B"))
    assert assembly.solve(bpy.context.scene) == 0


@test
def zablokowana_czesc_sie_nie_rusza_a_lancuch_sie_rozwiazuje():
    reset()
    a = _box("A", (0, 0, 0))
    b = _box("B", (0.1, 0.1, 0.1), (0.3, 0, 0))
    c = _box("C", (-0.1, 0.2, 0.0), (0, 0.5, 0))
    b.strefa_cad_grounded = True
    top = (geom.PLANE, (0, 0, 0.01), (0, 0, 1), "góra")
    bottom = (geom.PLANE, (0, 0, -0.01), (0, 0, -1), "dół")
    _rel(geom.MATE, a, b, top, bottom)   # b zablokowana → rusza się a
    _rel(geom.MATE, b, c, top, bottom)
    assert assembly.solve(bpy.context.scene) == 0
    update()
    close(b.location.x, 0.1, 1e-7, "zablokowana stoi")
    for rel in bpy.context.scene.strefa_cad.relations:
        assert rel.status == "OK", rel.status


@test
def na_zywo_czesc_idzie_za_odniesieniem():
    reset()
    a = _box("A", (0, 0, 0))
    b = _box("B", (0.05, 0, 0.05))
    _rel(geom.MATE, a, b, (geom.PLANE, (0, 0, 0.01), (0, 0, 1), "A"),
         (geom.PLANE, (0, 0, -0.01), (0, 0, -1), "B"))
    assembly.solve(bpy.context.scene)
    update()
    a.location.z = 0.1
    update()  # depsgraph_update_post → solver
    update()
    close((b.matrix_world @ Vector((0, 0, -0.01))).z, 0.11, 1e-6, "B poszła za A")


@test
def elementy_z_zaznaczenia_w_trybie_edycji():
    reset()
    a = _box("A", (0, 0, 0))
    bpy.context.view_layer.objects.active = a
    a.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(a.data)
    for f in bm.faces:
        f.select_set(f.normal.z > 0.9)
    bm.select_flush_mode()
    kind, c, n, _ = assembly.ref_from_edit_selection(a, geom.PLANE)
    assert kind == geom.PLANE
    close(c.z, 0.01, 1e-6)
    close(n.z, 1.0, 1e-6)
    # pętla wierzchołków górnej ściany jako oś (jak krawędź otworu)
    for f in bm.faces:
        f.select_set(False)
    for v in bm.verts:
        v.select_set(v.co.z > 0)
    kind, c, n, _ = assembly.ref_from_edit_selection(a, geom.AXIS)
    assert kind == geom.AXIS
    close(abs(n.z), 1.0, 1e-6)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- interfejs (atrapa układu)

class _OpProps:
    def __init__(self, idname):
        mod, name = idname.split(".")
        self._rna = getattr(getattr(bpy.ops, mod), name).get_rna_type()

    def __setattr__(self, k, v):
        if k != "_rna":
            assert k in self._rna.properties.keys(), f"brak właściwości operatora: {k}"
        object.__setattr__(self, k, v)


class FakeLayout:
    def __getattr__(self, name):
        return lambda *a, **k: self  # row, column, box, label, separator, split...

    def operator(self, idname, **kw):
        return _OpProps(idname)

    def menu(self, name, **kw):
        assert hasattr(bpy.types, name), f"brak menu {name}"

    def prop(self, data, prop, **kw):
        if prop.startswith("["):
            return
        assert prop in data.bl_rna.properties.keys(), f"brak pola {prop} w {data}"

    def template_list(self, ul, _id, data, coll, data2, idx, **kw):
        assert hasattr(bpy.types, ul), ul
        assert coll in data.bl_rna.properties.keys() and idx in data2.bl_rna.properties.keys()


@test
def interfejs_rysuje_sie_bez_bledow():
    reset()
    from strefa_cad import ui
    add_param("a", "10")
    ob = primitive("TUBE")
    bpy.ops.strefa_cad.modify(kind="CHAMFER")
    assert params.bind(bpy.context.scene, ob, "location", 0, "a") is None
    b = _box("B", (0, 0, 0))
    _rel(geom.MATE, ob, b, (geom.PLANE, (0, 0, 0), (0, 0, 1), "A"), (geom.PLANE, (0, 0, 0), (0, 0, 1), "B"))
    bpy.context.scene.strefa_cad.measure = "x"
    ctx = type("C", (), {})()
    ctx.scene = bpy.context.scene
    ctx.active_object = ob
    for cls in ui.classes:
        if hasattr(cls, "draw_item"):
            continue
        cls.draw(_Self(FakeLayout()), ctx)
    for item in bpy.context.scene.strefa_cad.params:
        ui.STREFA_CAD_UL_params.draw_item(None, ctx, FakeLayout(), None, item, 0, None, "", 0)
    for item in bpy.context.scene.strefa_cad.relations:
        ui.STREFA_CAD_UL_relations.draw_item(None, ctx, FakeLayout(), None, item, 0, None, "", 0)
    assert params.bind(bpy.context.scene, ob, "location", 1, "sqrt(a)") is not None, "funkcje tylko w parametrach"


class _Self:
    def __init__(self, layout):
        self.layout = layout


def main():
    failed = 0
    for t in TESTS:
        try:
            t()
            print(f"OK    {t.__name__}")
        except Exception:
            failed += 1
            print(f"BŁĄD  {t.__name__}")
            traceback.print_exc()
    print(f"\n{len(TESTS) - failed}/{len(TESTS)} testów przeszło")
    if failed:
        sys.exit(1)


main()
