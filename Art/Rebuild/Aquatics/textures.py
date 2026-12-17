"""Generate original textures for the east pool. Run with Python, Pillow and NumPy."""
import sys
sys.dont_write_bytecode = True
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from palette import CHIPS, SIGNS

HERE = Path(__file__).resolve().parent
GAME = HERE.parents[2]/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Aquatics'
FONT = 'C:/Windows/Fonts/msyhbd.ttc'
rng = np.random.default_rng(325191847)

def write(name, data):
    img = Image.fromarray(np.clip(data, 0, 255).round().astype(np.uint8))
    img.save(GAME/(name+'.png'), compress_level=9)

def atlas():
    image = Image.new('RGB', (1024, 1024), '#E7E4D5')
    draw = ImageDraw.Draw(image)
    for i, tint in enumerate(CHIPS.values()):
        x, y = 128*(i % 8), 128*(i // 8)
        draw.rectangle((x, y, x+127, y+127), '#'+tint)
    # Rasterize just the labels. No font file or reference photography in the assets.
    def text(x, y, msg, h, colour):
        font = ImageFont.truetype(FONT, h)
        l, t, r, b = font.getbbox(msg)
        draw.text((x-(r+l)/2, y-(t+b)/2), msg, colour, font=font)
    def waves(x,y,w,amp,n,c,thickness):
        for j in range(n):
            line = [(x+i, y+j*amp*2.2+amp*np.sin(2*np.pi*2*i/w)) for i in range(w+1)]
            draw.line(line, c, width=thickness, joint='curve')

    cream, blue, dark, red = '#F9F1DD', '#1C4D73', '#19374B', '#BE3D30'
    draw.rectangle((0,384,1023,574), blue)
    draw.rectangle((27,409,996,547), outline='#9ECABA', width=3)
    for x in (94,764):
        waves(x,461,162,8,3,'#A1CFCC',5)
    for x, glyph in zip((360,512,664),'游泳池'):
        text(x,475,glyph,100,cream)
    draw.rectangle(SIGNS['closed'],cream)
    draw.rounded_rectangle((21,597,601,791),radius=14,outline=red,width=7)
    draw.ellipse((87,625,130,668), dark)
    draw.line([(109,674),(109,714),(83,748)], dark, width=16)
    draw.line([(109,692),(139,745)],dark,width=16)
    draw.line([(74,712),(110,678),(147,700)],dark,width=13)
    draw.ellipse((39,618,185,764),outline=red,width=15)
    draw.line((59,639,165,745),red,width=15)
    text(390,690,'禁止入内',89,dark)
    draw.rectangle((624,574,1023,815),'#EDBA4D')
    draw.rectangle((646,596,1004,792), outline=dark,width=6)
    draw.polygon([(724,616),(654,754),(794,754)],dark)
    draw.polygon([(724,640),(671,744),(777,744)],'#EDBA4D')
    draw.ellipse((717,662,736,681),dark)
    draw.line([(748,698),(730,687),(710,702),(700,685)],dark,width=9)
    waves(693,718,65,4,2,dark,5)
    text(892,656,'当心',65,dark)
    text(892,733,'落水',65,dark)
    # A metre of pool overflow grille with transverse slots and a recessed lip.
    draw.rectangle((0,816,1023,1023),'#C1C1B3')
    for x in range(12,1012,25):
        draw.rectangle((x,839,x+24,1005),fill='#D9D8C8')
        draw.line((x+1,839,x+1,1005),fill='#F7F0DA',width=3)
        for y in (854,926):
            draw.rounded_rectangle((x+8,y,x+18,y+63),5,'#667573')
            draw.rounded_rectangle((x+9,y+1,x+17,y+58),4,'#3C5051')
    rgb = np.array(image, dtype=float)
    grain = rng.normal(0, 1, (1024, 1024))
    grain[:384] *= 2.6
    for i in (7,8,10,11,22):
        row, col = divmod(i,8)
        grain[row*128:(row+1)*128,col*128:(col+1)*128] *= 2.5
    write('AqKit_Albedo',rgb+grain[...,None])

def stone():
    # Four staggered modules per two metres. All offsets and derivatives wrap.
    size = 512
    y,x = np.indices((size,size))
    tile = (x+64*((y//128)%2))%size
    d = np.minimum.reduce([tile%128,127-tile%128,y%128,127-y%128])
    chips = rng.normal(0, 1, (size,size))
    fill = np.clip((d+chips*.22-.1)/2.15, 0, 1)
    beds = rng.uniform(-1,1,(4,4))[y//128,tile//128]
    cloud = np.sin((x-2*y)*np.pi*2/size)*np.cos((x*2+y)*np.pi*2/size)
    grain = rng.normal(0, 5, (size,size)) + 4*cloud + 8*beds + 6*chips
    speckle = (chips>1.8)*14.0-(chips<-1.65)*19.0
    rgb = np.array([202,194,176])+np.expand_dims(grain+speckle,2)
    rgb = rgb*fill[...,None]+(1-fill[...,None])*np.array([124,125,115])
    write('AqDeck_Albedo', rgb)
    h = fill*(.0038+beds*.0007+.00028*chips+.000012*speckle)
    dx,dy = [(np.roll(h,1,k)-np.roll(h,-1,k))*(size/4) for k in (1,0)]
    n = np.stack((dx,dy,np.ones_like(dx)),2)
    write('AqDeck_Normal',127.5+127.5*n/np.linalg.norm(n,axis=2,keepdims=True))

def ripple():
    # Repeatable wind ripples. R,G store the slope, B stores a caustic mask.
    size = 512
    y,x = np.indices((size,size))*2*np.pi/size
    height = np.zeros_like(x)
    for n in range(40):
        i,j = rng.integers(-14,15,2)
        phase = rng.uniform(0,2*np.pi)
        height += np.sin(i*x+j*y+phase)/max(1,np.hypot(i,j))
    dx,dy = [(np.roll(height,1,k)-np.roll(height,-1,k)) for k in (1,0)]
    focal = np.zeros_like(height)
    # Approximate light concentration by projecting a periodic grid of refracted rays.
    for spread in (5.,8.,11.):
        j,i = np.indices(dx.shape)
        u,v = (i+dx*spread*11)%size, (j+dy*spread*11)%size
        a,b = np.floor(u).astype(int), np.floor(v).astype(int)
        for m,n in ((0,0),(0,1),(1,0),(1,1)):
            np.add.at(focal,((b+n)%size,(a+m)%size),(1-abs(u-a-m))*(1-abs(v-b-n)))
    for axis in (0,1,0,1):
        focal=(np.roll(focal,1,axis)+2*focal+np.roll(focal,-1,axis))*.25
    write('AqRipple',np.stack((127.5+dx*490,127.5+dy*490,(focal-.9)*27),axis=2))

if __name__ == '__main__':
    GAME.mkdir(parents=True,exist_ok=True)
    atlas()
    stone()
    ripple()
