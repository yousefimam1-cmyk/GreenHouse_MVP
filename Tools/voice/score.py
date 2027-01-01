#!/usr/bin/env python3
"""Do the words come back, and which accent does a machine hear?  score.py jobs.json WAVDIR out.json [whisper size]
Whisper writes down each clip (character error rate against the text); badrex/mms-300m-arabic-dialect-identifier (CC BY 4.0,
only used to check) guesses the accent. Neither replaces a native ear."""
import json, os, re, sys, glob
import numpy as np, librosa
jobs = {j['id']: j for j in json.load(open(sys.argv[1], encoding='utf-8'))}
size = 'large-v3-turbo'
I, N = map(int, (sys.argv[4] if len(sys.argv) > 4 else '0/1').split('/'))
from faster_whisper import WhisperModel
W = WhisperModel(size, device='cpu', compute_type='int8')
from transformers import pipeline
D = pipeline('audio-classification', model='badrex/mms-300m-arabic-dialect-identifier', device='cpu')
# what sounds were really made (jim or gim, qaf or hamza): a phoneme recogniser, Apache-2.0
import torch
from huggingface_hub import hf_hub_download
from transformers import Wav2Vec2ForCTC
PH = 'facebook/wav2vec2-xlsr-53-espeak-cv-ft'
P = Wav2Vec2ForCTC.from_pretrained(PH).eval(); VOC = {v: k for k, v in json.load(open(hf_hub_download(PH, 'vocab.json'))).items()}
def phones(y):
    x = torch.tensor((y - y.mean()) / (y.std() + 1e-7))[None].float()
    with torch.no_grad(): t = P(x).logits[0].argmax(-1).tolist()
    return ' '.join(VOC[c] for i, c in enumerate(t) if c != P.config.pad_token_id and (i == 0 or t[i - 1] != c) and not VOC[c].startswith('<'))

def norm(s):
    s = re.sub(r'[\u064b-\u0652\u0670\u0640]', '', s)
    s = re.sub('[أإآٱ]', 'ا', s).replace('ى', 'ي').replace('ة', 'ه').replace('ؤ', 'و').replace('ئ', 'ي')
    return re.sub(r'[^\u0621-\u064a0-9 ]', ' ', s)
def dist(a, b):
    p = list(range(len(b) + 1))
    for i, x in enumerate(a, 1):
        q = [i]
        for k, y in enumerate(b, 1): q.append(min(p[k] + 1, q[-1] + 1, p[k-1] + (x != y)))
        p = q
    return p[-1]
out = []
for f in sorted(glob.glob(os.path.join(sys.argv[2], '**', '*.wav'), recursive=True))[I::N]:
    id = os.path.basename(f)[:-4]
    if id not in jobs: continue
    y, _ = librosa.load(f, sr=16000)
    seg, _ = W.transcribe(y, language='ar', beam_size=5, condition_on_previous_text=False)
    heard = ' '.join(s.text.strip() for s in seg)
    want = jobs[id].get('plain') or jobs[id]['text']
    a, b = norm(want).replace(' ', ''), norm(heard).replace(' ', '')
    dia = {d['label']: round(d['score'], 2) for d in D({'raw': y, 'sampling_rate': 16000}, top_k=5)}
    f0 = librosa.yin(y, fmin=60, fmax=450, sr=16000); rms = librosa.feature.rms(y=y, frame_length=2048, hop_length=512)[0]
    m = min(len(f0), len(rms)); v = f0[:m][rms[:m] > rms.max() * .2]
    r = dict(id=id, dir=os.path.relpath(os.path.dirname(f), sys.argv[2]), cer=round(dist(a, b) / max(1, len(a)), 3), sec=round(len(y)/16000, 2),
             cps=round(len(a) / (len(y)/16000), 1), f0=int(np.median(v)) if len(v) else 0, dialect=dia, want=want, heard=heard, phones=phones(y))
    out.append(r); print(r['dir'], id, r['cer'], r['sec'], r['f0'], max(dia, key=dia.get), heard, '|', r['phones'], flush=True)
json.dump(out, open(sys.argv[3], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
