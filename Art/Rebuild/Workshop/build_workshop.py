"""Blender 5.3 background. Author one editable workshop; publish only FCX_innovation."""
from pathlib import Path
import sys, re, math, json
sys.dont_write_bytecode=True
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE),str(HERE.parent/'Architecture')]
import bpy
from mathutils import Vector
from plan import (PLAN, PARTS, HALF, HEAD, FRONT, WIDTH, DEPTH, REPO,
                  pairs, triangles, local, write, publish)
from facade_geometry import Geometry, Face
from facade_designs import Building, portal
from facade_materials import blender_materials
from build_exteriors import sign_sculptor

DEST=REPO/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Architecture'
ASSET=DEST/'FCX_innovation.fbx'
GUID='053af809aef6227560c2543a24804a5e'
BUILDING=Building('innovation','工培中心','ENGINEERING TRAINING',WIDTH,DEPTH,18,'Science',90)
UV=((0,0),(1,0),(1,1),(0,1))
WALL='Shell | 石灰墙面'
WINDOW='Shell | 窗带'
RIB='Shell | 框架'
FINE='Detail | 窗扇压条'
METAL='Detail | 金属收口'
OPAL='Detail | 灯罩'
ROOF='Shell | 屋面'
FLASHING='Detail | 屋面收边'
G=Geometry()


def line(f,mat,x1,x2,base,top,out=.03,part=FINE):
    f.bar(G,part,mat,x1,x2,base,top,out-.055,out)


def glass(f,a,b,bottom,top,panes,shade='GlassSmoke',recess=.13,transom=.68):
    """The outer frame stays in Shell. LOD strips only the fine glazing bars."""
    w=b-a; h=top-bottom
    assert min(w,h)>.25
    panel=f.panel
    f.reveal(G,'Frame',a,b,bottom,top,recess)
    panel(G,WINDOW,'Frame',a,b,bottom,top,-recess)
    panel(G,WINDOW,shade,a+.073,b-.073,bottom+.071,top-.071,.013-recess,UV)
    for i in range(1,panes):
        u=a+i*w/panes
        line(f,'Alloy',u-.029,u+.029,bottom+.01,top-.01,.06-recess)
    if transom:
        y=bottom+transom*h
        line(f,'Alloy',a+.035,b-.035,y-.033,y+.033,.064-recess)
    f.bar(G,METAL,'StoneLight',a-.045,b+.045,bottom-.061,bottom-.011,-recess,.085)


def window_bay(f,a,b,z,high,inset,low,upper,panes,material='Plaster',**kwargs):
    for x,y,h,k in ((a,b,z,low),(a,b,upper,high),(a,a+inset,low,upper),(b-inset,b,low,upper)):
        f.panel(G,WALL,material,x,y,h,k)
    glass(f,a+inset,b-inset,low,upper,panes,**kwargs)


def shutter(f,a,b,base,top):
    # Closed, unlabelled workshop shutter in the service courts.
    shade='Steel'
    f.panel(G,WALL,'StoneLight',a,b,base,top)
    f.bar(G,RIB,shade,a+.35,b-.35,base+.055,top-.60,0,.069)
    for i in range(1,16):
        z=base+.09+i*(top-base-.82)/16
        line(f,'Frame',a+.42,b-.42,z,z+.026,.095)
    for x in (a+.34,b-.34):
        f.bar(G,RIB,'Frame',x-.081,x+.081,base,top-.49,0,.147)
    f.bar(G,RIB,'BlueTrim',a+.19,b-.19,top-.65,top-.45,-.04,.22)
    f.bar(G,METAL,'Alloy',a+.10,b-.1,top-.49,top-.39,-.05,.88)
    f.bar(G,OPAL,'Glow',(a+b)*.5-.52,(a+b)*.5+.52,top-.58,top-.50,.36,.50)


def north(f,index,cap):
    # A long two-tier hall. Start each rhythm at the true corner of the skewed plan.
    length=f.length; n=max(1,round(length/6.65)); pitch=length/n
    deck=6.35
    for j in range(n):
        a,b=pitch*j,pitch*(j+1)
        if (index==2 and j in (1,6)) or (index==1 and j==1):
            shutter(f,a,b,.20,deck)
        else:
            window_bay(f,a,b,.20,deck,.55,1.24,5.63,4,shade='GlassSmoke',transom=.61)
            if j%3==1:
                for k in range(4):
                    f.bar(G,FINE,'Alloy',a+.59,b-.59,5.14+k*.134,5.19+k*.134,-.04,.22)
        # Clerestory and a quieter upper parapet with a long recessed band.
        window_bay(f,a,b,deck,cap-.45,.56,7.12,11.83,4,shade='Glass',transom=.72)
        if j%4==0 or index==21:
            for k in range(3):
                x=a+.74+k*.36
                f.bar(G,RIB,'BlueTrim',x,x+.124,7.02,11.99,-.12,.37)
        for k in range(3):
            y=12.36+k*.195
            line(f,'Steel',a+.54,b-.54,y,y+.055,.054)
    f.bar(G,RIB,'RoofBlue',0,length,5.91,6.86,-.014,.10)
    f.bar(G,METAL,'Alloy',0,length,6.84,6.94,-.04,.19)
    piers(f,n,cap,'Plaster',.53)


def link(f,cap):
    # The narrow inter-wing galleries are occupied down to grade in this model.
    # Window divisions and head bands follow the local blue/white corridor reference.
    L=f.length; n=round(L/4.2); step=L/n
    for j in range(n):
        for i in range(2):
            a=j*step;z=.2+3.76*i
            window_bay(f,a,a+step,z,z+3.76,.17,z+.86,z+3.53,3,
                       material='BlueTrim',shade='GlassDark' if j%4==1 else 'GlassSmoke',transom=.76)
    f.panel(G,WALL,'Plaster',0,L,7.72,cap-.45)
    piers(f,n,cap,'Plaster',.31)
    for z in (1.0,4.76,7.74):
        f.bar(G,METAL,'Alloy',0,L,z,z+.056,0,.131)


def piers(f,n,cap,stone,width):
    for i in range(n+1):
        x=width*.5+(f.length-width)*i/n
        f.bar(G,RIB,stone,x-width/2,x+width/2,.19,cap-.19,-.055,.146)
        if i not in (0,n):
            line(f,'Granite',x-width/2,x+width/2,.23,.71,.165,METAL)


def middle(f,index,cap):
    # Three occupied tiers and a narrow clerestory, with a central glazed west bay.
    L=f.length; west=index==17
    if west:
        a=L/2-5.24; b=L/2+5.24
        runs=((0,a),(b,L))
        # The wall is skewed by 0.22 degrees. Account for it when reserving
        # the exact 2.60 m structural opening around the level host vestibule.
        edge=HALF*L/(f.end[0]-f.start[0])
        f.panel(G,WALL,'Frame',a,L/2-edge,-.16,4.62)
        f.panel(G,WALL,'Frame',L/2+edge,b,-.16,4.62)
        f.panel(G,WALL,'Frame',L/2-edge,L/2+edge,HEAD,4.62)
        for s in (-1,1):
            mid=L/2+s*4.49
            f.panel(G,WINDOW,'GlassDark',mid-.44,mid+.44,.59,4.18,.018,UV)
            line(f,'Alloy',mid-.037,mid+.037,.59,4.18,.08)
        for j in range(6):
            p=a+(b-a)*j/6; q=a+(b-a)*(j+1)/6
            for y,h in ((4.62,9.21),(9.21,13.81),(13.81,cap-.45)):
                f.panel(G,WALL,'Frame',p,q,y,h)
                f.panel(G,WINDOW,'GlassDark' if j in (0,5) else 'Glass',p+.052,q-.052,y+.08,h-.26,.025,UV)
                line(f,'Alloy',p,q,y+.95,y+1.021,.09)
            if j:
                f.bar(G,RIB,'StoneLight',p-.079,p+.079,4.38,cap-.35,.019,.34)
        for k in range(6):
            y=15.55+k*.31
            f.bar(G,FINE,'BlueTrim',a,b,y,y+.078,.23,.63)
        f.bar(G,RIB,'BlueTrim',a,b,4.28,4.64,.0,.42)
    else:runs=((0,L),)
    for x0,x1 in runs:
        n=max(1,round((x1-x0)/4.3)); step=(x1-x0)/n
        for j in range(n):
            a=x0+j*step; b=a+step
            for k,(lo,hi) in enumerate(((.2,4.62),(4.62,9.21),(9.21,13.81),(13.81,cap-.45))):
                if index==5 and j==1 and k==0:
                    shutter(f,a,b,.2,hi)
                    continue
                low=lo+(.82 if k<3 else 1.17)
                tall=(a==x0 and not west and n>3)
                if tall:low=lo+.32
                window_bay(f,a,b,lo,hi,.34 if not tall else .74,low,hi-.47,3 if not tall else 2,
                           shade=('Glass','GlassSmoke','GlassDark')[(j//3+k//2)%3])
                if tall:
                    f.bar(G,RIB,'StoneLight',a+.41,a+.63,lo,hi,0,.27)
            if j%2==0:
                for h in (8.82,13.41):
                    f.bar(G,FINE,'Steel',a+.17,b-.17,h,h+.091,0,.42)
        for y in (4.37,8.96,13.56):
            f.bar(G,RIB,'RoofBlue',x0,x1,y,y+.88,-.02,.079)
            line(f,'Alloy',x0,x1,y+.84,y+.91,.18,METAL)
        for j in range(n+1):
            width=.36 if j not in (0,n) else .54
            u=x0+width*.5+(x1-x0-width)*j/n
            f.bar(G,RIB,'Plaster',u-width*.5,u+width*.5,.18,cap-.20,-.068,.19)
    if west:
        # Narrow ceramic returns above the existing two-column canopy.
        for s in (-1,1):
            x=L/2+5.28*s
            f.bar(G,RIB,'StoneLight',x-.28,x+.28,.18,cap-.1,-.084,.31)
            for j in range(1,12):
                y=.43+j*1.41
                line(f,'Granite',x-.285,x+.285,y,y+.024,.323,METAL)


def south(f,index,cap):
    # Short dog-leg volume. Smaller repeated ribbon windows and attic vents.
    n=max(1,round(f.length/4.42)); step=f.length/n
    for j in range(n):
        a,b=j*step,(j+1)*step
        for level in range(3):
            z=.2+level*4.14
            if index==8 and level==0 and j==1:
                shutter(f,a,b,.2,4.34)
            elif index==10:
                f.panel(G,WALL,'StoneMid',a,b,z,z+4.14)
                f.bar(G,RIB,'Frame',a+.55,b-.55,z+.65,z+3.65,0,.07)
                for l in range(14):
                    h=z+.77+.20*l
                    line(f,'Alloy',a+.52,b-.52,h,h+.079,.15)
            else:
                window_bay(f,a,b,z,z+4.14,.31,z+1.05,z+3.65,3,shade='GlassSmoke' if j%3 else 'GlassDark')
        if j%2==1:
            f.bar(G,RIB,'StoneLight',a-.16,a+.16,.20,cap-.16,-.05,.15)
    f.panel(G,WALL,'Plaster',0,f.length,12.62,cap-.45)
    for z in (4.05,8.19,12.34):
        f.bar(G,RIB,'BlueTrim',0,f.length,z,z+.49,0,.088)
        line(f,'Alloy',0,f.length,z+.46,z+.55,.152,METAL)


def rooflights(name,cap):
    # Flush rooflights with a seam grid. Kept low so silhouettes agree with the hull.
    if name=='north':
        lights=[(x,z,4.6,13.8) for x in (449,466,483,500) for z in (174,188.7)]
    elif name=='middle':
        lights=[(x,119,4.6,9.55) for x in (442,454,466,478)]
    elif name=='south':
        lights=[(x,59,3.86,10.23) for x in (437,448,458)]
    else:return
    for x,z,w,d in lights:
        u,v=local((x,z))
        G.prism(ROOF,'Frame',(u,v,cap+.032),(d,w,.064))
        for j in range(4):
            for side in (-1,1):
                mid=u+(j-1.5)*d/4
                y=v+side*w*.25
                G.face(ROOF,'GlassDark',[(mid+s*(d/8-.061),y+t*(w/4-.060),cap+.073)
                                        for s,t in ((-1,-1),(1,-1),(1,1),(-1,1))],UV)
            G.prism(FLASHING,'Alloy',(u+(j-2)*d/4,v,cap+.09),(.051,w+.07,.057))


def model():
    for name,ids,cap in PARTS:
        r=[PLAN[i] for i in ids]
        for p,q,s in triangles(r):
            G.face(ROOF,'RoofZinc',[(*u,cap) for u in (p,q,s)])
        rooflights(name,cap)
        for i,j in pairs(ids):
            f=Face(PLAN[j],PLAN[i])  # CCW, outward normal is positive projection
            L=f.length
            if j!=(i+1)%len(PLAN):
                if name.startswith('link'):continue
                f.wall(G,WALL,'Plaster',8.22,cap-.45)
                if L>4.3:
                    for n in range(5):
                        z=cap-1.85+n*.165
                        line(f,'Steel',.63,L-.63,z,z+.070,.051)
            else:
                if i!=17:
                    f.wall(G,WALL,'Foundation',-.19,.20)
                else:
                    edge=HALF*L/(f.end[0]-f.start[0])
                    f.panel(G,WALL,'Foundation',0,L/2-edge,-.19,.20)
                    f.panel(G,WALL,'Foundation',L/2+edge,L,-.19,.20)
                if name=='north':north(f,i,cap)
                elif name=='middle':middle(f,i,cap)
                elif name=='south':south(f,i,cap)
                else: link(f,cap)
                if L>9:
                    x=.17
                    G.rod('Detail | 雨水立管','Steel',f.point(x,.21,.21),f.point(x,cap-.20,.21),.071,7)
                    for n in range(1,math.floor(cap/3)+1):
                        y=n*2.68
                        f.bar(G,METAL,'Alloy',x-.091,x+.091,y,y+.085,-.04,.277)
            f.bar(G,RIB,'StoneLight',0,L,cap-.46,cap,-.135,.197)
            f.bar(G,FLASHING,'Alloy',-.055,L+.055,cap-.087,cap+.033,-.155,.247)

    # Preserve the exact authored-exterior door convention. No baked leaf in the opening.
    portal(G,BUILDING,sign_sculptor(None),material='Frame',accent='BlueTrim')
    for side in (-1,1):
        for j in range(4):
            x=side*(2.68+j*.26)
            G.prism(METAL,'Alloy',(x,FRONT-.263,1.755),(.046,.112,2.07))
        for j in range(9):
            x=side*(1.47+j*.31)
            G.prism(METAL,'Steel',(x,FRONT-1.69,2.989),(.059,2.46,.066))


def remap(used):
    # Keep all import settings and the original GUID. No material or texture writer.
    path=ASSET.with_suffix('.fbx.meta')
    old=path.read_text('utf8')
    assert re.search(r'(?m)^guid: ([0-9a-f]{32})$',old)[1]==GUID
    left,rest=old.split('  externalObjects:\n',1)
    right=rest[rest.index('  materials:'):]
    mapping=''
    for n in sorted(used):
        text=(DEST/'Materials'/('FCX_'+n+'.mat.meta')).read_text('utf8')
        guid=re.search(r'(?m)^guid: ([0-9a-f]{32})$',text)[1]
        mapping+=('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n'
                  f'      name: FCX_{n}\n    second: {{fileID: 2100000, guid: {guid}, type: 2}}\n')
    write(path,left+'  externalObjects:\n'+mapping+right)


def export(scene,mats):
    stage=bpy.data.collections.new('Export')
    scene.collection.children.link(stage)
    root=bpy.data.objects.new(ASSET.stem,None)
    stage.objects.link(root)
    parts=[root]
    used=set(); counts={}
    for tag,key in (('Shell','Shell'),('Detail','Fittings')):
        faces=[f for name,items in G.parts.items() if name.startswith(tag+' | ') for f in items]
        o=G.object_for(key,faces,mats,stage)
        o.parent=root
        parts.append(o)
        used.update(f[0] for f in faces)
        counts[key]=len(o.data.loop_triangles)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in parts:obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(ASSET),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,object_types={'EMPTY','MESH'},
        mesh_smooth_type='OFF',bake_anim=False,use_mesh_modifiers=False,embed_textures=False,path_mode='STRIP')
    remap(used)
    for o in reversed(parts):bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.collections.remove(stage)
    return counts,len(used)


def main():
    assert 'guid: '+GUID in ASSET.with_suffix('.fbx.meta').read_text('utf8')
    publish()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.name='工业培训中心 · 翡翠湖'
    scene.unit_settings.system='METRIC'
    mats=blender_materials(DEST/'Textures')
    model()
    assert all(name.startswith(('Shell | ','Detail | ')) for name in G.parts)
    group=bpy.data.collections.new('工培中心 · way 330067535')
    scene.collection.children.link(group)
    for name,faces in sorted(G.parts.items()):
        G.object_for(name,faces,mats,group)
    group['Axes']='X = south, Y = east, Z = up. Game yaw 90 degrees.'
    group['Footprint']='© OpenStreetMap contributors, ODbL. Elevations and door inferred.'
    counts,used=export(scene,mats)
    print('FBX',ASSET.name,counts,'materials',used,'source parts',len(group.objects))
    write(HERE/'inventory.json',json.dumps(dict(asset=ASSET.name,guid=GUID,triangles=counts,
          materials=used,parts=list(sorted(G.parts))),indent=2,ensure_ascii=False))
    for screen in bpy.data.screens:
        for a in screen.areas:
            if a.type!='VIEW_3D':continue
            v=a.spaces.active
            v.shading.color_type='MATERIAL'
            v.clip_end=950
            v.region_3d.view_location=(0,-2,6)
            v.region_3d.view_distance=163
            v.region_3d.view_rotation=Vector((.42,-1,-.72)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Workshop.blend'),compress=True)

if __name__=='__main__':main()

