# Most do CAD Sketcher (szkice 2D z więzami, solver SolveSpace): https://www.cadsketcher.com
# Nie piszemy własnego solvera szkicu; zakładka Szkic pokazuje narzędzia CAD Sketcher,
# jeśli jest zainstalowany. Nazwy operatorów wykrywamy w działającym Blenderze,
# więc różnice między wersjami CAD Sketcher nie psują wstążki.

import bpy

URL = "https://extensions.blender.org/add-ons/cad-sketcher/"

# słowo kluczowe w nazwie operatora → (etykieta, ikona, grupa)
KNOWN = [
    ("add_sketch", "Nowy szkic", "GREASEPENCIL", "start"),
    ("set_active_sketch", "Wyjdź / przełącz szkic", "LOOP_BACK", "start"),
    ("add_point2d", "Punkt", "LAYER_ACTIVE", "geo"),
    ("add_line2d", "Linia", "IPO_LINEAR", "geo"),
    ("add_rectangle", "Prostokąt", "MESH_PLANE", "geo"),
    ("add_circle2d", "Okrąg", "MESH_CIRCLE", "geo"),
    ("add_arc2d", "Łuk", "SPHERECURVE", "geo"),
    ("trim", "Przytnij", "SCULPTMODE_HLT", "geo"),
    ("bevel", "Zaokrąglenie narożnika", "MOD_BEVEL", "geo"),
    ("offset", "Odsunięcie", "MOD_OFFSET", "geo"),
    ("add_distance", "Wymiar: odległość", "DRIVER_DISTANCE", "con"),
    ("add_diameter", "Wymiar: średnica / promień", "MESH_CIRCLE", "con"),
    ("add_angle", "Wymiar: kąt", "DRIVER_ROTATIONAL_DIFFERENCE", "con"),
    ("add_coincident", "Zbieżność", "SNAP_VERTEX", "con"),
    ("add_horizontal", "Poziomo", "ARROW_LEFTRIGHT", "con"),
    ("add_vertical", "Pionowo", "EMPTY_SINGLE_ARROW", "con"),
    ("add_parallel", "Równoległość", "MOD_LINEART", "con"),
    ("add_perpendicular", "Prostopadłość", "SNAP_PERPENDICULAR", "con"),
    ("add_tangent", "Styczność", "SPHERECURVE", "con"),
    ("add_equal", "Równość", "LINKED", "con"),
    ("add_midpoint", "Punkt środkowy", "SNAP_MIDPOINT", "con"),
    ("add_ratio", "Proporcja", "CON_SAMEVOL", "con"),
]


def _ops():
    """Operatory CAD Sketcher dostępne w tym Blenderze: [(idname, nazwa_rna)]."""
    out = []
    for mod_name in ("view3d", "object", "wm"):
        mod = getattr(bpy.ops, mod_name)
        for name in dir(mod):
            if name.startswith("slvs_"):
                op = getattr(mod, name)
                try:
                    label = op.get_rna_type().name
                except (KeyError, AttributeError):
                    continue
                out.append((f"{mod_name}.{name}", label))
    return out


def available():
    return bool(_ops())


def grouped():
    ops = _ops()
    used = set()
    groups = {"start": [], "geo": [], "con": [], "more": []}
    for key, label, icon, grp in KNOWN:
        for idname, _rna in ops:
            if idname in used:
                continue
            short = idname.split(".", 1)[1][len("slvs_"):]
            if short == key or short.startswith(key):
                groups[grp].append((idname, label, icon))
                used.add(idname)
                break
    for idname, rna in ops:
        if idname not in used:
            groups["more"].append((idname, rna, "BLANK1"))
    return groups


def draw_menu(layout):
    if not available():
        layout.label(text="Szkice z więzami daje dodatek CAD Sketcher (darmowy)", icon="INFO")
        layout.operator("wm.url_open", text="Pobierz CAD Sketcher", icon="URL").url = URL
        layout.label(text="Po instalacji: Preferencje → Add-ons → CAD Sketcher → Install (solver)")
        return
    g = grouped()
    for grp, title in (("start", None), ("geo", "Rysuj"), ("con", "Więzy i wymiary")):
        if not g[grp]:
            continue
        if title:
            layout.separator()
            layout.label(text=title)
        for idname, label, icon in g[grp]:
            layout.operator(idname, text=label, icon=icon)
    if g["more"]:
        layout.separator()
        layout.menu("STREFA_CAD_MT_sketch_more", text="Więcej narzędzi szkicu")


class STREFA_CAD_MT_sketch_more(bpy.types.Menu):
    bl_label = "Więcej narzędzi szkicu"

    def draw(self, context):
        for idname, label, _icon in grouped()["more"]:
            self.layout.operator(idname, text=label)


classes = (STREFA_CAD_MT_sketch_more,)
