"""
Podgląd oporządzenia na postaci (plecaki: tył, bok, 3/4, przód z szelkami, sam plecak jak na ziemi).
Uruchom:  python -I preview_gear.py <Backpacks.blend> <Wearables.blend> <out.png> [element,element,...]
Wearables.blend (make_wearables.py) daje ciało i ubrania; domyślnie postać w koszuli, spodniach i plate carrierze,
bo na nim gra przykłada plecak (BACK = -0.17). Modele z pliku oporządzenia mają pivot w kości Chest (y = 1.25 m).
"""
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx_common as C
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
gear_blend, wear_blend, out = args[0], args[1], args[2]
worn = args[3].split(',') if len(args) > 3 else ['Clothing_Shirt', 'Clothing_PantsCargo', 'Gear_PlateCarrier']
CHEST_Y = 1.25

bpy.ops.wm.open_mainfile(filepath=wear_blend)
for o in bpy.data.objects:
    if o.type == 'MESH' and not o.name.startswith('BaseBody'):
        o.hide_render = o.name not in worn
head = bpy.data.objects['BaseBody_Head']
with bpy.data.libraries.load(gear_blend, link=False) as (src, dst):
    dst.objects = list(src.objects)
col = bpy.data.collections.new('Gear')
bpy.context.scene.collection.children.link(col)
roots = []
for o in dst.objects:
    if o is None or o.type != 'MESH':
        continue
    col.objects.link(o)
    if o.parent is None:
        o.location.z += CHEST_Y
        roots.append(o)
cam = C.setup_render((300, 360))
tmp = os.path.join(os.path.dirname(os.path.abspath(out)), '_tmp_preview')
os.makedirs(tmp, exist_ok=True)
rows = []
for r in roots:
    for o in roots:
        o.hide_render = o is not r
        for c in o.children:
            c.hide_render = o is not r
    ps = []
    for k, (yaw, pitch, scale) in enumerate(((180, 5, 1.1), (90, 0, 1.1), (145, 15, 1.1), (20, 5, 1.1))):
        f = os.path.join(tmp, f'{r.name}_{k}.png')
        C.render_view(cam, (0, 0, 1.25), yaw, pitch, scale, f)
        ps.append(f)
    # Na ziemi (jak WorldItem): bez szelek, obrócony przodem plecaka do patrzącego, bez postaci.
    hidden = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render and o is not r and o not in r.children]
    for o in hidden:
        o.hide_render = True
    for c in r.children:
        c.hide_render = True
    loc, rot = r.location.copy(), r.rotation_euler.copy()
    r.location = (3.0, 0, CHEST_Y - 0.9)
    r.rotation_euler = (0, 0, math.pi)
    f = os.path.join(tmp, f'{r.name}_ground.png')
    C.render_view(cam, (3.0, 0, CHEST_Y - 0.9), 25, 20, 1.0, f)
    ps.append(f)
    r.location, r.rotation_euler = loc, rot
    for o in hidden:
        o.hide_render = False
    for c in r.children:
        c.hide_render = False
    tris = C.tris(r) + sum(C.tris(c) for c in r.children)
    rows.append((f'{r.name}: {tris} tris (z szelkami) | tył, bok, 3/4 z tyłu, przód (szelki na kamizelce), sam plecak bez szelek', ps))
    print(rows[-1][0])
C.sheet(rows, out)
