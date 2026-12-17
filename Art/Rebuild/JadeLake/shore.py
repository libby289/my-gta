"""Exact shoreline interchange for the independent Jade Lake assets.
Coordinates © OpenStreetMap contributors, ODbL 1.0. See README.md.
"""
from pathlib import Path
import json
import sys

HERE = Path(__file__).resolve().parent
GAME = HERE.parents[2] / 'FeicuiCampus'
ASSETS = GAME / 'Assets/FeicuiCampus'
DEST = ASSETS / 'Resources/Rebuild/JadeLake'
CS = ASSETS / 'Scripts/World/CampusJadeLake.cs'
SURVEY = HERE.parent / 'Survey'
sys.path[:0] = [str(SURVEY/'research'), str(GAME/'Logs/Survey/packages')]
from survey_geo import load, ORIGIN
from shapely import Polygon, LinearRing
from shapely.geometry.polygon import orient


def features():
    _, elements = load()
    return {(e.type, e.id): e for e in elements}


def outline(elements):
    e = elements['relation', 1300837]
    assert e.tags['water'] == 'reservoir' and e.tags['name'] == '翡翠湖'
    assert [s for s,_ in e.poly] == [1,-1] and all(LinearRing(r).is_simple and r[0]==r[-1] for _,r in e.poly)
    shape = orient(Polygon(e.poly[0][1], [e.poly[1][1]]), sign=-1)
    assert shape.is_valid and abs(shape.area - 621800.41) < .01
    def ring(seq):
        return [[round(x,4),round(z,4)] for x,z in list(seq.coords)[:-1]]
    return dict(source='© OpenStreetMap contributors / ODbL 1.0', relation=e.id,
                originLonLat=ORIGIN, axes='XZ metres, implicit closure, outer CW, island CCW',
                outer=ring(shape.exterior), island=ring(shape.interiors[0]))


def arrays(data):
    result = []
    for key in ('outer','island'):
        result += ['        internal static readonly Vector2[] '+key.title()+' =', '        {']
        points = [f'new Vector2({x:.4f}f, {z:.4f}f)' for x,z in data[key]]
        for i in range(0,len(points),3):
            result.append('            '+', '.join(points[i:i+3])+',')
        result.append('        };')
    return '\n'.join(result)


if __name__ == '__main__':
    data = outline(features())
    path = HERE / 'shore.json'
    path.write_text(json.dumps(data,ensure_ascii=False,separators=(',',':'))+'\n','utf8')
    if CS.exists():
        start = '        // BEGIN surveyed rings\n'
        end = '        // END surveyed rings'
        code = CS.read_text('utf8')
        assert code.count(start)==1 and code.count(end)==1
        new = code.split(start)[0]+start+arrays(data)+'\n'+end+code.split(end)[1]
        if new != code:
            CS.write_text(new,'utf8')
    print(path.name, len(data['outer']),len(data['island']),Polygon(data['outer'],[data['island']]).area)
