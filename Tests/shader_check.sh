#!/bin/bash
# Compiles Mazraa's hand-written HDRP shaders with DXC against the real HDRP headers of the editor's version (6000.3), without Unity.
# Meant for a GitHub runner (downloads DXC and a sparse copy of the public Graphics repository). Prints the first errors of each stage.
set -e
root=$(cd "$(dirname "$0")/.." && pwd); w=${1:-/tmp/shader_check}; mkdir -p "$w"; cd "$w"
if [ ! -d pk ]; then
  git clone -q --depth 1 --filter=blob:none --sparse -b 6000.3/staging https://github.com/Unity-Technologies/Graphics pk
  (cd pk && GIT_LFS_SKIP_SMUDGE=1 git sparse-checkout set --no-cone '/Packages/com.unity.render-pipelines.core/**/*.hlsl' '/Packages/com.unity.render-pipelines.high-definition/Runtime/**/*.hlsl' '/Packages/com.unity.render-pipelines.high-definition-config/Runtime/*')
fi
if [ ! -d dxc ]; then
  # the newest release does not always carry a Linux build: take the first of the last ten that does
  for tag in $(gh release list -R microsoft/DirectXShaderCompiler -L 10 --json tagName -q '.[].tagName'); do
    if gh release download "$tag" -R microsoft/DirectXShaderCompiler -p 'linux_dxc*.tar.gz' -O dxc.tgz --clobber 2>/dev/null; then echo "DXC $tag"; mkdir dxc; tar xzf dxc.tgz -C dxc; break; fi
  done
fi
python3 - "$root" "$w" <<'P'
import glob, os, re, shutil, subprocess, sys
root, w = sys.argv[1:3]
dxc = glob.glob(w + '/dxc/**/bin/dxc', recursive=True)[0]; os.chmod(dxc, 0o755)
env = dict(os.environ, LD_LIBRARY_PATH=os.path.dirname(dxc) + '/../lib')
src = root + '/Assets/Scripts/Graphics/Weather/Shaders'; bad = 0
for f in sorted(glob.glob(src + '/*.shader')):
    for m in re.findall(r'HLSLPROGRAM(.*?)ENDHLSL', open(f).read(), re.S):
        code = '\n'.join('' if l.strip().startswith('#pragma') else l for l in m.split('\n'))
        for prof, entry, stage in (('vs_6_0', 'Vert', 'VERTEX'), ('ps_6_0', 'Frag', 'FRAGMENT')):
            p = w + '/t.hlsl'; open(p, 'w').write(code)
            d = ['SHADER_API_VULKAN=1', 'UNITY_COMPILER_DXC=1', 'SHADER_TARGET=45', 'UNITY_VERSION=60000310', 'SHADER_STAGE_%s=1' % stage]
            r = subprocess.run([dxc, '-spirv', '-T', prof, '-E', entry, '-I', src, '-I', w + '/pk', '-HV', '2018', '-Wno-everything', '-fspv-target-env=vulkan1.1', '-fvk-use-dx-layout', '-Fo', w + '/o.spv'] + sum([['-D', x] for x in d], []) + [p], capture_output=True, text=True, env=env)
            print('PASS' if r.returncode == 0 else 'FAIL', 'shader', os.path.basename(f), entry)
            if r.returncode: bad += 1; print('\n'.join([l for l in r.stderr.split('\n') if 'error' in l][:12]) or r.stderr[:1500])
sys.exit(1 if bad else 0)
P
