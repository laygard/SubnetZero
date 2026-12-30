"""The defenders: mask with free eyes, one of five faces and for each of them his own clothes and gear, see KITS in figure_gear.py.

Usage: python -I figure_soldier.py sol/s.glb <figure.blend> navy hell|mediterran|ostasiatisch|suedasiatisch|schwarz
Run it in a folder with the models from grab3d.com as sol/s.glb (soldier), sol/man.glb and sol/hiker.glb, see ASSETS.md. Afterwards figure_fit.py.
operator hell, operator_2 schwarz, operator_3 ostasiatisch, operator_4 suedasiatisch, operator_5 mediterran.
"""
import bpy,bmesh,sys,math,os,tempfile
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from scipy.spatial import cKDTree
import headcloth as hc
import figure_gear as gear
src,out,team,look=sys.argv[-4:]
LOOK=dict(goggles=None,hell=((208,160,136),(92,112,128),0),mediterran=((176,126,94),(84,58,34),0),ostasiatisch=((206,164,130),(46,30,20),1),suedasiatisch=((138,92,62),(44,28,18),0),schwarz=((84,54,38),(32,20,14),2))[look]
EX,EZ=.0325,1.652
KIT=gear.KITS[look]
T=dict(navy=dict(ramp=[(0,(5,7,11)),(.25,(20,26,37)),(.5,(42,53,72)),(1,(120,134,156))],knit=(.012,.013,.016),lens=(.01,.012,.016),band=(.02,.12,.62)),
       tan=dict(ramp=[(0,(18,13,8)),(.25,(74,56,37)),(.5,(142,112,77)),(1,(222,200,164))],knit=(.045,.033,.022),lens=(.09,.035,.008),band=(.75,.12,.015)))[team]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE'); body=bpy.data.objects['char1']
rig.animation_data_clear()
for b in rig.pose.bones: b.matrix_basis.identity()
J={b.name:np.array(rig.matrix_world@b.head_local) for b in rig.data.bones}
for o in list(bpy.data.objects):
    if o.name.startswith('Icosphere'): bpy.data.objects.remove(o)
bpy.context.view_layer.update(); M=body.matrix_world.copy(); body.modifiers.clear(); body.parent=None; body.data.transform(M); body.matrix_world.identity()
bm=bmesh.new(); bm.from_mesh(body.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bm.to_mesh(body.data); bm.free()
me=body.data; me.materials[0].name='uniform'
if me.has_custom_normals: 
    bpy.context.view_layer.objects.active=body; bpy.ops.mesh.customdata_custom_splitnormals_clear()
gi={g.index:g.name for g in body.vertex_groups}; aw=np.array([sum(g.weight for g in v.groups if gi[g.group].endswith(('Arm','Hand'))) for v in me.vertices]); hw=np.array([sum(g.weight for g in v.groups if gi[g.group] in('Head','neck','head_end','headfront')) for v in me.vertices])
n=len(me.vertices); co=np.empty(n*3,'f'); me.vertices.foreach_get('co',co); co=co.reshape(-1,3)
img=bpy.data.images['rig_basecolor']; W,H=img.size; px=np.empty(W*H*4,'f'); img.pixels.foreach_get(px); px=px.reshape(H,W,4)
uv=np.empty(len(me.loops)*2,'f'); me.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,2)
li=np.empty(len(me.loops),'i'); me.loops.foreach_get('vertex_index',li)
col=px[np.clip((uv[:,1]*H).astype(int),0,H-1),np.clip((uv[:,0]*W).astype(int),0,W-1),:3]
vc=np.zeros((n,3)); cnt=np.zeros(n); np.add.at(vc,li,col); np.add.at(cnt,li,1); vc/=cnt[:,None]
ed=np.empty(len(me.edges)*2,'i'); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2)
head=(co[:,2]>1.45)&(np.abs(co[:,0])<.11)
r,g,b=vc.T; skin=head&(r>g*1.13)&(r-b>.07)
opening=np.zeros(n,bool)
def open_at(x,z,m=0): return hc.around(x,z,1.6545)<1.06+m*20
if LOOK: opening=head&open_at(co[:,0],co[:,2])&(co[:,1]<-.05)
s=skin.astype(float); deg=np.bincount(ed.ravel(),minlength=n)
def avg(v): 
    a=np.zeros_like(v); np.add.at(a,ed[:,0],v[ed[:,1]]); np.add.at(a,ed[:,1],v[ed[:,0]]); return a/deg.reshape((-1,)+(1,)*(v.ndim-1))
greenish=head&(g>=r*1.0)
face=(np.abs(co[:,0])<.058)&(co[:,1]<-.06)&(co[:,2]>1.555)&(co[:,2]<1.668)&~greenish   # eyes, brows, lips
s[face]=1
for _ in range(12): s=.4*s+.6*avg(s)
mask=(s>.5)&head
print('mask verts',mask.sum(),'y front',co[mask][:,1].min(),'z',co[mask][:,2].min(),co[mask][:,2].max())
# the cloth stretches over the face: smooth, then a little out
cloth=mask&~(head&open_at(co[:,0],co[:,2],.002)&(co[:,1]<-.05)) if LOOK else mask
idx=cloth; p=co.astype(float).copy()
if LOOK and LOOK[2]:
    x,z=co[:,0],co[:,2]; G=lambda dx,dz,sx,sz:np.exp(-(dx/sx)**2-(dz/sz)**2)*head*(co[:,1]<-.05)
    ax=np.abs(x)
    p[:,1]+=G(x,z-1.65,.011,.02)*(.0055 if LOOK[2]==1 else .003)                      # bridge of the nose
    if LOOK[2]==1:
        p[:,1]-=G(ax-EX,z-(EZ+.0075),.016,.0045)*.0028                                 # full upper lid
        p[:,2]-=G(ax-EX+.004,z-(EZ+.0045),.014,.0035)*.0014                              # lower fold
        p[:,2]+=G(ax-EX-.0145,z-EZ,.006,.006)*.0013                                     # outer corner
for _ in range(260): q=avg(p); p[idx]=.5*p[idx]+.5*q[idx]
if LOOK:   # close to the opening the cloth follows the face
    far=((np.abs(co[:,0])/.058)**4+(np.abs(co[:,2]-1.6535)/.0165)**4)**.25; k=np.clip((far-1.05)/.9,0,1); k=np.where(co[:,1]<-.05,k*k*(3-2*k),1)[:,None]; p=np.where(idx[:,None],co+(p-co)*k,p)
me.vertices.foreach_set('co',p.astype('f').ravel()); me.update()
no=np.empty(n*3,'f'); me.vertices.foreach_get('normal',no); no=no.reshape(-1,3)
w=cloth.astype(float)
for _ in range(10): w=.5*w+.5*avg(w)
p+=no*(w*.0035)[:,None]; me.vertices.foreach_set('co',p.astype('f').ravel()); me.update()
def mat(name,rgb,rough,metal=0,coat=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF'].inputs; b['Base Color'].default_value=(*rgb,1); b['Roughness'].default_value=rough; b['Metallic'].default_value=metal; b['Coat Weight'].default_value=coat; return m
knit=mat('knit',T['knit'],.95); nt=knit.node_tree; tc=nt.nodes.new('ShaderNodeTexCoord'); wv=nt.nodes.new('ShaderNodeTexWave'); wv.bands_direction='X'; wv.inputs['Scale'].default_value=130; wv.inputs['Distortion'].default_value=1.2; bp=nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.5; bp.inputs['Distance'].default_value=.0008
nt.links.new(tc.outputs['Object'],wv.inputs['Vector']); nt.links.new(wv.outputs['Fac'],bp.inputs['Height']); nt.links.new(bp.outputs['Normal'],nt.nodes['Principled BSDF'].inputs['Normal'])
me.materials.append(knit)
near=mask.astype(float)
for _ in range(4): near=np.maximum(near,(avg(near)>0)*1.)
core=mask.astype(float)
for _ in range(3): core=np.minimum(core,(avg(core)>.999)*1.)
facemap=np.zeros((H,W)); facecol=np.zeros((H,W,3)); knitmap=np.zeros((H,W)); shade=np.ones((H,W))
for f in me.polygons:
    v=list(f.vertices)
    if not near[v].all() or not head[v].all(): continue
    t=uv[list(f.loop_indices)]*[W,H]-.5; lo=np.floor(t.min(0)-1).astype(int); hi=np.ceil(t.max(0)+1).astype(int)
    lo=np.maximum(lo,0); hi=np.minimum(hi,[W-1,H-1]); X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1))
    A=np.array([[t[0,0]-t[2,0],t[1,0]-t[2,0]],[t[0,1]-t[2,1],t[1,1]-t[2,1]]]); D=np.linalg.det(A)
    if abs(D)<1e-9: continue
    q=np.linalg.inv(A)@np.stack([X.ravel()-t[2,0],Y.ravel()-t[2,1]]); l=np.vstack([q,1-q.sum(0)]).T; e=1.2/max(1,abs(D)**.5); ok=(l>-e).all(1)
    if not ok.any(): continue
    y,x=Y.ravel()[ok],X.ravel()[ok]; c=px[y,x,:3]; pos=l[ok]@co[v]; k=l[ok]@core[v]
    km=l[ok]@mask[v].astype(float); is_skin=(k>.5)|((km>.35)&(c[:,1]<c[:,0]*1.0))|((km>.35)&(c.max(1)>.45))|((c[:,0]>c[:,1]*1.07)&(c[:,0]-c[:,2]>.03))
    y,x,pos=y[is_skin],x[is_skin],pos[is_skin]
    if LOOK:
        o=open_at(pos[:,0],pos[:,2])&(pos[:,1]<-.05)
        if o.any():
            yy,xx,pp=y[o],x[o],pos[o]; c0=px[yy,xx,:3]; tone,iris,_=LOOK; tone=np.array(tone)/255; iris=np.array(iris)/255
            lu=c0@np.array([.3,.59,.11]); rel=np.clip(lu/.60,.05,1.35)[:,None]; tint=np.clip(c0/np.maximum(lu,.02)[:,None]/np.array([1.22,.94,.86]),.8,1.2)
            nc=tone*rel**(1.0 if tone.mean()>.4 else .85)*tint**.6
            ex=np.abs(pp[:,0])-EX; ez=pp[:,2]-EZ
            ball=np.clip(1.6-1.6*((ex/.0135)**2+(ez/.0042)**2),0,1)[:,None]
            ri=np.hypot(ex,ez); ir=np.clip((.0056-ri)/.0009,0,1)[:,None]*ball; pu=np.clip((.0022-ri)/.0006,0,1)[:,None]
            white=np.clip(lu*1.25,.12,.80)[:,None]*np.array([1,.965,.94]); eye=white*(1-ir)+ir*(iris*(.55+.9*np.clip(lu,0,.6)/.35)[:,None])
            eye=eye*(1-pu*.9*ball); nc=nc*(1-ball)+eye*ball
            facemap[yy,xx]=1; facecol[yy,xx]=nc
            y,x,pos=y[~o],x[~o],pos[~o]
    ang=np.arctan2(pos[:,0],-(pos[:,1]-J['Head'][1])); knitmap[y,x]=1; shade[y,x]=1.0
# colours of the side
flat=px[:,:,:3]; lum=flat@np.array([.3,.59,.11]); xs=[k for k,_ in T['ramp']]; new=np.stack([np.interp(lum*1.25,xs,[c[i]/255 for _,c in T['ramp']]) for i in range(3)],-1)
me.calc_loop_triangles(); TV=np.array([t.vertices[:] for t in me.loop_triangles]); TL=np.array([t.loops[:] for t in me.loop_triangles])
helmet=(co[:,2]>1.5)&(np.hypot(co[:,0],co[:,1]-J['Head'][1])<.19)&(hw>.5)
at,AT,aT,hT=gear.texels(W,uv,TV,TL,co.astype(float),aw,helmet.astype(float)); gear.dress(KIT,new,lum,at,AT,aT,hT); spot=gear.patch(at,AT,W,(aT>.6)&(AT[:,2]>1.22) if KIT['bare'] else (AT[:,2]>.55)&(AT[:,2]<.95)&(aT<.3))
bare=np.zeros(n)
if KIT['bare']:
    old=set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(os.path.dirname(os.path.abspath(src)),'man.glb')); fresh=[o for o in bpy.data.objects if o not in old]
    r2=next(o for o in fresh if o.type=='ARMATURE'); r2.animation_data_clear(); MJ={b.name:np.array(r2.matrix_world@b.head_local) for b in r2.data.bones}; mb=next(o for o in fresh if o.name.startswith('char')); mm=mb.data; mm.calc_loop_triangles()
    mp=np.array([mb.matrix_world@v.co for v in mm.vertices]); mi=next(i for i in bpy.data.images if 'basecolor' in i.name and i.name!=img.name); q=np.empty(mi.size[0]*mi.size[1]*4,'f'); mi.pixels.foreach_get(q); mu=np.empty(len(mm.loops)*2,'f'); mm.uv_layers.active.data.foreach_get('uv',mu)
    man=dict(points=mp,triangles=np.array([t.vertices[:] for t in mm.loop_triangles]),loops=np.array([t.loops[:] for t in mm.loop_triangles]),uv=mu.reshape(-1,2).astype(float),picture=q.reshape(mi.size[1],mi.size[0],4)[...,:3])
    for o in fresh: bpy.data.objects.remove(o)
    p,bare=gear.bare_forearms(p,aw,J,man,MJ); me.vertices.foreach_set('co',p.astype('f').ravel()); me.update()
    at2,AT2,bT=gear.texels(W,uv,TV,TL,p,bare); s_=bT>.5; skin_at=(at2[0][s_],at2[1][s_]); new[skin_at]=gear.skin_color(AT2[s_],p,J,man,MJ,LOOK[0]); mask_=np.zeros((W,W),bool); mask_[skin_at]=True; skin_at=np.nonzero(gear.close_gaps(new,mask_))
k=np.array(T['knit'])**(1/2.2); m_=knitmap>0; fm=facemap>0; new[fm]=facecol[fm]; new[m_]=k*shade[m_][:,None]; px[:,:,:3]=new; img.pixels.foreach_set(px.ravel().astype('f')); img.update(); img.pack()
for name,val in(('rig_normal',(.5,.5,1)),('rig_metallic-rig_roughness',(1,.95,0))):
    im=bpy.data.images[name]; w2,h2=im.size; q=np.empty(w2*h2*4,'f'); im.pixels.foreach_get(q); q=q.reshape(h2,w2,4); q[m_,:3]=val
    if KIT['bare']: q[skin_at[0],skin_at[1],:3]=(.5,.5,1) if name=='rig_normal' else (1,.62,0)
    im.pixels.foreach_set(q.ravel()); im.update(); im.pack()
tree=BVHTree.FromObject(body,bpy.context.evaluated_depsgraph_get())
objs=[]
def obj(name,v,f,m,smooth=True):
    d=bpy.data.meshes.new(name); d.from_pydata([tuple(x) for x in v],[],f); d.materials.append(m); o=bpy.data.objects.new(name,d); bpy.context.collection.objects.link(o)
    bm=bmesh.new(); bm.from_mesh(d); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(d); bm.free()
    d.polygons.foreach_set('use_smooth',[smooth]*len(d.polygons)); objs.append(o); return o
# goggles: an outline in angle and height around the head
cy=float(J['Head'][1])-.01; cz=1.722; AX=1.02; HZ=.031
def radius(a,z):
    d=Vector((math.sin(a),-math.cos(a),0)); hit=tree.ray_cast(Vector((0,cy,z))+d*.4,-d)[0]; return (hit-Vector((0,cy,z))).length if hit else .09
base={}
for a in np.linspace(-AX*1.15,AX*1.15,25): base[a]=max(radius(a,z) for z in np.linspace(cz-HZ,cz+HZ*.5,5))
ks=np.array(list(base)); vs=np.array([base[k] for k in ks]); fit=np.polyfit(ks,vs,4); fit[1]=fit[3]=0
R=lambda a:np.polyval(fit,a)
print('radius',[round(float(R(a)),3) for a in(0,.5,1.)])
N=72; ring=[]
for i in range(N):
    t=2*math.pi*i/N; c,s_=math.cos(t),math.sin(t); e=.5
    a=AX*math.copysign(abs(c)**e,c); z=HZ*math.copysign(abs(s_)**e,s_)
    if z<0: z*=1-.42*math.exp(-(a/.17)**2)   # over the nose
    ring.append((a,z))
def P3(a,z,o): r=R(a)+o; return (math.sin(a)*r,cy-math.cos(a)*r,cz+z)
rubber=mat('goggle_frame',(.012,.012,.013),.55); lens=mat('goggle_lens',T['lens'],.06,.0,1); strap=mat('goggle_strap',tuple(x*1.6 for x in T['knit']),.9); band=mat('team',T['band'],.8)
prof=[(1.10,-.012),(1.10,.008),(1.03,.017),(.94,.017),(.90,.012),(.90,.0)]
v=[P3(a*k if abs(k-1)<.2 else a,z*(1+(k-1)*2.2),o) for k,o in prof for a,z in ring]; f=[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(len(prof)-1) for i in range(N)]
if KIT.get('goggles'): obj('goggle_frame',v,f,rubber)
v=[P3(a*.93*k,z*.86*k,.012+.004*(1-k*k)) for k in np.linspace(1,.12,8) for a,z in ring]; f=[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(7) for i in range(N)]+[tuple(7*N+i for i in range(N))]
if KIT.get('goggles'): obj('goggle_lens',v,f,lens)
# strap around helmet, following what is there
S=64; v=[];
for i in range(S+1):
    a=AX*1.03+(2*math.pi-2*AX*1.03)*i/S; k=math.sin(math.pi*i/S)**.5; z0=cz+.03*k
    r=max(radius(a,z0+dz) for dz in(-.013,0,.013)); r=r+.003 if .02<i/S<.98 else R(AX)+.004
    v.append((a,r,z0))
rr=np.array([q[1] for q in v]); rr=np.maximum(rr,np.convolve(np.pad(rr,3,'edge'),np.ones(7)/7,'valid'))
pts=[]
for (a,_,z0),r in zip(v,rr):
    for dz,dr in((-.0125,0),(.0125,0),(.0125,-.006),(-.0125,-.006)): pts.append((math.sin(a)*(r+dr),cy-math.cos(a)*(r+dr),z0+dz))
if KIT.get('goggles'): obj('goggle_strap',pts,[(4*i+k,4*i+(k+1)%4,4*i+4+(k+1)%4,4*i+4+k) for i in range(S) for k in range(4)],strap,False)
# band in the colour of the team on both upper arms
armtree=BVHTree.FromPolygons([tuple(q_) for q_ in p],[tuple(map(int,t)) for t in TV if aw[t].min()>.35])
for sd in('Left','Right'):
    A,B=J[sd+'Arm'],J[sd+'ForeArm']; ax=(B-A)/np.linalg.norm(B-A); u=np.cross(ax,[0,1,0]); u/=np.linalg.norm(u); w_=np.cross(ax,u); K=48; rows=[]
    for t in np.linspace(.34,.56,6):
        c=A+(B-A)*t; row=[]
        for i in range(K):
            d=u*math.cos(2*math.pi*i/K)+w_*math.sin(2*math.pi*i/K); h=armtree.ray_cast(Vector(c),Vector(d),.12)
            last=0; o=Vector(c)
            while h[0] is not None: last=(h[0]-Vector(c)).length; o=h[0]+Vector(d)*1e-4; h=armtree.ray_cast(o,Vector(d),max(.001,.12-last))
            row.append(last or .06)
        row=np.array(row); row=np.minimum(row,np.median(row)*1.55); row=np.array([row[(i+np.arange(-3,4))%K].max() for i in range(K)]); row=np.convolve(np.pad(row,3,'wrap'),np.ones(7)/7,'valid'); rows.append((c,row))
    top=np.max([r for _,r in rows],0); v=[c+(u*math.cos(2*math.pi*i/K)+w_*math.sin(2*math.pi*i/K))*(.5*r[i]+.5*top[i]+.005) for c,r in rows for i in range(K)]
    obj('band_'+sd,v,[(j*K+i,j*K+(i+1)%K,(j+1)*K+(i+1)%K,(j+1)*K+i) for j in range(5) for i in range(K)],band)
if LOOK:   # the mask around the eyes is a part of its own, further out it dives below the painted cloth
    OZ=1.6545; HY=float(J['Head'][1]); vv=[p_.vertices[:] for p_ in me.polygons]; okv=mask|opening; ft=[t for t in vv if okv[list(t)].all()]
    tf=BVHTree.FromPolygons([tuple(x) for x in p],ft); zs=np.linspace(OZ+.034,OZ-.108,150); raw=np.full((150,hc.A),np.nan)
    for i,z in enumerate(zs):
        for j,a in enumerate(hc.AZ):
            if abs(hc.SA[j])>1.45: continue
            d=Vector((math.sin(a),-math.cos(a),0)); o=Vector((0,HY,z)); h=tf.ray_cast(o+d*.25,-d,.25)[0]; raw[i,j]=(h-o).length if h else np.nan
    miss=np.isnan(raw); fill=raw.copy()
    for _ in range(60):
        nb=np.stack([np.roll(fill,1,1),np.roll(fill,-1,1),np.vstack([fill[:1],fill[:-1]]),np.vstack([fill[1:],fill[-1:]])]); av=np.nanmean(np.where(np.isnan(nb),np.nan,nb),0); fill=np.where(np.isnan(fill),av,fill)
    fill=np.where(np.isnan(fill),.09,fill); q=np.maximum(fill+.0024,hc.blur(fill,14)+.0024); q=hc.blur(q,4); X=np.sin(hc.AZ)*q; el=hc.around(X,zs[:,None],OZ); q=np.where(el<1.9,np.maximum(q,fill+.0016),q)
    far=np.broadcast_to(np.clip((OZ-.094-zs)/.013,0,1)[:,None],q.shape); far=np.maximum(far,np.clip((np.abs(hc.SA)-.80)/.2,0,1)); far=far*far*(3-2*far); q=q-.0062*far
    v=np.stack([np.sin(hc.AZ)*q,HY-np.cos(hc.AZ)*q,np.broadcast_to(zs[:,None],q.shape)],-1).reshape(-1,3); sa=np.abs(hc.SA); fl=el.ravel(); allq=hc.quads_(150,lambda i,j:sa[j]<1.2 and sa[(j+1)%hc.A]<1.2)
    cloth_=hc.material('mask',tuple(255*(k_**(1/2.2)) for k_ in T['knit']),True)
    objs.append(hc.obj('mask',v,[t for t in allq if fl[list(t)].min()>=1.0],cloth_,[(j/hc.A*3.2,i/138) for i in range(150) for j in range(hc.A)],.0018)); objs.append(hc.hem(BVHTree.FromPolygons([tuple(x) for x in v],allq),OZ,cloth_,.0030))
    # skin and painted cloth stay below it
    for i in np.nonzero(okv&(p[:,2]>zs[-1])&(p[:,2]<zs[0])&(p[:,1]<HY-.03))[0]:
        a=math.atan2(p[i,0],-(p[i,1]-HY)); j=int(round((a%(2*math.pi))/(2*math.pi)*hc.A))%hc.A; ii=int(round((zs[0]-p[i,2])/(zs[0]-zs[-1])*149)); rr=math.hypot(p[i,0],p[i,1]-HY)
        if abs(a)<.85 and 1.0<=el[ii,j] and p[i,2]>OZ-.09 and rr>q[ii,j]-.0022: p[i,:2]=[math.sin(a)*(q[ii,j]-.0022),HY-math.cos(a)*(q[ii,j]-.0022)]
    me.vertices.foreach_set('co',p.astype('f').ravel()); me.update()
# ---- what only this one wears
hard=mat('shell',(.013,.014,.017),.5); glass=mat('lens',(.02,.05,.055),.08); web=mat('web',tuple((v/255)**2.2*.8 for v in KIT['colors'][2]),.85)
G=gear.Gear(me.materials[0],spot,float(J['Head'][1]),EZ); gone=np.zeros(n,bool)
if KIT['plates']<1:   # flatter pouches in front
    f_=(aw<.3)&(np.abs(p[:,0])<.145)&(p[:,2]>1.0)&(p[:,2]<1.27)&(p[:,1]<-.165); fade=np.clip((.145-np.abs(p[:,0]))/.03,0,1)*np.clip((p[:,2]-1.0)/.03,0,1)*np.clip((1.27-p[:,2])/.02,0,1); p[f_,1]+=((-.165-p[:,1])*(1-KIT['plates'])*fade)[f_]
if KIT.get('pack'):
    f_=(aw<.3)&(np.abs(p[:,0])<.2)&(p[:,2]>1.02)&(p[:,2]<1.47)&(p[:,1]>.115); p[f_,1]=.115+(p[f_,1]-.115)*.35
me.vertices.foreach_set('co',p.astype('f').ravel()); me.update(); tree=BVHTree.FromPolygons([tuple(q_) for q_ in p],[tuple(map(int,t)) for t in TV])
G.trim(p.astype(float),TV,aw,hw,web)
ring_=p[(np.abs(p[:,2]-1.0)<.02)&(aw<.3)&(np.abs(p[:,0])<.22)]; G.waist=float((ring_[:,1].min()+ring_[:,1].max())/2); G.belt(tree,1.003,web)
if KIT['head']!='helmet':
    okv=mask|opening; face_=BVHTree.FromPolygons([tuple(q_) for q_ in p],[tuple(map(int,t)) for t in TV if okv[t].all()]); nk=(p[:,2]<1.60)&(np.hypot(p[:,0],p[:,1]-J['neck'][1])<.105)&(p[:,2]>1.45); neck_=BVHTree.FromPolygons([tuple(q_) for q_ in p],[tuple(map(int,t)) for t in TV if nk[t].all()])
    for o in [o for o in objs if o.name.startswith(('mask','hem'))]: objs.remove(o); bpy.data.objects.remove(o)
    kn=hc.material('knit',tuple(255*(k_**(1/2.2)) for k_ in T['knit']),True); G.skull(face_,neck_,kn)
    gone=helmet&~(okv&(p[:,1]<J['Head'][1]-.03))&(p[:,2]>1.555)
    gone|=(np.abs(p[:,0])<.075)&(hw>.4)&~okv&(p[:,2]>1.525)&(p[:,2]<1.6)&(p[:,1]<J['Head'][1]-.04)
    gone|=(np.abs(p[:,0])<.09)&(hw>.4)&(p[:,2]>1.515)&(p[:,2]<1.575)&(p[:,1]<J['Head'][1]-.02)
    hat=KIT['hat']; hatmat=G.cloth
    if hat!='light':
        hatmat=hc.material('cap',hat)
    if KIT['head']=='cap': G.cap(hatmat,web); top_=.016
    elif KIT['head']=='boonie': G.boonie(hatmat,web); top_=.02
    else: G.beanie(hc.material('scarf',hat,True)); top_=.018
    if KIT.get('headset'): G.headset(hard,top_)
elif KIT.get('night'): G.night_vision(tree,hard,glass)
if KIT.get('pack'): G.pack(tree,G.cloth,web)
if KIT['bare']:   # the sleeve is rolled up below the elbow
    for sd in('Left','Right'):
        a_,b_=J[sd+'ForeArm'],J[sd+'Hand']; F=gear.axes(a_,b_)
        for t,r_,add in((.046,.0085,.0),(.060,.0095,.001),(.073,.0075,-.002)):
            c_=a_+F[0]*t; ring=[]
            for i in range(40):
                w=2*math.pi*i/40; d=F[1]*math.cos(w)+F[2]*math.sin(w); h=armtree.ray_cast(Vector(c_+d*.1),Vector(-d),.1)[0]; ring.append((np.linalg.norm(np.array(h)-c_) if h else .05,d))
            rr=np.array([q_[0] for q_ in ring]); rr=np.minimum(rr,np.median(rr)*1.2); rr=np.convolve(np.pad(rr,4,'wrap'),np.ones(9)/9,'valid'); G.tube('cuff',[c_+d*(x+add+.0012*math.sin(5*i)) for i,(x,(_,d)) in enumerate(zip(rr,ring))],r_,G.cloth,True)
objs+=G.made
g_=body.vertex_groups.new(name='free'); g_.add([int(i) for i in np.nonzero(~(mask|(near>0)))[0]],1,'REPLACE')
d=body.modifiers.new('d','DECIMATE'); d.vertex_group='free'; d.ratio=44000/len(me.polygons)
bpy.context.view_layer.objects.active=body; body.select_set(True)
if gone.any():
    bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[bm.verts[int(i)] for i in np.nonzero(gone)[0]],context='VERTS'); bm.to_mesh(me); bm.free()
bpy.ops.object.modifier_apply(modifier='d')
# A skin can color vest and bare arms on their own, all of them share the pictures.
first_=len(me.materials); mine_=np.empty(len(me.polygons),'i'); me.polygons.foreach_get('material_index',mine_); print('slots',[m_.name for m_ in me.materials],np.bincount(mine_))
for name in('vest','bare'): m_=me.materials[0].copy(); m_.name=name; me.materials.append(m_)
q_=np.empty(len(me.vertices)*3,'f'); me.vertices.foreach_get('co',q_); q_=q_.reshape(-1,3).astype(float); from_=cKDTree(p).query(q_)[1]
part=np.where((bare[from_]>.5),2,np.where((aw[from_]<.8)&(hw[from_]<.5)&(q_[:,2]>1.0)&(gear.vest_depth(q_)>0),1,0)); me.polygons.foreach_set('material_index',(lambda k_: np.where(k_>0,first_+k_-1,mine_).astype('i'))(np.array([2 if (part[list(f.vertices)]==2).any() else np.bincount(part[list(f.vertices)],minlength=3).argmax() for f in me.polygons]))); me.update()
print('triangles',len(body.data.polygons)+sum(len(f.vertices)-2 for o in objs for f in o.data.polygons))
bpy.data.objects.remove(rig)
body.data.polygons.foreach_set('use_smooth',[True]*len(body.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=out)
