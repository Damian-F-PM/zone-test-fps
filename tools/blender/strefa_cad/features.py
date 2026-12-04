# Bryły parametryczne i operacje (jak zakładki Create / Modify w Fusion 360).
# Bryły to obiekty z modyfikatorem Geometry Nodes: wymiary są polami modyfikatora,
# więc można je wiązać z parametrami (prawy klik → Wymiar z parametru).
# Operacje to modyfikatory Blendera w kolejności = historia (oś czasu Fusiona).

import math

import bmesh
import bpy
from bpy.props import BoolProperty, EnumProperty, FloatProperty, IntProperty, StringProperty
from bpy_extras.io_utils import ExportHelper

MM = 0.001


# ---------------------------------------------------------------- budowanie grup węzłów

class _NG:
    """Mały pomocnik do budowy grupy Geometry Nodes z kodu."""

    def __init__(self, name):
        self.tree = bpy.data.node_groups.new(name, "GeometryNodeTree")
        self.tree.is_modifier = True
        self.nodes = self.tree.nodes
        self.links = self.tree.links
        self.gin = self.nodes.new("NodeGroupInput")
        self.gout = self.nodes.new("NodeGroupOutput")
        self.x = 0

    def inp(self, name, socket_type, default=None, subtype=None, min_value=None, max_value=None,
            description=""):
        s = self.tree.interface.new_socket(name, in_out="INPUT", socket_type=socket_type)
        if subtype:
            s.subtype = subtype
        if default is not None:
            s.default_value = default
        if min_value is not None:
            s.min_value = min_value
        if max_value is not None:
            s.max_value = max_value
        s.description = description
        return self.gin.outputs[name]

    def out_geometry(self):
        self.tree.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
        return self.gout.inputs["Geometry"]

    def node(self, idname, **props):
        n = self.nodes.new(idname)
        for k, v in props.items():
            setattr(n, k, v)
        self.x += 200
        n.location = (self.x, 0)
        return n

    def math(self, op, a, b=None):
        n = self.node("ShaderNodeMath", operation=op)
        self.link(a, n.inputs[0])
        if b is not None:
            if isinstance(b, (int, float)):
                n.inputs[1].default_value = b
            else:
                self.link(b, n.inputs[1])
        return n.outputs[0]

    def link(self, a, b):
        self.links.new(a, b)

    def finish(self):
        self.gout.location = (self.x + 250, 0)
        self.gin.location = (-250, 0)
        return self.tree


def _flat(g, geo, smooth):
    n = g.node("GeometryNodeSetShadeSmooth")
    g.link(geo, n.inputs["Geometry"])
    g.link(smooth, n.inputs["Shade Smooth"])
    return n.outputs["Geometry"]


def build_box():
    g = _NG("CAD Prostopadłościan")
    out = g.out_geometry()
    sx = g.inp("Szerokość X", "NodeSocketFloat", 0.04, "DISTANCE", 0.0)
    sy = g.inp("Głębokość Y", "NodeSocketFloat", 0.02, "DISTANCE", 0.0)
    sz = g.inp("Wysokość Z", "NodeSocketFloat", 0.01, "DISTANCE", 0.0)
    base = g.inp("Od podstawy", "NodeSocketBool", True, description="Początek na środku dolnej ściany")
    comb = g.node("ShaderNodeCombineXYZ")
    g.link(sx, comb.inputs[0])
    g.link(sy, comb.inputs[1])
    g.link(sz, comb.inputs[2])
    cube = g.node("GeometryNodeMeshCube")
    g.link(comb.outputs[0], cube.inputs["Size"])
    geo = _lift(g, cube.outputs["Mesh"], sz, base)
    g.link(geo, out)
    return g.finish()


def _lift(g, geo, height, use):
    """Przesuwa bryłę o połowę wysokości w górę, gdy `use` (początek na podstawie)."""
    half = g.math("MULTIPLY", height, 0.5)
    sw = g.node("GeometryNodeSwitch", input_type="FLOAT")
    g.link(use, sw.inputs["Switch"])
    sw.inputs["False"].default_value = 0.0
    g.link(half, sw.inputs["True"])
    comb = g.node("ShaderNodeCombineXYZ")
    g.link(sw.outputs[0], comb.inputs[2])
    tr = g.node("GeometryNodeTransform")
    g.link(geo, tr.inputs["Geometry"])
    g.link(comb.outputs[0], tr.inputs["Translation"])
    return tr.outputs["Geometry"]


def build_cylinder():
    g = _NG("CAD Walec")
    out = g.out_geometry()
    dia = g.inp("Średnica", "NodeSocketFloat", 0.02, "DISTANCE", 0.0)
    h = g.inp("Wysokość", "NodeSocketFloat", 0.03, "DISTANCE", 0.0)
    seg = g.inp("Segmenty", "NodeSocketInt", 12, None, 3, 256, "Liczba boków (PSX: 6–16)")
    smooth = g.inp("Gładki", "NodeSocketBool", False)
    base = g.inp("Od podstawy", "NodeSocketBool", True)
    cyl = g.node("GeometryNodeMeshCylinder")
    g.link(seg, cyl.inputs["Vertices"])
    g.link(g.math("MULTIPLY", dia, 0.5), cyl.inputs["Radius"])
    g.link(h, cyl.inputs["Depth"])
    geo = _flat(g, cyl.outputs["Mesh"], smooth)
    g.link(_lift(g, geo, h, base), out)
    return g.finish()


def build_tube():
    g = _NG("CAD Rura")
    out = g.out_geometry()
    do = g.inp("Średnica zewn.", "NodeSocketFloat", 0.02, "DISTANCE", 0.0)
    di = g.inp("Średnica wewn.", "NodeSocketFloat", 0.016, "DISTANCE", 0.0)
    h = g.inp("Wysokość", "NodeSocketFloat", 0.03, "DISTANCE", 0.0)
    seg = g.inp("Segmenty", "NodeSocketInt", 12, None, 3, 256)
    smooth = g.inp("Gładki", "NodeSocketBool", False)
    base = g.inp("Od podstawy", "NodeSocketBool", True)
    # ścieżka: okrąg o promieniu średnim; profil: prostokąt (grubość ścianki × wysokość)
    r_mid = g.math("MULTIPLY", g.math("ADD", do, di), 0.25)
    wall = g.math("MULTIPLY", g.math("SUBTRACT", do, di), 0.5)
    circ = g.node("GeometryNodeCurvePrimitiveCircle", mode="RADIUS")
    g.link(seg, circ.inputs["Resolution"])
    g.link(r_mid, circ.inputs["Radius"])
    quad = g.node("GeometryNodeCurvePrimitiveQuadrilateral", mode="RECTANGLE")
    g.link(wall, quad.inputs["Width"])
    g.link(h, quad.inputs["Height"])
    c2m = g.node("GeometryNodeCurveToMesh")
    g.link(circ.outputs["Curve"], c2m.inputs["Curve"])
    g.link(quad.outputs["Curve"], c2m.inputs["Profile Curve"])
    geo = _flat(g, c2m.outputs["Mesh"], smooth)
    g.link(_lift(g, geo, h, base), out)
    return g.finish()


def build_extrude():
    """Wyciągnięcie płaskiego szkicu (krzywa albo płaskie ściany) wzdłuż lokalnej osi Z."""
    g = _NG("CAD Wyciągnięcie")
    out = g.out_geometry()
    geo_in = g.inp("Geometry", "NodeSocketGeometry")
    dist = g.inp("Odległość", "NodeSocketFloat", 0.01, "DISTANCE")
    sym = g.inp("Symetrycznie", "NodeSocketBool", False, description="W obie strony szkicu")
    sep = g.node("GeometryNodeSeparateComponents")
    g.link(geo_in, sep.inputs["Geometry"])
    fill = g.node("GeometryNodeFillCurve")
    g.link(sep.outputs["Curve"], fill.inputs["Curve"])
    join = g.node("GeometryNodeJoinGeometry")
    g.link(sep.outputs["Mesh"], join.inputs["Geometry"])
    g.link(fill.outputs["Mesh"], join.inputs["Geometry"])
    merge = g.node("GeometryNodeMergeByDistance")
    g.link(join.outputs[0], merge.inputs["Geometry"])
    base = merge.outputs["Geometry"]
    # przy symetrii: przesuń bazę o -odległość/2
    half = g.math("MULTIPLY", dist, -0.5)
    sw = g.node("GeometryNodeSwitch", input_type="FLOAT")
    g.link(sym, sw.inputs["Switch"])
    sw.inputs["False"].default_value = 0.0
    g.link(half, sw.inputs["True"])
    comb = g.node("ShaderNodeCombineXYZ")
    g.link(sw.outputs[0], comb.inputs[2])
    tr = g.node("GeometryNodeTransform")
    g.link(base, tr.inputs["Geometry"])
    g.link(comb.outputs[0], tr.inputs["Translation"])
    base = tr.outputs["Geometry"]
    # dolna ściana = odwrócona kopia, górna = wyciągnięta
    flip = g.node("GeometryNodeFlipFaces")
    g.link(base, flip.inputs["Mesh"])
    ext = g.node("GeometryNodeExtrudeMesh", mode="FACES")
    g.link(base, ext.inputs["Mesh"])
    offs = g.node("ShaderNodeCombineXYZ")
    g.link(dist, offs.inputs[2])
    g.link(offs.outputs[0], ext.inputs["Offset"])
    ext.inputs["Individual"].default_value = False
    join2 = g.node("GeometryNodeJoinGeometry")
    g.link(ext.outputs["Mesh"], join2.inputs["Geometry"])
    g.link(flip.outputs["Mesh"], join2.inputs["Geometry"])
    merge2 = g.node("GeometryNodeMergeByDistance")
    g.link(join2.outputs[0], merge2.inputs["Geometry"])
    g.link(merge2.outputs["Geometry"], out)
    return g.finish()


BUILDERS = {
    "CAD Prostopadłościan": build_box,
    "CAD Walec": build_cylinder,
    "CAD Rura": build_tube,
    "CAD Wyciągnięcie": build_extrude,
}


def node_group(name):
    ng = bpy.data.node_groups.get(name)
    if ng is None:
        ng = BUILDERS[name]()
    return ng


def socket_id(ng, name):
    for item in ng.interface.items_tree:
        if getattr(item, "in_out", None) == "INPUT" and item.name == name:
            return item.identifier
    raise KeyError(name)


def _new_api(mod):
    # Blender 5.x: wejścia modyfikatora są polami RNA (mod.properties.inputs.Socket_N.value),
    # Blender 4.x: właściwościami ID (mod["Socket_N"])
    return hasattr(mod, "properties") and hasattr(mod.properties, "inputs")


def input_path(mod, ident):
    """Ścieżka danych wejścia modyfikatora (od obiektu), np. do sterownika."""
    name = mod.name.replace("\\", "\\\\").replace('"', '\\"')
    if _new_api(mod):
        return f'modifiers["{name}"].properties.inputs.{ident}.value'
    return f'modifiers["{name}"]["{ident}"]'


def set_input(mod, name, value):
    ident = socket_id(mod.node_group, name)
    if _new_api(mod):
        getattr(mod.properties.inputs, ident).value = value
    else:
        mod[ident] = value
    mod.id_data.update_tag()


def get_input(mod, name):
    ident = socket_id(mod.node_group, name)
    if _new_api(mod):
        return getattr(mod.properties.inputs, ident).value
    return mod[ident]


def draw_input(layout, mod, item):
    if _new_api(mod):
        sock = getattr(mod.properties.inputs, item.identifier, None)
        if sock is not None:
            layout.prop(sock, "value", text=item.name)
    else:
        layout.prop(mod, f'["{item.identifier}"]', text=item.name)


# ---------------------------------------------------------------- operatory: bryły

PRIMS = [
    ("BOX", "Prostopadłościan", "Prostopadłościan z wymiarami X/Y/Z", "MESH_CUBE", 0),
    ("CYLINDER", "Walec", "Walec: średnica, wysokość, liczba boków", "MESH_CYLINDER", 1),
    ("TUBE", "Rura", "Rura: średnice zewn./wewn., wysokość, liczba boków", "MESH_TORUS", 2),
]
PRIM_GROUP = {"BOX": "CAD Prostopadłościan", "CYLINDER": "CAD Walec", "TUBE": "CAD Rura"}


def _new_part(context, name):
    mesh = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, mesh)
    context.collection.objects.link(ob)
    ob.location = context.scene.cursor.location
    for o in context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    context.view_layer.objects.active = ob
    return ob


class CAD_OT_primitive(bpy.types.Operator):
    bl_idname = "strefa_cad.primitive"
    bl_label = "Bryła parametryczna"
    bl_description = "Nowa część z wymiarami w panelu modyfikatora (można je wiązać z parametrami)"
    bl_options = {"REGISTER", "UNDO"}

    kind: EnumProperty(name="Bryła", items=PRIMS)

    @classmethod
    def poll(cls, context):
        return context.mode == "OBJECT"

    def execute(self, context):
        name = dict((i[0], i[1]) for i in PRIMS)[self.kind]
        ob = _new_part(context, name)
        mod = ob.modifiers.new(name, "NODES")
        mod.node_group = node_group(PRIM_GROUP[self.kind])
        return {"FINISHED"}


class CAD_OT_extrude(bpy.types.Operator):
    bl_idname = "strefa_cad.extrude"
    bl_label = "Wyciągnięcie"
    bl_description = ("Wyciąga płaski szkic (krzywą albo płaskie ściany, np. wynik CAD Sketcher) "
                      "wzdłuż lokalnej osi Z obiektu")
    bl_options = {"REGISTER", "UNDO"}

    distance: FloatProperty(name="Odległość", default=10 * MM, subtype="DISTANCE", unit="LENGTH")
    symmetric: BoolProperty(name="Symetrycznie")

    @classmethod
    def poll(cls, context):
        ob = context.active_object
        return context.mode == "OBJECT" and ob is not None and ob.type in ("MESH", "CURVE")

    def execute(self, context):
        ob = context.active_object
        if ob.type == "CURVE":
            # płaska krzywa bez własnego wypełnienia: wypełnia ją węzeł Fill Curve
            ob.data.dimensions = "2D"
            ob.data.fill_mode = "NONE"
        mod = ob.modifiers.new("Wyciągnięcie", "NODES")
        mod.node_group = node_group("CAD Wyciągnięcie")
        set_input(mod, "Odległość", self.distance)
        set_input(mod, "Symetrycznie", self.symmetric)
        return {"FINISHED"}


# ---------------------------------------------------------------- operatory: modyfikacje

MODS = [
    ("CHAMFER", "Faza", "Faza krawędzi (w trybie edycji: zaznaczone krawędzie, inaczej ostre krawędzie)", "MOD_BEVEL", 0),
    ("FILLET", "Zaokrąglenie", "Zaokrąglenie krawędzi (kilka segmentów)", "MOD_BEVEL", 1),
    ("SHELL", "Skorupa", "Pusta w środku ścianka o grubości", "MOD_SOLIDIFY", 2),
    ("PATTERN_LINE", "Szyk liniowy", "Kopie w stałym odstępie", "MOD_ARRAY", 3),
    ("PATTERN_CIRC", "Szyk kołowy", "Kopie wokół osi Z obiektu", "PHYSICS", 4),
    ("MIRROR", "Lustro", "Odbicie względem płaszczyzny lokalnej", "MOD_MIRROR", 5),
    ("CUT", "Wytnij", "Odejmuje zaznaczoną część (narzędzie) od aktywnej", "SELECT_SUBTRACT", 6),
    ("JOIN", "Połącz", "Dodaje zaznaczoną część do aktywnej", "SELECT_EXTEND", 7),
    ("INTERSECT", "Część wspólna", "Zostawia część wspólną", "SELECT_INTERSECT", 8),
]


class CAD_OT_modify(bpy.types.Operator):
    bl_idname = "strefa_cad.modify"
    bl_label = "Operacja"
    bl_description = "Dodaje operację do historii części (modyfikator, można go edytować i wyłączać)"
    bl_options = {"REGISTER", "UNDO"}

    kind: EnumProperty(name="Operacja", items=MODS)
    size: FloatProperty(name="Wymiar", default=1 * MM, subtype="DISTANCE", unit="LENGTH", min=0)
    count: IntProperty(name="Liczba", default=4, min=1, max=360)

    @classmethod
    def poll(cls, context):
        ob = context.active_object
        return ob is not None and ob.type == "MESH" and context.mode in ("OBJECT", "EDIT_MESH")

    def invoke(self, context, event):
        self.size = {"SHELL": 1 * MM, "PATTERN_LINE": 10 * MM}.get(self.kind, 1 * MM)
        self.count = {"PATTERN_CIRC": 6, "FILLET": 3}.get(self.kind, 4)
        return self.execute(context)

    def draw(self, context):
        if self.kind not in ("CUT", "JOIN", "INTERSECT", "MIRROR"):
            self.layout.prop(self, "size", text={"PATTERN_LINE": "Odstęp", "SHELL": "Grubość"}.get(self.kind, "Wymiar"))
        if self.kind in ("FILLET", "PATTERN_LINE", "PATTERN_CIRC"):
            self.layout.prop(self, "count", text="Segmenty" if self.kind == "FILLET" else "Liczba")

    def execute(self, context):
        ob = context.active_object
        k = self.kind
        label = dict((i[0], i[1]) for i in MODS)[k]
        if k in ("CHAMFER", "FILLET"):
            m = ob.modifiers.new(label, "BEVEL")
            m.width = self.size
            m.segments = 1 if k == "CHAMFER" else self.count
            m.harden_normals = False
            if context.mode == "EDIT_MESH":
                _mark_bevel_edges(ob)
                m.limit_method = "WEIGHT"
            else:
                m.limit_method = "ANGLE"
                m.angle_limit = math.radians(30)
        elif k == "SHELL":
            m = ob.modifiers.new(label, "SOLIDIFY")
            m.thickness = self.size
            m.offset = -1.0
            m.use_even_offset = True
        elif k == "PATTERN_LINE":
            m = ob.modifiers.new(label, "ARRAY")
            m.use_relative_offset = False
            m.use_constant_offset = True
            m.constant_offset_displace = (self.size, 0, 0)
            m.count = self.count
        elif k == "PATTERN_CIRC":
            if context.mode != "OBJECT":
                bpy.ops.object.mode_set(mode="OBJECT")
            axis = bpy.data.objects.new(f"{ob.name}_oś_szyku", None)
            axis.empty_display_type = "SINGLE_ARROW"
            axis.empty_display_size = 0.02
            context.collection.objects.link(axis)
            axis.parent = ob
            m = ob.modifiers.new(label, "ARRAY")
            m.use_relative_offset = False
            m.use_object_offset = True
            m.offset_object = axis
            m.count = self.count
            # kąt = 360° / liczba (sterownik, więc zmiana liczby od razu przelicza szyk)
            fc = axis.driver_add("rotation_euler", 2)
            for mod in list(fc.modifiers):
                fc.modifiers.remove(mod)
            var = fc.driver.variables.new()
            var.name = "n"
            var.targets[0].id = ob
            var.targets[0].data_path = f'modifiers["{m.name}"].count'
            fc.driver.expression = "2*pi/max(n,1)"
            context.view_layer.objects.active = ob
        elif k == "MIRROR":
            m = ob.modifiers.new(label, "MIRROR")
            m.use_clip = True
        else:
            tools = [o for o in context.selected_objects if o != ob and o.type == "MESH"]
            if not tools:
                self.report({"ERROR"}, "Zaznacz narzędzie, potem (na końcu) część, którą zmieniasz")
                return {"CANCELLED"}
            for t in tools:
                m = ob.modifiers.new(f"{label} {t.name}", "BOOLEAN")
                m.operation = {"CUT": "DIFFERENCE", "JOIN": "UNION", "INTERSECT": "INTERSECT"}[k]
                m.object = t
                m.solver = "EXACT"
                t.display_type = "WIRE"
                t.hide_render = True
        return {"FINISHED"}


def _mark_bevel_edges(ob):
    bm = bmesh.from_edit_mesh(ob.data)
    layer = bm.edges.layers.float.get("bevel_weight_edge") or bm.edges.layers.float.new("bevel_weight_edge")
    for e in bm.edges:
        if e.select:
            e[layer] = 1.0
    bmesh.update_edit_mesh(ob.data)


class CAD_OT_mod_move(bpy.types.Operator):
    bl_idname = "strefa_cad.mod_move"
    bl_label = "Przesuń w historii"
    bl_options = {"REGISTER", "UNDO"}

    name: StringProperty()
    direction: EnumProperty(items=[("UP", "W górę", ""), ("DOWN", "W dół", "")])

    def execute(self, context):
        ob = context.active_object
        i = ob.modifiers.find(self.name)
        j = i - 1 if self.direction == "UP" else i + 1
        if i < 0 or not 0 <= j < len(ob.modifiers):
            return {"CANCELLED"}
        ob.modifiers.move(i, j)
        return {"FINISHED"}


class CAD_OT_mod_remove(bpy.types.Operator):
    bl_idname = "strefa_cad.mod_remove"
    bl_label = "Usuń operację"
    bl_options = {"REGISTER", "UNDO"}

    name: StringProperty()

    def execute(self, context):
        ob = context.active_object
        m = ob.modifiers.get(self.name)
        if not m:
            return {"CANCELLED"}
        ob.modifiers.remove(m)
        return {"FINISHED"}


class CAD_OT_bake(bpy.types.Operator):
    bl_idname = "strefa_cad.bake"
    bl_label = "Zamień na siatkę"
    bl_description = ("Zatwierdza całą historię części (stosuje modyfikatory), żeby edytować siatkę ręcznie. "
                      "Parametry przestają nią sterować")
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        ob = context.active_object
        return context.mode == "OBJECT" and ob is not None and ob.type in ("MESH", "CURVE")

    def execute(self, context):
        ob = context.active_object
        if ob.animation_data:
            for fc in list(ob.animation_data.drivers):
                if fc.data_path.startswith("modifiers"):
                    ob.animation_data.drivers.remove(fc)
        bpy.ops.object.convert(target="MESH")
        return {"FINISHED"}


# ---------------------------------------------------------------- jednostki i eksport

class CAD_OT_units(bpy.types.Operator):
    bl_idname = "strefa_cad.units"
    bl_label = "Jednostki CAD (mm)"
    bl_description = ("Scena w milimetrach (1 jednostka Blendera = 1 m, jak w Unity), "
                      "siatka i przycinanie widoku pod małe części")
    bl_options = {"REGISTER", "UNDO"}

    def execute(self, context):
        us = context.scene.unit_settings
        us.system = "METRIC"
        us.scale_length = 1.0
        us.length_unit = "MILLIMETERS"
        us.system_rotation = "DEGREES"
        for area in context.screen.areas if context.screen else []:
            if area.type == "VIEW_3D":
                sp = area.spaces.active
                sp.clip_start = 0.0005
                sp.overlay.grid_scale = 0.01
        return {"FINISHED"}


class CAD_OT_export_unity(bpy.types.Operator, ExportHelper):
    bl_idname = "strefa_cad.export_unity"
    bl_label = "Eksport do Unity (FBX)"
    bl_description = ("Zaznaczone części do FBX z ustawieniami jak w skryptach ArtSource "
                      "(Y w górę, -Z do przodu, skala 1, z historią/modyfikatorami)")
    filename_ext = ".fbx"
    filter_glob: StringProperty(default="*.fbx", options={"HIDDEN"})

    @classmethod
    def poll(cls, context):
        return bool(context.selected_objects)

    def execute(self, context):
        bpy.ops.export_scene.fbx(
            filepath=self.filepath, use_selection=True, object_types={"MESH", "EMPTY", "ARMATURE"},
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
            bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
            add_leaf_bones=False, bake_anim=False)
        self.report({"INFO"}, f"Zapisano {self.filepath}")
        return {"FINISHED"}


classes = (CAD_OT_primitive, CAD_OT_extrude, CAD_OT_modify, CAD_OT_mod_move, CAD_OT_mod_remove,
           CAD_OT_bake, CAD_OT_units, CAD_OT_export_unity)
