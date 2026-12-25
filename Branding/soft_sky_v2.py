import cv2, numpy as np, sys
# soft sky: the ring-shaped clouds of the frame become one high haze (palms and the sun stay)
im=cv2.imread(sys.argv[1]).astype(np.float32); H,W=im.shape[:2]; ymax=int(sys.argv[3]); sx,sy=int(sys.argv[4]),int(sys.argv[5])
B,G,R=im[...,0],im[...,1],im[...,2]; lum=R*0.3+G*0.59+B*0.11
yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
palm=cv2.dilate(((lum<96)&(yy>ymax-70)).astype(np.uint8),np.ones((7,7),np.uint8))>0   # only near the tree line: dark = frond
sky=(~palm).astype(np.float32)*np.clip((ymax-yy)/55.0,0,1)
q=4; small=cv2.resize(im*sky[...,None],(W//q,H//q),interpolation=cv2.INTER_AREA); sm=cv2.resize(sky,(W//q,H//q),interpolation=cv2.INTER_AREA)
# wide horizontally, tighter vertically: keeps the sky's own top-to-horizon gradient
b=cv2.GaussianBlur(small,(0,0),sigmaX=60,sigmaY=14); bm=cv2.GaussianBlur(sm,(0,0),sigmaX=60,sigmaY=14)
blur=cv2.resize(b/np.maximum(bm,1e-3)[...,None],(W,H),interpolation=cv2.INTER_CUBIC)
a=cv2.GaussianBlur(sky,(0,0),2.0)[...,None]
keep=np.clip(1-np.hypot(xx-sx,yy-sy)/170,0,1)[...,None]**0.8   # the sun and its halo
a=a*(1-keep)
out=im*(1-a)+blur*a
cv2.imwrite(sys.argv[2],np.clip(out,0,255).astype(np.uint8))
