# shot, start second in the clip, beats (36 frames), options, [(sound, dB rms, offset, one-shot)]
LOGO=.6
G={'s':1.22,'c':1.16}      # the ears of wheat a little warmer
S={
'r_hook':[('step_sand1',-20),('horse',-17,.1,1),('wind_rush',-26)],'r_crest':[('step_sand2',-20),('wind_rush',-26)],'r_side':[('step_sand1',-20),('wind_rush',-27)],'r_trio':[('step_sand0',-20)],
'd_towers':[('buffalo',-19,.1,1),('bird_dove',-27),('step_soil1',-27)],'n_oasis':[('water',-24),('bird_dove',-28)],'n_lane':[('murmur',-27)],'f_flock':[('sheep',-21),('step_soil1',-28)],'f_gate':[('eng_pickup_mid_on',-22),('tyre_gravel',-25)],
'd_canal':[('water',-24),('bird_bulbul',-27)],'d_train':[('eng_truck_high_on',-20),('panel_rattle',-26)],'d_barrage':[('water',-25)],
'f_plough':[('eng_tractor_mid_on',-22),('work_soil',-23)],'f_pass':[('eng_tractor_high_on',-20),('work_soil',-25)],'f_sow':[('eng_tractor_mid_on',-24),('work_seed',-22)],'f_grow':[('wind',-26),('bird_lark',-26)],
'f_combine':[('eng_combine_mid_on',-21),('work_thresh',-22)],'f_side':[('eng_combine_mid_on',-21),('work_thresh',-22)],'f_straw':[('eng_combine_high_on',-23),('work_thresh',-24)],'f_unload':[('grain_flow',-19),('eng_combine_idle',-26)],'f_glass':[('harvest',-20)],
's_farm':[('storm_wind',-21)],'s_flee':[('storm_wind',-19),('eng_pickup_high_on',-21),('tyre_sand',-24)],'s_hit':[('storm_wind',-16),('sand_hiss',-20)],
'r_camp':[('crickets',-26)],'r_caravan':[('wind',-27),('camel',-25,.5,1)],'f_home':[('crickets',-30)]}
C={'n_oasis':('من واحات نجد','FROM THE OASES OF NAJD'),'d_canal':('إلى دلتا النيل','TO THE NILE DELTA'),'f_plough':('احرث','PLOUGH'),'f_sow':('ازرع','SOW'),'f_combine':('احصد','HARVEST'),'s_flee':('واجه العاصفة','FACE THE STORM')}
def s(n,t,b,cap=True,**k):
    if cap and n in C: k['cap']=C[n]
    return (n,t,b,k,S[n])
UI=('menu',0,3,{'ui':['ui_vehicles_0','ui_page_13','ui_map']},[('ui_open',-20,0,1),('ui_move',-19,.6,1),('ui_move',-19,1.2,1)])
W=[s('r_hook',1.33,2,c=1.18),s('r_crest',.05,2,c=1.18),s('r_side',.35,2,c=1.16),s('r_trio',.4,2),
 s('n_oasis',.7,3),s('n_lane',1.0,2),s('f_flock',1.7,2),s('f_gate',1.0,2),s('d_canal',.7,3),s('d_towers',.6,2,c=1.18,s=1.2),s('d_barrage',.7,2),
 s('f_plough',.8,3),s('f_pass',1.6,2),s('f_sow',.7,2),s('f_grow',0,4,**G),s('f_combine',.75,2,speed=2,**G),s('f_side',1.6,2,**G),s('f_straw',.9,2,**G),s('f_unload',.7,2,**G),s('f_glass',1.9,2),UI,
 s('s_farm',.0,4),s('s_flee',.7,4),s('s_hit',.8,4),s('r_camp',1.3,4),s('r_caravan',.3,4),s('f_home',.1,8)]
V=[s('r_hook',1.33,2,c=1.18),s('r_crest',1.0,3,c=1.18),s('r_side',.35,3,c=1.16),
 s('n_oasis',.7,3),s('d_canal',.7,3),s('d_towers',.6,2,c=1.18,s=1.2),
 s('f_plough',.8,2),s('f_pass',1.6,2),s('f_grow',0,4,**G),s('f_combine',.75,2,speed=2,**G),s('f_straw',.9,2,**G),
 s('s_flee',.7,4),s('s_hit',.8,4),s('r_camp',1.3,4),s('f_home',.1,8)]
ENV=[(0,1.1),(4.6,1.0),(4.8,.9),(14,.95),(14.4,1.15),(28.6,1.3),(28.8,1.1),(36,1.1),(36.1,1.0),(48,1.1)]
VENV=[(0,1.1),(4.8,.95),(9.6,1.15),(16.7,1.3),(16.8,1.1),(34,1.05)]
