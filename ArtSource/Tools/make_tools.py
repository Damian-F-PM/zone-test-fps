"""
Narzędzia (placeholdery PSX): łom krótki 45 cm. Uruchom:
    python -I make_tools.py <katalog_fbx> <katalog_blend_i_podglądu>
(moduł bpy; albo blender -b -P make_tools.py -- <...>).

Konwencja narzędzi w dłoni (zgodna z HeldVisuals z gałęzi claude/fpp-narzedzia):
- pivot = punkt chwytu w dłoni; narzędzie wychodzi wzdłuż +Z Unity (do przodu), +Y w górę (pazur zagięty do góry);
- sloty materiałów: 0 = farba (korpus), 1 = druga barwa (oznaczenia, chwyt), 2 = goła stal (końcówki);
  kolory slotów podaje ItemModelComponent.SlotColors w grze.
"""
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
FBX_DIR, BLEND_DIR = args[0], args[1]
PAINT, MARK, STEEL = 0, 1, 2


def hexagon(r):
    return [(r * math.cos(a * math.pi / 3 + math.pi / 6), r * math.sin(a * math.pi / 3 + math.pi / 6)) for a in range(6)]


def crowbar():
    """Łom z gęsią szyjką: pręt sześciokątny 16 mm, dłoń przy płaskim końcu (dłuto lekko zagięte w dół),
    z przodu łuk w górę i do tyłu zakończony rozwidlonym pazurem. Długość po pręcie ok. 45 cm."""
    p = C.Part('Tool_Crowbar')
    r = 0.008
    # Dłuto z tyłu (za dłonią), lekko zagięte w dół, spłaszczone.
    p.sweep([(0, -0.012, -0.115), (0, -0.004, -0.085), (0, 0, -0.055)], hexagon(r), STEEL, side=Vector((1, 0, 0)), scales=[0.55, 0.85, 1.0])
    p.box((0, -0.0135, -0.122), (0.017, 0.004, 0.018), STEEL, rot=None)
    # Korpus w farbie: prosty pręt.
    straight = [(0, 0, -0.055), (0, 0, 0.10), (0, 0, 0.24)]
    p.sweep(straight, hexagon(r), PAINT, side=Vector((1, 0, 0)))
    # Gęsia szyjka: łuk w górę i do tyłu (promień ~45 mm).
    R, cz = 0.045, 0.24
    arc = [(0, R - R * math.cos(math.radians(a)), cz + R * math.sin(math.radians(a))) for a in range(0, 181, 20)]
    p.sweep(arc, hexagon(r), PAINT, side=Vector((1, 0, 0)), caps=False)
    # Pazur: krótki, spłaszczony, rozwidlony (dwa zęby), goła stal.
    y_top = 2 * R
    p.sweep([(0, y_top, cz), (0, y_top + 0.002, cz - 0.03)], hexagon(r), STEEL, side=Vector((1, 0, 0)), scales=[1.0, 0.8])
    for s in (-1, 1):
        p.box((0.0045 * s, y_top + 0.003, cz - 0.048), (0.007, 0.006, 0.03), STEEL)
    # Opaska (oznaczenie) przy chwycie i za zagięciem.
    for z in (0.045, 0.20):
        p.sweep([(0, 0, z - 0.008), (0, 0, z + 0.008)], hexagon(r * 1.12), MARK, side=Vector((1, 0, 0)))
    return p


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(FBX_DIR, exist_ok=True)
    os.makedirs(BLEND_DIR, exist_ok=True)
    mats = C.slot_materials((0.55, 0.08, 0.06), (0.12, 0.12, 0.12), (0.45, 0.46, 0.48), prefix='Crowbar_')
    ob = crowbar().finish(mats)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_DIR, 'Tools.blend'))
    C.export_rigid(ob, os.path.join(FBX_DIR, ob.name + '.fbx'))
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    print(ob.name, 'tris', C.tris(ob), 'Unity x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f' % (
        min(v.x for v in bb), max(v.x for v in bb), min(v.z for v in bb), max(v.z for v in bb), min(v.y for v in bb), max(v.y for v in bb)))
    # Podgląd: bok, z góry, 3/4, w dłoni ze wskazanym chwytem (pivot).
    cam = C.setup_render((320, 320))
    tmp = os.path.join(BLEND_DIR, '_tmp_preview')
    os.makedirs(tmp, exist_ok=True)
    marker = bpy.data.objects.new('Grip', None)
    ps = []
    for k, (yaw, pitch) in enumerate(((90, 0), (90, 89), (50, 25), (0, 10))):
        f = os.path.join(tmp, f'crowbar_{k}.png')
        C.render_view(cam, (0, 0.10, 0.03), yaw, pitch, 0.6, f)
        ps.append(f)
    C.sheet([(f'Tool_Crowbar: {C.tris(ob)} tris | bok (przód w prawo), z góry, 3/4, od czoła; pivot = chwyt w (0, 0, 0)', ps)],
            os.path.join(BLEND_DIR, 'Tools_Preview.png'))


if __name__ == '__main__':
    main()
