"""Metric pavilion kit. Atlas rectangles use pixel units measured from the top left."""
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]
OUT = PROJECT / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Metro'
FINISHES = {
    'slate': '414F58', 'granite': 'ABB1AF', 'sand': 'D0CBBE', 'grip': 'DCAB43',
    'ink': '172932', 'steel': '99A9B0', 'bright': 'D6DEDE', 'pearl': 'E1E3DC',
    'jade': '73AC3E', 'pine': '21574B', 'roof': '61737C', 'shutter': '6B808B',
    'glass': '416572', 'smoke': '203B49', 'skylight': '73949A', 'gasket': '26323B',
}
# Each trim is padded independently for trilinear filtering.
TILES = {k: (i % 4*256 + 8, i//4*256 + 8, 240, 240) for i, k in enumerate(FINISHES)}
SIGNS = {}
for i in range(3):
    SIGNS['head'+str(i+1)] = (12, 12+i*232, 1600, 212)
    SIGNS['number'+str(i+1)] = (1640, 12+i*420, 392, 392)
    SIGNS['map'+str(i+1)] = (12+i*480, 716, 460, 716)
SIGNS.update(
    notice=(12, 1452, 936, 204),
    crossing=(12, 1676, 936, 168),
    towardsL=(12, 1864, 936, 168), towardsR=(972, 1864, 936, 168),
    gateL=(972, 1452, 1056, 184), gateR=(972, 1656, 1056, 184),
    lamp=(1940, 1870, 76, 148),
    stripe=(1460, 1280, 560, 140),
)
MATS = {
    # atlas, metal, gloss, luminance
    'MetroStone': ('MetroFinishes', .025, .24, 0),
    'MetroAlloy': ('MetroFinishes', .42, .61, 0),
    'MetroGlazing': ('MetroFinishes', .24, .81, 0),
    'MetroLightbox': ('MetroSigns', 0, .35, .52),
}
# Existing public pavement finishes. Keep their texture scale in metres.
PAVING = {'slabs': ('RoadWalkSlabs', 2.40), 'setts': ('RoadSetts', 2.16)}


def material(tile):
    if tile in PAVING:
        return PAVING[tile][0]
    if tile in SIGNS:
        return 'MetroLightbox'
    if tile in ('glass','smoke','skylight'):
        return 'MetroGlazing'
    return 'MetroStone' if tile in ('slate','granite','sand','grip','gasket') else 'MetroAlloy'


def guid(name):
    path = OUT if name == 'Metro' else OUT/name
    meta = path.with_name(path.name+'.meta')
    if meta.exists():
        return next(s[6:].strip() for s in meta.read_text('utf8').splitlines() if s.startswith('guid: '))
    return uuid5(NAMESPACE_URL, 'feicui-campus/metro/v1/'+name).hex
