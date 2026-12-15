"""
Stawy szkieletu manekina w T-pozie, w układzie Blendera (postać patrzy w +Y, lewa strona na −X).
Muszą się zgadzać z Assets/Strefa/Runtime/Body/SkeletonLayout.cs (wymiary domyślne).
J: staw → pozycja; PARENT: kość → rodzic (rodzic przed dzieckiem); TAIL: kość → staw końca odcinka;
TWIST: kość skrętu → (kość, którą dzieli, czy skręca przy końcu odcinka).
"""
from mathutils import Vector


def U(x, y, z):
    """Unity (x prawo, y góra, z przód) → Blender (x, z, y)."""
    return Vector((x, z, y))


J = {}
J['Hips'] = U(0, 1.00, 0); J['Spine'] = U(0, 1.10, 0); J['Chest'] = U(0, 1.25, 0)
J['UpperChest'] = U(0, 1.40, 0); J['Neck'] = U(0, 1.613, 0.016); J['Head'] = U(0, 1.715, 0.048); J['HeadTop'] = U(0, 1.87, 0.048)  # szyja i głowa z MPFB
FINGERS = {  # knykieć względem dłoni (Unity, s=+1; z fałd siatki MPFB), kierunek, długości członów
    'Thumb': ((0.045, 0.010, 0.027), (0.6, 0, 0.8), (0.035, 0.030, 0.025)),
    'Index': ((0.121, 0.009, 0.029), (1, 0, 0), (0.040, 0.025, 0.020)),
    'Middle': ((0.120, -0.001, 0), (1, 0, 0), (0.045, 0.028, 0.022)),
    'Ring': ((0.113, -0.011, -0.021), (1, 0, 0), (0.040, 0.025, 0.020)),
    'Little': ((0.102, -0.027, -0.037), (1, 0, 0), (0.032, 0.020, 0.018)),
}
for side, s in (('Left', -1), ('Right', 1)):
    J[side + 'Shoulder'] = U(0.04 * s, 1.50, 0); J[side + 'UpperArm'] = U(0.16 * s, 1.50, 0)
    J[side + 'LowerArm'] = U(0.46 * s, 1.50, 0); J[side + 'Hand'] = U(0.74 * s, 1.50, 0)
    hx = 0.74 * s
    for f, (k, d, ls) in FINGERS.items():
        dv = Vector((d[0] * s, d[1], d[2])).normalized()
        p = Vector((hx + k[0] * s, 1.50 + k[1], k[2]))
        for seg, l in zip(('Proximal', 'Intermediate', 'Distal'), ls):
            J[side + f + seg] = U(*p)
            p = p + dv * l
        J[side + f + 'Tip'] = U(*p)
    J[side + 'UpperLeg'] = U(0.10 * s, 0.95, 0); J[side + 'LowerLeg'] = U(0.10 * s, 0.50, 0)
    J[side + 'Foot'] = U(0.10 * s, 0.08, 0); J[side + 'Toes'] = U(0.10 * s, 0.02, 0.10); J[side + 'ToeTip'] = U(0.10 * s, 0.02, 0.18)

PARENT = {'Hips': None, 'Spine': 'Hips', 'Chest': 'Spine', 'UpperChest': 'Chest', 'Neck': 'UpperChest', 'Head': 'Neck'}
TAIL = {'Hips': 'Spine', 'Spine': 'Chest', 'Chest': 'UpperChest', 'UpperChest': 'Neck', 'Neck': 'Head', 'Head': 'HeadTop'}
TWIST = {}
for side in ('Left', 'Right'):
    PARENT.update({side + 'Shoulder': 'UpperChest', side + 'UpperArm': side + 'Shoulder', side + 'LowerArm': side + 'UpperArm',
                   side + 'Hand': side + 'LowerArm', side + 'UpperLeg': 'Hips', side + 'LowerLeg': side + 'UpperLeg',
                   side + 'Foot': side + 'LowerLeg', side + 'Toes': side + 'Foot'})
    TAIL.update({side + 'Shoulder': side + 'UpperArm', side + 'UpperArm': side + 'LowerArm', side + 'LowerArm': side + 'Hand',
                 side + 'Hand': side + 'MiddleProximal', side + 'UpperLeg': side + 'LowerLeg', side + 'LowerLeg': side + 'Foot',
                 side + 'Foot': side + 'Toes', side + 'Toes': side + 'ToeTip'})
    for f in FINGERS:
        PARENT[side + f + 'Proximal'] = side + 'Hand'; TAIL[side + f + 'Proximal'] = side + f + 'Intermediate'
        PARENT[side + f + 'Intermediate'] = side + f + 'Proximal'; TAIL[side + f + 'Intermediate'] = side + f + 'Distal'
        PARENT[side + f + 'Distal'] = side + f + 'Intermediate'; TAIL[side + f + 'Distal'] = side + f + 'Tip'
assert len(PARENT) == 52, len(PARENT)
# Kości skrętu (nie Humanoid): dzieci kości ramienia/przedramienia, ten sam odcinek. W grze ArmTwist obraca je wokół osi odcinka.
for side in ('Left', 'Right'):
    for bone, near_end in ((side + 'UpperArm', False), (side + 'LowerArm', True)):
        twist = bone + 'Twist'
        PARENT[twist] = bone
        TAIL[twist] = TAIL[bone]
        J[twist] = J[bone]
        TWIST[twist] = (bone, near_end)
# Kości rękawu (nie Humanoid, kontrakt z generatorem ubrań): dziecko obojczyka, głowa w stawie ramienia, orientacja jak
# ramię, długość połowy ramienia. W grze SleeveRoots obraca je o połowę wychylenia ramienia względem obojczyka.
SLEEVE = {}
for side in ('Left', 'Right'):
    name = side + 'SleeveRoot'
    PARENT[name] = side + 'Shoulder'
    J[name] = J[side + 'UpperArm']
    J[name + 'Tip'] = (J[side + 'UpperArm'] + J[side + 'LowerArm']) / 2
    TAIL[name] = name + 'Tip'
    SLEEVE[name] = side + 'UpperArm'
