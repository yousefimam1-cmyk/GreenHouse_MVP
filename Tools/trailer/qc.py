"""qc.py clip.mp4 [cuts.txt] [t0 t1]  -> flags jumps, one-frame flicker, dark/white frames, frozen frames inside shots. Sheet at 10 fps: clip.sheet.jpg"""
import sys,subprocess,numpy as np,os
p=sys.argv[1]; cuts=set(int(x) for x in open(sys.argv[2]).read().split()) if len(sys.argv)>2 and sys.argv[2]!='-' else set()
pr=subprocess.run(['ffprobe','-v','error','-select_streams','v','-show_entries','stream=width,height','-of','csv=p=0',p],capture_output=True,text=True).stdout.strip().split(','); ow,oh=int(pr[0]),int(pr[1])
w,h=(480,270) if ow>oh else (270,480)
b=subprocess.run(['ffmpeg','-v','error','-i',p,'-vf',f'scale={w}:{h}:flags=area,format=gray','-f','rawvideo','-'],capture_output=True).stdout
f=np.frombuffer(b,np.uint8).reshape(-1,h,w).astype(np.int16); n=len(f)
d=np.array([0]+[np.abs(f[i]-f[i-1]).mean() for i in range(1,n)]); m=f.reshape(n,-1).mean(1); out=[]
fl=np.zeros(n); tl=np.zeros(n); where=np.zeros(n,int)
for i in range(1,n-1):
    if i in cuts or i+1 in cuts: continue
    a,c=f[i]-f[i-1],f[i]-f[i+1]; k=(np.abs(a)>14)&(np.abs(c)>14)&(np.sign(a)==np.sign(c))&(np.abs(f[i+1]-f[i-1])<7); fl[i]=k.mean()*100; g=k[:h//30*30,:w//30*30].reshape(h//30,30,w//30,30).mean((1,3))*100; tl[i]=g.max(); where[i]=int(g.argmax())
for i in range(1,n):
    if i in cuts: continue
    lo=max(1,i-8); hi=min(n,i+9); loc=[d[j] for j in range(lo,hi) if j!=i and j not in cuts]; med=np.median(loc)
    if d[i]>med*1.9+1.2: out.append(f'JUMP f{i} t{i/60:.2f} {d[i]:.1f} vs {med:.1f}')
    if d[i]<.02 and med>.3: out.append(f'FROZEN f{i} t{i/60:.2f}')
    if m[i]<6 or m[i]>246: out.append(f'BLACK/WHITE f{i} t{i/60:.2f} {m[i]:.0f}')
bad=[i for i in range(n) if fl[i]>.6]
if bad: out.append(f'FLICKER {len(bad)} frames, worst f{int(fl.argmax())} {fl.max():.2f}% pixels: '+' '.join(map(str,bad[:20])))
bt=[i for i in range(n) if tl[i]>9]
if len(bt)>5: j=np.bincount(where[bt]).argmax(); out.append(f'LOCAL FLICKER {len(bt)} frames, mostly at x{j%(w//30)*30*100//w}% y{j//(w//30)*30*100//h}%, worst f{int(tl.argmax())} {tl.max():.0f}%')
print(f'{os.path.basename(p)} {n}f {ow}x{oh} motion {d[1:].mean():.2f} flick med {np.median(fl):.3f} max {fl.max():.2f} | '+('; '.join(out[:14]) if out else 'OK'))
