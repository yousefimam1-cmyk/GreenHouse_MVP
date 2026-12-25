"""Draws the open world and its places from the geometry the headless WorldMap tests write (MAZRAA_WORLD_OUT), without Unity."""
import os,subprocess,sys,math
H=os.path.dirname(os.path.abspath(__file__))+'/'; O=os.environ.get('MAZRAA_WORLD_OUT','/tmp/mzw_out').rstrip('/')+'/'; R=O+'rast'
if not os.path.exists(R) or os.path.getmtime(R)<os.path.getmtime(H+'rast.c'): subprocess.check_call(['gcc','-O2','-ffast-math','-w','-o',R,H+'rast.c','-lm'])
os.makedirs(O+'img',exist_ok=True)
only=sys.argv[1:] 
for reg in ('najd','nile_delta'):
    if not os.path.exists(O+reg+'_pois.txt'): continue
    for l in open(O+reg+'_pois.txt'):
        i,x,y,z,yaw,r=l.split(); m=O+f'{reg}_{i}.mesh'; r=float(r)
        if not os.path.exists(m) or (only and i not in only): continue
        k=min(r,80); g=[O+reg+'_height.f32',x,y,z,yaw,O+reg+'_map.ppm']
        for n,e,t,f in (('a',(3,2.6,k+17),(0,4,0),60),('b',(k*.75,k*.62+6,k*1.05),(0,2,-k*.12),50)):
            p=O+f'img/{reg}_{i}_{n}'
            subprocess.check_call([R,m,p+'.ppm',*map(str,e),*map(str,t),str(f)]+g)
            subprocess.call(['convert',p+'.ppm','-quality','85',p+'.jpg']); os.remove(p+'.ppm')
    subprocess.call(['convert',O+reg+'_map.ppm','-quality','88',O+f'img/{reg}_map.jpg'])
    imgs=sorted(f for f in os.listdir(O+'img') if f.startswith(reg) and f.endswith(('_a.jpg','_b.jpg')))
    for s in range(0,len(imgs),12): subprocess.call(['montage']+[O+'img/'+a for a in imgs[s:s+12]]+['-tile','3x','-geometry','640x360+3+3','-label','%t','-quality','82',O+f'img/sheet_{reg}_{s//12}.jpg'])
# close-ups of road junctions: the raw geometry goes along with the pictures
import glob,gzip,shutil
for m in glob.glob(O+'*_junction*.mesh'):
    with open(m,'rb') as a, gzip.open(O+'img/'+os.path.basename(m)+'.gz','wb') as b: shutil.copyfileobj(a,b)
