"""Rig the supplied Milk Frog GLB in Blender 5.3 and export the character for Unity."""
import argparse
import json
from math import cos, pi, sin, sqrt, tau
from pathlib import Path
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
ASSETS = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/MilkFrog'
PREVIEWS = REPO / 'Previews/Rebuild/MilkFrog'
FPS = 30
X, Z = Vector((1, 0, 0)), Vector((0, 0, 1))
SIDES = (('L', 1), ('R', -1))


def smooth(start, end, value):
    t = min(1., max(0., (value - start) / (end - start)))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def setup_armature(body):
    data = bpy.data.armatures.new('MilkFrog Skeleton')
    rig = bpy.data.objects.new('MilkFrog_Rig', data)
    bpy.context.collection.objects.link(rig)
    rig.show_in_front = True
    data.display_type = 'OCTAHEDRAL'
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')

    def joint(name, head, tail, parent=None, deform=True):
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        bone.use_deform = deform
        if parent:
            bone.parent = data.edit_bones[parent]
        return bone

    joint('Root', (0, 0, 0), (0, 0, .13), deform=False)
    joint('Hips', (0, .026, .325), (0, .026, .438), 'Root')
    joint('Spine', (0, .026, .438), (0, .028, .584), 'Hips')
    joint('Chest', (0, .028, .584), (0, .034, .743), 'Spine')
    joint('Head', (0, .034, .743), (0, -.053, .958), 'Chest')
    joint('Belly', (0, -.063, .473), (0, -.063, .594), 'Spine')
    joint('SmileUpper', (0, -.124, .861), (0, -.124, .882), 'Head')
    joint('SmileLower', (0, -.124, .853), (0, -.124, .874), 'Head')
    for side, sign in SIDES:
        def point(x, y, z):
            return (sign * x, y, z)

        shoulder, elbow = point(.173, .023, .698), point(.333, .016, .689)
        wrist, tip = point(.474, .016, .687), point(.551, .005, .685)
        hip, knee = point(.092, .018, .297), point(.121, -.017, .166)
        ankle, toe = point(.142, .031, .059), point(.194, -.034, .024)
        joint(f'Clavicle.{side}', point(.086, .031, .719), shoulder, 'Chest')
        joint(f'UpperArm.{side}', shoulder, elbow, f'Clavicle.{side}')
        joint(f'Forearm.{side}', elbow, wrist, f'UpperArm.{side}')
        joint(f'Hand.{side}', wrist, tip, f'Forearm.{side}')
        joint(f'Thigh.{side}', hip, knee, 'Hips')
        joint(f'Shin.{side}', knee, ankle, f'Thigh.{side}')
        joint(f'Foot.{side}', ankle, toe, f'Shin.{side}')
        joint(f'Toes.{side}', toe, point(.229, -.059, .027), f'Foot.{side}')
        joint(f'Eye.{side}', point(.064, -.111, .918), point(.064, -.111, .951), 'Head')
    bpy.ops.object.mode_set(mode='OBJECT')

    for group_name, names in (
        ('Body', ('Root', 'Hips', 'Spine', 'Chest', 'Head', 'Belly')),
        ('Arms', ('Clavicle', 'UpperArm', 'Forearm', 'Hand')),
        ('Legs', ('Thigh', 'Shin', 'Foot', 'Toes')),
        ('Face', ('Eye', 'SmileUpper', 'SmileLower')),
    ):
        collection = data.collections.new(group_name)
        for bone in data.bones:
            if bone.name.split('.')[0] in names:
                collection.assign(bone)
                bone.color.palette = {'Body': 'THEME04', 'Arms': 'THEME03', 'Legs': 'THEME02', 'Face': 'THEME09'}[group_name]

    groups = {bone.name: body.vertex_groups.new(name=bone.name) for bone in data.bones if bone.use_deform}
    for vert in body.data.vertices:
        x, y, z = vert.co
        ax, side = abs(x), 'L' if x >= 0 else 'R'
        into_spine = smooth(.30, .455, z)
        into_chest = smooth(.495, .65, z)
        into_head = smooth(.739, .832, z)
        weights = {
            'Hips': 1 - into_spine,
            'Spine': into_spine * (1 - into_chest),
            'Chest': into_spine * into_chest * (1 - into_head),
            'Head': into_spine * into_chest * into_head,
        }

        def overlay(alpha, target):
            if alpha <= .0001:
                return
            for group in weights:
                weights[group] *= 1 - alpha
            for group, weight in target.items():
                weights[group] = weights.get(group, 0) + alpha * weight

        belly = (smooth(.324, .415, z) * (1 - smooth(.547, .65, z)) * smooth(.024, .153, -y))
        overlay(.71 * belly, {'Belly': 1.})
        arm = smooth(.137, .235, ax) * smooth(.565, .63, z) * (1 - smooth(.747, .808, z))
        upper = smooth(.149, .223, ax)
        lower = smooth(.287, .371, ax)
        hand = smooth(.444, .517, ax)
        overlay(arm, {f'Clavicle.{side}': 1 - upper, f'UpperArm.{side}': upper * (1 - lower),
                      f'Forearm.{side}': upper * lower * (1 - hand), f'Hand.{side}': upper * lower * hand})
        leg = (1 - smooth(.218, .333, z)) * smooth(.017, .068, ax)
        shin = 1 - smooth(.121, .203, z)
        foot = 1 - smooth(.042, .083, z)
        toe = smooth(.005, .054, -y) * smooth(.151, .206, ax)
        overlay(leg, {f'Thigh.{side}': 1 - shin, f'Shin.{side}': shin * (1 - foot),
                      f'Foot.{side}': shin * foot * (1 - .8 * toe), f'Toes.{side}': shin * foot * .8 * toe})
        eye_distance = sqrt(((ax - .064) / .033) ** 2 + ((z - .916) / .036) ** 2)
        overlay((1 - smooth(.46, 1., eye_distance)) * smooth(.055, .102, -y), {f'Eye.{side}': 1.})
        smile_distance = sqrt((ax / .058) ** 2 + ((z - .856) / .031) ** 2)
        upper_lip = smooth(.851, .860, z)
        overlay((1 - smooth(.26, 1., smile_distance)) * smooth(.085, .129, -y),
                {'SmileUpper': upper_lip, 'SmileLower': 1 - upper_lip})

        strongest = sorted(((name, w) for name, w in weights.items() if w > .001), key=lambda item: -item[1])[:4]
        total = sum(w for _, w in strongest)
        for name, weight in strongest:
            groups[name].add([vert.index], weight / total, 'REPLACE')

    body.parent = rig
    deform = body.modifiers.new('Milk Frog skin', 'ARMATURE')
    deform.object = rig
    # Linear skinning matches the Unity FBX player. Weight normalization is limited to four joints.
    deform.use_deform_preserve_volume = False
    return rig


class Motion:
    def __init__(self, rig):
        self.rig = rig
        self.pose = rig.pose.bones
        self.rest = {b.name: b.bone.matrix_local.copy() for b in self.pose}
        self.unparented = {b.name: (self.rest[b.parent.name].inverted() @ self.rest[b.name]
                                    if b.parent else self.rest[b.name]) for b in self.pose}
        self.solved = {}
        self.channels = {}
        self.previous = {}
        for bone in self.pose:
            bone.rotation_mode = 'QUATERNION'

    def apply(self, name, rotation=None, offset=None, scale=(1, 1, 1), absolute=False):
        bone = self.pose[name]
        parent = self.solved[bone.parent.name] if bone.parent else Matrix.Identity(4)
        base = parent @ self.unparented[name]
        base_rotation = base.to_quaternion()
        if rotation is None:
            local_rotation = Quaternion()
        elif absolute:
            local_rotation = base_rotation.inverted() @ rotation
        else:
            local_rotation = self.rest[name].to_quaternion().inverted() @ rotation @ self.rest[name].to_quaternion()
        if name in self.previous and local_rotation.dot(self.previous[name]) < 0:
            local_rotation.negate()
        transform_offset = base_rotation.inverted() @ Vector(offset) if offset is not None else Vector((0, 0, 0))
        bone.rotation_quaternion = local_rotation
        bone.location, bone.scale = transform_offset, scale
        self.previous[name] = local_rotation.copy()
        self.solved[name] = base @ Matrix.LocRotScale(transform_offset, local_rotation, Vector(scale))

    def root(self, name):
        bone = self.pose[name]
        return (self.solved[bone.parent.name] @ self.unparented[name]).translation

    def carry(self, name, point):
        return self.solved[name] @ self.rest[name].inverted() @ Vector(point)

    def aim(self, name, goal, roll=None):
        bone = self.pose[name]
        base = (self.solved[bone.parent.name] @ self.unparented[name]).to_quaternion()
        current = base @ Vector((0, 1, 0))
        target = (Vector(goal) - self.root(name)).normalized()
        rotation = current.rotation_difference(target) @ base
        if roll:
            rotation = Quaternion(target, roll) @ rotation
        self.apply(name, rotation, absolute=True)

    def limb(self, upper, lower, desired, pole):
        start = self.root(upper)
        delta = Vector(desired) - start
        forward = delta.normalized()
        u, l = self.pose[upper].bone.length, self.pose[lower].bone.length
        distance = max(abs(u - l) + .001, min(u + l - .001, delta.length))
        projected = Vector(pole) - start
        projected -= forward * projected.dot(forward)
        joint_along = (u*u + distance*distance - l*l) / (2 * distance)
        joint_away = sqrt(max(0, u*u - joint_along*joint_along))
        hinge = start + joint_along * forward + joint_away * projected.normalized()
        self.aim(upper, hinge)
        self.aim(lower, start + distance * forward)

    def pose_at(self, name, phase, seconds):
        self.solved.clear()
        self.apply('Root')
        breath = sin(tau * phase)
        walk = name == 'Walk'
        wave = smooth(.02, .19, phase) * (1 - smooth(.74, .98, phase)) if name == 'Wave' else 0
        laugh = smooth(.01, .16, phase) * (1 - smooth(.80, .99, phase)) if name == 'Laugh' else 0
        jitter = laugh * sin(tau * 3.4 * seconds)
        sway = laugh * sin(tau * .78 * seconds + .3)
        stance = sin(tau * phase) if walk else -wave
        hip = (.021 * stance + .022 * sway, -.010 * laugh, -.011 - .015 * walk + .004 * breath - .028 * laugh + .007 * jitter)
        self.apply('Hips', Quaternion(Z, .065 * stance + .06 * sway), hip)
        self.apply('Spine', Quaternion(X, .040 * walk - .105 * laugh - .040 * jitter))
        self.apply('Chest', Quaternion(Z, -.14 * stance + .09 * sway) @ Quaternion(X, .055 * walk - .210 * laugh - .051 * jitter))
        self.apply('Head', Quaternion(Z, .042 * sin(tau * phase) + .08 * wave) @ Quaternion(X, -.048 * walk - .155 * laugh - .042 * jitter))
        self.apply('Belly', offset=(0, -.005 * breath - .008 * laugh, .004 * jitter),
                   scale=(1 + .013 * breath + .038 * laugh, 1 - .009 * breath - .025 * jitter, 1 + .023 * breath + .033 * laugh))
        self.apply('SmileUpper', offset=(0, -.002 * laugh, .003 * laugh))
        self.apply('SmileLower', offset=(0, -.004 * laugh, -.011 * laugh - .002 * jitter))
        blink = max(0., 1 - abs(phase - .56) / .034) if name == 'Idle' else .61 * laugh + .20 * max(0., jitter)
        for side, sign in SIDES:
            self.apply(f'Eye.{side}', scale=(1, 1 - .88 * blink, 1))

            p = (phase + (.5 if side == 'R' else 0)) % 1
            contact = .62
            if walk and p < contact:
                step_y, lift, pitch = lerp(-.126, .126, p / contact), 0., 0.
            elif walk:
                flight = (p - contact) / (1 - contact)
                step_y = lerp(.126, -.126, smooth(0, 1, flight))
                lift = .073 * sin(pi * flight) ** 1.35
                pitch = .30 * sin(tau * flight) * sin(pi * flight)
            else:
                toe_tap = max(0., sin(tau * 1.55 * seconds + (pi if side == 'R' else 0)))
                step_y = -.022 * laugh * toe_tap
                lift, pitch = .039 * laugh * toe_tap ** 2, -.21 * laugh * toe_tap ** 2
            self.limb(f'Thigh.{side}', f'Shin.{side}', (sign * .142, .031 + step_y, .059 + lift),
                      (sign * .164, -.34, .15))
            self.apply(f'Foot.{side}', Quaternion(X, pitch) @ self.rest[f'Foot.{side}'].to_quaternion(), absolute=True)
            self.apply(f'Toes.{side}', Quaternion(X, -.18 * sin(pi*p) if walk and p >= contact else 0.))

            self.apply(f'Clavicle.{side}', Quaternion(X, -.09 * wave if side == 'L' else 0.))
            swing = .080 * sin(tau * p + .19) if walk else 0.
            relaxed = Vector((sign * (.277 + .008 * breath), -.039 + swing, .411 + .012 * abs(swing) / .080))
            palm = Vector((sign * .240, -.084 + swing, .333))
            if laugh:
                relaxed = relaxed.lerp(self.carry('Chest', (sign * .176, -.184 - .008 * jitter, .522 + .012 * sway)), laugh)
                palm = palm.lerp(self.carry('Chest', (sign * .095, -.217, .491 + .009 * sway)), laugh)
            if wave and side == 'L':
                hello = sin(tau * 2.2 * seconds)
                relaxed = relaxed.lerp(Vector((.393 + .040 * hello, -.104, .835 + .019 * hello)), wave)
                palm = palm.lerp(Vector((.407 + .065 * hello, -.125, .942 + .027 * hello)), wave)
            self.limb(f'UpperArm.{side}', f'Forearm.{side}', relaxed, (sign * .49, -.018, .46 if wave else .51))
            self.aim(f'Hand.{side}', palm, roll=sign * (.22 * laugh + .04 * breath))

    def action(self, name, seconds):
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        self.rig.animation_data_create().action = action
        self.previous.clear()
        steps = round(FPS * seconds)
        for index in range(steps + 1):
            phase = index / steps
            self.pose_at(name, phase, index / FPS)
            for bone in self.pose:
                for channel in ('location', 'rotation_quaternion', 'scale'):
                    bone.keyframe_insert(channel, frame=index + 1, group=bone.name)
        return action


def save_texture_maps(source, images):
    with source.open('rb') as f:
        _, _, _ = struct.unpack('<4sII', f.read(12))
        length, kind = struct.unpack('<I4s', f.read(8))
        assert kind == b'JSON'
        gltf = json.loads(f.read(length))
        length, kind = struct.unpack('<I4s', f.read(8))
        assert kind == b'BIN\x00'
        raw = f.read(length)
    material = gltf['materials'][0]
    pbr = material['pbrMetallicRoughness']
    for name, binding in [('Albedo', pbr['baseColorTexture']), ('Normal', material['normalTexture'])]:
        image = gltf['images'][gltf['textures'][binding['index']]['source']]
        view = gltf['bufferViews'][image['bufferView']]
        start = view.get('byteOffset', 0)
        suffix = '.jpg' if image['mimeType'] == 'image/jpeg' else '.png'
        (ASSETS / ('MilkFrog_' + name + suffix)).write_bytes(raw[start:start+view['byteLength']])

    source_orm = images[gltf['textures'][pbr['metallicRoughnessTexture']['index']]['source']]
    orm = source_orm.copy()
    orm.scale(1024, 1024)
    pixels = np.empty(1024 * 1024 * 4, dtype=np.float32)
    orm.pixels.foreach_get(pixels)
    mapped = np.zeros_like(pixels).reshape(-1, 4)
    pixels = pixels.reshape(-1, 4)
    mapped[:, 0] = pixels[:, 2]
    mapped[:, 3] = 1.0 - pixels[:, 1]
    texture = bpy.data.images.new('MilkFrog_MetalSmooth', width=1024, height=1024, alpha=True)
    texture.colorspace_settings.name = 'Non-Color'
    texture.pixels.foreach_set(mapped.ravel())
    texture.filepath_raw = str(ASSETS / 'MilkFrog_MetalSmooth.png')
    texture.file_format = 'PNG'
    texture.save()
    bpy.data.images.remove(texture)
    bpy.data.images.remove(orm)


def studio(scene):
    collection = bpy.data.collections.new('Preview studio')
    scene.collection.children.link(collection)
    scene.world = bpy.data.worlds.new('Studio ambient')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.18, .24, .27, 1.)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value = .42
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.render.resolution_x, scene.render.resolution_y = 980, 880
    scene.render.resolution_percentage = 100
    for name, power, position, size, color in (
        ('Key', 140, (1.36, -2.25, 2.22), 1.7, (1, .92, .80)),
        ('Fill', 65, (-1.52, -1.24, 1.17), 1.5, (.76, .89, 1)),
        ('Edge', 125, (-.80, 1.61, 1.81), 1.2, (.80, .97, 1)),
    ):
        light = bpy.data.lights.new(name, 'AREA')
        light.energy, light.shape, light.size, light.color = power, 'DISK', size, color
        obj = bpy.data.objects.new(name, light)
        collection.objects.link(obj)
        obj.location = position
        obj.rotation_euler = (Vector((0, 0, .53)) - obj.location).to_track_quat('-Z', 'Y').to_euler()
    camera = bpy.data.objects.new('Character camera', bpy.data.cameras.new('Character camera'))
    collection.objects.link(camera)
    camera.data.type, camera.data.ortho_scale = 'ORTHO', 1.28
    scene.camera = camera
    floor = bpy.data.meshes.new('Backdrop ground')
    floor.from_pydata([(-200,-200,-.001), (200,-200,-.001), (200,200,-.001), (-200,200,-.001)], [], [(0, 1, 2, 3)])
    obj = bpy.data.objects.new('Backdrop ground', floor)
    collection.objects.link(obj)
    material = bpy.data.materials.new('Studio backdrop')
    material.diffuse_color = (.065, .145, .161, 1)
    material.use_nodes = True
    surface = material.node_tree.nodes['Principled BSDF']
    surface.inputs['Base Color'].default_value = (.106, .194, .207, 1)
    surface.inputs['Roughness'].default_value = .82
    floor.materials.append(material)
    return camera


def export(rig, body):
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(ASSETS / 'MilkFrog.fbx'), use_selection=True,
                             axis_forward='-Z', axis_up='Y', global_scale=1, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                             add_leaf_bones=False, use_armature_deform_only=True,
                             object_types={'MESH', 'ARMATURE'}, use_mesh_modifiers=False,
                             use_tspace=True, path_mode='STRIP', bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True,
                             bake_anim_step=1., bake_anim_simplify_factor=.15)


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument('source', type=Path)
    cli.add_argument('--previews', action='store_true')
    args = cli.parse_args(sys.argv[sys.argv.index('--') + 1:])
    for directory in (ASSETS, PREVIEWS):
        directory.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = 'Milk Frog'
    scene.render.fps = FPS
    scene.unit_settings.system = 'METRIC'
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.import_scene.gltf(filepath=str(args.source.resolve()))
    body, = [obj for obj in scene.objects if obj.type == 'MESH']
    body.name = 'MilkFrog_Body'
    body.data.name = 'MilkFrog_Skin'
    body.data.materials[0].name = 'MilkFrog_Skin'
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    save_texture_maps(args.source.resolve(), list(bpy.data.images))
    rig = setup_armature(body)
    motion = Motion(rig)
    actions = {name: motion.action(name, length) for name, length in
               [('Idle', 3.8), ('Walk', 1.2), ('Wave', 2.6), ('Laugh', 5.2)]}
    export(rig, body)
    camera = studio(scene)
    for name, frame, location in [('Idle', 37, (.57, -2.64, 1.11)), ('Laugh', 66, (.68, -2.40, .99)),
                                  ('Wave', 27, (.52, -2.50, 1.14)), ('Walk', 22, (.92, -2.48, .94))]:
        if args.previews:
            rig.animation_data.action = actions[name]
            scene.frame_set(frame)
            camera.location = location
            camera.rotation_euler = (Vector((0, -.012, .54)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
            scene.render.filepath = str(PREVIEWS / f'MilkFrog_{name}.png')
            bpy.ops.render.render(write_still=True)
    camera.location = (.57, -2.64, 1.11)
    camera.rotation_euler = (Vector((0, -.012, .52)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    rig.animation_data.action = actions['Idle']
    scene.frame_start, scene.frame_end = 1, int(actions['Idle'].frame_range.y)
    scene.frame_set(37)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                region = area.spaces.active.region_3d
                region.view_location = (0, 0, .52)
                region.view_distance = 1.87
                region.view_rotation = camera.rotation_euler.to_quaternion()
                area.spaces.active.shading.type = 'MATERIAL'
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'MilkFrog.blend'))
    print('RIG', len(rig.data.bones), 'BONES', len(body.data.vertices), 'VERTICES',
          [(name, tuple(act.frame_range)) for name, act in actions.items()])


if __name__ == '__main__':
    main()
