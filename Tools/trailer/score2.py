import sys; sys.path.insert(0,'/home/claude/wt/mz-film/Tools/audio')
import numpy as np, score as C, synth as S
from scipy.io import wavfile
from scipy.signal import resample_poly
SR=S.SR
def sub(v,f0=70,f1=34,d=1.6):
    n=int(d*SR); t=np.arange(n)/SR; f=f1+(f0-f1)*np.exp(-t*9); y=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t*2.6); k=np.random.default_rng(3).standard_normal(n); y+=S.lp(k,900)*np.exp(-t*30)*.8; return np.tanh(y*1.6)*v
def rise(d,v):
    n=int(d*SR); t=np.arange(n)/n; k=np.random.default_rng(9).standard_normal(n); out=np.zeros(n); m=12
    for i in range(m):
        a,b=i*n//m,(i+1)*n//m; e=min(n,b+2000); s=max(0,a-2000); seg=S.bp(k[s:e],250*2**(i/m*4),700*2**(i/m*4)); w=np.ones(e-s); q=min(4000,(e-s)//2); w[:q]=np.linspace(0,1,q) if s else 1; w[-q:]*=np.linspace(1,0,q) if e<n else 1; out[s:e]+=seg*w
    return out*(t**2.2)*v
def make(kind):
    V=kind=='v'
    # bars: hook, land, work, storm, breath, logo
    H,L,W,ST,B,E=(0,2,4,7,9,10) if V else (0,2,6,12,15,17); N=13 if V else 19
    p=C.Piece('tr2','bayati','D',100,N,seed=31,tail=3,t60=2.2)
    def boom(b,beat=0,v=1.): p.mix(S.drum('D',v),p.at(b,beat),'drum'); p.mix(sub(.75*v),p.at(b,beat),'drum',0)
    R="0:.5 0:.5 3:.5 4:.5 3:.5 2:.5 1:.5 2:.5"; R2="0:.5 0:.5 3:.5 4:.5 5:.5 4:.5 3:.5 4:.5"
    # hook
    for b in range(H,L): p.line('oud',b,R if b%2==0 else R2,.62,-1); p.groove(b,1,'DkkTDkTk',.62); boom(b,0,1.); boom(b,2,.55); p.groove(b,1,'*.*.*.**',.3)
    p.line('qanun',H,"7:.5 7:.5 10:.5 11:.5 10:.5 9:.5 8:1 | 7:2 r:2",.3,0)
    # the two countries
    A="7:1.5 6:.5 5:1 4:1 | 5:.5 4:.5 3:.5 4:.5 4:2 | 3:1 4:.5 3:.5 2:1 3:1 | 1:.5 2:.5 0:3"
    n=W-L; phr=' | '.join(A.split(' | ')[:n]) if n==4 else ' | '.join(A.split(' | ')[2:4])
    p.line('ney',L,phr,.42,0); p.line('oud',L,phr,.5,-1,double=1); p.pad(L,n,[0,4,7],.09,attack=.6,release=1.5); p.groove(L,n,'D.kTD.T*',.42); p.groove(L,n,'..*.*.*.',.24); p.arp('qanun',L,n,[7,11,10,11],.2,0,skip=0); boom(L,0,.9)
    if n==4: boom(L+2,0,.8)
    # work: everything plays
    M=ST-W; T=["4:.5 3:.5 2:.5 3:.5 4:.5 5:.5 4:1","3:.5 2:.5 1:.5 2:.5 3:.5 4:.5 3:1","7:.5 6:.5 5:.5 6:.5 7:.5 8:.5 7:1","5:.5 4:.5 3:.5 4:.5 5:.5 6:.5 5:1","7:.5 7:.5 8:.5 9:.5 8:.5 7:.5 6:.5 7:.5","9:.5 8:.5 7:.5 8:.5 9:.5 10:.5 11:1"]
    T=T if M==6 else [T[0],T[2],T[5]]
    for i in range(M):
        b=W+i; g=.5+.04*i; p.line('simsim',b,T[i],.5,0,double=0); p.line('oud',b,T[i],.52,-1); p.line('oud',b,"0:.5 0:.5 0:.5 0:.5 3:.5 3:.5 4:.5 4:.5",.34,-1)
        if i>=M//2: p.line('qanun',b,T[i],.36,1); p.line('ney',b,T[i],.26,0)
        p.groove(b,1,'DkTkDDTk',g); p.groove(b,1,'*.*.*.**',.34); boom(b,0,.85); boom(b,2.5,.4)
    p.pad(W,M,[0,4,7],.08,attack=.5,release=.8)
    for i,x in enumerate((.3,.35,.42,.5,.6,.7,.85,1.)): p.mix(S.drum('T',x),p.at(ST-1,2+i*.25),'drum')
    # storm: the tune is gone, big slow drums
    K=B-ST; boom(ST,0,1.25); p.pad(ST,K,[0,1,7],.17,-1,attack=.3,release=.6,cut=700)
    for b in range(ST,B): boom(b,0,1.15); boom(b,1.5,.7); boom(b,2,.9); p.groove(b,1,'D..DD.TT',.62)
    p.line('rababa',ST,' | '.join((["7:4","8:4","10:2 11:2"] if K==3 else ["7:4","8:2 10:2"])),.34,0); p.line('oud',ST,' | '.join(["0:.5~ 0:.5 1:.5 0:.5 3:.5 1:.5 0:1"]*K),.5,-1)
    p.mix(rise(p.beat*4*1.5,.5),p.at(B)-p.beat*4*1.5,'drum',0)
    # breath
    Q=E-B; p.pad(B,Q,[0,4,9],.13,attack=.5,release=1.2,cut=800); p.line('ney',B,"4:1.5 5:.5 4:.5 3:.5 2:1 | 3:2 4:2" if Q==2 else "4:1 5:.5 4:.5 3:1 4:1",.4,0); p.line('oud',B,"0:2 4:2 | 3:2 4:2" if Q==2 else "0:2 4:2",.34,-1)
    p.mix(rise(p.beat*2,.3),p.at(E)-p.beat*2,'drum',0)
    # logo
    boom(E,0,1.4); p.pad(E,2,[0,4,7,11],.17,attack=.05,release=3); p.line('qanun',E,"7:.25 9:.25 11:.25 14:3.25 | r:4",.4,0); p.line('oud',E,"0:1 4:1 7:2 | 0:4",.55,-1); p.line('ney',E,"7:4",.3,0); boom(E,2,.5); boom(E+1,0,.6)
    y=resample_poly(p.render(),160,147,axis=0); y=np.tanh(y/np.abs(y).max()*1.8); y/=np.abs(y).max()*1.05
    wavfile.write(f'/tmp/film/a/m_{kind}.wav',48000,(y*32767).astype(np.int16)); print(kind,len(y)/48000,E*2.4)
for k in ('w','v'): make(k)
