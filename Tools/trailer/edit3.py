"""python3 edit3.py ar|en|v [stills]   Table in cut3.py. Beat = 36 frames (100 bpm)."""
import sys,subprocess,os,importlib,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from scipy.io import wavfile
sys.path.insert(0,'/tmp/film'); import cut3 as cut
os.chdir('/tmp/film/e'); mode=sys.argv[1]; stills=len(sys.argv)>2; V=mode=='v'; ar=mode!='en'; W,H=(1080,1920) if V else (1920,1080); BF=36; FPS=60
R='/home/claude/wt/mz-film'; FO=R+'/Assets/Resources/Fonts/Tajawal-Bold.ttf'; BONE=(244,239,228,255); GOLD=(246,185,59,255)
shots=cut.V if V else cut.W
def font(s): return ImageFont.truetype(FO,s,layout_engine=ImageFont.Layout.RAQM)
kw=dict(direction='rtl',language='ar') if ar else dict(direction='ltr',language='en')
def width(t,s): return font(s).getlength(t,**({'direction':'rtl'} if ar else {}))
def shade(im,r,k,col=(8,12,10)):
    a=im.split()[3]; q=a.resize((im.width//4,im.height//4)).filter(ImageFilter.GaussianBlur(r/4)).resize(im.size,Image.BICUBIC).point(lambda v:min(255,int(v*k))); s=Image.new('RGBA',im.size,col+(0,)); s.putalpha(q); s.alpha_composite(im); return s
def card(t,p):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im); s=140 if V else 108
    if V: d.text((W/2,H*.775),t,font=font(s),fill=BONE,anchor='mm',**kw); w=70; d.rounded_rectangle((W/2-w,H*.775+s*.72,W/2+w,H*.775+s*.72+8),2,fill=GOLD)
    else:
        y=H*.875; m=96; x=W-m if ar else m; d.rectangle((x-6 if ar else x,y-44,x if ar else x+6,y+38),fill=GOLD); d.text((x-34 if ar else x+34,y),t,font=font(s),fill=BONE,anchor='rm' if ar else 'lm',**kw)
    shade(im,46,1.25).save(p)
def title(p):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); lg=Image.open(f"{R}/Branding/mazraa_logo_{'ar' if ar else 'en'}.png").convert('RGBA'); lg=lg.crop(lg.getbbox()); w=int(W*(.70 if V else .36)); lg=lg.resize((w,lg.height*w//lg.width),Image.LANCZOS); y=int(H*(.27 if V else .22)); im.alpha_composite(lg,((W-w)//2,y)); d=ImageDraw.Draw(im); y+=lg.height+(150 if V else 120)
    d.text((W/2,y),'مجانًا، وصول مبكر' if ar else 'FREE, EARLY ACCESS',font=font(104 if V else 84),fill=GOLD,anchor='mm',**kw); d.text((W/2,y+(120 if V else 98)),'PC + Android',font=font(62 if V else 50),fill=BONE,anchor='mm',direction='ltr'); shade(im,90,.95).save(p)
def studio(p):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); ImageDraw.Draw(im).text((W/2,H*(.90 if V else .925)),'Almadarek Games',font=font(38),fill=(244,239,228,215),anchor='mm'); shade(im,20,1).save(p)
cuts=[0]
for s in shots: cuts.append(cuts[-1]+round(s[2]*BF))
total=cuts[-1]; dur=total/FPS; print('cuts s',[round(c/60,2) for c in cuts],dur); open(f'cuts_{mode}.txt','w').write(' '.join(map(str,cuts[1:-1])))
inp=[]; fl=[]; k=0; over=[]
for i,s in enumerate(shots):
    n=cuts[i+1]-cuts[i]; o=s[3]; sp=o.get('speed',1); f=o.get('file',s[0])
    if o.get('ui'):     # still pictures of the menus, cut on the half beat with a slow push
        L='ar' if ar else 'en'; pics=o['ui']; seg=[]
        for j,pic in enumerate(pics):
            m=n//len(pics) if j<len(pics)-1 else n-(n//len(pics))*(len(pics)-1); inp+=['-loop','1','-framerate','60','-t',f'{m/60+.1:.3f}','-i',f'/tmp/film/ui/{L}/{pic}.jpg']
            z="scale=w='2*trunc(1920*(1+0.0005*n))':h='2*trunc(1080*(1+0.0005*n))':eval=frame:flags=bicubic,crop=3840:2160,scale=1920:1080:flags=area"
            geo="crop=ih*9/16:ih:(iw-ow)*%s:0,scale=1080:1920:flags=lanczos"%o.get('x',.5) if V else z; fl.append(f"[{k}:v]{geo},setsar=1,fps=60,trim=end_frame={m},setpts=PTS-STARTPTS,format=yuv420p[u{i}_{j}]"); seg.append(f'[u{i}_{j}]'); k+=1
        fl.append(''.join(seg)+f"concat=n={len(pics)}:v=1[s{i}]"); continue
    path=None
    if V and os.path.exists(f'/tmp/film/v/clip_{f}.mp4') and not o.get('crop'): path=f'/tmp/film/v/clip_{f}.mp4'; geo="scale=1080:1920:flags=lanczos"
    else: path=f'/tmp/film/w/clip_{f}.mp4'; geo=f"crop=ih*9/16:ih:(iw-ow)*{o.get('x',.5)}:0,scale=1080:1920:flags=lanczos,unsharp=5:5:.6" if V else "scale=1920:1080:flags=lanczos"
    assert os.path.exists(path),path
    inp+=['-ss',f"{s[1]:.4f}",'-t',f'{n/60*sp+.3:.3f}','-i',path]
    g=f"eq=contrast={o.get('c',1.12)}:saturation={o.get('s',1.12)}:gamma={o.get('g',1.07)}:brightness={o.get('b',0)}"; g+=",colorbalance=rs=-.02:bs=.03:rh=.03:bh=-.03,vignette=angle=PI/10"
    sl=f"setpts=(PTS-STARTPTS)/{sp},fps=60" if sp!=1 else "setpts=PTS-STARTPTS"
    fl.append(f"[{k}:v]{sl},tpad=stop_mode=clone:stop_duration=1,trim=end_frame={n},{geo},{g},setsar=1,format=yuv420p[s{i}]"); k+=1
fl.append(''.join(f'[s{i}]' for i in range(len(shots)))+f"concat=n={len(shots)}:v=1[v0]"); cur='v0'; items=[]
for i,s in enumerate(shots):
    o=s[3]
    if 'cap' in o:
        t=o['cap'][0 if ar else 1]; p=f'c_{mode}_{i}.png'; card(t,p); d0=o.get('capat',.12); items.append((p,cuts[i]/60+d0,cuts[i+1]/60-.06,.16))
end=cuts[-2]/60+cut.LOGO; L=len(shots)-1; fl[-1]=fl[-1].replace(f'[s{L}]',f'[sz]'); fl.insert(-1,f"[s{L}]split[sa][sb];[sb]scale=iw/4:ih/4,gblur=sigma=5,scale={W}:{H}:flags=bicubic,eq=brightness=-.09:contrast=.82:saturation=.95,format=yuva420p,fade=in:st={cut.LOGO-.1:.2f}:d=0.6:alpha=1[sc];[sa][sc]overlay=0:0,format=yuv420p[sz]"); title(f't_{mode}.png'); studio(f'st_{mode}.png'); items+=[(f't_{mode}.png',end,dur+1,.35),(f'st_{mode}.png',end+.7,dur+1,.4)]
for j,(p,a,b,f) in enumerate(items):
    inp+=['-loop','1','-framerate','60','-t',f'{b-a:.3f}','-i',p]; fl.append(f"[{k}:v]format=rgba,fade=in:st=0:d={float(f)}:alpha=1"+(f",fade=out:st={b-a-.14:.3f}:d=0.14:alpha=1" if b<dur else '')+f",setpts=PTS+{a:.4f}/TB[o{j}]")
    slide=f"x='{(1 if ar else -1)*26 if not V else 0}*pow(max(0,1-(t-{a:.3f})/.28),2)':y=0" if p[0]=='c' else 'x=0:y=0'
    fl.append(f"[{cur}][o{j}]overlay={slide}:eof_action=pass:format=auto[w{j}]"); cur=f'w{j}'; k+=1
fl.append(f"[{cur}]fade=out:st={dur-.6}:d=0.6,format=yuv420p[out]")
# ---- sound
sr=48000; mix=np.zeros((int((dur+.1)*sr),2))
def load(p): return np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',p,'-ac','2','-ar',str(sr),'-f','f32le','-'],capture_output=True).stdout,np.float32).reshape(-1,2).astype(float)
m=load(f"/tmp/film/a/m_{'v' if V else 'w'}.wav"); n=min(len(m),len(mix)); mix[:n]+=m[:n]*np.interp(np.arange(n)/sr,*zip(*cut.VENV if V else cut.ENV))[:,None]
for i,s in enumerate(shots):
    for snd in s[4]:
        nm,db=snd[0],snd[1]; off=snd[2] if len(snd)>2 else 0; one=len(snd)>3; a=load(f'{R}/Assets/Resources/Sounds/{nm}.ogg'); a=a/max(1e-6,np.sqrt((a**2).mean())); p0=int((cuts[i]/60+off)*sr); L=int((cuts[i+1]-cuts[i])/60*sr+.10*sr)-int(off*sr) if not one else len(a)
        if len(a)<L: a=np.tile(a,(L//len(a)+1,1))
        a=a[:L].copy(); q=min(int(.05*sr),L//3); a[:q]*=np.linspace(0,1,q)[:,None]; a[-q:]*=np.linspace(1,0,q)[:,None]; a*=10**(db/20); e=min(len(mix),p0+len(a)); mix[p0:e]+=a[:e-p0]
fo=int(1.0*sr); mix[-fo:]*=(np.linspace(1,0,fo)**1.3)[:,None]; mix/=max(1,np.abs(mix).max()); wavfile.write(f'mix_{mode}.wav',sr,(mix*32000).astype(np.int16))
def lufs(p):
    r=subprocess.run(['ffmpeg','-hide_banner','-nostats','-i',p,'-af','ebur128=peak=true','-f','null','-'],capture_output=True,text=True).stderr.split('Summary')[1]; return float(r.split('I:')[1].split()[0]),float(r.split('Peak:')[1].split()[0])
g=-14-lufs(f'mix_{mode}.wav')[0]
for _ in range(5):
    subprocess.run(['ffmpeg','-v','error','-y','-i',f'mix_{mode}.wav','-af',f'highshelf=f=3500:g=3,volume={g}dB,aresample=192000,alimiter=limit=0.74:attack=3:release=80:level=0,aresample=48000',f'm2_{mode}.wav'],check=True); x=lufs(f'm2_{mode}.wav')
    if abs(x[0]+14)<.15: break
    g+=-14-x[0]
print('sound',x); open(f'g_{mode}.txt','w').write(';\n'.join(fl))
if stills: sys.exit()
subprocess.run(['ffmpeg','-v','error','-stats','-y']+inp+['-i',f'm2_{mode}.wav','-filter_complex_script',f'g_{mode}.txt','-map','[out]','-map',f'{k}:a','-frames:v',str(total),'-r','60','-c:v','libx264','-preset','medium','-crf','17','-maxrate','24M','-bufsize','48M','-pix_fmt','yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:a','aac','-b:a','256k','-movflags','+faststart',f'out_{mode}.mp4'],check=True)
