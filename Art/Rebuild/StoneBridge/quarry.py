"""Survey-scale stones and a shared, hand-designed colour / tangent-normal atlas.
Requires Pillow, NumPy and Shapely 2.1+ in the system Python. No photographs are sampled.
"""
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from shapely import get_parts, voronoi_polygons
from shapely.geometry import Polygon, MultiPoint
from shapely.geometry.polygon import orient
from bridge_profile import OUT, TILES, HARDWARE, perimeter, elev_uv, WATER, FOOT, deck

RNG=np.random.default_rng(324985481)
COLOURS={'flag':'AEB5AF','border':'798681','white':'DFE0D9','relief':'D8DBD5',
         'arch':'697675','soffit':'818881','charcoal':'485855','marble':'ECEBE3',
         'grey':'949D9C','ochre':'B6A896','sage':'89988D','wet':'596A64',**HARDWARE}


def rgb(code):
    return np.array(list(bytes.fromhex(code)),dtype=np.float32)


def field(w,h,n,stretch=1):
    values=RNG.standard_normal((max(2,int(h/n/stretch)),max(2,int(w/n))),dtype=np.float32)
    return np.array(Image.fromarray(values).resize((w,h),Image.Resampling.BICUBIC))


def rocks(side):
    # Staggered seeds, gently distorted joints and chamfered corners. Clip to the true extrados.
    rng=random.Random(557+side)
    wall=Polygon(perimeter())
    assert wall.is_valid
    points=[]
    for row in range(17):
        z=-1.6+row*.36
        x=-31+rng.uniform(0,.5)
        while x<31:
            points.append((x,z+rng.uniform(-.125,.125)))
            x+=rng.uniform(.315,.67)
    cells=voronoi_polygons(MultiPoint(points))
    output=[]
    for c in sorted(cells.geoms,key=lambda g:g.bounds):
        for p in get_parts(c.intersection(wall)):
            if p.area<.014: continue
            for q in get_parts(p.buffer(-.021,join_style='mitre',mitre_limit=1.6)):
                if q.area<.007: continue
                shape=q.buffer(.010,quad_segs=1).simplify(.012,preserve_topology=True)
                if not wall.buffer(.001).covers(shape):
                    shape=q
                if shape.area<.009 or shape.minimum_clearance<.0015: continue
                ring=list(orient(shape,1).exterior.coords)[:-1]
                z=q.centroid.y
                mat='wet' if z<WATER+rng.uniform(-.03,.17) else rng.choices(
                    ['grey','ochre','sage','soffit','arch'],[34,13,21,22,10])[0]
                output.append([mat,rng.uniform(.0,1.),[[round(x,5),round(y,5)] for x,y in ring]])
    return output


def panel(h,w):
    # Two inset fields per bay. A simple clipped corner motif, undercut from the top rail.
    im=Image.new('L',(w,h),0)
    p=ImageDraw.Draw(im)
    for k,tone in [(20,95),(31,175),(41,60),(56,80),(64,22)]:
        r=30
        x,y=k,int(k*1.46)
        u,v=w-1-x,h-1-y
        p.polygon([(x+r,y),(u-r,y),(u,y+r),(u,v-r),(u-r,v),(x+r,v),(x,v-r),(x,y+r)],tone)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(2.6)),dtype=np.float32)/255


def texture(name,w,h):
    y,x=np.mgrid[0:h,0:w].astype(np.float32)
    big=field(w,h,85)
    mid=field(w,h,19)
    grain=field(w,h,1)
    sand=field(w,h,3)
    veins=np.exp(-abs(field(w,h,54)+.14*mid+.052*sand)*11)
    flecks=(sand+.65*grain>2.55).astype(np.float32)
    albedo=rgb(COLOURS[name])
    if name in HARDWARE:
        d=2*mid+grain+1.4*big
        if name=='amber': d+=12*np.sin(y/h*np.pi)
        if name=='rope': d+=14*np.sin((x+y)*.92)
        return albedo+d[...,None],grain*.006
    pale=name in ('white','marble','relief')
    heavy=name in ('arch','grey','sage','soffit','ochre','wet')
    tone=(5.6*big+5*mid+4.2*sand+5.5*grain+6*veins-24*flecks)
    height=(.22*mid+.12*sand+.074*grain-.125*flecks+.24*veins)
    if pale:
        tone*=.53
        tone+=2.5*field(w,h,7,8)
        height*=.47
    if heavy:
        tone*=1.41
        tone+=5.5*field(w,h,8,1.55)
        height+=.25*field(w,h,13)
    if name=='relief':
        shape=panel(h,w)
        tone+=shape*18-10*(shape<.12)
        height+=shape*4.5
        tone-=26*np.exp(-(h-y)/56)
    if name in ('flag','border'):
        # Edge tooling and directional chisel strokes. Recessed joints remain level for the player.
        d=np.minimum(np.minimum(x,w-1-x)*1.13,np.minimum(y,h-1-y))
        rim=np.clip((11-d)/10,0,1)
        tone-=rim*41
        height-=rim*1.30
        tone+=3*np.sin(.43*y+.03*mid)
        if name=='border':
            groove=np.minimum(abs(y-148),abs(y-345))
            mask=np.clip((6-groove)/4,0,1)
            tone-=mask*48
            height-=mask*1.2
    if name in ('arch','soffit'):
        stroke=np.sin(x*.8+.18*field(w,h,17))
        height+=.04*stroke
        tone+=stroke*3
    return albedo+tone[...,None]+(big*.5+mid*.4)[...,None]*np.array([3.,.1,-3.5]),height


def paint_wall(name,layout,w,h):
    # Same random stones as the near geometry, so the distant masonry keeps its joints.
    k=3
    canvas=Image.new('RGB',(w*k,h*k),(142,148,142))
    pen=ImageDraw.Draw(canvas)
    for mat,r,ring in layout:
        colour=tuple(np.clip(rgb(COLOURS[mat])+(2*r-1)*9,0,255).astype(int))
        points=[(u*(w*k-1),(1-v)*(h*k-1)) for u,v in [elev_uv(*p) for p in ring]]
        pen.polygon(points,colour)
        pen.line(points+[points[0]],(103,110,104),width=1)
    base=np.array(canvas.resize((w,h),Image.Resampling.LANCZOS),dtype=np.float32)
    level=(np.arange(h,0,-1)[:,None])/h*(3.608-FOOT)+FOOT
    wash=np.clip((WATER+.17-level+field(w,h,6)*.038)*4,0,1)
    tint=(4*field(w,h,1)+5*field(w,h,12)-wash*37-19*np.exp(-abs(level-WATER)*14))
    return base+tint[...,None],tint*.01


def generate():
    data={key:rocks(i) for i,key in enumerate(['south','north'])}
    atlas=np.ones((2048,2048,3),dtype=np.uint8)*145
    normals=np.zeros_like(atlas)
    normals[:]=[128,128,255]
    for name,(x,y,w,h) in TILES.items():
        colour,height=paint_wall(name,data[name],w,h) if name in data else texture(name,w,h)
        dy,dx=np.gradient(height)
        normal=np.stack([-dx,dy,np.ones_like(dx)],axis=-1)
        normal=127.5+normal/np.linalg.norm(normal,axis=-1,keepdims=True)*127.5
        for target,src in [(atlas,colour),(normals,normal)]:
            target[y-9:y+h+9,x-9:x+w+9]=np.pad(np.clip(np.rint(src),0,255).astype(np.uint8),
                                                ((9,9),(9,9),(0,0)),mode='edge')
    for image,slot in [(atlas,'StoneBridge_Albedo'),(normals,'StoneBridge_Normal')]:
        Image.fromarray(image).save(OUT/(slot+'.png'),compress_level=7)
    print('Clipped rubble courses',[(k,len(v)) for k,v in data.items()],flush=True)
    return data
