"""Read-only checks of the on-disk PNGs and importers. No Editor or Blender needed."""
import argparse
import re
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
from build_textures import ASSETS, GAME, MAPS, N, airframe, glass


def importer(key):
    srgb, alpha, fmt = MAPS[key]
    text = (GAME/(key+'.png.meta')).read_text(encoding='utf-8-sig')
    assert 'TextureImporter:' in text, key
    common, settings = text.split('  platformSettings:',1)
    expected = dict(enableMipMap=1, sRGBTexture=srgb, textureType=int(key=='Normal'),
                    maxTextureSize=N, wrapU=0, wrapV=0, filterMode=2, aniso=8,
                    convertToNormalMap=0, flipGreenChannel=0, isReadable=0,
                    alphaUsage=alpha, alphaIsTransparency=0)
    for name,value in expected.items():
        assert re.search(rf'(?m)^ +{name}: {value}$',common), (key,name)
    targets = {section.splitlines()[0]:section for section in settings.split('buildTarget: ')[1:]}
    for name,codec,override in [('DefaultTexturePlatform',-1,0), ('Standalone',fmt,1)]:
        for field in [f'maxTextureSize: {N}',f'textureFormat: {codec}',f'overridden: {override}']:
            assert '    '+field in targets[name].splitlines(),(key,name,field)
    return re.search(r'(?m)^guid: ([0-9a-f]{32})$',text)[1]


def pixels(name, im):
    a = np.asarray(im)
    assert a.dtype == np.uint8
    # Opposite borders are neighbouring texels, NOT copies of one another. The
    # latch across the V join has real derivatives, so test average step per channel.
    du = abs(a[:,0].astype('f')-a[:,-1]).mean(axis=0).max()
    dv = abs(a[0].astype('f')-a[-1]).mean(axis=0).max()
    assert max(du,dv)<1.25,(name,du,dv)
    r,g,b = [a[...,k] for k in range(3)]
    if name in ('Albedo','AO','Wear'):
        assert np.array_equal(r,g) and np.array_equal(g,b)
    if name == 'Albedo':
        mip = np.asarray(im.getchannel('R').resize((128,128),Image.Resampling.BOX))
        assert r[170,2000]<153 and r[200,2000]>235
        assert mip.mean()>242 and mip.std()<8
        print(f'  128px box reduction: mean {mip.mean():.2f}, std {mip.std():.2f}')
    elif name == 'Normal':
        # The frame at x=1074 and rail at y=170 are grooves, not ridges.
        assert r[1030,1073]>150 and r[1030,1075]<105
        assert g[169,2000]<105 and g[171,2000]>150 and b.min()>190
        err = 0
        for y in range(0,N,128):
            n = a[y:y+128].astype('f')/127.5-1
            err = max(err,abs(np.sqrt(np.sum(n*n,axis=2))-1).max())
        assert err<.007,err
        print(f'  tangent +Y, maximum unit length error {err:.6f}')
    elif name == 'MetallicSmoothness':
        assert not g.any() and not b.any()
        assert r[170,2000]<105 and 152<r.mean()<165
        assert a[170,2000,3]<155 and 185<a[...,3].mean()<200
    elif name == 'AO':
        assert g[170,2000]<140 and g[200,2000]==255
        # A single physical door, either side of the V wrap; uninterrupted U rails.
        assert g[4012,761]<145 and g[26,761]<145
        assert np.array_equal(g[:,0],g[:,-1])
    elif name == 'Wear':
        coverage = (r>=128).mean()*100
        assert 0.05<coverage<.8 and r.max()>=245
        print(f'  wear >= 0.5: {coverage:.3f}% of tile')
    elif name == 'Glass':
        coat = a[...,3]
        assert r.mean()>240 and b.mean()>g.mean()>r.mean()
        assert 235<coat.mean()<245 and coat.min()<200 and coat.max()>242
    print(f'{name:21s} {im.mode:4s}   edge step U/V {du:.3f}/{dv:.3f}   {im.getextrema()}')


def verify(rebuild=False):
    expected = {k+suffix for k in MAPS for suffix in ('.png','.png.meta')}
    assert {p.name for p in GAME.iterdir()} == expected, 'Check contents of '+str(GAME)
    guids = {importer(key):key for key in MAPS}
    assert len(guids) == len(MAPS)
    for p in ASSETS.rglob('*.meta'):
        with p.open('rb') as f:
            guid = re.search(rb'(?m)^guid: ([0-9a-f]{32})', f.read(160))
        if guid and guid[1].decode() in guids:
            assert p == GAME/(guids[guid[1].decode()]+'.png.meta'), 'GUID collision: '+str(p)
    reference = airframe() if rebuild else {}
    total = 0
    for key,(_,alpha,_) in MAPS.items():
        src = GAME/(key+'.png')
        total += src.stat().st_size
        with Image.open(src) as img:
            assert img.format=='PNG' and img.size==(N,N)
            assert img.mode == ('RGBA' if alpha else 'RGB')
            img.verify()
        with Image.open(src) as img:
            pixels(key,img)
            if rebuild:
                new = glass() if key=='Glass' else reference.pop(key)
                assert np.array_equal(new, np.asarray(img if new.ndim==3 else img.getchannel('R'))), key
    print(f'OK: 6 x 4K, {total/1048576:.2f} MiB; 6 importers and unique GUIDs.'
          + (' Pixel-for-pixel rebuild verified.' if rebuild else ''))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--rebuild',action='store_true',help='also compare with a new in-memory build')
    verify(parser.parse_args().rebuild)
