#!/usr/bin/env python3
"""Does the game still compile on the phone? Compiles every game script plus the HDRP shim with MAZRAA_URP against the headless
stand-ins (seconds, no Unity) and lists HDRP members the shim lacks. Not covered: the robot steps (Scripts/Testing, Unity only)
and the phone's own URP scripts; the URP check workflow compiles those. Needs mcs and Tests/Headless/Newtonsoft.Json.dll."""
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
for f in sorted(os.path.basename(p)[:-3] for p in glob.glob(H + '/Fake*.cs')):
    s = strip(open(os.path.join(H, f + '.cs')).read())
    s = s.replace('public class VolumeParameter<T> { public bool overrideState; public T value;', 'public abstract class VolumeParameter { public bool overrideState; }\n    public class VolumeParameter<T> : VolumeParameter { public VolumeParameter() { } protected VolumeParameter(T v, bool o) { value = v; overrideState = o; } public T value;')
    s = s.replace('public struct SphericalHarmonicsL2 { }', 'public struct SphericalHarmonicsL2 { float[] v; public float this[int c, int k] { get => v == null ? 0f : v[c * 9 + k]; set { if (v == null) v = new float[27]; v[c * 9 + k] = value; } } }').replace('public class VolumeProfile : ScriptableObject\n    {', 'public class VolumeProfile : ScriptableObject\n    {\n        public System.Collections.Generic.List<VolumeComponent> components = new System.Collections.Generic.List<VolumeComponent>();')
    p = os.path.join(tmp, f + '.cs'); open(p, 'w').write(s); files.append(p)
game = [p for p in glob.glob(root + '/Assets/Scripts/**/*.cs', recursive=True)]
cmd = ['mcs', '-langversion:Latest', '-target:library', '-define:MAZRAA_URP', '-nowarn:0169,0414,0649,0067,0618,0108,0114,0660,0661,0219,0168', '-r:' + H + '/Newtonsoft.Json.dll', '-out:' + tmp + '/phone.dll',
       os.path.join(root, 'Tools/mobile/FakeUrp.cs')] + files + game + [root + '/MobileOverlay/Assets/Mobile/Scripts/HdrpShim.cs']
r = subprocess.run(cmd, capture_output=True, text=True, stdin=subprocess.DEVNULL)   # mcs hangs on an open stdin
err = sorted(set(l for l in (r.stdout + r.stderr).splitlines() if ': error ' in l))
print('\n'.join(l.replace(root + '/', '').replace(tmp + '/', '') for l in err[:60]) or 'phone scripts compile (against stand-ins)')
sys.exit(r.returncode)
