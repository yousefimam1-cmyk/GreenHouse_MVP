import sys; sys.path.insert(0,'/home/claude/wt/mz-qa/Tools/audio')
import numpy as np, score as C, synth as S
from scipy.io import wavfile
from scipy.signal import resample_poly
sr,v=wavfile.read('village.wav'); v=v.astype(np.float64)/32768; bar=4*60/84
def seg(b,n,fi=.02,fo=.35):   # bars b..b+n with a tail that rings over the next splice
    a=v[int(b*bar*sr)-int(fi*sr):int(((b+n)*bar+fo)*sr)].copy(); k=int(fi*sr); a[:k]*=np.linspace(0,1,k)[:,None]; m=min(int(fo*sr),len(a)); a[-m:]*=(np.cos(np.linspace(0,np.pi/2,m))**2)[:,None]; return a
N=19; out=np.zeros((int((N*bar+3.5)*sr),2))
plan=[(20,3),(24,4),(11,4),(32,1),(33,4),(41,3)]; at=0
for i,(b,n) in enumerate(plan):
    a=seg(b,n,.02,.35 if i<len(plan)-1 else 3); g={0:1.15,1:1.25,2:1.0,3:1.4,4:1.05,5:1.0}[i]; p=max(0,int(at*bar*sr)-int(.02*sr)); a=a[int(.02*sr):] if at==0 else a; a=a[:len(out)-p]; out[p:p+len(a)]+=a*g; at+=n
# the same tune, more hands: drums and doubled melody from the game's own score engine
p=C.Piece('trailer','rast','G',84,N,seed=77,t60=2.2)
A="4:.5 3:.5 2:.5 3:.5 4:1 2:1 | 3:.5 2:.5 1:1 2:2 | 2:.5 1:.5 0:1 1:.5 2:.5 1:1 | 0:4"; B="7:1 6:.5 5:.5 6:1 4:1 | 5:.5 4:.5 3:1 4:2 | 3:.5 4:.5 3:.5 2:.5 1:1 2:1 | 0:4"
def boom(b,beat=0,v=.9): p.mix(S.drum('D',v),p.at(b,beat),'drum'); p.mix(S.drum('D',v*.7),p.at(b,beat)+.012,'drum')
boom(0,0,.8); p.pad(0,3,[0,4,7],.055); p.groove(3,4,'D.*...k*',.2); boom(3)
p.groove(7,4,'D.kTD.T*',.34); p.line('simsim',7,B,.3,0); p.pad(7,4,[0,4,7],.055); boom(7); boom(9,0,.7)
boom(11); 
for i,x in enumerate((.12,.16,.2,.26,.32,.4,.5,.6)): p.mix(S.drum('T',x),p.at(11,2+i*.25),'drum')
p.groove(12,4,'D.kTD.T*',.42); p.groove(12,4,'..k...k.',.3); p.line('qanun',12,A,.3,0); p.line('ney',12,A,.2,0); p.line('oud',12,A,.34,0); p.pad(12,4,[0,4,7],.07)
for b in (12,13,14,15): boom(b,0,.9)
boom(15,3,.7); boom(16,0,1.1); p.line('qanun',16,"7:.5 9:.5 11:3",.2,0); p.pad(16,3,[0,4,7],.07)
y=resample_poly(p.render(),160,147,axis=0)
k=min(len(y),len(out)); out[:k]+=y[:k]*.62
out/=np.abs(out).max()*1.02; wavfile.write('music_raw.wav',sr,(out*32767).astype(np.int16)); print(len(out)/sr, bar)
