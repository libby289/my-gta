"""Four inset service windows for the existing FCX models. Run with Blender 5.3 in background."""
import bpy
import json
import math
import random
import sys
from pathlib import Path
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
import unity_assets as unity

tiles = json.loads((HERE / "tiles.json").read_text(encoding="utf8"))
rng = random.Random(325190009)
# Clear width measured between the returns of the ground-floor recess, before the fitting gap.
openings = {"Clinic":4.29228, "Post":4.71024, "Market":4.71024, "Books":3.984}
palette = ("wine","slate","blue","grape","jade","clay","lake","ochre","teal","milk")


def tile_uv(name):
    x,y,w,h=tiles[name]
    # Image data uses a top-left origin, FBX UVs start at the lower left.
    a,b=(x+1)/2048, 1-(y+h-1)/2048
    c,d=(x+w-1)/2048,1-(y+1)/2048
    return ((a,b),(c,b),(c,d),(a,d))


class Mesh:
    """Points are (across, depth into the wall, height) in metres. Faces look towards -Y."""
    def __init__(self):
        self.points, self.faces, self.uv = [],[],[]

    def face(self, key, *vertices):
        uv=tile_uv(key)
        first=len(self.points)
        self.points.extend(vertices)
        self.faces.append(tuple(range(first,first+len(vertices))))
        if len(vertices)==4:
            self.uv.extend(uv)
        else:
            self.uv.extend([((uv[0][0]+uv[2][0])*.5,(uv[0][1]+uv[2][1])*.5)]*len(vertices))

    def plate(self, key, x, d, y, w, h):
        a,b=x-w/2,x+w/2
        z,t=y-h/2,y+h/2
        self.face(key,(a,d,z),(b,d,z),(b,d,t),(a,d,t))

    def box(self, key, x, d, y, w, depth, h, print_key=None):
        assert min(w,depth,h)>0
        a,b=x-w/2,x+w/2
        z,t=y-h/2,y+h/2
        p,q=d-depth/2,d+depth/2
        front=((a,p,z),(b,p,z),(b,p,t),(a,p,t))
        back=((a,q,z),(b,q,z),(b,q,t),(a,q,t))
        self.face(print_key or key,*front)
        self.face(key,*reversed(back))
        for j in range(4):
            i=(j+1)%4
            self.face(key,front[i],front[j],back[j],back[i])

    def turned(self, x, d, y, profile, n=12):
        # Each tuple gives the ending elevation, outer radius and colour of this lathed course.
        rings=[]
        for z,r,key in profile:
            ring=[(x+r*math.cos(2*math.pi*j/n),d+r*math.sin(2*math.pi*j/n),y+z) for j in range(n)]
            if rings:
                lower=rings[-1]
                for j in range(n):
                    self.face(key,lower[j-1],lower[j],ring[j],ring[j-1])
            rings.append(ring)
        self.face(profile[0][2],*reversed(rings[0]))
        self.face(profile[-1][2],*rings[-1])

    def object(self, name, mat, parent):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.points,[],self.faces)
        uv=mesh.uv_layers.new(name="Service atlas")
        uv.data.foreach_set("uv",[v for xy in self.uv for v in xy])
        mesh.materials.append(mat)
        assert not mesh.validate(verbose=True)
        mesh.update()
        ob=bpy.data.objects.new(name,mesh)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent=parent
        return ob


def cabinet(body, cover, name, w):
    box=body.box
    # A folded outer frame with a return inside each jamb, a rebated kick and continuous drip.
    box("shade",0,.202,2.012,w,.014,2.26)
    box("back",0,.188,1.781,w-.078,.009,1.542)
    for side in (-1,1):
        x=side*(w/2-.031)
        box("ink",x,.111,2.012,.062,.178,2.26)
        box("aluminium",x,.019,2.012,.046,.010,2.26)
        box("bronze",x-side*.027,.018,2.012,.005,.007,2.25)
    box("ink",0,.108,.948,w-.125,.175,.132)
    box("aluminium",0,.109,.887,w-.123,.181,.025)
    box("bronze",0,.016,1.004,w-.094,.012,.011)
    box("maple",0,.123,1.019,w-.135,.122,.020)
    for s in (-1,1):
        for j in range(13):
            box("aluminium",s*(w/2-.155-j*.036),.019,.951,.016,.005,.049)

    # Mullions run only between the raised sill and the illuminated transom.
    box("ink",0,.088,1.803,.044,.131,1.577)
    box("aluminium",0,.018,1.803,.023,.011,1.577)
    box("ink",0,.108,2.867,w-.12,.174,.564)
    box("bronze",0,.019,2.879,w-.153,.019,.514)
    box("shade",0,.014,2.879,w-.177,.013,.493)
    body.plate(name,0,.006,2.879,w-.19,.478)
    for s in (-1,1):
        for y in (2.669,3.089):
            box("bronze",s*(w/2-.124),.005,y,.012,.004,.012)
        box("aluminium",s*w*.25,.103,2.565,w*.5-.094,.165,.048)
        box("lamp",s*w*.25,.067,2.535,w*.5-.235,.032,.012)
        # A very small transparent area, with no double-sided faces or back layer.
        cover.plate("ice",s*(w/4-.020),.039,1.781,w/2-.088,1.523)


def shelf(g,x,y,width,tag=None):
    g.box("oak",x,.124,y,width,.136,.041)
    g.box("edge",x,.055,y+.009,width,.008,.012)
    g.box("bronze",x,.054,y-.013,width,.009,.008)
    if tag:
        g.box("ink",x,.051,y-.002,.267,.011,.095)
        g.plate(tag,x,.044,y-.002,.256,.085)


def framed(g,img,x,y,w,h):
    g.box("ink",x,.169,y,w+.04,.025,h+.04)
    g.box("bronze",x,.153,y,w+.023,.012,h+.023)
    g.box("cream",x,.145,y,w+.008,.01,h+.008,img)


def plant(g,x,floor,scale=1):
    g.turned(x,.113,floor,[(0,.041*scale,"clay"),(.102*scale,.056*scale,"clay"),
                           (.117*scale,.058*scale,"edge"),(.121*scale,.053*scale,"shade")])
    for j in range(13):
        a=(j+1)*2.4
        dx=math.cos(a)*.106*scale
        dy=math.sin(a)*.049*scale
        h=(.13+rng.random()*.22)*scale
        z=floor+.12*scale
        # Folded narrow leaves, each with a lighter side.
        v=(x,.113,z)
        tip=(x+dx,.113+dy,z+h)
        l=(x+dx*.52-.019*scale,.103+dy*.5,z+h*.68)
        m=(x+dx*.52,.113+dy*.5,z+h*.72)
        r=(x+dx*.52+.019*scale,.103+dy*.5,z+h*.68)
        for key,points in (("leaf",(v,m,tip,l)),("stem",(v,r,tip,m))):
            g.face(key,*points)
            g.face(key,*reversed(points))


def clinic(g):
    # A health education window, with privacy slats behind the pamphlet racks.
    for side in (-1,1):
        for j in range(19):
            y=1.062+.078*j
            g.box("slate" if j%2==0 else "lake",1.043*side,.177,y,1.983,.009,.069)
            g.box("ice",1.043*side,.168,y+.029,1.983,.012,.007)
    for i,(x,key) in enumerate([(-1.51,"walk"),(-.603,"rest"),(.625,"water")]):
        framed(g,key,x,1.971,.655,.894)
    # Warm timber and a planted end break up the blue louvres.
    for k in range(7):
        g.box("oak",1.239+k*.114,.147,1.792,.072,.047,1.479)
    for side in (-1,1):
        shelf(g,side*1.033,1.174,1.914,"tag4" if side<0 else None)
    for i,x in enumerate((-1.69,-1.45,-1.21,-.97,-.73,.33,.58,.83)):
        key=("walk","rest","water")[i%3]
        g.box("milk",x,.111,1.331,.169,.041,.252,key)
        g.box("aluminium",x,.081,1.248,.176,.012,.070)
        g.box("lake",x,.073,1.281,.18,.006,.010)
    plant(g,1.47,1.195)
    plant(g,1.726,1.195,.83)


def post(g):
    # Stamped pigeonholes with recessed letter slots, enamel label holders and brass escutcheons.
    g.box("shade",-1.162,.157,1.953,2.078,.044,1.014)
    for j in range(3):
        for i in range(5):
            x=-1.98+i*.408
            y=1.619+j*.331
            g.box("mail" if (i+j)%3 else "moss",x,.122,y,.399,.046,.322)
            g.box("ink",x,.094,y+.061,.303,.014,.034)
            g.box("bronze",x,.086,y+.089,.321,.019,.017)
            g.box("bronze",x-.063,.091,y-.061,.148,.019,.057)
            g.box("linen",x-.063,.079,y-.061,.133,.009,.039)
            g.box("bronze",x+.12,.092,y-.061,.03,.024,.03)
            g.box("shade",x+.12,.078,y-.062,.004,.007,.016)
            if (i*2+j*3)%7==0:
                g.box("milk",x,.071,y+.037,.18,.014,.053)
    shelf(g,-1.161,1.42,2.129,"tag3")
    framed(g,"card",.664,1.987,.666,.907)
    for j in range(2):
        framed(g,"view"+str(j),1.694,1.74+j*.474,.767,.397)
    shelf(g,1.162,1.42,2.127,"tag7")
    for x in (-1.946,-1.422,-.963,-.554,.488,.939,1.421,1.89):
        h=rng.uniform(.156,.261)
        w=rng.uniform(.277,.383)
        g.box("kraft",x,.119,1.029+h/2,w,.123,h)
        g.box("tape",x-.077,.055,1.029+h/2,.043,.011,h)
        g.box("milk",x+.053,.053,1.029+h*.58,.102,.012,.07)
        for i in range(3):
            g.box("slate",x+.045,.046,1.029+h*.56+i*.009,.067-i*.009,.002,.004)


def bottles(g,center,floor,number,step,tall=False):
    for j in range(number):
        x=center+(j-(number-1)*.5)*step
        key=("lake","jade","teal","blue")[(j//3)%4] if tall else ("grape","ochre","clay")[(j//3)%3]
        shoulder="ice" if tall else "cream"
        g.turned(x,.117,floor,[
            (0,.036,shoulder),(.019,.046,shoulder),(.049,.046,shoulder),
            (.152,.046,key),(.178,.046,shoulder),(.204,.024,shoulder),
            (.213,.023,shoulder),(.238,.023,key)],n=9)
        g.box("cream",x,.073,floor+.105,.039,.009,.042)


def market(g):
    for s in (-1,1):
        for i in range(7):
            g.box("oak",s*(.197+i*.321),.179,1.783,.304,.012,1.496)
    # A bottle run, pump bottles and neat folded paper packages.
    for j in range(4):
        y=1.055+j*.36
        shelf(g,-1.16,y,2.12,("tag2" if j==1 else "tag0" if j==3 else None))
        if j<2:
            bottles(g,-1.163,y+.021,17,.116,j==1)
        elif j==2:
            for i in range(11):
                x=-2.05+i*.178
                g.box("milk",x,.125,y+.145,.143,.105,.245)
                g.box(("teal","ochre","grape","clay")[i//3],x,.071,y+.142,.143,.012,.128)
                g.box("cream",x,.063,y+.137,.082,.009,.021)
                g.box("lake",x,.124,y+.275,.053,.044,.017)
        else:
            for i in range(14):
                x=-2.075+i*.14
                key=("ice","milk","teal","grape")[(i//4)%4]
                g.turned(x,.115,y+.021,[(0,.046,key),(.134,.05,key),(.177,.025,key),
                                         (.198,.019,"milk"),(.22,.017,"slate")],9)
                g.box("milk",x,.064,y+.113,.059,.007,.061)
                g.box("ink",x+.016,.115,y+.244,.059,.023,.015)
    framed(g,"fruit",.668,2.05,.558,.763)
    for i in range(2):
        yy=1.76+i*.399
        shelf(g,1.673,yy,1.062,"tag1" if i==0 else None)
        for j in range(6):
            key=palette[(i*5+j)%len(palette)]
            x=1.266+j*.158
            g.box(key,x,.119,yy+.156,.133,.085,.268)
            g.box("milk",x,.074,yy+.191,.095,.01,.060)
            g.box("bronze",x,.072,yy+.06,.106,.012,.01)
    for row in range(2):
        y=1.061+row*.284
        shelf(g,1.164,y,2.131,"tag6" if row==1 else None)
        for i in range(3):
            x=.471+i*.701
            for n in range(2):
                g.box("maple",x,.07,y+.043+n*.047,.637,.029,.035)
            for side in (-1,1):
                g.box("oak",x+side*.313,.12,y+.089,.032,.135,.13)
            for k in range(5):
                cx=x+(k-2)*.112
                key=("peel","apple","red")[(i+row)%3]
                levels=[(.0,.012,key),(.016,.043,key),(.054,.053,key),(.088,.043,key),(.101,.015,key)]
                g.turned(cx,.128,y+.037+rng.uniform(0,.012),levels,9)
                if k!=4:
                    g.turned(cx+.056,.123,y+.114,levels,9)
                    g.box("moss",cx+.061,.122,y+.223,.01,.012,.022)


def spines(g, x, floor, count):
    for i in range(count):
        w=rng.uniform(.031,.064)
        h=rng.uniform(.19,.288)
        a=x+w/2
        g.box(rng.choice(palette),a,.124,floor+h/2,w,.112,h)
        g.box("edge",a,.066,floor+h*.84,w*.91,.006,.008)
        if i%3:
            g.box("cream",a,.066,floor+h*.31,w*.59,.006,.032)
        x+=w+.004


def books(g):
    for j in range(3):
        floor=1.049+j*.421
        shelf(g,-.959,floor,1.751,"tag5" if j==1 else None)
        if j==0:
            spines(g,-1.79,floor+.021,14)
            for i in range(5):
                g.box("linen",- .72,.118,floor+.048+i*.048,.294,.126,.041)
                g.box(palette[2*i],-.72,.118,floor+.07+i*.048,.308,.139,.008)
            spines(g,-.503,floor+.021,6)
        else:
            for i in range(4):
                x=-1.586+i*.411
                g.box("milk",x,.12,floor+.178,.215,.069,.312,"cover"+str((j-1)*4+i))
                g.box("bronze",x,.08,floor+.056,.231,.013,.022)
    framed(g,"read",.598,1.984,.639,.873)
    framed(g,"view1",1.432,2.208,.66,.342)
    shelf(g,1.44,1.579,.784)
    spines(g,1.09,1.60,11)
    shelf(g,.961,1.09,1.736)
    plant(g,.363,1.111,.9)
    for i in range(4):
        x=.738+i*.276
        g.box("cream",x,.126,1.272,.221,.088,.322,"cover"+str((i*3+1)%8))


def materials():
    colour = bpy.data.materials.new("ServiceJoinery")
    colour.use_nodes = True
    tree=colour.node_tree
    shader=tree.nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value=.51
    for i,(slot,asset) in enumerate([("Base Color","ServiceEnamel"),("Emission Color","ServiceLight")]):
        tex = tree.nodes.new("ShaderNodeTexImage")
        tex.image=bpy.data.images.load(str(unity.SERVICES/(asset+".png")))
        tex.image.pack()
        tex.location=(-575,315-i*380)
        tree.links.new(tex.outputs["Color"],shader.inputs[slot])
    shader.inputs["Emission Strength"].default_value=.8
    glass = bpy.data.materials.new("ServiceCover")
    glass.use_nodes=True
    glass.diffuse_color=(.25,.47,.51,.075)
    surface=glass.node_tree.nodes.get("Principled BSDF")
    surface.inputs["Base Color"].default_value=(.25,.47,.51,1)
    surface.inputs["Roughness"].default_value=.26
    surface.inputs["Alpha"].default_value=.075
    return colour,glass


def main():
    if not bpy.app.background:
        raise RuntimeError("Run this script in a separate Blender background process.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    opaque,glass=materials()
    for i,(name,draw) in enumerate([("Clinic",clinic),("Post",post),("Market",market),("Books",books)]):
        body,cover=Mesh(),Mesh()
        cabinet(body,cover,name,openings[name]-.066)
        draw(body)
        root=bpy.data.objects.new(name,None)
        bpy.context.scene.collection.objects.link(root)
        solid=body.object(name+"_Joinery",opaque,root)
        pane=cover.object(name+"_Glass",glass,root)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in (root,solid,pane):
            obj.select_set(True)
        bpy.context.view_layer.objects.active=root
        solid.data.calc_loop_triangles()
        print(name,len(solid.data.loop_triangles),"opaque triangles")
        # Same preserved root and conversion as the host FCX files.
        bpy.ops.export_scene.fbx(filepath=str(unity.SERVICES/(name+".fbx")),
            use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
            object_types={'EMPTY','MESH'},mesh_smooth_type='OFF',bake_anim=False,add_leaf_bones=False,
            use_mesh_modifiers=False,embed_textures=False,path_mode='STRIP')
        root.location=((i-1.5)*5,0,0)
    unity.main()
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                v=area.spaces.active
                v.region_3d.view_location=(0,0,1.97)
                v.region_3d.view_distance=15
                v.region_3d.view_rotation=Vector((0,1,-.03)).to_track_quat('-Z','Y')
                v.shading.type='SOLID'
                v.shading.color_type='TEXTURE'
                v.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"ServiceWindows.blend"),compress=True)


if __name__ == "__main__":
    main()
