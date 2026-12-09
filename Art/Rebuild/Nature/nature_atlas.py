"""Paint original sRGB atlases directly into PNGs. No image dependencies beyond Blender's NumPy."""
import math
import random
import struct
import zlib

import numpy as np


def png(path, pixels):
    height, width, _ = pixels.shape
    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    raw = b''.join(b'\0' + row.tobytes() for row in pixels[::-1])
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0))
                     + chunk(b'IDAT', zlib.compress(raw, 7)) + chunk(b'IEND', b''))


class Tile:
    def __init__(self, size, color):
        self.size = size
        self.pixels = np.empty((size, size, 4), dtype=np.float32)
        self.pixels[:, :, :3] = color
        self.pixels[:, :, 3] = 0

    def stamp(self, start, end, width, color, mode='leaf', seed=0):
        # Screen-space SDF for the silhouette. The blade margins alternate with side veins.
        ax, ay = start
        bx, by = end
        length = math.hypot(bx-ax, by-ay)
        if length < .001:
            return
        margin = width + .008
        lo_x = max(0, math.floor((min(ax, bx)-margin) * self.size))
        lo_y = max(0, math.floor((min(ay, by)-margin) * self.size))
        hi_x = min(self.size, 1 + math.ceil((max(ax, bx)+margin) * self.size))
        hi_y = min(self.size, 1 + math.ceil((max(ay, by)+margin) * self.size))
        if hi_x <= lo_x or hi_y <= lo_y:
            return
        x, y = np.meshgrid((np.arange(lo_x, hi_x) + .5) / self.size - ax,
                           (np.arange(lo_y, hi_y) + .5) / self.size - ay)
        ux, uy = (bx-ax) / length, (by-ay) / length
        t = (x * ux + y * uy) / length
        side = y * ux - x * uy
        rel = np.clip(t, 0, 1)
        if mode == 'stem':
            silhouette = width * (1-.65 * rel)
            pigment = 1.0 + .06*np.sin(180 * side + seed)
        elif mode == 'reed':
            side = side + .15 * length * rel * rel
            silhouette = width * (1-rel)**.65
            pigment = .85 + .21 * np.exp(-((side/width-.22)*8)**2) + .13 * rel
        else:
            # Slight scythe, pointed tip, raised central and forked secondary veins.
            side = side + .022 * length * np.sin(rel * math.pi)
            rim = .966 + .028 * np.cos(66 * rel + seed)
            silhouette = width * np.sin(math.pi * rel**.79)**.79 * rim
            midrib = np.exp(-((side / width) * 11)**2) * (1-.4*rel)
            branches = np.maximum(0, np.cos(68 * rel - np.abs(side/width) * 5))**18
            grain = .016*np.sin(581*x+1.7*seed) * np.cos(419*y-.7*seed)
            pigment = .86 + .21*rel + .107 * np.tanh(-side / (width*.3)) + .12 * midrib + .067 * branches + grain
        distance = np.minimum(silhouette - np.abs(side), length * np.minimum(t, 1-t))
        alpha = np.clip(.5 + distance * self.size, 0, 1)
        dst = self.pixels[lo_y:hi_y, lo_x:hi_x]
        # Keep clean color under transparent margins for texture filtering.
        weight = np.power(alpha, .55)[..., None]
        dst[:, :, :3] = dst[:, :, :3] * (1-weight) + np.asarray(color)[None,None,:] * np.asarray(pigment)[...,None] * weight
        dst[:, :, 3] = alpha + dst[:, :, 3]*(1-alpha)

    def finish(self):
        return np.uint8(np.clip(self.pixels * np.array([1, 1, 1, 255]), 0, 255) + .5)


def make_bark(size, whitewash):
    x, y = np.meshgrid(np.linspace(0, 1, size), np.linspace(0, 1, size))
    wav = x + .011*np.sin(15*y) + .007*np.sin(43*y + 31*x) + .003*np.sin(97*y-13*x)
    ridged = (1 - (.5 + .5*np.cos(2*math.pi*(18*wav+.62*np.sin(47*x))))**9)
    cracks = (.5 + .5*np.cos(2*math.pi*(43*wav - .25*np.cos(33*x + 8*y))))**25
    chipping = np.maximum(0, np.cos(76*x + 15*y) * np.sin(31*y-13*x))**4
    age = .89 + .14*np.sin(8*y + 10*x)*np.cos(33*x-3*y) + .075*np.cos(119*x)*np.cos(27*y)
    pigment = age * (1.08 - .32*cracks - .20*(1-ridged)) + .104 * chipping
    dark = np.array([103, 82, 60])[None,None,:] * pigment[:,:,None]
    dark += chipping[:,:,None] * np.array([17,22,15])[None,None,:]
    if whitewash:
        edge = .87 + .06*np.sin(20*x) + .025*np.cos(54*x) - .06*cracks
        blend = (.83 + .12*ridged) * np.clip((edge-y)*18, 0, 1)
        chalk = np.array([184,178,158])[None,None,:] * (.84+.13*ridged+.04*np.sin(64*x + 23*y))[:,:,None]
        dark = dark*(1-blend[:,:,None]) + chalk*blend[:,:,None]
    return np.uint8(np.concatenate((np.clip(dark, 0, 255), np.full((*x.shape, 1), 255)), axis=-1))


def spray(size, seed, form, shade):
    rng = random.Random(seed)
    if form == 'willow':
        base = (112, 135, 69)
    elif form == 'shrub':
        base = (78, 112, 53)
    else:
        base = (85, 117, 59)
    palette = tuple(c * shade for c in base)
    tile = Tile(size, palette)
    bend = rng.uniform(-.25, .25)
    for twig in range(4 if form == 'willow' else 8):
        if twig == 0:
            x0, y0, x1, y1 = .50, .085, .48 + bend, .91
            leaves = 19 if form == 'willow' else 25
        else:
            side = -1 if twig % 2 == 0 else 1
            x0 = .49 + bend * twig * .14
            y0 = .13 + twig * (.14 if form == 'willow' else .067) + rng.uniform(-.055, .055)
            x1 = .48 + side * rng.uniform(.21, .32) + bend * .13
            y1 = y0 + rng.uniform(.27, .53) * (1.1-y0)
            leaves = rng.randrange(8, 16) if form == 'willow' else rng.randrange(17, 27)
        points = []
        for i in range(13):
            p = i / 12
            points.append((x0 + (x1-x0)*p + bend*.20*math.sin(p*math.pi), y0+(y1-y0)*p))
        for a, b in zip(points, points[1:]):
            tile.stamp(a, b, .003 + .001 * (twig == 0), (99, 106, 62), 'stem', twig)
        azimuth = math.atan2(y1-y0, x1-x0)
        for i in range(leaves):
            t = .11 + (.83*i/leaves) + rng.uniform(-.04, .04)
            x = x0 + (x1-x0)*t + bend*.20*math.sin(t*math.pi)
            y = y0 + (y1-y0)*t
            angle = azimuth + (1 if i % 2 == 0 else -1)*rng.uniform(.49, 1.25)
            if form == 'willow':
                length = rng.uniform(.12, .23) * (1.1 - .36*t)
                width = length*rng.uniform(.089,.155)
            elif form == 'shrub':
                length = rng.uniform(.11, .20)
                width = length*rng.uniform(.22,.37)
            else:
                length = rng.uniform(.084, .155)
                width = length*rng.uniform(.20,.30)
            tx, ty = x + math.cos(angle)*length, y + math.sin(angle)*length
            tx, ty = min(.93, max(.07, tx)), min(.935, max(.07, ty))
            pigment = rng.uniform(.78, 1.19)
            color = tuple(c * pigment + rng.uniform(-8, 8) for c in palette)
            tile.stamp((x, y), (tx, ty), width, color, seed=seed+i)
    return tile.finish()


def reeds(size):
    rng = random.Random(953)
    tile = Tile(size, (101, 119, 66))
    for i in range(9):
        x = .5 + rng.uniform(-.07, .07)
        y = rng.uniform(.075, .15)
        tip = (rng.uniform(.10, .94), rng.uniform(.57, .94))
        tile.stamp((x, y), tip, rng.uniform(.011, .024), rng.choice(((132,146,73), (110,131,67), (102,118,61))), 'reed', i)
    for i in range(3):
        x = .5 + rng.uniform(-.07, .07)
        end = (.40 + .11*i, rng.uniform(.65, .84))
        tile.stamp((x,.075), end, .007, (108,112,66), 'stem')
        tile.stamp((end[0],end[1]-.03), (end[0]+.013,end[1]+.115), .016, (137, 99, 58), 'leaf', i)
    return tile.finish()


def pack_tiles(path, tiles, size):
    tile_size = size // 4
    core = next(iter(tiles.values())).shape[0]
    border = (tile_size-core)//2
    atlas = np.zeros((size, size, 4), dtype=np.uint8)
    for i, pixels in tiles.items():
        padded = np.pad(pixels, ((border, tile_size-core-border), (border, tile_size-core-border), (0, 0)), mode='edge')
        col, row = (i % 4) * tile_size, (i // 4) * tile_size
        atlas[row:row+tile_size, col:col+tile_size] = padded
    png(path, atlas)


def vegetation_atlas(path):
    core = 460
    tiles = {0: make_bark(core, False), 1: make_bark(core, True), 13: reeds(core)}
    for i, shade in zip(range(2, 6), (.88, 1.00, 1.12, 1.20)):
        tiles[i] = spray(core, 442+i*9, 'willow', shade)
    for i, shade in zip(range(6, 10), (.85, .99, 1.12, 1.19)):
        tiles[i] = spray(core, 895+i*5, 'broadleaf', shade)
    for i, shade in zip(range(10, 13), (.91, 1.04, 1.19)):
        tiles[i] = spray(core, 670+i*8, 'shrub', shade)
    pack_tiles(path, tiles, 2048)


def swan_atlas(path):
    core = 230
    x, y = np.meshgrid(np.linspace(0, 1, core), np.linspace(0,1,core))
    tones = ((34,34,37), (30,30,34), (41,40,42), (51,45,45), (200,52,45),
             (230,219,190), (133,57,42), (20,16,17), (240,232,206), (218,73,57))
    rng = np.random.default_rng(2928)
    grit = rng.normal(0,.021,x.shape)
    tiles = {}
    for i, color in enumerate(tones):
        if i in (2,3):
            central = .12*np.exp(-((x-.5)*12)**2) + .06*np.exp(-((x-.5)*42)**2)
            barb = .071*np.sin(188*y + 31*np.abs(x-.5) + 2*np.cos(3*x))
            edge = -.26 * np.abs(x-.5)**1.7
            pigment = .94 + central + barb + edge + .14*y + grit
        elif i in (0,1):
            ripple = .06*np.cos(210*y + 1.6*np.sin(44*x)) * np.cos(155*x + 25*y)
            pigment = 1 + ripple + .09*np.cos(2*math.pi*x) + grit
        elif i == 4 or i == 9:
            pigment = .83 + .17*np.abs(np.cos(2*math.pi*x)) + .11*y + grit*.55
        elif i == 6:
            pigment = 1 + .22*np.cos(31*x + 8*y) + .11*np.sin(271*x-25*y) + grit
        else:
            pigment = 1 + .03*np.cos(57*x-32*y) + grit*.4
        rgba = np.full((*x.shape, 4), 255.0)
        rgba[:,:,:3] = pigment[:,:,None] * np.asarray(color)[None,None,:]
        tiles[i] = np.uint8(np.clip(rgba, 0, 255))
    pack_tiles(path, tiles, 1024)
