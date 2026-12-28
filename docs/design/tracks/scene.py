"""The five tracks of the VerdictTrail identity, for Blender's bpy module (tried with 5.3.1).

python scene.py STATE WIDTH HEIGHT SAMPLES OUT.png    STATE is pass, fail, missing or a number from 0 to 1.
python post.py OUT.png PICTURE.webp                   Cleans the dark edges and sets the picture on the color of the page.

CAM is the place of the camera, its target and its lens. The landing has CAM=1.2,-17.8,10.4,1.1,0,4.9452,36.
DEVICE=OPTIX, CUDA, HIP or METAL renders on that graphics card, and without it on the CPU. FA is how far AC-01 gets before its black block.
"""
import bpy, sys, math, os
import numpy as np
state=sys.argv[1]; W=int(sys.argv[2]); H=int(sys.argv[3]); S=int(sys.argv[4]); out=sys.argv[5]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; sc.render.engine='CYCLES'; c=sc.cycles; c.device='CPU'; c.samples=S; c.use_denoising=True
c.max_bounces=10; c.transmission_bounces=8; c.caustics_refractive=False; c.caustics_reflective=False
if os.environ.get('DEVICE'):
    gpu=bpy.context.preferences.addons['cycles'].preferences; gpu.compute_device_type=os.environ['DEVICE']; gpu.get_devices()
    for one in gpu.devices: one.use=one.type==os.environ['DEVICE']
    c.device='GPU'
sc.render.resolution_x=W; sc.render.resolution_y=H; sc.render.image_settings.file_format='PNG'
sc.view_settings.view_transform='Standard'
def mat(name,col,trans=0.,rough=.2,coat=0.,ior=1.35,emit=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough
    b.inputs['Transmission Weight'].default_value=trans; b.inputs['Coat Weight'].default_value=coat; b.inputs['IOR'].default_value=ior
    return m
def srgb(h):
    v=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return [x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in v]
BL=['0A3BD6','1D56EA','3B74F3','6A98F8','9DBDFB']
# spine
P=np.array([[-13,-7.0,0],[-8,-5.2,0],[-3.2,-3.0,.15],[.6,-.2,.9],[3.4,2.6,2.4],[6.6,4.2,3.9],[11,4.6,4.6],[17,4.4,4.8]],float)
def cr(P,n=60):
    Q=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]); o=[]
    for i in range(1,len(Q)-2):
        for t in np.linspace(0,1,n,endpoint=False):
            a,b,c_,d=Q[i-1:i+3]
            o.append(.5*((2*b)+(-a+c_)*t+(2*a-5*b+4*c_-d)*t*t+(-a+3*b-3*c_+d)*t**3))
    return np.array(o+[P[-1]])
sp=cr(P)
kk=np.exp(-.5*(np.arange(-70,71)/28)**2); kk/=kk.sum()
sp=np.stack([np.convolve(np.pad(sp[:,i],70,mode='reflect',reflect_type='odd'),kk,'valid') for i in range(3)],1)+np.array([0,0,1.7])
d=np.gradient(sp,axis=0); L=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(sp,axis=0),axis=1))]); L/=L[-1]
T=d/np.linalg.norm(d,axis=1)[:,None]
up=np.array([0,0,1.]); side=np.cross(T,up); side/=np.linalg.norm(side,axis=1)[:,None]; nor=np.cross(side,T)
# banking
bank=np.radians(np.interp(L,[0,.25,.5,.7,1],[-6,-14,-26,-34,-30]))[:,None]
s2=side*np.cos(bank)+nor*np.sin(bank); n2=nor*np.cos(bank)-side*np.sin(bank); side,nor=s2,n2
def band(k,t0,t1,m,droop=0,w=.86,h=.2,gap=.2):
    off=(2-k)*(w+gap)
    idx=np.where((L>=t0)&(L<=t1))[0]; r=h/2
    prof=[]
    for (cx,a0) in ((w/2-r,-90),(-w/2+r,90)):
        for a in np.linspace(a0,a0+180,12): prof.append((cx+r*math.cos(math.radians(a)),r*math.sin(math.radians(a))))
    V=[];F=[];n=len(prof)
    for j,i in enumerate(idx):
        p=sp[i]+side[i]*off+nor[i]*.2
        if droop:
            u=max(0,(L[i]-(t1-.09))/.09); p=p-np.array([0,0,droop*u*u])
        for a,b in prof: V.append(tuple(p+side[i]*a+nor[i]*b))
    for j in range(len(idx)-1):
        for q in range(n): F.append((j*n+q,j*n+(q+1)%n,(j+1)*n+(q+1)%n,(j+1)*n+q))
    F.append(tuple(range(n))[::-1]); F.append(tuple((len(idx)-1)*n+q for q in range(n)))
    me=bpy.data.meshes.new('b'); me.from_pydata(V,[],F); me.update()
    for f in me.polygons[:-2]: f.use_smooth=True
    ob=bpy.data.objects.new('b',me); sc.collection.objects.link(ob); me.materials.append(m)
    bv=ob.modifiers.new('bv','BEVEL'); bv.width=.03; bv.segments=3; bv.limit_method='ANGLE'; bv.angle_limit=1.2
    return ob
M=[mat('m%d'%i,srgb(BL[i]),trans=.3,rough=.2,coat=.35) for i in range(5)]
ink=mat('ink',srgb('0B1220'),rough=.25,coat=.5); ghost=mat('ghost',srgb('E3E9F2'),trans=.75,rough=.35)
FA=float(os.environ.get('FA','.53'))
if state in('pass','fail','missing'):
    for k in range(1,5): band(k,0,1,M[k])
    if state=='pass': band(0,0,1,M[0])
    if state=='fail': band(0,0,FA,M[0]); band(0,FA+.004,FA+.05,ink)
    if state=='missing': band(0,0,FA,M[0]); band(0,FA+.11,1,ghost)
else:
    g=float(state)  # how far the evidence has got
    for k in range(5):
        e=g-.03*k if k else min(g,FA)
        if e>.01: band(k,0,min(e,1),M[k])
        st=max(e+.003,0)
        if k==0 and g>FA+.05: band(0,FA+.004,FA+.05,ink); st=FA+.06
        if st<.99: band(k,st,1,ghost)
# ground
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.05)); g=bpy.context.object; g.data.materials.append(mat('g',srgb('F4F7FC'),rough=.9)); g.is_shadow_catcher=True; sc.render.film_transparent=True; sc.render.image_settings.color_mode='RGBA'
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(*srgb('EAF1FF'),1); w.node_tree.nodes['Background'].inputs[1].default_value=.9
def area(loc,size,e,tgt,col='FFFFFF'):
    l=bpy.data.lights.new('a','AREA'); l.size=size; l.energy=e; l.color=srgb(col); o=bpy.data.objects.new('a',l); o.location=loc; sc.collection.objects.link(o)
    t=bpy.data.objects.new('t',None); t.location=tgt; sc.collection.objects.link(t); q=o.constraints.new('TRACK_TO'); q.target=t; q.track_axis='TRACK_NEGATIVE_Z'; q.up_axis='UP_Y'
area((-3,6,14),9,850,(2,0,0)); area((10,-8,8),4,350,(2,0,1),'DCE8FF')
cx,cy,cz,tx,ty,tz,lens=map(float,os.environ.get('CAM','-1.2,-19,10.5,-.6,0,4.6,36').split(','))
cam=bpy.data.cameras.new('c'); cam.lens=lens; co=bpy.data.objects.new('c',cam); co.location=(cx,cy,cz); sc.collection.objects.link(co); sc.camera=co
t=bpy.data.objects.new('ct',None); t.location=(tx,ty,tz); sc.collection.objects.link(t); q=co.constraints.new('TRACK_TO'); q.target=t; q.track_axis='TRACK_NEGATIVE_Z'; q.up_axis='UP_Y'
sc.render.filepath=out; bpy.ops.render.render(write_still=True)

# EDGES=file.json also writes where each track is in the picture, for landing/verdict-trail-tracks.js. labels.mjs repeats the spine, the profile
# and the camera for the identifiers of the pictures that do not move, so a change here goes there too.
if os.environ.get('EDGES'):
    import json
    from bpy_extras.object_utils import world_to_camera_view as wv
    from mathutils import Vector
    bpy.context.view_layer.update()
    tracks=[]
    for k in range(5):
        row=[]
        for i in range(0,len(sp),3):
            if L[i]<.02 or L[i]>.99: continue
            off=(2-k)*1.06; e=[]
            for a in (.53,-.53):
                r=wv(sc,co,Vector(sp[i]+side[i]*(off+a)+nor[i]*.3)); e+=[round(r.x,4),round(1-r.y,4)]
            row.append([round(float(L[i]),4)]+e)
        tracks.append(row)
    json.dump(tracks,open(os.environ['EDGES'],'w'))
