# Icons of the Delta fruits (orange, mango, guava) in the kit style: python3 Branding/make_fruit_icons.py Assets/Resources/UI/Icons
import sys,math
from PIL import Image,ImageDraw
I=sys.argv[1]; S=4
ref=Image.open(I+'/shop_lemon.png'); print(ref.size,ref.mode, sorted(ref.getcolors(9999),reverse=True)[:4])
n=ref.size[0]; W=(255,255,255,255); G=[c for k,c in sorted(ref.getcolors(9999),reverse=True) if c[3]==255 and c[0]<250][0]
def leaf(d,x,y,L,w,a,col):
    p=[]
    for s in (1,-1):
        r=range(0,21) if s==1 else range(20,-1,-1)
        for i in r:
            t=i/20; u=t*L; v=s*w*math.sin(math.pi*t); p.append(((x+u*math.cos(a)-v*math.sin(a))*S,(y+u*math.sin(a)+v*math.cos(a))*S))
    d.polygon(p,fill=col)
def canvas(): im=Image.new('RGBA',(n*S,n*S),(255,255,255,0)); return im,ImageDraw.Draw(im)
def el(d,x0,y0,x1,y1,c): d.ellipse([x0*S,y0*S,x1*S,y1*S],fill=c)
def save(im,name): im.resize((n,n),Image.LANCZOS).save(I+'/'+name+'.png')
# orange: round, a small calyx star, two leaves
im,d=canvas(); el(d,24,30,104,110,W); leaf(d,64,33,34,8,-0.5,G); leaf(d,64,33,26,7,-2.5,G); el(d,42,62,47,67,G); el(d,55,80,60,85,G); el(d,72,66,77,71,G); el(d,80,86,85,91,G); el(d,62,56,67,61,G); save(im,'shop_orange')
# mango: a fat drop lying at an angle, with stalk and one long leaf
im,d=canvas(); p=[]
for i in range(120):
    t=2*math.pi*i/120; r=36+7*math.cos(t)+5*math.cos(2*t+0.7); x=r*1.18*math.cos(t); y=r*0.88*math.sin(t); a=2.35; p.append(((62+x*math.cos(a)-y*math.sin(a))*S,(72+x*math.sin(a)+y*math.cos(a))*S))
d.polygon(p,fill=W); d.line([(84*S,40*S),(90*S,28*S)],fill=G,width=5*S); leaf(d,89,30,44,8,-2.95,G); save(im,'shop_mango')
# guava: cut in half, the seed ring shows; the dry flower at the bottom
im,d=canvas(); el(d,22,34,106,114,W); el(d,44,18,84,62,W); d.polygon([(35*S,50*S),(48*S,30*S),(80*S,30*S),(93*S,50*S)],fill=W); el(d,38,50,90,102,G); el(d,54,66,74,86,W)
for i in range(10):
    a=2*math.pi*i/10; el(d,64+18.5*math.cos(a)-2.5,76+18.5*math.sin(a)-2.5,64+18.5*math.cos(a)+2.5,76+18.5*math.sin(a)+2.5,W)
d.line([(64*S,20*S),(64*S,10*S)],fill=G,width=5*S); save(im,'shop_guava')
