"""Cloth around a head as own clean meshes: mask with a hemmed opening for the eyes, or a scarf over nose and cheeks."""
import bpy,bmesh,math
import numpy as np
from mathutils import Vector
A=256
AZ=np.arange(A)*2*math.pi/A
SA=(AZ+math.pi)%(2*math.pi)-math.pi
HX=.058
def low(x): return .0185-.0055*np.exp(-(np.asarray(x)/.015)**2)
def around(x,z,oz):
    d=np.asarray(z)-oz; h=np.where(d<0,low(x),.0185); return ((np.abs(x)/HX)**4+(np.abs(d)/h)**4)**.25
def outline(oz,k,grow=0):
    p=[]
    for i in range(k):
        t=2*math.pi*i/k; c,s=math.cos(t),math.sin(t); x=(HX+grow)*math.copysign(abs(c)**.5,c); h=(.0185 if s>0 else float(low(x)))+grow; p.append((x,oz+h*math.copysign(abs(s)**.5,s)))
    return p
def blur(q,k,wrap=True):
    for _ in range(k): q=(q+np.roll(q,1,1)+np.roll(q,-1,1)+np.vstack([q[:1],q[:-1]])+np.vstack([q[1:],q[-1:]]))/5
    return q
def obj(name,v,f,m,uvs=None,thick=0):
    d=bpy.data.meshes.new(name); d.from_pydata([tuple(map(float,x)) for x in v],[],f); d.materials.append(m)
    if uvs is not None: l=d.uv_layers.new(); l.data.foreach_set('uv',np.array(uvs,float)[[q.vertex_index for q in d.loops]].ravel())
    o=bpy.data.objects.new(name,d); bpy.context.collection.objects.link(o); bm=bmesh.new(); bm.from_mesh(d); bmesh.ops.delete(bm,geom=[x for x in bm.verts if not x.link_faces],context='VERTS'); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(d); bm.free(); d.polygons.foreach_set('use_smooth',[True]*len(d.polygons))
    if thick: s=o.modifiers.new('s','SOLIDIFY'); s.thickness=thick; s.offset=-1
    return o
def tube(name,pts,r,m,closed=True):
    pts=np.array(pts,float); K=len(pts); v=[]
    for i in range(K):
        t=pts[(i+1)%K if closed else min(i+1,K-1)]-pts[i-1 if closed or i else 0]; t/=np.linalg.norm(t); a=np.array((pts[i][0]*7,-1,0)); a-=t*(a@t); a/=np.linalg.norm(a); b=np.cross(t,a)
        rr=r if np.isscalar(r) else r[i]; v+=[pts[i]+(a*math.cos(k*math.pi/5)+b*math.sin(k*math.pi/5))*rr for k in range(10)]
    return obj(name,v,[(10*i+k,10*i+(k+1)%10,10*((i+1)%K)+(k+1)%10,10*((i+1)%K)+k) for i in range(K if closed else K-1) for k in range(10)],m)
def hem(tree,oz,m,r=.0022):
    """A round seam along the opening, it lies on the cloth and is smooth over the nose."""
    p=[]
    for x,z in outline(oz,160,.0012):
        h=tree.ray_cast(Vector((x,-.6,z)),Vector((0,1,0)))[0]; p.append((x,h.y if h else p[-1][1] if p else -.1,z))
    p=np.array(p); y=p[:,1]
    for _ in range(1): y=np.minimum(y,np.convolve(np.pad(y,4,'wrap'),np.ones(9)/9,'valid'))
    p[:,1]=np.convolve(np.pad(y,2,'wrap'),np.ones(5)/5,'valid')-.0002; return tube('hem',p,r,m)
def material(name,rgb,knit=False,dull=.95):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; N=nt.nodes; p=N['Principled BSDF']; lin=np.array([(v/255)**2.2 for v in rgb]); p.inputs['Roughness'].default_value=dull
    bp=N.new('ShaderNodeBump'); bp.inputs['Distance'].default_value=.0007; bp.inputs['Strength'].default_value=.6; u=N.new('ShaderNodeUVMap'); c=N.new('ShaderNodeTexCoord')
    big=N.new('ShaderNodeTexNoise'); big.inputs['Scale'].default_value=26; big.inputs['Detail'].default_value=6; nt.links.new(c.outputs['Object'],big.inputs['Vector']); mix=N.new('ShaderNodeMix'); mix.data_type='RGBA'; f=.88 if knit else .70
    mix.inputs[6].default_value=(*(lin*f),1); mix.inputs[7].default_value=(*(lin*(2-f)),1); nt.links.new(big.outputs[0],mix.inputs[0]); nt.links.new(mix.outputs[2],p.inputs['Base Color'])
    if knit: t=N.new('ShaderNodeTexWave'); t.bands_direction='X'; t.inputs['Scale'].default_value=60; nt.links.new(u.outputs[0],t.inputs['Vector']); nt.links.new(t.outputs['Fac'],bp.inputs['Height'])
    else:
        t=N.new('ShaderNodeTexWave'); t.bands_direction='X'; t.inputs['Scale'].default_value=95; t2=N.new('ShaderNodeTexWave'); t2.bands_direction='Y'; t2.inputs['Scale'].default_value=95; ad=N.new('ShaderNodeMath')
        for q in(t,t2): nt.links.new(u.outputs[0],q.inputs['Vector'])
        nt.links.new(t.outputs['Fac'],ad.inputs[0]); nt.links.new(t2.outputs['Fac'],ad.inputs[1]); nt.links.new(ad.outputs[0],bp.inputs['Height'])
    nt.links.new(bp.outputs[0],p.inputs['Normal']); return m
def quads_(n,keep=None): return [(i*A+j,i*A+(j+1)%A,(i+1)*A+(j+1)%A,(i+1)*A+j) for i in range(n-1) for j in range(A) if keep is None or keep(i,j)]
def scarf(tree,cy,ez,neckz,m):
    """Folded cloth: tight over the bridge of the nose and the cheeks, across the ears to a knot at the back, loose on the collar.
    Returns (edge, bottom, radii) so that the head below can be pushed inside."""
    back=(1-np.cos(AZ))/2; nose=np.exp(-(SA/.17)**2)
    edge=ez-.0225+.0085*nose-.012*np.sin(np.clip(np.abs(SA)/1.5,0,1)*math.pi/2)**2-.018*back**3
    front=np.clip(np.cos(AZ),0,1)**2.6; bottom=neckz+.008-.10*front+.006*np.sin(3*AZ+.7)+.012*back
    n=130; s=np.linspace(0,1,n)[:,None]; z=edge-(edge-bottom)*s; c=cy+.012*np.clip((ez-z)/.12,0,1)
    raw=np.zeros((n,A))
    for i in range(n):
        for j in range(A):
            d=Vector((math.sin(AZ[j]),-math.cos(AZ[j]),0)); o=Vector((0,c[i,j],z[i,j])); h=tree.ray_cast(o+d*.24,-d,.24)[0]; raw[i,j]=(h-o).length if h else np.nan
    for i in range(1,n): raw[i]=np.where(np.isnan(raw[i])|(raw[i]<.03),raw[i-1],raw[i])
    lim=.112+.055*front; raw=np.minimum(raw,lim+.03*np.clip((ez-.09-z)/.05,0,1))
    ear=np.exp(-((np.abs(SA)-1.72)/.34)**4); raw=np.where(z>ez-.085,np.minimum(raw,raw*(1-ear)+.0815*ear),raw)
    down=np.clip((ez-.062-z)/.055,0,1); down=down*down*(3-2*down)   # 0 on the face, 1 below the chin
    tight=np.maximum(raw+.0022,blur(raw,8)+.0022)
    # below the chin the cloth hangs from it and rests on the collar
    hang=tight.copy()
    for i in range(1,n): hang[i]=np.maximum(tight[i],hang[i-1]-(z[i-1]-z[i])*(.42-.12*front))
    hang=blur(hang,16)+.004
    q=tight*(1-down)+np.maximum(hang,tight)*down
    # swags: they sag in front and run up to the knot
    ph=(edge-z)*112-3.4*(1-np.cos(SA))+1.1*np.sin(1.6*SA+.8)+.8*np.sin(3.1*SA+(edge-z)*21)+.5*np.sin((edge-z)*61+2*SA); amp=np.clip((edge-z-.022)/.05,0,1)*(.3+.7*np.sin(1.9*SA+1.1+(edge-z)*19)**2)*(.5+.5*np.clip(np.abs(SA+.12)/.6,0,1))
    w=np.sin(ph+.6*np.sin(ph*.5+SA)); fold=1-2*np.abs(np.sin(ph/2+.3*np.sin(ph*.5+SA)))**1.4; q=q+(.0046*fold+.0024*np.sin(ph*.47+3*SA))*amp+.004*amp
    q+=.0012*np.sin(ph*1.9)*np.clip((np.abs(SA)-.5)/.8,0,1)*np.clip((edge-z)/.01,0,1)  # small creases towards the knot
    q=np.maximum(blur(q,2),raw+.0015); q[-6:]-=np.linspace(0,.004,6)[:,None]
    v=np.stack([np.sin(AZ)*q,c-np.cos(AZ)*q,z],-1); uv=[(j/A*3.6,(ez-z[i,j])*5.5) for i in range(n) for j in range(A)]
    obj('scarf',v.reshape(-1,3),quads_(n),m,uv,.0028); 
    top=v[0].copy(); tube('scarf_edge',top,.0013,m)
    # knot with two ends
    b=A//2; i0=int(np.argmin(abs(z[:,b]-(ez-.075)))); base=v[i0,b]; k=[]; f=[]; U,V=22,14
    for a in range(U):
        for e in range(V):
            t,p_=2*math.pi*a/U,2*math.pi*e/V; r=.0085*(1+.22*math.sin(3*t+p_)); k.append(base+[math.cos(t)*(.013+r*math.cos(p_))*1.15,.008+r*math.sin(p_)*1.1,math.sin(t)*(.009+r*math.cos(p_))])
            f.append((a*V+e,a*V+(e+1)%V,((a+1)%U)*V+(e+1)%V,((a+1)%U)*V+e))
    obj('knot',k,f,m,[(x[0]*5,x[2]*5) for x in k])
    for sd,long in((-1,.12),(1,.095)):
        g=[];K=26
        for a in range(K):
            t=a/(K-1); wd=.008+.022*t**.7; mid=base+np.array([sd*(.012+.05*t**1.2),.014+.012*math.sin(t*3),-long*t+.01*(1-t)]); 
            h=tree.ray_cast(Vector((mid[0],.5,mid[2])),Vector((0,-1,0)))[0]
            if h: mid[1]=max(mid[1],h.y+.006)
            for e in range(9): x=(e/8-.5)*2; g.append(mid+[x*wd*.95,.0035*math.sin(x*4+t*5),sd*x*wd*.3])
        obj('end',g,[(a*9+e,a*9+e+1,(a+1)*9+e+1,(a+1)*9+e) for a in range(K-1) for e in range(8)],m,[(x[0]*5,x[2]*5) for x in g],.002)
    return edge,z,q
