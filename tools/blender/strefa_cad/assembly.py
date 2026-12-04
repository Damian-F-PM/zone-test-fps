# Relacje złożeniowe między częściami (jak Joints / Constraints w Fusion 360):
# przyleganie, wyrównanie, współosiowość, punkt na punkcie, równoległość, prostopadłość,
# odległość, kąt. Relacja zapamiętuje element odniesienia każdej części (płaszczyzna, oś,
# punkt) w układzie lokalnym obiektu, a solver przesuwa część ruchomą ruchem sztywnym.
#
# Kierunek: część aktywna (zaznaczona ostatnia) jest odniesieniem i stoi, druga się dopasowuje.
# Część „zablokowana” (uziemiona) nigdy się nie rusza.

import math

import bmesh
import bpy
from bpy.app.handlers import persistent
from bpy.props import BoolProperty, EnumProperty, FloatProperty, FloatVectorProperty, PointerProperty, StringProperty
from mathutils import Vector

from . import geom

REL_ITEMS = [
    (geom.MATE, "Przyleganie", "Płaszczyzny naprzeciw siebie, styk (opcjonalnie odstęp)", "SNAP_FACE", 0),
    (geom.FLUSH, "Wyrównanie", "Płaszczyzny zwrócone w tę samą stronę, w jednej płaszczyźnie", "ALIGN_TOP", 1),
    (geom.COAXIAL, "Współosiowość", "Osie na jednej prostej (obrót i przesuw wzdłuż osi wolne)", "MESH_CYLINDER", 2),
    (geom.COINCIDENT, "Punkt na punkcie", "Punkty w tym samym miejscu (obroty wolne)", "SNAP_VERTEX", 3),
    (geom.PARALLEL, "Równoległość", "Kierunki równoległe (tylko obrót)", "MOD_LINEART", 4),
    (geom.PERPENDICULAR, "Prostopadłość", "Kierunki prostopadłe (tylko obrót)", "SNAP_PERPENDICULAR", 5),
    (geom.DISTANCE, "Odległość", "Odległość od płaszczyzny, osi albo punktu", "DRIVER_DISTANCE", 6),
    (geom.ANGLE, "Kąt", "Kąt między kierunkami", "DRIVER_ROTATIONAL_DIFFERENCE", 7),
]
REL_ICON = {i[0]: i[3] for i in REL_ITEMS}
REL_LABEL = {i[0]: i[1] for i in REL_ITEMS}
KIND_ITEMS = [(geom.PLANE, "Płaszczyzna", ""), (geom.AXIS, "Oś", ""), (geom.POINT, "Punkt", "")]
AXIS_ITEMS = [("X", "X", "Lokalna oś X obiektu"), ("Y", "Y", "Lokalna oś Y obiektu"),
              ("Z", "Z", "Lokalna oś Z obiektu")]

# Jakie elementy odniesienia ma sens brać w trybie obiektowym (z osi lokalnych)
DEFAULT_KIND = {
    geom.MATE: geom.PLANE, geom.FLUSH: geom.PLANE, geom.COAXIAL: geom.AXIS,
    geom.COINCIDENT: geom.POINT, geom.PARALLEL: geom.AXIS, geom.PERPENDICULAR: geom.AXIS,
    geom.DISTANCE: geom.PLANE, geom.ANGLE: geom.AXIS,
}

TOL_LIN = 1e-5   # 0,01 mm
TOL_ANG = 1e-4   # ~0,006°


def _on_rel_change(self, context):
    scene = self.id_data
    if isinstance(scene, bpy.types.Scene) and scene.strefa_cad.live_solve:
        solve(scene)


class CadRef(bpy.types.PropertyGroup):
    obj: PointerProperty(name="Część", type=bpy.types.Object)
    kind: EnumProperty(name="Element", items=KIND_ITEMS, default=geom.PLANE)
    loc: FloatVectorProperty(name="Punkt", size=3, subtype="TRANSLATION")
    dir: FloatVectorProperty(name="Kierunek", size=3, default=(0, 0, 1), subtype="DIRECTION")
    label: StringProperty()


class CadRelation(bpy.types.PropertyGroup):
    # name = opis na liście
    type: EnumProperty(name="Relacja", items=REL_ITEMS, update=_on_rel_change)
    a: PointerProperty(type=CadRef)  # odniesienie
    b: PointerProperty(type=CadRef)  # część dopasowywana
    distance: FloatProperty(name="Odstęp", subtype="DISTANCE", unit="LENGTH", update=_on_rel_change,
                            description="Odstęp między elementami (przyleganie, wyrównanie, odległość)")
    angle: FloatProperty(name="Kąt", subtype="ANGLE", unit="ROTATION", default=math.radians(90),
                         update=_on_rel_change)
    flip: BoolProperty(name="Odwróć", update=_on_rel_change,
                       description="Odwraca kierunek (np. przyleganie ↔ wyrównanie, strona odległości)")
    mute: BoolProperty(name="Wyłączona", update=_on_rel_change)
    status: StringProperty()  # "", "OK", komunikat błędu


def rel_value(rel):
    return rel.angle if rel.type == geom.ANGLE else rel.distance


# ---------------------------------------------------------------- elementy z zaznaczenia

def ref_from_object(ob, kind, axis="Z"):
    d = {"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis]
    return kind, (0.0, 0.0, 0.0), d, f"{ob.name}: oś {axis}" if kind != geom.POINT else f"{ob.name}: początek"


def ref_from_edit_selection(ob, want_kind):
    """Element odniesienia z zaznaczenia w trybie edycji (współrzędne lokalne obiektu).

    Ściany: płaszczyzna (środek + normalna), dla osi: oś przez środek wzdłuż normalnej.
    Jedna krawędź / dwa wierzchołki: oś wzdłuż krawędzi.
    Pętla krawędzi albo ≥3 wierzchołki (np. otwór): środek + normalna dopasowanej płaszczyzny.
    Jeden wierzchołek: punkt.
    """
    if ob.type != "MESH":
        return None
    bm = bmesh.from_edit_mesh(ob.data)
    faces = [f for f in bm.faces if f.select]
    verts = [v for v in bm.verts if v.select]
    edges = [e for e in bm.edges if e.select]
    if faces:
        area = sum(f.calc_area() for f in faces) or 1.0
        c = sum((f.calc_center_median() * f.calc_area() for f in faces), Vector()) / area
        n = sum((f.normal * f.calc_area() for f in faces), Vector())
        if n.length < 1e-9:
            c2, n = geom.fit_plane([v.co for v in verts])
        kind = geom.AXIS if want_kind == geom.AXIS else (geom.POINT if want_kind == geom.POINT else geom.PLANE)
        return kind, c, n.normalized(), f"{ob.name}: {len(faces)} ść."
    if len(verts) == 1:
        return geom.POINT, verts[0].co.copy(), Vector((0, 0, 1)), f"{ob.name}: wierzchołek"
    if len(verts) == 2 or len(edges) == 1:
        a, b = (edges[0].verts if len(edges) == 1 else verts)
        d = b.co - a.co
        kind = geom.POINT if want_kind == geom.POINT else geom.AXIS
        return kind, (a.co + b.co) / 2, d.normalized(), f"{ob.name}: krawędź"
    if len(verts) >= 3:
        c, n = geom.fit_plane([v.co for v in verts])
        if want_kind == geom.POINT:
            kind = geom.POINT
        else:
            kind = geom.AXIS if want_kind == geom.AXIS else geom.PLANE
        return kind, c, n, f"{ob.name}: {len(verts)} wierzch."
    return None


def _set_ref(ref, ob, data):
    kind, loc, d, label = data
    ref.obj = ob
    ref.kind = kind
    ref.loc = loc
    ref.dir = d
    ref.label = label


# ---------------------------------------------------------------- solver

def _grounded(ob):
    return ob is None or ob.strefa_cad_grounded


def _world(ref):
    return geom.world_ref(ref.obj.matrix_world, ref.kind, ref.loc, ref.dir)


def relation_error(rel):
    if not rel.a.obj or not rel.b.obj:
        return None
    pa, da = _world(rel.a)
    pb, db = _world(rel.b)
    return geom.residual(rel.type, pa, da, pb, db, rel_value(rel), rel.flip, rel.a.kind)


def _apply(rel):
    """Jeden krok: przesuwa część ruchomą. Zwraca True, gdy coś się ruszyło."""
    if rel.mute or not rel.a.obj or not rel.b.obj or rel.a.obj == rel.b.obj:
        return False
    ref, mov = rel.a, rel.b
    if _grounded(mov.obj):
        if _grounded(ref.obj):
            return False
        ref, mov = mov, ref  # dopasuj odniesienie do zablokowanej części
    pa, da = _world(ref)
    pb, db = _world(mov)
    m = geom.solve_step(rel.type, pa, da, pb, db, rel_value(rel), rel.flip, ref.kind)
    if m is None:
        return False
    mov.obj.matrix_world = m @ mov.obj.matrix_world
    return True


_solving = False


def solve(scene, iterations=30, in_handler=False):
    """Rozwiązuje wszystkie relacje (kolejno, aż się ustabilizują). Zwraca liczbę niespełnionych."""
    global _solving
    if _solving:
        return 0
    _solving = True
    try:
        rels = [r for r in scene.strefa_cad.relations if not r.mute]
        for _ in range(iterations):
            moved = False
            for rel in rels:
                moved |= _apply(rel)
            # dzieci przesuniętych części przeliczą się dopiero po ocenie sceny
            if moved and not in_handler:
                bpy.context.view_layer.update()
            if not moved or _all_ok(rels):
                break
        bad = 0
        for rel in scene.strefa_cad.relations:
            err = relation_error(rel)
            if rel.mute:
                st = ""
            elif err is None:
                st = "Brak części"
            elif err[0] > TOL_LIN or err[1] > TOL_ANG:
                st = f"Niespełniona (Δ {err[0] * 1000:.2f} mm, {math.degrees(err[1]):.2f}°)"
            else:
                st = "OK"
            if st not in ("", "OK"):
                bad += 1
            if rel.status != st:
                rel.status = st
        return bad
    finally:
        _solving = False


def _all_ok(rels):
    for rel in rels:
        err = relation_error(rel)
        if err and (err[0] > TOL_LIN or err[1] > TOL_ANG):
            return False
    return True


@persistent
def _on_depsgraph(scene, depsgraph):
    if _solving or not scene.strefa_cad.live_solve or not scene.strefa_cad.relations:
        return
    parts = set()
    for rel in scene.strefa_cad.relations:
        if rel.a.obj:
            parts.add(rel.a.obj.name)
        if rel.b.obj:
            parts.add(rel.b.obj.name)
    for upd in depsgraph.updates:
        if upd.is_updated_transform and isinstance(upd.id, bpy.types.Object) and upd.id.name in parts:
            if not _all_ok([r for r in scene.strefa_cad.relations if not r.mute]):
                solve(scene, in_handler=True)
            return


# ---------------------------------------------------------------- operatory

class CAD_OT_rel_add(bpy.types.Operator):
    bl_idname = "strefa_cad.rel_add"
    bl_label = "Dodaj relację"
    bl_description = ("Zaznacz dwie części; aktywna (ostatnia) stoi, druga się dopasowuje. "
                      "W trybie obiektowym używa osi lokalnych, w trybie edycji zaznaczonych ścian, "
                      "krawędzi albo wierzchołków (zaznacz element na każdej z dwóch części)")
    bl_options = {"REGISTER", "UNDO"}

    type: EnumProperty(name="Relacja", items=REL_ITEMS)
    axis: EnumProperty(name="Oś lokalna", items=AXIS_ITEMS, default="Z",
                       description="W trybie obiektowym: która oś lokalna (albo normalna płaszczyzny) obiektu")
    distance: FloatProperty(name="Odstęp", subtype="DISTANCE", unit="LENGTH")
    angle: FloatProperty(name="Kąt", subtype="ANGLE", unit="ROTATION", default=math.radians(90))
    flip: BoolProperty(name="Odwróć")

    @classmethod
    def poll(cls, context):
        return context.mode in ("OBJECT", "EDIT_MESH")

    def draw(self, context):
        lay = self.layout
        lay.prop(self, "type")
        if context.mode == "OBJECT":
            lay.prop(self, "axis", expand=True)
        if self.type in (geom.MATE, geom.FLUSH, geom.DISTANCE):
            lay.prop(self, "distance")
        if self.type == geom.ANGLE:
            lay.prop(self, "angle")
        lay.prop(self, "flip")

    def execute(self, context):
        want = DEFAULT_KIND[self.type]
        if context.mode == "EDIT_MESH":
            obs = list(context.objects_in_mode_unique_data)
            active = context.edit_object
            others = [o for o in obs if o != active]
            if not others:
                self.report({"ERROR"}, "Zaznacz dwie części i wejdź w tryb edycji obu (Tab), "
                                       "potem wskaż element na każdej")
                return {"CANCELLED"}
            other = others[0]
            for o in (active, other):
                o.update_from_editmode()
            ra = ref_from_edit_selection(active, want)
            rb = ref_from_edit_selection(other, want)
            if not ra or not rb:
                self.report({"ERROR"}, "Na każdej części zaznacz ścianę, krawędź albo wierzchołki")
                return {"CANCELLED"}
        else:
            active = context.active_object
            others = [o for o in context.selected_objects if o != active]
            if not active or not others:
                self.report({"ERROR"}, "Zaznacz dwie części (aktywna = odniesienie)")
                return {"CANCELLED"}
            other = others[0]
            ra = ref_from_object(active, want, self.axis)
            rb = ref_from_object(other, want, self.axis)

        scene = context.scene
        props = scene.strefa_cad
        rel = props.relations.add()
        rel["type"] = [i[0] for i in REL_ITEMS].index(self.type)
        _set_ref(rel.a, active, ra)
        _set_ref(rel.b, other, rb)
        rel["distance"] = self.distance
        rel["angle"] = self.angle
        rel["flip"] = self.flip
        rel.name = f"{REL_LABEL[self.type]}: {other.name} → {active.name}"
        props.rel_index = len(props.relations) - 1
        if context.mode == "EDIT_MESH":
            bpy.ops.object.mode_set(mode="OBJECT")
        bad = solve(scene)
        if bad:
            self.report({"WARNING"}, "Część relacji nie da się spełnić (sprzeczne albo zablokowane części)")
        return {"FINISHED"}


class CAD_OT_rel_remove(bpy.types.Operator):
    bl_idname = "strefa_cad.rel_remove"
    bl_label = "Usuń relację"
    bl_description = "Usuwa zaznaczoną relację (części zostają tam, gdzie są)"
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        p = context.scene.strefa_cad
        return 0 <= p.rel_index < len(p.relations)

    def execute(self, context):
        p = context.scene.strefa_cad
        p.relations.remove(p.rel_index)
        p.rel_index = min(p.rel_index, len(p.relations) - 1)
        return {"FINISHED"}


class CAD_OT_solve(bpy.types.Operator):
    bl_idname = "strefa_cad.solve"
    bl_label = "Rozwiąż złożenie"
    bl_description = "Ustawia części tak, żeby spełniały wszystkie relacje"
    bl_options = {"REGISTER", "UNDO"}

    def execute(self, context):
        bad = solve(context.scene)
        if bad:
            self.report({"WARNING"}, f"Niespełnione relacje: {bad}")
        else:
            self.report({"INFO"}, "Złożenie spełnia wszystkie relacje")
        return {"FINISHED"}


class CAD_OT_ground(bpy.types.Operator):
    bl_idname = "strefa_cad.ground"
    bl_label = "Zablokuj / odblokuj część"
    bl_description = "Zablokowana (uziemiona) część nigdy nie rusza się przy rozwiązywaniu relacji"
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        return bool(context.selected_objects)

    def execute(self, context):
        obs = context.selected_objects
        state = not all(o.strefa_cad_grounded for o in obs)
        for o in obs:
            o.strefa_cad_grounded = state
        return {"FINISHED"}


class CAD_OT_measure(bpy.types.Operator):
    bl_idname = "strefa_cad.measure"
    bl_label = "Zmierz"
    bl_description = ("Odległość i kąt między dwiema częściami (tryb obiektowy: początki i osie Z) "
                      "albo zaznaczonymi elementami w trybie edycji dwóch części, albo w jednej części "
                      "między dwoma wierzchołkami")
    bl_options = {"REGISTER"}

    def execute(self, context):
        props = context.scene.strefa_cad
        if context.mode == "EDIT_MESH":
            obs = list(context.objects_in_mode_unique_data)
            if len(obs) == 1:
                ob = obs[0]
                ob.update_from_editmode()
                sel = [ob.matrix_world @ v.co for v in ob.data.vertices if v.select]
                if len(sel) != 2:
                    self.report({"ERROR"}, "Zaznacz dwa wierzchołki albo elementy na dwóch częściach")
                    return {"CANCELLED"}
                d = sel[1] - sel[0]
                txt = (f"{d.length * 1000:.2f} mm  (ΔX {d.x * 1000:.2f}, ΔY {d.y * 1000:.2f}, "
                       f"ΔZ {d.z * 1000:.2f})")
                props.measure = txt
                self.report({"INFO"}, txt)
                return {"FINISHED"}
            a = context.edit_object
            b = [o for o in obs if o != a][0]
            for o in (a, b):
                o.update_from_editmode()
            ra = ref_from_edit_selection(a, geom.PLANE)
            rb = ref_from_edit_selection(b, geom.PLANE)
            if not ra or not rb:
                self.report({"ERROR"}, "Zaznacz element na każdej części")
                return {"CANCELLED"}
            pa, da = geom.world_ref(a.matrix_world, *ra[:3])
            pb, db = geom.world_ref(b.matrix_world, *rb[:3])
        else:
            a = context.active_object
            others = [o for o in context.selected_objects if o != a]
            if not a or not others:
                self.report({"ERROR"}, "Zaznacz dwie części")
                return {"CANCELLED"}
            b = others[0]
            pa, da = geom.world_ref(a.matrix_world, geom.AXIS, (0, 0, 0), (0, 0, 1))
            pb, db = geom.world_ref(b.matrix_world, geom.AXIS, (0, 0, 0), (0, 0, 1))
        v = pb - pa
        ang = math.degrees(geom.angle_between(da, db))
        txt = f"{v.length * 1000:.2f} mm, wzdłuż normalnej {v.dot(da) * 1000:.2f} mm, kąt {ang:.2f}°"
        props.measure = txt
        self.report({"INFO"}, txt)
        return {"FINISHED"}


classes = (CadRef, CadRelation, CAD_OT_rel_add, CAD_OT_rel_remove, CAD_OT_solve, CAD_OT_ground,
           CAD_OT_measure)


def register_handlers():
    if _on_depsgraph not in bpy.app.handlers.depsgraph_update_post:
        bpy.app.handlers.depsgraph_update_post.append(_on_depsgraph)


def unregister_handlers():
    if _on_depsgraph in bpy.app.handlers.depsgraph_update_post:
        bpy.app.handlers.depsgraph_update_post.remove(_on_depsgraph)
