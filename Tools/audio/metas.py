"""Unity .meta files for the sounds: pieces are streamed, long loops stay compressed in memory, short foley is unpacked. GUIDs are stable."""
import sys, os, hashlib, glob
R = sys.argv[1]
G = lambda s: hashlib.md5(('mazraa-sound/' + s).encode()).hexdigest()
for d in ('Music', 'Sounds'):
    p = f'{R}/{d}.meta'
    if not os.path.exists(p): open(p, 'w').write(f'fileFormatVersion: 2\nguid: {G(d)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    for f in glob.glob(f'{R}/{d}/*.ogg'):
        k = os.path.getsize(f); n = os.path.basename(f); adpcm = n.startswith(('eng_', 'pump'))   # engine loops must not get Vorbis' padding: they repeat every 3 s
        load, pre, bg = (2, 0, 1) if d == 'Music' else (1, 1, 1) if k > 60000 or adpcm else (0, 1, 0)
        open(f + '.meta', 'w').write(f"""fileFormatVersion: 2
guid: {G(d + '/' + os.path.basename(f))}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: {2 if d == 'Sounds' and adpcm else 1}
    quality: {0.62 if d == 'Music' else 0.55}
    conversionMode: 0
    preloadAudioData: {pre}
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: {bg}
  ambisonic: 0
  3D: {0 if d == 'Music' else 1}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")
