"""Produce opaque, mip-padded metro signage and mineral/metal swatches. Run with Python + Pillow + NumPy."""
from pathlib import Path
import sys

sys.dont_write_bytecode = True
from PIL import Image, ImageFont, ImageDraw, ImageOps
import numpy as np
from palette import OUT, TILES, SIGNS, FINISHES

FONT = Path('C:/Windows/Fonts')
WHITE, NAVY, LIME, GREEN, MOSS = '#F9FBF4', '#112835', '#94CC50', '#467F27', '#214D44'
AMBER, PALE = '#FFD375', '#CEE0DC'


def text(draw, box, label, ink=WHITE, font='msyhbd.ttc'):
    x,y,w,h = box
    f = ImageFont.truetype(str(FONT/font), h)
    a,b,c,d = f.getbbox(label)
    f = ImageFont.truetype(str(FONT/font), max(1,round(h*min(w/(c-a),h/(d-b)))))
    a,b,c,d = f.getbbox(label)
    draw.text((round(x+(w-c-a)/2),round(y+(h-d-b)/2)),label,ink,font=f)


def arrow(draw, x, y, r, sign, color):
    draw.line((x-sign*r,y,x+sign*r,y),color, round(.33*r))
    draw.line([(x+sign*.14*r,y-r*.86),(x+sign*r,y),(x+sign*.14*r,y+r*.86)],color,
              round(.35*r),joint='curve')


def line3(d, x, y, r):
    d.ellipse((x-r,y-r,x+r,y+r),LIME)
    text(d,(x-r//2,y-round(.66*r),r,round(r*1.32)), '3',NAVY,'arialbd.ttf')


def header(d, n):
    d.rectangle((0,0,1599,11),LIME)
    line3(d,105,111,76)
    text(d,(210,43,166,74),'号线')
    text(d,(215,137,156,32),'LINE 3',PALE,'arialbd.ttf')
    d.rectangle((406,44,408,180),'#9CAFB4')
    text(d,(440,36,856,100),'工大翡翠湖校区站')
    text(d,(449,154,834,37),'G O N G D A F E I C U I H U X I A O Q U',PALE,'arial.ttf')
    d.rectangle((1330,12,1599,212),LIME)
    text(d,(1350,45,101,132),n,NAVY,'arialbd.ttf')
    text(d,(1460,58,115,55),'号口',NAVY)
    text(d,(1465,133,108,24),'EXIT',NAVY,'arialbd.ttf')


def number(d,n):
    d.rectangle((0,0,392,270),LIME)
    text(d,(46,27,300,211),n,NAVY,'arialbd.ttf')
    text(d,(15,292,362,74),'出入口   EXIT')


def map_panel(d, n):
    # North up. Simplified bends taken from OSM, no invented crosswalks or fares.
    d.rectangle((0,0,460,716),'#F3F1E9')
    d.rectangle((0,0,460,95),MOSS)
    text(d,(14,12,330,38),'南门周边步行导览')
    text(d,(12,59,329,21),'SOUTH GATE   /   VICINITY',PALE,'arialbd.ttf')
    d.rectangle((363,0,459,95),LIME)
    text(d,(378,14,64,66),n,NAVY,'arialbd.ttf')

    def xy(x,z):
        return round(229+(x-171)*2.02),round(292-(z+454)*2.02)
    def poly(pts):
        return [xy(*p) for p in pts]
    d.rectangle((0,96,459,504),'#E1E6DD')
    d.polygon([(0,96),(457,96)]+poly([(205,-384),(186,-390),(160,-389),
               (153,-397),(116,-433),(119,-453),(111,-462),(116,-466),(73,-506)])+[(0,457)],'#B7D3B4')
    route1 = [(-10,490),*poly([(108,-514),(171,-455),(198,-431)]),(468,116)]
    route2 = [xy(144,-417),xy(179,-456),(465,486)]
    for ink,width in (('#C1C9C5',35),('#FEFEFA',29)):
        for p in (route1,route2):
            d.line(p,ink,width,joint='curve')
    text(d,(17,115,211,29),'合肥工业大学',MOSS)
    text(d,(15,155,150,24),'翡翠湖校区',MOSS)
    gx,gy = xy(137,-413)
    d.line(poly([(124,-426),(150,-400)]),MOSS,11)
    text(d,(gx-110,gy-23,67,29),'南门',NAVY)
    text(d,(12,gy+46,125,20),'SOUTH GATE',MOSS,'arialbd.ttf')
    text(d,(21,337,102,27),'翡翠路',NAVY)
    text(d,(331,423,114,27),'锦绣大道',NAVY)
    d.polygon([(423,107),(411,145),(423,138),(435,145)],NAVY)
    text(d,(413,149,20,19),'N',NAVY,'arialbd.ttf')
    for i,p in enumerate([(240,-456),(133,-537),(184,-398)],1):
        x,y=xy(*p)
        here=str(i)==n
        if here:
            d.ellipse((x-32,y-32,x+32,y+32),'#E19824')
            text(d,(x+34,y-10,102,22) if i==3 else (x-54,y-59,108,23),'当前位置',NAVY)
        d.ellipse((x-23,y-23,x+23,y+23),NAVY if here else GREEN,WHITE,3)
        text(d,(x-16,y-13,32,26),str(i),WHITE,'arialbd.ttf')
    text(d,(211,469,235,21),'方位示意 · 非导航路线',NAVY,'msyh.ttc')
    text(d,(12,529,436,39),'南门同侧  ·  沿校围栏步行' if n=='3' else '南门在道路对侧',MOSS)
    text(d,(15,585,430,27),'请沿站口外侧通行' if n=='3' else '请按现场指引从过街设施通行',NAVY)
    d.rectangle((0,633,459,715),NAVY)
    text(d,(10,647,440,28),'外观展示   /   不提供乘车服务',AMBER)
    text(d,(7,686,446,16),'© OpenStreetMap contributors   ·   ODbL',PALE,'arial.ttf')

def draw_sign(k, im):
    d = ImageDraw.Draw(im)
    if k.startswith('head'):
        header(d,k[-1])
    elif k.startswith('number'):
        number(d,k[-1])
    elif k.startswith('map'):
        map_panel(d,k[-1])
    elif k=='lamp':
        d.rectangle((0,0,*im.size),'#FFEFC7')
    elif k=='notice':
        d.rectangle((1,1,934,202),outline=AMBER,width=7)
        d.ellipse((36,39,162,165),fill='#D54C36')
        d.rectangle((54,89,144,115),fill=WHITE)
        text(d,(199,29,701,80),'仅供展示 · 不可乘车',AMBER)
        text(d,(202,134,694,31),'EXTERIOR ONLY     /     NO ENTRY',WHITE,'arialbd.ttf')
    elif k=='stripe':
        d.rectangle((0,0,560,140),LIME)
        text(d,(8,12,544,58),'合肥轨道交通',NAVY)
        text(d,(12,88,536,31),'H E F E I    M E T R O',NAVY,'arialbd.ttf')
    elif k=='crossing':
        text(d,(15,16,906,73),'校园南门在道路对侧')
        text(d,(13,109,910,36),'请按现场过街指引通行',AMBER)
    else:
        right=k.endswith('R')
        gate=k.startswith('gate')
        x=(848 if not gate else 974) if right else 82
        arrow(d,x,86,53,1 if right else -1,LIME)
        start=18 if right else 160
        if gate:
            line3(d,start+70,91,62)
            text(d,(start+155,21,688,71),'工大翡翠湖校区站')
            text(d,(start+147,109,703,42),'3 号口   ·   步行约 40 m   ·   仅供展示',PALE)
        else:
            text(d,(start,14,756,76),'合肥工业大学南门')
            text(d,(start,111,752,36),'沿围栏步行   /   HFUT  SOUTH GATE',PALE)


def signage():
    atlas = Image.new('RGB',(2048,2048),NAVY)
    for name,(x,y,w,h) in SIGNS.items():
        tile = Image.new('RGB',(w,h),NAVY)
        draw_sign(name,tile)
        atlas.paste(Image.fromarray(np.pad(np.asarray(tile),((8,8),(8,8),(0,0)),mode='edge')),(x-8,y-8))
    atlas.save(OUT/'MetroSigns.png')


def finishes():
    rng = np.random.default_rng(321)
    atlas = Image.new('RGB',(1024,1024))
    yy,xx = np.mgrid[0:256,0:256]/255
    for key,(x,y,_,_) in TILES.items():
        c = np.array(list(bytes.fromhex(FINISHES[key])),float)
        grain = rng.normal(size=xx.shape)
        if key in ('slate','granite','sand','grip'):
            mineral = np.asarray(Image.fromarray(rng.normal(0,6,(88,88)).astype('f')).resize((256,256),Image.Resampling.BICUBIC))
            tint = grain*6 + mineral + (grain>1.6)*18 - (grain< -1.2)*16
        elif key in ('glass','skylight','smoke'):
            # A restrained reflection and screen-printed frit band in smoke-coloured glass.
            horizon = np.clip(1.1-yy*1.48,.05,1)
            tint = 50*horizon-25 + 7*np.sin(5*xx+3*yy) + grain*1.8
            tint += (np.abs(xx+yy*.34-.48)<.06)*7 + (np.abs(xx+yy*.34-.56)<.009)*8
            if key=='glass':
                dots=(np.arange(256)%5==0)
                tint += ((yy>.53)&(yy<.61)&dots[None,:]&dots[:,None])*125
                tint += (np.abs(yy-.628)<.007)*65
        else:
            tint = grain*1.6 + rng.normal(size=(256,1))*1.9+5*np.sin(4.8*xx+yy*2)
            if key=='shutter':
                tint += 6*np.cos(10*yy)-12*abs(xx-.5)
        pixels = np.clip(c[None,None,:]+tint[:,:,None],0,255).astype('uint8')
        atlas.paste(Image.fromarray(pixels),(x-8,y-8))
    atlas.save(OUT/'MetroFinishes.png')


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True)
    signage()
    finishes()
