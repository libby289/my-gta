"""Rebuild the six original JadeJet texture sources. Python + NumPy + Pillow only."""
from io import BytesIO
from pathlib import Path
import re
import sys
import uuid

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
from skin import N, Skin, bell, canopy, unit

HERE = Path(__file__).resolve().parent
ASSETS = HERE.parents[3] / 'FeicuiCampus/Assets'
GAME = ASSETS / 'FeicuiCampus/Resources/JadeJet/Textures'
BAND = 128

# sRGB (RGB only), use source alpha, Standalone TextureImporterFormat.
BC1, BC7, BC4, BC5 = 10, 25, 26, 27
MAPS = {
    'Albedo':             (1, 0, BC7),
    'MetallicSmoothness': (0, 1, BC7),
    'Normal':             (0, 0, BC5),
    'AO':                 (0, 0, BC1),
    'Wear':               (0, 0, BC4),
    'Glass':              (1, 1, BC7),
}


def metadata(name):
    srgb, alpha, codec = MAPS[name]
    path = GAME / (name+'.png.meta')
    # Keep a previous importer GUID (including after an Editor reserialization).
    if path.exists():
        guid = re.search(r'(?m)^guid: ([0-9a-f]{32})$', path.read_text('utf-8-sig'))[1]
    else:
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus.local/jadejet/textures/'+name+'.png').hex
    text = f'''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    linearTexture: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
  compressionQuality: 75
  spriteMode: 0
  alphaUsage: {alpha}
  alphaIsTransparency: 0
  textureType: {int(name == 'Normal')}
  textureShape: 1
  singleChannelComponent: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  platformSettings:
'''
    for build, fmt in [('DefaultTexturePlatform',-1), ('Standalone',codec)]:
        text += f'''  - serializedVersion: 4
    buildTarget: {build}
    maxTextureSize: 4096
    resizeAlgorithm: 0
    textureFormat: {fmt}
    textureCompression: 1
    compressionQuality: 75
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: {int(fmt != -1)}
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
'''
    return text + '''  userData:
  assetBundleName:
  assetBundleVariant:
'''


def write(path, content):
    if not path.exists() or path.read_bytes() != content:
        path.write_bytes(content)


def save(name, array):
    img = Image.fromarray(array)
    if img.mode == 'L':
        img = img.convert('RGB')  # explicit channel copies for G AO / R wear in DCCs
    data = BytesIO()
    img.save(data, 'PNG', compress_level=8)
    write(GAME / (name+'.png.meta'), metadata(name).encode('utf-8'))
    write(GAME / (name+'.png'), data.getvalue())
    print(f'{name:21s} {img.mode:4s} {data.tell()/1048576:5.2f} MiB', flush=True)


def byte(value):
    return np.clip(np.rint(value), 0, 255).astype('u1')


class Grain:
    """Periodic, band-limited value noise. Interpolate separably in narrow scan strips."""
    def __init__(self, seed, cols, rows):
        self.knots = np.random.default_rng(seed).random((rows,cols), dtype='f')*2-1

    @staticmethod
    def sample(grid, indices, axis):
        t = indices.astype('f')*(grid.shape[axis]/N)
        i = np.floor(t).astype('i')
        t = t-i.astype('f')
        if not axis:
            t = t[:,None]
        a,b,c,d = (np.take(grid,i+j,axis=axis,mode='wrap') for j in (-1,0,1,2))
        return b+.5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*(b-c)+d-a)))

    def __call__(self, y):
        cols = self.sample(self.knots, y%N, 0)
        return self.sample(cols, np.arange(N), 1)


def normal_map(h):
    # The PNG's row index increases down, while tangent +Y points up. The first
    # and last rows here are the true periodic neighbours, not clamped padding.
    x = .5*(np.roll(h[1:-1],1,axis=1)-np.roll(h[1:-1],-1,axis=1))
    y = .5*(h[2:]-h[:-2])
    z = 127.5/np.sqrt(1+x*x+y*y)
    def encode(a):
        return byte(np.where(abs(a*z)<.82, 128, 127.5+a*z))
    return np.stack([encode(x),encode(y),byte(127.5+z)],axis=2)


def airframe():
    die = Skin().build()
    print(f'{N} x {N} / {die.count} fasteners', flush=True)
    base, ms, normal, ao, wear = [np.empty((N,N,c),'u1') if c>1 else np.empty((N,N),'u1')
                                  for c in (3,4,3,1,1)]
    cloud = Grain(11,13,17)
    polish = Grain(37,41,57)
    grain = Grain(43,37,475)
    hairline = Grain(55,88,1783)
    residue = Grain(177,152,196)
    flake = Grain(183,717,689)
    grit = Grain(191,1811,1753)
    for start in range(0,N,BAND):
        dst = slice(start,start+BAND)
        y = np.arange(start-1,start+BAND+1)%N
        d = die.gap[y]
        seam = bell(d/1.22)
        bevel = bell(d/2.65)
        lip = bell((d-3.08)/1.68)
        indent = bell(d/10.6)
        cap = die.metal[y]/np.float32(255)
        scratches = die.nicks[y]/np.float32(255)
        dust, chips, tooth = residue(y), flake(y), grit(y)
        # Paint breaks into small islands predominantly where a sheared edge is high.
        broken = unit((.67*dust+.78*chips+.42*tooth-.62)*3.8)
        scratches *= unit(.85+.31*tooth+.24*chips)
        peel = unit(lip*(.016+broken)+scratches**1.38*(.79+.22*tooth))
        h = -.91*seam-.57*bevel-.23*indent+.091*lip+die.press[y]
        h += .046*bevel*tooth - .14*peel - .10*scratches
        # Shallow varnish texture in rubbed regions and slight oil-canning by joints.
        scuff = unit((dust+.72*chips-.55)*2.4)
        h += .034*scuff*tooth + indent*(.14*dust+.06*chips)
        normal[dst] = normal_map(h)
        cavity = np.maximum(.77*seam+.16*bevel, die.cavity[y]/np.float32(255))
        shadow = .52*cavity+.041*bevel+.022*indent
        ao[dst] = byte(255*(1-shadow[1:-1]))
        bare = unit((cap+peel)*(1-.79*cavity))
        wear[dst] = byte(255*bare[1:-1])
        # Long, coherent polish changes in specular; most microcontrast stays out
        # of the base colour. There is no baked-in light direction or sky colour.
        tone = (die.panel[y].astype('f')-128)/70
        wipe = .65*cloud(y)+.52*polish(y)
        brush = grain(y)
        dirt = unit(die.oil[y]/np.float32(255) + (.20+.21*dust+.13*chips)*indent)
        dirt *= 1+.24*chips+.14*tooth
        paint = 248+3.12*tone+2.3*wipe+.46*brush
        value = paint-127*cavity-29*dirt-15*bare-13*scratches
        base[dst] = byte(value[1:-1])[...,None]
        metal = 158+4*tone+91*bare-109*cavity-29*dirt
        smooth = 194+6.4*tone+10.2*wipe+3.4*brush+4.4*dust
        smooth += 2.1*hairline(y) - 5*scuff*(.64+tooth)
        smooth += 21*bare-76*cavity-55*dirt-43*scratches-17*broken*lip
        ms[dst,:,0] = byte(metal[1:-1])
        ms[dst,:,1:3] = 0
        ms[dst,:,3] = byte(smooth[1:-1])
    return dict(Albedo=base, MetallicSmoothness=ms, Normal=normal, AO=ao, Wear=wear)


def glass():
    haze, hair = canopy()
    cloud, buff, flow = Grain(471,11,9), Grain(709,39,43), Grain(860,19,198)
    rgba = np.empty((N,N,4),'u1')
    for start in range(0,N,BAND):
        rows = slice(start,start+BAND)
        y = np.arange(start,start+BAND)
        soft = .87*cloud(y)+.46*buff(y)
        marks = haze[rows]/np.float32(255)
        cut = hair[rows]/np.float32(255)
        film = 1.96*soft - 3.6*marks - 13*cut
        rgba[rows,:,:3] = byte(film[...,None]+np.array([244,250,252],'f'))
        rgba[rows,:,3] = byte(240+5.8*soft+1.42*flow(y)-17*marks-71*cut)
    return rgba


def build():
    GAME.mkdir(parents=True, exist_ok=True)
    images = airframe()
    for key in list(images):
        save(key, images.pop(key))
    save('Glass', glass())


if __name__ == '__main__':
    build()
