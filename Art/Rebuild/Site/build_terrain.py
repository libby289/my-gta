"""Build the playable shoreline and a separate OSM survey view in Blender."""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

SOURCE = Path(__file__).resolve().parent
REPO = SOURCE.parents[2]
GAME = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Site'
PREVIEWS = REPO / 'Previews/Rebuild/Site'
SITE = json.loads((SOURCE / 'game_site.json').read_text(encoding='utf-8'))
REFERENCE = json.loads((SOURCE / 'osm_feicui_reference.geojson').read_text(encoding='utf-8'))
WATERLINE = -.58


def coordinate_axis(limit, first, last):
    values = [-limit]
    for start, end, spacing in ((-limit, first, 5), (first, last, 1.72), (last, limit, 5)):
        step_count = math.ceil((end - start) / spacing)
        values.extend(np.linspace(start, end, step_count + 1)[1:])
    return np.array(values)


def signed_distance(points, east, north):
    distance = np.full(east.shape, np.inf)
    inside = np.zeros(east.shape, dtype=bool)
    for (x, y), (u, v) in zip(points, points[1:] + points[:1]):
        dx, dy = u-x, v-y
        t = np.clip(((east-x)*dx + (north-y)*dy) / max(dx*dx + dy*dy, 1e-6), 0, 1)
        distance = np.minimum(distance, (east-x-t*dx)**2 + (north-y-t*dy)**2)
        if v != y:
            inside ^= ((y > north) != (v > north)) & (east < x+(north-y)*dx/dy)
    return np.sqrt(distance) * np.where(inside, -1, 1)


def smoothstep(t):
    t = np.clip(t, 0, 1)
    return t*t*(3-2*t)


def material(name, srgb, flat=False):
    data = bpy.data.materials.new(name)
    rgb = [((c+.055)/1.055)**2.4 if c>.04045 else c/12.92
           for c in [int(srgb[i:i+2],16)/255 for i in (0,2,4)]]
    data.diffuse_color = (*rgb, 1)
    data.use_nodes = True
    nodes = data.node_tree.nodes
    shader = nodes.get('Principled BSDF')
    if flat:
        shader = nodes.new('ShaderNodeEmission')
        shader.inputs['Color'].default_value = data.diffuse_color
        data.node_tree.links.new(shader.outputs[0], nodes.get('Material Output').inputs['Surface'])
    else:
        shader.inputs['Base Color'].default_value = data.diffuse_color
    return data, shader


def mesh(scene, name, points, faces, mat, uv=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(points, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    if mat:
        data.materials.append(mat)
    if uv is not None:
        loop_uv = np.asarray(uv,dtype=np.float32)[[entry.vertex_index for entry in data.loops]]
        data.uv_layers.new(name='UVMap').uv.foreach_set('vector', loop_uv.reshape(-1))
    return obj


def export(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(GAME/(obj.name+'.fbx')), use_selection=True,
        bake_anim=False, add_leaf_bones=False, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
    print(obj.name, len(obj.data.vertices), 'vertices,', len(obj.data.polygons), 'triangles')


def build_terrain(scene):
    shore, island = SITE['shore'], SITE['island']
    x, y = np.array(shore).T
    east = coordinate_axis(702, np.min(x)-12, np.max(x)+12)
    north = coordinate_axis(690, np.min(y)-12, np.max(y)+12)
    west = SITE.get('jadeTerrain')
    if west:
        east = np.r_[west['seam'],east[east > west['seam']+1.]]
    grid_east, grid_north = np.meshgrid(east, north)
    distance = signed_distance(shore,grid_east,grid_north)
    distance = np.maximum(distance,-signed_distance(island,grid_east,grid_north))
    up = np.where(distance>=0, WATERLINE-WATERLINE*smoothstep(distance/3.25),
                  WATERLINE+(-1.82-WATERLINE)*smoothstep(-distance/5.4))
    planar = np.column_stack([grid_east.ravel(),grid_north.ravel()])
    xyz = np.column_stack([planar, up.ravel()])
    nx = len(east)
    faces = []
    lake_faces = []
    remap = {}
    lake_vertices = []
    lake_uv = []
    shore_distance = distance.ravel()
    for i in range(len(north)-1):
        for j in range(nx-1):
            sw = i*nx+j
            for face in ((sw,sw+nx+1,sw+nx), (sw,sw+1,sw+nx+1)):
                faces.append(face)
                if all(shore_distance[k]>=0 for k in face):
                    continue
                for k in face:
                    if k in remap: continue
                    remap[k] = len(lake_vertices)
                    lake_vertices.append((*planar[k],WATERLINE))
                    lake_uv.append((min(1,max(0,1+shore_distance[k]/4.1)),0))
                lake_faces.append(tuple(remap[k] for k in face))
    if west:
        # Both meshes meet on the same flat datum at the western seam.
        offset = len(xyz)
        xyz = np.vstack([xyz,west['vertices']])
        planar = xyz[:,:2]
        faces.extend(tuple(offset+i for i in face) for face in west['faces'])
    grass, _ = material('Runtime grass preview','87906D')
    water, shader = material('Runtime water preview','487878')
    shader.inputs['Metallic'].default_value = .24
    shader.inputs['Roughness'].default_value = .28
    ground = mesh(scene,'CampusTerrain',xyz,faces,grass,planar)
    for tri in ground.data.polygons:
        tri.use_smooth = True
    ground['Data source'] = 'ODbL game_site.json / CampusOsmShoreline'
    lake = mesh(scene,'CampusWaterline',lake_vertices,lake_faces,water,lake_uv)
    lake['Data source'] = ground['Data source']
    export(ground)
    export(lake)


def survey(scene):
    # WGS84 east/north projected relative to a local campus origin. Authoring aid in its own scene.
    projection = 111195 * math.cos(math.radians(31.77148))
    def metre(point, z):
        return ((point[0] - 117.19785) * projection, (point[1] - 31.77148) * 111195, z)

    colors = {kind: material('OSM '+kind, shade, True)[0] for kind,shade in {
        'campus':'192F30','lake':'27677D','island':'34554F','building':'A7B7B5',
        'plaza':'E0BA8F','sports':'627B53','path':'527779','bridge':'DCA772','gate':'D89264',
        'background':'102127','text':'E3EDE9','muted':'A0C2BA'}.items()}
    levels = {'campus':0.,'lake':.1,'island':.2,'sports':.24,'building':.28,'plaza':.31,
              'path':.36,'bridge':.46,'gate':.52}
    mesh(scene,'Survey sheet',[(-820,-665,-1),(840,-665,-1),(840,706,-1),(-820,706,-1)],[(0,1,2,3)],colors['background'])
    for item in REFERENCE['features']:
        properties, geo = item['properties'], item['geometry']
        kind = properties['kind']
        label = properties.get('name') or properties['osm']
        coords = geo['coordinates']
        z = levels[kind]
        if geo['type']=='Polygon':
            v=[metre(p,z) for p in coords[0][:-1]]
            vecs=[Vector(p) for p in v]
            faces=[tuple(i if isinstance(i,int) else vecs.index(i) for i in f) for f in tessellate_polygon([vecs])]
            model=mesh(scene,label,v,faces,colors[kind])
        elif geo['type']=='LineString':
            data=bpy.data.curves.new(label,'CURVE')
            data.dimensions='3D'
            data.bevel_depth=2.4 if kind=='bridge' else 1.42
            data.bevel_resolution=0
            spline=data.splines.new('POLY'); spline.points.add(len(coords)-1)
            for out,coordinate in zip(spline.points,coords): out.co=(*metre(coordinate,z),1)
            data.materials.append(colors[kind]); model=bpy.data.objects.new(label,data); scene.collection.objects.link(model)
        else:
            x,y,z=metre(coords,z)
            p=[(x+9*math.cos(a),y+9*math.sin(a),z) for a in np.linspace(0,2*math.pi,13)[:-1]]
            model=mesh(scene,label,p,[tuple(range(len(p)))],colors[kind])
        model['OSM feature']=properties['osm']
        model['OSM version']=properties['version']

    def label(body, position, size, which='text'):
        data=bpy.data.curves.new(body,'FONT'); data.body=body; data.size=size
        data.materials.append(colors[which]); obj=bpy.data.objects.new(body,data)
        scene.collection.objects.link(obj); obj.location=(*position,.8)
    label('FEICUI CAMPUS',(-656,594),52)
    label('HEFEI UNIVERSITY OF TECHNOLOGY  /  OPENSTREETMAP SURVEY',(-652,552),19,'muted')
    label('N', (615,545),31)
    mesh(scene,'North arrow',[(616,515,.8),(628,542,.8),(640,515,.8),(628,521,.8)],[(0,1,2,3)],colors['text'])
    for start,end in [(480,530),(580,630)]:
        mesh(scene,'Scale bar',[(start,-548,.8),(end,-548,.8),(end,-543,.8),(start,-543,.8)],[(0,1,2,3)],colors['text'])
    mesh(scene,'Scale bar middle',[(530,-548,.8),(580,-548,.8),(580,-543,.8),(530,-543,.8)],[(0,1,2,3)],colors['path'])
    label('0          50         100       150 m',(472,-571),15,'muted')
    legend=[('building','Mapped buildings'),('lake','Liren Lake'),('sports','Sport'),('bridge','Bridge')]
    for i,(kind,title) in enumerate(legend):
        x=-652+i*205
        mesh(scene,title,[(x,-493,.8),(x+21,-493,.8),(x+21,-472,.8),(x,-472,.8)],[(0,1,2,3)],colors[kind])
        label(title,(x+29,-490),18,'muted')
    label('Map data © OpenStreetMap contributors  /  openstreetmap.org/copyright',(-652,-558),18,'muted')
    label('Local projection from WGS84  ·  indexed reference features  ·  campus boundaries and paths',(-652,-590),17,'muted')
    camera=bpy.data.objects.new('North-up',bpy.data.cameras.new('North-up'))
    scene.collection.objects.link(camera); camera.location=(8,27,1200)
    camera.data.type='ORTHO'; camera.data.ortho_scale=1440; camera.data.clip_end=2500
    scene.camera=camera
    scene.render.engine='BLENDER_EEVEE'
    scene.render.resolution_x=1368; scene.render.resolution_y=1224
    scene.render.resolution_percentage=100
    scene.view_settings.view_transform='Standard'
    scene.render.image_settings.file_format='PNG'
    scene.render.filepath=str(PREVIEWS/'openstreetmap_reference.png')
    scene['Attribution']='© OpenStreetMap contributors, ODbL 1.0. See REFERENCES.md.'


if __name__ == '__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    playable = bpy.context.scene
    playable.name = '01 | Playable terrain and waterline'
    build_terrain(playable)
    reference = bpy.data.scenes.new('02 | Georeferenced OSM study')
    survey(reference)
    notes = bpy.data.texts.new('SOURCE.txt')
    notes.write('Feicui Campus shoreline\n© OpenStreetMap contributors · ODbL 1.0\n'
                'See REFERENCES.md and fit_site.py. Runtime elevation is authored.\n'
                'Use the scene selector for the separate georeferenced survey study.\n')
    bpy.context.window.scene = reference
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.region_3d.view_perspective='CAMERA'
                space.overlay.show_overlays=False
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'FeicuiTerrain.blend'),compress=True)
    if '--render' in sys.argv:
        bpy.ops.render.render(write_still=True)
