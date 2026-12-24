#!/usr/bin/env python3
"""Quick phone compile check without Unity: every game script + MobileOverlay with MAZRAA_URP, against the headless stand-ins.
Finds HDRP members the shim lacks. It does not prove the real URP API: the CI build does that. Needs mcs and
Tests/Headless/Newtonsoft.Json.dll (Tests/Headless/run.sh fetches it)."""
import glob, os, re, subprocess, sys, tempfile
root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..')); H = os.path.join(root, 'Tests/Headless')
tmp = tempfile.mkdtemp(prefix='phonecheck')


def strip(s):
    """Remove the fake HighDefinition namespaces: the shim takes their place."""
    while True:
        m = re.search(r'namespace UnityEngine\.Rendering\.HighDefinition\s*\{', s)
        if not m: return s
        i, d = m.end(), 1
        while d: d += {'{': 1, '}': -1}.get(s[i], 0); i += 1
        s = s[:m.start()] + s[i:]


files = []
for f in ('FakeUnity', 'FakePkg', 'FakeLook', 'FakeHdrp', 'FakeParity', 'FakePerf'):
    s = strip(open(os.path.join(H, f + '.cs')).read())
    s = s.replace('public class VolumeParameter<T> { public bool overrideState; public T value;', 'public abstract class VolumeParameter { public bool overrideState; }\n    public class VolumeParameter<T> : VolumeParameter { public VolumeParameter() { } protected VolumeParameter(T v, bool o) { value = v; overrideState = o; } public T value;')
    s = s.replace('public struct SphericalHarmonicsL2 { }', '').replace('public class VolumeProfile : ScriptableObject\n    {', 'public class VolumeProfile : ScriptableObject\n    {\n        public System.Collections.Generic.List<VolumeComponent> components = new System.Collections.Generic.List<VolumeComponent>();')
    p = os.path.join(tmp, f + '.cs'); open(p, 'w').write(s); files.append(p)
game = [p for p in glob.glob(root + '/Assets/Scripts/**/*.cs', recursive=True)]
cmd = ['mcs', '-langversion:Latest', '-target:library', '-define:MAZRAA_URP', '-nowarn:0169,0414,0649,0067,0618,0108,0114,0660,0661,0219,0168', '-r:' + H + '/Newtonsoft.Json.dll', '-r:System.Net.Http.dll' if False else '-r:System.dll', '-out:' + tmp + '/phone.dll',
       os.path.join(root, 'Tools/mobile/FakeUrp.cs')] + files + game + glob.glob(root + '/MobileOverlay/Assets/Mobile/Scripts/*.cs')
r = subprocess.run(cmd, capture_output=True, text=True)
err = sorted(set(l for l in (r.stdout + r.stderr).splitlines() if 'error' in l))
print('\n'.join(l.replace(root + '/', '').replace(tmp + '/', '') for l in err[:60]) or 'phone scripts compile (against stand-ins)')
sys.exit(r.returncode)
