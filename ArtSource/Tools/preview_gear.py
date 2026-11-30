import bpy, sys, math
from mathutils import Vector, Matrix
packs=sys.argv[1]; body=sys.argv[2]; out=sys.argv[3]
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
def load(path):
    bpy.ops.wm.open_mainfile(filepath=path); res=[]
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        mw=o.matrix_world
        cols=[tuple(m.diffuse_color[:3]) for m in o.data.materials] if o.data.materials else [(0.8,0.6,0.45)]
        faces=[]
        for p in o.data.polygons:
            vs=[mw@o.data.vertices[i].co for i in p.vertices]
            faces.append((vs,(mw.to_3x3()@p.normal).normalized(),cols[min(p.material_index,len(cols)-1)]))
        res.append((o.name,faces))
    return res
P=load(packs); bodyfaces=[f for _,fs in load(body) for f in fs]
# Blender pack coords: Unity (x,y,z)=(-xb, zb, -yb); body fitted blend: Unity=(xb, zb, yb) with chest at y=1.25
bodyU=[([Vector((v.x, v.z-1.25, v.y)) for v in vs], Vector((n.x,n.z,n.y)), c) for vs,n,c in bodyfaces]
def U(faces): return [([Vector((-v.x, v.z, -v.y)) for v in vs], Vector((-n.x,n.z,-n.y)), c) for vs,n,c in faces]
views={'tył (widok zza postaci)':(math.radians(180),0),'bok':(math.radians(90),0),'3/4 z tyłu':(math.radians(145),math.radians(15)),'przód (szelki)':(0,0)}
L=Vector((0.4,0.7,0.6)).normalized()
fig,axs=plt.subplots(len(P),4,figsize=(16,4.6*len(P)))
for r,(name,faces) in enumerate(P):
    fu=U(faces)
    for c,(title,(yaw,pitch)) in enumerate(views.items()):
        R=Matrix.Rotation(pitch,3,'X')@Matrix.Rotation(-yaw,3,'Y')
        ax=axs[r][c]; polys=[];cols=[];depth=[]
        for vs,n,col,isb in [(a,b,cc,False) for a,b,cc in fu]+[(a,b,(0.85,0.55,0.4),True) for a,b,cc in bodyU]:
            rv=[R@v for v in vs]; rn=R@n
            if rn.z<0: continue  # kamera patrzy w -z (widzi +z)
            sh=0.35+0.65*max(0,(R@L).dot(rn))
            polys.append([(v.x,v.y) for v in rv]); depth.append(sum(v.z for v in rv)/len(rv))
            a=0.35 if isb else 1
            cols.append((col[0]*sh*1.6 if not isb else col[0]*sh, col[1]*sh*1.6 if not isb else col[1]*sh, col[2]*sh*1.6 if not isb else col[2]*sh, a))
        order=sorted(range(len(polys)),key=lambda i:depth[i])
        ax.add_collection(PolyCollection([polys[i] for i in order],facecolors=[tuple(min(1,x) for x in cols[i]) for i in order],edgecolors=(0,0,0,0.15),linewidths=0.2))
        ax.set_xlim(-0.45,0.45); ax.set_ylim(-0.45,0.5); ax.set_aspect('equal'); ax.axis('off'); ax.set_title(f'{name}: {title}',fontsize=9)
plt.tight_layout(); plt.savefig(out,dpi=80)
