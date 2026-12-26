"""Review pictures (Cycles, CPU):  python render.py out.jpg [w h] name[:coat][:pose,pose,...] ...   Animals stand side by side on sand, posed by the
game's AnimalPoser (poses.json) and skinned like in the game, with the exported coats and normal maps."""
import sys, os, json, pickle, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bake
from bake import OUT, WORK, B2, skin
def mat(img, nrm, eye):
    m = bpy.data.materials.new('m'); m.use_nodes = True; n = m.node_tree; b = next(q for q in n.nodes if q.type == 'BSDF_PRINCIPLED'); t = n.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(img, check_existing=True); n.links.new(t.outputs[0], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = .08 if eye else .78; b.inputs['Specular IOR Level'].default_value = .5 if eye else .25
    if not eye:
        k = n.nodes.new('ShaderNodeTexImage'); k.image = bpy.data.images.load(nrm, check_existing=True); k.image.colorspace_settings.name = 'Non-Color'; q = n.nodes.new('ShaderNodeNormalMap'); n.links.new(k.outputs[0], q.inputs['Color']); n.links.new(q.outputs[0], b.inputs['Normal'])
    return m
def main():
    a = sys.argv[1:]; out = a.pop(0); w, h = 1500, 640
    if a[0].isdigit(): w, h = int(a.pop(0)), int(a.pop(0))
    yaw = 35.; 
    if a[0].startswith('yaw='): yaw = float(a.pop(0)[4:])
    zoom = 1.
    if a[0].startswith('zoom='): zoom = float(a.pop(0)[5:])
    face = a[0] == 'face' and bool(a.pop(0)); hd = None
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; x = 0.; tall = 0.; c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw)); R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    for spec in a:
        p = spec.split(':'); name = p[0]; coat = p[1] if len(p) > 1 else ''; poses = p[2].split(',') if len(p) > 2 else ['far_stand']; d = pickle.load(open(f'{WORK}/{name}.pkl', 'rb')); rig = json.load(open(f'{WORK}/{name}.rig.json')); P = json.load(open(f'{WORK}/{name}.poses.json'))
        img = f'{OUT}/Textures/{name}{"_" + coat if coat else ""}_d.jpg'; ms = [mat(img, f'{OUT}/Textures/{name}_n.jpg', e) for e in (0, 1)]; tag = np.array(d['tags'])[d['part']]
        for pn in poses:
            fly = 'fly' in pn; sel = np.isin(tag, ['wingf'] if fly else ['wing', 'wingc'], invert=True) if np.isin(tag, ['wingf']).any() else np.ones(len(tag), bool); V, F, W, uv, N, mt = bake.sub(d, sel); V, N = skin(V, W, d['names'], P[pn], rig, N)
            V = V @ R; N = N @ R; lo, hi = V.min(0), V.max(0); hm = (np.array(P[pn]['head'][:3]) * .5 + np.array(P[pn]['muzzle'][:3]) * .5) @ R + [x - lo[0], 0, -(hi[2] + lo[2]) / 2]; hs = np.linalg.norm(np.array(P[pn]['head'][:3]) - np.array(P[pn]['muzzle'][:3])); hd = hd or (hm, hs); V = V + [x - lo[0], .0, -(hi[2] + lo[2]) / 2]; x += (hi[0] - lo[0]) + .12 * (hi[2] - lo[2]) + .04; tall = max(tall, hi[1]); ob = bake.bmesh_obj(pn, V * [-1, 1, 1] * [-1, 1, 1], F, None, None, uv, mt, N); [ob.data.materials.append(q) for q in ms]
    me = bpy.data.meshes.new('g'); G = 60; me.from_pydata([(-G, -G, 0), (G, -G, 0), (G, G, 0), (-G, G, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new('g', me); sc.collection.objects.link(g); gm = bpy.data.materials.new('s'); gm.use_nodes = True; next(q for q in gm.node_tree.nodes if q.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.50, .36, .22, 1); me.materials.append(gm)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 60; asp = w / h; span = max(x * 1.16, tall * 1.3 * asp) / zoom; dist = span * 60 / 36; import mathutils
    cx = -x / 2; tgt = mathutils.Vector((cx, 0, tall * .46)); cam.location = (cx, -dist, tall * .46 + dist * .16); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_start = .01
    if face: t = B2 @ hd[0]; tgt = mathutils.Vector(t); dist = hd[1] * 3.0 * 60 / 36; cam.location = (t[0], t[1] - dist, t[2] + dist * .12); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3.6; sun.data.angle = .02; sun.data.color = (1, .93, .82); sun.rotation_euler = (.75, .35, .5)
    wd = bpy.data.worlds.new('w'); sc.world = wd; wd.use_nodes = True; wd.node_tree.nodes['Background'].inputs[0].default_value = (.55, .68, .9, 1); wd.node_tree.nodes['Background'].inputs[1].default_value = .75
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 20; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3; sc.render.resolution_x, sc.render.resolution_y = w, h; sc.view_settings.view_transform = 'AgX'; sc.render.image_settings.file_format = 'JPEG'; sc.render.filepath = os.path.abspath(out); bpy.ops.render.render(write_still=True)
main()
