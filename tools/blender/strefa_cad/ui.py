# Wstążka w stylu Fusion 360: menu w nagłówku widoku 3D (UTWÓRZ, SZKIC, MODYFIKUJ, ZŁOŻENIE,
# KONTROLA, PARAMETRY fx) i zakładka „CAD” w panelu bocznym (N) z parametrami, historią
# części i listą relacji.

import bpy

from . import assembly, features, params, sketch


def _prefs(context):
    addon = context.preferences.addons.get(__package__)
    return addon.preferences if addon else None


# ---------------------------------------------------------------- menu wstążki

class STREFA_CAD_MT_create(bpy.types.Menu):
    bl_label = "Utwórz"
    bl_description = "Bryły parametryczne i wyciągnięcie szkicu"

    def draw(self, context):
        lay = self.layout
        for kind, label, _d, icon, _n in features.PRIMS:
            lay.operator(features.CAD_OT_primitive.bl_idname, text=label, icon=icon).kind = kind
        lay.separator()
        lay.operator(features.CAD_OT_extrude.bl_idname, icon="MOD_SOLIDIFY")


class STREFA_CAD_MT_sketch(bpy.types.Menu):
    bl_label = "Szkic"
    bl_description = "Szkice 2D z więzami (CAD Sketcher)"

    def draw(self, context):
        sketch.draw_menu(self.layout)


class STREFA_CAD_MT_modify(bpy.types.Menu):
    bl_label = "Modyfikuj"
    bl_description = "Operacje dodawane do historii części"

    def draw(self, context):
        lay = self.layout
        for kind, label, _d, icon, _n in features.MODS:
            if kind == "CUT":
                lay.separator()
            lay.operator(features.CAD_OT_modify.bl_idname, text=label, icon=icon).kind = kind
        lay.separator()
        lay.operator(features.CAD_OT_bake.bl_idname, icon="MESH_DATA")


class STREFA_CAD_MT_assemble(bpy.types.Menu):
    bl_label = "Złożenie"
    bl_description = "Relacje między częściami (aktywna część stoi, druga się dopasowuje)"

    def draw(self, context):
        lay = self.layout
        for rtype, label, _d, icon, _n in assembly.REL_ITEMS:
            lay.operator(assembly.CAD_OT_rel_add.bl_idname, text=label, icon=icon).type = rtype
        lay.separator()
        lay.operator(assembly.CAD_OT_ground.bl_idname, text="Zablokuj / odblokuj część", icon="PINNED")
        lay.operator(assembly.CAD_OT_solve.bl_idname, icon="FILE_REFRESH")
        lay.prop(context.scene.strefa_cad, "live_solve")


class STREFA_CAD_MT_inspect(bpy.types.Menu):
    bl_label = "Kontrola"
    bl_description = "Pomiary, jednostki, eksport"

    def draw(self, context):
        lay = self.layout
        lay.operator(assembly.CAD_OT_measure.bl_idname, icon="DRIVER_DISTANCE")
        lay.separator()
        lay.operator(features.CAD_OT_units.bl_idname, icon="SETTINGS")
        lay.operator(features.CAD_OT_export_unity.bl_idname, icon="EXPORT")


def draw_ribbon(self, context):
    prefs = _prefs(context)
    if prefs and not prefs.show_ribbon:
        return
    if context.area is None or context.area.type != "VIEW_3D":
        return
    lay = self.layout
    row = lay.row(align=True)
    row.separator()
    row.label(text="", icon="TOOL_SETTINGS")
    row.menu("STREFA_CAD_MT_create", text="Utwórz", icon="ADD")
    row.menu("STREFA_CAD_MT_sketch", text="Szkic", icon="GREASEPENCIL")
    row.menu("STREFA_CAD_MT_modify", text="Modyfikuj", icon="MODIFIER")
    row.menu("STREFA_CAD_MT_assemble", text="Złożenie", icon="LINKED")
    row.menu("STREFA_CAD_MT_inspect", text="Kontrola", icon="VIEWZOOM")
    row.operator(params.CAD_OT_param_add.bl_idname, text="fx", icon="DRIVER")


# ---------------------------------------------------------------- listy

class STREFA_CAD_UL_params(bpy.types.UIList):
    def draw_item(self, context, layout, data, item, icon, active_data, active_propname, index):
        row = layout.row(align=True)
        row.label(text=item.name, icon="ERROR" if item.error else "DRIVER")
        row.prop(item, "expression", text="")
        unit = dict((i[0], i[1]) for i in params.PARAM_UNIT_ITEMS)[item.unit]
        sub = row.row()
        sub.alignment = "RIGHT"
        sub.label(text=f"= {item.value:g} {unit}" if not item.error else "błąd")


class STREFA_CAD_UL_relations(bpy.types.UIList):
    def draw_item(self, context, layout, data, item, icon, active_data, active_propname, index):
        row = layout.row(align=True)
        ic = assembly.REL_ICON.get(item.type, "LINKED")
        row.label(text=item.name, icon=ic)
        st = item.status
        row.label(text="", icon="CHECKMARK" if st == "OK" else ("HIDE_ON" if item.mute else "ERROR"))
        row.prop(item, "mute", text="", icon="HIDE_ON" if item.mute else "HIDE_OFF", emboss=False)


# ---------------------------------------------------------------- panele boczne

class _Panel:
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "CAD"


class STREFA_CAD_PT_params(_Panel, bpy.types.Panel):
    bl_label = "Parametry (fx)"

    def draw(self, context):
        props = context.scene.strefa_cad
        lay = self.layout
        row = lay.row()
        row.template_list("STREFA_CAD_UL_params", "", props, "params", props, "params_index", rows=4)
        col = row.column(align=True)
        col.operator(params.CAD_OT_param_add.bl_idname, text="", icon="ADD")
        col.operator(params.CAD_OT_param_remove.bl_idname, text="", icon="REMOVE")
        col.operator(params.CAD_OT_param_rename.bl_idname, text="", icon="GREASEPENCIL")
        if 0 <= props.params_index < len(props.params):
            p = props.params[props.params_index]
            box = lay.box()
            box.prop(p, "expression")
            r = box.row()
            r.prop(p, "unit")
            box.prop(p, "comment")
            if p.error:
                box.label(text=p.error, icon="ERROR")
        lay.label(text="Wymiar: prawy klik na polu → Wymiar z parametru (fx)", icon="INFO")


class STREFA_CAD_PT_bindings(_Panel, bpy.types.Panel):
    bl_label = "Wymiary z parametrów"
    bl_parent_id = "STREFA_CAD_PT_params"
    bl_options = {"DEFAULT_CLOSED"}

    def draw(self, context):
        lay = self.layout
        rows = list(params.iter_bindings(context.scene))
        if not rows:
            lay.label(text="Brak powiązanych wymiarów")
            return
        for idb, fc in rows:
            e, unit = params.unwrap(fc.driver.expression)
            r = lay.row(align=True)
            idx = f"[{fc.array_index}]" if fc.array_index else ""
            r.label(text=f"{idb.name}: {_short_path(fc.data_path)}{idx}")
            r.label(text=f"= {e}" + {"LENGTH": " mm", "ROTATION": "°"}.get(unit, ""))
            op = r.operator(params.CAD_OT_bind.bl_idname, text="", icon="GREASEPENCIL")
            op.id_type, op.id_name = params.id_collection_name(idb), idb.name
            op.data_path, op.index = fc.data_path, fc.array_index
            op = r.operator(params.CAD_OT_unbind.bl_idname, text="", icon="X")
            op.id_type, op.id_name = params.id_collection_name(idb), idb.name
            op.data_path, op.index = fc.data_path, fc.array_index


def _short_path(path):
    # modifiers["Walec"]["Socket_2"] → Walec / Średnica
    import re
    m = (re.match(r'^modifiers\["(.+?)"\]\["(Socket_\d+)"\]$', path)
         or re.match(r'^modifiers\["(.+?)"\]\.properties\.inputs\.(Socket_\d+)\.value$', path))
    if m:
        for ob in bpy.data.objects:
            mod = ob.modifiers.get(m.group(1))
            if mod and mod.type == "NODES" and mod.node_group:
                for it in mod.node_group.interface.items_tree:
                    if getattr(it, "identifier", None) == m.group(2):
                        return f"{m.group(1)} / {it.name}"
    return path


class STREFA_CAD_PT_history(_Panel, bpy.types.Panel):
    bl_label = "Historia części"

    @classmethod
    def poll(cls, context):
        return context.active_object is not None

    def draw(self, context):
        ob = context.active_object
        lay = self.layout
        lay.label(text=ob.name, icon="OBJECT_DATA")
        if not ob.modifiers:
            lay.label(text="Brak operacji (Utwórz / Modyfikuj na wstążce)")
        for i, m in enumerate(ob.modifiers):
            box = lay.box()
            r = box.row(align=True)
            r.prop(m, "show_expanded", text="", emboss=False)
            r.prop(m, "show_viewport", text="", emboss=False)
            r.label(text=f"{i + 1}. {m.name}")
            op = r.operator(features.CAD_OT_mod_move.bl_idname, text="", icon="TRIA_UP")
            op.name, op.direction = m.name, "UP"
            op = r.operator(features.CAD_OT_mod_move.bl_idname, text="", icon="TRIA_DOWN")
            op.name, op.direction = m.name, "DOWN"
            r.operator(features.CAD_OT_mod_remove.bl_idname, text="", icon="X").name = m.name
            if m.show_expanded:
                _draw_mod(box, m)
        lay.operator(features.CAD_OT_bake.bl_idname, icon="MESH_DATA")
        lay.prop(ob, "strefa_cad_grounded", icon="PINNED")


_MOD_PROPS = {
    "BEVEL": ("width", "segments", "limit_method", "angle_limit"),
    "SOLIDIFY": ("thickness", "offset"),
    "ARRAY": ("count", "constant_offset_displace", "offset_object"),
    "MIRROR": ("use_axis", "mirror_object"),
    "BOOLEAN": ("operation", "object"),
}


def _draw_mod(box, m):
    col = box.column(align=True)
    if m.type == "NODES" and m.node_group:
        for it in m.node_group.interface.items_tree:
            if getattr(it, "in_out", None) == "INPUT" and it.socket_type != "NodeSocketGeometry":
                features.draw_input(col, m, it)
        return
    for p in _MOD_PROPS.get(m.type, ()):
        if p == "angle_limit" and m.limit_method != "ANGLE":
            continue
        col.prop(m, p)


class STREFA_CAD_PT_assembly(_Panel, bpy.types.Panel):
    bl_label = "Złożenie"

    def draw(self, context):
        props = context.scene.strefa_cad
        lay = self.layout
        r = lay.row(align=True)
        r.prop(props, "live_solve", toggle=True, icon="AUTO")
        r.operator(assembly.CAD_OT_solve.bl_idname, text="Rozwiąż", icon="FILE_REFRESH")
        row = lay.row()
        row.template_list("STREFA_CAD_UL_relations", "", props, "relations", props, "rel_index", rows=4)
        col = row.column(align=True)
        col.menu("STREFA_CAD_MT_assemble", text="", icon="ADD")
        col.operator(assembly.CAD_OT_rel_remove.bl_idname, text="", icon="REMOVE")
        col.operator(assembly.CAD_OT_ground.bl_idname, text="", icon="PINNED")
        if 0 <= props.rel_index < len(props.relations):
            rel = props.relations[props.rel_index]
            box = lay.box()
            box.prop(rel, "type")
            box.label(text=f"Stoi: {rel.a.label}", icon="PINNED")
            box.label(text=f"Dopasowuje się: {rel.b.label}", icon="ORIENTATION_GIMBAL")
            if rel.type in ("MATE", "FLUSH", "DISTANCE"):
                box.prop(rel, "distance")
            if rel.type == "ANGLE":
                box.prop(rel, "angle")
            box.prop(rel, "flip")
            if rel.status and rel.status != "OK":
                box.label(text=rel.status, icon="ERROR")
        if props.measure:
            lay.label(text=f"Pomiar: {props.measure}", icon="DRIVER_DISTANCE")
        lay.label(text="Aktywna (ostatnio zaznaczona) część stoi", icon="INFO")


class STREFA_CAD_PT_sketch(_Panel, bpy.types.Panel):
    bl_label = "Szkic"
    bl_options = {"DEFAULT_CLOSED"}

    def draw(self, context):
        sketch.draw_menu(self.layout.column())


classes = (STREFA_CAD_MT_create, STREFA_CAD_MT_sketch, STREFA_CAD_MT_modify, STREFA_CAD_MT_assemble,
           STREFA_CAD_MT_inspect, STREFA_CAD_UL_params, STREFA_CAD_UL_relations, STREFA_CAD_PT_params,
           STREFA_CAD_PT_bindings, STREFA_CAD_PT_history, STREFA_CAD_PT_assembly, STREFA_CAD_PT_sketch)
