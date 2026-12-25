"""python3 edit.py ar|en|v  -> trailer. Shots, cards and sounds are the tables in cut.py."""
import sys,subprocess,os,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from scipy.io import wavfile
import cut
mode=sys.argv[1]; stills=len(sys.argv)>2; V=mode=='v'; ar=mode!='en'
W,H=(1080,1920) if V else (1920,1080); FPS=60; BEAT=60/84; REPO='/home/claude/wt/mz-qa'; FO=REPO+'/Assets/Resources/Fonts/Tajawal-Bold.ttf'; F='/home/claude/plan/mazraa-aaa/footage/'
shots=cut.vertical if V else cut.wide; cards=cut.vcards if V else cut.cards; music=cut.vmusic if V else '/tmp/tr/a/music.wav'
def font(s): return ImageFont.truetype(FO,s,layout_engine=ImageFont.Layout.RAQM)
def text(d,xy,t,s,fill,anchor='mm'): d.text(xy,t,font=font(s),fill=fill,anchor=anchor,direction='rtl' if ar else 'ltr',language='ar' if ar else 'en')
def width(t,s): return font(s).getlength(t,direction='rtl' if ar else 'ltr')
def shadow(im,r=14,k=1.6,off=4):
    a=im.split()[3]; q=a.resize((im.width//4,im.height//4)).filter(ImageFilter.GaussianBlur(r/4)).resize(im.size).point(lambda v:min(255,int(v*k))); s=Image.new('RGBA',im.size,(20,10,4,0)); s.putalpha(q.point(lambda v:int(v*.75))); o=Image.new('RGBA',im.size,(0,0,0,0)); o.alpha_composite(s,(0,off)); o.alpha_composite(im); return o
def card(t,path):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im); s=(118 if ar else 104) if V else (128 if ar else 108)
    while width(t,s)>W*.88: s-=2
    y=int(H*(.70 if V else .82)); text(d,(W//2,y),t,s,(255,250,240,255)); w=min(width(t,s)*.32,260); d.rounded_rectangle((W/2-w/2,y+s*.74,W/2+w/2,y+s*.74+7),4,fill=(255,200,40,255)); im=shadow(im)
    q=Image.new('L',(W//8,H//8),0); a=width(t,s)/2+90; ImageDraw.Draw(q).rounded_rectangle(((W/2-a)/8,(y-s*.75)/8,(W/2+a)/8,(y+s*.85)/8),12,fill=150); q=q.filter(ImageFilter.GaussianBlur(9)).resize((W,H),Image.BICUBIC); b=Image.new('RGBA',(W,H),(18,10,6,0)); b.putalpha(q); b.alpha_composite(im); b.save(path)
def title(path):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); n='ar' if ar else 'en'
    lg=Image.open(f"{REPO}/Branding/mazraa_logo_{n}{'_stacked' if V else ''}.png").convert('RGBA'); w=int(W*(.62 if V else .46)); lg=lg.resize((w,lg.height*w//lg.width),Image.LANCZOS); y0=int(H*(.17 if V else .13)); im.alpha_composite(lg,((W-w)//2,y0))
    d=ImageDraw.Draw(im); y=y0+lg.height+(110 if V else 95); big='مجانًا' if ar else 'FREE'; s=170 if V else 150
    text(d,(W//2,y+30),big,s,(255,214,60,255)); text(d,(W//2,y+30+s*.95),'وصول مبكر' if ar else 'EARLY ACCESS',84 if V else 72,(255,250,240,255)); shadow(im,18,1.8).save(path)
def studio(path):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im); d.text((W//2,int(H*.955)),'Almadarek Games',font=font(40),fill=(255,250,240,235),anchor='mm'); shadow(im,8).save(path)
t=0; cuts=[0]; 
for s in shots: t+=s[2]*BEAT; cuts.append(round(t*FPS))
total=cuts[-1]; dur=total/FPS
if not stills: print('cuts',[round(c/FPS,2) for c in cuts],'total',dur)
inp=[]; fl=[]
for i,s in enumerate(shots):
    n=cuts[i+1]-cuts[i]; opt=s[3] if len(s)>3 else {}; sp=opt.get('speed',1); inp+=['-ss',str(s[1]),'-t',str(n/FPS*sp+.6),'-i',(F+s[0]+'.mp4' if s[0]!='farm_sunset_slow' else '/tmp/tr/x/farm_sunset_slow.mp4')]
    g=f"eq=contrast={opt.get('c',1.1)}:saturation={opt.get('s',1.14)}:gamma={opt.get('g',1.06)}"
    geo=(f"crop=ih*9/16:ih:(iw-ow)*{opt.get('x',.5)}:0,scale=1080:1920:flags=lanczos,unsharp=5:5:.5" if V else "scale=1920:1080:flags=lanczos")
    sl=f"setpts=(PTS-STARTPTS)/{sp},fps=60," if sp!=1 else "setpts=PTS-STARTPTS,"
    fl.append(f"[{i}:v]{sl}tpad=stop_mode=clone:stop_duration=1,trim=end_frame={n},{geo},{g},setsar=1,format=yuv420p[s{i}]")
fl.append(''.join(f'[s{i}]' for i in range(len(shots)))+f"concat=n={len(shots)}:v=1[v0]"); cur='v0'; k=len(shots)
end=cut.vtitle if V else cut.title; items=[]
for j,(a,b,arT,enT) in enumerate(cards): p=f'c_{mode}_{j}.png'; card(arT if ar else enT,p); items.append((p,a*BEAT,b*BEAT,.35))
title(f'title_{mode}.png'); studio(f'st_{mode}.png'); items+=[(f'title_{mode}.png',end*BEAT,dur+1,.3),(f'st_{mode}.png',end*BEAT+1.2,dur+1,.5)]
for j,(p,a,b,f) in enumerate(items):
    inp+=['-loop','1','-framerate','60','-t',str(b-a),'-i',p]; o=f"[{k}:v]format=rgba,fade=in:st=0:d={f}:alpha=1"+(f",fade=out:st={b-a-.3}:d=0.3:alpha=1" if b<dur else '')+f",setpts=PTS+{a}/TB[o{j}]"; fl.append(o)
    fl.append(f"[{cur}][o{j}]overlay=0:0:eof_action=pass:format=auto[w{j}]"); cur=f'w{j}'; k+=1
fl.append(f"[{cur}]fade=out:st={dur-.9}:d=0.9,format=yuv420p[out]")
# sound: the score, then the game's own sounds under it
sr=48000; mix=np.zeros((int((dur+.1)*sr),2))
def load(p): return np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',p,'-ac','2','-ar',str(sr),'-f','f32le','-'],capture_output=True).stdout,np.float32).reshape(-1,2).astype(float)
m=load(music); n=min(len(m),len(mix)); mix[:n]+=m[:n]
for i,s in enumerate(shots):
    for snd in (s[4] if len(s)>4 else []):
        nm,db=snd[0],snd[1]; off=snd[2] if len(snd)>2 else 0; a=load(f'{REPO}/Assets/Resources/Sounds/{nm}.ogg'); a=a/max(1e-6,np.sqrt((a**2).mean())); one=len(snd)>3
        p0=int((cuts[i]/FPS+off)*sr); L=int((cuts[i+1]-cuts[i])/FPS*sr+.12*sr) if not one else len(a)
        if len(a)<L: a=np.tile(a,(L//len(a)+1,1))
        a=a[:L].copy(); q=min(int(.09*sr),L//3); a[:q]*=np.linspace(0,1,q)[:,None]; a[-q:]*=np.linspace(1,0,q)[:,None]; a*=10**((db-20)/20); e=min(len(mix),p0+len(a)); mix[p0:e]+=a[:e-p0]
fo=int(1.2*sr); mix[-fo:]*=(np.linspace(1,0,fo)**1.5)[:,None]; mix/=max(1,np.abs(mix).max()); wavfile.write(f'mix_{mode}.wav',sr,(mix*32000).astype(np.int16))
def lufs(p):
    r=subprocess.run(['ffmpeg','-hide_banner','-nostats','-i',p,'-af','ebur128=peak=true','-f','null','-'],capture_output=True,text=True).stderr.split('Summary')[1]; return float(r.split('I:')[1].split()[0]),float(r.split('Peak:')[1].split()[0])
g=0
for _ in range(4):
    subprocess.run(['ffmpeg','-v','error','-y','-i',f'mix_{mode}.wav','-af',f'volume={g+(-14-lufs(f"mix_{mode}.wav")[0] if _==0 else 0)}dB,alimiter=limit=.80:attack=4:release=90:level=0',f'm2_{mode}.wav'],check=True)
    if _==0: g=-14-lufs(f'mix_{mode}.wav')[0]
    x=lufs(f'm2_{mode}.wav'); 
    if abs(x[0]+14)<.25: break
    g+=-14-x[0]
print('sound',lufs(f'm2_{mode}.wav'))
open(f'g_{mode}.txt','w').write(';\n'.join(fl))
if not stills:
    subprocess.run(['ffmpeg','-v','error','-stats','-y']+inp+['-i',f'm2_{mode}.wav','-filter_complex_script',f'g_{mode}.txt','-map','[out]','-map',f'{k}:a','-frames:v',str(total),'-r','60','-c:v','libx264','-preset','medium','-crf','17','-maxrate','28M','-bufsize','56M','-pix_fmt','yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:a','aac','-b:a','256k','-movflags','+faststart',f'out_{mode}.mp4'],check=True)
