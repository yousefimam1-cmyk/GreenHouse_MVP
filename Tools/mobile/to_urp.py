#!/usr/bin/env python3
"""Turn a throwaway checkout of Mazraa (HDRP, PC) into the phone project (URP), before Unity starts.

  python3 Tools/mobile/to_urp.py --yes-modify-checkout [--force] [--root DIR]
  python3 Tools/mobile/to_urp.py --check          converts in memory only, prints the report, writes nothing

NEVER commit the result: the repository stays HDRP. Contract: MobileOverlay/README.md.
"""
import argparse, collections, hashlib, json, math, os, re, shutil, subprocess, sys

URP_VERSION = '17.3.0'
DEFINE = 'MAZRAA_URP'
HDRP_LIT, HDRP_UNLIT, HDRP_TERRAIN = '6e4ae4064600d784cac1e41a9e6f2e59', 'c4edd00ff2db5b24391a4fcb1762e459', 'eb607f5e8fc16e140b732f33d26c8c31'
URP_LIT, URP_PARTICLE, URP_UNLIT, URP_TERRAIN = '933532a4fcc9baf4fa0491de14d08ed7', '0406db5a14f94604a8c57ccfbc9f3b46', '650dd9526735d5b46b79224bc6e94025', '69c1f799e772cb6438f56c23efccb782'
EMISSIVE = math.pi          # Rp.EmissiveScale = 1 / pi on HDRP
OVERLAY, MOBILE = 'MobileOverlay/Assets/Mobile', 'Assets/Mobile'
FOLIAGE = {'FoliageFallback', 'LeavesAcacia', 'LeavesEucalyptus', 'LeavesSidr', 'PalmFrond', 'GrassGreen', 'GrassDry'}
LOOK = 'Assets/Resources/Look/Materials/'
# not used on phones: Ultra's 2K set (no phone runs Ultra), the disabled photo sky, HDRP's own files, demo packs nothing refers to
DROP = ['Assets/Resources/Look/Textures2K', LOOK + 'SkyHDRI.mat', 'Assets/ThirdParty/PolyHavenSky', 'Assets/Settings/HDRP', 'Assets/HDRPDefaultResources', 'Assets/TerrainDemoScene_URP', 'Assets/Fantasy Skybox FREE',
        'Assets/TextMesh Pro/Shaders/TMP_SDF-HDRP LIT.shadergraph', 'Assets/TextMesh Pro/Shaders/TMP_SDF-HDRP UNLIT.shadergraph',
        # HDRP-only effect shaders. The game falls back without them: water to Look/Materials/Water, no dust wall mesh, no haze
        'Assets/Scripts/Graphics/Weather/Shaders', 'Assets/Resources/Look/Fx/FlowWater.mat', 'Assets/Resources/Look/Fx/DustWall.mat', 'Assets/Resources/Look/Fx/Haze.mat']
HDRP_TEXT = ('render-pipelines.high-definition', '"HDRenderPipeline"')
ASTC = {'5x5': 49, '6x6': 50, '8x8': 51}
ASTC_BITS = {49: 128 / 25, 50: 128 / 36, 51: 2.0}


def guid_of(name):
    return hashlib.md5(('mazraa-mobile/' + name).encode()).hexdigest()


def read(p):
    with open(p, encoding='utf-8', errors='surrogateescape', newline='') as f:
        return f.read().replace('\r\n', '\n')


class Out:
    def __init__(self, dry): self.dry, self.n = dry, 0
    def write(self, p, s):
        self.n += 1
        if self.dry: return
        os.makedirs(os.path.dirname(p) or '.', exist_ok=True)
        with open(p, 'w', encoding='utf-8', errors='surrogateescape', newline='\n') as f: f.write(s)
    def remove(self, p):
        for q in (p, p + '.meta'):
            if not os.path.lexists(q): continue
            self.n += 1
            if self.dry: continue
            shutil.rmtree(q) if os.path.isdir(q) and not os.path.islink(q) else os.remove(q)


# ---------------------------------------------------------------- materials
class Mat:
    def __init__(self, text):
        self.text = text
        self.name = (re.search(r'^  m_Name: (.*)$', text, re.M) or [0, ''])[1].strip()
        m = re.search(r'm_Shader: \{fileID: (-?\d+)(?:, guid: (\w+))?', text)
        self.shader = m.group(2) if m else None
        self.keywords = re.findall(r'- (\S+)', text[text.find('m_ValidKeywords'):text.find('m_InvalidKeywords')])
        g = lambda k, d: (re.search(r'^  %s: (.*)$' % k, text, re.M) or [0, d])[1]
        self.queue, self.instancing, self.gi, self.dsgi = int(g('m_CustomRenderQueue', '-1')), g('m_EnableInstancingVariants', '0'), g('m_LightmapFlags', '4'), g('m_DoubleSidedGI', '0')
        self.floats = {k: float(v) for k, v in re.findall(r'^    - (\w+): (-?[\d.eE+-]+)$', text, re.M)}
        self.colors = {k: tuple(map(float, v)) for k, *v in re.findall(r'^    - (\w+): \{r: ([^,]+), g: ([^,]+), b: ([^,]+), a: ([^}]+)\}', text, re.M)}
        self.tex = {}
        for k, fid, gd, t, sx, sy, ox, oy in re.findall(r'^    - (\w+):\n\s+m_Texture: \{fileID: (-?\d+)(?:, guid: (\w+), type: (\d))?\}\n\s+m_Scale: \{x: ([^,]+), y: ([^}]+)\}\n\s+m_Offset: \{x: ([^,]+), y: ([^}]+)\}', text, re.M):
            self.tex[k] = ('{fileID: %s, guid: %s, type: %s}' % (fid, gd, t) if gd else None, (sx, sy), (ox, oy), gd)
    def f(self, k, d): return self.floats.get(k, d)


ASSET_VERSION = """--- !u!114 &%s
MonoBehaviour:
  m_ObjectHideFlags: 11
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: d0353a89b1f911e48b9e16bdc9f2e058, type: 3}
  m_Name: 
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion
  version: 10
"""


def num(v): return ('%.6f' % v).rstrip('0').rstrip('.') if v == v else '0'


def material(name, shader, keywords=(), queue=-1, instancing='1', tag='Opaque', tex=(), floats=(), colors=(), dsgi='0', off=(), version=True, gi='4'):
    o = ['%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n']
    if version: o.append(ASSET_VERSION % str(-(int(guid_of('v' + name)[:15], 16) | 1)))
    o.append('--- !u!21 &2100000\nMaterial:\n  serializedVersion: 8\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n')
    o.append('  m_Name: %s\n  m_Shader: {fileID: 4800000, guid: %s, type: 3}\n  m_Parent: {fileID: 0}\n  m_ModifiedSerializedProperties: 0\n' % (name, shader))
    o.append('  m_ValidKeywords:%s\n  m_InvalidKeywords: []\n' % (''.join('\n  - ' + k for k in sorted(set(keywords))) or ' []'))
    o.append('  m_LightmapFlags: %s\n  m_EnableInstancingVariants: %s\n  m_DoubleSidedGI: %s\n  m_CustomRenderQueue: %d\n  stringTagMap:\n    RenderType: %s\n' % (gi, instancing, dsgi, queue, tag))
    o.append('  disabledShaderPasses:%s\n  m_LockedProperties: \n  m_SavedProperties:\n    serializedVersion: 3\n' % (''.join('\n  - ' + p for p in off) or ' []'))
    o.append('    m_TexEnvs:' + (''.join('\n    - %s:\n        m_Texture: %s\n        m_Scale: {x: %s, y: %s}\n        m_Offset: {x: %s, y: %s}' % (k, r, *s, *t) for k, r, s, t in sorted(tex)) or ' []') + '\n    m_Ints: []\n')
    o.append('    m_Floats:' + (''.join('\n    - %s: %s' % (k, num(v)) for k, v in sorted(dict(floats).items())) or ' []') + '\n')
    o.append('    m_Colors:' + (''.join('\n    - %s: {r: %s, g: %s, b: %s, a: %s}' % (k, *map(num, v)) for k, v in sorted(dict(colors).items())) or ' []') + '\n')
    o.append('  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n')
    return ''.join(o)


TRANSPARENT = {'_Surface': 1, '_Blend': 0, '_SrcBlend': 5, '_DstBlend': 10, '_SrcBlendAlpha': 1, '_DstBlendAlpha': 10, '_ZWrite': 0}
OPAQUE = {'_Surface': 0, '_Blend': 0, '_SrcBlend': 1, '_DstBlend': 0, '_SrcBlendAlpha': 1, '_DstBlendAlpha': 0, '_ZWrite': 1}


def metallic_mask(gd, textures, cache={}):
    """True when the mask's red channel (metallic) holds something: only then is the extra texture read worth it."""
    if gd in cache: return cache[gd]
    r = True
    try:
        from PIL import Image, ImageStat
        im = Image.open(textures[gd]); im.thumbnail((64, 64))
        r = ImageStat.Stat(im.convert('RGB')).mean[0] > 10
    except Exception as e: print('  (mask %s not read: %s: kept as a metallic map)' % (textures.get(gd, gd), e))
    cache[gd] = r
    return r


def convert(path, m, textures, warn):
    """HDRP material -> URP text, or None when it is not an HDRP one. The table is in MobileOverlay/README.md."""
    look = path.startswith(LOOK)
    if look and m.name in FOLIAGE:
        b = m.tex.get('_BaseColorMap')
        wind = {'PalmFrond': 0.55, 'GrassGreen': 0.8, 'GrassDry': 0.8}.get(m.name, 0.6)
        return material(m.name, guid_of('MobileFoliage.shader'), queue=2450, tag='TransparentCutout', version=False, dsgi='1', tex=[('_BaseMap', b[0], b[1], b[2])] if b and b[0] else [],
                        floats={'_Cutoff': m.f('_AlphaCutoff', 0.4), '_Smoothness': m.f('_Smoothness', 0.15), '_Translucency': 0.45, '_WindStrength': wind, '_HueVariation': 0.2}, colors={'_BaseColor': m.colors.get('_BaseColor', (1, 1, 1, 1))})
    if look and m.name == 'Water':
        return material('Water', guid_of('MobileWater.shader'), queue=3000, tag='Transparent', version=False, floats={'_Smoothness': m.f('_Smoothness', 0.86), '_WaveScale': 1.8, '_WaveStrength': 0.5}, colors={'_BaseColor': m.colors['_BaseColor']})
    if path == 'Assets/Resources/Look/Fx/FxParticle.mat':
        return material(m.name, guid_of('MobileParticle.shader'), queue=3000, tag='Transparent', version=False, instancing='0', floats=m.floats, colors=m.colors)
    if m.shader == HDRP_TERRAIN:
        kw = [k for k in m.keywords if k == '_NORMALMAP']   # no mask maps on phones: MobileLook.RefreshBasemap
        return material(m.name, URP_TERRAIN, kw, version=False, floats={'_EnableHeightBlend': 0, '_EnableInstancedPerPixelNormal': 0})
    clear = m.f('_SurfaceType', 0) > 0.5
    cut = m.f('_AlphaCutoffEnable', 0) > 0.5
    fl = dict(TRANSPARENT if clear else OPAQUE)
    fl.update(_AlphaClip=1 if cut else 0, _Cutoff=m.f('_AlphaCutoff', 0.5), _Cull=0 if m.f('_DoubleSidedEnable', 0) > 0.5 else m.f('_CullMode', 2), _QueueOffset=0, _ReceiveShadows=1)
    kw = (['_SURFACE_TYPE_TRANSPARENT'] if clear else []) + (['_ALPHATEST_ON'] if cut else [])
    tag = 'Transparent' if clear else 'TransparentCutout' if cut else 'Opaque'
    queue = m.queue if m.queue > 0 else 3000 if clear else 2450 if cut else -1
    off = ['MOTIONVECTORS'] + (['DepthOnly', 'SHADOWCASTER'] if clear else [])
    if m.shader == HDRP_UNLIT:
        b = m.tex.get('_UnlitColorMap')
        c = m.colors.get('_UnlitColor', (1, 1, 1, 1))
        return material(m.name, URP_PARTICLE, kw, queue, m.instancing, tag, [('_BaseMap', b[0], b[1], b[2])] if b and b[0] else [], fl, {'_BaseColor': c, '_Color': c}, m.dsgi, off)
    if m.shader != HDRP_LIT: return None
    base = m.tex.get('_BaseColorMap')
    st = base[1:3] if base else (('1', '1'), ('0', '0'))      # HDRP/Lit tiles every map with the base map's transform
    tex = []
    if base and base[0]: tex += [('_BaseMap', base[0], *st), ('_MainTex', base[0], *st)]
    n = m.tex.get('_NormalMap')
    if n and n[0] and '_NORMALMAP' in m.keywords: tex.append(('_BumpMap', n[0], *st)); kw.append('_NORMALMAP')
    fl.update(_BumpScale=m.f('_NormalScale', 1), _WorkflowMode=1, _SmoothnessTextureChannel=0, _SpecularHighlights=1, _EnvironmentReflections=1, _OcclusionStrength=1 - m.f('_AORemapMin', 0))
    mask = m.tex.get('_MaskMap')
    smooth, metal = m.f('_Smoothness', 0.5), m.f('_Metallic', 0)
    if mask and mask[0] and '_MASKMAP' in m.keywords:
        # HDRP mask = R metallic, G occlusion, B detail, A smoothness; URP reads metallic R + smoothness A and occlusion G: same texture, no repack
        tex.append(('_OcclusionMap', mask[0], *st)); kw.append('_OCCLUSIONMAP')
        smooth = m.f('_SmoothnessRemapMax', 1)
        if m.f('_MetallicRemapMax', 1) > 0.01 and metallic_mask(mask[3], textures):
            tex.append(('_MetallicGlossMap', mask[0], *st)); kw.append('_METALLICSPECGLOSSMAP')
        else: smooth *= 0.6; metal = 0           # no map read: about the mean of the smoothness channel
        if m.f('_SmoothnessRemapMin', 0) > 0.05: warn.append('%s: smoothness remap min %.2f is lost' % (path, m.f('_SmoothnessRemapMin', 0)))
    fl.update(_Smoothness=smooth, _Metallic=metal)
    e = m.colors.get('_EmissiveColor', (0, 0, 0, 1))
    em = m.tex.get('_EmissiveColorMap')
    gi = m.gi
    if max(e[:3]) > 0.0005:
        kw.append('_EMISSION'); gi = '0'
        if em and em[0]: tex.append(('_EmissionMap', em[0], *em[1:3]))
    c = m.colors.get('_BaseColor', (1, 1, 1, 1))
    for k in m.keywords:
        if k in ('_HEIGHTMAP', '_PIXEL_DISPLACEMENT', '_DETAIL_MAP', '_MATERIAL_FEATURE_SUBSURFACE_SCATTERING', '_MATERIAL_FEATURE_CLEAR_COAT'): warn.append('%s: %s has no phone equivalent' % (path, k))
    return material(m.name, URP_LIT, kw, queue, m.instancing, tag, tex, fl, {'_BaseColor': c, '_Color': c, '_EmissionColor': tuple(x * EMISSIVE for x in e[:3]) + (1,)}, m.dsgi, off, gi=gi)


def phone_materials(out, root):
    """Materials only the phone has: sky, blob, plain terrain, and holders that keep the shader variants run-time code switches on."""
    d = os.path.join(root, MOBILE, 'Resources/Mobile')
    def put(name, text):
        out.write(os.path.join(d, name + '.mat'), text)
        out.write(os.path.join(d, name + '.mat.meta'), 'fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % guid_of(name + '.mat'))
    put('MobileSky', material('MobileSky', guid_of('MobileSky.shader'), tag='Background', version=False))
    put('MobileBlob', material('MobileBlob', guid_of('MobileBlob.shader'), tag='Transparent', version=False))
    put('Ground', material('Ground', guid_of('MobileGround.shader'), version=False))
    combos = [(), ('_NORMALMAP',), ('_EMISSION',), ('_EMISSION', '_NORMALMAP'), ('_NORMALMAP', '_OCCLUSIONMAP'), ('_NORMALMAP', '_OCCLUSIONMAP', '_METALLICSPECGLOSSMAP'), ('_ALPHATEST_ON',), ('_ALPHATEST_ON', '_NORMALMAP'),
              ('_SURFACE_TYPE_TRANSPARENT',), ('_SURFACE_TYPE_TRANSPARENT', '_NORMALMAP'), ('_SURFACE_TYPE_TRANSPARENT', '_EMISSION')]
    for i, k in enumerate(combos):
        clear = '_SURFACE_TYPE_TRANSPARENT' in k; cut = '_ALPHATEST_ON' in k
        fl = dict(TRANSPARENT if clear else OPAQUE); fl['_AlphaClip'] = int(cut)
        put('Variant%02d' % i, material('Variant%02d' % i, URP_LIT, k, 3000 if clear else 2450 if cut else -1, tag='Transparent' if clear else 'TransparentCutout' if cut else 'Opaque', floats=fl, colors={'_EmissionColor': (1, 1, 1, 1)} if '_EMISSION' in k else {}, gi='0' if '_EMISSION' in k else '4'))
    put('VariantParticle', material('VariantParticle', URP_PARTICLE, ('_SURFACE_TYPE_TRANSPARENT',), 3000, tag='Transparent', floats=TRANSPARENT))
    return 4 + len(combos)


# ---------------------------------------------------------------- textures
ANDROID = """  - serializedVersion: %s
    buildTarget: Android
    maxTextureSize: %d
    resizeAlgorithm: 0
    textureFormat: %d
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 1
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
"""


def texture_rule(path, meta):
    """(max size, ASTC block) for a texture. Close-up ground and leaves keep 1K; masks and packs shrink."""
    size = int((re.search(r'^  maxTextureSize: (\d+)', meta, re.M) or re.search(r'maxTextureSize: (\d+)', meta) or [0, 2048])[1])
    kind = int((re.search(r'^  textureType: (\d+)', meta, re.M) or [0, 0])[1])
    stem = os.path.splitext(os.path.basename(path))[0].lower()
    if kind == 1: return min(size, 1024 if '/Look/' in path else 512), ASTC['5x5']
    if kind in (2, 8) or '/UI/' in path or '/Branding/' in path: return min(size, 1024), ASTC['5x5']
    if stem.endswith(('_m', '_mask', '_maskmap', '_metallicsmoothness', '_ao', '_roughness', '_extra')): return min(size, 512), ASTC['8x8']
    return min(size, 1024), ASTC['6x6']


def android_meta(path, meta):
    if 'TextureImporter:' not in meta or 'platformSettings:' not in meta: return None
    if re.search(r'textureCompression: 0', meta.split('platformSettings:')[1].split('buildTarget: ', 2)[1]): return None    # uncompressed on purpose (data maps)
    size, fmt = texture_rule(path, meta)
    ver = (re.search(r'platformSettings:\n  - serializedVersion: (\d+)', meta) or [0, '4'])[1]
    meta = re.sub(r'  - serializedVersion: \d+\n    buildTarget: Android\n(?:    .*\n)+', '', meta)
    return meta.replace('platformSettings:\n', 'platformSettings:\n' , 1).replace('  spriteSheet:\n', ANDROID % (ver, size, fmt) + '  spriteSheet:\n', 1), size, fmt


# ---------------------------------------------------------------- project files
def packages(root, out):
    p = os.path.join(root, 'Packages/manifest.json'); d = json.loads(read(p)); dep = d['dependencies']
    if 'com.unity.render-pipelines.high-definition' not in dep: sys.exit('manifest has no HDRP: already converted?')
    del dep['com.unity.render-pipelines.high-definition']
    dep['com.unity.render-pipelines.universal'] = URP_VERSION
    d['dependencies'] = dict(sorted(dep.items(), key=lambda k: ('.modules.' in k[0], k[0])))
    out.write(p, json.dumps(d, indent=2) + '\n')
    p = os.path.join(root, 'Packages/packages-lock.json'); d = json.loads(read(p)); dep = d['dependencies']
    for k in ('high-definition', 'high-definition-config'): dep.pop('com.unity.render-pipelines.' + k, None)
    dep.pop('com.unity.visualeffectgraph', None)
    dep['com.unity.render-pipelines.universal'] = {'version': URP_VERSION, 'depth': 0, 'source': 'builtin', 'dependencies': {
        'com.unity.render-pipelines.core': URP_VERSION, 'com.unity.shadergraph': URP_VERSION, 'com.unity.render-pipelines.universal-config': '17.0.3'}}
    dep['com.unity.render-pipelines.universal-config'] = {'version': '17.0.3', 'depth': 1, 'source': 'builtin', 'dependencies': {'com.unity.render-pipelines.core': '17.0.3'}}
    d['dependencies'] = dict(sorted(dep.items()))
    out.write(p, json.dumps(d, indent=2) + '\n')


def sub1(pattern, repl, s, what, count=1):
    s, n = re.subn(pattern, repl, s, flags=re.M)
    if n < count: sys.exit('to_urp: could not find ' + what)
    return s


def project_settings(root, out):
    P = lambda n: os.path.join(root, 'ProjectSettings', n)
    ref = lambda n: '{fileID: 11400000, guid: %s, type: 2}' % re.search(r'guid: (\w+)', read(os.path.join(root, OVERLAY, 'Settings', n + '.meta'))).group(1)
    s = read(P('ProjectSettings.asset'))
    for target in ('Android', 'Standalone', 'iPhone'):
        m = re.search(r'^    %s: ([^\n]*DOTWEEN[^\n]*)$' % target, s, re.M)
        if not m:
            if target == 'Android': sys.exit('to_urp: no Android scripting defines')
            continue
        if DEFINE not in m.group(1).split(';'): s = s[:m.end()] + ';' + DEFINE + s[m.end():]
    out.write(P('ProjectSettings.asset'), s)
    s = read(P('GraphicsSettings.asset'))
    s = sub1(r'm_CustomRenderPipeline: .*', 'm_CustomRenderPipeline: ' + ref('MazraaURP_Mid.asset'), s, 'm_CustomRenderPipeline')
    s = sub1(r'^  m_RenderPipelineGlobalSettingsMap:.*(?:\n    .*)*', '  m_RenderPipelineGlobalSettingsMap:\n    UnityEngine.Rendering.Universal.UniversalRenderPipeline: ' + ref('UniversalRenderPipelineGlobalSettings.asset'), s, 'global settings map')
    s = sub1(r'm_FogKeepLinear: \d', 'm_FogKeepLinear: 0', s, 'fog'); s = sub1(r'm_FogKeepExp2: \d', 'm_FogKeepExp2: 0', s, 'fog')
    s = sub1(r'm_FogStripping: \d', 'm_FogStripping: 1', s, 'fog'); s = sub1(r'm_FogKeepExp: \d', 'm_FogKeepExp: 1', s, 'fog')
    out.write(P('GraphicsSettings.asset'), s)
    s = read(P('QualitySettings.asset'))
    parts = re.split(r'(?=^  - serializedVersion: \d+\n    name: )', s, flags=re.M)
    if len(parts) != 5: sys.exit('to_urp: expected 4 quality levels, found %d' % (len(parts) - 1))
    for i, tier in enumerate(('Low', 'Mid', 'High', 'High')):
        q = parts[i + 1]
        q = sub1(r'customRenderPipeline: \{[^}]*\}', 'customRenderPipeline: ' + ref('MazraaURP_%s.asset' % tier), q, 'quality pipeline')
        q = sub1(r'^    excludedTargetPlatforms:.*(?:\n    - .*)*', '    excludedTargetPlatforms: []', q, 'excluded platforms')
        for k, v in dict(vSyncCount=0, realtimeReflectionProbes=0, skinWeights=2 if i == 0 else 4, anisotropicTextures=0 if i == 0 else 1, globalTextureMipmapLimit=1 if i == 0 else 0, enableLODCrossFade=0).items():
            q = sub1(r'^    %s: .*$' % k, '    %s: %d' % (k, v), q, k)
        parts[i + 1] = q
    s = ''.join(parts)
    s = sub1(r'^    Android: \d+$', '    Android: 1', s, 'default quality')
    out.write(P('QualitySettings.asset'), s)


def scenes(out):
    """No baked light on phones. The scenes carry an old bake with a shadow mask for a sun that never moves; URP uses it past the
    real shadow distance, so the farm's ground was near-black from ~30 m on. The sun and sky here are always live."""
    n = 0
    for p in re.findall(r'path: (Assets/\S.*\.unity)', read('ProjectSettings/EditorBuildSettings.asset')):
        if not os.path.exists(p): continue
        s = read(p)
        t = re.sub(r'm_LightingDataAsset: \{[^}]*\}', 'm_LightingDataAsset: {fileID: 0}', s)
        t = re.sub(r'^  m_Lightmapping: [12]$', '  m_Lightmapping: 4', t, flags=re.M)
        if t != s: out.write(p, t); n += 1
    return n


def main():
    a = argparse.ArgumentParser(); a.add_argument('--yes-modify-checkout', action='store_true'); a.add_argument('--force', action='store_true'); a.add_argument('--check', action='store_true'); a.add_argument('--root', default='.')
    a = a.parse_args(); root = a.root
    if not a.check and not a.yes_modify_checkout: sys.exit(__doc__)
    if not a.check and not a.force and subprocess.run(['git', '-C', root, 'status', '--porcelain', '--untracked-files=no'], capture_output=True, text=True).stdout.strip():
        sys.exit('to_urp: this checkout has uncommitted changes. Use a throwaway checkout (or --force on a build machine).')
    os.chdir(root); root = '.'
    out = Out(a.check)
    if not a.check and os.path.exists(MOBILE): sys.exit('to_urp: Assets/Mobile exists: already converted')
    guids = {}
    for base, _, files in os.walk('Assets'):
        for f in files:
            if f.endswith('.meta'):
                m = re.search(r'^guid: (\w+)', read(os.path.join(base, f)), re.M)
                if m: guids[m.group(1)] = os.path.join(base, f[:-5])
    packages(root, out); project_settings(root, out)

    count, warn, left = collections.Counter(), [], []
    for base, _, files in os.walk('Assets'):
        for f in sorted(files):
            p = os.path.join(base, f)
            if f.endswith('.mat'):
                m = Mat(read(p)); t = convert(p, m, guids, warn)
                if t: out.write(p, t); count[re.search(r'm_Shader: \{fileID: 4800000, guid: (\w+)', t).group(1)] += 1
                elif m.shader and not m.shader.startswith('0000') and m.shader not in guids: left.append(p)
    n_scenes = scenes(out)
    n_phone = phone_materials(out, root)
    dropped = lambda p: any(p.replace(os.sep, '/').startswith(d) for d in DROP)
    for g, p in sorted(guids.items(), key=lambda x: x[1]):      # a new HDRP shader would be pink on the phone: say so before Unity does
        if p.endswith('.shader') and not dropped(p) and os.path.exists(p) and any(k in read(p) for k in HDRP_TEXT): left.append(p + ' (HDRP-only shader: add a phone version or a DROP entry)')

    kinds, mem = collections.Counter(), collections.Counter()
    for base, _, files in os.walk('Assets'):
        if any(base.replace(os.sep, '/').startswith(d) for d in DROP): continue
        for f in files:
            if not f.endswith('.meta'): continue
            p = os.path.join(base, f); t = read(p); r = android_meta(p[:-5], t)
            if not r or not os.path.exists(p[:-5]): continue
            out.write(p, r[0]); kinds[(r[1], r[2])] += 1
            if '/Resources/' in p:
                w = h = r[1]
                try:
                    from PIL import Image
                    Image.MAX_IMAGE_PIXELS = None
                    w, h = Image.open(p[:-5]).size; k = min(1, r[1] / max(w, h)); w, h = w * k, h * k
                except Exception: pass
                mem['/'.join(p.split('/')[2:4])] += w * h * ASTC_BITS[r[2]] / 8 * 4 / 3

    for d in DROP: out.remove(d)
    if not a.check:
        shutil.copytree(OVERLAY, MOBILE, dirs_exist_ok=True)
        for base, _, files in os.walk(MOBILE):
            for f in files:       # stable guids for shaders and scripts that carry no .meta
                p = os.path.join(base, f)
                if f.endswith('.meta') or os.path.exists(p + '.meta'): continue
                kind = 'ShaderImporter' if f.endswith('.shader') else 'MonoImporter' if f.endswith('.cs') else 'DefaultImporter'
                out.write(p + '.meta', 'fileFormatVersion: 2\nguid: %s\n%s:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % (guid_of(f), kind))

    names = {URP_LIT: 'URP/Lit', URP_PARTICLE: 'URP/Particles/Unlit', URP_TERRAIN: 'URP/Terrain/Lit', guid_of('MobileFoliage.shader'): 'Mazraa/MobileFoliage', guid_of('MobileGround.shader'): 'Mazraa/MobileGround', guid_of('MobileWater.shader'): 'Mazraa/MobileWater', guid_of('MobileParticle.shader'): 'Mazraa/MobileParticle'}
    print('to_urp%s: %d files changed' % (' (check only)' if a.check else '', out.n))
    print('  materials: ' + ', '.join('%d %s' % (v, names.get(k, k)) for k, v in count.most_common()) + ', %d phone-only; baked light removed from %d scenes' % (n_phone, n_scenes))
    print('  textures: ' + ', '.join('%d at %d px ASTC %s' % (v, k[0], {b: a for a, b in ASTC.items()}[k[1]]) for k, v in sorted(kinds.items())))
    print('  Resources textures if all were loaded: %.0f MB (' % (sum(mem.values()) / 1048576) + ', '.join('%s %.0f' % (k, v / 1048576) for k, v in mem.most_common(6)) + ')')
    for w in warn: print('  note: ' + w)
    for l in left: print('  UNKNOWN SHADER (pink?): ' + l)
    if left: sys.exit(2)


if __name__ == '__main__': main()
