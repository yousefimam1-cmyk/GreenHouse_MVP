# file, start second, beats, {grade / speed / x of the 9:16 window}, [(sound, dB, offset)]
W=[('oasis_sun',.2,4,{},[('water',-30),('wind',-34)]),('ride_side',.3,4,{},[('horse',-26,.4,1),('step_sand1',-26),('wind',-32)]),('gate_dusk',.6,4,{},[('bird_dove',-31),('wind',-36)]),
('canal_dawn',.3,4,{},[('water',-29),('bird_bulbul',-31)]),('fields_air',.6,4,{'c':1.18,'s':1.25},[('bird_lark',-32),('wind',-33)]),('barrage',.3,4,{},[('water',-32)]),('delta_face',.3,2,{},[('murmur',-36)]),('face_elder',.3,2,{},[('murmur',-36)]),
('plough_low',.4,2,{},[('eng_tractor_low_on',-25),('work_soil',-29)]),('plough_front',1.2,2,{},[('eng_tractor_mid_on',-25),('work_soil',-29)]),('greenhouse',1.4,2,{},[('harvest',-27)]),('well',.7,2,{},[('water',-27),('pump',-33)]),
('delta_workers',.8,2,{'c':1.16},[('dig',-28),('bird_sparrow',-32)]),('workers',.6,2,{},[('dig',-28),('bird_dove',-32)]),('combine_front',.4,2,{},[('eng_combine_mid_on',-24),('work_thresh',-26)]),('combine_side',.7,2,{},[('eng_combine_mid_on',-24),('work_thresh',-26)]),
('storm_wall',.4,4,{'c':1.14},[('storm_wind',-22),('sand_hiss',-28)]),
('storm_farmer',1.1,2,{},[('storm_wind',-20),('sand_hiss',-26)]),('drive_front',.4,2,{},[('eng_pickup_mid_on',-25),('tyre_asphalt',-30)]),('village_street',.6,2,{},[('murmur',-28)]),('delta_drive',.5,2,{},[('eng_pickup_high_on',-26),('tyre_asphalt',-30)]),
('village_walk',.6,2,{},[('murmur',-28),('donkey',-32)]),('ride_front',.3,2,{},[('step_sand2',-26),('camel',-30)]),('camp_night',.9,2,{},[('crickets',-31)]),('moulid_night',.8,2,{},[('murmur',-28),('frogs',-33)]),
('farm_sunset_slow',0,12,{},[('wind',-34),('crickets',-36)])]
wide=W; title=64.5
cards=[(.8,4.2,'من واحات نجد','From the oases of Najd'),(12.4,16.8,'إلى دلتا النيل','To the Nile Delta'),(28.3,32.3,'احرث وازرع واحصد','Plough, sow, harvest'),(44.4,48,'واجه العاصفة','Face the storm')]
d={s[0]:s for s in W}
def v(n,beats,x=.5,at=None,**k):
    s=d[n]; o=dict(s[3]); o['x']=x; o.update(k); return (n,s[1] if at is None else at,beats,o,s[4])
vertical=[v('ride_side',4),v('oasis_sun',4),v('plough_front',2),v('combine_front',2),v('canal_dawn',2),v('delta_face',2,.47),v('storm_wall',4),v('storm_farmer',2),v('drive_front',2,.36),v('village_street',2),v('barrage',2,.38),v('camp_night',2,.53),v('moulid_night',2),v('farm_sunset_slow',10)]
vcards=[(.8,4,'عِش حياة المزرعة',''),(4.4,8,'في واحات نجد',''),(8.3,12,'احرث واحصد',''),(12.2,16,'ودلتا النيل',''),(16.4,20,'واجه العاصفة','')]
vtitle=32.4; vmusic='/tmp/tr/a/music_v.wav'
