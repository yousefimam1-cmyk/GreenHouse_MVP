#!/usr/bin/env python3
"""CI only, on a throw-away checkout: turn the HDRP project into a bare URP one so an APK can be built.
Used only while Tools/mobile/to_urp.py (the real mobile graphics path) is missing. Old URP assets come from the last URP commit.
Usage: urp_fallback.py --yes-modify-checkout"""
import json, os, re, shutil, subprocess, sys
if '--yes-modify-checkout' not in sys.argv: sys.exit('refusing: this rewrites the checkout, pass --yes-modify-checkout')
HDRP_SWITCH = 'bdab4513860551bfb65181148436c1c403bf005a'
def sh(*a): return subprocess.run(a, check=True, capture_output=True).stdout
sh('git', 'fetch', '--depth=2', 'origin', HDRP_SWITCH)
OLD = HDRP_SWITCH + '^'
def rd(p): return open(p, encoding='utf-8', errors='surrogateescape', newline='').read()
def wr(p, t):
    os.makedirs(os.path.dirname(p) or '.', exist_ok=True)
    open(p, 'w', encoding='utf-8', errors='surrogateescape', newline='').write(t)

m = json.load(open('Packages/manifest.json'))
m['dependencies'].pop('com.unity.render-pipelines.high-definition', None)
m['dependencies']['com.unity.render-pipelines.universal'] = '17.3.0'
json.dump(m, open('Packages/manifest.json', 'w'), indent=2)
if os.path.exists('Packages/packages-lock.json'):
    l = json.load(open('Packages/packages-lock.json')); o = json.loads(sh('git', 'show', OLD + ':Packages/packages-lock.json'))['dependencies']
    for k in ('com.unity.render-pipelines.high-definition', 'com.unity.render-pipelines.high-definition-config', 'com.unity.visualeffectgraph'): l['dependencies'].pop(k, None)
    for k in ('com.unity.render-pipelines.universal', 'com.unity.render-pipelines.universal-config'): l['dependencies'][k] = o[k]
    json.dump(l, open('Packages/packages-lock.json', 'w'), indent=2)

shutil.rmtree('Assets/Settings/HDRP'); os.remove('Assets/Settings/HDRP.meta')
shutil.rmtree('Assets/Scripts/Testing', ignore_errors=True)   # the PC robot pokes HDRP internals
for f in ('Mobile_RPAsset.asset', 'Mobile_Renderer.asset', 'UniversalRenderPipelineGlobalSettings.asset', 'DefaultVolumeProfile.asset'):
    for e in ('', '.meta'): wr('Assets/Settings/' + f + e, sh('git', 'show', f'{OLD}:Assets/Settings/{f}{e}').decode())
RP = re.search(r'guid: (\w+)', rd('Assets/Settings/Mobile_RPAsset.asset.meta'))[1]
for f in ('GraphicsSettings', 'QualitySettings'):
    p = f'ProjectSettings/{f}.asset'; t = rd(p)
    t = re.sub(r'(ustomRenderPipeline: \{fileID: 11400000, guid: )\w+', r'\g<1>' + RP, t)
    t = t.replace('m_RenderPipelineGlobalSettingsMap: {}', 'm_RenderPipelineGlobalSettingsMap:\n    UnityEngine.Rendering.Universal.UniversalRenderPipeline: {fileID: 11400000, guid: 18dc0cd2c080841dea60987a38ce93fa, type: 2}')
    wr(p, t)
p = 'ProjectSettings/ProjectSettings.asset'; t = rd(p)
t = re.sub(r'(scriptingDefineSymbols:\n(?:    .*\n)*?    Android: )(.*)', r'\g<1>MAZRAA_URP;\2', t, count=1)
if 'MAZRAA_URP' not in t: sys.exit('could not add MAZRAA_URP for Android')
wr(p, t)
shutil.copy(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fallback/HdrpShim.cs'), 'Assets/Scripts/Graphics/HdrpShim.cs')

SH = {'6e4ae4064600d784cac1e41a9e6f2e59': '933532a4fcc9baf4fa0491de14d08ed7',   # HDRP/Lit -> URP/Lit
      'eb607f5e8fc16e140b732f33d26c8c31': '69c1f799e772cb6438f56c23efccb782',   # HDRP/TerrainLit -> URP/Terrain/Lit
      'c4edd00ff2db5b24391a4fcb1762e459': '0406db5a14f94604a8c57ccfbc9f3b46'}   # HDRP/Unlit -> URP/Particles/Unlit
NAMES = {'_BaseColorMap': '_BaseMap', '_UnlitColorMap': '_BaseMap', '_NormalMap': '_BumpMap', '_AlphaCutoff': '_Cutoff', '_UnlitColor': '_BaseColor', '_SurfaceType': '_Surface', '_NormalScale': '_BumpScale'}
n = 0
for root, _, files in os.walk('Assets'):
    for f in files:
        if not f.endswith('.mat'): continue
        p = os.path.join(root, f); t = rd(p); hit = re.search(r'm_Shader: .*guid: (\w+)', t)
        if not hit or hit[1] not in SH: continue
        t = t.replace(hit[1], SH[hit[1]], 1)
        for a, b in NAMES.items():
            if f'- {a}:' in t: t = t.replace(f'- {b}:', f'- {b}_old:').replace(f'- {a}:', f'- {b}:')
        t = re.sub(r'disabledShaderPasses:\n(?:  - .*\n)+', 'disabledShaderPasses: []\n', t)
        wr(p, t); n += 1
print('urp_fallback:', n, 'materials, pipeline', RP)
