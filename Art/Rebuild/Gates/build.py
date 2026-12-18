"""Build the other entrances only. Does not invoke the Danxia main gate generator."""
from pathlib import Path
import math,sys
import bpy
from mathutils import Matrix
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from gate_mesh import Gate, HERE, palette
from fittings import ball, barrier, booth, granite, hedge, lamp, planter, sliding, wicket
from south import south


def north_two():
    g=Gate('NorthTwo')
    g.slab('Road',[(-4.23,-5.45),(4.23,-5.45),(4.23,.1),(3.72,4.1),(-3.72,4.1),(-4.23,.1)],-.018,.076)
    g.taper('Road',(-3.72,4.1),(3.72,4.1),(2.64,8.65),(-2.64,8.65),.076,.042)
    g.taper('Road',(-4.23,-7.78),(4.23,-7.78),(4.23,-5.45),(-4.23,-5.45),.042,.076)
    g.group='02 Split granite posts'
    for s in (-1,1):
        x=s*4.28
        granite(g,x,0,.59,.64,2.38,'Ashlar')
        for z in (.63,2.08): g.box('Basalt',x,0,z,.631,.68,.092,.018)
        g.box('Grey',x,0,2.50,.684,.711,.113,.027)
        for z in (.28,1.55,2.06):g.box('Iron',s*3.992,-.13,z,.194,.19,.137,.012)
        for i in range(5):
            g.tree(s*(5.9+.29*math.sin(i*3+s)),2.76+i*6.82,8.91+1.8*math.cos(i*4.11+s))
        hedge(g,s*4.39,6.4,1.22,8.6,.7)
    g.group='03 Closed four-leaf iron gate'
    for i,(a,b) in enumerate([(-4,-2.45),(-2.4,-.025),(.025,2.4),(2.45,4)]):
        wicket(g,a,b,0,2.55 if i in (1,2) else 2.41,.035)
        if i!=1:g.bar('Iron',(a,-.04,.34 if i>1 else 1.4),(b,-.04,1.4 if i>1 else .34),.041,.043)
    for x in (-2.44,0,2.44):
        g.box('Iron',x,0,1.27,.09,.115,2.49)
        g.box('Alloy',x,-.073,1.08,.28,.052,.054)
        g.turn('Iron',x,-.107,[(.11,.018),(.86,.018)],8)
    for x in (-2.11,-1.16):g.box('Iron',x,-.062,1.03,.051,.049,1.90)
    for z in (.115,1.97):g.box('Iron',-1.635,-.062,z,.985,.055,.075)
    g.box('Grey',-1.23,-.082,1.03,.114,.076,.154)
    g.box('Flame',1.52,-.079,.59,.836,.054,.67,.013)
    g.letters('此门不通','Enamel',1.52,-.115,.637,.69,.147)
    g.box('Enamel',1.52,-.111,.415,.58,.008,.021)
    return g


def dormitory():
    g=Gate('Guangyulan')
    # The apron is oblique to Danxia Road; the lodge is well inside the property line.
    def edge(x):return -33.35+.51*x
    g.slab('Rose',[(-11,edge(-11)),(11,edge(11)),(11,4),(-11,4)],-.02,.069)
    g.slab('Road',[(-4.45,edge(-4.45)),(4.45,edge(4.45)),(4.45,8),(-4.45,8)],-.02,.079)
    g.taper('Road',(-4.45,8),(4.45,8),(3.86,10.6),(-3.86,10.6),.079,.019)
    # The painted box projects 5.15*(1+.51**2) metres past the kerb at fixed X.
    # Extend the asphalt across both the old sidewalk and the triangular grass gap.
    def edge_pair(distance):return [(x,edge(x)-distance) for x in (-11,11)]
    g.slab('Asphalt',edge_pair(6.84)+edge_pair(0)[::-1],-.018,.076)
    g.taper('Asphalt',*edge_pair(8.3),*edge_pair(6.84)[::-1],.019,.076)
    for x in (-4.51,4.51):g.box('Ashlar',x,(edge(x)+7.5)/2,.075,.14,7.5-edge(x),.025)
    # Diagonal cross-hatching is clipped at all four edges of the yellow box.
    def mark(a,b):
        def point(x,y):return x-y*.51,edge(x)+y,.085
        g.bar('Ochre',point(*a),point(*b),.107,.01)
    for y in (-5.15,-.22):mark((-8,y),(8,y))
    for x in (-8,8):mark((x,-5.15),(x,-.22))
    for k in range(-13,14,2):
        for s in (-1,1):
            a,b=max(-5.15,-8-k),min(-.22,8-k)
            if b>a:mark((s*(k+a),a),(s*(k+b),b))
    g.group='02 Stone returns and recessed gate pocket'
    granite(g,-9.09,.54,4.19,2.64,3.51)
    granite(g,-6.43,.51,.89,2.58,3.43)
    g.box('Grey',-7.01,.51,3.17,1.57,2.64,.655)
    g.box('Shadow',-7.24,-.815,1.41,1.51,.055,2.12)
    g.box('Basalt',-8.59,.54,3.655,5.46,2.93,.158,.021)
    hedge(g,-9.39,-1.71,3.66,1.4,.73)
    g.group='03 Gatehouse with a projecting granite brow'
    booth(g,8.39,.88,4.8,4.37,3.60,True)
    for x in (6.24,10.54):granite(g,x,-1.09,.52,1,3.85)
    g.box('Grey',8.39,-1.21,3.52,5.16,1.05,.76,.043)
    g.box('Basalt',8.39,-1.25,3.95,5.27,1.16,.13,.026)
    g.group='04 Folding grille and shaded pedestrian passage'
    sliding(g,-5.98,2.02,0,22,1.58)
    barrier(g,(5.52,-5.56),(5.52,2.91),4)
    # Small freestanding parasol beside the window, not a lintel over the road.
    g.turn('Alloy',5.87,-2.72,[(.08,.163),(.17,.163),(.21,.032),(2.61,.032)],10)
    g.turn('Shadow',5.87,-2.72,[(2.17,1.18),(2.27,1.18),(2.62,.13),(2.65,.04)],8)
    g.fixture('Parasol',5.87,-2.72,1.31,.136,.136,2.62)
    planter(g,7.12,-2.61)
    g.group='05 White approach rail and granite filters'
    for s in (-1,1):
        a,b=s*3.78,s*10.7
        barrier(g,(a,edge(a)+.51),(b,edge(b)+.51),4)
        lamp(g,6.22*s,-16.4)
        for i in range(4):
            x=s*10.24; y=-6.28-i*6.37
            g.tree(x,y,7.8+1.52*math.cos(i+s))
            hedge(g,s*9.4,y,1.2,5.83,.66)
    for i in range(-2,3):
        x=1.48*i; ball(g,x,edge(x)+.26,.292)
    return g


def west():
    g=Gate('Huancui')
    g.slab('Paver',[(-13,-25),(13,-25),(10,1),(-10,1)],-.023,.072)
    g.slab('Asphalt',[(-6,-25),(6,-25),(5.77,1),(3.96,7.25),(-4.73,7.25),(-5.77,1)],-.02,.083)
    g.taper('Asphalt',(-4.73,7.25),(3.96,7.25),(3.33,11.55),(-4.58,11.55),.083,.019)
    g.taper('Asphalt',(-4.25,-28.5),(4.25,-28.5),(6,-25),(-6,-25),.019,.083)
    g.group='02 Iron folding wings and stone hinge posts'
    for s in (-1,1):
        granite(g,s*10.1,0,.46,.53,2.39)
        granite(g,s*5.38,0,.45,.55,2.36)
        wicket(g,*sorted((s*9.87,s*5.58)),0,2.19,0,False)
        for i in range(3):
            x=s*(5.084-i*.12)
            for z in (.22,.68,1.82,2.08):g.box('Iron',x,1.01,z,.045,1.95,.057)
            for j in range(12):g.box('Iron',x,.056+1.92*j/11,1.105,.036,.037,2.1)
        g.fixture('Stacked iron leaves',s*4.965,1.01,1.12,.32,2.11,2.24)
        barrier(g,(s*4.73,-.68),(s*4.73,-7.75),4)
        barrier(g,(s*4.73,-7.75),(s*11.87,-21.4),7)
        for i in range(5):g.tree(s*(11.7+.55*sin_phase(i,s)),-19.17+i*6.6,8.7+1.21*math.sin(i+s))
        for i in range(3):ball(g,s*(12.4-i*1.52),-22.6)
        hedge(g,s*10.08,-6.15,1.22,8.7,.76)
    g.group='03 Stainless kiosks, central island and separated lanes'
    g.box('Ashlar',0,-.37,.147,1.71,4.36,.215,.29)
    booth(g,0,-.14,1.34,2.07,2.64)
    booth(g,8.68,2.46,2.21,2.59,2.78)
    barrier(g,(0,-2.45),(0,-13.01),5,.66)
    for s in (-1,1):
        g.box('Ochre',s*.95,-1.73,.60,.235,.34,1.08,.061)
        g.box('Shadow',s*.95,-1.73,.883,.251,.365,.38,.045)
        g.box('Opal',s*.95,-1.927,.921,.14,.032,.051)
        g.fixture('Reader',s*.95,-1.73,.60,.26,.37,1.16)
        for i in range(15):g.box('Ochre' if i%2 else 'Basalt',s*(.39+i*.28),-4.575,.106,.274,.37,.051,.017)
    g.group='04 Navy directional panel'
    a=-math.atan2(13.65,7.14);rot=Matrix.Rotation(a,3,'Z');x,y=8.18,-15.24
    g.box('Sign',x,y,.646,3.62,.067,.692,rot=rot)
    g.letters('临时车辆出入口（西门）','Enamel',x+math.sin(a)*.05,y-math.cos(a)*.05,.696,3.29,.28,.016,a)
    return g


def sin_phase(i,s):return math.sin(i*2.8+s*.32)


def sports():
    g=Gate('EastTrack')
    g.box('Paver',0,-8.22,.028,9.6,23.8,.091)
    g.group='02 Closed gate behind trees'
    for s in (-1,1):
        granite(g,4.77*s,0,.525,.611,2.39)
        wicket(g,*sorted((4.52*s,.034*s)),0,2.44,.061)
        g.bar('Iron',(4.41*s,.063,.28),(.035*s,.063,1.03),.043)
        hedge(g,s*5.52,-10.14,1.55,17.93,.84)
        for i in range(5):
            g.tree(s*(6.91+.43*sin_phase(i,s)),-17.57+i*6.24,9.7+math.cos(i*1.88+s))
        for j in range(3):ball(g,s*(2.27+.99*j),-17.48)
    g.box('Alloy',0,-.07,1.17,.33,.069,.093)
    return g


def east():
    g=Gate('FeicuiWall')
    # One continuous forecourt, with the road running diagonally across its front.
    g.slab('Paver',[(-33,-22.4),(34.6,-53.5),(34.6,4.3),(-33,4.3)],-.01,.073)
    for s in (-1,1):
        g.box('Grey',s*24.25,3.5,.052,11.56,11.8,.062)
        for i in range(2):
            x=s*(10.5+i*18.3);y=-34.3-x*.46
            lamp(g,x,y,4.84)
    g.group='02 Splayed wine-granite memorial'
    for s in (-1,1):
        granite(g,s*15.67,0,4.88,1.65,2.65,'Ashlar')
        g.box('Iron',s*18.127,0,1.06,.045,1.09,1.865)
    def trapezoid(w,y,z):return [(-w,-y,z),(w,-y,z),(w,y,z),(-w,y,z)]
    g.prism('Garnet',trapezoid(14.02,1.17,.06),trapezoid(12.63,1.04,2.94))
    g.box('Grey',0,0,2.984,25.39,2.179,.107,.027)
    g.fixture('Red granite name wall',0,0,1.48,26.8,2.26,2.96)
    for i in range(1,6):
        z=i*.486
        g.box('Ink',0,-1.18+z*.045,z,27.98-z*.98,.027,.014)
    g.group='03 Individual gilt characters'
    for i in range(6):
        x=(i-2.5)*3.48
        g.box('Ink',x,-1.26,1.442,1.979,.315,1.697,.034)
        g.box('Garnet',x,-1.424,1.442,1.911,.052,1.626,.022)
    g.school('Gilt',3.48,-1.488,1.53,1.24,1.22)
    hedge(g,0,-2.18,27.97,1.25,.626)
    for x in (-6.96,0,6.96):
        g.turn('Basalt',x,-5.25,[(.067,.14),(.087,.14)],16)
        g.turn('Opal',x,-5.25,[(.087,.112),(.09,.112)],16)
        g.wash((x,-5.25,.099),(x,-1.46,1.53),6.1,7.1)
    for s in (-1,1):
        planter(g,s*14.83,-2.08)
        planter(g,s*16.41,-2.08)
    g.group='04 South leaf closed, northern gate retracted'
    sliding(g,-30.48,-18.11,0,32,1.64)
    sliding(g,18.09,21.79,0,18,1.65)
    granite(g,-31.7,0,2.44,1.6,2.42)
    g.group='05 Northern end lodge and projecting mullions'
    booth(g,32.68,.22,4.27,3.35,3.66,True)
    for x in (30.73,34.59):granite(g,x,-1.56,.51,1.12,4.91)
    g.box('Grey',32.66,-1.445,3.66,4.78,.94,1.03)
    g.box('Basalt',32.66,-1.45,4.23,4.83,1.04,.11)
    for s in (-1,1):
        for i in range(4):g.tree(s*(8+i*3.08),6.16+(i%2)*2,7.73+.75*math.sin(i+s))
    return g


if __name__=='__main__':
    if not bpy.app.background:
        raise RuntimeError('Run this generator in a separate background Blender process.')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene;scene.unit_settings.system='METRIC'
    scene['Units']='Metres. Separated assembly views, +Y into campus. See README for world anchors.'
    palette()
    for fn,at in [(north_two,(-38,6)),(dormitory,(0,6)),(west,(40,6)),
                  (sports,(-40,-62)),(east,(10,-62)),(south,(0,-147))]:
        fn().publish(at)
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Perimeter.blend'),compress=True,relative_remap=False)
