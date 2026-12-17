"""Export a two-mesh copy. The saved editable model is never joined on disk."""
from pathlib import Path
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from workshop import SOURCE, STAGE


def export():
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE), load_ui=False, use_scripts=False)
    bpy.ops.object.select_all(action='DESELECT')
    ctx = bpy.context
    origin = bpy.data.objects.new('FCX_sport', None)
    ctx.scene.collection.objects.link(origin)
    origin.empty_display_type = 'PLAIN_AXES'
    output = [origin]
    for name in ('Shell', 'Fittings'):
        parts = sorted((o for o in ctx.scene.objects if o.get('export') == name),key=lambda o:o.name)
        if not parts:
            raise ValueError(f'No meshes for {name}')
        bpy.ops.object.select_all(action='DESELECT')
        for ob in parts:
            if ob.type!='MESH' or ob.hide_get() or not ob.visible_get():
                raise ValueError(f'Expected a visible mesh: {ob.name}')
            ob.select_set(True)
            ctx.view_layer.objects.active = ob
            if ob.modifiers:
                bpy.ops.object.convert(target='MESH')
        ob = ctx.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        ob.name = ob.data.name = name
        ob.parent = origin
        output.append(ob)
        if ob.data.validate(verbose=True):
            raise ValueError(f'Invalid mesh {name}')
        ob.data.calc_loop_triangles()
        print(name, len(ob.data.loop_triangles),'tris,',len(ob.material_slots),'materials')
    bpy.ops.object.select_all(action='DESELECT')
    for ob in output:
        ob.select_set(True)
    ctx.view_layer.objects.active = origin
    status = bpy.ops.export_scene.fbx(
        filepath=str(STAGE), use_selection=True, axis_forward='-Z', axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS', add_leaf_bones=False,
        object_types={'EMPTY','MESH'}, mesh_smooth_type='OFF', bake_anim=False,
        use_mesh_modifiers=False, embed_textures=False, path_mode='STRIP')
    if status != {'FINISHED'}:
        raise RuntimeError(status)


if __name__ == '__main__':
    export()
