"""Rebuild the walk-in neighbourhoods at survey scale. See DORM13.md for --dorm13-only."""
import sys, re, json, math
from pathlib import Path
import bpy
sys.dont_write_bytecode = True
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE),str(HERE.parent/'Architecture')]
from residence import Court
import dorm13
import build_exteriors as arch
from mathutils import Vector
from facade_designs import perimeter, ground_bays, hip, downpipes, unit

# Signature, Gym and Workshop own both their authoring collections and their FBXs.
INDEPENDENT = frozenset({'library', 'science', 'sport', 'innovation'})


def residence_east(b, g, court, trim, wall):
    """Deep east stair core with a covered through-route at ground level."""
    x1, x2, x3 = court.core, court.inner, court.outer
    mid = court.span * .5
    top = b.height - .78
    head = 3.45
    # One path runs all the way through both volumes. Supported side walls
    # coincide with the collision returns in CampusArchitecture.
    blocks = ((x2, x3, 10.8), (x1, x2, 7.6))
    for i, (a, z, extent) in enumerate(blocks):
        width = z - a
        cen = (z + a) * .5
        for sign in (-1, 1):
            g.prism('Shell | covered passage', 'StoneLight',
                    (cen, mid + sign * (extent + 3.2) * .5, head * .5),
                    (width, extent - 3.2, head))
            g.prism('Shell | passage plinth', 'Foundation', (cen, mid + sign * 3.18, .22),
                    (width + .035, .13, .44))
            g.prism('Detail | passage rail', 'Alloy', (cen, mid + sign * 3.105, .97),
                    (width - .13, .054, .064))
        g.prism('Shell | covered soffit', 'Ivory', (cen, mid, head + .065), (width, 6.43, .13))
        for n in (-1, 1):
            g.prism('Detail | passage ceiling light', 'Glow', (cen + n * width * .25, mid, head - .015),
                    (.25, 1.55, .048))
        g.prism('Shell | roof deck', 'RoofMuted', (cen, mid, top + .06), (width + .22, extent * 2 + .16, .27))
        for side, face in enumerate(perimeter(a, z, mid - extent, mid + extent)):
            if side in (0, 2) and i == 0: continue
            if side == 1 and i == 1: continue
            if side == 3 and i == 0:
                for start in (0, extent + 7.6):
                    face.panel(g, 'Shell | core returns', wall, start, start + extent - 7.6, head, top)
                continue
            bays = max(2, round(face.length / 3.65))
            pitch = face.length / bays
            for level in range(5):
                lo = head + level * (top - head) / 5
                hi = head + (level + 1) * (top - head) / 5
                face.bar(g, 'Shell | cross gallery fascia', trim, 0, face.length, hi - .19, hi, -.01, .28)
                for j in range(bays):
                    x = j * pitch
                    face.opening(g, wall, x, x + pitch, lo, hi - .19, x + .34, x + pitch - .34,
                                 lo + .67, hi - .43, depth=.15,
                                 glass='GlassMid' if (j + 2 * level) % 7 == 0 else 'GlassDark', divisions=3)
                    face.bar(g, 'Shell | core fins', 'StoneLight', x, x + .16, lo, hi - .19, -.07, .35)
    for x in (x1 - .12, x3 + .12):
        g.prism('Shell | court header', trim, (x, mid, 3.57), (.36, 7.48, .53), .05)
        for sign in (-1, 1):
            g.prism('Shell | court pier', 'StoneLight', (x, mid + sign * 3.46, 1.70), (.32, .5, 3.4))
            g.prism('Detail | court entry strips', 'Alloy', (x, mid + sign * 3.46, .56), (.34, .52, .10))
    # Ridge, ventilation stacks and intake caps are separate groups for editing.
    g.prism('Shell | stair crown', wall, ((x1+x2)/2, mid, top+.78), (5.3, 5.2, 1.38), .09)
    g.prism('Shell | crown coping', 'StoneLight', ((x1+x2)/2, mid, top+1.55), (5.65, 5.44, .2))
    for sign in (-1,1):
        g.prism('Detail | ventilation', 'Alloy', (x3-2.2, mid+sign*6.1, top+.53), (1.6,1.2,.87))
        g.prism('Detail | intake cap', 'Frame', (x3-2.2, mid+sign*6.1, top+1), (1.86,1.39,.12))

def residence_court(b, g):
    """North wing, glazed stair connection and end screens. Keep the main entry in the south wing."""
    idx=ord(b.id[-1])-96
    court=Court(b.id,b.width,b.depth)
    span=court.span
    side=1 if idx==13 else -1
    half=b.width/2
    cx=court.link
    wall='SandPlaster' if idx%4 in (1,2) else 'Ivory'
    trim=['DormBrick','DormSand','DormGray','DormSage'][idx%4]
    top=b.height-.78
    # Long residential frontages have continuous sunshades. Return faces have punched openings.
    for i,f in enumerate(perimeter(-half,half,span-b.depth/2,span+b.depth/2)):
        ground_bays(g,f,.58,3.25,wall,glass='GlassDark',pitch=4.15)
        n=round(f.length/(3.85 if i%2==0 else 4.85))
        bay=f.length/n
        for level in range(5):
            lo=3.25+level*(top-3.25)/5; hi=3.25+(level+1)*(top-3.25)/5
            f.bar(g,'Shell | northern balcony slabs',wall,-.12,f.length+.12,lo,lo+.21,-.15,.79 if i%2==0 else .15)
            if i%2==0:
                f.bar(g,'Shell | shade fascia',trim,0,f.length,hi-.30,hi,.53,.72)
                f.bar(g,'Shell | parapet','StoneLight',0,f.length,lo+.17,lo+.73,.54,.71)
                f.bar(g,'Detail | metal handrail','Frame',0,f.length,lo+1.15,lo+1.22,.61,.67)
            for j in range(n):
                a=j*bay
                f.opening(g,wall,a,a+bay,lo+.19,hi,a+.53,a+bay-.46,lo+.82,hi-.46,
                          depth=.17,glass='GlassMid' if (level+2*j+idx)%5==0 else 'GlassDark',divisions=2)
                if i%2==0:
                    f.bar(g,'Shell | dividing fins',wall,a,a+.22,lo+.20,hi-.25,-.04,.73)
                    for k in range(1,5):
                        x=a+bay*k/5
                        f.bar(g,'Detail | rail balusters','Frame',x-.019,x+.019,lo+.7,lo+1.18,.59,.65)
                    if (level*3+j+idx)%6==1:unit(f,g,a+.4,lo+.33)
        f.bar(g,'Shell | northern cornices','StoneLight',-.18,f.length+.18,top-.16,top+.06,-.13,.83 if i%2==0 else .17)
        if i%2==0:downpipes(g,f,top,(.33,-.33))
    hip(g,-half-.3,half+.3,span-b.depth/2-.48,span+b.depth/2+.48,top+.07,1.5,'RoofMuted')
    if court.closed:
        residence_east(b,g,court,trim,wall)
    offset = court.link_width * .5
    bay = court.gap / 5
    for i,f in enumerate(perimeter(cx-offset,cx+offset,b.depth/2,span-b.depth/2)):
        if i%2==0: continue
        for j in range(5):
            a=j*bay
            for k in range(6):
                lo=k*top/6
                f.opening(g,wall if j!=2 else trim,a,a+bay,lo,lo+top/6,a+.55,a+bay-.6,lo+.65,lo+top/6-.28,depth=.22,glass='GlassMid',divisions=3)
            f.bar(g,'Shell | stair shaft fins',wall,a,a+.26,.08,top,-.14,.36)
    g.prism('Shell | cross-wing cap','RoofMuted',(cx,span/2,top+.04),(court.link_width+.52,court.gap+.12,.36))
    g.prism('Shell | lift overrun',wall,(cx,span/2,top+.94),(5.8,6,1.82),.11)
    g.prism('Shell | top coping','StoneLight',(cx,span/2,top+1.88),(6.24,6.43,.23))
    # Vertical pale end panels and ochre joints on both open ends of the courtyard.
    for z in (0,span):
        x=-side*(half+.16)
        for edge in (-1,1):
            g.prism('Shell | end return',wall,(x,z+edge*(b.depth/2-.27),top*.5),(.48,.68,top))
        for k in range(6):
            g.prism('Detail | end course',trim,(x,z,(k+1)*top/6-.18),(.38,b.depth,.19))


def main():
    buildings = [b for b in arch.read_layout() if b.id not in INDEPENDENT]
    if '--dorm13-only' in sys.argv:
        if '--courts-only' in sys.argv or '--services-only' in sys.argv:
            raise ValueError('--dorm13-only cannot be combined with other partial rebuilds')
        building = next(b for b in buildings if b.id == dorm13.KEY)
        dorm13.update_only(HERE / 'CampusBlocks.blend', building, arch)
        return

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    scene.name='翡翠湖 | 校园街坊 · 1 m'
    partial = '--courts-only' in sys.argv or '--services-only' in sys.argv
    services = {'east-cafe','west-cafe','north','training','cafe-five'}
    if not partial:arch.textures(arch.DEST/'Textures')
    materials=arch.blender_materials(arch.DEST/'Textures')
    if not partial:arch.unity_surfaces(arch.PROJECT,arch.DEST)
    sign=arch.sign_sculptor(None)
    positions={k:(float(x.strip('f')),float(z.strip('f'))) for k,x,z in re.findall(r'new CampusBuilding\("([^"]+)", "[^"]+", "[^"]+", ([-.\df]+), ([-.\df]+),',arch.LAYOUT.read_text('utf8'))}
    groups={}
    stats={}
    if partial:previous=json.loads((HERE/'blocks.json').read_text('utf8'))
    for b in buildings:
        if b.kind not in groups:groups[b.kind]=arch.new_collection(scene.collection,b.kind)
        if b.id == dorm13.KEY:
            dorm13.add_material(materials)
            g = dorm13.model(b, sign)
        else:
            g = arch.make_building(b,sign)
        if b.kind=='Lecture':
            # Shaded classroom galleries, banded fascias and a lightweight entrance hood.
            for end in (-1,1):
                x=(b.width/2-2.65)*end
                for k in range(3):
                    g.prism('Shell | white fins','Ivory',(x+(k-1)*.93,b.front-.35,b.height*.51),(.16,.72,b.height-.99))
            for y in (3.48,6.69,9.89,13.11):
                g.prism('Shell | sun shelf','StoneLight',(0,b.front-.30,y),(b.width+.38,.74,.14))
            for side in (-1,1):
                g.prism('Shell | entry drum','Ivory',(side*5,b.front-1.52,1.89),(.40,.41,3.78),.06)
            g.prism('Shell | portico','StoneLight',(0,b.front-.99,3.85),(10.97,2.40,.21),.07)
        if b.kind=='Residence' and b.id != dorm13.KEY:
            residence_court(b,g)
            # Parapet screens over stair and lift cores. Alternate wing on each row.
            side=(-1)**ord(b.id[-1]); x=side*b.width*.32
            g.prism('Shell | stairwell','Ivory',(x,0,b.height+.57),(5,4,2.42),.12)
            for k in range(5):g.prism('Detail | vent','Frame',(x,-2.04,b.height+.19+k*.19),(3.7,.12,.075))
            g.prism('Shell | cap','StoneLight',(x,0,b.height+1.81),(5.48,4.38,.22))
        group=arch.author_building(scene,groups[b.kind],b,g,materials,(*positions[b.id],0))
        next(o for o in group.objects if o.type=='EMPTY').rotation_euler.z=-math.radians(b.yaw)
        if partial and not (('--courts-only' in sys.argv and b.kind=='Residence') or ('--services-only' in sys.argv and b.id in services)):
            counts=previous[b.id]['triangles']
        else:
            counts,_=arch.export_building(scene,b,g,materials)
        stats[b.id]={'center':positions[b.id],'dimensions':[b.width,b.depth,b.height],'triangles':counts}
        if b.kind=='Residence':
            court=Court(b.id,b.width,b.depth)
            stats[b.id]['court']={'northOffset':court.span,'linkX':court.link,'gap':court.gap,
                                   'eastPassageWidth':6.4 if court.closed else None}
        print('MODEL',b.id,sum(counts.values()),flush=True)
    (HERE/'blocks.json').write_text(json.dumps(stats,indent=2)+'\n','utf8')
    bpy.data.orphans_purge(do_recursive=True)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            v=area.spaces.active;v.clip_end=3500;v.shading.color_type='MATERIAL';v.region_3d.view_location=(165,0,9);v.region_3d.view_distance=316;v.region_3d.view_rotation=Vector((.41,1,-.7)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'CampusBlocks.blend'),compress=True)


if __name__ == '__main__':
    main()
