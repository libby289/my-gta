"""Read the published assemblies back into Blender, independent of the generator."""
import json
import math
import re
from pathlib import Path

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
OUT = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Gates'
NAMES = ('NorthTwo', 'Guangyulan', 'Huancui', 'EastTrack', 'FeicuiWall', 'Jinxiu')


def guid(path):
    text = Path(str(path) + '.meta').read_text('utf8')
    return re.search(r'(?m)^guid: ([a-f0-9]{32})$', text)[1]


def check_layout(name):
    layout = json.loads((OUT / (name + 'Layout.json')).read_text('utf8'))
    for box in layout['fixtures']:
        assert all(math.isfinite(v) and v > 0 for v in box['size'].values()), box
        assert all(math.isfinite(v) for v in box['center'].values()), box
        assert math.isfinite(box['yaw']), box
    for wash in layout['washes']:
        a, b = wash['origin'], wash['target']
        distance = math.sqrt(sum((a[k] - b[k]) ** 2 for k in 'xyz'))
        assert 0 < distance < wash['reach'] and wash['power'] > 0, wash
    if name == 'NorthTwo':
        spans = []
        for f in layout['fixtures']:
            if f['name'] not in ('Masonry', 'Iron leaf'):
                continue
            center, size = f['center'], f['size']
            assert abs(center['z']) < size['z'] / 2 and f['yaw'] == 0, f
            assert center['y'] - size['y'] / 2 < .1 and size['y'] > 2.2, f
            spans.append((center['x'] - size['x'] / 2, center['x'] + size['x'] / 2))
        assert len(spans) == 6, spans
        end = -4.28
        for left, right in sorted(spans):
            assert left - end < .06, (left, end)
            end = max(end, right)
        assert end >= 4.28
    return layout


def check_fbx(name, source_bounds):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx = OUT / (name + '.fbx')
    bpy.ops.import_scene.fbx(filepath=str(fbx), use_image_search=False)
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    mesh = obj.data
    assert not mesh.validate(verbose=True), name
    assert mesh.uv_layers.active and len(mesh.polygons) > 100, name
    points = np.array([(obj.matrix_world @ v.co)[:] for v in mesh.vertices])
    assert np.isfinite(points).all()
    bounds = np.array([points.min(0), points.max(0)])
    assert np.allclose(bounds, source_bounds, atol=.001), (name, bounds, source_bounds)
    meta = Path(str(fbx) + '.meta').read_text('utf8')
    remaps = dict(re.findall(r'name: (\w+)\n    second: \{fileID: 2100000, guid: (\w+),', meta))
    assert set(remaps) == {m.name for m in mesh.materials}, (name, remaps)
    for material, uid in remaps.items():
        asset, = [p / (material + '.mat') for p in (OUT, OUT.parent/'Portal', OUT.parent/'Roads')
                  if (p / (material + '.mat')).is_file()]
        assert guid(asset) == uid, asset
    if name == 'Guangyulan':
        # Sample the paint vertices from just below the paint down to the substrate.
        tree = BVHTree.FromPolygons(points.tolist(), [p.vertices[:] for p in mesh.polygons])
        paint = mesh.materials.find('DanxiaOchre')
        ids = {i for p in mesh.polygons if p.material_index == paint for i in p.vertices}
        assert ids
        for i in ids:
            x, y, _ = points[i]
            _, _, face, _ = tree.ray_cast((x, y, .078), (0, 0, -1), .01)
            assert face is not None and mesh.materials[mesh.polygons[face].material_index].name == 'RoadAsphalt', (x, y)
    layout = check_layout(name)
    mesh.calc_loop_triangles()
    print(f"{name}: {len(mesh.loop_triangles)} tris, {len(remaps)} materials, "
          f"{len(layout['fixtures'])} fixtures, {len(layout['trees'])} tree anchors", flush=True)


if __name__ == '__main__':
    if not bpy.app.background:
        raise RuntimeError('Run this readback in a separate background Blender process.')
    bpy.ops.wm.open_mainfile(filepath=str(HERE / 'Perimeter.blend'), load_ui=False)
    source = {}
    for key in NAMES:
        # The source groups are laid out side by side. Each part has the same local pivot.
        group = bpy.data.collections[key]
        assert len({tuple(o.location) for o in group.objects}) == 1, key
        pts = np.array([v.co[:] for o in group.objects for v in o.data.vertices])
        source[key] = [pts.min(0), pts.max(0)]
    resources = [p for p in OUT.iterdir() if p.suffix in ('.json', '.mat', '.fbx')]
    assert len({guid(p) for p in resources}) == len(resources)
    for key in NAMES:
        check_fbx(key, source[key])
    print('PASS: six assemblies round-tripped, materials resolved, closed gate and road marking checked.')
