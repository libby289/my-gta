"""Palette and deterministic original UV textures. No reference pixels ship."""
from dataclasses import dataclass
from pathlib import Path
import math
import zlib
import struct

import bpy
import numpy as np


@dataclass(frozen=True)
class Surface:
    color: str
    roughness: float
    metal: float = 0.0
    texture: str = ''
    alpha: float = 1.0
    emissive: float = 0.0


COLORS = {
    'Granite':Surface('C6BFB4',.63,texture='Granite'),
    'GraniteCool':Surface('929C9D',.60,texture='Granite'),
    'StoneLight':Surface('D7D2C6',.65,texture='Stone'),
    'StoneMid':Surface('A9ABA3',.67,texture='Stone'),
    'Foundation':Surface('757975',.80,texture='Stone'),
    'Plaster':Surface('DCDDD3',.78,texture='Plaster'),
    'SandPlaster':Surface('DBD0B9',.77,texture='Plaster'),
    'Ivory':Surface('E4DDD1',.74,texture='Plaster'),
    'TowerStone':Surface('B3ACA0',.66,texture='Stone'),
    'SportTile':Surface('D2CEC6',.63,texture='Tile'),
    'SportRed':Surface('A57760',.72,texture='Tile'),
    'DormSand':Surface('BEAE90',.67,texture='Stone'),
    'DormGray':Surface('A9ADB0',.69,texture='Stone'),
    'DormSage':Surface('9AABA2',.72,texture='Stone'),
    'DormBrick':Surface('B99483',.71,texture='Stone'),
    'DiningJade':Surface('346C62',.50,.16),
    'Terracotta':Surface('9A5B48',.62,texture='Plaster'),
    'Copper':Surface('916951',.52,.33),
    'Wood':Surface('9D7454',.62,texture='Wood'),
    'Frame':Surface('3B474C',.48,.30),
    'Alloy':Surface('939FA1',.39,.45),
    'Steel':Surface('65747B',.39,.65),
    'Shadow':Surface('545A5A',.75),
    'RoofZinc':Surface('737E83',.5,.24,texture='Stone'),
    'RoofMuted':Surface('949D9C',.68,.08,texture='Stone'),
    'RoofBlue':Surface('5F7584',.49,.23,texture='Stone'),
    'BlueTrim':Surface('596F7D',.48,.25),
    'SportBlue':Surface('3A66A2',.43,.21,texture='Stone'),
    'SportEdge':Surface('547DAE',.35,.25),
    'Glass':Surface('769CA7',.27,.32,'Window'),
    'GlassDark':Surface('647681',.31,.23,'Window'),
    'GlassSmoke':Surface('728890',.30,.27,'Window'),
    'GlassMid':Surface('90ACAD',.26,.29,'Window'),
    'GlassWarm':Surface('A6A288',.27,.19,'Window'),
    'Canopy':Surface('82A9AD',.24,.09,'',.43),
    'Glow':Surface('FFE5B2',.40,emissive=.50),
    'Gilt':Surface('DAB66A',.35,.56),
    'SignIvory':Surface('F1EADF',.56),
}


def rgb(hex_value, linear=False):
    value=[int(hex_value[i:i+2],16)/255 for i in (0,2,4)]
    if linear:
        value=[x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in value]
    return tuple(value)


def write_png(path, rgb_array):
    height,width,channels=rgb_array.shape
    assert channels==3
    def chunk(name, data):
        return struct.pack('!I',len(data))+name+data+struct.pack('!I',zlib.crc32(name+data))
    content=(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!2I5B',width,height,8,2,0,0,0))
             +chunk(b'IDAT',zlib.compress(b''.join(b'\x00'+row.tobytes() for row in rgb_array),7))
             +chunk(b'IEND',b''))
    path.write_bytes(content)


def textures(folder):
    folder.mkdir(parents=True,exist_ok=True)
    count=512
    yy,xx=np.indices((count,count),dtype=float)
    x=xx/count
    y=yy/count
    rng=np.random.default_rng(63805)
    noise=rng.normal(0,1,(count,count))
    cloudy=np.zeros_like(noise)
    for n in range(1,22):
        kx,ky=rng.integers(2,27,2)
        cloudy+=np.cos((kx*x+ky*y)*math.tau+rng.uniform(0,math.tau))/(n*.82)
    tint={
        'Granite':.94 + .035*cloudy + .038*noise - .11*(noise<-2.02),
        'Stone':.965 + .014*cloudy + .016*noise,
        'Plaster':.971 + .012*cloudy + .011*noise,
        'Wood':.928 + .031*np.sin(math.tau*(23*x+.061*cloudy))+.018*cloudy+.010*noise,
        'Tile':.965+.012*cloudy+.013*noise - .115*((yy%64 < 1) | (xx%96 < 1)),
    }
    # Surface relief: the same height field drives Blender bump and a Unity normal map.
    relief={'Granite':5.0,'Stone':8.0,'Plaster':7.0,'Wood':28.0,'Tile':1.6}
    for name,tile in tint.items():
        values=np.clip(np.rint(tile*255),0,255).astype(np.uint8)
        write_png(folder / f'{name}.png',np.repeat(values[:,:,None],3,axis=2))
        dx=(np.roll(tile,-1,axis=1)-np.roll(tile,1,axis=1))*.5*relief[name]
        dy=(np.roll(tile,-1,axis=0)-np.roll(tile,1,axis=0))*.5*relief[name]
        nx,ny,nz=-dx,dy,np.ones_like(dx)
        length=np.sqrt(nx*nx+ny*ny+nz*nz)
        normal=np.stack([nx/length,ny/length,nz/length],axis=2)
        write_png(folder / f'{name}_Normal.png',np.clip(np.rint((normal*.5+.5)*255),0,255).astype(np.uint8))
    # Approximate a reflected pale sky over a darker landscape in the glass.
    # Per-window UVs ensure the gradient follows the sill/head, even on curves.
    diffuse=.87+.12*np.exp(-((y-.27)/.38)**2)-.19*np.exp(-((y-.91)/.18)**2)
    edge=np.minimum(x,1-x)
    diffuse-=.083*np.maximum(0.,1-edge/.027)
    diffuse+=.013*np.sin(x*7+y*3)+.007*noise
    hues=np.stack([diffuse*.954,diffuse*.992,diffuse*1.015],axis=2)
    write_png(folder / 'Window.png',np.clip(np.rint(hues*255),0,255).astype(np.uint8))


def blender_materials(folder):
    mats={}
    images={}
    for name,surface in COLORS.items():
        mat=bpy.data.materials.new('FCX_'+name)
        mat.use_nodes=True
        color=(*rgb(surface.color,True),1)
        mat.diffuse_color=(*color[:3],surface.alpha)
        nodes=mat.node_tree.nodes
        links=mat.node_tree.links
        bsdf=nodes.get('Principled BSDF')
        inputs=bsdf.inputs
        inputs['Base Color'].default_value=color
        inputs['Roughness'].default_value=surface.roughness
        inputs['Metallic'].default_value=surface.metal
        if surface.texture:
            if surface.texture not in images:
                image=bpy.data.images.load(str(folder / f'{surface.texture}.png'),check_existing=True)
                image.pack()
                images[surface.texture]=image
            img=nodes.new('ShaderNodeTexImage')
            img.image=images[surface.texture]
            img.location=(-560,190)
            multiply=nodes.new('ShaderNodeMixRGB')
            multiply.blend_type='MULTIPLY'
            multiply.inputs[0].default_value=1
            multiply.inputs[2].default_value=color
            multiply.location=(-260,190)
            links.new(img.outputs['Color'],multiply.inputs[1])
            links.new(multiply.outputs[0],inputs['Base Color'])
            if surface.texture!='Window':
                bump=nodes.new('ShaderNodeBump')
                bump.inputs['Strength'].default_value=.18
                bump.inputs['Distance'].default_value=.015 if surface.texture=='Granite' else .008
                bump.location=(-245,-65)
                links.new(img.outputs['Color'],bump.inputs['Height'])
                links.new(bump.outputs[0],inputs['Normal'])
        if surface.alpha<1:
            inputs['Alpha'].default_value=surface.alpha
            inputs['Transmission Weight'].default_value=.18
        if surface.emissive:
            inputs['Emission Color'].default_value=color
            inputs['Emission Strength'].default_value=surface.emissive
        mats[name]=mat
    return mats
