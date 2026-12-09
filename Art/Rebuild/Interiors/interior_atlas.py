"""Original material tiles shared by the Blender source and URP game kit."""
from pathlib import Path
import math
import struct
import zlib

import bpy
import numpy as np

SIZE, TILE, GUTTER = 1024, 128, 9
# Color (sRGB), metallic, smoothness, texture treatment.
SWATCH = {
    'Cherry': ('965739', .0, .38, 'wood'), 'Veneer': ('73452E', .0, .37, 'wood'),
    'Ash': ('C9A37B', .0, .33, 'wood'), 'PlywoodEdge': ('B09575', .0, .33, 'pages'),
    'Ink': ('253235', .0, .38, 'powder'), 'Steel': ('8A9999', .63, .62, 'brushed'),
    'Porcelain': ('EBE4D7', .0, .52, 'powder'), 'Graphite': ('4A5155', .12, .40, 'powder'),
    'Jade': ('326761', .0, .45, 'powder'), 'JadeFabric': ('507A72', .0, .25, 'cloth'),
    'RustFabric': ('B26A54', .0, .25, 'cloth'), 'SandFabric': ('B5AC9C', .0, .24, 'cloth'),
    'NavyFabric': ('416578', .0, .23, 'cloth'), 'Terrazzo': ('A5ABAA', .0, .55, 'stone'),
    'Stone': ('D7D1BF', .0, .48, 'stone'), 'Brass': ('B9904E', .64, .58, 'brushed'),
    'Paper': ('DCD4BE', .0, .22, 'pages'), 'Indigo': ('3C596C', .0, .28, 'cloth'),
    'Moss': ('6C7657', .0, .30, 'cloth'), 'Oxide': ('9B4D45', .0, .31, 'cloth'),
    'Ochre': ('BD8C48', .0, .32, 'cloth'), 'Bone': ('C4BCA0', .0, .31, 'cloth'),
    'Luminous': ('FFEEE0', .0, .44, 'light'), 'Menu': ('364C4E', .0, .37, 'screen'),
    'Screen': ('244451', .0, .49, 'screen'), 'Chalk': ('254B46', .0, .23, 'chalk'),
    'DryBoard': ('E0E3DA', .0, .55, 'dryboard'), 'Print': ('E6DCC6', .0, .26, 'print'),
    'Leaf': ('437147', .0, .38, 'leaf'), 'NewLeaf': ('697F41', .0, .34, 'leaf'),
    'Soil': ('484038', .0, .15, 'stone'), 'CourtBall': ('C4783D', .0, .28, 'cloth'),
    'Terracotta': ('A95944', .0, .44, 'stone'), 'Rubber': ('282C2C', .0, .20, 'powder'),
    'Gasket': ('757F7E', .0, .32, 'powder'), 'Celadon': ('629991', .04, .56, 'stone'),
    'SkyBlue': ('668C9B', .0, .42, 'powder'), 'Linen': ('E2D4B4', .0, .24, 'cloth'),
    'PaintStudy': ('E4D4B8', .0, .31, 'paint'), 'Keys': ('394445', .0, .36, 'keys'),
    'RedSeat': ('A64D41', .0, .36, 'powder'),
}
INDEX = {name: i for i, name in enumerate(SWATCH)}


def uv(name, u, v):
    index = INDEX[name]
    # PNG row zero is at the top. UV V=0 is at the bottom in Blender and Unity.
    x = (index % (SIZE // TILE)) * TILE
    y = SIZE - (index // (SIZE // TILE) + 1) * TILE
    return ((x + GUTTER + u * (TILE - 2 * GUTTER)) / SIZE,
            (y + GUTTER + v * (TILE - 2 * GUTTER)) / SIZE)


def write_png(path, pixels):
    h, w, channels = pixels.shape
    def chunk(tag, content):
        return struct.pack('>I', len(content)) + tag + content + struct.pack('>I', zlib.crc32(tag + content))
    data = b''.join(b'\0' + row.tobytes() for row in pixels)
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, {3: 2, 4: 6}[channels], 0, 0, 0))
                     + chunk(b'IDAT', zlib.compress(data, 6)) + chunk(b'IEND', b''))


def make_atlases(directory: Path):
    color = np.full((SIZE, SIZE, 3), 128, dtype=np.uint8)
    packed = np.zeros((SIZE, SIZE, 4), dtype=np.uint8)
    normal = np.full((SIZE, SIZE, 3), (128, 128, 255), dtype=np.uint8)
    emission = np.zeros((SIZE, SIZE, 3), dtype=np.uint8)
    r = np.random.default_rng(91312)
    y, x = np.mgrid[0:TILE, 0:TILE] / TILE
    for index, (hex_value, metallic, smoothness, style) in enumerate(SWATCH.values()):
        row, col = divmod(index, SIZE // TILE)
        region = np.s_[row*TILE:(row+1)*TILE, col*TILE:(col+1)*TILE]
        rgb = np.array([int(hex_value[i:i+2], 16) for i in (0, 2, 4)])
        noise = r.normal(0, 1, (TILE, TILE))
        broad = np.sin(x * 11 + y * 8) * np.sin(x * 6 - y * 14)
        height = noise * .16
        tone = noise * .95 + broad * .7
        if style == 'wood':
            bend = .012 * np.sin(6 * x + index) + .006 * np.sin(19 * x + y * 10)
            grain = (np.sin(130 * (y + bend)) + .40 * np.sin(284 * (y + bend)) + .30 * np.cos(43 * (y + bend)))
            pores = np.power(np.clip(.64 * grain, 0, 1), 3)
            tone += grain * 3.1 - pores * 11 + broad * 4
            height += grain * .57 - pores * 1.5
        elif style == 'cloth':
            weave = np.sin(x * math.tau * 32) * np.sin(y * math.tau * 32)
            tone += weave * 5.7 + noise * 1.8
            height += weave * .57
        elif style == 'brushed':
            brush = r.normal(0, 1, (TILE, 1)) + .35 * np.sin(400 * y)
            tone += brush * 4.5
            height += brush * .25
        elif style == 'pages':
            edges = np.sin(400 * y) + .55 * np.sin(117 * y + x * 2)
            tone += 4 * edges
            height += .25 * edges
        elif style == 'stone':
            flecks = np.zeros_like(x)
            for _ in range(450):
                sx, sy = r.random(2)
                scale = r.uniform(.0015, .013)
                flecks += r.uniform(-30, 28) * np.exp(-((x-sx)**2+(y-sy)**2) / (scale * scale))
            tone += flecks + broad * 4
            height += flecks / 18
        elif style == 'leaf':
            vein = (np.abs(x - .51) < .012) | (np.abs(np.sin(y * 47 + abs(x - .51) * -17)) < .08)
            tone += vein * 16 + 14 * np.cos((x - .5) * 3.1) - 10
            height += vein * .22
        values = np.clip(rgb + tone[:, :, None], 0, 255)
        if style in ('screen', 'chalk', 'dryboard', 'print', 'paint', 'keys'):
            def rect(x0, y0, x1, y1, tint):
                values[int(y0*TILE):int(y1*TILE), int(x0*TILE):int(x1*TILE)] = tint
            def line(x0, y0, x1, y1, tint, width=.004):
                dx, dy = x1-x0, y1-y0
                t = np.clip(((x-x0)*dx+(y-y0)*dy) / (dx*dx+dy*dy), 0, 1)
                values[(x-x0-t*dx)**2+(y-y0-t*dy)**2 <= width*width] = tint
            if style == 'screen':
                values += (y[:, :, None] - .5) * np.array([15, 25, 29])
                rect(.079, .08, .921, .18, (24, 43, 52))
                rect(.12, .11, .37, .132, (126, 191, 181))
                rect(.14, .29, .59, .802, (39, 69, 80))
                rect(.62, .29, .876, .802, (31, 48, 55))
                for i in range(6):
                    rect(.65, .35+i*.07, .74+.04*(i%3), .365+i*.07, (96, 153, 148))
                for i in range(4):
                    rect(.182+i*.097, .68-(i%3)*.07, .227+i*.097, .735, (101, 174, 162))
                line(.17, .76, .55, .76, (160, 199, 186))
            elif style in ('chalk', 'dryboard'):
                ink = (180, 208, 193) if style == 'chalk' else (76, 109, 122)
                for j in range(3):
                    for i in range(4):
                        offset = .08 + i * .068
                        line(offset, .33 + j*.14, offset + .044, .331 + j*.14, ink, .005)
                line(.46,.72,.84,.72,ink); line(.49,.77,.49,.25,ink)
                for i in range(6):
                    p = .49 + i * .053
                    line(p,.61-.035*i,.543+i*.053,.575-.035*i,ink,.006)
                line(.56,.43,.74,.32,ink,.006); line(.74,.32,.81,.47,ink,.006)
            elif style == 'print':
                rect(.18,.13,.81,.16,(74,102,104)); rect(.18,.185,.49,.20,(147,112,81))
                for yy in (.72,.75,.79,.82):
                    rect(.20,yy,.66+yy*.1,yy+.012,(141,133,111))
                for i in range(7):
                    q = .23 + .078 * i
                    line(q,.62,q,.39-abs(3-i)*.034,(87,103,97))
                for yy in (.41,.48,.54,.62):
                    line(.22,yy,.71,yy,(97,118,108))
                line(.22,.39,.46,.27,(145,88,64),.009); line(.46,.27,.73,.39,(145,88,64),.009)
            elif style == 'paint':
                hill = y > .56 + np.sin(4.5*x + 1)*.16 + .04*np.sin(x*10)
                values[hill] = (106, 138, 130)
                mask = y > .71 + np.cos(6*x)*.13
                values[mask] = (53, 86, 87)
                values[(x-.65)**2 + (y-.30)**2 < .115**2] = (196, 120, 81)
                values += noise[:, :, None] * 3
            else:
                for j in range(5):
                    for i in range(15):
                        xx, yy = .075 + i*.057, .13 + j*.147
                        rect(xx, yy, xx+.050, yy+.119, (67, 74, 74))
                        rect(xx+.010, yy+.021, xx+.025, yy+.039, (144, 152, 148))
                rect(.31,.74,.64,.84,(74,85,86))
        color[region] = np.clip(values, 0, 255)
        packed[region] = np.stack((x*0 + metallic*255, x*0, x*0, np.clip(smoothness*255 + tone*.12, 0, 255)), axis=-1)
        dy, dx = np.gradient(height)
        n = np.stack((-dx*.15, dy*.15, np.ones_like(dx)), axis=-1)
        normal[region] = (n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5) * 255
        if style == 'light':
            emission[region] = (255, 224, 184)
        elif style == 'screen':
            emission[region] = np.clip(values * .46, 0, 255)
    for label, array in [('Color', color), ('Surface', packed), ('Normal', normal), ('Glow', emission)]:
        write_png(directory / f'Interior_{label}.png', array)


def make_material(directory: Path):
    material = bpy.data.materials.new('Feicui interiors | material atlas')
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = nodes.get('Principled BSDF')
    shader.inputs['Emission Strength'].default_value = 1.2
    texcoord = nodes.new('ShaderNodeTexCoord')
    texcoord.location = (-980, 20)
    textures = {}
    for i, label in enumerate(('Color', 'Surface', 'Normal', 'Glow')):
        tex = nodes.new('ShaderNodeTexImage')
        tex.label = label
        tex.location = (-740, 540-i*270)
        tex.image = bpy.data.images.load(str(directory / f'Interior_{label}.png'))
        if label in ('Surface', 'Normal'):
            tex.image.colorspace_settings.name = 'Non-Color'
        if label == 'Surface':
            tex.image.alpha_mode = 'CHANNEL_PACKED'
        tex.image.pack()
        links.new(texcoord.outputs['UV'], tex.inputs['Vector'])
        textures[label] = tex
    links.new(textures['Color'].outputs['Color'], shader.inputs['Base Color'])
    links.new(textures['Glow'].outputs['Color'], shader.inputs['Emission Color'])
    unpack = nodes.new('ShaderNodeSeparateColor')
    unpack.location = (-420, 290)
    links.new(textures['Surface'].outputs['Color'], unpack.inputs['Color'])
    links.new(unpack.outputs['Red'], shader.inputs['Metallic'])
    rough = nodes.new('ShaderNodeMath')
    rough.operation = 'SUBTRACT'
    rough.inputs[0].default_value = 1
    rough.location = (-420, 100)
    links.new(textures['Surface'].outputs['Alpha'], rough.inputs[1])
    links.new(rough.outputs[0], shader.inputs['Roughness'])
    normal = nodes.new('ShaderNodeNormalMap')
    normal.location = (-420, -150)
    normal.inputs['Strength'].default_value = .65
    links.new(textures['Normal'].outputs['Color'], normal.inputs['Color'])
    links.new(normal.outputs[0], shader.inputs['Normal'])
    return material
