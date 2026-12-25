"""Writes the missing .meta files of the voice folders (stable GUIDs from the path). Clips: mono, Vorbis, loaded on demand."""
import hashlib, os
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../..')
AUDIO = open(os.path.join(ROOT, 'Assets/Resources/Sounds/coins.ogg.meta')).read().split('\n', 2)[2].replace('forceToMono: 0', 'forceToMono: 1').replace('preloadAudioData: 1', 'preloadAudioData: 0').replace('loadType: 0', 'loadType: 1')
FOLDER = 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
TEXT = 'TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
CS = 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
def meta(rel, body):
    p = os.path.join(ROOT, rel + '.meta')
    if not os.path.exists(p): open(p, 'w', newline='\n').write(f"fileFormatVersion: 2\nguid: {hashlib.md5(('mazraa-voice/' + rel).encode()).hexdigest()}\n{body}")
for d in ('Assets/Scripts/Audio/Voices', 'Assets/Resources/Data/Voices', 'Assets/Resources/Voices'):
    if not os.path.isdir(os.path.join(ROOT, d)): continue
    meta(d, FOLDER)
    for f in sorted(os.listdir(os.path.join(ROOT, d))):
        if f.endswith('.meta'): continue
        meta(f'{d}/{f}', CS if f.endswith('.cs') else AUDIO if f.endswith('.ogg') else TEXT)
