"""Draw the service enamel, inset prints and small object swatches. Requires Pillow 10+."""
from functools import lru_cache
from pathlib import Path
import json
import math
import random
from PIL import Image, ImageDraw, ImageFont, ImageColor, ImageEnhance

HERE = Path(__file__).resolve().parent
TARGET = HERE.parents[2] / "FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Services"
FONTS = Path("C:/Windows/Fonts")
SIZE = 2048
paper = "#F6F1DC"
ink = "#1E393F"
metal = "#DEC98B"
seed = random.Random(3177148)
atlas = Image.new("RGB", (SIZE, SIZE), ink)
light = Image.new("RGB", atlas.size)
rects = {}
colours = {
    "ink": "#243A3D", "bronze": "#A68A59", "aluminium": "#9CA49B", "oak": "#B88859",
    "maple": "#D4AE7B", "edge": "#ECD8AD", "shade": "#263334", "slate": "#486775",
    "jade": "#3E7262", "lake": "#2B7384", "grape": "#647F45", "olive": "#94A456",
    "leaf": "#386C53", "stem": "#709454", "clay": "#B66045", "ochre": "#DB9F49",
    "peel": "#EF9334", "apple": "#AABD4D", "red": "#A74934", "teal": "#5B9D99",
    "milk": "#EFEAD4", "ice": "#B4D0CB", "cream": "#FFF2CD", "lamp": "#FFE2AC",
    "mail": "#356750", "kraft": "#BB8D60", "tape": "#DDB986", "linen": "#BFBFAA",
    "blue": "#3D657D", "back": "#364F50", "wine": "#794844", "moss": "#506B54",
}


@lru_cache(None)
def font(size, face):
    return ImageFont.truetype(str(FONTS / {"bold": "msyhbd.ttc", "cn": "msyh.ttc",
                                           "latin": "bahnschrift.ttf"}[face]), size)


def label(d, box, value, size, colour, face="bold", align="center", tracking=0):
    """Centre the actual ink bounds, including the descenders, inside the engraved area."""
    a, b, c, e = box
    pieces = list(value) if tracking else [value]
    while True:
        ft = font(size, face)
        extent = [ft.getbbox(s) for s in pieces]
        advance = sum(ft.getlength(s) for s in pieces) + tracking * (len(pieces) - 1)
        top = min(q[1] for q in extent)
        bottom = max(q[3] for q in extent)
        if (advance <= c-a and bottom-top <= e-b) or size < 8:
            break
        size -= 1
    x = (a+c-advance)/2 if align == "center" else a
    for part in pieces:
        d.text((round(x), round((b+e-top-bottom)/2)), part, fill=colour, font=ft)
        x += ft.getlength(part) + tracking


def put(name, x, y, image, radiance=.19):
    # Pad each UV island with its own edge colour before Unity generates mipmaps.
    w, h = image.size
    assert x >= 6 and y >= 6 and x+w+6 <= SIZE and y+h+6 <= SIZE
    assert all(x+w+12 <= a or a+c+12 <= x or y+h+12 <= b or b+d+12 <= y
               for a,b,c,d in rects.values())
    rects[name] = (x, y, w, h)
    for target, tile in ((atlas, image), (light, ImageEnhance.Brightness(image).enhance(radiance))):
        target.paste(tile, (x, y))
        for iy in [0, h-1]:
            target.paste(tile.crop((0, iy, w, iy+1)).resize((w,6)), (x, y-6 if iy==0 else y+h))
        for ix in [0, w-1]:
            base = x+ix
            side = target.crop((base,y-6,base+1,y+h+6)).resize((6,h+12))
            target.paste(side, (x-6 if ix==0 else x+w, y-6))


def pictogram(d, service, x, y):
    def line(points, width=8):
        d.line([(x+u,y+v) for u,v in points], paper, width, joint="curve")
    if service == "Clinic":
        # Heart and a sprouting leaf. No cross or institutional emblem.
        line([(-1,54),(-57,1),(-63,-19),(-55,-37),(-38,-46),(-20,-44),(0,-28),
              (20,-44),(38,-46),(55,-37),(63,-19),(57,1),(-1,54)])
        line([(-46,1),(-19,1),(-7,-15),(6,16),(17,1),(46,1)],6)
    elif service == "Market":
        line([(-63,-16),(63,-16),(45,43),(-45,43),(-63,-16)])
        line([(-45,-18),(-17,-57)])
        line([(45,-18),(17,-57)])
        for i in (-25,0,25):
            line([(i,-1),(i,25)],7)
    elif service == "Post":
        d.rounded_rectangle((x-62,y-43,x+62,y+43),9,outline=paper,width=8)
        line([(-57,-36),(0,7),(57,-36)],7)
        for i in (-1,1):
            line([(i*58,36),(i*21,-7)],6)
    else:
        for i in (-1,1):
            line([(0,45),(0,-35),(22*i,-46),(58*i,-41),(58*i,35),(22*i,33),(0,45)])
            line([(14*i,-19),(27*i,-24),(44*i,-22)],5)


def fascia(name, title, en, accent, subtitle, row):
    w, h = 2016, 224
    base = ImageColor.getrgb(accent)
    im = Image.new("RGB", (w,h))
    d = ImageDraw.Draw(im)
    for y in range(h):
        # Soft cylinder-rolled enamel at the top and bottom.
        tone = 1.0 + .087*math.sin(y/h*math.pi) - .09*y/h + seed.uniform(-.012,.012)
        d.line((0,y,w,y),tuple(int(c*tone) for c in base))
    # Repeated reed and ripple motif at the quiet end of the sign.
    for i in range(6):
        d.line([(x, int(174 + 17*i - 35*math.sin((x-1560)*.009)))
                for x in range(1530,2020,3)],tuple(int(c*1.27) for c in base),3)
    pictogram(d,name,164,111)
    d.line((288,50,288,174),metal,3)
    label(d,(339,26,1008,198),title,133,paper,tracking=25)
    label(d,(1070,56,1850,117),en,55,paper,"latin","left",6)
    label(d,(1072,139,1860,179),subtitle,35,"#ECE5BD","cn","left",10)
    put(name,16,16+row*256,im,.53)


def landscape(d, x, y, w, h, autumn=False):
    # The white sail and steps at Dongfeng Square, drawn in silhouette from local references.
    def points(q):
        return [(x+int(a*w),y+int(b*h)) for a,b in q]
    d.rectangle((x,y,x+w,y+h),fill="#BDDACF" if not autumn else "#E9D9B6")
    sun = x+int(w*.76)
    d.ellipse((sun-w*.085,y+h*.09,sun+w*.085,y+h*.09+w*.17),"#F7EFC4" if not autumn else "#DB9756")
    for j in range(8):
        a=x+int(w*j/8)
        b=y+int(h*(.39+.06*math.cos(j*1.9)))
        d.rectangle((a,b,a+int(w*.115),y+h*.63),"#809C90")
        for k in range(3):
            d.rectangle((a+3,b+5+k*6,a+int(w*.10),b+7+k*6),"#BCD1C0")
    for j in range(26):
        a=x+w*(j+.5)/26
        r=seed.randint(6,15)
        d.ellipse((max(x,a-r),y+h*.56-r,min(x+w,a+r),y+h*.63),
                  seed.choice(["#5C8062","#789451","#3C725B"] if not autumn else ["#B77643","#AE9352","#57785F"]))
    d.rectangle((x,y+h*.62,x+w,y+h),"#46838D")
    for j in range(4):
        d.rectangle((x+w*.14-j*5,y+h*.57+j*5,x+w*.86+j*5,y+h*.57+4+j*5),"#B55B3A")
    for j in range(3):
        u=.18+j*.212
        d.line(points([(u,.55),(u+.105,.17),(u+.209,.55)]),"#F9F2D7",3)
        d.polygon(points([(u,.52),(u+.06,.435),(u+.105,.17),(u+.143,.413),(u+.21,.52),(u+.10,.473)]),"#FFF7DE")
    for j in range(20):
        a=seed.random()*.91
        b=seed.uniform(.74,.99)
        d.line(points([(a,b),(a+.085,b)]),seed.choice(["#C2CFAB","#74AAAC","#508F99"]),2)


def postcard(d, bridge):
    """Three low arches and swans, or the library clock tower against the sunset."""
    sky,water=("#C3DCD7","#539194") if bridge else ("#F1BC8E","#547E86")
    d.rectangle((8,8,374,159),sky)
    d.ellipse((279,18,320,59),"#FFF2CB")
    if not bridge:
        d.ellipse((63,52,349,110),"#DBC8A6")
        d.rectangle((64,64,348,109),"#D6C6A9")
        d.rectangle((73,67,336,96),"#507986")
        for x in range(78,332,18):
            d.line((x,66,x,96),"#D9D2B5",3)
        d.rectangle((93,30,121,107),"#F8D39E")
        d.rectangle((93,33,115,93),"#566977")
        d.ellipse((96,42,112,58),paper)
        d.line((104,44,104,50,109,53),ink,2)
        d.rectangle((89,25,125,33),"#415867")
        d.line((108,10,108,25),ink,2)
    for i in range(34):
        x=11+i*11
        y=seed.randint(39,67) if bridge else seed.randint(89,106)
        d.rectangle((x, y, x+1,114),ink)
        d.ellipse((max(8,x-15),y-17,min(x+15,374),y+17),
                  seed.choice(["#608557","#3A6658","#89A35F","#AE9541"]))
    d.rectangle((8,107,374,159),water)
    if bridge:
        def deck(x):
            return int(60+23*((x-191)/180)**2)
        pts=[(x,deck(x)) for x in range(8,375)]
        d.polygon(pts+[(374,110),(8,110)],"#B1A889")
        d.line(pts,paper,6)
        d.line([(x,y-10) for x,y in pts],paper,3)
        for x in range(11,374,14):
            d.line((x,deck(x),x,deck(x)-15),paper,3)
        for x,r in [(78,44),(191,53),(304,44)]:
            d.pieslice((x-r,deck(x)+12,x+r,220-deck(x)-12),180,360,ink)
        for x,y in [(243,140),(276,129)]:
            d.ellipse((x-9,y-3,x+8,y+2),ink)
            d.line((x-7,y,x-8,y-11,x-11,y-11),ink,3)
            d.point((x-13,y-10),"#D57645")
    for i in range(26):
        x,y=seed.randint(9,336),seed.randint(113,157)
        d.line((x,y,x+seed.randint(5,27),y),"#A4BFB1",1)
    label(d,(10,163,371,192),("白鹭桥" if bridge else "图书馆")+"    /    翡翠湖校区",18,ink,"cn",tracking=2)


def print_sheet(key, heading, detail, tone, ix):
    im = Image.new("RGB", (316,430),paper)
    d=ImageDraw.Draw(im)
    d.rectangle((0,0,316,11),tone)
    label(d,(24,35,290,90),heading,47,tone,tracking=5)
    label(d,(18,106,296,136),detail,24,ink,"cn")
    if key in ("walk","read","card"):
        landscape(d,18,164,280,183,key=="read")
    elif key=="fruit":
        d.rectangle((20,156,296,346),"#E7CCA0")
        for x,y,r,c in [(86,256,49,"#E19238"),(225,241,47,"#97A74B"),(150,278,52,"#D87736")]:
            d.ellipse((x-r,y-r,x+r,y+r),c)
            d.line((x,y-r+3,x-6,y-r-14),ink,5)
            d.ellipse((x,y-r-15,x+35,y-r+1),"#35664B")
            d.arc((x-r+11,y-r+11,x+r-11,y+r-11),190,255,paper,4)
    elif key=="rest":
        d.rectangle((18,161,298,346),"#325571")
        d.ellipse((117,185,247,315),"#F7D99D")
        d.ellipse((160,168,267,283),"#325571")
        for j in range(23):
            a,b=seed.randint(24,108),seed.randint(171,330)
            d.ellipse((a-2,b-2,a+2,b+2),paper)
    else:
        d.rectangle((18,161,298,346),"#ABD1CA")
        d.polygon([(100,198),(216,198),(200,315),(117,315)],fill=paper)
        d.polygon([(116,243),(201,236),(192,304),(125,304)],fill=tone)
        d.line([(156,266),(174,180),(205,169)],"#D47F4A",7)
    label(d,(12,363,304,406),"翡翠湖校区",22,tone,"cn",tracking=8)
    put(key,26+ix*336,1037,im,.44 if key in ("walk","rest","water") else .31)


def jacket(n, title, colour):
    im=Image.new("RGB",(138,198),colour)
    d=ImageDraw.Draw(im)
    d.rectangle((0,0,6,199),ink)
    d.rectangle((15,12,126,16),metal)
    label(d,(11,30,136,65),title,27,paper)
    if n%3==0:
        for j in range(5):
            d.line([(x,round(119+13*j+15*math.sin(x/19))) for x in range(9,139)],paper,2)
    elif n%3==1:
        for j in range(3):
            d.polygon([(71,80+j*13),(121,112+j*13),(71,145+j*13),(21,112+j*13)],outline=paper,width=2)
    else:
        for j in range(6):
            d.ellipse((21+j*10,86,71+j*10,176),outline=paper,width=2)
    put("cover"+str(n),12+n*153,1482,im)


def main():
    TARGET.mkdir(parents=True,exist_ok=True)
    fascia("Clinic","校医院","CAMPUS CLINIC","#22637A","健康宣传",0)
    fascia("Post","邮政服务","POSTAL SERVICES","#286153","信件与明信片",1)
    fascia("Market","教育超市","CAMPUS MARKET","#506D3A","校园生活",2)
    fascia("Books","书店","BOOKSHOP","#345D68","教材与阅读",3)
    for i, args in enumerate([
        ("walk","湖畔慢行","学习间隙，起身走一走","#246F77"),
        ("rest","规律作息","放下屏幕，安心入眠","#3D607E"),
        ("fruit","时令鲜果","一日三餐  ·  四时风物","#446C44"),
        ("read","湖畔书讯","在字里行间，看见四季","#755448"),
        ("card","校园明信片","一封信，一段湖边时光","#396454"),
        ("water","及时饮水","运动前后，记得补水","#2B7185")]):
        print_sheet(*args,i)
    for i,(topic,tint) in enumerate(zip(("高等数学","工程制图","大学物理","线性代数","大学英语","电路基础","材料力学","建筑设计"),
                                        ("blue","wine","lake","grape","clay","slate","jade","moss"))):
        jacket(i,topic,colours[tint])
    for i in range(2):
        im=Image.new("RGB",(382,198),paper)
        d=ImageDraw.Draw(im)
        postcard(d,i==0)
        put("view"+str(i),1240+400*i,1482,im)
    for i,title in enumerate(("个人护理","文具用品","饮用水","校园来信","健康宣传","教材选读","时令鲜果","明信片")):
        im=Image.new("RGB",(238,80),paper)
        d=ImageDraw.Draw(im)
        d.rectangle((0,0,11,80),colours["jade"])
        label(d,(16,4,229,76),title,42,ink,tracking=4)
        put("tag"+str(i),9+i*256,1696,im,.24)
    for i,(key,tint) in enumerate(colours.items()):
        im=Image.new("RGB",(112,110),tint)
        d=ImageDraw.Draw(im)
        rgb=ImageColor.getrgb(tint)
        for y in range(110):
            if key in ("maple","oak","kraft"):
                amp=1+seed.uniform(-.045,.045)+.026*math.sin(y*.69)
            else:
                amp=.91+.09*math.sin((y+11)/132*math.pi)
            d.line((0,y,112,y),tuple(round(c*amp) for c in rgb))
        put(key,8+(i%16)*128,1798+(i//16)*128,im, 1.12 if key=="lamp" else .18)
    atlas.save(TARGET/"ServiceEnamel.png")
    light.save(TARGET/"ServiceLight.png")
    (HERE/"tiles.json").write_text(json.dumps(rects,indent=1)+"\n",encoding="utf8")


if __name__ == "__main__":
    main()
