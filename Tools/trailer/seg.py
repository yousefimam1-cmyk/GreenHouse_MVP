"""seg.py ar|en : one small ffmpeg per shot (kept in e/seg, re-used), joined without re-encoding. Sound and cards come from edit3.py <mode> s."""
import sys,subprocess,os
mode=sys.argv[1]; V=mode=='v'; ar=mode!='en'; sys.path.insert(0,'/tmp/film'); import cut3 as cut
os.chdir('/tmp/film/e'); os.makedirs('seg',exist_ok=True); X=['-c:v','libx264','-preset','medium','-crf','17','-maxrate','24M','-bufsize','48M','-pix_fmt','yuv420p','-r','60','-video_track_timescale','15360','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-an']
def run(out,inp,fl,n):
    if os.path.exists(out): return
    subprocess.run(['nice','-n','5','ffmpeg','-v','error','-y','-filter_complex_threads','1']+inp+['-filter_complex',';'.join(fl),'-map','[out]','-frames:v',str(n)]+X+['tmp_seg.mp4'],check=True); os.rename('tmp_seg.mp4',out)
miss=0; names=[]; W=cut.V if V else cut.W; SZ='1080:1920' if V else '1920:1080'; D='v' if V else 'w'
for i,s in enumerate(W):
    n=round(s[2]*36); o=s[3]; last=i==len(W)-1; own='cap' in o or 'ui' in o or last; out=f"seg/{i:02d}_{s[0]}_{mode if own or V else 'x'}.mp4"; names.append(out); inp=[]; fl=[]
    if 'ui' in o:
        L=mode; P=o['ui']; m=n//len(P); tag=[]
        for j,p in enumerate(P):
            c=m if j<len(P)-1 else n-m*(len(P)-1); inp+=['-loop','1','-framerate','60','-t',f'{c/60+.1:.3f}','-i',f'/tmp/film/ui/{L}/{p}.jpg']
            fl.append(f"[{j}:v]scale=w='2*trunc(1920*(1+0.0005*n))':h='2*trunc(1080*(1+0.0005*n))':eval=frame:flags=bicubic,crop=3840:2160,scale=1920:1080:flags=area,setsar=1,trim=end_frame={c},setpts=PTS-STARTPTS,format=yuv420p[u{j}]"); tag.append(f'[u{j}]')
        fl.append(''.join(tag)+f'concat=n={len(P)}:v=1[out]'); run(out,inp,fl,n); continue
    if not os.path.exists(f'/tmp/film/{D}/clip_{s[0]}.mp4'): print('MISSING',s[0]); miss=1; continue
    sp=o.get('speed',1); inp=['-ss',f'{s[1]:.4f}','-t',f'{n/60*sp+.3:.3f}','-i',f'/tmp/film/{D}/clip_{s[0]}.mp4']
    g=f"eq=contrast={o.get('c',1.12)}:saturation={o.get('s',1.12)}:gamma={o.get('g',1.07)},colorbalance=rs=-.02:bs=.03:rh=.03:bh=-.03,vignette=angle=PI/10"
    fl.append(f"[0:v]setpts=(PTS-STARTPTS)/{sp},fps=60,tpad=stop_mode=clone:stop_duration=1,trim=end_frame={n},{g},setsar=1,format=yuv420p[b]"); d=n/60
    if last:
        t=cut.LOGO; inp+=['-loop','1','-framerate','60','-t',f'{d-t+.2:.3f}','-i',f't_{mode}.png','-loop','1','-framerate','60','-t',f'{d-t-.5:.3f}','-i',f'st_{mode}.png']
        fl+= [f"[b]split[sa][sb]",f"[sb]scale=iw/4:ih/4,gblur=sigma=5,scale={SZ}:flags=bicubic,eq=brightness=-.09:contrast=.82:saturation=.95,format=yuva420p,fade=in:st={t-.1:.2f}:d=0.6:alpha=1[sc]","[sa][sc]overlay=0:0[z]",
          f"[1:v]format=rgba,fade=in:st=0:d=0.35:alpha=1,setpts=PTS+{t}/TB[t]",f"[2:v]format=rgba,fade=in:st=0:d=0.4:alpha=1,setpts=PTS+{t+.7:.3f}/TB[st]","[z][t]overlay=0:0:eof_action=pass[y]",f"[y][st]overlay=0:0:eof_action=pass,fade=out:st={d-.6:.3f}:d=0.6,format=yuv420p[out]"]
    elif 'cap' in o:
        a=o.get('capat',.12); L=d-.06-a; inp+=['-loop','1','-framerate','60','-t',f'{L:.3f}','-i',f'c_{mode}_{i}.png']
        fl+=[f"[1:v]format=rgba,fade=in:st=0:d=0.16:alpha=1,fade=out:st={L-.14:.3f}:d=0.14:alpha=1,setpts=PTS+{a}/TB[c]",f"[b][c]overlay=x='{0 if V else 26 if ar else -26}*pow(max(0,1-(t-{a})/.28),2)':y=0:eof_action=pass,format=yuv420p[out]"]
    else: fl[0]=fl[0][:-3]+'[out]'
    run(out,inp,fl,n); print(out,flush=True)
if miss: sys.exit('not joined')
open(f'list_{mode}.txt','w').write(''.join(f"file '{x}'\n" for x in names))
subprocess.run(['ffmpeg','-v','error','-y','-f','concat','-safe','0','-i',f'list_{mode}.txt','-i',f'm2_{mode}.wav','-map','0:v','-map','1:a','-c:v','copy','-c:a','aac','-b:a','256k','-shortest','-movflags','+faststart',f'fin_{mode}.mp4'],check=True)
