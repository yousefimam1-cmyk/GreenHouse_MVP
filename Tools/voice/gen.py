#!/usr/bin/env python3
"""Speak a list of lines with a free engine on a CPU.  gen.py ENGINE jobs.json OUTDIR [--refs DIR] [--shard i/n]
jobs.json: [{"id","text","voice","design"?,"ref_text"?,"seed"?}]
 vox      openbmb/VoxCPM2 (Apache-2.0). With "design" it invents a new voice from a description: nobody is copied.
 fasee7   VoxCPM2 + Wittify/Fasee7-Najdi-Small (Apache-2.0), Najdi
 namaa_eg NAMAA-Space/NAMAA-Egyptian-TTS (MIT) on ResembleAI/chatterbox (MIT)
 namaa_sa NAMAA-Space/NAMAA-Saudi-TTS (MIT)
The speaker is always REFS/<voice>.wav, a voice that "vox" invented; never a recording of a person."""
import argparse, json, os, sys, time
import numpy as np, soundfile as sf

ap = argparse.ArgumentParser()
ap.add_argument('engine'); ap.add_argument('jobs'); ap.add_argument('out')
ap.add_argument('--refs', default=''); ap.add_argument('--shard', default='0/1'); ap.add_argument('--steps', type=int, default=12)
a = ap.parse_args()
i, n = map(int, a.shard.split('/'))
jobs = json.load(open(a.jobs, encoding='utf-8'))[i::n]
os.makedirs(a.out, exist_ok=True)
import torch
torch.set_num_threads(os.cpu_count())

def seed(s):
    import random
    random.seed(s); np.random.seed(s); torch.manual_seed(s)

if a.engine in ('vox', 'fasee7'):
    from voxcpm import VoxCPM
    kw = {}
    if a.engine == 'fasee7':
        from huggingface_hub import snapshot_download
        from voxcpm.model.voxcpm2 import LoRAConfig
        kw['lora_weights_path'] = snapshot_download('Wittify/Fasee7-Najdi-Small', allow_patterns=['lora_*'])
        kw['lora_config'] = LoRAConfig(**json.load(open(os.path.join(kw['lora_weights_path'], 'lora_config.json')))['lora_config'])
    model = VoxCPM.from_pretrained('openbmb/VoxCPM2', load_denoiser=False, optimize=False, device='cpu', **kw)
    sr = model.tts_model.sample_rate
    def say(j):
        text = j['text']; g = dict(cfg_value=j.get('cfg', 2.0), inference_timesteps=a.steps, max_len=60 + 5 * len(text), retry_badcase_max_times=2)
        seed(j.get('seed', 42))
        if j.get('design'): return model.generate(text='(' + j['design'] + ')' + text, **g)
        ref = os.path.join(a.refs, j['voice'] + '.flac')
        if j.get('ref_text'): return model.generate(text=text, prompt_wav_path=ref, prompt_text=j['ref_text'], reference_wav_path=ref, **g)
        return model.generate(text=('(' + j['style'] + ')' if j.get('style') else '') + text, reference_wav_path=ref, **g)
else:
    from chatterbox.mtl_tts import ChatterboxMultilingualTTS
    from huggingface_hub import hf_hub_download
    from safetensors.torch import load_file
    model = ChatterboxMultilingualTTS.from_pretrained(device='cpu')
    repo = {'namaa_eg': 'NAMAA-Space/NAMAA-Egyptian-TTS', 'namaa_sa': 'NAMAA-Space/NAMAA-Saudi-TTS'}[a.engine]
    model.t3.load_state_dict(load_file(hf_hub_download(repo, 't3_mtl23ls_v2.safetensors')))
    model.t3.eval(); sr = model.sr
    def say(j):
        seed(j.get('seed', 42))
        return model.generate(j['text'], language_id='ar', audio_prompt_path=os.path.join(a.refs, j['voice'] + '.flac'),
                              exaggeration=j.get('ex', 0.5), cfg_weight=j.get('cfgw', 0.5), temperature=j.get('temp', 0.7)).squeeze(0).numpy()

spent = heard = 0.0
for j in jobs:
    path = os.path.join(a.out, j['id'] + '.wav')
    if os.path.exists(path): continue
    t = time.time()
    try: w = np.asarray(say(j), dtype=np.float32).squeeze()
    except Exception as e: print('FAIL', j['id'], repr(e), flush=True); continue
    sf.write(path, w, sr); dt = time.time() - t; spent += dt; heard += len(w) / sr
    print(f"{j['id']}  {len(w)/sr:.1f}s in {dt:.0f}s", flush=True)
print(f'total {heard:.0f}s of speech in {spent:.0f}s = {spent/max(heard,.1):.1f}x')
if jobs and not heard and not all(os.path.exists(os.path.join(a.out, j['id'] + '.wav')) for j in jobs): sys.exit('nothing was spoken')
