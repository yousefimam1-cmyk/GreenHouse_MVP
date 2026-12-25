"""Pictures of the game's own models for the shop, the store and the menu (Assets/Resources/UI/Items/<name>.png, transparent).
python3 -I Tools/blender/build_item_pictures.py [name ...]      needs bpy (pip install bpy). Cycles on the CPU, a few seconds each.
"""
import bpy, os, sys, glob, math, re, hashlib
from mathutils import Matrix, Vector
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
M = ROOT + '/Assets/Resources/Models/'
OUT = ROOT + '/Assets/Resources/UI/Items/'
W, H = 448, 280
V = lambda n: M + 'Vehicles/%s/%s.fbx' % (n, n)
A = lambda n: M + 'Animals/%s.fbx' % n
F = lambda n: M + 'FarmCrops/%s.fbx' % n
C = lambda n: M + 'Mazraa/Crops/%s.fbx' % n
P = lambda n: M + 'Mazraa/Props/%s.fbx' % n
T = lambda n: M + 'Mazraa/Trees/%s.fbx' % n
X = lambda n: ROOT + '/Assets/ThirdParty/PolyHavenFarmProps/Resources/TP_PolyHavenFarmProps/%s.fbx' % n
K = lambda n: ROOT + '/Assets/ThirdParty/KenneyCityKitIndustrial/Resources/TP_KenneyCityKitIndustrial/%s.fbx' % n
# name: (file, options): yaw in degrees, rows = repeat as a patch, only = regex of meshes, tex = texture, paint = colour of the painted parts
ITEMS = {
 'farm_tractor': (V('TractorFarm'), {}), 'farm_pickup': (V('PickupClassic'), {}), 'motorbike': (V('Motorbike'), {}), 'tuktuk': (V('TukTuk'), {}),
 'sedan': (V('SedanClassic'), {}), 'trailer_flat': (V('TrailerFarm'), {}), 'pickup_double': (V('PickupDouble'), {'paint': (.13, .18, .24)}), 'microbus': (V('Microbus'), {}),
 'truck_half': (V('TruckHalfTon'), {}), 'suv': (V('SuvLarge'), {}), 'water_tanker': (V('TruckTanker'), {}),
 'combine': (M + 'Machines/CombineHarvester/CombineHarvester.fbx', {}), 'plow': (M + 'Machines/PloughReversible/PloughReversible.fbx', {'yaw': 118, 'el': 24}),
 'seeder': (M + 'Machines/SeedDrill/SeedDrill.fbx', {}), 'cultivator': (M + 'Machines/Cultivator/Cultivator.fbx', {}),
 'chicken': (A('chicken'), {'tex': 'chicken_baladi_d'}), 'sheep': (A('sheep'), {'tex': 'sheep_najdi_d'}), 'cow': (A('cow'), {'tex': 'cow_baladi_d'}), 'goat': (A('goat'), {'tex': 'goat_ardi_d'}),
 'camel': (A('camel'), {'tex': 'camel_d'}), 'buffalo': (A('buffalo'), {'tex': 'buffalo_d'}), 'donkey': (A('donkey'), {'tex': 'donkey_d'}), 'horse': (A('horse'), {'tex': 'horse_d'}),
 'pigeon': (A('pigeon'), {'tex': 'pigeon_blue_d'}), 'fish': (A('fish'), {'tex': 'fish_d'}),
 'wheat': (C('Wheat_4'), {'rows': 3}), 'rice': (C('Rice_4'), {'rows': 3}), 'cotton': (C('Cotton_4'), {}), 'maize': (C('Maize_4'), {}), 'berseem': (C('Berseem_4'), {'rows': 2}), 'tomato': (C('Tomato_4'), {}),
 'potato': (F('Potato_04'), {}), 'onion': (F('Onion_04'), {}), 'cucumber': (F('Cucumber_04'), {}), 'watermelon': (F('Watermelon_04'), {}), 'carrot': (F('Carrot_04'), {}), 'cabbage': (F('Cabbage_04'), {}), 'pumpkin': (F('Pumpkin_04'), {}),
 'palm': (M + 'Mazraa/DatePalm/DatePalm_Mid.fbx', {}), 'citrus': (T('Citrus_1'), {}), 'mango': (T('Mango_1'), {}), 'banana': (T('Banana_1'), {}),
 'sacks': (P('Sacks'), {}), 'crates': (P('Crates'), {}), 'jars': (P('Jars'), {}), 'tent': (P('Tent'), {}), 'fence': (P('Fence_3m'), {}), 'straw': (P('StrawHeap'), {}), 'stall': (P('Stall'), {}), 'cushions': (P('Cushions'), {}),
 'log': (P('Node_deadwood'), {}), 'stone': (P('Node_loose_stone'), {}),
 'well': (M + 'Mazraa/Well/Well.fbx', {}), 'pigeon_tower': (M + 'Mazraa/Delta/PigeonTower.fbx', {}), 'bench': (M + 'Mazraa/NajdKit/NajdBench.fbx', {}), 'house': (M + 'Mazraa/NajdHouse/NajdHouse_1.fbx', {}),
 'jerrycan': (X('jerrycan'), {}), 'generator': (X('portable_generator'), {}), 'drum': (X('oil_drum'), {}),
 'solar': (K('solar-panel-landscape-group'), {}), 'watertank': (K('detail-tank'), {}), 'biogas': (K('detail-tank-large'), {}),
}
SKIP = re.compile(r'(_L[12]$|LOD[1-9]|^Col_|_far|_mid|^UCX|Collider|Shadow|Decal|Glow|Interior_L)', re.I)

def textures(fbx, opt):
    """colour maps that may belong to this model, by lower-case file stem"""
    d = os.path.dirname(fbx); found = {}
    dirs = [d, d + '/Textures', os.path.dirname(d) + '/Textures', M + 'Machines/Shared' if '/Machines/' in fbx else d, ROOT + '/Assets/FarmCrops/Textures' if '/FarmCrops/' in fbx else d]
    for x in dirs:
        for f in glob.glob(x + '/*'):
            if f.lower().endswith(('.png', '.jpg', '.tga', '.jpeg')): found.setdefault(os.path.splitext(os.path.basename(f))[0].lower(), f)
    return found

def pick(name, tx, opt, fbx):
    n = re.sub(r'\.\d+$', '', name).lower(); base = os.path.splitext(os.path.basename(fbx))[0].lower()
    if n == 'eye': return None
    if opt.get('tex'): return tx.get(opt['tex'].lower())
    core = re.sub(r'^m_|leaf|_01$|_mat$', '', n).replace('poato', 'potato')
    for k in (n + '_d', base + '_albedo_1k', base + '_albedo', 'machines_albedo_2k', 'machines_albedo', 't_' + core + '_01_d', 't_' + core + '_d', 't_' + core + '_01_albedotransparency', 't_onion' * ('onion' in core) + 'garlic_01_albedotransparency' * ('onion' in core), core + '_d', 'props_d', 'house_d', base + '_diff', base + '_diffuse', 'colormap'):
        if k in tx: return tx[k]
    c = [k for k in tx if core in k and not re.search(r'(_n|_m|normal|mask|_nrm|_orm|_mt|rough|metal|_ao|tint)(_|$)', k)]
    return tx[sorted(c, key=len)[0]] if c else None

def mat(slot, tx, opt, fbx):
    m = slot.material
    if m is None: return
    keep = tuple(m.diffuse_color); f = pick(m.name, tx, opt, fbx)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled'); nt.links.new(b.outputs[0], out.inputs[0])
    b.inputs['Roughness'].default_value = .65; n = m.name.lower()
    if n == 'eye': b.inputs['Base Color'].default_value = (.02, .015, .01, 1); b.inputs['Roughness'].default_value = .15; return
    if 'glass' in n: b.inputs['Base Color'].default_value = (.03, .04, .05, 1); b.inputs['Roughness'].default_value = .1; return
    if f is None: b.inputs['Base Color'].default_value = keep; print('   no texture for', m.name); return
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f, check_existing=True); col = t.outputs['Color']
    tint = tx.get(os.path.splitext(os.path.basename(f))[0].lower().replace('albedo', 'tint')) if 'albedo' in f.lower() else None
    if tint and opt.get('paint'):
        k = nt.nodes.new('ShaderNodeTexImage'); k.image = bpy.data.images.load(tint, check_existing=True); k.image.colorspace_settings.name = 'Non-Color'
        x = nt.nodes.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.inputs[7].default_value = tuple(opt['paint']) + (1,)
        nt.links.new(k.outputs['Color'], x.inputs[0]); nt.links.new(col, x.inputs[6]); col = x.outputs[2]
    gain = opt.get('gain', 3.0 if '/FarmCrops/' in fbx else 1.7 if '/Mazraa/Crops/' in fbx or '/Trees/' in fbx or '/DatePalm/' in fbx else 1)
    if gain != 1:   # these colour maps are made for the game's exposure
        g = nt.nodes.new('ShaderNodeVectorMath'); g.operation = 'SCALE'; g.inputs[3].default_value = gain; nt.links.new(col, g.inputs[0]); col = g.outputs[0]
    nt.links.new(col, b.inputs['Base Color'])
    if f.lower().endswith(('.png', '.tga')) and ('albedo' not in f.lower()):
        cut = nt.nodes.new('ShaderNodeMath'); cut.operation = 'GREATER_THAN'; cut.inputs[1].default_value = .4
        nt.links.new(t.outputs['Alpha'], cut.inputs[0]); nt.links.new(cut.outputs[0], b.inputs['Alpha'])

def straighten():
    """Our exporter bakes the axis change into the meshes; Blender's importer then turns parts that hang on another part once
    more (Unity does not). Put them back: a part with that extra quarter turn is turned about the origin of its grandparent."""
    bpy.context.view_layer.update(); act = {o: o.matrix_world.copy() for o in bpy.data.objects}; true = {}
    S = Matrix.Rotation(-math.pi / 2, 4, 'X')
    def fix(o):
        if o in true: return true[o]
        p = o.parent
        if p is None or p.type != 'MESH': true[o] = act[o]; return true[o]
        loc = act[p].inverted() @ act[o]; w = fix(p) @ loc
        if abs(loc.to_euler().x - math.pi / 2) < .3:
            g = true[p.parent].translation if p.parent and p.parent in true else Vector((0, 0, 0)); w = Matrix.Translation(g) @ S @ Matrix.Translation(-g) @ w
        true[o] = w; return w
    for o in bpy.data.objects:
        if o.parent: fix(o.parent)
        fix(o)
    for o, w in true.items(): o.parent = None
    for o, w in true.items(): o.matrix_world = w
    bpy.context.view_layer.update()

def render(name):
    fbx, opt = ITEMS[name]
    if not os.path.exists(fbx): print('MISSING', fbx); return
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fbx, use_anim=False)
    if '/Vehicles/' in fbx or '/Machines/' in fbx: straighten()
    tx = textures(fbx, opt); meshes = []
    for o in list(bpy.data.objects):
        if o.type != 'MESH': continue
        if SKIP.search(o.name) or not o.material_slots: o.hide_render = True; continue
        meshes.append(o); o.data.materials and [mat(s, tx, opt, fbx) for s in o.material_slots]
    if opt.get('rows'):
        s = max(max(v[i] for o in meshes for v in o.bound_box) * o.matrix_world.to_scale()[0] for i in (0, 1)) * 1.1; n = opt['rows']
        for o in list(meshes):
            for i in range(n):
                for j in range(n):
                    if i or j: c = o.copy(); bpy.context.scene.collection.objects.link(c); c.matrix_world = o.matrix_world.copy(); c.location += Vector((i * s, j * s, 0)); meshes.append(c)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get(); pts = []
    for o in meshes:
        e = o.evaluated_get(dg); me = e.to_mesh(); mw = o.matrix_world; step = max(1, len(me.vertices) // 1500)
        pts += [mw @ me.vertices[i].co for i in range(0, len(me.vertices), step)]; e.to_mesh_clear()
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)]); mid = (lo + hi) / 2; size = (hi - lo).length
    sc = bpy.context.scene; cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    yaw = math.radians(opt.get('yaw', 38 if '/Vehicles/' in fbx or '/Machines/' in fbx or '/Animals/' in fbx else -35)); el = math.radians(opt.get('el', 14))
    d = Vector((math.sin(yaw) * math.cos(el), -math.cos(yaw) * math.cos(el), math.sin(el)))
    cam.type = 'PERSP'; cam.lens = 85; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.clip_end = size * 50 + 100
    sc.render.resolution_x, sc.render.resolution_y = W, H; co.location = mid + d * size * 4; bpy.context.view_layer.update()
    co.location, _ = co.camera_fit_coords(dg, [x for p in pts for x in p]); co.location += d * size * .12
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.75, .82, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .9
    sun = bpy.data.lights.new('s', 'SUN'); sun.energy = 4.2; sun.angle = .1; sun.color = (1, .92, .78); so = bpy.data.objects.new('s', sun); sc.collection.objects.link(so)
    so.rotation_euler = (Vector((math.sin(yaw + .9), -math.cos(yaw + .9), 1.1))).to_track_quat('Z', 'Y').to_euler()
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 32; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.cycles.transparent_max_bounces = 64; sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Standard'; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
    sc.render.filepath = OUT + name + '.png'; bpy.ops.render.render(write_still=True); small(OUT + name + '.png'); meta(name)

def small(f):
    """256 colours: a tenth of the size, no visible difference on a card"""
    from PIL import Image
    Image.open(f).convert('RGBA').quantize(256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.FLOYDSTEINBERG).save(f, optimize=True)

def meta(name):
    src = open(ROOT + '/Assets/Resources/UI/Icons/money.png.meta').read(); g = hashlib.md5(('mazraa-item-' + name).encode()).hexdigest()
    open(OUT + name + '.png.meta', 'w').write(re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 512', re.sub(r'guid: \w+', 'guid: ' + g, src, count=1)))

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True); names = [a for a in sys.argv[1:] if a in ITEMS] or list(ITEMS)
    for n in names:
        try: render(n); print('OK', n, flush=True)
        except Exception as e: print('FAIL', n, e, flush=True)
