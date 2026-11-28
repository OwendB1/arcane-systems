"""Render the authored engine, tank and charger meshes as cyan blueprint studies.

Run from the repository root:
    blender -b --factory-startup --python-exit-code 1 --python ArcaneThrusters/assets/render_workshop_blueprints.py [-- label ...]

Follows Arcane Power's blueprint style (assets/render_workshop_blueprints.py there).
Source blends are only read; nothing is saved back.
"""
import bmesh
import bpy
import math
import sys
from pathlib import Path
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'assets'
OUT = ROOT / '.cache/workshop-blueprints'

# label, blend, scene, camera direction. Engines exhaust along authoring -Y.
JOBS = [
    ('ship-main', 'arcane-main-lg-open.blend', 'ArcaneThrusters_DualModeThrusterLG', (11, -14, 7)),
    ('ship-main-rear', 'arcane-main-lg-open.blend', 'ArcaneThrusters_DualModeThrusterLG', (-10, 14, 8)),
    ('ship-main-hull', 'arcane-main-lg-hull.blend', 'ArcaneThrusters_DualModeThrusterLG_Hull', (11, -14, 7)),
    ('shuttle', 'arcane-shuttle-nozzle.blend', 'ArcaneThrusters_DualModeThrusterSG', (11, -14, 7)),
    ('shuttle-hull', 'arcane-shuttle-hull.blend', 'ArcaneThrusters_DualModeThrusterSG_Hull', (11, -14, 7)),
    ('vacuum', 'arcane-vacuum-lg-open.blend', 'ArcaneThrusters_VacuumLG', (11, -14, 7)),
    ('vacuum-hull', 'arcane-vacuum-lg-hull.blend', 'ArcaneThrusters_VacuumLG_Hull', (11, -14, 7)),
    ('atmospheric', 'arcane-atmospheric-lg-open.blend', 'ArcaneThrusters_AtmosphericLG', (11, -14, 7)),
    ('atmospheric-hull', 'arcane-atmospheric-lg-hull.blend', 'ArcaneThrusters_AtmosphericLG_Hull', (11, -14, 7)),
    ('tank-lg', 'arcane-plasma-tanks.blend', 'ArcaneThrusters_PlasmaTankLG', (10, -14, 9)),
    ('tank-sg', 'arcane-plasma-tanks.blend', 'ArcaneThrusters_PlasmaTankSG', (10, -14, 9)),
    ('charger', 'arcane-recovery-charger.blend', 'ArcaneThrusters_RecoveryChargerLG', (10, -14, 9)),
]


def setup(active):
    global scene, body, edge, cam, sources
    OUT.mkdir(parents=True, exist_ok=True)
    sources = {}
    for blend in sorted({job[1] for job in active}):
        wanted = {job[2] for job in active if job[1] == blend}
        with bpy.data.libraries.load(str(ASSETS / blend), link=False) as (available, loaded):
            missing = wanted - set(available.scenes)
            assert not missing, (blend, missing, list(available.scenes))
            loaded.scenes = sorted(wanted)
        for loaded_scene in loaded.scenes: sources[loaded_scene.name] = loaded_scene
        print('BLUEPRINT_LOADED', blend, sorted(wanted), flush=True)
    scene = bpy.data.scenes.new('Workshop blueprint render')
    bpy.context.window.scene = scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 3
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'OPTIX'
    prefs.get_devices()
    if any(d.type == 'OPTIX' for d in prefs.devices):
        for device in prefs.devices: device.use = device.type == 'OPTIX'
        scene.cycles.device = 'GPU'
    scene.render.resolution_x = scene.render.resolution_y = 1200
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.view_settings.view_transform = 'Standard'
    scene.world = bpy.data.worlds.new('Blueprint world')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (.08, .18, .25, 1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value = .6
    body = bpy.data.materials.new('Blueprint surface')
    body.use_nodes = True
    bsdf = body.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = (.018, .075, .115, 1)
    bsdf.inputs['Roughness'].default_value = .85
    edge = bpy.data.materials.new('Blueprint ink')
    edge.use_nodes = True
    edge.node_tree.nodes.clear()
    emission = edge.node_tree.nodes.new('ShaderNodeEmission')
    emission.inputs[0].default_value = (.26, .76, 1, 1)
    emission.inputs[1].default_value = 1.5
    output = edge.node_tree.nodes.new('ShaderNodeOutputMaterial')
    edge.node_tree.links.new(emission.outputs[0], output.inputs['Surface'])
    cam = bpy.data.objects.new('Blueprint camera', bpy.data.cameras.new('Blueprint camera'))
    scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    scene.camera = cam
    for position in ((-10, -14, 18), (10, 5, 12)):
        light = bpy.data.lights.new('Blueprint softbox', 'AREA')
        light.energy, light.size = 2500, 10
        obj = bpy.data.objects.new(light.name, light)
        scene.collection.objects.link(obj)
        obj.location = position
        obj.rotation_euler = (-obj.location).to_track_quat('-Z', 'Y').to_euler()


def main_meshes(source):
    for collection in source.collection.children_recursive:
        if collection.name.startswith('Main ('):
            bpy.context.window.scene = source
            bpy.context.view_layer.update()
            return [(obj, obj.matrix_world.copy()) for obj in collection.all_objects if obj.type == 'MESH']
    raise ValueError('Missing authored Main collection: ' + source.name)


def prepare(label):
    for obj in list(scene.objects):
        if obj.type != 'MESH': continue
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data.users == 0: bpy.data.meshes.remove(data)
    _, _, name, direction = next(job for job in JOBS if job[0] == label)
    parts = main_meshes(sources[name])
    bpy.context.window.scene = scene
    points = [pose @ v.co for mesh, pose in parts for v in mesh.data.vertices]
    assert points, label
    center = Vector([(min(p[i] for p in points) + max(p[i] for p in points)) / 2 for i in range(3)])
    span = max(max(p[i] for p in points) - min(p[i] for p in points) for i in range(3))
    vertices, edges = [], []
    for original, pose in parts:
        mesh = original.data.copy()
        mesh.materials.clear()
        mesh.materials.append(body)
        for polygon in mesh.polygons: polygon.material_index = 0
        copy = bpy.data.objects.new(original.name + ' schematic', mesh)
        scene.collection.objects.link(copy)
        copy.matrix_world = Matrix.Translation(-center) @ pose
        bm = bmesh.new()
        bm.from_mesh(mesh)
        for line in bm.edges:
            if not line.is_boundary and line.calc_face_angle(0) < math.radians(35): continue
            index = len(vertices)
            vertices.extend(tuple(pose @ vertex.co - center) for vertex in line.verts)
            edges.append((index, index + 1))
        bm.free()
    lines = bpy.data.meshes.new('Crease outlines')
    lines.from_pydata(vertices, edges, [])
    wire = bpy.data.objects.new('Technical outlines', lines)
    scene.collection.objects.link(wire)
    group = bpy.data.node_groups.new('Blueprint edge tubes', 'GeometryNodeTree')
    group.interface.new_socket(name='Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
    group.interface.new_socket(name='Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
    wire.modifiers.new('Blueprint edge tubes', 'NODES').node_group = group
    incoming = group.nodes.new('NodeGroupInput')
    curves = group.nodes.new('GeometryNodeMeshToCurve')
    profile = group.nodes.new('GeometryNodeCurvePrimitiveCircle')
    profile.inputs['Resolution'].default_value = 4
    profile.inputs['Radius'].default_value = span * .0006
    tubes = group.nodes.new('GeometryNodeCurveToMesh')
    material = group.nodes.new('GeometryNodeSetMaterial')
    material.inputs['Material'].default_value = edge
    outgoing = group.nodes.new('NodeGroupOutput')
    for start, end in [(incoming.outputs['Geometry'], curves.inputs['Mesh']),
                       (curves.outputs['Curve'], tubes.inputs['Curve']),
                       (profile.outputs['Curve'], tubes.inputs['Profile Curve']),
                       (tubes.outputs['Mesh'], material.inputs['Geometry']),
                       (material.outputs['Geometry'], outgoing.inputs['Geometry'])]:
        group.links.new(start, end)
    cam.location = Vector(direction).normalized() * span * 3
    cam.rotation_euler = (-cam.location).to_track_quat('-Z', 'Y').to_euler()
    view = cam.rotation_euler.to_matrix().transposed()
    projected = [view @ (p - center) for p in points]
    cam.data.ortho_scale = 1.12 * max(max(p[i] for p in projected) - min(p[i] for p in projected) for i in (0, 1))
    cam.data.clip_end = span * 10
    scene.render.filepath = str(OUT / (label + '.png'))
    print('BLUEPRINT_PREPARE', label, len(parts), len(edges), flush=True)


def main():
    selected = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    active = [job for job in JOBS if not selected or job[0] in selected]
    assert active, 'No matching blueprint labels'
    setup(active)
    for label, _, _, _ in active:
        prepare(label)
        bpy.ops.render.render(write_still=True)
        print('BLUEPRINT_RENDER', label, flush=True)


if __name__ == '__main__': main()
