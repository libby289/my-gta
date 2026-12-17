"""Original 1k sRGB atlas. Tiles 0..11 are opaque, 12..15 are coverage-mipped cutouts."""
import math
import random
import uuid
from pathlib import Path
from plan import ASSETS, WORLD
from PIL import Image, ImageDraw
import numpy as np

N = 256
rng = random.Random(84531)
noise = np.random.default_rng(49137)
atlas = Image.new('RGBA', (4*N, 4*N))
v, u = np.mgrid[1:0:complex(N), 0:1:complex(N)]
x, y = (u-.5)*2, (v-.5)*2


def tint(hexcode):
    return np.array(list(bytes.fromhex(hexcode)), dtype=float)


def mix(base, top, f):
    t = np.clip(f,0,1)[...,None]
    return (1-t)*tint(base) + t*tint(top)


def paint(tile, rgb, grain=2):
    pixels = rgb + noise.normal(0,grain,(N,N,1))
    place(tile, Image.fromarray(np.uint8(np.clip(pixels,0,255))).convert('RGBA'))


def place(tile, im):
    atlas.paste(im, (tile%4*N, tile//4*N))


def pads():
    # Uneven spokes, little branching veins and a narrow, rolled rim.
    for i,(dark,light) in enumerate([('234E43','80A862'),('325D43','A4B965'),
                                     ('214F4A','74A887'),('416735','B3BC66')]):
        r = np.hypot(x,y)
        phi = np.arctan2(y,x) + i*.8
        phase = 16*phi + .7*np.sin(phi*5) + .38*r*np.cos(phi*3)
        rib = np.exp(-np.square(np.sin(phase*.5)*r*10))
        branch = np.sin(phase*.5)*np.sin(phase*.5)
        veins = np.exp(-np.square(8*np.sin(55*r-branch*1.65+np.cos(phi*8))))
        mottle = np.sin(52*u+8*np.cos(16*v))*np.cos(57*v+9*np.sin(17*u))
        glow = .33+.19*r+.10*np.sin(phase)+.09*np.sin(4*phi+r*7)+.03*mottle
        glow += .27*rib+.085*veins+.23*np.exp(-((r-.896)/.016)**2)+.4*np.exp(-(r/.07)**2)
        rgb = mix(dark,light,glow)
        for _ in range(65):
            a,rr = rng.uniform(0,math.tau),rng.uniform(.6,.925)
            d = np.hypot(x-rr*math.cos(a),y-rr*math.sin(a))
            rgb[d<rng.uniform(.002,.016)] *= rng.uniform(.67,.94)
        paint(i,rgb,2.8)


def ribbons():
    for i,(base,tip) in enumerate([('23443A','ACC66D'),('284938','769749'),
                                    ('414F33','CFC470'),('27443B','7CAD7F')]):
        ribs = .036*np.sin(84*u+3*v)+.022*np.cos(147*u-2*v)
        roll = .09*np.sin(5*u)+.18*np.exp(-(x/.09)**2)+.14*(abs(x)>.80)
        dye = .81*v + ribs+roll + .055*np.sin(22*v+i+2*x)
        if i == 2:
            dye += .21*np.cos(4*u+3*v)
        paint(i+4, mix(base,tip,dye))
    for i,(base,top,tip) in enumerate([('C9476E','FFF0DA','DE587C'),('F1B960','FFFAE5','F9BEB4')]):
        hair = .045*np.cos(41*x/(1.1+v))+ .023*np.cos(119*u)
        rgb = mix(base,top,.28+v*1.25-.24*abs(x)**2 + hair)
        flush = np.clip((v-.63)*2.25+.36*x**2+hair,0,.95)[...,None]
        paint(8+i, rgb*(1-flush)+tint(tip)*flush,1.1)
    paint(10,mix('B56A1F','FFDC57',.16+v*.82-.08*x+.04*np.sin(36*u)))
    paint(11,mix('40553B','9CA452',.08+v*.57+.22*np.cos(4*x)))


def transparent_tile(tile):
    # Supersampled masks. Base shades are baked in as these are single-material LOD cards.
    w = N*3
    im = Image.new('RGBA',(w,w))
    draw = ImageDraw.Draw(im)
    def point(a,b):
        return (w*(.04+a*.92), w*(.96-.92*b))
    if tile in [12,13]:
        for j in range(39):
            t = rng.uniform(-1,1)
            lean = .39*t + rng.uniform(-.068,.068)
            base = .5 + .09*t + rng.uniform(-.075,.075)
            h = rng.uniform(.47,1.03)*(1-.47*t*t)
            tone = rng.uniform(.73,1.22)
            if j%7==0:
                high, low = tint('B9A456'), tint('674F2B')
            else:
                high, low = tint(('94AC57','7F9D69')[tile-12]), tint('2A4D36')
            for k in range(24):
                f = k/24
                def section(q):
                    tx = base + lean*(q*.34+q*q*.66)
                    ty = h*q*(1-.29*q*t*t)
                    width = (.007+.014*math.sin(q*2.45))*(1-q**4)
                    return point(tx-width,ty),point(tx+width,ty)
                shade = tuple(np.clip((low+(high-low)*f)*tone,0,255).astype(int))
                draw.polygon([*section(f), *reversed(section(f+1/24))],shade)
    if tile==14:
        def stalk(t):
            return .43+.09*t**2, .02+.96*t
        draw.line([point(*stalk(i/90)) for i in range(91)],'#AD965F',10)
        for j in range(105):
            f = rng.uniform(.06,.95)
            ox, oy = stalk(f)
            dx = (-1 if j%2 else 1)*rng.uniform(.07,.39)*(1-f)**.57
            dy = rng.uniform(.06,.34)*(1-f)**.55
            color = rng.choice(['#B69457','#DDC58C','#EBD6AA','#C3AC72','#E6D6AE'])
            def branch(t):
                return ox+dx*t, oy+dy*(1.32*t-.32*t*t)
            draw.line([point(*branch(t/9)) for t in range(10)], color, rng.randint(2,6))
            for j2 in range(7):
                bx, by = branch(rng.uniform(.29,1))
                tx, ty = bx+dx*rng.uniform(.03,.35), by+rng.uniform(.009,.061)
                draw.line([point(bx,by),point(tx,ty)],color,rng.randint(3,9))
                draw.line([point(tx,ty),point(tx+.014,ty+.021)],'#F2E0BA',2)
    if tile==15:
        for ring in range(2):
            for j in range(11):
                a = j*math.tau/11+ring*.38
                d = math.cos(a)*(.45-.17*ring)
                h = (.55+.18*ring)+.15*math.sin(a)
                draw.polygon([point(.47,.09),point(.41+.58*d,.32),point(.5+d,h),
                              point(.59+.68*d,.39),point(.53,.08)],rng.choice(['#F08A99','#F9C7BA','#FFE9D8']))
        draw.ellipse([point(.39,.45),point(.61,.26)],'#F7C751')
    tile_im = im.resize((N,N),Image.Resampling.LANCZOS)
    place(tile, tile_im)


def meta():
    # Match the project's shared foliage importer, keyword set and URP Lit shader.
    nature = ASSETS.parent/'Nature'
    def guid(key):
        return uuid.uuid5(uuid.NAMESPACE_URL,'feicui-campus.local/rebuild/littoral/'+key).hex
    def put(path, text):
        path.write_text(text, 'utf8')
    def copy_meta(path, template, key):
        text = Path(str(template)+'.meta').read_text('utf8')
        old = text.split('guid: ')[1].splitlines()[0]
        put(Path(str(path)+'.meta'), text.replace(old,guid(key)))
        return old
    copy_meta(ASSETS, nature, 'folder')
    copy_meta(WORLD/'CampusLittoral.cs', WORLD/'CampusRebuiltNature.cs', 'script')
    base = 'LirenBotanicals'
    old = copy_meta(ASSETS/(base+'.png'), nature/'CampusFoliage.png', 'atlas')
    copy_meta(ASSETS/(base+'.mat'), nature/'CampusFoliageLit.mat', 'material')
    text = (nature/'CampusFoliageLit.mat').read_text('utf8')
    put(ASSETS/(base+'.mat'),text.replace('CampusFoliageLit',base).replace(old,guid('atlas')))
    template = (ASSETS.parent/'Roads/CampusLakesideWalk.fbx.meta').read_text('utf8')
    put(ASSETS/'LirenBeds.fbx.meta', f'''fileFormatVersion: 2
guid: {guid('beds')}
ModelImporter:
  serializedVersion: 24600
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {base}
    second: {{fileID: 2100000, guid: {guid('material')}, type: 2}}
  materials:
'''+template.split('  materials:\n',1)[1].replace('preserveHierarchy: 0','preserveHierarchy: 1'))


if __name__ == '__main__':
    ASSETS.mkdir(exist_ok=True)
    pads()
    ribbons()
    for tile in range(12,16):
        transparent_tile(tile)
    atlas.save(ASSETS/'LirenBotanicals.png')
    meta()
