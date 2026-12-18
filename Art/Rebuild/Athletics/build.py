"""Blender 5.3, metres. Run from the repository root, see README.md."""
import sys, json, math, uuid
from pathlib import Path
from collections import defaultdict
from math import pi, tau, sin, cos
import bpy
from mathutils import Vector
import numpy as np

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
GAME=ROOT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Athletics'
PRE=ROOT/'Previews/Survey/Athletics'
sys.dont_write_bytecode=True
sys.path.insert(0,str(HERE.parent/'Roads'))
import road_assets as urp
urp.guid=lambda name: uuid.uuid5(uuid.NAMESPACE_URL,'feicui-campus.local/rebuild/athletics/'+name).hex
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene['Attribution']='© OpenStreetMap contributors / ODbL. Local axes E, N, Up. Refer to README.md.'
# Colour chips in the hardware atlas, plus metre-tiled playing surfaces.
chips=dict(white='F5F5E9',silver='BFCACB',steel='546678',dark='223C4D',yellow='FFC348',red='CC4635',
           blue='236492',slate='405978',teal='26776F',mint='65B6AD',rust='AC4934',copper='D88661',
           jade='347957',ice='95C2CA',concrete='BCB6A9',shadow='807D77',sand='D3BD9F',wood='C78955',
           net='D6E3DF',green='315C59',black='142532',bright='FF722B',amber='F6AD35',ocean='215978',
           roof='CFD6D9',sky='479BC0',paper='E1DFCE',maroon='84362D',pale='D6D2C5',chalk='F1E5BF',
           pearl='E3ECED',tan='B6A689')
tiles=dict(FC_Kit='ffffff',FC_Lane='B44638',FC_LaneB='BC4B3B',FC_Turf='478351',FC_TurfB='548F55',
           FC_Apron='307D76',FC_Clay='D27753',FC_Blue='457EA1',FC_Paving='AAA89D')
mats={}
stand_only='--stand-only' in sys.argv
stands=('DanxiaStand','Track400') if '--with-track' in sys.argv else ('DanxiaStand',)

def write(path,s):
    if stand_only and not path.startswith(stands): return
    (GAME/path).write_text(s,encoding='utf8',newline='\n')

def finishes():
    rng=np.random.default_rng(721)
    for key,col in tiles.items():
        noise=rng.normal(0,1,(512,512))
        tint=urp.rgb(col)
        grain=noise*5
        if key=='FC_Kit':
            tint=np.empty((512,512,3))
            for i,c in enumerate(chips.values()):
                j,k=divmod(i,8); tint[j*128:j*128+128,k*64:k*64+64]=urp.rgb(c)
            grain=noise*2
        if 'Turf' in key:
            grain=11*noise+6*np.roll(noise,1,axis=0)+4*np.roll(noise,2,axis=0)+rng.normal(0,2.8,(1,512))
        if 'Lane' in key: grain=noise*8
        if 'Paving' in key:
            y,x=np.indices(noise.shape);grain-=np.where((y%128<2)|((x+128*(y//128%2))%256<2),29,0)
        finish=urp.Finish(col,4,.32 if key=='FC_Kit' else .17,key!='FC_Kit')
        for suffix,arr in [('Albedo',tint+grain[...,None]),('Normal',np.stack((128+(grain-np.roll(grain,1,1)),128+(grain-np.roll(grain,1,0)),np.full(noise.shape,250)),axis=-1))]:
            if not finish.has_normal and suffix=='Normal': continue
            fn=key+'_'+suffix+'.png'
            if not stand_only:(GAME/fn).write_bytes(urp.png_rgb(np.uint8(np.clip(arr,0,255))))
            write(fn+'.meta',urp.texture_meta(fn,suffix=='Normal'))
        write(key+'.mat',urp.material_yaml(key,finish))
        write(key+'.mat.meta',urp.header(key+'.mat')+'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n')
        m=mats[key]=bpy.data.materials.new(key)
        shader=m.node_tree.nodes.get('Principled BSDF');shader.inputs['Roughness'].default_value=1-finish.smoothness
        tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(GAME/(key+'_Albedo.png')));tex.image.pack();tex.location=(-510,290)
        m.node_tree.links.new(tex.outputs[0],shader.inputs['Base Color'])
        if finish.has_normal:
            t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(GAME/(key+'_Normal.png')));t.image.colorspace_settings.name='Non-Color';t.image.pack();t.location=(-740,-100)
            n=m.node_tree.nodes.new('ShaderNodeNormalMap');n.location=(-320,-95);m.node_tree.links.new(t.outputs[0],n.inputs[1]);m.node_tree.links.new(n.outputs[0],shader.inputs['Normal'])
finishes()

class Builder:
    def __init__(self,name,at,size):
        self.name=name; self.at=at; self.size=size; self.parts=defaultdict(list);self.solids=[]
        self.col=bpy.data.collections.new(name);scene.collection.children.link(self.col)
        self.col['Plot metres']=size;self.col['Centre east north']=at
    def face(self,c,pts): self.parts[self.group].append((c,tuple(pts)))
    def solid(self,x,y,z,w,d,h):
        def xyz(a,b,c): return dict(x=round(a,4),y=round(c,4),z=round(b,4))
        assert min(w,d,h)>0 and abs(x)+w/2<=self.size[0]/2 and abs(y)+d/2<=self.size[1]/2
        self.solids.append(dict(center=xyz(x,y,z),size=xyz(w,d,h)))
    def mesh(self,label,faces,collection,at):
        vs=[];fs=[];uv=[];slots=[];indices=[];lookup={}
        for c,points in faces:
            key='FC_Kit' if c in chips else c
            if key not in slots: slots.append(key)
            indices.append(slots.index(key));f=[]
            if key=='FC_Kit':
                row,col=divmod(list(chips).index(c),8)
                # Interior UV island leaves a generous mip guard on every side.
                u=(col+.5)/8;v=(row+.5)/4
            for i,point in enumerate(points):
                p=tuple(point)
                if p not in lookup: lookup[p]=len(vs);vs.append(p)
                f.append(lookup[p]); a=tau*i/len(points)
                uv.extend((u+.023*cos(a),v+.046*sin(a)) if key=='FC_Kit' else (p[0]/4,p[1]/4))
            fs.append(f)
        data=bpy.data.meshes.new(label);data.from_pydata(vs,[],fs);data.update()
        for key in slots: data.materials.append(mats[key])
        data.polygons.foreach_set('material_index',np.array(indices,dtype=np.int32))
        data.uv_layers.new(name='Finish').uv.foreach_set('vector',np.asarray(uv,dtype=np.float32))
        obj=bpy.data.objects.new(label,data);collection.objects.link(obj);obj.location=(*at,0)
        return obj
    def finish(self):
        batches=defaultdict(list);slots=set()
        for name,faces in self.parts.items():
            self.mesh(name,faces,self.col,self.at)
            batches[name.partition(' | ')[0]].extend(faces)
        if stand_only and self.name not in stands:return self.col
        export=[];tri=0
        for name,faces in batches.items():
            obj=self.mesh(name+'_'+self.name,faces,scene.collection,(0,0));export.append(obj)
            slots.update(m.name for m in obj.data.materials);tri+=len(obj.data.loop_triangles)
            for x,y,z in obj.bound_box:
                assert abs(x)<=self.size[0]/2+.001 and abs(y)<=self.size[1]/2+.001,(obj.name,x,y)
        fn=self.name+'.fbx';urp.export_fbx(GAME/fn,export);write(fn+'.meta',urp.model_meta(fn,slots))
        for obj in export:
            data=obj.data;bpy.data.objects.remove(obj,do_unlink=True);bpy.data.meshes.remove(data)
        fn=self.name+'Solids.json';write(fn,'{"fixtures":[\n'+',\n'.join(json.dumps(s,separators=(',',':')) for s in self.solids)+'\n]}\n')
        write(fn+'.meta',urp.header(fn)+'TextScriptImporter:\n  externalObjects: {}\n')
        print(self.name,tri,'triangles',len(self.solids),'colliders',flush=True)
        return self.col

def rect(c,x,y,w,d,z=.065):
    b.face(c,[(x+i*w/2,y+j*d/2,z) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]])

def box(c,x,y,z,w,d,h,solid=False):
    vs=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in [-1,1] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    for face in [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]: b.face(c,[vs[i] for i in face])
    if solid:b.solid(x,y,z,w,d,h)

def rod(c,a,e,r,n=6):
    a,e=Vector(a),Vector(e);v=(e-a).normalized();u=v.orthogonal().normalized()*r;w=v.cross(u)
    q=[u*cos(i*tau/n)+w*sin(i*tau/n) for i in range(n)]
    b.face(c,[a+p for p in q[::-1]]);b.face(c,[e+p for p in q])
    for i,p in enumerate(q):b.face(c,[a+q[i-1],a+p,e+p,e+q[i-1]])

def line(c,x,y,X,Y,w=.095,z=.078):
    t=w*.5/math.hypot(X-x,Y-y);dx=(Y-y)*t;dy=(x-X)*t
    b.face(c,[(x+dx,y+dy,z),(X+dx,Y+dy,z),(X-dx,Y-dy,z),(x-dx,y-dy,z)])

def frame(x,y,w,d,t=.095,z=.078,c='white'):
    for s in [-1,1]:
        rect(c,x+s*w/2,y,t,d+t,z);rect(c,x,y+s*d/2,w-t,t,z)

def arc(x,y,r,a=0,end=tau,t=.095,z=.078,c='white'):
    n=max(8,math.ceil((end-a)*max(7,r*2)))
    def pt(i,k):
        theta=a+(end-a)*i/n;return (x+(r+k*t/2)*cos(theta),y+(r+k*t/2)*sin(theta),z)
    for i in range(n):b.face(c,[pt(i,-1),pt(i,1),pt(i+1,1),pt(i+1,-1)])

def disc(x,y,r,z=.078,c='white'):
    b.face(c,[(x+r*cos(i*pi/12),y+r*sin(i*pi/12),z) for i in range(24)])

def digit(d,x,y,z,scale=1,vertical=False,c='white',flip=1):
    for i in ['012345','12','01643','01623','5612','05623','056234','012','0123456','015623'][d]:
        u,v,w,h=[(0, .48,.48,.098),(.23,.24,.098,.45),(.23,-.24,.098,.45),(0,-.48,.48,.098),(-.23,-.24,.098,.45),(-.23,.24,.098,.45),(0,0,.48,.098)][int(i)]
        if vertical:box(c,x+flip*u*scale,y,z+v*scale,w*scale,.026,h*scale)
        else:rect(c,x+flip*u*scale,y+flip*v*scale,w*scale,h*scale,z)

def meshwork(x,y,X,Y,base,height,spacing=.22,c='net',wire=.012):
    # Fine double-visible woven ribbons, avoiding individual wire cylinders.
    def strand(a,e,delta):
        pts=[a,e,tuple(Vector(e)+delta),tuple(Vector(a)+delta)]
        offset=(Vector(e)-Vector(a)).cross(delta).normalized()*.001
        b.face(c,pts);b.face(c,[Vector(p)-offset for p in pts[::-1]])
    length=math.hypot(X-x,Y-y);along=Vector(((X-x)/length,(Y-y)/length,0))*wire
    for t in np.linspace(0,1,round(length/spacing)+1):
        u=x+(X-x)*t;v=y+(Y-y)*t;strand((u,v,base),(u,v,base+height),along)
    for z in np.linspace(base,base+height,round(height/spacing)+1):strand((x,y,z),(X,Y,z),Vector((0,0,wire)))


def track():
    # Smoothly joined, flattened ends. Fit the actual tessellated lane-one survey path.
    R,H,L=36.35,72.12,38.25
    def curve(p):
        a=np.linspace(0,pi,129)
        u,v=np.cos(a),np.sin(a);k=(abs(u)**p+abs(v)**p)**(-1/p)
        q=np.column_stack((R*u*k,L+(H-L)*v*k));q[-1,1]=L
        n=np.column_stack((np.sign(u)*abs(u*k)**(p-1)/R,abs(v*k)**(p-1)/(H-L)))
        n/=np.linalg.norm(n,axis=1)[:,None]
        return np.vstack((q,-q)),np.vstack((n,-n))
    def length(points):return np.linalg.norm(np.roll(points,-1,axis=0)-points,axis=1).sum()
    low,high=2.,7.
    for _ in range(38):
        p=(low+high)/2; q,n=curve(p)
        if length(q+.3*n)<400:low=p
        else:high=p
    assert abs(length(q+.30*n)-400)<.001
    b.col['Lane one | m']=float(length(q+.3*n));b.col['Bend exponent']=p
    print('Measured',length(q+.3*n),'m, exponent',p,flush=True)
    def stripe(c,left,right,z):
        u=q+left*n;v=q+right*n
        for i in range(len(q)): b.face(c,[(*u[i-1],z),(*v[i-1],z),(*v[i],z),(*u[i],z)])
    b.group='Surface | Chamfered infield and drains'
    for i in range(len(q)):b.face('FC_Apron',[(0,0,.038),(*q[i-1],.038),(*q[i],.038)])
    stripe('silver',-.25,0,.051);stripe('dark',-.16,-.087,.057)
    stripe('FC_Lane',9.76,10.10,.047);stripe('pale',10.10,10.31,.05)
    for j in range(8):
        b.group='Surface | Lane %d'%(j+1)
        stripe(['FC_Lane','FC_LaneB'][j%2],j*1.22,(j+1)*1.22,.048)
    b.group='Surface | Paint / stagger / lane numbers'
    for j in range(9):stripe('white',j*1.22-.038,j*1.22+.038,.065)
    for j in range(8):
        x=R+1.22*(j+.5)
        digit(j+1,x,29.05,.073,1.02);digit(j+1,-x,-29.05,.073,1.02,flip=-1)
        # Locate the stagger by distance along each lane, including the bend.
        offset=1.22*j+(.20 if j else .30);path=q+offset*n
        delta=length(path)-400
        if delta<L-31: pos=np.array((R,31+delta));normal=np.array((1.,0.))
        else:
            d=delta-(L-31)
            for i,dist in enumerate(np.linalg.norm(np.diff(path,axis=0),axis=1)):
                if d<dist:break
                d-=dist
            t=d/dist;pos=q[i]*(1-t)+q[i+1]*t;normal=n[i]*(1-t)+n[i+1]*t
        if j:line('white',*(pos+(j*1.22)*normal),*(pos+(j*1.22+1.22)*normal),.10,.073)
        for y in (-25,-10,5,20):
            for s in [-1,1]:
                mid=s*(x+.26);b.face('yellow' if y<0 else 'ice',[(mid-.14,y,.071),(mid+.14,y,.071),(mid,y+s*.44,.071)])
    for s in [-1,1]:
        rect('white',s*(R+4.88),s*31,9.76,.15,.071)
        for j in range(16):rect('black' if j%2 else 'white',s*(R+.305+j*.61),s*30.74,.61,.22,.071)
        for i in range(3):rect('white',s*(R+4.88),s*(-32+i*.62),9.76,.065,.071)

def goal(y,s):
    h=2.56;back=y+1.96*s;top=y+1.10*s
    b.group='Goals | Box net '+str(s)
    for k in [-1,1]:
        x=3.72*k
        rod('white',(x,y,.06),(x,y,h),.06,12);b.solid(x,y,1.27,.14,.15,2.54)
        rod('white',(x,y,h),(x,top,h),.047);rod('silver',(x,top,h),(x,back,.08),.043)
        rod('white',(x,back,.09),(x,y,.09),.045)
        for t in np.linspace(0,1,12):
            z=.105+t*2.44;rod('net',(x,y,z),(x,back-.86*s*t,z),.012,3)
        for t in np.linspace(.1,1,10):rod('net',(x,y+t*1.96*s,.09),(x,y+t*1.1*s,h),.012,3)
        b.solid(x,(y+back)/2,1.09,.09,1.95,2.18)
    for v,z in [(y,h),(top,h),(back,.09)]:rod('white',(-3.72,v,z),(3.72,v,z),.06 if v==y else .035,10)
    for x in np.linspace(-3.72,3.72,35):
        rod('net',(x,back,.09),(x,top,h),.012,3);rod('net',(x,top,h),(x,y,h),.012,3)
    for t in np.linspace(.05,.95,12):
        v=back-.86*s*t;z=.09+t*2.47;rod('net',(-3.72,v,z),(3.72,v,z),.012,3)
    for t in (.2,.4,.6,.8):rod('net',(-3.72,y+t*s,h),(3.72,y+t*s,h),.012,3)
    b.solid(0,back-.4*s,1.27,7.44,.15,2.54);b.solid(0,y,h,7.5,.15,.14)

def soccer(w,d):
    b.group='Surface | Turf mowing bands'
    for i in range(18):rect(['FC_Turf','FC_TurfB'][i%2],0,(i-8.5)*(d+2)/18,w+1.9,(d+2)/18,.061)
    b.group='Surface | Football pitch'
    frame(0,0,w,d,.125);rect('white',0,0,w-.12,.12,.078);arc(0,0,9.15,t=.12);disc(0,0,.21)
    for s in [-1,1]:
        y=d*s/2
        for bw,dep in [(40.32,16.5),(18.32,5.5)]:
            for k in [-1,1]:rect('white',k*bw/2,y-s*dep/2,.12,dep,.078)
            rect('white',0,y-dep*s,bw,.12,.078)
        disc(0,y-s*11,.19);a=math.asin(5.5/9.15);arc(0,y-s*11,9.15,a+(pi if s>0 else 0),pi-a+(pi if s>0 else 0),.12)
        for k in [-1,1]:
            x=w*k/2;aa=math.atan2(-s,-k);arc(x,y,1,aa-pi/4,aa+pi/4,.10)
            b.group='Goals | Corner pennants';rod('white',(x,y,.08),(x,y,1.68),.025)
            flag=[(x,y,1.68),(x+k*.45,y+.15,1.54),(x,y,1.36)];b.face('yellow',flag);b.face('red',flag[::-1]);b.group='Surface | Football pitch'
    for s in [-1,1]:goal(d*s/2,s)

def lights(x,y,height):
    b.group='Lights | Mast and louvred flood banks'
    box('concrete',x,y,.26,.88,.88,.52,True);box('steel',x,y,.65,.54,.54,.32)
    rod('silver',(x,y,.58),(x,y,height),.16,10);b.solid(x,y,height/2,.35,.35,height)
    for z in (1.1,1.43,height-1.1,height-.5):rod('steel',(x,y,z),(x,y,z+.13),.188,10)
    for z in [height-.23,height+.43]:
        box('steel',x,y,z,3.35,.16,.14)
        for j in range(5):
            X=x+(j-2)*.64;box('dark',X,y,z,.565,.34,.52)
            box('pearl',X,y-math.copysign(.18,y),z,.48,.05,.43)
            box('silver',X,y,z+.26,.58,.50,.045)

def score(y):
    b.group='Board | Match timer';s=1 if y>0 else -1
    for x in (-3.5,3.5):box('steel',x,y,2,.30,.38,4,True)
    box('ocean',0,y,4.48,10.55,.5,4.23,True);box('black',0,y-s*.28,4.48,10.16,.09,3.72)
    box('silver',0,y,6.63,10.9,.91,.13)
    for i in (-1,1):
        digit(0,s*i*3.4,y-s*.35,4.5,1.73,True,'amber',s)
        for j in (-1,1):box('amber',0,y-s*.36,4.5+.18*j,.14,.03,.14)
        box('sky' if i>0 else 'red',s*i*3.4,y-s*.35,5.86,2.16,.034,.18)
    for u,d in zip([-1.43,-.64,.64,1.43],[4,5,0,0]):digit(d,s*u,y-s*.35,4.5,1,True,'white',s)

def stand():
    b.group='Stand | Concrete terraces'
    for i in range(6):
        x=-46.87-.676*i;h=.29*(i+1)
        # Split both the lower seats and their colliders. A continuous concrete
        # backing here used to seal the approach from underneath the upper stand.
        for side in (-1,1):
            box('concrete',x,side*19.5,h/2,.676,28,h,True)
            box('paper',x+.305,side*19.5,h,.070,28,.035)
            box('yellow',x,side*5.58,h+.012,.59,.12,.024)
        for y in (-30,-20,-10,10,20,30):
            width=3.24 if abs(y)==30 else 4.2
            b.group='Stand | Aisles and bench decking'
            box('shadow',x,y,h+.078,.37,2*width,.15)
            box('yellow',x+.20,y+width+.23,h+.023,.12,.28,.03)
            b.group='Stand | Bucket seats, row %d'%(i+1)
            for j in range(int(width*3.55)):
                Y=y+(j-(int(width*3.55)-1)/2)*.54
                c=('ice' if (i+j)%9==0 else 'blue') if abs(y)>10 else ('red' if i%3 else 'rust')
                box(c,x,Y,h+.215,.434,.49,.13);box(c,x-.177,Y,h+.391,.084,.49,.26)
        b.group='Stand | Concrete terraces'
    for side in (-1,1):
        box('pale',-50.64,side*19.5,1.42,.235,28,2.84,True)
        for i in range(15):
            y=side*(5.62+1.97*i)
            rod('steel',(-50.64,y,2.82),(-50.64,y,3.39),.034)
        rod('silver',(-50.64,side*5.6,3.38),(-50.64,side*33.3,3.38),.054)
        for k in (0,2,4,5):
            x=-46.87-.676*k;h=.29*(k+1)
            rod('steel',(x,side*5.6,h),(x,side*5.6,h+1.02),.04)
        rod('silver',(-46.87,side*5.6,1.31),(-50.25,side*5.6,2.76),.06)
    b.group='Stand | Cantilevered canopy, trusses'
    box('steel',-50.39,0,5.37,.29,11.72,.32)
    for y in (-20,-15,-10,-5.85,5.85,10,15,20):
        box('paper',-50.39,y,3.78,.29,.34,4.08,True)
        rod('steel',(-50.4,y,4.4),(-47.0,y,5.88),.095)
        rod('silver',(-50.70,y,5.48),(-45.60,y,6.11),.10)
        for j in range(4):
            x=-50.25+j*.81;rod('silver',(x,y,4.46+.354*j),(x+.5,y,5.61+.10*j),.04)
    for j in range(12):
        x=-50.64+j*.454;z=5.64+j*.057
        box('roof',x,0,z,.467,41.5,.13);box('silver',x+.22,0,z+.072,.044,41.5,.084)
    box('ocean',-45.43,0,6.195,.12,41.55,.385);box('white',-45.36,0,6.341,.032,41.55,.04)
    box('rust',-45.36,0,6.042,.032,41.55,.056)
    b.solid(-48.14,0,5.98,5.47,41.55,.24)
    b.group='Stand | Fascia lettering'
    box('ocean',-45.31,0,6.20,.17,18.2,1.04)
    box('red',-45.21,0,5.72,.04,18.2,.08)
    lettering()

def lettering():
    text=bpy.data.curves.new('Fascia','FONT');text.resolution_u=3
    text.align_x='CENTER';text.align_y='CENTER';text.space_character=1.31
    text.body='合肥工业大学  ·  翡翠湖校区'
    text.font=bpy.data.fonts.load('C:/Windows/Fonts/simhei.ttf');text.size=.86
    sign=bpy.data.objects.new('Letters',text);scene.collection.objects.link(sign)
    bpy.context.view_layer.update()
    mesh=bpy.data.meshes.new_from_object(sign.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    for face in mesh.polygons:
        if face.area < 1e-8: continue
        pts=[mesh.vertices[v].co for v in face.vertices]
        if face.normal.z<0:pts.reverse()
        b.face('white',[(-45.216,p.x,6.21+p.y) for p in pts])
    bpy.data.objects.remove(sign,do_unlink=True);bpy.data.meshes.remove(mesh)
    font=text.font;bpy.data.curves.remove(text);bpy.data.fonts.remove(font)

def exercise():
    b.group='Training | Parallel bars and pull-up bays'
    for j in range(2):
        for i in range(6):
            x=47.45+j*1.42;y=3.4*i-8.5;h=1.35 if j==0 else 2.35
            for v in [-.96,.96]:
                rod('slate',(x,y+v,.06),(x,y+v,h),.067)
                rod('yellow',(x,y+v,h-.22),(x,y+v,h-.12),.08)
            rod('yellow',(x,y-.99,h),(x,y+.99,h),.046)
            b.solid(x,y,h/2,.14,2.04,h)

def seat(x,y,side=False,flip=1):
    b.group='Rest | Slatted benches'
    def plank(c,u,v,h,w,d,t):
        if side:box(c,x+flip*v,y+u,h,d,w,t)
        else:box(c,x+u,y+flip*v,h,w,d,t)
    for t in (-.83,.83):plank('steel',t,0,.25,.092,.54,.45)
    for t in [-1,0,1]:plank('wood',0,t*.158,.50,2.35,.142,.082)
    for t in (-.83,.83):plank('steel',t,.235,.67,.065,.06,.65)
    for z in (.73,.92):plank('wood',0,.236,z,2.35,.083,.16)
    b.solid(x,y,.47,.54 if side else 2.35,2.35 if side else .54,.94)

def maintrack():
    global b
    b=Builder('Track400',(284,488),(102,165));b.group='Surface | Cast paving apron';rect('FC_Paving',0,0,102,165,.021)
    track();soccer(68,105);stand();exercise();score(65.75)
    for s in (-1,1):
        for t in (-1,1): lights(46.5*s,64*t,18)
        for y in [21,26,31]:seat(48.55,y*s,side=True)
    b.group='Training | Double long-jump runways'
    for y in (-61,-66):
        rect('FC_Lane',-3,y,40,1.98,.057);frame(-3,y,40,1.68,.075,.071)
        rect('white',15.28,y,.28,1.67,.073);rect('tan',21.39,y,8.76,3.13,.054);rect('sand',21.39,y,8.42,2.92,.06)
    col=b.finish();dup=bpy.data.objects.new('East | Track400 | Linked',None);scene.collection.objects.link(dup)
    dup.instance_type='COLLECTION';dup.instance_collection=col;dup.location=(284+513,976,0);dup.rotation_euler.z=pi
maintrack()

def north_stand():
    """West grandstand of the first track. OSM 931362734, not the track edge.
    Positive X faces the field. Road 931362733 enters from the west at N487.
    Only the lightweight eaves extend past the mapped building footprint.
    """
    global b
    b=Builder('DanxiaStand',(220.3,484.2),(40,54))
    b.col['OSM footprint']='way/931362734; 24.2 x 43.4 m, excluding overhangs'
    b.group='Concourse | Two pavilions and service tunnel'
    # Clear 10.4 m around the 8.6 m road. The recessed field side opens onto
    # a cross-aisle in front of the original lower seats. No sill across the road.
    for lo,hi in [(-21.6,-2.4),(8,21.6)]:
        y,d=(lo+hi)/2,hi-lo
        rect('FC_Paving',0,y,24.2,d,.026)
        box('paper',-2.6,y,2.61,18.2,d,5.22,True)
        box('concrete',-2.6,y,.34,18.46,d+.06,.68)
        box('pale',-2.6,y,4.86,18.55,d+.15,.36)
        bays=round(d/3.35);span=d/bays
        for k in range(bays):
            q=lo+(k+.5)*span
            for x,normal in [(-11.7,-1),(6.5,1)]:
                box('dark',x+normal*.035,q,2.62,.065,span-.35,2.85)
                box('steel' if k%3 else 'slate',x+normal*.075,q,2.54,.043,span-.54,2.51)
                for m in (-1,1):box('silver',x+normal*.112,q+m*span*.15,2.6,.063,.055,2.79)
                box('white',x+normal*.106,q,3.42,.064,span-.25,.084)
                box('concrete',x+normal*.12,q,1.17,.26,span-.26,.13)
                box('pale',x+normal*.126,q-span/2+.13,2.6,.26,.26,5.2)
        for end,side in [(lo,-1),(hi,1)]:
            for k in range(6):
                x=-10.1+k*3.02
                box('shadow',x,end+.025*side,3.37,2.42,.044,1.33)
                for r in range(6):box('silver',x,end+.069*side,2.83+r*.21,2.37,.067,.096)
                if abs(end)<10:
                    box('yellow',x,end+.062*side,1.01,2.97,.051,.13)
                    box('black',x,end+.062*side,.78,2.97,.051,.27)
    # Keep the middle of the canopy supported above the actual approach, not
    # on top of the little 400 m track shelter 22 m farther east.
    rect('FC_Paving',9.8,2.8,5.8,8.6,.028)  # Flush link to the lower seating aisle
    for x in (-6,6):box('pale',x,0,5.45,12,43.2,.5)
    for x in (-8,0,8):b.solid(x,0,5.45,8,43.2,.5)
    for x in (-10,-5,0,5,10):
        box('concrete',x,0,5.08,.48,43.2,.25)
        for y in (-.75,6.35):box('white',x,y,4.927,1.62,.43,.06)
    b.group='Gallery | Press box, continuous window bands and coping'
    box('paper',-8.68,0,8.02,6.12,41,4.64,True)
    for side in (-1,1):
        for j in range(-11,12):
            y=j*1.7
            x=-8.68+side*3.06
            box('dark',x+side*.045,y,8.43,.086,1.67,2.54)
            box('steel',x+side*.10,y,8.30,.052,1.58,2.02)
            box('silver',x+side*.14,y,8.43,.036,.048,2.47)
        for k in range(3):box('dark',-10.6+k*1.9,20.54*side,8.36,1.77,.09,2.37)
        box('white',-8.68+side*3.18,0,7.12,.31,41,.17)
    box('white',-8.68,0,10.44,6.6,41.7,.32,True)
    box('shadow',-8.68,0,10.65,6.53,41.56,.109)
    b.group='Gallery | Upper seating, stairs and end rails'
    # Deck and lower Track400 canopy remain separate; the long aisle between
    # them is passable at grade. Model the benches in banks to keep draw cost low.
    for j in range(16):
        x=11.45-j; h=5.93+.25*j
        box('concrete',x,0,(h+5.69)/2,1,42,h-5.69,True)
        box('pale',x+.44,0,h+.01,.115,42,.035)
        for y in (-16,-8,0,8,16):
            box('shadow',x,y,h+.10,.46,6.84,.2)
            c='ice' if j%5==0 else ('ocean' if abs(y)>0 else 'maroon')
            box(c,x,y,h+.24,.5,6.86,.14)
            box(c,x-.216,y,h+.4,.08,6.86,.27)
            for off in (-3.64,3.64):box('yellow',x+.43,y+off,h+.036,.12,.31,.024)
        for side in (-1,1):
            box('paper',x,side*21.1,(h+5.71)/2,1,.20,h-5.32)
            if j%2==0:rod('steel',(x,side*21.1,h),(x,side*21.1,h+1.1),.046)
    for side in (-1,1):
        for z in (6.51,7.03):rod('silver',(11.7,side*21.1,z),(-4.35,side*21.1,z+4.01),.05)
    for y in range(-21,22,3):rod('steel',(11.84,y,5.94),(11.84,y,7.08),.04)
    for z in (6.6,7.08):rod('silver',(11.84,-21,z),(11.84,21,z),.056)

    b.group='Canopy | Folded double cantilever and open truss'
    def z(x):return 12.93+.113*abs(x+7)+.0018*max(0,x+7)**2
    def below(x):return z(x)-max(.25,1.58-.095*abs(x+7))
    for y in range(-20,21,5):
        box('paper',-8.7,y,11.34,.8,.73,1.42,True)
        rod('steel',(-8.7,y,10.72),(-3,y,below(-3)),.166)
        rod('steel',(-8.7,y,10.72),(-14,y,below(-14)),.137)
        rod('steel',(-8.7,y,11.1),(4,y,below(4)),.119)
    for y in range(-25,26,5):
        for j in range(20):
            x=-19.8+1.98*j;v=x+1.98;mid=(x+v)/2
            rod('dark',(x,y,below(x)),(v,y,below(v)),.088)
            rod('steel',(x,y,below(x)),(mid,y,z(mid)),.053)
            rod('steel',(v,y,below(v)),(mid,y,z(mid)),.053)
    for k in range(21):
        x=-19.8+k*1.98
        rod('steel',(x,-26.8,below(x)),(x,26.8,below(x)),.08)
    b.group='Canopy | Standing seam roof and rolled fascia'
    for j in range(80):
        x=-20+j*.5;v=x+.5
        a=[(x,-27,z(x)),(v,-27,z(v)),(v,27,z(v)),(x,27,z(x))]
        top=[(p,q,h+.26) for p,q,h in a]
        b.face('roof',top);b.face('dark',a[::-1])
        for k in (0,2):b.face('silver',[a[k],a[k+1],top[k+1],top[k]])
        if j==0:b.face('silver',[a[3],a[0],top[0],top[3]])
        if j==79:b.face('silver',[a[1],a[2],top[2],top[1]])
        box('silver',x+.02,0,z(x)+.29,.04,53.98,.071)
    for k in range(16):
        x=-18.75+k*2.5
        b.solid(x,0,z(x)+.13,2.5,54,.39)
    b.group='Canopy | Six skyline masts'
    for k in range(6):
        y=-20+k*8; x=-18.3; h=z(x)+.22
        rod('steel',(x,y,h),(x,y,h+.86),.128,8)
        rod('silver',(x,y,h+.83),(x,y,h+6.68),.061,8)
        box('silver',x,y,h+.81,.54,.53,.12)
        for sign in (-1,1):rod('steel',(x,y,h+1.26),(x+sign*1.2,y,z(x+sign*1.2)+.25),.034)
    b.finish()
north_stand()


def fence(width,depth,h,openings=True):
    b.group='Fence | Mesh panels with entry gaps'
    def segment(x,y,X,Y):
        dx=X-x;dy=Y-y;n=math.ceil(math.hypot(dx,dy)/3.15)
        meshwork(x,y,X,Y,.17,h-.25,.32,'green',.012)
        for t in np.linspace(0,1,n+1):
            xx=x+t*dx;yy=y+t*dy
            box('green',xx,yy,h/2,.095,.095,h);box('silver',xx,yy,h+.04,.123,.123,.086)
        for z in (.14,h*.56,h-.07):box('green',x+dx/2,y+dy/2,z,abs(dx)+.078,abs(dy)+.078,.066)
        b.solid(x+dx/2,y+dy/2,h/2,abs(dx)+.12,abs(dy)+.12,h)
    for s in (-1,1):
        a=width*.5-.19;d=depth*.5-.19
        for k in (-1,1):
            segment(s*a,k*2.25,s*a,k*d)
            if openings:segment(k*2.25,s*d,k*a,s*d)
        if not openings:segment(-a,s*d,a,s*d)
        for yy in (-2.25,2.25):box('yellow',s*a,yy,1.2,.12,.12,.33)

def west():
    global b
    b=Builder('WestPitch',(-476,90),(74,112));b.group='Surface | Perimeter and artificial turf'
    rect('FC_Paving',0,0,74,112,.021);rect('FC_Turf',0,0,71.6,108.7,.036)
    frame(0,0,71.6,108.7,.18,.047,'jade');soccer(64,96);score(53.25)
    for s in (-1,1):
        for t in (-1,1):lights(34.65*s,44*t,14)
        for v in (-6.7,6.7):seat(v,52*s,flip=s)
    fence(74,112,4.95,False)
    b.group='Benches | Team dugouts'
    for s in [-1,1]:
        for i in [-1,1]:
            x=34.74*s;y=13*i
            for j in (-4.45,0,4.45):
                box('silver',x+.69*s,y+j,1.27,.095,.12,2.5)
                rod('silver',(x+.69*s,y+j,2.42),(x-1.05*s,y+j,2.68),.066)
            box('ocean',x-.15*s,y,2.61,1.95,9.15,.18)
            box('ice',x-1.11*s,y,2.58,.09,9.19,.32)
            box('steel',x,y,.39,.39,8.9,.26)
            for j in range(-7,8):
                box('ice' if i<0 else 'blue',x,y+.55*j,.55,.55,.51,.145)
                box('blue',x+.208*s,y+.55*j,.78,.115,.51,.48)
            b.solid(x+s*.176,y,.58,1.16,9.13,1.16);b.solid(x-s*.15,y,2.6,2,9.12,.2)
    b.finish()

def volleyball():
    global b
    b=Builder('VolleyballPark',(404,430),(100,90));b.group='Surface | Paved concourse'
    rect('FC_Paving',0,0,100,90,.022);rect('FC_Apron',0,0,96.5,85,.04)
    for x in (-38,-19,0,19,38):
        for y in (-28,0,28):
            b.group='Surface | Regulation volleyball courts'
            rect('FC_Clay',x,y,9,18,.055);frame(x,y,9,18,.085,.071)
            for v in (-3,0,3):rect('white',x,y+v,8.91,.083,.071)
            for k in (-1,1):
                for dx in (-1,1):
                    rect('white',x+dx*4.50,y+k*9.37,.08,.2,.071)
                    for j in range(4):rect('white',x+dx*(4.76+j*.33),y+k*3,.18,.07,.071)
            b.group='Nets | Volleyball '+str(y)
            for s in (-1,1):
                X=x+5.4*s
                rod('silver',(X,y,.05),(X,y,2.67),.068)
                rod('ocean',(X,y,.10),(X,y,1.90),.127,8);rod('ice',(X,y,1.86),(X,y,1.97),.128,8)
                b.solid(X,y,1.325,.27,.27,2.65)
                for i in range(5):box('red' if i%2 else 'white',x+4.5*s,y,2.51+i*.154,.041,.042,.154)
            box('white',x,y,2.47,10.81,.05,.084);box('paper',x,y,1.48,10.81,.046,.045)
            meshwork(x-4.98,y,x+4.98,y,1.5,.94,.139,'dark',.012)
            b.solid(x,y,1.985,10.75,.075,1.03)
    for s in [-1,1]:
        for t in [-1,1]:
            lights(s*46.7,39.92*t,12.0);lights(s*46.7,14*t,12.0)
            for i in [-38,-19,0,19,38]:seat(i,14*s if t<0 else 41.2*s,flip=s)
    fence(100,90,3.2);b.finish()

def basket(x,s):
    b.group='Hoops | Cantilever and rim'
    Y=s*15.23;back=12.8*s;rim=12.42*s
    box('ocean',x,Y,1.63,.34,.42,3.23,True);box('teal',x,Y,.41,.61,.74,.78,True)
    box('ice',x,Y,1.75,.36,.44,.126)
    rod('teal',(x,Y,2.56),(x,back,3.55),.134,8)
    rod('silver',(x,Y,3.2),(x,back,3.78),.058)
    for k in [-1,1]:rod('steel',(x,Y-.8*s,2.91),(x+.662*k,back,3.12),.044)
    box('pearl',x,back,3.49,1.8,.077,1.05,True)
    for w,h,z,col in [(1.78,1.04,3.49,'ocean'),(.59,.45,3.30,'red')]:
        for k in [-1,1]:
            box(col,x+k*w/2,back-.051*s,z,.045,.03,h);box(col,x,back-.051*s,z+k*h/2,w,.03,.047)
    box('bright',x,back-.126*s,3.09,.168,.257,.07)
    for i in range(18):
        def point(j,r,z):return (x+r*cos(j*tau/18),rim+r*sin(j*tau/18),z)
        rod('bright',point(i,.23,3.10),point(i+1,.23,3.10),.019,5)
        for k in [-1,1]:rod('white',point(i,.23,3.08),point(i+k*2,.136,2.68),.008,3)

def basketball():
    global b
    b=Builder('NorthBasketball',(-483,171),(84,33));b.group='Surface | Four courts'
    rect('FC_Paving',0,0,84,33,.022);rect('FC_Apron',0,0,82.8,32,.04)
    for x in (-30,-10,10,30):
        b.group='Surface | Basketball markings'
        rect('FC_Blue',x,0,15,28,.052);frame(x,0,15,28,.084,.072)
        rect('white',x,0,14.93,.082,.072);arc(x,0,1.8,t=.083,z=.072);disc(x,0,.13,.073)
        for s in [-1,1]:
            rect('FC_Clay',x,s*11.10,4.9,5.8,.064);frame(x,s*11.1,4.9,5.8,.078,.074)
            arc(x,s*8.2,1.8,t=.08,z=.075)
            a=math.acos(6.60/6.75);start=pi if s>0 else 0
            arc(x,s*12.425,6.75,start+a,start+pi-a,.08,.075)
            arc(x,s*12.425,1.28,start,start+pi,.08,.075)
            for k in [-1,1]:
                end=12.425-6.75*sin(a);rect('white',x+k*6.6,s*(14+end)/2,.08,14-end,.075)
                for v in (9.12,10.02,11.05,12.12): rect('white',x+2.57*k,s*v,.24,.067,.075)
            basket(x,s);b.group='Surface | Basketball markings'
    for s in [-1,1]:
        for t in (-1,1): lights(39.56*s,13.2*t,9.5);seat(s*20,t*10.5,side=True,flip=s)
    fence(84,33,3.75);b.finish()
volleyball();west();basketball()

# Pack the editable model with linked mirrored-end stadium and inspection cameras.
scene.world=bpy.data.worlds.new('Soft sky')
sky=scene.world.node_tree.nodes.get('Background');sky.inputs[0].default_value=(.65,.78,.94,1);sky.inputs[1].default_value=.68
sun=bpy.data.lights.new('Late afternoon','SUN');sun.energy=3.4;sun.angle=.075;sun.color=(1,.896,.762)
obj=bpy.data.objects.new('Late afternoon',sun);scene.collection.objects.link(obj);obj.rotation_euler=(.53,-.57,-.52)
scene.render.engine='CYCLES';scene.cycles.samples=5;scene.cycles.max_bounces=3;scene.cycles.use_denoising=True
scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
scene.render.film_transparent=False
cams={}
def camera(name,at,target,width):
    data=bpy.data.cameras.new(name);cam=bpy.data.objects.new(name,data);scene.collection.objects.link(cam)
    cam.location=at;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();data.clip_end=2500
    if width>0:data.type='ORTHO';data.ortho_scale=width
    else:data.lens=-width
    cams[name]=cam
camera('EastComplex',(485,206,391),(398,478,0),396)
camera('WestSports',(-354,-101,298),(-479,107,0),193)
camera('Grandstand',(312,425,23),(245,487,7.2),-49)
camera('NorthStand',(171.5,598,1.8),(220.3,484.2,10),-57)
camera('Finish',(354,495,12),(323,518,1.5),-41)
camera('Basketball',(-480,170,4.6),(-471,183,2),-38)
camera('Goal',(262,452,3.1),(283,435,1.74),-47)
camera('Volleyball',(452,377,14),(417,412,1.62),-45)
scene.camera=cams['EastComplex']
scene.render.resolution_x=1800;scene.render.resolution_y=1060
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active;space.clip_end=3000;space.overlay.show_overlays=False
            space.shading.color_type='TEXTURE';space.region_3d.view_perspective='CAMERA'
            space.region_3d.view_location=(398,478,0);space.region_3d.view_distance=240
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'CampusAthletics.blend'),compress=True)
if '--render' in sys.argv:
    for key in cams:
        if stand_only and key not in ('Grandstand','NorthStand','EastComplex'): continue
        scene.camera=cams[key];scene.render.filepath=str(PRE/(key+'.png'))
        scene.render.resolution_x,scene.render.resolution_y={'EastComplex':(1800,1060),'WestSports':(1100,1150)}.get(key,(1280,740))
        bpy.ops.render.render(write_still=True)
