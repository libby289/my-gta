"""Read actual FBX (never opens a running Blender scene)."""
from pathlib import Path
import sys

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
DEST = HERE.parents[2] / "FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Architecture"
MODEL = DEST / "FCX_sport.fbx"

def read(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False, use_anim=False)
    bpy.context.view_layer.update()

def describe(obj):
    print(obj.name, obj.type, obj.parent.name if obj.parent else '-', [tuple(round(c,6) for c in row) for row in obj.matrix_world])
    if obj.type == 'MESH':
        me=obj.data
        me.calc_loop_triangles()
        print(len(me.vertices),len(me.loop_triangles),obj.bound_box[0][:],obj.bound_box[6][:],[mat.name for mat in me.materials])
        for i, mat in enumerate(me.materials):
            pts = [me.vertices[j].co for p in me.polygons if p.material_index==i for j in p.vertices if abs(me.vertices[j].co.x)<6 and me.vertices[j].co.y < -23 and me.vertices[j].co.z < 4.4]
            if pts:
                print(mat.name,[[round(x,4) for x in (min(k),max(k))] for k in zip(*pts)])
if __name__ == '__main__':
    read(MODEL)
    for part in bpy.context.scene.objects:
        describe(part)
