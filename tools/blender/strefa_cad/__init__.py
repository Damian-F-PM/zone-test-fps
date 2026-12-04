# Strefa CAD: wstążka w stylu Fusion 360 dla Blendera (parametry, bryły parametryczne,
# historia operacji, szkice z więzami przez CAD Sketcher, relacje złożeniowe).
# Instalacja i obsługa: tools/blender/README.md

bl_info = {
    "name": "Strefa CAD (wstążka jak w Fusion 360)",
    "author": "Strefa",
    "version": (0, 1, 0),
    "blender": (4, 2, 0),
    "location": "Widok 3D → nagłówek (Utwórz, Szkic, Modyfikuj, Złożenie, Kontrola, fx) i panel N → CAD",
    "description": "Parametry użytkownika, bryły parametryczne, historia operacji, relacje złożeniowe",
    "category": "3D View",
}

import bpy
from bpy.props import BoolProperty, CollectionProperty, IntProperty, PointerProperty, StringProperty

from . import assembly, features, params, sketch, ui


class CadSceneProps(bpy.types.PropertyGroup):
    params: CollectionProperty(type=params.CadParam)
    params_index: IntProperty()
    relations: CollectionProperty(type=assembly.CadRelation)
    rel_index: IntProperty()
    live_solve: BoolProperty(name="Na żywo", default=True,
                             description="Relacje działają od razu przy przesuwaniu części")
    measure: StringProperty()


class CadPreferences(bpy.types.AddonPreferences):
    bl_idname = __package__

    show_ribbon: BoolProperty(name="Wstążka w nagłówku widoku 3D", default=True)

    def draw(self, context):
        self.layout.prop(self, "show_ribbon")
        self.layout.label(text="Szkice z więzami: zainstaluj też dodatek CAD Sketcher.")


_classes = (
    params.classes
    + assembly.classes
    + (CadSceneProps, CadPreferences)
    + features.classes
    + sketch.classes
    + ui.classes
)


def register():
    for c in _classes:
        bpy.utils.register_class(c)
    bpy.types.Scene.strefa_cad = PointerProperty(type=CadSceneProps)
    bpy.types.Object.strefa_cad_grounded = BoolProperty(
        name="Zablokowana", description="Część uziemiona: relacje jej nie przesuwają")
    bpy.types.VIEW3D_MT_editor_menus.append(ui.draw_ribbon)
    bpy.types.UI_MT_button_context_menu.append(params.context_menu)
    assembly.register_handlers()


def unregister():
    assembly.unregister_handlers()
    bpy.types.UI_MT_button_context_menu.remove(params.context_menu)
    bpy.types.VIEW3D_MT_editor_menus.remove(ui.draw_ribbon)
    del bpy.types.Object.strefa_cad_grounded
    del bpy.types.Scene.strefa_cad
    for c in reversed(_classes):
        bpy.utils.unregister_class(c)
