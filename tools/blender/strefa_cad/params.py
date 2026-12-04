# Parametry użytkownika (jak "Change Parameters" w Fusion 360) i wymiary powiązane z nimi.
# Parametr = nazwa + wyrażenie. Wymiar (dowolne pole Blendera, także wejście Geometry Nodes)
# wiąże się z parametrem sterownikiem (driver), więc zmiana parametru przebudowuje model.

import math
import re

import bpy
from bpy.props import EnumProperty, FloatProperty, IntProperty, StringProperty

from . import expr

PARAM_PATH = "strefa_cad.params"

# Jednostki celu: parametry długości są w mm, kąty w stopniach; Blender trzyma metry i radiany.
UNIT_FACTORS = {"LENGTH": 0.001, "ROTATION": math.pi / 180.0, "NONE": 1.0}
UNIT_ITEMS = [
    ("AUTO", "Automatycznie", "Jednostka wg pola (długość: mm, kąt: °)"),
    ("LENGTH", "Długość (mm)", "Wyrażenie w milimetrach"),
    ("ROTATION", "Kąt (°)", "Wyrażenie w stopniach"),
    ("NONE", "Liczba", "Bez przeliczania (np. liczba segmentów)"),
]
PARAM_UNIT_ITEMS = [
    ("MM", "mm", "Długość w milimetrach"),
    ("DEG", "°", "Kąt w stopniach"),
    ("NONE", "–", "Liczba bez jednostki"),
]

_WRAP_RE = re.compile(r"^\((?P<e>.*)\)\*(?P<f>[0-9.e-]+)$", re.S)


# ---------------------------------------------------------------- przeliczanie

def recompute(scene):
    props = scene.strefa_cad
    values, errors = expr.evaluate_all({p.name: p.expression for p in props.params})
    for p in props.params:
        err = errors.get(p.name, "")
        if p.error != err:
            p.error = err
        if p.name in values and abs(p.value - values[p.name]) > 1e-12:
            p.value = values[p.name]
    # sterowniki czytające parametry: wymuś ponowną ocenę
    for idb, _fc in iter_bindings(scene):
        idb.update_tag()
    scene.update_tag()


def _on_expression(self, context):
    scene = self.id_data
    if isinstance(scene, bpy.types.Scene):
        recompute(scene)


class CadParam(bpy.types.PropertyGroup):
    # name (wbudowane) = nazwa parametru; zmiana tylko operatorem, który poprawia odwołania
    expression: StringProperty(name="Wyrażenie", default="10", update=_on_expression,
                               description="Wartość albo wyrażenie z innymi parametrami, np. dlugosc/2 + 3")
    value: FloatProperty(name="Wartość", description="Wynik wyrażenia (tylko do odczytu)")
    unit: EnumProperty(name="Jednostka", items=PARAM_UNIT_ITEMS, default="MM")
    comment: StringProperty(name="Komentarz")
    error: StringProperty(name="Błąd")


def unique_name(scene, base="p"):
    names = {p.name for p in scene.strefa_cad.params}
    i = 1
    while f"{base}{i}" in names:
        i += 1
    return f"{base}{i}"


def validate_name(scene, name, ignore=None):
    if not expr.NAME_RE.match(name or ""):
        return "Nazwa: litery łacińskie, cyfry i _, zaczyna się literą"
    if name in expr.RESERVED:
        return f"„{name}” to nazwa funkcji"
    if any(p.name == name and p != ignore for p in scene.strefa_cad.params):
        return f"Parametr „{name}” już jest"
    return None


# ---------------------------------------------------------------- sterowniki

def wrap(expression, unit):
    f = UNIT_FACTORS[unit]
    return expression if f == 1.0 else f"({expression})*{f!r}"


def unwrap(driver_expression):
    m = _WRAP_RE.match(driver_expression or "")
    if m:
        f = float(m.group("f"))
        for unit, uf in UNIT_FACTORS.items():
            if abs(uf - f) < 1e-12:
                return m.group("e"), unit
    return driver_expression, "NONE"


def _id_collections():
    d = bpy.data
    return (d.objects, d.meshes, d.curves, d.materials, d.node_groups, d.scenes, d.lights,
            d.cameras, d.collections, d.worlds)


def iter_bindings(scene):
    """(ID, FCurve) sterowników, które czytają parametry tej sceny."""
    for coll in _id_collections():
        for idb in coll:
            ad = getattr(idb, "animation_data", None)
            if not ad:
                continue
            for fc in ad.drivers:
                for var in fc.driver.variables:
                    t = var.targets[0]
                    if t.id == scene and t.data_path.startswith(PARAM_PATH):
                        yield idb, fc
                        break


def detect_unit(idb, path):
    """Jednostka pola: LENGTH / ROTATION / NONE."""
    # wejście modyfikatora Geometry Nodes: modifiers["X"]["Socket_2"]
    m = re.match(r'^modifiers\["(?P<mod>(?:[^"\\]|\\.)*)"\]\["(?P<sock>[^"]+)"\]$', path)
    if m and isinstance(idb, bpy.types.Object):
        mod = idb.modifiers.get(m.group("mod"))
        if mod and mod.type == "NODES" and mod.node_group:
            for item in mod.node_group.interface.items_tree:
                if getattr(item, "identifier", None) == m.group("sock"):
                    sub = getattr(item, "subtype", "NONE")
                    return {"DISTANCE": "LENGTH", "ANGLE": "ROTATION"}.get(sub, "NONE")
        return "NONE"
    owner, name = idb, path
    if "." in path and not path.endswith("]"):
        head, name = path.rsplit(".", 1)
        try:
            owner = idb.path_resolve(head)
        except ValueError:
            return "NONE"
    elif path.endswith("]") and "[" in path:
        return "NONE"
    try:
        prop = owner.bl_rna.properties[name]
    except (KeyError, AttributeError):
        return "NONE"
    unit = getattr(prop, "unit", "NONE")
    return unit if unit in ("LENGTH", "ROTATION") else "NONE"


def bind(scene, idb, path, index, expression, unit="AUTO"):
    """Wiąże pole z wyrażeniem parametrów. Zwraca opis błędu albo None."""
    try:
        used = expr.names(expression)
    except expr.ExprError as e:
        return str(e)
    if "(" in expression and any(f + "(" in expression.replace(" ", "") for f in expr.FUNCS):
        # sterownik Blendera liczy funkcje inaczej (radiany) i wymaga skryptów: funkcje tylko w parametrach
        return "Funkcje (sin, sqrt…) wpisz w parametrze, a wymiar powiąż z tym parametrem"
    known = {p.name for p in scene.strefa_cad.params}
    missing = [n for n in used if n not in known]
    if missing:
        return "Nieznane parametry: " + ", ".join(missing)
    if unit == "AUTO":
        unit = detect_unit(idb, path)
    unbind(idb, path, index)
    try:
        fc = idb.driver_add(path, index) if index >= 0 else idb.driver_add(path)
    except TypeError:
        fc = idb.driver_add(path)
    if isinstance(fc, list):
        return "Wskaż jedną składową wektora (np. tylko Z)"
    for mod in list(fc.modifiers):
        fc.modifiers.remove(mod)
    drv = fc.driver
    drv.type = "SCRIPTED"
    for v in list(drv.variables):
        drv.variables.remove(v)
    for n in used:
        var = drv.variables.new()
        var.name = n
        var.type = "SINGLE_PROP"
        t = var.targets[0]
        t.id_type = "SCENE"
        t.id = scene
        t.data_path = f'{PARAM_PATH}["{n}"].value'
    if not used:
        # stała bez parametrów: zmienna-kotwica, żeby wymiar był widoczny na liście powiązań
        var = drv.variables.new()
        var.name = "_strefa"
        var.type = "SINGLE_PROP"
        var.targets[0].id_type = "SCENE"
        var.targets[0].id = scene
        var.targets[0].data_path = f"{PARAM_PATH}_anchor"
    drv.expression = wrap(expression.strip().replace(",", ".") if "(" not in expression else expression.strip(), unit)
    idb.update_tag()
    return None


def unbind(idb, path, index=-1):
    ad = idb.animation_data
    if not ad:
        return False
    for fc in list(ad.drivers):
        if fc.data_path == path and (index < 0 or fc.array_index == index):
            ad.drivers.remove(fc)
            return True
    return False


def rename_param(scene, param, new):
    old = param.name
    for p in scene.strefa_cad.params:
        if p != param and re.search(rf"\b{re.escape(old)}\b", p.expression):
            p["expression"] = expr.rename_in(p.expression, old, new)
    for _idb, fc in list(iter_bindings(scene)):
        drv = fc.driver
        for var in drv.variables:
            if var.name == old:
                var.name = new
                var.targets[0].data_path = f'{PARAM_PATH}["{new}"].value'
        drv.expression = expr.rename_in(drv.expression, old, new)
    param.name = new
    recompute(scene)


# ---------------------------------------------------------------- operatory

_hover = {}  # pole wskazane w menu kontekstowym (ID, ścieżka, indeks)


def _capture_hovered(context):
    prop = getattr(context, "property", None)
    if prop and prop[0] is not None:
        idb, path, index = prop
        return idb, path, index
    ptr = getattr(context, "button_pointer", None)
    bprop = getattr(context, "button_prop", None)
    if ptr is not None and bprop is not None and ptr.id_data is not None:
        try:
            return ptr.id_data, ptr.path_from_id(bprop.identifier), -1
        except ValueError:
            pass
    return None


class CAD_OT_param_add(bpy.types.Operator):
    bl_idname = "strefa_cad.param_add"
    bl_label = "Dodaj parametr"
    bl_description = "Nowy parametr użytkownika (nazwa, wyrażenie, jednostka)"
    bl_options = {"REGISTER", "UNDO"}

    name: StringProperty(name="Nazwa")
    expression: StringProperty(name="Wyrażenie", default="10")
    unit: EnumProperty(name="Jednostka", items=PARAM_UNIT_ITEMS, default="MM")
    comment: StringProperty(name="Komentarz")

    def invoke(self, context, event):
        self.name = unique_name(context.scene)
        return context.window_manager.invoke_props_dialog(self)

    def execute(self, context):
        scene = context.scene
        err = validate_name(scene, self.name)
        if err:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        props = scene.strefa_cad
        p = props.params.add()
        p.name = self.name
        p.unit = self.unit
        p.comment = self.comment
        p.expression = self.expression  # wywołuje przeliczenie
        props.params_index = len(props.params) - 1
        if p.error:
            self.report({"WARNING"}, f"{p.name}: {p.error}")
        return {"FINISHED"}


class CAD_OT_param_remove(bpy.types.Operator):
    bl_idname = "strefa_cad.param_remove"
    bl_label = "Usuń parametr"
    bl_description = "Usuwa zaznaczony parametr (wymiary, które go używają, pokażą błąd)"
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        props = context.scene.strefa_cad
        return 0 <= props.params_index < len(props.params)

    def execute(self, context):
        props = context.scene.strefa_cad
        name = props.params[props.params_index].name
        users = [p.name for p in props.params if name in expr_names_safe(p.expression)]
        props.params.remove(props.params_index)
        props.params_index = min(props.params_index, len(props.params) - 1)
        recompute(context.scene)
        if users:
            self.report({"WARNING"}, f"„{name}” był używany w: {', '.join(users)}")
        return {"FINISHED"}


def expr_names_safe(text):
    try:
        return expr.names(text)
    except expr.ExprError:
        return []


class CAD_OT_param_rename(bpy.types.Operator):
    bl_idname = "strefa_cad.param_rename"
    bl_label = "Zmień nazwę parametru"
    bl_description = "Zmienia nazwę i poprawia wszystkie wyrażenia i wymiary, które jej używają"
    bl_options = {"REGISTER", "UNDO"}

    new_name: StringProperty(name="Nowa nazwa")

    @classmethod
    def poll(cls, context):
        props = context.scene.strefa_cad
        return 0 <= props.params_index < len(props.params)

    def invoke(self, context, event):
        props = context.scene.strefa_cad
        self.new_name = props.params[props.params_index].name
        return context.window_manager.invoke_props_dialog(self)

    def execute(self, context):
        scene = context.scene
        param = scene.strefa_cad.params[scene.strefa_cad.params_index]
        if self.new_name == param.name:
            return {"CANCELLED"}
        err = validate_name(scene, self.new_name, ignore=param)
        if err:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        rename_param(scene, param, self.new_name)
        return {"FINISHED"}


class CAD_OT_bind(bpy.types.Operator):
    bl_idname = "strefa_cad.bind"
    bl_label = "Wymiar z parametru (fx)"
    bl_description = ("Steruje tym polem wyrażeniem z parametrów użytkownika "
                      "(długości w mm, kąty w stopniach)")
    bl_options = {"REGISTER", "UNDO"}

    expression: StringProperty(name="Wyrażenie", description="Np. dlugosc/2 albo srednica + 2*scianka")
    unit: EnumProperty(name="Jednostka", items=UNIT_ITEMS, default="AUTO")
    # ustawiane, gdy operator wywołuje się z listy powiązań (bez menu kontekstowego)
    id_type: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    id_name: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    data_path: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    index: IntProperty(default=-1, options={"HIDDEN", "SKIP_SAVE"})

    def _target(self):
        if self.id_name:
            coll = getattr(bpy.data, self.id_type, None)
            idb = coll.get(self.id_name) if coll is not None else None
            return (idb, self.data_path, self.index) if idb else None
        return _hover.get("target")

    def invoke(self, context, event):
        if not self.id_name:
            tgt = _capture_hovered(context)
            if not tgt:
                self.report({"ERROR"}, "Kliknij prawym na polu z liczbą (np. wymiar modyfikatora)")
                return {"CANCELLED"}
            _hover["target"] = tgt
        tgt = self._target()
        if tgt is None:
            return {"CANCELLED"}
        idb, path, index = tgt
        fc = idb.animation_data.drivers.find(path, index=max(index, 0)) if idb.animation_data else None
        if fc:
            e, u = unwrap(fc.driver.expression)
            self.expression, self.unit = e, u
        elif not self.expression:
            props = context.scene.strefa_cad
            if 0 <= props.params_index < len(props.params):
                self.expression = props.params[props.params_index].name
        return context.window_manager.invoke_props_dialog(self, width=360)

    def draw(self, context):
        lay = self.layout
        tgt = self._target()
        if tgt:
            lay.label(text=f"{tgt[0].name}: {tgt[1]}" + (f"[{tgt[2]}]" if tgt[2] >= 0 else ""))
        lay.prop(self, "expression")
        lay.prop(self, "unit")
        params = context.scene.strefa_cad.params
        if params:
            col = lay.column(align=True)
            col.label(text="Parametry:")
            for p in params[:12]:
                col.label(text=f"  {p.name} = {p.value:g} {dict((i[0], i[1]) for i in PARAM_UNIT_ITEMS)[p.unit]}")

    def execute(self, context):
        tgt = self._target()
        if not tgt:
            self.report({"ERROR"}, "Brak wskazanego pola")
            return {"CANCELLED"}
        idb, path, index = tgt
        err = bind(context.scene, idb, path, index, self.expression, self.unit)
        if err:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        recompute(context.scene)
        return {"FINISHED"}


class CAD_OT_unbind(bpy.types.Operator):
    bl_idname = "strefa_cad.unbind"
    bl_label = "Odłącz od parametru"
    bl_description = "Usuwa wyrażenie; pole zostaje z obecną wartością"
    bl_options = {"REGISTER", "UNDO"}

    id_type: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    id_name: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    data_path: StringProperty(options={"HIDDEN", "SKIP_SAVE"})
    index: IntProperty(default=-1, options={"HIDDEN", "SKIP_SAVE"})

    def invoke(self, context, event):
        if not self.id_name:
            tgt = _capture_hovered(context)
            if not tgt:
                return {"CANCELLED"}
            idb, self.data_path, self.index = tgt
            self.id_type, self.id_name = id_collection_name(idb), idb.name
        return self.execute(context)

    def execute(self, context):
        coll = getattr(bpy.data, self.id_type, None)
        idb = coll.get(self.id_name) if coll is not None else None
        if not idb:
            return {"CANCELLED"}
        # zachowaj obecną wartość (sterownik ją wyliczył)
        try:
            ok = unbind(idb, self.data_path, self.index)
        except Exception:
            ok = False
        return {"FINISHED"} if ok else {"CANCELLED"}


def id_collection_name(idb):
    for name in ("objects", "meshes", "curves", "materials", "node_groups", "scenes", "lights",
                 "cameras", "collections", "worlds"):
        if isinstance(idb, getattr(bpy.types, {
            "objects": "Object", "meshes": "Mesh", "curves": "Curve", "materials": "Material",
            "node_groups": "NodeTree", "scenes": "Scene", "lights": "Light", "cameras": "Camera",
            "collections": "Collection", "worlds": "World"}[name])):
            return name
    return ""


def context_menu(self, context):
    if _capture_hovered(context) is None:
        return
    lay = self.layout
    lay.separator()
    lay.operator(CAD_OT_bind.bl_idname, text="Wymiar z parametru (fx)", icon="DRIVER")
    lay.operator(CAD_OT_unbind.bl_idname, text="Odłącz od parametru", icon="UNLINKED")


classes = (CadParam, CAD_OT_param_add, CAD_OT_param_remove, CAD_OT_param_rename,
           CAD_OT_bind, CAD_OT_unbind)
