"""Offline review plates from the saved PNGs, not Unity/Blender renders.
The cylinder, two-tone paint scheme and studio lights exist in the proof only.
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageOps

sys.dont_write_bytecode = True
from build_textures import HERE, GAME, N, byte, unit, bell


def read(key):
    return Image.open(GAME / (key+'.png'))


def font(size, bold=False):
    for face in (('segoeuib.ttf','DejaVuSans-Bold.ttf') if bold else ('consola.ttf','DejaVuSansMono.ttf')):
        try:
            return ImageFont.truetype(face, size)
        except OSError:
            pass
    return ImageFont.load_default(size)


def lin(rgb):
    return (np.array(rgb,'f')/255)**2.2


JADE = lin([19,130,154])
SILVER = lin([196,210,220])


def lookup(atlas, u, v):
    # Bilinear sampling at texel centers, including the two Repeat borders.
    i,j = np.floor(u).astype('i'),np.floor(v).astype('i')
    x,y = (u-i.astype('f'))[...,None],(v-j.astype('f'))[...,None]
    a = atlas[j%N,i%N]*(1-x)+atlas[j%N,(i+1)%N]*x
    b = atlas[(j+1)%N,i%N]*(1-x)+atlas[(j+1)%N,(i+1)%N]*x
    return ((a*(1-y)+b*y)/255).transpose(2,0,1)


def studio(t, u, blur):
    """Analytic strip lights and a warm floor bounce, broadened by the finish."""
    def soft(q):
        return .5+.5*np.tanh(q/blur)
    def box(d,w):
        return soft(d+w)-soft(d-w)
    sky = soft(t+.018)
    softbox = box(t-.47-.16*u,.125)*bell((u+.38)/.87)
    white = box(t-.088+.031*u,.013)*bell((u-.55)/1.23)
    fill = box(t+.78-.09*u,.083)*bell((u-.37)/1.19)
    broad = .13+.57*sky+sky*.58*bell((t-.5)/.73)
    env = broad[...,None]*np.array([.65,.86,1.09],'f')
    env += (5.3*softbox+3.4*white)[...,None]*np.array([1.08,1.06,1.02],'f')
    env += (1.48*fill)[...,None]*np.array([1,.84,.72],'f')
    return env


def swatch(atlas, center, size, scale, roll, radius, paint):
    """Orthographic sample of the finish on an obliquely viewed cylinder."""
    w,h = size
    img = np.empty((h,w,3),'u1')
    for start in range(0,h,80):
        end = min(h,start+80)
        y,x = np.ogrid[start:end,:w]
        x,y = x.astype('f')-w/2, y.astype('f')-h/2
        c,s = float(np.cos(roll)),float(np.sin(roll))
        u,v = x*c-y*s, x*s+y*c
        sn = np.clip(-v/radius,-.992,.992)
        cs = np.sqrt(1-sn*sn)
        eye, front = -.36,.93295
        tu = center[0]+scale*(u-eye*radius*(1-cs))/front
        tv = center[1]-scale*radius*np.arcsin(sn)
        if paint == 'glass':
            r,g,b,coat = lookup(atlas,tu,tv)
            nx,ny,nz = u*0,sn,cs
            reflect = (.057+.13*coat)[...,None]
            rough = .049+.65*(.95-coat)
            under = np.stack([r,g,b],axis=-1)**2.2*lin([12,52,70])
        else:
            value,m,sm,dx,dy,dz,ao,wear = lookup(atlas,tu,tv)
            dx,dy,dz = dx*2-1,dy*2-1,dz*2-1
            inv = 1/np.sqrt(dx*dx+dy*dy+dz*dz)
            nx,ny,nz = dx*inv,(dy*cs+dz*sn)*inv,(dz*cs-dy*sn)*inv
            rough = 1-sm
            color = SILVER if paint == 'silver' else JADE
            if paint == 'livery':
                # A sample paint mask, not part of the white albedo or any other map.
                band = tv-1326 + .144*np.maximum(tu-3030,0)
                accent = np.maximum(unit(62-abs(band)),unit(4-abs(band-91)))
                color = JADE+accent[...,None]*(SILVER-JADE)
            base = (value**2.2)[...,None]*(color+wear[...,None]*(SILVER-color))
            reflect = .036+m[...,None]*(base-.036)
            nl = unit(.28*nx+.75*ny+.58*nz)
            under = base*((1-m)*(.38+.62*nl)*ao)[...,None]
        nv = unit(eye*nx+front*nz)
        reflect = reflect+(1-reflect)*((1-nv)**5)[...,None]
        angle = np.arctan2(2*nv*ny,2*nv*nz-front)
        along = u/(w/2)+.35*nx
        angle += .16*along-.046*along**2
        light = studio(angle,along,.012+1.54*rough**2)
        if paint == 'glass':
            rgb = under+reflect*light*coat[...,None]
        else:
            spec = (reflect*light)*(ao*(1-.4*rough))[...,None]
            coat = .043*studio(angle,along,.029+.44*rough**2)
            rgb = under+spec+coat*(ao**2*sm)[...,None]
        # Shoulder roll-off and sRGB output. No sharpening or painted detail in post.
        z = rgb*.79
        mapped = unit(z*(2.51*z+.03)/(z*(2.43*z+.59)+.14))
        img[start:end] = byte(255*mapped**(1/2.2))
    return Image.fromarray(img)


def beauty():
    atlas = np.empty((N,N,8),'u1')
    for key,src,dst in [('Albedo',0,0),('MetallicSmoothness',0,1),('MetallicSmoothness',3,2),
                        ('Normal',slice(None),slice(3,6)),('AO',1,6),('Wear',0,7)]:
        atlas[...,dst] = np.asarray(read(key))[...,src]
    result = Image.new('RGB',(1920,1480),'#0b151c')
    result.paste(swatch(atlas,(2680,979),(1920,960),.97,.185,1110,'livery'))
    result.paste(swatch(atlas,(2054,2626),(632,440),.60,-.21,463,'silver'),(0,972))
    result.paste(swatch(atlas,(826,2034),(632,440),.91,.12,647,'jade'),(644,972))
    del atlas
    result.paste(swatch(np.asarray(read('Glass')),(1770,1622),(632,440),1.48,.21,461,'glass'),(1288,972))
    labels = ImageDraw.Draw(result)
    for i,caption in enumerate(['01   /   SATIN SILVER','02   /   JADE BLUE','03   /   CANOPY COAT']):
        labels.text((644*i+21,1445),caption,anchor='lm',font=font(21),fill='#bed8df')
    result.save(HERE/'JadeJet.jpg', quality=96, subsampling=0)


BG, INK, DIM, ACCENT = '#0b151c', '#edf5f7', '#a9bdc6', '#57decd'


def sheet(size, title, subtitle):
    im = Image.new('RGB',size,BG)
    draw = ImageDraw.Draw(im)
    draw.text((36,44),'JADEJET',font=font(29,True),anchor='lm',fill=ACCENT)
    draw.text((177,44),title,font=font(29,True),anchor='lm',fill=INK)
    draw.text((size[0]-36,44),subtitle,font=font(18),anchor='rm',fill=DIM)
    draw.line((36,85,size[0]-36,85), fill='#30515a',width=2)
    return im,draw


def channels():
    im,draw = sheet((1944,982),'Surface channels','4096 x 4096    /    1:1 SOURCE CROPS')
    for i,(name,channel,caption) in enumerate([
        ('Albedo',None,'RGB   /   sRGB'), ('Normal',None,'XYZ   /   +Y'),
        ('AO','G','G   /   Linear'), ('Wear','R','R   /   Linear'),
        ('MetallicSmoothness','R','R   /   Metal'), ('MetallicSmoothness','A','A   /   Smooth'),
        ('Glass',None,'RGB   /   sRGB'), ('Glass','A','A   /   180-248*')]):
        x,y = 36+i%4*474,114+i//4*409
        cx,cy = (1770,1622) if name == 'Glass' else (876,2012)
        with read(name) as source:
            a = source.crop((cx-225,cy-168,cx+225,cy+168))
        a = a.getchannel(channel) if channel else a.convert('RGB')
        if name=='Glass' and channel=='A':
            a = a.point(lambda v:(v-180)*255/68)
        im.paste(a,(x,y))
        draw.text((x,y+361),name,anchor='lm',font=font(20,True),fill=INK)
        draw.text((x+450,y+361),caption,anchor='rm',font=font(17),fill=ACCENT)
    draw.text((36,945),'* Glass A is shown with expanded contrast. It modulates clear-coat reflection, not opacity.',
              font=font(18),anchor='lm',fill=DIM)
    im.save(HERE/'proof.png',compress_level=8)


def layout():
    im,draw = sheet((1888,1224),'Skin layout','4.00 m REPEAT    /    1024 px PER METRE')
    with read('Albedo') as src:
        base = src.getchannel('R')
    # Expanded contrast at left only. Area samples on the right deliberately use
    # the source's full range, to review whether the paint remains clean at distance.
    plan = base.resize((1064,1064),Image.Resampling.LANCZOS)
    im.paste(ImageOps.autocontrast(plan,cutoff=(.01,.02)),(36,112))
    draw.text((36,1199),'01   /   Single repeat, contrast expanded',anchor='lm',font=font(18),fill=DIM)
    tile = base.resize((360,360),Image.Resampling.BOX)
    for i in range(2):
        for j in range(2):
            im.paste(tile,(1132+360*i,112+360*j))
    draw.text((1132,855),'02   /   2 x 2 repeats, source tones',anchor='lm',font=font(18),fill=DIM)
    # A real wrapped service door: the image ends 29 px below its centre.
    xy = np.ix_(np.arange(-144,144)%N, np.arange(262,982))
    strip = Image.fromarray(np.asarray(base)[xy])
    im.paste(strip,(1132,888))
    for x in (1122,1852):
        draw.rectangle((x,1031,x+9,1033),fill=ACCENT)
    draw.text((1132,1199),'03   /   V join at markers, 1:1',anchor='lm',font=font(18),fill=DIM)
    im.save(HERE/'layout.png',compress_level=8)


if __name__ == '__main__':
    beauty()
    channels()
    layout()
