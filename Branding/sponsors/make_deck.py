"""Contact sheet for sponsors from a robot run: python3 Branding/sponsors/make_deck.py FOLDER (made by Tests/playtest/fetch.sh FOLDER; scenarios sponsors, sponsors_delta)."""
import sys,glob
from PIL import Image,ImageDraw,ImageFont
R='/home/claude/wt/mz-game/'; N=glob.glob(sys.argv[1]+'/playtest-sponsors-en')[0]; D=glob.glob(sys.argv[1]+'/playtest-sponsors_delta-en')[0]
P=[(N,'water_board_near','لوحات الطريق','Roadside boards, 3 per map'),(D,'seeds_board_near','تقاوي ومزارع','Roadside board, Delta map'),(D,'coffee_board_near','قهوة','Roadside board, coffee'),
(N,'mark_water_tanker_side','سيارات المياه','Water tanker, both sides'),(N,'mark_farm_pickup_grille','شعار السيارة','Badge on every car'),(N,'mark_farm_tractor_grille','المعدات','Tractor and machines'),
(N,'slot_fuel_canopy_2','محطة الوقود','Fuel station'),(N,'slot_cars_dealer_2','معرض السيارات','Car showroom'),(N,'slot_coffee_shop_2','المقهى','Café at the rest stop'),
(N,'slot_water_item_1','ثلاجات المياه','Drinks fridge at the grocery'),(N,'slot_feed_sack_1','أكياس الأعلاف','Feed sacks'),(D,'slot_market_shop_1','المحلات','Town shop fronts'),
(D,'slot_bank_sign_1','التمويل','Finance branch'),(N,'slot_dairy_sign_1','الألبان','Dairy co-op'),(N,'mark_farm_pickup_wheel','داخل السيارة','Steering wheel, driver view')]
F=lambda s:ImageFont.truetype(R+'Assets/Resources/Fonts/Tajawal-Bold.ttf',s,layout_engine=ImageFont.Layout.RAQM)
W,H=640,360;m=30;c=3;rows=5;cap=64;top=190
S=Image.new('RGB',(m+c*(W+m),top+rows*(H+cap+m)+60),'#F6F0E2');d=ImageDraw.Draw(S)
d.rectangle((0,0,S.width,150),fill='#1B2434'); b=Image.open(R+'Assets/Resources/Sponsors/badge_cars.png').convert('RGB').resize((118,118));S.paste(b,(S.width-m-118,16))
d.text((S.width-m-140,48),'أماكن الرعاة في لعبة مزرعة',font=F(46),fill='white',anchor='rm');d.text((S.width-m-140,104),'صور حقيقية من داخل اللعبة، ومدارك علامة مؤقتة مكان الراعي',font=F(26),fill='#C9CFD8',anchor='rm')
d.text((m,48),'Sponsor places in Mazraa',font=F(40),fill='white',anchor='lm');d.text((m,104),'Real in-game pictures, placeholder brand',font=F(24),fill='#C9CFD8',anchor='lm')
for i,(q,n,ar,en) in enumerate(P):
    f=[x for x in glob.glob(q+'/*_'+n+'.jpg')]; x=m+i%c*(W+m);y=top+i//c*(H+cap+m)
    if not f: print('missing',n);continue
    S.paste(Image.open(f[0]).convert('RGB').resize((W,H),Image.LANCZOS),(x,y)); d.text((x+W,y+H+32),ar,font=F(30),fill='#1D2329',anchor='rm');d.text((x,y+H+32),en,font=F(24),fill='#5A6369',anchor='lm')
d.text((S.width//2,S.height-32),'Mazraa, a game in development by Almadarek Games',font=F(22),fill='#5A6369',anchor='mm')
S.save('/home/claude/plan/mazraa-aaa/sponsor_deck.png')
