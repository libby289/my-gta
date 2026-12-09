"""Validate every shipped mesh and its atlas bindings without opening Unity."""
import argparse
import math
from pathlib import Path
import re
import struct


PIVOT = (0.0, 0.25, 0.54)
LOD_COUNTS = {'WillowA':3, 'WillowB':3, 'BroadleafA':3, 'BroadleafB':3,
              'Shrub':3, 'Reed':3, 'SwanBody':2, 'SwanNeck':2}


def read_mesh(path):
    data = path.read_bytes()
    signature, vertices, indices = struct.unpack_from('<4sII', data)
    assert signature == b'FCM1' and 3 <= vertices <= 65535, path
    assert indices > 0 and indices % 3 == 0 and len(data) == 12 + 32*vertices + 2*indices, path
    low, high = [math.inf]*3, [-math.inf]*3
    for buffer in struct.iter_unpack('<8f', data[12:12+32*vertices]):
        assert all(math.isfinite(k) for k in buffer), path
        assert all(0.049/4 < k < 1-0.049/4 for k in buffer[6:]), (path, buffer[6:])
        assert abs(sum(c*c for c in buffer[3:6])-1) < .003, (path, buffer[3:6])
        for i in range(3):
            low[i] = min(low[i], buffer[i])
            high[i] = max(high[i], buffer[i])
    for a, b, c in struct.iter_unpack('<3H', data[12+32*vertices:]):
        assert a < vertices and b < vertices and c < vertices and a != b and b != c and c != a, path
    return indices // 3, low, high


def check_material(directory, name, dimension):
    png = directory/(name+'.png')
    header = png.read_bytes()[:29]
    assert header[:8] == b'\x89PNG\r\n\x1a\n'
    assert struct.unpack_from('>II', header, 16) == (dimension,dimension) and header[25] == 6, png
    meta = (directory/(png.name+'.meta')).read_text(encoding='utf-8')
    guid = re.search(r'^guid: (\w+)$', meta, re.M).group(1)
    material = (directory/(name+'Lit.mat')).read_text(encoding='utf-8')
    assert re.search(r'_BaseMap:\s+m_Texture:\s+\{fileID: 2800000, guid: '+guid, material), name
    if name == 'CampusFoliage':
        assert all(k in material for k in ('_ALPHATEST_ON','_AlphaClip: 1','_Cutoff: 0.43','_Cull: 0'))
        assert 'mipMapsPreserveCoverage: 1' in meta


def verify(directory):
    for shape, count in LOD_COUNTS.items():
        budgets = []
        for lod in range(count):
            path = directory / f'{shape}LOD{lod}.bytes'
            assert path.with_suffix('.bytes.meta').is_file(), path
            triangles, lower, upper = read_mesh(path)
            if shape == 'SwanNeck':
                world_low = [k+d for k,d in zip(lower,PIVOT)]
                world_high = [k+d for k,d in zip(upper,PIVOT)]
                assert .01 < world_low[1] < .09 and 1.46 < world_high[1] < 1.58, path
                assert 1.235 < world_high[2] < 1.255 and world_low[2] > .18, path
            elif shape == 'SwanBody':
                assert lower[1] < 0 < upper[1] and lower[2] < -1.2 and upper[2] > .78, path
            else:
                assert -.12 < lower[1] < .27 and upper[1] > .6, path
            budgets.append(triangles)
        assert all(a > b for a,b in zip(budgets,budgets[1:])), shape
        print(f'{shape:11s} ' + ' / '.join(f'{n:,}' for n in budgets))
    check_material(directory,'CampusFoliage',2048)
    check_material(directory,'SwanPlumage',1024)
    print('22 mesh buffers and both atlas bindings passed.')


if __name__ == '__main__':
    base = Path(__file__).resolve().parent.parents[2]
    default = base / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Nature'
    ap = argparse.ArgumentParser()
    ap.add_argument('directory', type=Path, nargs='?', default=default)
    verify(ap.parse_args().directory)
