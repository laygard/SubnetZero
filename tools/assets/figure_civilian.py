"""The attackers: civilians with a mask or a scarf, two of them with the vest of the soldier.

Usage: python -I figure_civilian.py <figure.blend> man|hiker <face> mask|scarf <cloth> <top> <vest|-> <trousers|->
Run it in a folder with the models from grab3d.com as sol/s.glb (soldier), sol/man.glb and sol/hiker.glb, see ASSETS.md. Afterwards figure_fit.py and head_back.py.
raider: man mediterran mask black - tan -
raider_2: hiker hell mask charcoal olive - -
raider_3: man schwarz scarf olive charcoal olive khaki
raider_4: hiker ostasiatisch mask brown rust - -
"""
import bpy,bmesh,sys,math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import headcloth as hc
import figure_gear as gear
out,base,skin,headgear,cloth,top,vest,legs=sys.argv[-8:]
SKIN=dict(hell=((208,160,136),(92,112,128),0),mediterran=((182,134,102),(84,58,34),0),ostasiatisch=((206,164,130),(46,30,20),1),suedasiatisch=((138,92,62),(44,28,18),0),schwarz=((88,58,42),(32,20,14),2))[skin]
COL=dict(black=(24,24,26),olive=(84,84,58),tan=(150,122,86),brown=(96,72,50),grey=(92,92,90),khaki=(140,120,88),charcoal=(48,48,50),rust=(110,66,42))
CY,EX,EZ=dict(man=(.01,.0345,1.641),hiker=(-.06,.0348,1.662))[base]
bpy.ops.wm.read_factory_settings(use_empty=True)
def load(f):
    old=set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f); new=[o for o in bpy.data.objects if o not in old]
    rig=next(o for o in new if o.type=='ARMATURE'); rig.animation_data_clear()
    for b in rig.pose.bones: b.matrix_basis.identity()
    J={b.name:np.array(rig.matrix_world@b.head_local) for b in rig.data.bones}; body=next(o for o in new if o.name.startswith('char'))
    bpy.context.view_layer.update(); M=body.matrix_world.copy(); body.modifiers.clear(); body.parent=None; body.data.transform(M); body.matrix_world.identity()
    for o in new:
        if o is not body: bpy.data.objects.remove(o)
    bm=bmesh.new(); bm.from_mesh(body.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bm.to_mesh(body.data); bm.free()
    bpy.context.view_layer.objects.active=body
    if body.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    return body,J
def arr(me,k,n,t='f',w=3,src=None): a=np.empty(n*w,t); (src or me.vertices).foreach_get(k,a); return a.reshape(-1,w).astype(float if t=='f' else int)
def decimate(o,count,keep=None):
    d=o.modifiers.new('d','DECIMATE'); d.ratio=count/len(o.data.polygons)
    if keep is not None: g=o.vertex_groups.new(name='free'); g.add([int(i) for i in np.nonzero(~keep)[0]],1,'REPLACE'); d.vertex_group='free'
    bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='d')
def weights(o,names):
    ids={g.index for g in o.vertex_groups if g.name in names}; return np.array([sum(g.weight for g in v.groups if g.group in ids) for v in o.data.vertices])
def img(o,key):
    for nd in o.data.materials[0].node_tree.nodes:
        if nd.type=='TEX_IMAGE' and key in nd.image.name: return nd.image
def pixels(im): a=np.empty(im.size[0]*im.size[1]*4,'f'); im.pixels.foreach_get(a); return a.reshape(im.size[1],im.size[0],4)
def put(im,a): im.pixels.foreach_set(a.ravel().astype('f')); im.update(); im.pack()
body,J=load(f'sol/{base}.glb'); me=body.data
co=arr(me,'co',len(me.vertices)); decimate(body,60000,(np.abs(co[:,0])<.065)&(np.abs(co[:,2]-EZ)<.03)&(co[:,1]<CY-.05))
n=len(me.vertices); co=arr(me,'co',n); hw=weights(body,{'Head','head_end','headfront','neck'})
# where every texel lies
im=img(body,'basecolor'); px=pixels(im); H,W=px.shape[:2]; pos=np.full((H,W,3),np.nan)
me.calc_loop_triangles(); T=np.array([t.vertices[:] for t in me.loop_triangles]); L=np.array([t.loops[:] for t in me.loop_triangles]); uv=arr(me,'uv',len(me.loops),w=2,src=me.uv_layers.active.data)*[W,H]-.5
for v,l in zip(T,L):
    t=uv[l]; lo=np.maximum(np.floor(t.min(0)-1),0).astype(int); hi=np.minimum(np.ceil(t.max(0)+1),[W-1,H-1]).astype(int)
    D=(t[0,0]-t[2,0])*(t[1,1]-t[2,1])-(t[1,0]-t[2,0])*(t[0,1]-t[2,1])
    if abs(D)<1e-9: continue
    X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); X,Y=X.ravel(),Y.ravel()
    a=((X-t[2,0])*(t[1,1]-t[2,1])-(t[1,0]-t[2,0])*(Y-t[2,1]))/D; b=((t[0,0]-t[2,0])*(Y-t[2,1])-(X-t[2,0])*(t[0,1]-t[2,1]))/D; c=1-a-b; e=1.2/max(1,abs(D)**.5); ok=(a>-e)&(b>-e)&(c>-e)
    pos[Y[ok],X[ok]]=np.outer(a[ok],co[v[0]])+np.outer(b[ok],co[v[1]])+np.outer(c[ok],co[v[2]])
has=~np.isnan(pos[...,0]); P=np.nan_to_num(pos,nan=-9.); c=px[...,:3].astype(float); lu=c@np.array([.3,.59,.11]); r,g,b=c[...,0],c[...,1],c[...,2]; new=c.copy()
neckz=J['neck'][2]
def recolour(m,name,power=1.0):
    k=lu[m]/max(1e-3,np.median(lu[m])); new[m]=np.clip(np.array(COL[name])/255*np.clip(k,.25,2.2)[:,None]**power,0,1)
arms=(np.abs(P[...,0])>.2)&(P[...,2]>.6)&(P[...,2]<1.4)
isskin=has&(r>g*1.1)&(r<g*2.0)&(((P[...,2]>neckz-.03)&(np.abs(P[...,0])<.12))|arms)
face_=has&(P[...,2]>EZ-.12)&(P[...,1]<CY-.03)&(np.abs(P[...,0])<.075); isskin|=face_&(r>g*1.1)
if base=='hiker': isskin&=(r<g*1.75)|face_
if base=='hiker':
    red=has&(((r>g*1.9)&(P[...,2]>.85))|((r>g*1.45)&(P[...,2]>1.38)&((np.hypot(P[...,0],P[...,1]-CY)>.09)|(P[...,2]<neckz+.03))))&(P[...,2]<EZ-.02)&~face_&~((np.abs(P[...,0])<.12)&(P[...,2]>EZ-.055))
    red|=has&(r>g*2.1)&(P[...,1]>CY+.03)&(P[...,2]>1.4)&(P[...,2]<EZ+.05); isskin&=~red
    if top!='-':
        near=red.copy()   # what is left of the red at borders and in shadows would be small red spots
        for _ in range(6): near|=np.roll(near,1,0)|np.roll(near,-1,0)|np.roll(near,1,1)|np.roll(near,-1,1)
        rest=near&has&~red&~isskin&~face_&(r>g*1.22)&(r-b>.015); recolour(red,top)
        k=lu[rest]/max(1e-3,np.median(lu[red])); new[rest]=np.array(COL[top])/255*np.clip(k,.25,1.1)[:,None]
elif top!='-':
    recolour(has&(P[...,2]>.93)&(P[...,2]<neckz+.06)&~isskin&(np.abs(r-b)<.12)&(b<=r*1.45),top)
if legs!='-': recolour(has&(P[...,2]>.09)&(P[...,2]<.97)&(np.abs(P[...,0])<.3)&~isskin&((b>r*np.where(P[...,2]>.88,1.3,1.05)) if base=='man' else (np.abs(r-b)<.08)),legs)
cheek=isskin&(P[...,1]<CY-.05)&(P[...,2]>EZ-.045)&(P[...,2]<EZ-.012); med=np.median(lu[cheek]); print('skin lum',med)
tone,iris,kind=SKIN; tone=np.array(tone)/255; iris=np.array(iris)/255
s=isskin; rel=np.clip(lu[s]/med,.04,1.3)[:,None]; mean=np.median(c[cheek],axis=0)/med; tint=np.clip(c[s]/np.maximum(lu[s],.02)[:,None]/mean,.85,1.15)
nc=tone*rel**(1.0 if tone.mean()>.4 else .85)*tint**.35
pp=P[s]; front=(pp[:,1]<CY-.05); ex=np.abs(pp[:,0])-EX; ez=pp[:,2]-EZ
new[s]=nc
eyes=has&(P[...,1]<CY-.05)&(np.abs(P[...,2]-EZ)<.008)&(np.abs(np.abs(P[...,0])-EX)<.02); pp=P[eyes]; ex=np.abs(pp[:,0])-EX; ez=pp[:,2]-EZ
ball=np.clip(1.6-1.6*((ex/.0145)**2+(ez/.0045)**2),0,1)[:,None]; ri=np.hypot(ex,ez); ir=np.clip((.0058-ri)/.0009,0,1)[:,None]*ball; pu=np.clip((.0023-ri)/.0006,0,1)[:,None]; l_=lu[eyes]
white=np.clip(l_*1.2,.12,.8)[:,None]*np.array([1,.96,.93]); eye=white*(1-ir)+ir*(iris*(.6+.8*np.clip(l_,0,.6)/.35)[:,None]); eye*=1-pu*.9*ball
new[eyes]=new[eyes]*(1-ball)+eye*ball
if headgear=='mask':
    under=has&(((P[...,2]>neckz-.06)&(P[...,2]<EZ-.04)&(np.abs(P[...,0])<.12)&isskin)|((P[...,2]>EZ-.09)&(np.hypot(P[...,0],P[...,1]-CY)<.15)&(hc.around(P[...,0],P[...,2],EZ+.003)>1.12)&(isskin|(base=='man'))&(P[...,2]>EZ-.045)))
    if base=='hiker': under|=has&(P[...,2]<EZ-.085)&(P[...,2]>neckz-.05)&(np.hypot(P[...,0],P[...,1]-CY)<.128)&(P[...,1]<CY+.04)&(np.abs(P[...,0])<.075)&(lu>.09)&~red
    for _ in range(1): under|=np.roll(under,1,0)|np.roll(under,-1,0)|np.roll(under,1,1)|np.roll(under,-1,1)
    under&=~(face_&(P[...,2]>EZ-.03))|(hc.around(P[...,0],P[...,2],EZ+.003)>1.12)
    if base=='hiker': under&=P[...,1]<CY+.075   # the roll of the backpack keeps its color
    new[under]=np.array(COL[cloth])/255*.9
px[...,:3]=new; put(im,px)
if kind:
    x,y,z=co.T; f=(hw>.5)&(y<CY-.05); G=lambda dx,dz,a,b_:np.exp(-(dx/a)**2-(dz/b_)**2)*f; ax=np.abs(x)
    co[:,1]+=G(x,z-EZ,.011,.02)*(.0055 if kind==1 else .003)
    if kind==1: co[:,1]-=G(ax-EX,z-(EZ+.0075),.016,.0045)*.0028; co[:,2]-=G(ax-EX+.004,z-(EZ+.0045),.014,.0035)*.0014; co[:,2]+=G(ax-EX-.0145,z-EZ,.006,.006)*.0013
# ---- cloth over the head
def mat(name,rgb,rough,kind_=None):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; p=nt.nodes['Principled BSDF']; lin=[(v/255)**2.2 for v in rgb]; p.inputs['Base Color'].default_value=(*lin,1); p.inputs['Roughness'].default_value=rough
    bp=nt.nodes.new('ShaderNodeBump'); bp.inputs['Distance'].default_value=.0008
    if kind_=='knit': t=nt.nodes.new('ShaderNodeTexWave'); t.bands_direction='X'; t.wave_profile='SIN'; t.inputs['Scale'].default_value=60; u=nt.nodes.new('ShaderNodeUVMap'); nt.links.new(u.outputs[0],t.inputs['Vector']); bp.inputs['Strength'].default_value=.6; nt.links.new(t.outputs['Fac'],bp.inputs['Height'])
    else: t=nt.nodes.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value=420; u=nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(u.outputs['Object'],t.inputs['Vector']); bp.inputs['Strength'].default_value=.45; nt.links.new(t.outputs[0],bp.inputs['Height'])
    nt.links.new(bp.outputs[0],p.inputs['Normal']); return m
objs=[]
def obj(name,v,f,m,uvs=None):
    d=bpy.data.meshes.new(name); d.from_pydata([tuple(map(float,x)) for x in v],[],f); d.materials.append(m)
    if uvs is not None: l=d.uv_layers.new(); l.data.foreach_set('uv',np.array(uvs)[[q.vertex_index for q in d.loops]].ravel())
    o=bpy.data.objects.new(name,d); bpy.context.collection.objects.link(o); bm=bmesh.new(); bm.from_mesh(d); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(d); bm.free(); d.polygons.foreach_set('use_smooth',[True]*len(d.polygons)); objs.append(o); return o
hf=[tuple(map(int,t)) for t in T if hw[t].min()>.45 and not (base=='hiker' and (np.hypot(co[t,0],co[t,1]-CY).max()>.135 or co[t,2].min()<neckz+.02))]
tree=BVHTree.FromPolygons([tuple(p) for p in co],hf)
A=256; up,dn=60,78; zb=neckz-.03 if base=='man' else neckz+.0; rows=[]
for i in range(up): th=math.pi/2*(i+.5)/up; rows.append((th,EZ))
for i in range(dn): rows.append((math.pi/2,EZ-(EZ-zb)*(i+1)/dn))
R=np.zeros((len(rows),A)); az=np.arange(A)*2*math.pi/A
def cen(z): return CY+.012*np.clip((EZ-z)/.12,0,1)
def ray(th,z,a): return Vector((math.sin(th)*math.sin(a),-math.sin(th)*math.cos(a),math.cos(th))),Vector((0,cen(z),z))
for i,(th,z) in enumerate(rows):
    for j,a in enumerate(az):
        d,o=ray(th,z,a); h=tree.ray_cast(o+d*.3,-d,.29)[0]; R[i,j]=(h-o).length if h else 0
        if base=='hiker' and i<up+8 and not (d.y<-.25 and i>up*.74): R[i,j]=min(R[i,j] or 9,1/math.sqrt((d.x/.086)**2+(d.y/.112)**2+(d.z/.110)**2))
if base=='hiker':
    for i,(th,z) in enumerate(rows):
        if z<EZ-.045:
            w=np.clip((np.cos(az)-.05)/.75,0,1); w=w*w*(3-2*w); u_=np.clip((z-(EZ-.135))/.05,0,1); R[i]=np.minimum(R[i],(.078+.062*w)*u_+.074*(1-u_))
if base=='hiker':   # the hood behind the neck is no part of the head
    for i,(th,z) in enumerate(rows):
        if i>=up: R[i]=np.where(np.cos(az)<.25,np.minimum(R[i],np.interp(z,[EZ-.075,EZ-.015,EZ],[.076,.104,.112])),R[i])
for i in range(1,len(rows)): R[i]=np.where(R[i]<.03,R[i-1]*.985,R[i])
Zr=np.array([z+math.cos(th)*.0 for th,z in rows]); dirs=np.array([[ray(th,z,a)[0] for a in az] for th,z in rows]); orig=np.array([[0,cen(z),z] for _,z in rows])
if base=='hiker':   # single strands of hair do not lift the cloth
    top_=slice(0,int(up*.95)); med_=np.median(np.stack([np.roll(R[np.clip(np.arange(len(R))+dy,0,len(R)-1)],dx,1) for dy in range(-9,10,3) for dx in range(-14,15,4)]),0); R[top_]=np.minimum(R[top_],med_[top_]+.0025)
raw=R.copy()
def blur(q,k): 
    for _ in range(k): q=(q+np.roll(q,1,1)+np.roll(q,-1,1)+np.vstack([q[:1],q[:-1]])+np.vstack([q[1:],q[-1:]]))/5
    return q
def place(q): return orig[:,None]+dirs*q[...,None]
pt=place(R); fr=pt[...,1]<CY-.045; OZ=EZ+.003
el=np.where(fr,hc.around(pt[...,0],pt[...,2],OZ),9)
for _ in range(5): R=np.maximum(R,blur(R,14))
R=blur(R,10); k=np.clip((el-1.0)/1.2,0,1); k=k*k*(3-2*k)
colr=COL[cloth]
if headgear=='mask':
    N_=len(rows); snug=np.maximum(raw+.0025,blur(raw,8)+.0022); q=np.where(el<9,snug*(1-k)+np.maximum(R+.0035,raw+.002)*k,R+.0035); q=blur(q,3); q=np.where(el<2.6,np.maximum(q,raw+.0016),q); pt=place(q); mt=hc.material('knit',colr,True); clampR=np.where(el<.78,9,np.where(el<1.0,q+.0002,q-.0028))
    # the points next to the opening move onto its outline, so the border is smooth
    f=[t for t in hc.quads_(N_) if el.ravel()[list(t)].min()>=1.0]; edge_=set()
    v=pt.reshape(-1,3).copy(); uvs=[(j/A*3.2,i/N_) for i in range(N_) for j in range(A)]
    v=np.vstack([v,[[0,CY,EZ+q[0].mean()]]]); f+=[(j,(j+1)%A,len(v)-1) for j in range(A)]; uvs.append((0,0)); hc.obj('headgear',v,f,mt,uvs,.0022)
    hc.hem(BVHTree.FromPolygons([tuple(p) for p in v],hc.quads_(N_)),OZ,mt,.0032)
else:
    whole=BVHTree.FromPolygons([tuple(p) for p in co],[tuple(map(int,t)) for t in T if co[t,2].max()>neckz-.2 and np.abs(co[t,0]).max()<.2]); edge,zs,qs=hc.scarf(whole,CY,EZ,neckz,hc.material('scarf',colr))
# whatever of the head is outside goes below the cloth
for i in np.nonzero((hw>.45)&(np.hypot(co[:,0],co[:,1]-CY)<.21)&(co[:,2]>zb))[0]:
    p=co[i]
    if headgear=='scarf':
        c_=CY+.012*np.clip((EZ-p[2])/.12,0,1); d=np.array([p[0],p[1]-c_,0]); rr=np.linalg.norm(d); j=int(round((math.atan2(d[0],-d[1])%(2*math.pi))/(2*math.pi)*A))%A
        if zs[-1,j]<p[2]<edge[j]-.001:
            lim=np.interp(-p[2],-zs[:,j],qs[:,j])-.004
            if rr>lim: co[i]=np.array([0,c_,p[2]])+d*lim/rr
        continue
    if base=='hiker' and p[2]<EZ+.005 and np.hypot(p[0],p[1]-CY)>(.1 if p[2]<neckz+.07 else .2 if p[1]<CY-.02 else np.interp(p[2],[EZ-.075,EZ-.015,EZ],[.088,.114,.122])): continue
    if p[2]>EZ: d=p-[0,CY,EZ]; rr=np.linalg.norm(d); th=math.acos(min(1,d[2]/max(rr,1e-6))); row=min(up-1,int(th/(math.pi/2)*up)); o=np.array([0,CY,EZ])
    else: o=np.array([0,cen(p[2]),p[2]]); d=p-o; rr=np.linalg.norm(d); row=min(N_-1,up+int((EZ-p[2])/(EZ-zb)*dn))
    j=int(round((math.atan2(d[0],-d[1])%(2*math.pi))/(2*math.pi)*A))%A; lim=clampR[row,j]
    if lim==9 and headgear=='mask' and rr>q[row,j]+.006: lim=q[row,j]-.003
    if rr>lim: co[i]=o+d*lim/rr
me.vertices.foreach_set('co',co.astype('f').ravel()); me.update()
if base=='man' and headgear=='mask':   # the mask ends in a wide knitted bib that lies on the shirt and hides its torn neckline
    body_=BVHTree.FromPolygons([tuple(q_) for q_ in co],[tuple(map(int,t)) for t in T if hw[t].max()<.5]); N2=26; BB=[]; cy=CY+.012
    for i in range(N2):
        u_=i/(N2-1); row=[]
        for j in range(A):
            a=az[j]; f_=(1+math.cos(a))/2; end=.104+.026*f_; r=.058+(end-.058)*u_; o=Vector((math.sin(a)*r,cy-math.cos(a)*r,neckz+.075)); h=body_.ray_cast(o,Vector((0,0,-1)),.3)[0]
            row.append(h.z if h else np.nan)
        BB.append(row)
    Z=np.array(BB); 
    for i in range(N2): g_=~np.isnan(Z[i]); Z[i]=np.interp(np.arange(A),np.arange(A)[g_],Z[i][g_],period=A)
    for _ in range(3): Z=np.maximum(Z,blur(Z,6))
    u=np.linspace(0,1,N2)[:,None]; f_=(1+np.cos(az))/2; r=.058+((.104+.026*f_)-.058)*u; Z=blur(Z,3)+.0085
    # it leaves the neck in a soft curve
    q_=pt[-22]; r0=np.hypot(q_[:,0],q_[:,1]-cy); w=np.clip(u/.45,0,1); w=w*w*(3-2*w); r=r0*1.03*(1-w)+np.maximum(r,r0*1.02)*w; Z=(q_[:,2]+.002)*(1-w)+Z*w
    Z+=.0016*np.sin(az*5+1)*np.sin(u*math.pi)+.0012*np.sin(az*9)*np.sin(u*math.pi)
    v=np.stack([np.sin(az)*r,cy-np.cos(az)*r,Z],2).reshape(-1,3); hc.obj('bib',v,hc.quads_(N2),mt,[(j/A*3.2,1+i/N2*.7) for i in range(N2) for j in range(A)],.0022); hc.tube('bibhem',v[-A:]+[0,0,.0005],.0026,mt)
# ---- vest of the soldier
def hem(ob,body):
    """The vest is cut out of a whole soldier. Its torn edge is evened out and folded in onto the shirt."""
    bm=bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5)
    for _ in range(6):   # single triangles that stick out
        out_=[f_ for f_ in bm.faces if sum(e_.is_boundary for e_ in f_.edges)>=2]
        if not out_: break
        bmesh.ops.delete(bm,geom=out_,context='FACES')
    bmesh.ops.delete(bm,geom=[v_ for v_ in bm.verts if not v_.link_faces],context='VERTS')
    bmesh.ops.holes_fill(bm,edges=[e_ for e_ in bm.edges if e_.is_boundary],sides=24)
    rim={v_:[e_.other_vert(v_) for e_ in v_.link_edges if e_.is_boundary] for v_ in bm.verts if v_.is_boundary}
    for _ in range(90):
        new={v_:v_.co*.5+(n_[0].co+n_[1].co)*.25 for v_,n_ in rim.items() if len(n_)==2}
        for v_,c_ in new.items(): v_.co=c_
    near=[v_ for v_ in bm.verts if v_ not in rim and any(e_.other_vert(v_) in rim for e_ in v_.link_edges)]
    for _ in range(4): bmesh.ops.smooth_vert(bm,verts=near,factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    # A sewn border lies on the edge
    left={v_:n_ for v_,n_ in rim.items() if len(n_)==2 and v_.is_valid}
    while left:
        v_=next(iter(left)); chain=[v_]
        while True:
            n_=[w_ for w_ in left.pop(chain[-1]) if w_ in left]
            if not n_: break
            chain.append(n_[0])
        line=np.array([v_.co[:] for v_ in chain])
        if len(line)>12 and np.linalg.norm(np.diff(line,axis=0),axis=1).sum()>.15:
            closed=np.linalg.norm(line[0]-line[-1])<.03; hc.tube('vest_trim',gear.even(line,.006,8,closed),.0055,web,closed)
    lined=len(ob.data.materials); ob.data.materials.append(web)
    for part in(.5,1.0):   # two steps, so that the fold is round
        made=bmesh.ops.extrude_edge_only(bm,edges=[e_ for e_ in bm.edges if e_.is_boundary])['geom']
        for v_ in made:
            if isinstance(v_,bmesh.types.BMFace): v_.material_index=lined
            if isinstance(v_,bmesh.types.BMVert):
                l_,n_,_,_=body.find_nearest(v_.co)
                if l_ is not None: v_.co=v_.co.lerp(l_-n_*.004,part)
    bmesh.ops.triangulate(bm,faces=[f_ for f_ in bm.faces if len(f_.verts)>3]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(ob.data); bm.free(); ob.data.update()
if vest!='-':
    web=mat('web',tuple(int(k*.62) for k in COL[vest]),.9)
    sb,SJ=load('sol/s.glb'); sm=sb.data; aw=weights(sb,{'LeftArm','RightArm','LeftForeArm','RightForeArm','Head','neck','LeftUpLeg','RightUpLeg','LeftHand','RightHand'}); p=arr(sm,'co',len(sm.vertices))
    keep=(p[:,2]>1.02)&(p[:,2]<1.285-.045*np.clip((np.abs(p[:,0])-.15)/.04,0,1))&(np.abs(p[:,0])<.235)&(aw<.45)
    bm=bmesh.new(); bm.from_mesh(sm); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[bm.verts[i] for i in np.nonzero(~keep)[0]],context='VERTS'); bm.to_mesh(sm); bm.free()
    p=arr(sm,'co',len(sm.vertices)); S=J['Spine01']-SJ['Spine01']; p=(p-SJ['Spine01'])*[1.03,1.05,1.0]+J['Spine01']+[0,-.004,(J['LeftArm'][2]-SJ['LeftArm'][2])-S[2]]
    tb=BVHTree.FromPolygons([tuple(q_) for q_ in co],[tuple(map(int,t)) for t in T]); off=np.empty(len(p)); out_=np.empty_like(p)
    for i,q_ in enumerate(p): l,nn,_,dd=tb.find_nearest(Vector(q_)); out_[i]=nn; off[i]=dd*(1 if (Vector(q_)-l).dot(nn)>0 else -1)
    ed=arr(sm,'vertices',len(sm.edges),'i',2,sm.edges); deg=np.maximum(1,np.bincount(ed.ravel(),minlength=len(p)))
    for _ in range(14): a_=np.zeros(len(p)); np.add.at(a_,ed[:,0],off[ed[:,1]]); np.add.at(a_,ed[:,1],off[ed[:,0]]); off=.5*off+.5*a_/deg
    # behind, the upper edge leans against the back
    w_=np.clip((p[:,2]-1.20)/.07,0,1)*np.clip((p[:,1]-J['Spine01'][1]-.05)/.04,0,1); w_=w_*w_*(3-2*w_)*.6; p=p-out_*(np.maximum(off-.012,0)*w_)[:,None]; off=np.where(off>.012,off-(off-.012)*w_,off)
    sm.vertices.foreach_set('co',p.astype('f').ravel()); sm.update(); print('vest offs',np.percentile(off,[5,25,50,75,95]).round(3))
    bm=bmesh.new(); bm.from_mesh(sm); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[bm.verts[i] for i in np.nonzero(off<.004)[0]],context='VERTS')
    seen=set(); drop=[]
    for v0 in bm.verts:
        if v0 in seen: continue
        st=[v0]; seen.add(v0); isl=[]
        while st:
            q_=st.pop(); isl.append(q_)
            for e_ in q_.link_edges:
                w_=e_.other_vert(q_)
                if w_ not in seen: seen.add(w_); st.append(w_)
        if len(isl)<1500: drop+=isl
    bmesh.ops.delete(bm,geom=drop,context='VERTS'); bm.to_mesh(sm); bm.free()
    decimate(sb,13000); hem(sb,tb); im2=img(sb,'basecolor'); q_=pixels(im2); l_=q_[...,:3]@np.array([.3,.59,.11]); k=np.clip(l_/.22,.2,2.2)**.75; q_[...,:3]=np.clip(np.array(COL[vest])/255*k[...,None],0,1); put(im2,q_); sb.data.polygons.foreach_set('use_smooth',[True]*len(sb.data.polygons)); sb.name='vest'
# ---- belt and straps
if vest!='-':
    tb=BVHTree.FromPolygons([tuple(q_) for q_ in co],[tuple(map(int,t)) for t in T]); zc=J['Spine01'][2]-.02
    def ribbon(name,pts,nor,wd,th=.0025,closed=False):
        pts,nor=np.array(pts),np.array(nor); n_=len(pts); q_=[]
        for i in range(n_):
            t=pts[(i+1)%n_ if closed else min(i+1,n_-1)]-pts[i-1 if closed or i else 0]; t/=np.linalg.norm(t); b_=np.cross(t,nor[i]); b_/=np.linalg.norm(b_); a=nor[i]
            q_+=[pts[i]+b_*wd*sx+a*o_ for sx,o_ in((-1,0),(-1,th),(1,th),(1,0))]
        obj(name,q_,[(4*i+m,4*i+(m+1)%4,4*((i+1)%n_)+(m+1)%4,4*((i+1)%n_)+m) for i in range(n_ if closed else n_-1) for m in range(4)],web); objs[-1].data.polygons.foreach_set('use_smooth',[False]*len(objs[-1].data.polygons))
    def smooth(a,k,closed):
        a=np.array(a,float)
        for _ in range(k):
            b_=(np.roll(a,1,0)+a+np.roll(a,-1,0))/3
            if not closed: b_[0],b_[-1]=a[0],a[-1]
            a=b_
        return a
    cy_=J['Spine01'][1]; pts=[];nor=[]
    for i in range(96):
        a=2*math.pi*i/96; d=Vector((math.sin(a),-math.cos(a),0)); o=Vector((0,cy_,zc)); r_=max((tb.ray_cast(o+Vector((0,0,dz)),d,.3)[3] or .15) for dz in(-.025,0,.025)); pts.append(o+d*(r_+.004)); nor.append(d)
    ribbon('belt',smooth(pts,4,True),nor,.026,closed=True)
    for sd in(-1,1):
        pts=[];nor=[]; sh_=J['LeftArm'][2]
        for i in range(60):
            t=i/59; a=-1.0+t*(math.pi+2.0)-math.pi/2+math.pi/2   # over the shoulder, front to back
            ang=-.75+t*(math.pi+1.8); x=sd*(.075+.045*math.sin(math.pi*t)**.7-(.05*max(0,t-.6)/.4)); o=Vector((x,cy_+.0,sh_-.10)); d=Vector((0,-math.cos(ang),math.sin(ang))); h=tb.ray_cast(o+d*.35,-d,.35); 
            if h[0] is None: continue
            pts.append(h[0]+h[1]*.0045); nor.append(h[1])
        pts=smooth(pts,6,False)
        for i,q_ in enumerate(pts):   # nowhere below the shirt
            l_,n_,_,_=tb.find_nearest(Vector(q_)); pts[i]=q_+np.array(n_)*max(0,.0055-(Vector(q_)-l_).dot(n_))
        ribbon('strap',pts,smooth(nor,6,False),.017)
# ---- band
aw_=weights(body,{'LeftArm','RightArm','LeftForeArm','RightForeArm','LeftHand','RightHand'}); tb=BVHTree.FromPolygons([tuple(q_) for q_ in co],[tuple(map(int,t)) for t in T if aw_[t].min()>.35]); band=mat('team',(226,98,34),.8)
for sd in('Left','Right'):
    A0,B0=J[sd+'Arm'],J[sd+'ForeArm']; ax=(B0-A0)/np.linalg.norm(B0-A0); u=np.cross(ax,[0,1,0]); u/=np.linalg.norm(u); w_=np.cross(ax,u); K=48; rr=[]
    ts=np.linspace(.32,.54,6)
    for t in ts:
        c0=A0+(B0-A0)*t; row=[]
        for i in range(K):
            d=Vector(u*math.cos(2*math.pi*i/K)+w_*math.sin(2*math.pi*i/K)); h=tb.ray_cast(Vector(c0),d,.12); last=0
            while h[0] is not None: last=(h[0]-Vector(c0)).length; h=tb.ray_cast(h[0]+d*1e-4,d,max(.001,.12-last))
            row.append(last)
        row=np.array(row); row[row==0]=np.median(row[row>0]); row=np.minimum(row,np.median(row)*1.55); row=np.array([row[(i+np.arange(-3,4))%K].max() for i in range(K)]); row=np.convolve(np.pad(row,3,'wrap'),np.ones(7)/7,'valid'); rr.append((c0,row))
    top_=np.max([r_ for _,r_ in rr],0); obj('band_'+sd,[c_+(u*math.cos(2*math.pi*i/K)+w_*math.sin(2*math.pi*i/K))*(.5*r_[i]+.5*top_[i]+.005) for c_,r_ in rr for i in range(K)],[(j*K+i,j*K+(i+1)%K,(j+1)*K+(i+1)%K,(j+1)*K+i) for j in range(5) for i in range(K)],band)
me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); print('triangles',sum(len(f_.vertices)-2 for o in bpy.data.objects if o.type=='MESH' for f_ in o.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=out)
