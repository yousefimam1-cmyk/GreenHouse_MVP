"""flow.py clip [cuts] : warps each frame onto the next with optical flow; what does not fit and comes back is popping or z-fighting. Prints worst frames, saves heat map."""
import sys,cv2,numpy as np,os
p=sys.argv[1]; cuts=set(int(x) for x in open(sys.argv[2]).read().split()) if len(sys.argv)>2 else set(); c=cv2.VideoCapture(p); prev=None; res=[]; heat=None; i=0
while True:
    ok,f=c.read()
    if not ok: break
    h,w=f.shape[:2]; s=(480,270) if w>h else (270,480); g=cv2.cvtColor(cv2.resize(f,s,interpolation=cv2.INTER_AREA),cv2.COLOR_BGR2GRAY)
    if prev is not None and i not in cuts:
        fl=cv2.calcOpticalFlowFarneback(g,prev,None,.5,3,21,3,5,1.1,0); yy,xx=np.mgrid[0:s[1],0:s[0]].astype(np.float32); r=cv2.absdiff(g,cv2.remap(prev,xx+fl[...,0],yy+fl[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)).astype(np.float32); r[:8]=r[-8:]=0; r[:,:8]=r[:,-8:]=0
        k=(r>22); res.append(k.mean()*100); heat=k.astype(np.float32) if heat is None else heat+k
    else: res.append(0)
    prev=g; i+=1
r=np.array(res); med=np.median(r); top=np.argsort(-r)[:6]; print(os.path.basename(p),f'residual med {med:.2f}% max {r.max():.2f}%','peaks',[(int(t),round(float(r[t]),2)) for t in top if r[t]>med*2.5+.4])
