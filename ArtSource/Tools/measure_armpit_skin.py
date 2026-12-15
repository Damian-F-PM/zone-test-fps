"""
Pomiar skórowania ciała gracza pod pachą (ta sama miara co tabela 4 recenzji pach generatora ubrań).
Uruchom:
    python -I measure_armpit_skin.py <BaseBody_Fitted.blend> [wynik.json]
Obraca tylko kości UpperArm (obojczyk nieruchomy) na 5 póz: A 40°, w dół 80°, w przód, w górę 150°, celowanie.
Strefa: wierzchołki w T-pozie do 12 cm w pionie od pachy, 12–28 cm od osi ciała. Wypisuje rozciąganie krawędzi
względem T (p5/p50/p95/maks., liczba > 1,3 i < 0,7) i trójkąty odwrócone o > 90° (lewa/prawa strona).
Progi odbioru (2026-12-15): rozciąganie ≤ 1,5×.
"""
import sys, json, math
import bpy, numpy as np
from mathutils import Matrix

src = sys.argv[1]
out = sys.argv[2] if len(sys.argv) > 2 else None

def kier(az, el, s):
    a, e = math.radians(az), math.radians(el); bok = -1.0 if s == "L" else 1.0
    return np.array([bok*math.cos(a)*math.cos(e), math.sin(a)*math.cos(e), math.sin(e)])

POZY = {
    "T": {"L": kier(0,0,"L"), "P": kier(0,0,"P")},
    "A40": {"L": kier(0,-40,"L"), "P": kier(0,-40,"P")},
    "dol80": {"L": kier(0,-80,"L"), "P": kier(0,-80,"P")},
    "przod": {"L": kier(90,0,"L"), "P": kier(90,0,"P")},
    "gora150": {"L": kier(0,60,"L"), "P": kier(0,60,"P")},
    "celowanie": {"P": kier(65,-20,"P"), "L": kier(105,-25,"L")},
}

def obrot_miedzy(a, b):
    a = a/np.linalg.norm(a); b = b/np.linalg.norm(b); v = np.cross(a,b); c = float(a@b)
    if np.linalg.norm(v) < 1e-9: return np.eye(3)
    K = np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]])
    return np.eye(3)+K+K@K*(1/(1+c))

bpy.ops.wm.open_mainfile(filepath=src)
ARM = bpy.data.objects["Armature"]; BODY = bpy.data.objects["BaseBody"]

def ustaw(poza):
    for pb in ARM.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for s, k in (("L","LeftUpperArm"),("P","RightUpperArm")):
        pb = ARM.pose.bones[k]; h = np.array(pb.head); t = np.array(pb.tail)
        R = obrot_miedzy(t-h, POZY[poza][s]); T = np.eye(4); T[:3,:3] = R; T[:3,3] = h-R@h
        pb.matrix = Matrix(T.tolist()) @ pb.matrix
        bpy.context.view_layer.update()
        # Kość rękawu (jeśli jest): połowa wychylenia ramienia wokół stawu, jak SleeveRoots w grze.
        sl = ARM.pose.bones.get(k.replace("UpperArm", "SleeveRoot"))
        if sl is not None:
            u = (t-h)/np.linalg.norm(t-h); d = POZY[poza][s]/np.linalg.norm(POZY[poza][s])
            Rh = obrot_miedzy(u, u+d); T2 = np.eye(4); T2[:3,:3] = Rh; T2[:3,3] = h-Rh@h
            sl.matrix = Matrix(T2.tolist()) @ sl.matrix
            bpy.context.view_layer.update()

def wsp(o):
    dg = bpy.context.evaluated_depsgraph_get(); oe = o.evaluated_get(dg); me = oe.to_mesh()
    co = np.empty(len(me.vertices)*3); me.vertices.foreach_get("co", co); oe.to_mesh_clear()
    M = np.array(o.matrix_world); return co.reshape(-1,3)@M[:3,:3].T+M[:3,3]

me = BODY.data
F = []
for p in me.polygons:
    vs = list(p.vertices)
    for i in range(1, len(vs)-1): F.append((vs[0], vs[i], vs[i+1]))
F = np.array(F)
E = np.empty(len(me.edges)*2, int); me.edges.foreach_get("vertices", E); E = E.reshape(-1,2)

ustaw("T"); VT = wsp(BODY)
z_p = None
for z in np.arange(1.30,1.55,0.005):
    m = np.abs(VT[:,2]-z) < 0.003
    if m.any() and np.abs(VT[m][:,0]).max() > 0.25: z_p = float(z); break
S = (np.abs(VT[:,2]-z_p) <= 0.12) & (np.abs(VT[:,0]) >= 0.12) & (np.abs(VT[:,0]) <= 0.28)
SF = S[F].all(1); SE = S[E].all(1)
side = np.sign(VT[F].mean(1)[:,0])  # -1 = lewa

def nrm(V):
    n = np.cross(V[F[:,1]]-V[F[:,0]], V[F[:,2]]-V[F[:,0]]); a = np.linalg.norm(n,axis=1)
    return n/np.maximum(a,1e-15)[:,None]
NT = nrm(VT); LT = np.linalg.norm(VT[E[:,0]]-VT[E[:,1]],axis=1)
wyn = {"z_pacha": round(z_p,3), "n_strefy": int(S.sum())}
for poza in POZY:
    if poza == "T": continue
    ustaw(poza); V = wsp(BODY)
    dots = (nrm(V)*NT).sum(1)
    fl = SF & (dots < 0)
    r = np.linalg.norm(V[E[:,0]]-V[E[:,1]],axis=1)/np.maximum(LT,1e-9)
    rs = r[SE]
    wyn[poza] = {"p5": round(float(np.percentile(rs,5)),3), "p50": round(float(np.percentile(rs,50)),3),
                 "p95": round(float(np.percentile(rs,95)),3), "max": round(float(rs.max()),3),
                 "gt13": int((rs>1.3).sum()), "lt07": int((rs<0.7).sum()),
                 "odwr_L": int((fl & (side<0)).sum()), "odwr_P": int((fl & (side>0)).sum())}
    print(f"{poza:10s} p5 {wyn[poza]['p5']:.3f} p50 {wyn[poza]['p50']:.3f} p95 {wyn[poza]['p95']:.3f} max {wyn[poza]['max']:.3f} "
          f">1.3 {wyn[poza]['gt13']:4d} <0.7 {wyn[poza]['lt07']:4d} odwr L/P {wyn[poza]['odwr_L']}/{wyn[poza]['odwr_P']}")
print("z_pacha", z_p, "strefa", int(S.sum()))
if out: json.dump(wyn, open(out,"w"), indent=1)
