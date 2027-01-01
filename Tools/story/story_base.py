import json,re
R=__import__('os').path.abspath('Assets/Resources/Data')+'/'   # run from the repo root: python3 Tools/story/build_story.py
def two(s):
    a,b=s.split(' # '); return a.strip(),b.strip()
def st(kind,place,text,**k):
    e,a=two(text); d=dict(kind=kind,place=place,textEn=e,textAr=a)
    for q,v in k.items():
        if q in('say','verb','fail','a','b','afterA','afterB'):
            x,y=two(v); d[q+'En'],d[q+'Ar']=x,y
        elif q=='who': d['who'],n=v; d['nameEn'],d['nameAr']=n
        else: d[q]=v
    return d
def M(id,ch,day,title,steps,money=0,gift='',note='',xp=40,**k):
    e,a=two(title); d=dict(id=id,chapter=ch,day=day,titleEn=e,titleAr=a,money=money,xp=xp,gift=gift)
    if note: d['giftEn'],d['giftAr']=two(note)
    d.update(k); d['steps']=steps; return d
def C(t,i): e,a=two(t); x,y=two(i); return dict(titleEn=e,titleAr=a,introEn=x,introAr=y)
WHERE=dict(najd_old_well=(-1380,1120),najd_cave=(-1560,-320),najd_meteor=(-1420,-1700),najd_grandfather_palm=(-640,1700),najd_truck_wreck=(700,-1250),delta_sakia=(-1820,-940),delta_sunk_boat=(620,1840),delta_grandma_tree=(-1010,300),delta_kiln_cat=(420,-1690),delta_lock_key=(-1500,150))   # PLACES.md
def S(id,t,gift='',money=0): e,a=two(t); return dict(id=id,textEn=e,textAr=a,gift=gift,money=money,x=WHERE[id][0],z=WHERE[id][1])
def save(name,region,ch,ms,sec):
    json.dump(dict(region=region,chapters=ch,missions=ms,secrets=sec),open(R+'Story/'+name,'w'),ensure_ascii=False,indent=1)

SALEH=('c',('Abu Saleh','أبو صالح')); UMF=('d',('Umm Fahd','أم فهد')); FAI=('a',('Faisal','فيصل')); HIS=('b',('Hissah','حصة'))
NAS=('c',('Abu Nasser','أبو ناصر')); OTA=('a',('Al-Otaibi','العتيبي')); HAR=('c',('Al-Harbi','الحربي')); MIS=('c',('Abu Mishal','أبو مشعل'))
najd=[
M('n_notebook',0,2,"Grandfather's notebook # دفتر جدي",[
 st('talk','farm','Abu Saleh is waiting by the house # أبو صالح ينتظرك عند البيت',who=SALEH,say="Your grandfather wrote everything down. Everything! Who owed him a goat, who still has his ladder...|He hid three boxes around the farm. In one of them is his notebook. In the other two, knowing him, screws. # جدك كان يكتب كل شي، كل شي! مين عليه تيس، ومين للحين عنده السلّم حقه...|دسّ ثلاث صناديق حول المزرعة، واحد فيه الدفتر، والباقي على معرفتي فيه: مسامير"),
 st('find','farm','Find the three old boxes # دوّر الصناديق الثلاثة',prop='chest',count=3,ring=14,verb='Open the box # افتح الصندوق'),
 st('talk','farm','Show Abu Saleh the notebook # ورّ أبو صالح الدفتر',who=SALEH,say="Look at this! 'Promises I still owe.' A whole list, and he crossed out only one: 'Buy new sandals.'|You have his land. I think you have his promises too. # طالع! «وعود باقية عليّ»، قائمة كاملة، وما شطب إلا وحدة: «أشتري نعال جديدة»|الأرض صارت لك، وأحس الوعود بعد")],
 300,'prop:bench',"His bench stands by the house again. # كرسيه رجع مكانه عند البيت"),
M('n_coffee',0,3,'Coffee does not wait # القهوة ما تنتظر',[
 st('talk','farm','Umm Fahd is at your gate # أم فهد عند بابك',who=UMF,say="First promise on the list: 'Bring Umm Fahd's husband a proper coffee.' He has been waiting for eleven years.|Take this pot. Drive! Cold coffee is an insult, and he keeps count of insults. # أول وعد بالقائمة: «أودّي لأبو فهد قهوة سنعة»، والرجال ينتظر من حدعش سنة|خذ الدلة وامش! القهوة الباردة إهانة، وهو يعدّ الإهانات"),
 st('drive','n_abufahd',"Drive the coffee to Abu Fahd's farm while it is hot # ودّ القهوة لمزرعة أبو فهد وهي حارة",pace=5,extra=50,fail="The coffee is cold. Umm Fahd fills the pot again, sighing loudly. # بردت القهوة، أم فهد تعبّي الدلة مرة ثانية وتتنهد بصوت عالي"),
 st('talk','n_abufahd','Pour a cup for Abu Fahd # صبّ لأبو فهد فنجال',who=('c',('Abu Fahd','أبو فهد')),say="Hmm.|...Hmm.|Your grandfather's was worse. Come any time. # همم|...همم|قهوة جدك كانت أردى، حياك الله أي وقت")],
 250,'hearts:buyer;prop:lantern',"Umm Fahd sent two lanterns for your gate. # أم فهد أرسلت فانوسين لبابك"),
M('n_sheep',0,4,'The sheep who hates fences # النعجة اللي تكره الشبوك',[
 st('talk','field','Hissah the vet stands by your field # الدكتورة حصة عند حقلك',who=HIS,say="Have you seen a sheep? White, fat, looks at you as if you owe her money.|Her name is Shaikha. She has escaped four farms. The tracks start right here. # شفت نعجة؟ بيضا، متينة، تطالعك كأنك مديون لها|اسمها شيخة، وهربت من أربع مزارع، والأثر يبدا من هنا"),
 st('find','field','Follow the tracks # اتبع الأثر',prop='tracks',count=3,ring=18,verb='Look at the tracks # شوف الأثر'),
 st('lead','field','Find Shaikha # لق شيخة',animal='sheep',ring=60,verb='Call her softly # نادها بهدوء'),
 st('talk','pen','Tell Hissah she is safe # طمّن حصة',who=HIS,say="She followed you? She never follows anyone. She bit a police officer once.|I think Shaikha has decided where she lives. Congratulations, you have a sheep. # مشت وراك؟ ما تمشي ورا أحد، مرة عضّت شرطي|أظن شيخة قررت وين تسكن، مبروك عليك النعجة")],
 0,'animal:sheep;feed:5','Shaikha lives in your pen now. # شيخة صارت من أهل الحظيرة'),
M('n_pump',0,6,'The knocking pump # الدينمو اللي يدق',[
 st('talk','n_abufahd',"Abu Nasser called: go to Abu Fahd's farm # أبو ناصر دق عليك: رح لمزرعة أبو فهد",who=NAS,say="Hear that? Tok. Tok. Tok. My pump. I have not slept since Tuesday.|Your grandfather had 'the touch': five good turns on the wheel, and not one more. Never six! # تسمع؟ طق، طق، طق، هذا الدينمو، من الثلاثاء ما نمت|جدك كان عنده «اللمسة»: خمس لفات على العجلة ولا وحدة زيادة، انتبه من السادسة!"),
 st('work','n_abufahd','Fix the pump: five turns # صلّح الدينمو: خمس لفات',prop='pipe',count=5,ring=10,verb='Turn the wheel # لف العجلة'),
 st('talk','n_abufahd','Listen with Abu Nasser # اسمع مع أبو ناصر',who=NAS,say="...|Silence. Beautiful silence. I forgot my wife talks this much.|I am joking, I am joking! She is right behind me, isn't she. # ...|هدوء، يا زين الهدوء، نسيت إن أم ناصر تسولف كذا|أمزح، أمزح! هي وراي صح؟")],
 400,'hearts:neighbour;seeds:onion:2','Abu Nasser gave you onion seed. # أبو ناصر عطاك بذور بصل'),
M('n_water',1,8,'One tanker, two fields # وايت واحد وحقلين',[
 st('talk','farm','Faisal is honking at your gate # فيصل يدق بوري عند بابك',who=FAI,say="Cousin! Emergency! One water tanker, and two farms that both ordered it first.|Abu Nasser has old wheat that is almost ready. Al-Otaibi has new seedlings, and three kids who planted them by hand.|They both said: 'Let the grandson decide.' I am so glad it is not me. # يا ولد عمي، طوارئ! وايت مويه واحد، ومزرعتين كل وحدة تقول طلبته أول|أبو ناصر عنده قمح قديم قرب يستوي، والعتيبي عنده شتلات جديدة زرعوها عياله الثلاثة بيدهم|والاثنين قالوا: «خل الحفيد يحكم»، الحمد لله مو أنا",
   a="The wheat: do not lose a year's work # القمح: لا يضيع تعب سنة",b='The seedlings: the kids planted them # الشتلات: العيال زرعوها بيدهم',
   afterA="The wheat it is. Abu Nasser will talk about this until you are both old. # خلاص القمح، وأبو ناصر بيسولف فيها لين تشيبون",afterB="The seedlings! Al-Otaibi's youngest already named one after you. # الشتلات! أصغر عيال العتيبي سمّى وحدة عليك"),
 st('go','field','Open the valve by your field # افتح المحبس عند حقلك'),
 st('work','field','Fill the tanker # عبّ الوايت',prop='pipe',count=3,ring=8,verb='Open the valve # افتح المحبس'),
 st('talk','n_alotaibi',"Explain it at Al-Otaibi's farm # وضّح لهم في مزرعة العتيبي",who=OTA,say="You came yourself to tell me. That matters more than the water.|Next week the tanker comes twice. We already agreed, all three of us. Your grandfather would have shouted more. # جيت بنفسك تعلمني، وهذي عندي أكبر من المويه|الأسبوع الجاي الوايت يجي مرتين، اتفقنا الثلاثة، جدك كان بيصارخ أكثر")],
 200,'','Your word counts here now. # كلمتك صار لها وزن',giftA='hearts:neighbour;seeds:wheat:3',giftB='price:1;prop:flag'),
M('n_exam',1,10,'Faisal and the soft sand # فيصل والنفود',[
 st('drive','n_alotaibi',"Night call from Faisal: drive toward Al-Otaibi's farm # فيصل يدق بالليل: امش صوب مزرعة العتيبي",when='night'),
 st('talk','n_alotaibi','Find Faisal # لق فيصل',who=FAI,say="I know. I KNOW. You said the short cut is not a road.|Listen, my engineering exam is in the morning. The subject is, please don't laugh... soil. # أدري، أدري، قلت لي المختصر مو طريق|اسمع، اختباري الصبح، هندسة، والمادة، لا تضحك... تربة"),
 st('work','n_alotaibi','Dig the car out # طلّع السيارة من الرمل',prop='car',count=6,ring=12,verb='Dig # احفر'),
 st('talk','n_alotaibi','Tell Faisal to get in # قل لفيصل يركب',who=FAI,say="She moves! But the engine boiled over. Can you drive me to town? Fast?|I will study on the way. What is clay? # مشت! بس المكينة حمت، توصلني البلدة؟ بسرعة؟|بذاكر بالطريق، وش هو الطين؟"),
 st('drive','town','Drive Faisal to town in time # وصّل فيصل البلدة بالوقت',pace=6,extra=70,fail="Faisal forgot his pen. Back we go. # فيصل نسى قلمه، نرجع"),
 st('talk','town','Wish him luck # ادع له',who=FAI,say="If they ask about sand, I have practical experience. # إذا سألوني عن الرمل، عندي خبرة ميدانية")],
 500,'price:1','Faisal passed. He tells every shop in town about your farm. # فيصل نجح، ويمدح مزرعتك عند كل محل'),
M('n_scarecrow',1,11,'Uncle Straw # العم قش',[
 st('talk','field',"Al-Otaibi's kids are in your field # عيال العتيبي في حقلك",who=('b',('Little Noura','نورة الصغيرة')),say="The birds are eating your seeds and they are laughing at you. I heard them.|We will build a man! But he needs clothes. We hid some things around here, we just forgot where. # الطيور تاكل بذورك وتضحك عليك، سمعتها|نسوي لك رجال! بس يبي له ملابس، دسّينا أشياء هنا ونسينا وين"),
 st('find','field','Find clothes for the scarecrow # دوّر ملابس للفزاعة',prop='cloth',count=4,ring=12,verb='Take it # خذها'),
 st('work','field','Build the scarecrow # ركّب الفزاعة',prop='site',count=4,ring=10,verb='Tie the straw # اربط القش'),
 st('talk','field','Ask Noura for his name # اسأل نورة عن اسمه',who=('b',('Little Noura','نورة الصغيرة')),say="His name is Uncle Straw. He is an engineer. He is not married.|He watches at night too. You are safe now. # اسمه العم قش، مهندس، ومو متزوج|ويحرس بالليل بعد، خلاص أنت بأمان")],
 0,'prop:scarecrow;seeds:watermelon:2','Uncle Straw guards the farm. # العم قش يحرس المزرعة'),
M('n_poem',1,13,'The missing line # البيت الناقص',[
 st('drive','old_village','Drive to the old village # امش للقرية القديمة'),
 st('talk','old_village','Greet the elder Abu Mishal # سلّم على أبو مشعل',who=MIS,say="Your grandfather and I wrote a poem on these walls when we were boys. He wrote one line, I wrote the next. The sun ate the end.|Read me what is left. My eyes are for camels, not for letters. # أنا وجدك كتبنا قصيدة على هالجدران وحنا بزران، هو بيت وأنا بيت، والشمس أكلت آخرها|اقرا لي الباقي، عيوني للإبل مو للحروف"),
 st('find','old_village','Find the lines on the old boards # لق الأبيات على الألواح القديمة',prop='board',count=3,ring=10,verb='Read the line # اقرا البيت'),
 st('talk','old_village','Finish the poem with Abu Mishal # كمّل القصيدة مع أبو مشعل',who=MIS,say="'The well may sleep, the palm may bend...' And the last line? You finish it. # «البير يغفى والنخل ينحني...»، والبيت الأخير؟ كمّله أنت",
   a="'...but who plants for others has no end.' # «...ومن يزرع لغيره ما ينتهي»",b="'...but my neighbour's ladder, I will never lend!' # «...بس سلّم جاري ما أرجّعه، يا ويلي!»",
   afterA="...|There is dust in my eye. In this village there is always dust. # ...|دخل عيني غبار، هالقرية دايم فيها غبار",afterB="HA! That is him! That is exactly him! He still has my ladder! # هاه! هذا هو! هذا هو بالضبط! سلّمي للحين عنده!")],
 300,'hearts:buyer','They repaint the poem on the wall, with your line. # رجعوا كتبوا القصيدة على الجدار وفيها بيتك',giftA='price:1',giftB='good:dates_sukkari:10'),
M('n_storm',2,15,'Before the wind # قبل العجاج',[
 st('talk','farm','Abu Saleh is pointing at the sky # أبو صالح يأشر على السما',who=SALEH,say="See that brown line? That is not a hill.|There is a family camping in the red sands, with small children and big tents. No signal there. Go! # تشوف الخط البني؟ هذا مو جبل|فيه عايلة مخيمة بالرمال الحمرا، عيال صغار وخيام كبار، وما عندهم إرسال، تحرك!"),
 st('drive','red_dunes','Reach the camp before the storm # وصل المخيم قبل العجاج',pace=6,extra=70,fail='The road vanished in the dust. Abu Saleh sends you again when it clears. # الطريق ضاع بالغبار، أبو صالح يرجّعك أول ما يصفى'),
 st('work','red_dunes','Tie down the big tent # ثبّت الخيمة الكبيرة',prop='tent',count=6,ring=10,verb='Pull the rope # شد الحبل'),
 st('talk','red_dunes','See if everyone is well # تطمّن عليهم',who=('d',('Umm Turki','أم تركي')),say="We are fine! My husband held the kettle the whole time. Not the tent. The kettle.|Take our small tent, please. After today he is never camping again. # حنا بخير! أبو تركي ماسك الإبريق طول الوقت، مو الخيمة، الإبريق|خذ خيمتنا الصغيرة تكفى، بعد اليوم ما عاد يكشت")],
 600,'prop:tent','A camping tent stands on your land. # خيمة كشتات صارت بأرضك'),
M('n_beacon',2,17,'Light on the Marqab # نار المرقب',[
 st('talk','farm','Hissah has a strange request # حصة عندها طلب غريب',who=HIS,say="My father always said: 'If the watchtower burns at night, the valley is not alone.' It has been dark since he left.|I am not sad! I just want to see if it still works. For science. # أبوي كان يقول: «إذا شبّت نار المرقب بالليل، الوادي مو لحاله»، ومن راح وهو ظلام|مو زعلانة! بس أبي أشوف يشتغل ولا لا، علمياً"),
 st('drive','marqab','Drive up to the watchtower # اطلع للمرقب',when='night'),
 st('work','marqab','Light the fire # شب النار',prop='fire',count=3,ring=8,verb='Add wood # زد الحطب'),
 st('talk','marqab','Stand with Hissah # اوقف مع حصة',who=HIS,say="Look. One house turned on its light. And another. They are answering.|...For science. # طالع، بيت شغّل نوره، وبيت ثاني، يردون علينا|...علمياً")],
 300,'prop:fire;hearts:neighbour','A fire circle for cold nights at home. # مشبّ لليالي البرد في مزرعتك'),
M('n_horse',2,18,'The horse named Wind # الفرس ريح',[
 st('drive','camel_market','Go to the camel market # رح لسوق الإبل'),
 st('talk','camel_market','Talk to the worried groom # كلّم السايس',who=('a',('Mishari','مشاري')),say="Do you know the feeling when you leave a gate open for ONE second?|Her name is Reeh. Wind. I should have understood the hint. She ran to the red sands. # تعرف شعور إنك تخلي الباب مفتوح ثانية وحدة؟|اسمها ريح، كان المفروض أفهم من الاسم، راحت للرمال الحمرا"),
 st('drive','red_dunes','Search the red sands # دوّر بالرمال الحمرا'),
 st('find','red_dunes','Read the hoof prints # اقرا الأثر',prop='tracks',count=3,ring=14,verb='Look at the prints # شوف الأثر'),
 st('lead','red_dunes','Calm Reeh # هدّ ريح',animal='horse',ring=50,verb='Offer a date # مد لها تمرة'),
 st('talk','pen','Mishari is out of breath # مشاري منقطع نفسه',who=('a',('Mishari','مشاري')),say="She came for a DATE? I ran nine kilometres!|My boss says you can name the next foal. Please do not name it Storm. # جت عشان تمرة؟ وأنا راكض تسعة كيلو!|عمي يقول تسمّي المهر الجاي، بس تكفى لا تسميه عاصفة")],
 900,'feed:20','A cart of good fodder from the market. # حمولة علف زين من السوق'),
M('n_thief',2,20,'Who stole the eggs? # مين سرق البيض؟',[
 st('talk','pen','Faisal has a theory # فيصل عنده نظرية',who=FAI,say="Eggs are missing. I made a list of suspects. Number one: Abu Saleh. Number two: aliens.|Tonight we follow the clues. I brought sunglasses. # البيض ناقص، وسويت قائمة مشتبهين، الأول أبو صالح، والثاني فضائيين|الليلة نتبع الأدلة، وجبت نظارات شمسية"),
 st('find','pen','Look for clues after dark # دوّر الأدلة بعد المغرب',when='night',prop='egg',count=3,ring=12,verb='Pick up the clue # خذ الدليل'),
 st('lead','pen','Catch the thief # امسك الحرامي',when='night',animal='cat',ring=30,verb='Say pss pss # قل بس بس'),
 st('talk','pen','Close the case with Faisal # أقفل القضية مع فيصل',who=FAI,say="So it was a cat. Inside, I always knew.|She has kittens somewhere. What do we do with her? # طلعت قطوة، بداخلي كنت أدري|عندها عيال بمكان، وش نسوي فيها؟",
   a='She stays. Farm cats earn their eggs # تبقى، قطوة المزرعة تستاهل بيضها',b="Al-Otaibi's kids will spoil her # نعطيها عيال العتيبي يدلعونها",
   afterA="Good. I already told her she could. # زين، لأني قلت لها خلاص",afterB="Noura has named her Boss. The dog is afraid already. # نورة سمّتها المديرة، والكلب خايف من الحين")],
 300,'prop:coop','A new coop with a door that closes. # بيت دجاج جديد وبابه يسكر',giftA='animal:chicken;animal:chicken',giftB='hearts:neighbour'),
M('n_dates',3,22,'The first box # أول كرتون',[
 st('drive','oasis','Drive to the palm spring # امش لعين النخيل'),
 st('talk','oasis','Meet Umm Fahd among the palms # قابل أم فهد بين النخل',who=UMF,say="The packing house opens the first box of the season at noon. For thirty years it came from another village.|Not this year. These are ours. Drive gently, but drive FAST. # المصنع يفتح أول كرتون بالموسم الظهر، من ثلاثين سنة وهو من قرية ثانية|مو هالسنة، هذا تمرنا، سق بهدوء، بس بسرعة"),
 st('work','oasis','Load the boxes # حمّل الكراتين',prop='crates',count=4,ring=8,verb='Lift a box # شل كرتون'),
 st('drive','date_factory','Be the first at the packing house # كن أول واحد عند المصنع',pace=7,extra=80,back=2,fail='The other village was faster. Umm Fahd is already loading again. # القرية الثانية سبقتك، وأم فهد بدت تحمّل من جديد'),
 st('talk','date_factory','Hand over the box # سلّم الكرتون',who=('a',('The foreman','المشرف')),say="First box! From... wait, from there? They have not been first since my father worked here.|Tell Umm Fahd the plaque is hers. And tell her to stop calling my mother about it. # أول كرتون! من... لحظة، من عندكم؟ ما صرتوا أول من أيام أبوي|قل لأم فهد الدرع لها، وقل لها توقف تدق على أمي")],
 1200,'price:1;good:dates_khalas:15','Your name is on the first box. # اسمك على أول كرتون'),
M('n_oven',3,24,'Stones for the tannur # حصى للتنور',[
 st('talk','farm','Umm Fahd inspects your kitchen # أم فهد تفتش مطبخك',who=UMF,say="You eat bread from a bag. From a BAG.|Bring good stone from the quarry and I will build you a tannur. After that we never speak of the bag again. # تاكل خبز من كيس؟ من كيس؟|جب حصى زين من المحجر وأبني لك تنور، وبعدها ما نجيب طاري الكيس أبد"),
 st('drive','quarry','Drive to the quarry # امش للمحجر'),
 st('work','quarry','Choose good stones # نق حصى زين',prop='rocks',count=5,ring=10,verb='Pick a stone # خذ حصاة'),
 st('drive','farm','Bring the stones home # ودّ الحصى للبيت'),
 st('work','farm','Build it with Umm Fahd # ابنه مع أم فهد',prop='site',count=5,ring=10,verb='Set a stone # حط حصاة'),
 st('talk','farm','Taste the first bread # ذق أول خبزة',who=UMF,say="Well? ...Well?|He is chewing with his eyes closed. My work here is done. # ها؟ ...ها؟|ياكل وهو مغمض عيونه، خلاص، شغلي خلص")],
 0,'prop:oven;hearts:shopkeeper','A tannur of your own. # صار عندك تنور'),
M('n_dam',3,26,'The dam hums # السد يهمهم',[
 st('drive','wadi_dam','The dam keeper called: drive to the wadi dam # حارس السد دق: امش لسد الوادي'),
 st('talk','wadi_dam','Talk to the keeper # كلّم الحارس',who=('c',('The dam keeper','حارس السد')),say="It rained in the mountains. The dam hums when it is full. Hear it? That is not a good song.|I must let some water out, but the wheel is older than both of us. Help me turn it. # المطر نزل فوق، والسد إذا امتلى يهمهم، تسمع؟ هاللحن مو زين|لازم أفتح شوي، بس العجلة أكبر منا الاثنين، ساعدني"),
 st('work','wadi_dam','Turn the gate wheel # لف عجلة البوابة',prop='pipe',count=6,ring=8,verb='Push # ادفع'),
 st('drive','n_alotaibi',"Warn Al-Otaibi's farm before the water gets there # نبّه مزرعة العتيبي قبل السيل",pace=6.5,extra=70,back=1,fail='The keeper closed the gate just in time. Open it again and hurry. # الحارس سكّر البوابة على آخر لحظة، افتحها واستعجل'),
 st('talk','n_alotaibi','Shout for Al-Otaibi # ناد العتيبي',who=OTA,say="The wadi? TODAY? Kids! Goats! Grandma's chair!|...Everyone is up the hill. You know, in the old days a rider brought that news. Now it is a man in a farm truck. I like it. # السيل؟ اليوم؟ يا عيال! الغنم! كرسي الوالدة!|...كلهم فوق، تدري، زمان كان يجي فارس بالخبر، والحين واحد بوانيت المزرعة، عجبتني")],
 1000,'price:1','The whole valley knows who came. # الوادي كله عرف مين اللي جا'),
M('n_trucker',3,28,'A long way from home # بعيد عن أهله',[
 st('drive','rest_stop','Drive to the highway rest stop # امش لاستراحة الطريق'),
 st('talk','rest_stop','Talk to the stranded driver # كلّم السواق الواقف',who=('a',('Bilal the driver','بلال السواق')),say="Two days, my friend! Two days I wait for a wheel hub. I have eaten every kind of biscuit in that shop. I have ranked them.|My daughter's birthday is tomorrow and I am eight hundred kilometres away. # يومين يا أخوي! يومين أنتظر قطعة الكفر، أكلت كل بسكوت بالمحل، ورتبتهم من الأحسن للأردى|وعيد ميلاد بنتي بكرة، وبيني وبينها ثمنمية كيلو"),
 st('drive','dealer','Get the part from the workshop # جب القطعة من الورشة'),
 st('work','dealer','Load the wheel hub # حمّل القطعة',prop='crates',count=2,ring=8,verb='Carry it # شلها'),
 st('drive','rest_stop','Race back before the shop closes # ارجع قبل لا يسكرون',pace=6.5,extra=80,back=2,fail='Closed for prayer and lunch. Try again. # مسكرين، جرب مرة ثانية'),
 st('talk','rest_stop','Send Bilal home # ودّع بلال',who=('a',('Bilal the driver','بلال السواق')),say="It fits! I will arrive with the sunrise!|I drive past every farm from here to the sea. I will tell all of them your name. And biscuit number one is the date one. # ركبت! أوصل مع الشروق!|أنا أمر على كل مزرعة من هنا للبحر، وبقول لهم كلهم اسمك، والبسكوت الأول هو حق التمر")],
 700,'hearts:buyer;price:1','Drivers now stop for your produce. # السواقين صاروا يوقفون لمنتجاتك'),
M('n_debt',4,31,'The ladder # السلّم',[
 st('talk','farm','Abu Mishal stands at your door, serious # أبو مشعل عند بابك وجهه جدي',who=MIS,say="I did not want to say it. Your grandfather owed me. Two thousand, and a ladder.|He said he paid. I say he did not. We did not speak for nine years. Nine! Over a ladder! # ما كنت أبي أقولها، جدك عليه لي دين، ألفين، وسلّم|هو يقول دفع، وأنا أقول ما دفع، وتزاعلنا تسع سنين، تسع! عشان سلّم!",
   a='Pay him, peace is cheaper # أدفع له، الصلح أرخص',b='Look for proof first # أدوّر إثبات أول',
   afterA="Keep it in your hand for now. Come to the village, let us look once more, together. # خلها بيدك الحين، تعال القرية ندوّر مرة أخيرة سوا",afterB="Good. He also never believed anybody. Come to the village. # زين، هو بعد ما كان يصدق أحد، تعال القرية"),
 st('drive','old_village','Drive to the old village # امش للقرية القديمة'),
 st('find','old_village','Search the old store room # فتش المستودع القديم',prop='crates',count=3,ring=12,verb='Search # فتش'),
 st('work','old_village','Something is behind the wall # فيه شي ورا الجدار',prop='chest',count=2,ring=14,verb='Pull it out # اسحبه'),
 st('talk','old_village','Show Abu Mishal # ورّ أبو مشعل',who=MIS,say="An envelope. 'For Mishal's father. Two thousand. Sorry about the ladder, I fell off it.'|...He hid it here and forgot to tell me. Nine years, and he was just FORGETFUL.|Come here, grandson. We are neighbours again, all three of us. # ظرف: «لأبو مشعل، ألفين، والسموحة على السلّم، طحت من عليه»|...دسّه هنا ونسى يقول لي، تسع سنين، وطلع بس نسّاي|تعال يا ولدي، رجعنا جيران، حنا الثلاثة")],
 2000,'hearts:neighbour','One more promise crossed out. # انشطب وعد من القائمة',giftA='price:1',giftB='good:dates_ajwa:8'),
M('n_palm',4,34,'Initials in the bark # حروف على الجذع',[
 st('talk','farm','Abu Saleh found a page # أبو صالح لقى ورقة',who=SALEH,say="This page was stuck to my shop calendar, year 1979. 'Under our palm at the spring.' Our palm?|He never told me about a palm. He told me about his KNEES. Every day. # هالورقة لاصقة بتقويم الدكان من سنة 1979: «تحت نخلتنا عند العين»، نخلتنا؟|ما قال لي عن نخلة، قال لي عن ركبه، كل يوم"),
 st('drive','oasis','Drive to the palm spring # امش لعين النخيل'),
 st('find','oasis','Find the palm with the initials # لق النخلة اللي عليها الحروف',prop='palm',count=3,ring=12,verb='Look at the bark # شوف الجذع'),
 st('work','oasis','Dig under the palm # احفر تحت النخلة',prop='chest',count=4,ring=16,verb='Dig # احفر'),
 st('talk','oasis','Read the letter with Umm Fahd # اقرا الرسالة مع أم فهد',who=UMF,say="'To whoever has the farm: I planted this palm the day I met your grandmother. She said it would die. It is still here, and she still says so.'|'Take a shoot of it home. Water it. And let someone tell you it will die.' # «لمن صارت له المزرعة: زرعت هالنخلة يوم شفت جدتك أول مرة، قالت بتموت، والنخلة واقفة، وهي للحين تقول»|«خذ فسيلة منها للبيت، اسقها، وخل أحد يقول لك بتموت»")],
 0,'prop:palm;good:dates_sukkari:20','A shoot of their palm grows at home. # فسيلة من نخلتهم صارت عندك',xp=60),
M('n_wedding',4,37,'The cake and the desert # الكيكة والصحرا',[
 st('talk','farm','Faisal is wearing a very shiny watch # فيصل لابس ساعة تلمع مرة',who=FAI,say="My sister's wedding is TONIGHT in the old village. The lights fell off the truck somewhere near your farm. And the cake is in town. In the heat.|I am not panicking. This is my normal voice. # عرس أختي الليلة بالقرية القديمة، والأنوار طاحت من الوانيت قريب من مزرعتك، والكيكة بالبلدة، بالحر|أنا مو متوتر، هذا صوتي العادي"),
 st('find','farm','Collect the wedding lights # اجمع أنوار العرس',prop='lantern',count=4,ring=16,verb='Pick up the lights # خذ الأنوار'),
 st('drive','town','Get the cake from town # جب الكيكة من البلدة'),
 st('drive','old_village','Bring the cake before it melts # وصّل الكيكة قبل لا تذوب',pace=7,extra=80,back=1,fail='The cake is now a soup. The baker has a spare. He knows Faisal. # الكيكة صارت شوربة، بس عند الخباز وحدة احتياط، لأنه يعرف فيصل'),
 st('talk','old_village','Deliver it to Faisal # سلّمها لفيصل',who=FAI,say="Four floors! And only ONE of them leans!|My mother asks who the hero is. I said me. Then she looked at me. So I said you. # أربع طوابق! وبس واحد مايل!|أمي تسأل مين البطل، قلت أنا، طالعتني، قلت أنت")],
 1500,'prop:swing;hearts:shopkeeper','A swing for the young guests at your farm. # مرجيحة لضيوفك الصغار'),
M('n_last',4,40,'The last page # آخر صفحة',[
 st('talk','farm','Abu Saleh has the notebook open # أبو صالح فاتح الدفتر',who=SALEH,say="One promise left. The last page. 'One evening, everybody at one fire.' That is all.|He was going to do it every year. There was always a harvest, a storm, a knee. Go and invite them. # بقى وعد واحد، آخر صفحة: «ليلة وحدة، والكل على نار وحدة»، بس كذا|كل سنة كان ناوي، وكل مرة حصاد، أو عجاج، أو ركبة، رح اعزمهم"),
 st('talk','n_abufahd',"Invite Abu Fahd's family # اعزم بيت أبو فهد",who=UMF,say="Tonight? I need three days to cook!|...I started on Sunday. Abu Saleh cannot keep a secret. # الليلة؟ أنا أبي لي ثلاث أيام طبخ!|...بديت من الأحد، أبو صالح ما ينبلع عنده سر"),
 st('talk','n_alotaibi',"Invite Al-Otaibi's family # اعزم بيت العتيبي",who=OTA,say="All five of us? And the goat? She is emotional when we leave her. # كلنا الخمسة؟ والعنز؟ تتحسس إذا تركناها"),
 st('talk','n_alharbi','Invite Al-Harbi # اعزم الحربي',who=HAR,say="I have lived here twenty years and nobody ever invited me. I thought it was my singing.|I will bring my oud! # لي عشرين سنة هنا وما عزمني أحد، كنت أحسبه عشان صوتي|بجيب العود معي!"),
 st('work','farm','Light the big fire after sunset # شب النار بعد المغرب',when='night',prop='fire',count=5,ring=14,verb='Add wood # زد الحطب'),
 st('talk','farm','Sit down with everyone # اقعد مع الكل',who=SALEH,say="Listen. The oud is out of tune, the goat ate the salad, and Faisal is explaining soil to the camel.|It is exactly as he drew it.|Here is a pen. Cross out the last one yourself. Then turn the page, and start your own. # اسمع، العود مو مدوزن، والعنز أكلت السلطة، وفيصل يشرح التربة للناقة|بالضبط مثل ما تخيلها|خذ القلم واشطب آخر وعد بيدك، وبعدها اقلب الصفحة وابدا قائمتك")],
 5000,'price:3;prop:sign','The notebook is yours now. Every buyer pays 3% more. # الدفتر صار لك، وكل المشترين يزيدونك 3%',xp=150)]
najd_ch=[C("Grandfather's Promises # وعود جدي","Between the land papers there was a notebook. Grandfather's handwriting, and a list of promises he never got to keep. # بين أوراق الأرض كان فيه دفتر، بخط جدي، وقائمة وعود ما لحق يوفيها"),
 C("Good Neighbours # جيرة طيبة","Four farms share one road, one well inspector and one very old argument. # أربع مزارع على طريق واحد، ومفتش آبار واحد، وزعلة قديمة وحدة"),
 C("Wind and Night # عجاج وليل","When the sky turns brown or the sun goes down, you learn who picks up the phone. # إذا اصفرت السما أو غابت الشمس، تعرف مين اللي يرد على الجوال"),
 C("The Long Road # الدرب الطويل","The farm is known now. People ask for you by name, from the quarry to the highway. # المزرعة صارت معروفة، والناس تطلبك بالاسم، من المحجر للطريق السريع"),
 C("The Last Page # آخر صفحة","Only a few lines are not crossed out. They are the hard ones. # ما بقى إلا كم سطر، وهم الصعبين")]
najd_sec=[S('najd_old_well',"Hidden well: a rope, a bucket and a note: 'For a thirsty day.' You can now water by hand even on restriction days. # بير مخفي: حبل ودلو وورقة: «ليوم العطش»، والحين تقدر تسقي بيدك حتى بأيام منع الري",'prop:sign;skill:handwater'),
 S('najd_cave',"Cave drawings: camels, a palm, and one very bad drawing of a goat. Buyers love the story: +1% prices. # رسوم بالكهف: إبل، ونخلة، وعنز مرسومة رسم شين مرة، والقصة تعجب المشترين: +1% على الأسعار",'price:1'),
 S('najd_meteor',"A black stone that fell from the sky. The museum pays 4,000 SAR for a photo and a promise not to move it. # حجر أسود طاح من السما، المتحف يعطيك 4,000 ريال على صورة ووعد ما تحركه",'',4000),
 S('najd_grandfather_palm',"Two letters in the bark, and a year. A palm shoot comes home with you. # حرفين على الجذع وسنة، وفسيلة ترجع معك للبيت",'prop:palm;good:dates_sukkari:10'),
 S('najd_truck_wreck',"Grandfather's first pickup! The seat still smells of cardamom. Its old side boards fit your truck: 30 kg more on every load. # أول وانيت لجدي! والمرتبة للحين ريحتها هيل، وجوانبه القديمة ركبت على شاحنتك: 30 كجم زيادة بكل حمولة",'prop:crates;skill:bigload')]
save('najd.json','najd',najd_ch,najd,najd_sec)

HAS=('c',('Am Hassan','عم حسن')); KRM=('d',('Umm Karim','أم كريم')); KAR=('a',('Karim','كريم')); NAG=('b',('Miss Nagat','ميس نجاة'))
MAH=('c',('Hajj Mahmoud','الحاج محمود')); SAD=('a',('Saad','سعد')); FAT=('c',('Fathy','فتحي'))
delta=[
M('d_tin',0,2,'The biscuit tin # علبة البسكوت',[
 st('talk','farm','Am Hassan has news about your grandmother # عم حسن عنده خبر عن ستك',who=HAS,say="Your grandmother kept her letters in a biscuit tin. You know the one, blue, with the round biscuits.|The problem is that she had three of them. # ستك كانت شايلة جواباتها في علبة بسكوت، عارفها، الزرقا أم بسكوت مدوّر|المشكلة إن كان عندها تلاتة"),
 st('find','farm','Open the three tins # افتح العلب التلاتة',prop='chest',count=3,ring=14,verb='Open the tin # افتح العلبة'),
 st('talk','farm','Tell Am Hassan # قول لعم حسن',who=HAS,say="Sewing thread. Sewing thread. And letters! Of course. In all of Egypt nobody ever found a biscuit in one.|Every letter is about someone here. Something she wanted to do for them. She ran out of time, my dear, not of heart. # خيط وإبرة، خيط وإبرة، وجوابات! طبعاً، ما حدش في مصر كلها لقى فيها بسكوت|كل جواب عن حد من البلد، حاجة كان نفسها تعملها له، الوقت هو اللي خلص يا حبيبي، مش الحنية")],
 300,'prop:bench','Her bench by the door is fixed. # الدكة بتاعتها اتصلحت ورجعت جنب الباب'),
M('d_feteer',0,3,'Hot feteer # فطير سخن',[
 st('talk','farm','Umm Karim is carrying something hot # أم كريم شايلة حاجة سخنة',who=KRM,say="First letter: 'Make up with Hajj Mahmoud. Use feteer.' She knew people, that woman.|Go now! Cold feteer starts fights, hot feteer ends them. # أول جواب: «صالحوا الحاج محمود، بالفطير»، ست كانت فاهمة الناس|يلا بسرعة! الفطير البارد يعمل خناقة، والسخن يفضّها"),
 st('drive','n_hassan',"Bring it to Hajj Mahmoud while it is hot # وصّل الفطير للحاج محمود وهو سخن",pace=5,extra=50,fail='It went cold. Umm Karim puts another one in the oven without a word. That is the worst part. # برد، أم كريم حطت غيره في الفرن من غير ولا كلمة، ودي أصعب حاجة'),
 st('talk','n_hassan','Offer the feteer # قدّم الفطير',who=MAH,say="If you think I will forgive four years for a feteer...|...Is that honey?|Sit down. Sit down, my son! What four years? # لو فاكرني هسامح في أربع سنين عشان فطيرة...|...ده عسل؟|اقعد، اقعد يا ابني! أربع سنين إيه؟")],
 250,'prop:oven;hearts:neighbour','Umm Karim built you a small oven. She is tired of carrying. # أم كريم بنتلك فرن صغير، زهقت من الشيل'),
M('d_cow',0,4,'Zaghloula walks out # زغلولة سابت البيت',[
 st('talk','field','Saad is asking everyone about a cow # سعد بيسأل الناس كلها على بقرة',who=SAD,say="Zaghloula is gone! I only told her the neighbour's cow gives more milk. I was joking!|She is sensitive. She left tracks here, big sad ones. # زغلولة مشيت! أنا بس قلتلها بقرة الجيران لبنها أكتر، كنت بهزر!|هي حساسة، وسابت أثر هنا، كبير وزعلان"),
 st('find','field','Follow the tracks # امشي ورا الأثر',prop='tracks',count=3,ring=18,verb='Look at the tracks # بص على الأثر'),
 st('lead','field','Find Zaghloula and apologise # دوّر على زغلولة واعتذرلها',animal='cow',ring=60,verb='Say sorry # قولها حقك علينا'),
 st('talk','pen','Bring them together # صالحهم على بعض',who=SAD,say="Zaghloula! You are the best cow from here to Damietta! I mean it!|She is chewing. That means yes. I hope. # يا زغلولة! إنتي أحسن بقرة من هنا لدمياط! والله العظيم!|بتمضغ، يبقى رضيت، يا رب")],
 400,'feed:15;hearts:neighbour','Saad brought you a load of feed. # سعد جابلك حمولة علف'),
M('d_pump',0,6,'Something in the pump # حاجة في الماكينة',[
 st('talk','n_hassan','Hajj Mahmoud calls you to his pump # الحاج محمود عايزك عند الماكينة',who=MAH,say="It coughs. Then it stops. Then it coughs. Like my uncle at weddings.|The mouth is blocked. Turn the wheel, five times, slowly. # بتكح، وبعدين تقف، وبعدين تكح، زي خالي في الأفراح|البُق مسدود، لف العجلة خمس مرات بالراحة"),
 st('work','n_hassan','Clear the pump # سلّك الماكينة',prop='pipe',count=5,ring=10,verb='Turn the wheel # لف العجلة'),
 st('talk','n_hassan','See what came out # شوف إيه اللي طلع',who=MAH,say="A shoe. A school shoe. Size thirty.|KARIM! That boy is thirty-two now, and I finally have proof! # جزمة، جزمة مدرسة، مقاس تلاتين|يا كريييم! الواد عنده اتنين وتلاتين سنة، وأخيراً معايا الدليل!")],
 400,'seeds:berseem:2','Hajj Mahmoud gave you berseem seed. The shoe hangs on his wall. # الحاج محمود إداك تقاوي برسيم، والجزمة متعلقة على الحيطة'),
M('d_turn',1,8,'Whose turn is it? # الدور على مين؟',[
 st('talk','farm','Two neighbours, one canal gate # جارين وبوابة واحدة',who=HAS,say="Listen before they arrive. Saad and Fathy both say the water is theirs tonight.|Saad's rice is thirsty now. Fathy gave his last turn away when Saad's father was ill, and never spoke of it.|They will accept what you say. Because of her. # اسمع قبل ما ييجوا، سعد وفتحي كل واحد بيقول المية بتاعته الليلة|رز سعد عطشان دلوقتي، وفتحي كان اداهم دوره لما أبو سعد تعب، وعمره ما جاب سيرة|هيسمعوا كلامك إنت، عشان خاطرها",
   a="Saad first: the rice cannot wait # سعد الأول: الرز ما يستناش",b='Fathy first: a favour is a debt # فتحي الأول: الجميل دين',
   afterA="Saad cried. He says it was the wind. There was no wind. # سعد عيّط، وبيقول الهوا، ما كانش فيه هوا",afterB="Fathy only nodded. For Fathy, that is a speech. # فتحي هز راسه بس، ودي عند فتحي خطبة"),
 st('drive','barrage','Go to the barrage # روح القناطر'),
 st('work','barrage','Open the canal gate # افتح بوابة الترعة',prop='pipe',count=5,ring=8,verb='Turn the gate wheel # لف عجلة البوابة'),
 st('talk','n_saad','See how it went at the fields # شوف اللي حصل في الغيط',who=FAT,say="We split it in the end. Half the night each. We drank tea in between.|Forty years here, and it was the first time. # قسمناها في الآخر، نص الليل بنص الليل، وشربنا شاي في النص|أربعين سنة جيران، ودي أول مرة")],
 300,'','They bring you their quarrels now. That is an honour. # بقوا يحكّموك بينهم، وده شرف',giftA='hearts:neighbour;seeds:rice:2',giftB='price:1'),
M('d_groom',1,10,'The groom is in the microbus # العريس في الميكروباص',[
 st('drive','bridge_cafe','Karim is shouting into the phone: go to the bridge café # كريم بيزعّق في التليفون: روح قهوة الكوبري'),
 st('talk','bridge_cafe','Find Karim # دوّر على كريم',who=KAR,say="Don't look at the smoke. Look at ME. Inside this microbus there is a groom, his mother, eleven cousins and a drum.|The wedding is at the fairground. It started an hour ago. The drum has not stopped. # ما تبصش على الدخان، بصلي أنا، جوه الميكروباص ده عريس، وأمه، وحداشر ابن عم، وطبلة|الفرح في ساحة المولد، وبدأ من ساعة، والطبلة ما وقفتش"),
 st('work','bridge_cafe','Fix the microbus # صلّح الميكروباص',prop='car',count=6,ring=12,verb='Hit it with the wrench # خبّط بالمفتاح'),
 st('talk','bridge_cafe','Listen to the engine # اسمع الموتور',who=KAR,say="It lives! But only in second gear. Take the groom in your truck, I bring the drum.|If his mother speaks, just say 'yes, Hajja'. # اشتغل! بس على التاني، خد العريس معاك وأنا أجيب الطبلة|لو أمه كلمتك، قول «حاضر يا حاجة» وبس"),
 st('drive','moulid','Take the groom to his wedding # وصّل العريس فرحه',pace=6,extra=80,back=1,fail="You forgot the groom's mother. Turn around. TURN AROUND. # نسيت أم العريس، ارجع، ارجع بسرعة"),
 st('talk','moulid','Hand over one groom # سلّم العريس',who=('d',('Mother of the groom','أم العريس')),say="You drive like my late husband. That is not praise.|...Eat something. You are too thin to be a hero. # سواقتك زي سواقة المرحوم، وده مش مدح|...كل لقمة، إنت رفيع قوي على بطل")],
 700,'prop:lantern;hearts:buyer','Wedding lanterns for your gate. # فوانيس الفرح على بابك'),
M('d_scarecrow',1,11,'Mister Sabry # أستاذ صبري',[
 st('talk','field','Miss Nagat brought her class to your field # ميس نجاة جايبة الفصل عندك في الغيط',who=NAG,say="Today is a science lesson: why do birds eat your seeds? Because you are too nice.|The children will build a guard. The clothes for him are around here. Do not ask whose they were. # النهارده حصة علوم: العصافير بتاكل تقاويك ليه؟ عشان إنت طيب زيادة|العيال هيعملوا حارس، وهدومه مرمية هنا حوالينا، وما تسألش بتاعة مين"),
 st('find','field','Find clothes for the guard # لمّ هدوم الحارس',prop='cloth',count=4,ring=12,verb='Take it # خدها'),
 st('work','field','Build him with the class # ركّبه مع الفصل',prop='site',count=4,ring=10,verb='Tie the straw # اربط القش'),
 st('talk','field','Hear the result # اسمع النتيجة',who=NAG,say="They named him Mister Sabry, after the headmaster. The likeness is... complete.|The headmaster is coming on Thursday. Please turn him around by then. # سمّوه أستاذ صبري، على اسم الناظر، والشبه... كامل|الناظر جاي الخميس، لفّه الناحية التانية قبلها أبوس إيدك")],
 0,'prop:scarecrow;hearts:shopkeeper','Mister Sabry guards the farm. # أستاذ صبري بيحرس الأرض'),
M('d_books',1,13,'Books by train # كتب بالقطر',[
 st('talk','farm','Miss Nagat has a letter from your grandmother # ميس نجاة معاها جواب من ستك',who=NAG,say="'For Nagat's class: a library.' She had been saving for it, coin by coin. In a biscuit tin, of course.|The books arrived! At the railway halt. Eleven boxes. I have a bicycle. # «لفصل نجاة: مكتبة»، كانت بتحوّش لها قرش على قرش، في علبة بسكوت طبعاً|الكتب وصلت! في محطة القطر، حداشر كرتونة، وأنا معايا عجلة"),
 st('drive','station','Drive to the railway halt # روح محطة القطر'),
 st('work','station','Load the boxes # حمّل الكراتين',prop='crates',count=6,ring=8,verb='Lift a box # شيل كرتونة'),
 st('drive','village','Bring them to the village school # وصّلهم مدرسة القرية'),
 st('talk','village','Open the first box # افتح أول كرتونة',who=NAG,say="Look at them. They are not even fighting over the pictures. They are fighting over who reads first.|I wrote her name on the shelf. Yours is under it, a little smaller. # بص عليهم، مش بيتخانقوا على الصور، بيتخانقوا مين يقرا الأول|كتبت اسمها على الرف، واسمك تحته، أصغر شوية")],
 500,'price:1;prop:board','The village reads, and it talks about you. # البلد بتقرا، وبتتكلم عنك'),
M('d_bank',2,15,'The bank is breaking # الجسر بيقطع',[
 st('talk','farm','Hajj Mahmoud is running. He never runs # الحاج محمود بيجري، وهو عمره ما جري',who=MAH,say="The canal bank is opening by my farm! In an hour my field is a lake!|Bring sacks, bring your arms, and bring them NOW! # جسر الترعة بيفتح عند غيطي! ساعة والغيط يبقى بحيرة!|هات شكاير، وهات دراعك، ودلوقتي!"),
 st('drive','n_hassan','Get there before the water # الحق المكان قبل المية',pace=6,extra=55,fail='The water found another way out this time. The crack is still there. Again! # المية لقت سكة تانية المرة دي، بس الشق لسه موجود، تاني!'),
 st('work','n_hassan','Close the gap with sacks # سد الفتحة بالشكاير',prop='sack',count=8,ring=10,verb='Throw a sack # ارمي شكارة'),
 st('talk','n_hassan','Catch your breath # خد نَفَسك',who=MAH,say="It holds. Look, it holds!|Half the village is standing here in pyjamas. Remember this picture. This is what she loved. # ماسك، بص، ماسك!|نص البلد واقفة هنا بالبيجامات، افتكر المنظر ده، هو ده اللي كانت بتحبه")],
 900,'price:1','Nobody here forgets that night. # ما حدش هينسى الليلة دي'),
M('d_ferry',2,17,'The bell on the river # جرس المعدّية',[
 st('drive','ferry','Drive to the river ferry # روح المعدّية'),
 st('talk','ferry','Talk to the ferryman # كلّم المعدّاوي',who=('c',('Rayyes Abdo','الريس عبده')),say="I have crossed this river more times than the fish. And tonight my bell rope is gone. No bell, no ferry, that is the rule.|The rope must be lying around. The goat eats everything, but she spits out rope. # أنا عدّيت النيل ده أكتر من السمك، والليلة حبل الجرس ضاع، من غير جرس مفيش معدّية، دي الأصول|الحبل مرمي هنا ولا هنا، المعزة بتاكل كل حاجة بس بتتف الحبل"),
 st('find','ferry','Find the pieces of rope # لمّ حتت الحبل',prop='cloth',count=3,ring=10,verb='Pick it up # خدها'),
 st('work','ferry','Ring the bell after dark # دق الجرس بعد المغرب',when='night',prop='pipe',count=3,ring=8,verb='Ring! # دق!'),
 st('talk','ferry','Listen across the water # اسمع الناحية التانية',who=('c',('Rayyes Abdo','الريس عبده')),say="Hear that? Someone on the island is ringing back.|Your grandmother did that every Thursday, so I would know she got home. Take my old boat, it is too young to retire. # سامع؟ حد في الجزيرة بيرد بالجرس|ستك كانت بتعملها كل خميس عشان أطمن إنها وصلت، خد مركبي القديمة، لسه صغيرة على المعاش")],
 300,'prop:boat','A river boat rests on your farm. # مركب نيلي بقت في أرضك'),
M('d_cats',2,18,'The warmest place # أدفى مكان',[
 st('drive','brick_kiln','The brick kiln called about a family # قمينة الطوب كلمتك على عيلة'),
 st('talk','brick_kiln','Talk to the foreman # كلّم الريّس',who=('a',('Rayyes Gomaa','الريس جمعة')),say="I cannot light the kiln. There are tenants. Four of them, very small, and a mother with an opinion.|She scratched me, my brother, and the man from the electricity company. That last one we thanked her for. # مش عارف أولّع القمينة، فيها سكان، أربعة صغيرين قوي، وأم ليها رأي|خربشتني أنا وأخويا وبتاع الكهربا، التالت ده شكرناها عليه"),
 st('find','brick_kiln','Gather soft straw for a basket # لمّ قش طري للسبت',prop='sack',count=3,ring=10,verb='Take some straw # خد شوية قش'),
 st('lead','brick_kiln','Win the mother over # صاحب الأم',animal='cat',ring=24,verb='Offer some fish # قدّم سمكة'),
 st('talk','pen','Settle them in # سكّنهم',who=NAG,say="Kittens! For the class? Or for the farm? Choose quickly, the children are looking at me. # قطط! للفصل ولا للأرض؟ قرر بسرعة، العيال باصينلي",
   a='The farm: we have mice # للأرض: عندنا فيران',b='The class: they need love # للفصل: محتاجين حنية',
   afterA="Good. The mice were getting confident. # كويس، الفيران كانت خدت علينا",afterB="We have voted on the names. All four are called Mishmish. # صوّتنا على الأسماء، الأربعة اسمهم مشمش")],
 300,'prop:coop','A safe box for small animals. # بيت صغير للحيوانات الصغيرة',giftA='animal:chicken;animal:chicken',giftB='hearts:shopkeeper;price:1'),
M('d_frost',2,20,'The coldest night # أبرد ليلة',[
 st('talk','field','Am Hassan smells frost # عم حسن شامم صقيع',who=HAS,say="Clear sky, no wind, and my knee sings. Frost, tonight. It will burn the young plants like fire.|We fight it the old way: small fires around the field, and somebody awake until morning. # سما صافية، ومفيش هوا، وركبتي بتغني، يبقى صقيع الليلة، يحرق الزرع الصغير زي النار|نحاربه زي زمان: نار صغيرة حوالين الغيط، وواحد صاحي للصبح"),
 st('find','field','Light four fires after dark # ولّع أربع نيران بعد المغرب',when='night',prop='fire',count=4,ring=14,verb='Light it # ولّعها'),
 st('talk','field','Keep Am Hassan company # اسهر مع عم حسن',when='night',who=HAS,say="My father and your grandmother sat just like this in the winter of sixty-eight. No harvest was lost.|...Are you asleep? No? Good. I was testing you. # أبويا وستك قعدوا القعدة دي شتا تمانية وستين، وما ضاعش ولا فدان|...نمت؟ لأ؟ كويس، كنت بختبرك")],
 600,'prop:fire;seeds:wheat:3','The fire circle stays for cold nights. # مكان النار فضل لليالي البرد'),
M('d_spring',3,22,'A day by the water # يوم على المية',[
 st('talk','farm','Umm Karim is painting eggs # أم كريم بتلوّن بيض',who=KRM,say="It is spring, the whole village goes out! I painted five eggs and the children hid them for you. They are very bad at hiding. And very good at laughing.|Then we eat by the barrage. There is feseekh. Open the car windows. ALL of them. # الربيع جه والبلد كلها خارجة! لوّنت خمس بيضات والعيال خبّوهم لك، وحشين قوي في التخبية، وشاطرين قوي في الضحك|وبعدها ناكل عند القناطر، ومعانا فسيخ، افتح شبابيك العربية، كلها"),
 st('find','farm','Find the painted eggs # لاقي البيض الملوّن',prop='egg',count=5,ring=12,verb='Found one! # لقيت واحدة!'),
 st('drive','barrage','Bring lunch to the barrage before it wins # وصّل الغدا القناطر قبل ما الريحة تكسب',pace=6,extra=70,back=1,fail='You had to stop for air. The feseekh is stronger. Again, windows open. # وقفت تاخد نَفَس، الفسيخ أقوى منك، تاني والشبابيك مفتوحة'),
 st('talk','barrage','Sit in the shade # اقعد في الضل',who=KRM,say="Look at Hajj Mahmoud on that swing. Seventy years old!|She used to say: a farm is what you do all year, so you can have one day like this. # بصوا الحاج محمود على المرجيحة، وهو عنده سبعين سنة!|كانت بتقول: الأرض دي بنشقى فيها السنة كلها عشان يوم زي ده")],
 400,'prop:swing;hearts:neighbour','The swing found its way to your farm. # المرجيحة جت لحد أرضك'),
M('d_fish',3,24,'Ice, fish, hurry # تلج وسمك وبسرعة',[
 st('drive','fish_lake',"Drive to the fishermen's lake # روح بحيرة الصيادين"),
 st('talk','fish_lake','Talk to Umm Donia # كلّم أم دنيا',who=('d',('Umm Donia','أم دنيا')),say="The nets blew into the reeds, my husband is asleep in the boat, and the restaurant in town wants fish at noon.|I can do two of these things. You do the third. # الشبك طار في البوص، وجوزي نايم في المركب، ومطعم في البندر عايز سمك الضهر|أنا أعمل حاجتين، وإنت التالتة"),
 st('find','fish_lake','Pull the nets out of the reeds # طلّع الشبك من البوص',prop='cloth',count=3,ring=12,verb='Pull the net # شد الشبكة'),
 st('work','fish_lake','Load the fish on ice # حمّل السمك على التلج',prop='crates',count=4,ring=8,verb='Load a box # حمّل صندوق'),
 st('drive','town','Get to town before the ice melts # الحق البندر قبل التلج ما يسيح',pace=7,extra=80,back=1,fail='The cats of three villages followed you. Load again. # قطط تلات بلاد مشيت وراك، حمّل تاني'),
 st('talk','town','Deliver to the cook # سلّم الطبّاخ',who=('a',('Chef Hamdy','الشيف حمدي')),say="Eyes clear, smell of the lake... perfect! Not you. The fish. You smell terrible.|Whatever you grow, bring it here first. # عينه صاحية وريحته بحيرة... ممتاز! مش إنت، السمك، إنت ريحتك صعبة|أي حاجة تزرعها، هاتهالي أنا الأول")],
 1100,'hearts:buyer;price:1','The best kitchen in town buys from you. # أحسن مطبخ في البندر بيشتري منك'),
M('d_scale',3,26,'The honest scale # الميزان',[
 st('drive','sugar_factory','Fathy asks you to come to the sugar factory # فتحي عايزك في مصنع السكر'),
 st('talk','sugar_factory','Hear Fathy out # اسمع فتحي',who=FAT,say="...The scale is light. Every farmer loses a little. I counted. For three years I counted. I did not know who to tell.|The slips are in the yard. # ...الميزان بينقّص، كل فلاح بيخسر شوية، حسبتها، تلات سنين بحسبها، وما عرفتش أقول لمين|الوصولات في الحوش"),
 st('find','sugar_factory','Collect the weighing slips # لمّ وصولات الميزان',prop='board',count=3,ring=12,verb='Read the slip # اقرا الوصل'),
 st('talk','sugar_factory','Face the weighing clerk # واجه موظف الميزان',who=('a',('Clerk Essam','عصام الموظف')),say="It is a loose spring! I reported it. Twice! They told me: 'Later.' If this comes out now, they will blame me, and I have two girls in school. # السوستة سايبة! بلّغت مرتين! قالولي «بعدين»، لو اتعرف دلوقتي هيشيّلوهالي، وعندي بنتين في المدرسة",
   a='Fix it today, and pay everyone back # يتصلح النهارده والفلوس ترجع لأصحابها',b='We go to the manager together # نروح للمدير سوا',
   afterA="Today. I swear. I will start with Fathy, he counted. # النهارده، والله، وهبدأ بفتحي، هو اللي حسبها",afterB="Together? ...Nobody ever said together. Wait, I am getting my jacket. # سوا؟ ...ما حدش قالي سوا قبل كده، استنى أجيب الجاكتة"),
 st('work','sugar_factory','Tighten the spring # اربط السوستة',prop='pipe',count=4,ring=8,verb='Tighten # اربط')],
 1300,'price:1','Every farmer on this road got his money. # كل فلاح على السكة دي رجعت فلوسه',giftA='hearts:neighbour',giftB='hearts:buyer'),
M('d_train',3,28,'The 5:15 # قطر خمسة وربع',[
 st('talk','farm','Miss Nagat has a suitcase and a secret # ميس نجاة معاها شنطة وسر',who=NAG,say="I was accepted. The big college, for a whole year! The train leaves the halt at five fifteen, and Karim's microbus is on fire again. A small fire.|If I miss it I will take it as a sign. Please don't let me have a sign. # اتقبلت، الكلية الكبيرة، سنة كاملة! القطر من المحطة خمسة وربع، وميكروباص كريم مولّع تاني، حريقة صغيرة|لو فاتني هعتبرها علامة، أبوس إيدك ما تخلينيش أشوف علامة"),
 st('drive','station','Beat the train # اسبق القطر',pace=7,extra=75,back=1,fail='The barrier came down. But this train is always late. You can still make it. # المزلقان قفل، بس القطر ده عمره ما جه في معاده، لسه تلحق'),
 st('talk','station','Say goodbye # ودّعها',who=NAG,say="We made it! It is even late! I was so nervous I packed Mister Sabry's hat.|Read to the children on Thursdays. Start with the one about the donkey. They know it by heart, they will help you. # لحقنا! وطلع متأخر كمان! من التوتر حطيت طاقية أستاذ صبري في الشنطة|اقرا للعيال كل خميس، ابدأ بحكاية الحمار، حافظينها وهيساعدوك")],
 600,'prop:flag;hearts:shopkeeper','She sends a postcard every week. # بتبعت كارت كل أسبوع'),
M('d_pigeons',4,31,'The pigeons of the hamlet # حمام العزبة',[
 st('drive','ezba','Drive to the pigeon hamlet # روح عزبة الحمام'),
 st('talk','ezba','Talk to the old keeper # كلّم الغاوي',who=('c',('Am Bayoumi','عم بيومي')),say="Somebody opened the tower door, and all my pigeons are out drinking tea with the neighbours'.|I am Bayoumi. I know each one by name. Bring the seed sacks, and leave the whistling to me. # حد فتح باب البرج، وكل حمامي راح يشرب شاي عند الجيران|أنا بيومي، عارفهم بالاسم واحد واحد، هات إنت شكاير الحَب، والتصفير عليا"),
 st('find','ezba','Put out seed in four places # حط الحَب في أربع حتت',prop='sack',count=4,ring=14,verb='Open the sack # افتح الشكارة'),
 st('work','ezba','Close the tower doors # اقفل أبواب البرج',prop='site',count=3,ring=12,verb='Close a door # اقفل باب'),
 st('talk','ezba','Count them with Bayoumi # عدّهم مع بيومي',who=('c',('Am Bayoumi','عم بيومي')),say="Forty-one, forty-two... forty-three? I had forty-two!|One of them fell in love over there. So. We are a bigger family. That one is yours to name. # واحد وأربعين، اتنين وأربعين... تلاتة وأربعين؟ دول كانوا اتنين وأربعين!|واحدة حبّت هناك وجابته معاها، يبقى العيلة كبرت، سمّي إنت الجديد")],
 900,'good:eggs:20;price:1','Bayoumi praises you from every roof. # بيومي بيشكر فيك من فوق كل سطح'),
M('d_tree',4,34,'A name on the sycamore # اسم على الجميزة',[
 st('talk','farm','The last letter has no name on it # آخر جواب من غير اسم',who=HAS,say="I read this one alone. Forgive me. It only says: 'Under the big tree, where I waited.'|I know the tree. The whole village drinks tea under it. I did not know she ever waited for anyone. # الجواب ده قريته لوحدي، سامحني، مكتوب فيه بس: «تحت الشجرة الكبيرة، مطرح ما استنيت»|أنا عارف الشجرة، البلد كلها بتشرب شاي تحتها، بس ما كنتش أعرف إنها استنت حد"),
 st('drive','bridge_cafe','Drive to the café under the sycamore # روح القهوة اللي تحت الجميزة'),
 st('find','bridge_cafe','Search around the old tree # دوّر حوالين الشجرة',prop='board',count=3,ring=10,verb='Read the carving # اقرا المحفور'),
 st('work','bridge_cafe','Dig at the roots # احفر عند الجدور',prop='chest',count=4,ring=12,verb='Dig # احفر'),
 st('talk','bridge_cafe','Open it with Am Hassan # افتحها مع عم حسن',who=HAS,say="Another biscuit tin.|'Hassan. I waited until sunset. You came the next day, and brought me a sycamore shoot to say sorry. I never told you I forgave you that same minute.'|...Give me a moment, son. Forty years I walked past this tree. # علبة بسكوت تانية|«يا حسن، استنيتك لحد المغرب، وجيت تاني يوم ومعاك عُقلة جميز تصالحني بيها، وما قلتلكش إني سامحتك في ساعتها»|...سيبني دقيقة يا ابني، أربعين سنة بعدّي على الشجرة دي")],
 0,'prop:palm;price:1','A young tree from that place grows by the house. # شجرة صغيرة من المكان ده بتكبر جنب البيت',xp=60),
M('d_fair',4,37,'Lights out at the fair # المولد ضلم',[
 st('drive','moulid','Go to the fairground # روح ساحة المولد'),
 st('talk','moulid','Karim is up a ladder # كريم طالع على سلم',who=KAR,say="Good evening! I connected one small extra lamp, and now nobody has light. In three villages.|The sugar dolls are melting, the swing boats are dark, and a baby is laughing at me. Help. # مساء الفل! وصّلت لمبة صغيرة زيادة، ودلوقتي ما حدش عنده نور، في تلات بلاد|عروسة المولد بتسيح، والمراجيح ضلمة، وفيه عيّل بيضحك عليا، الحقني"),
 st('find','moulid','Collect the fallen lanterns # لمّ الفوانيس اللي وقعت',prop='lantern',count=4,ring=12,verb='Take the lantern # خد الفانوس'),
 st('work','moulid','Wind the old generator after dark # دوّر المولّد القديم بعد المغرب',when='night',prop='pipe',count=6,ring=8,verb='Wind it! # دوّر!'),
 st('talk','moulid','Look up # بص فوق',who=KAR,say="LIGHT! Listen to them cheer! They are cheering for me!|...Fine. For us. ...FINE. For you. # النور جه! اسمع التصفيق! بيصقفولي!|...طيب، لينا، ...خلاص، ليك إنت")],
 1500,'prop:tent;hearts:buyer','A festival tent stands at your farm. # صوان المولد اتنصب في أرضك'),
M('d_table',4,40,'One long table # ترابيزة واحدة طويلة',[
 st('talk','farm','Am Hassan is counting chairs # عم حسن بيعدّ الكراسي',who=HAS,say="Every letter is done. All of them. I looked in the tin again, and there was thread in it. And under the thread, one line:|'When it is finished, let them eat together. And let the young one sit where I sat.'|Go and call them, my dear. # كل الجوابات خلصت، كلها، بصيت في العلبة تاني لقيت خيط، وتحت الخيط سطر:|«لما تخلصوا، خلوهم ياكلوا سوا، وقعّدوا الصغيّر مطرحي»|روح ناديهم يا حبيبي"),
 st('talk','n_hassan','Invite Hajj Mahmoud # اعزم الحاج محمود',who=MAH,say="Is there feteer? ...With honey?|Why are you still standing here? Go and invite the others! # فيه فطير؟ ...بعسل؟|واقف ليه لحد دلوقتي؟ روح اعزم الباقي!"),
 st('talk','n_saad','Invite Saad and Fathy # اعزم سعد وفتحي',who=SAD,say="We are bringing the rice, Fathy and I. From both fields, in one pot.|Zaghloula cannot come. She sends milk. # إحنا علينا الرز، أنا وفتحي، من الغيطين في حلة واحدة|زغلولة مش هتقدر تيجي، بعتت لبن"),
 st('talk','ezba','Invite Am Bayoumi # اعزم عم بيومي',who=('c',('Am Bayoumi','عم بيومي')),say="Forty-three pigeons and me? That is forty-four chairs.|...I am joking, my son. Forty-three will sit on the roof. # تلاتة وأربعين حمامة وأنا؟ يبقى أربعة وأربعين كرسي|...بهزر يا ابني، التلاتة وأربعين هيقعدوا على السطح"),
 st('work','farm','Light the lanterns after sunset # ولّع الفوانيس بعد المغرب',when='night',prop='lantern',count=5,ring=14,verb='Light one # ولّع واحد'),
 st('talk','farm','Take your seat # اقعد مطرحك',who=HAS,say="Listen to this noise. Karim is telling the shoe story, Hajj Mahmoud is holding the evidence, and Nagat is on the phone, eating with us from the city.|That empty chair in the middle? It is not empty. It is yours.|The water has its turn, son. So do people. Now it is your turn. # سامع الدوشة؟ كريم بيحكي حكاية الجزمة، والحاج محمود ماسك الدليل، ونجاة على التليفون بتاكل معانا من مصر|الكرسي الفاضي اللي في النص ده؟ مش فاضي، ده بتاعك|المية ليها نوبة يا ابني، والناس كمان، ودلوقتي نوبتك إنت")],
 5000,'price:3;prop:sign','The village is behind you. Every buyer pays 3% more. # البلد كلها في ضهرك، وكل المشترين بيزودوك 3%',xp=150)]
delta_ch=[C("Three Biscuit Tins # تلات علب بسكوت","Your grandmother left letters in a biscuit tin. Each one is a small thing she wanted to do for somebody here. # ستك سابت جوابات في علبة بسكوت، كل واحد فيهم حاجة صغيرة كان نفسها تعملها لحد من البلد"),
 C("The Whole Village # أهل البلد","One canal, four farms, one microbus. Nobody here has secrets, only versions. # ترعة واحدة، وأربع غيطان، وميكروباص واحد، وما حدش عنده أسرار، كل واحد عنده رواية"),
 C("Water and Night # المية والليل","The river is kind by day. At night it asks who is awake. # النيل بالنهار طيب، وبالليل بيسأل مين صاحي"),
 C("Trains, Fish and Spring # قطر وسمك وربيع","The road along the canal goes further than you thought, and people wait for you at the end of it. # سكة الترعة أطول مما كنت فاكر، وفي آخرها ناس مستنياك"),
 C("The Last Letters # آخر الجوابات","Only a few letters are left in the tin. She kept the hardest for the end. # فاضل كام جواب في العلبة، وسابت الصعب للآخر")]
delta_sec=[S('delta_sakia',"The old water wheel still turns! You learned its trick: your fields dry a fifth slower. # الساقية القديمة لسه بتلف! واتعلمت سرّها: غيطانك بتنشف أبطأ بالخُمس",'skill:slowdry'),
 S('delta_sunk_boat',"A sunken boat, and a chest full of old coins: +4,000 EGP. The crabs were not happy. # مركب غرقانة وصندوق عملات قديمة: +4,000 جنيه، والكابوريا زعلت",'',4000),
 S('delta_grandma_tree',"Her name in the bark, and a small heart beside it. Someone oiled this bench every year. # اسمها محفور على الشجرة وجنبه قلب صغير، وحد كان بيدهن الدكة دي كل سنة",'prop:bench;hearts:neighbour'),
 S('delta_kiln_cat',"Four kittens in the cold kiln. Two hens followed you home, do not ask. # أربع قطط في القمينة الباردة، وفرختين مشيوا وراك للبيت، ما تسألش",'animal:chicken;animal:chicken'),
 S('delta_lock_key',"The lock keeper's lost key! He opens the gate for you a day earlier now. # مفتاح الهويس الضايع! وصاحبه بقى يفتحلك البوابة بدري بيوم",'skill:earlyturn')]
save('delta.json','nile_delta',delta_ch,delta,delta_sec)
kinds={}
for f in(najd,delta):
    for m in f:
        for s in m['steps']: kinds[s['kind']]=kinds.get(s['kind'],0)+1
print(len(najd),len(delta),kinds)

# ---------------- projects
def P(id,kind,name,near,radius,regions,*stages):
    e,a=two(name); out=[]
    for prop,price,level,value,n,g in stages:
        ne,na=two(n); ge,ga=two(g); out.append(dict(prop=prop,price=price,level=level,value=value,nameEn=ne,nameAr=na,gainEn=ge,gainAr=ga))
    d=dict(id=id,kind=kind,nameEn=e,nameAr=a,near=near,radius=radius,stages=out)
    if regions: d['regions']=[regions]
    return d
up=lambda n:"every buyer pays %d%% more # كل المشترين يدفعون %d%% زيادة"%(n,n)
pr=[P('house','house','Farmhouse # بيت المزرعة','farm',11,None,
  ('house0',2500,2,0,'Roof and door # السقف والباب','a home with a lamp: sleep from 17:00 # بيت بفانوس: تنام من 17:00'),
  ('house1',15000,5,.02,'Guest majlis # مجلس الضيوف',up(2)),('house2',45000,9,.02,'New wing # جناح جديد',up(2)),
  ('house3',95000,13,.03,'Upper floor # الدور العلوي',up(3)),('house4',180000,17,.05,'Wind tower and court # برج الهواء والحوش',up(5))),
 P('shed','shed','Packing shed # مشغل التعبئة','farm',7,None,
  ('shed1',9000,4,0,'Pallets # طبليات','greenhouse vegetables take half the truck space # خضار البيوت المحمية ياخذ نص مساحة الشاحنة'),
  ('shed2',38000,9,0,'Cold room # غرفة تبريد','the co-op lorry buys up to 1,200 kg every evening at 85% # شاحنة الجمعية تشتري كل مساء حتى 1,200 كجم بسعر 85%')),
 P('flower','flower','Flower house # بيت الورد','farm',11,None,
  ('flower1',24000,8,11,'First bay # الجناح الأول','11 kg of flowers every morning # 11 كجم زهور كل صباح'),('flower2',42000,11,14,'Second bay # الجناح الثاني','+14 kg of flowers every morning # +14 كجم زهور كل صباح'),('flower3',64000,14,18,'Third bay # الجناح الثالث','+18 kg of flowers every morning # +18 كجم زهور كل صباح'))]
for reg,near,cid in(('najd',('n_abufahd','n_alotaibi','town'),'n'),('nile_delta',('n_hassan','n_saad','village'),'d')):
    one="every buyer pays 1% more # كل المشترين يدفعون 1% زيادة"; two2="every buyer pays 2% more # كل المشترين يدفعون 2% زيادة"
    pr+=[P(cid+'_well','village','Village well # بئر القرية',near[0],4,reg,('v_well',18000,6,.01,'Clean water for all # ماء نظيف للكل',one)),
     P(cid+'_garden','village','School garden # حديقة المدرسة',near[1],9,reg,('v_garden',34000,8,.01,'Beds and a classroom # أحواض وفصل',one)),
     P(cid+'_lights','village','Street lights # إنارة الطريق',near[0],9,reg,('v_lights',48000,10,.01,'Solar lamps # أعمدة شمسية',one)),
     P(cid+'_pitch','village','Football pitch # ملعب كرة',near[2],11,reg,('v_pitch',60000,12,.01,'Grass and goals # عشب ومرميان',one)),
     P(cid+'_clinic','village','Clinic # عيادة',near[2],8,reg,('v_clinic',120000,15,.02,'A doctor every day # طبيب كل يوم',two2))]
for _p in pr:   # careers that sleep (Tests/Headless/CareerTests.cs): about 300,000 in 60 days on Najd, 220,000 in the Delta
    for _s in _p['stages']: _s['price']=int(round(_s['price']*(1 if _s['price']<12000 else .7 if _s['price']<30000 else .55)/500.)*500)
json.dump(dict(notes="Farm projects (FarmProjects.cs): paid in stages, a building site until the next morning. kind house / village: value = share added to every price; flower: value = kg per morning; shed: stage 1 pallets, stage 2 co-op lorry.",flowerNajd='rose',flowerDelta='jasmine',lorryKg=1200,lorryShare=.85,deltaPrice=.6,projects=pr),open(R+'projects.json','w'),ensure_ascii=False,indent=1)
json.dump(dict(notes="Flower house goods and the Delta's winter and spring crops.",goods=[
 dict(id='rose',nameEn='Roses',nameAr='ورد',unitEn='kg',unitAr='كجم',price=70,weight=1),dict(id='jasmine',nameEn='Jasmine',nameAr='ياسمين',unitEn='kg',unitAr='كيلو',price=70,weight=1),
 dict(id='ful',nameEn='Broad beans',nameAr='فول',unitEn='kg',unitAr='كيلو',price=11,weight=1),dict(id='garlic',nameEn='Garlic',nameAr='توم',unitEn='kg',unitAr='كيلو',price=14,weight=1),dict(id='okra',nameEn='Okra',nameAr='بامية',unitEn='kg',unitAr='كيلو',price=16,weight=1)],
 fieldCrops=[dict(id='ful',nameEn='Broad beans',nameAr='فول بلدي',seedPrice=110,seasons=['autumn','winter'],growSeconds=170,yieldKg=70,r=.42,g=.62,b=.34,regions=['nile_delta'],model='cucumber'),
 dict(id='garlic',nameEn='Garlic',nameAr='توم بلدي',seedPrice=150,seasons=['winter'],growSeconds=190,yieldKg=70,r=.88,g=.86,b=.8,regions=['nile_delta'],model='onion'),
 dict(id='okra',nameEn='Okra',nameAr='بامية',seedPrice=140,seasons=['spring','summer'],growSeconds=150,yieldKg=55,r=.36,g=.6,b=.22,regions=['nile_delta'],model='corn')],cropMeta=[dict(id='ful',family='legume'),dict(id='garlic',family='allium'),dict(id='okra',family='fiber')]),open(R+'Economy/97_projects.json','w'),ensure_ascii=False,indent=1)
ms=[('eg_ful','plant_ful',1,350,'Beans for the winter # فول الشتا','Plant broad beans in autumn or winter. They feed the soil too. # ازرع فول في الخريف أو الشتا، وهو كمان بيقوّي الأرض'),
 ('eg_ful_harvest','harvest_ful',30,700,'Breakfast for the village # فطار البلد','Harvest 30 kg of broad beans. Umm Karim has the pots ready. # احصد 30 كيلو فول، وأم كريم مجهزة القِدَر'),
 ('eg_okra','plant_okra',1,350,'Spring okra # بامية الربيع','Plant okra in spring, when the berseem is done. # ازرع بامية في الربيع بعد ما البرسيم يخلص'),
 ('eg_okra_harvest','harvest_okra',25,700,'Pick it young # اقطفها صغيرة','Harvest 25 kg of okra. # احصد 25 كيلو بامية')]
json.dump(dict(missions=[dict(id=i,type=t,target=n,reward=r,regions=['nile_delta'],titleEn=two(a)[0],titleAr=two(a)[1],descEn=two(b)[0],descAr=two(b)[1]) for i,t,n,r,a,b in ms]),open(R+'Missions/99z_delta_seasons.json','w'),ensure_ascii=False,indent=1)
loc="""Projects # المشاريع
Project finished # المشروع مكتمل
The builders are still at work - ready tomorrow # العمال ما زالوا يشتغلون - يجهز بكرة
Your farm level is too low # مستوى مزرعتك أقل من المطلوب
the builders have started - ready tomorrow morning # بدأ العمال - يجهز صباح الغد
Finished # اكتمل
{0} is ripe - {1} # {0} استوى - {1}
{0} greenhouse beds are ripe # {0} أحواض في البيت المحمي استوت
The flowers are open - pick them # الزهور تفتحت - اقطفها
{0}: {1} {2} short # {0}: ينقصك {1} {2}
You can pay for: {0} # تقدر تدفع ثمن: {0}
{0} kg wait in the store - drive to the market # {0} كجم في المخزن - امش للسوق
New contracts on the board # عقود جديدة على اللوحة
Look around: something may have grown wild near the farm # تمشّى حول المزرعة: ممكن شي نبت لحاله
Visit a neighbour # زر جارك
Tune the greenhouse # اضبط البيت المحمي
[E] Pick the flowers ({0} kg) # [E] اقطف الزهور ({0} كجم)
The next flowers open at dawn # الزهور القادمة تتفتح مع الفجر
Give # أعط
You still need # ما زلت تحتاج
Too late - try once more # تأخرت - حاول مرة ثانية
Story complete # اكتملت القصة
[Enter] Continue # [Enter] متابعة
Up / Down: choose   [Enter] Decide # فوق / تحت: اختر   [Enter] قرر
after 18:00 # بعد 18:00
Lead it home to the pen # خذه إلى الحظيرة
STORY # القصة
m # م
Evening summary # ملخص المساء
The driver sold {0} kg today for {1} SAR # السائق باع اليوم {0} كجم بـ {1} ريال
The co-op lorry took {0} kg of vegetables for {1} SAR # شاحنة الجمعية أخذت {0} كجم خضار بـ {1} ريال"""
json.dump(dict(entries=[dict(en=two(l)[0],ar=two(l)[1]) for l in loc.split('\n')]),open(R+'Loc/9c_story.json','w'),ensure_ascii=False,indent=1)
import os,hashlib
def meta(p,folder=False):
    if os.path.exists(p+'.meta') and open(p+'.meta').read().count('guid: ')and len(open(p+'.meta').read())>50: return
    g=hashlib.md5(p.encode()).hexdigest()
    ext="folderAsset: yes\nDefaultImporter:" if folder else "MonoImporter:" if p.endswith('.cs') else "TextScriptImporter:"
    open(p+'.meta','w').write("fileFormatVersion: 2\nguid: %s\n%s\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"%(g,ext))
meta(R+'Story',True)
for f in['Story/najd.json','Story/delta.json','projects.json','Economy/97_projects.json','Missions/99z_delta_seasons.json','Loc/9c_story.json']: meta(R+f)
for f in['FarmProps','FarmProjects','StoryManager']: meta('Assets/Scripts/Farming/'+f+'.cs')
