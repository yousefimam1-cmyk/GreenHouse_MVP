# Story, Faz'a and Loc JSON were edited by hand after this was generated: they are the truth now. Use this only for projects.json, or port the edits first.
exec(open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'story_base.py')).read().split("save('najd.json'")[0])
_src=open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'story_base.py')).read()
for _l in _src.split('\n'):
    if _l.startswith(("HAS=(","MAH=(")): exec(_l)
def L(*a): x=[two(q) for q in a]; return [q[0] for q in x],[q[1] for q in x]
def G(id,name,model,*lines):
    e,a=two(name); le,la=L(*lines); return dict(id=id,nameEn=e,nameAr=a,model=model,linesEn=le,linesAr=la)
MC,MA,FB,FD='character-male-c','character-male-a','character-female-b','character-female-d'
faza=dict(notes="Faz'a / shared work (FazaManager.cs). The Egyptian title still needs a native check.",foodPerGuest=40,everyDays=4,favourDays=5,maps=[
 dict(region='najd',titleEn="Faz'a",titleAr='الفزعة',guests=[
  G('nasser','Abu Nasser # أبو ناصر',MC,"My back is older than this field. # ظهري أكبر من هالحقل","Your grandfather was slower. But he sang. # جدك كان أبطأ، بس كان يغني","Who planted this row? A snake? # مين خط هالسطر؟ حية؟"),
  G('otaibi','Al-Otaibi # العتيبي',MA,"I left three kids at home. This is my holiday. # خليت ثلاث عيال بالبيت، هذي إجازتي","Race you to the end of the row! # سباق لآخر السطر!","If I sit down, do not let me sleep. # إذا قعدت لا تخليني أنام"),
  G('umfahd','Umm Fahd # أم فهد',FD,"You call this a basket? # تسمي هذي سلة؟","I raised four boys. Weeds are easy. # ربيت أربع عيال، الحشيش سهل","Drink water. That was not a question. # اشرب مويه، مو سؤال"),
  G('faisal','Faisal # فيصل',MA,"In theory this is clay. In practice it is in my shoe. # نظرياً هذا طين، عملياً هو بنعالي","I am taking a break from my break. # آخذ راحة من الراحة","Did you see that? I lifted TWO. # شفت؟ شلت ثنتين!"),
  G('hissah','Hissah # حصة',FB,"I normally treat cows. You are doing fine. # أنا أعالج بقر، وأنت وضعك ممتاز","Fresh air, free of charge. # هوا نقي وببلاش","Somebody tell Faisal that is a shovel. # أحد يقول لفيصل هذي مسحاة"),
  G('harbi','Al-Harbi # الحربي',MC,"Shall I sing? ...I will sing. # أغني لكم؟ ...بغني","This is how we did it before phones. # كذا كنا نسوي قبل الجوالات","My best work is lunch. # أحسن شغلي الغدا")]),
 dict(region='nile_delta',titleEn='Shared work',titleAr='المزاملة',guests=[
  G('mahmoud','Hajj Mahmoud # الحاج محمود',MC,"Seventy years, and still faster than Karim. # سبعين سنة ولسه أسرع من كريم","Straight rows, straight life. # خط عدل، حياة عدلة","Who brought the feteer? Nobody? I am going home. # مين جاب الفطير؟ محدش؟ أنا مروّح"),
  G('saad','Saad # سعد',MA,"Zaghloula says hello. # زغلولة بتسلم عليكم","Easy on the green ones, they are shy. # بالراحة على الخضرا، دي بتتكسف","My rice is jealous of your field. # رزي غيران من غيطك"),
  G('fathy','Fathy # فتحي',MC,"... # ...","Good soil. # أرض كويسة","I counted. One hundred and four. # عدّيت، مية وأربعة"),
  G('umkarim','Umm Karim # أم كريم',FD,"Karim! That is not how I taught you! # يا كريم! ما علمتكش كده!","Eat first, then argue. # كل الأول وبعدين اتخانق","Whoever finishes last washes the plates. # اللي يخلص آخر واحد يغسل المواعين"),
  G('karim','Karim # كريم',MA,"I can drive the harvest. In second gear. # أنا أنقل المحصول، على التاني","Smile! ...The phone died. # ابتسموا! ...التليفون فصل","I did not break it. It was like that. # مش أنا اللي كسرتها، كانت كده"),
  G('nagat','Miss Nagat # ميس نجاة',FB,"Today's lesson: bending your knees. # درس النهارده: اتني ركبتك","Three rows. Who can divide them fairly? # تلات خطوط، مين يقسمهم بالعدل؟","Karim, spit out the gum. # كريم، ارمي اللبانة")])])
json.dump(faza,open(R+'faza.json','w'),ensure_ascii=False,indent=1)

nf=[M('nf_well',0,1,"A neighbour's bucket # دلو الجار",[
  st('talk','n_abufahd','Someone from the faz\'a needs you now # واحد من أهل الفزعة يحتاجك الحين',who=NAS,say="You came! I dropped my phone in the trough. And my glasses. And then the bucket. # جيت! طاح جوالي بالحوض، وبعده نظارتي، وبعده الدلو"),
  st('find','n_abufahd','Find what he dropped # لق اللي طاح منه',prop='cloth',count=3,ring=8,verb='Fish it out # طلّعه'),
  st('talk','n_abufahd','Give everything back # رجّع له أغراضه',who=NAS,say="The phone still rings! It is my wife. Let it ring. We are even now, my friend. # الجوال للحين يرن! أم ناصر، خله يرن، كذا متساوين يا صاحبي")],0,'hearts:neighbour'),
 M('nf_roof',0,1,'Hold this end # امسك من عندك',[
  st('talk','n_alotaibi','Al-Otaibi is lifting a roof alone # العتيبي يرفع سقف لحاله',who=OTA,say="Perfect timing! I have been holding this beam since... what day is it? # جيت بوقتك! ماسك هالجذع من... وش اليوم؟"),
  st('work','n_alotaibi','Lift the roof with him # ارفع السقف معه',prop='site',count=5,ring=10,verb='Push up! # ارفع!'),
  st('talk','n_alotaibi','Step back and look # ارجع خطوة وشوف',who=OTA,say="Straight! ...Straight enough. The goats have no complaints. # عدل! ...يعني، العنز ما اشتكت")],0,'hearts:neighbour'),
 M('nf_sand',0,1,'Stuck again # غرّزنا مرة ثانية',[
  st('talk','n_alharbi','Al-Harbi is singing beside his car # الحربي يغني جنب سيارته',who=HAR,say="I sing when I am in trouble. You have heard me sing a lot. # أنا أغني إذا تورطت، وأنت سمعتني أغني واجد"),
  st('work','n_alharbi','Dig him out # طلّع سيارته',prop='car',count=5,ring=10,verb='Dig # احفر'),
  st('drive','farm','Drive ahead of him to the good road # امش قدامه للطريق الزين',pace=5,extra=80,fail='He took the short cut again. Go back for him. # أخذ المختصر مرة ثانية، ارجع له'),
  st('talk','farm','Say goodbye # ودّعه',who=HAR,say="Next time I will sing at YOUR wedding. That is a promise, not a threat. # المرة الجاية أغني بعرسك، وعد مو تهديد")],0,'hearts:buyer'),
 M('nf_medicine',0,1,'Before the fever # قبل الحرارة',[
  st('talk','n_abufahd',"Umm Fahd's grandson has a fever # ولد بنت أم فهد حرارته مرتفعة",who=UMF,say="He is hot as a stove. The pharmacy in town has it ready. I would go, but he only sleeps if I hold his ear. # حار مثل التنور، والدوا جاهز بصيدلية البلدة، كنت بروح بس ما ينام إلا وأنا ماسكة أذنه"),
  st('drive','town','Fetch the medicine # جب الدوا'),
  st('work','town','Pick it up # خذ الدوا',prop='crates',count=1,ring=8,verb='Take the bag # خذ الكيس'),
  st('drive','n_abufahd','Hurry back # ارجع بسرعة',pace=6,extra=90,back=2,fail='You brought cough sweets. Umm Fahd looks at you for a long time. # جبت حلاوة كحة، أم فهد طالعتك مطوّل'),
  st('talk','n_abufahd','Knock softly # دق الباب بشويش',who=UMF,say="...Shh. He sleeps. Half the village owes you, and all of my heart. # ...اش، نام، نص القرية مديونة لك، وقلبي كله")],0,'hearts:shopkeeper;hearts:neighbour')]
df=[M('df_ring',0,1,'The ring in the clover # الدبلة في البرسيم',[
  st('talk','n_saad','Saad needs you, quickly and quietly # سعد عايزك بسرعة ومن غير صوت',who=SAD,say="I lost my wedding ring in the clover. My wife does not know. Zaghloula does. She is smiling. # دبلتي وقعت في البرسيم، ومراتي ما تعرفش، زغلولة عارفة، وبتضحك"),
  st('find','n_saad','Search the clover # دوّر في البرسيم',prop='tracks',count=3,ring=10,verb='Look here # بص هنا'),
  st('talk','n_saad','Hand it over # اديهاله',who=SAD,say="You found it! ...My wife is standing behind me, isn't she. I love you, Umm Ahmed! # لقيتها! ...مراتي واقفة ورايا، صح؟ بحبك يا أم أحمد!")],0,'hearts:neighbour'),
 M('df_mill',0,1,'Sacks before the rain # الشكاير قبل المطر',[
  st('talk','ricemill','Fathy is looking at the clouds # فتحي بيبص على السحاب',who=FAT,say="Rain. Ten minutes. Six sacks. # مطر، عشر دقايق، ست شكاير"),
  st('work','ricemill','Carry the sacks inside # دخّل الشكاير',prop='sack',count=6,ring=8,verb='Carry a sack # شيل شكارة'),
  st('talk','ricemill','Sit with Fathy while it rains # اقعد مع فتحي لحد ما المطر يقف',who=FAT,say="...|You know what I like about you? You do not fill the silence. # ...|عارف إيه اللي بحبه فيك؟ إنك ما بتملاش السكوت")],0,'hearts:neighbour'),
 M('df_bus',0,1,'Push! # زُق!',[
  st('talk','village','Karim, the microbus, again # كريم والميكروباص، تاني',who=KAR,say="It is not broken. It is resting. Push from the back, and do not listen to the noise. # مش عطلان، ده بيريّح، زُق من ورا وما تسمعش الصوت"),
  st('work','village','Push the microbus # زُق الميكروباص',prop='car',count=6,ring=10,verb='Push! # زُق!'),
  st('drive','dealer','Show him the way to the workshop # وصّله للورشة',pace=5,extra=90,fail='He stopped for tea. Start again. # وقف يشرب شاي، من الأول'),
  st('talk','dealer','Say goodbye to the microbus # سلّم على الميكروباص',who=KAR,say="The mechanic cried when he saw it. With joy. I think. # الميكانيكي عيّط لما شافه، من الفرحة، غالباً")],0,'hearts:buyer'),
 M('df_exam',0,1,'The exam papers # ورق الامتحان',[
  st('talk','village','Miss Nagat has lost a stack of papers # ميس نجاة ضاع منها رزمة ورق',who=NAG,say="The wind took the exam papers. All of them. The children are helping to search, and that worries me most. # الهوا طيّر ورق الامتحان كله، والعيال بيدوّروا معايا، وده أكتر حاجة قلقاني"),
  st('find','village','Collect the papers # لمّ الورق',prop='board',count=4,ring=10,verb='Pick up the paper # خد الورقة'),
  st('talk','village','Count them together # عدّوهم سوا',who=NAG,say="All there. On this one somebody already wrote the answers. Wrong ones. In your handwriting. # كله موجود، الورقة دي حد كاتب فيها الإجابات، غلط، وبخطك إنت")],0,'hearts:shopkeeper')]

def give(place,text,who,good=None,amount=0,money=0,say=None,**k):
    d=st('give',place,text,who=who,**k)
    if good: d['good']=good; d['amount']=amount
    if money: d['money']=money
    if say: d['sayEn'],d['sayAr']=two(say)
    return d
nc=[M('nc_fort',0,41,'The fort wakes up # القلعة تصحى',[
  st('talk','old_village','Abu Mishal has a plan and a drawing # أبو مشعل عنده خطة ورسمة',who=MIS,say="See that wall? Boys used to jump from it. Now it jumps by itself, one stone a week. We rebuild it. Three parts, no hurry, no excuses. # تشوف الجدار؟ كنا نقمز من فوقه، والحين هو يقمز لحاله، كل أسبوع حصاة، نرجّعه، ثلاث مراحل، بلا عجلة وبلا أعذار"),
  st('drive','quarry','Fetch stone from the quarry # جب حصى من المحجر'),
  st('work','quarry','Load the stone # حمّل الحصى',prop='rocks',count=6,ring=10,verb='Lift # شل'),
  give('old_village','Feed the builders: 60 kg from the greenhouse # أطعم العمال: 60 كجم من البيت المحمي',MIS,'crops',60,say="Stone work makes hungry men. They asked if you cook, too. # شغل الحصى يجوّع، يسألون إذا تطبخ بعد",rest=2),
  st('work','old_village','Raise the wall with the village # ارفع الجدار مع أهل القرية',prop='site',count=8,ring=12,verb='Set a stone # حط حصاة',rest=2),
  st('talk','old_village','Light on the wall, everyone is there # النور على الجدار والكل موجود',who=MIS,when='night',say="They told us it would fall in our lifetime. Look, it will outlive the lot of us.|Come, jump. ...I am joking. My knees. # قالوا بيطيح بحياتنا، طالع، بيعيش أكثر منا كلنا|تعال نقمز، ...أمزح، ركبي")],6000,'price:1'),
 M('nc_wedding',0,41,'Feed a wedding # عشا العرس',[
  st('talk','n_alharbi','Al-Harbi has news, and no sleep # الحربي عنده خبر وما نام',who=HAR,say="My daughter is getting married! Two hundred guests, and I promised everything from OUR road. Nothing from a shop. My mouth is faster than my farm. # بنتي بتتزوج! ميتين ضيف، ووعدتهم كل شي من طريقنا، ولا شي من محل، لساني أسرع من مزرعتي"),
  give('n_alharbi','Bring 150 kg of vegetables # جب 150 كجم خضار',HAR,'crops',150,say="Green mountains! My kitchen has disappeared. # جبال خضرا! اختفى المطبخ",rest=1),
  give('n_alharbi','Bring 40 eggs # جب 40 بيضة',HAR,'eggs',40,say="Not one broken! You drive better than you dance. # ولا وحدة مكسورة! سواقتك أحسن من رقصك",rest=2),
  st('find','n_alharbi','Hang the lights # علّق الأنوار',prop='lantern',count=5,ring=12,verb='Hang one # علّق وحدة',rest=2),
  st('talk','n_alharbi','The wedding night # ليلة العرس',who=HAR,when='night',say="Tonight I sang, and nobody left. NOBODY!|This table came from four farms and one stubborn neighbour. Eat, eat. # غنيت الليلة وما أحد طلع، ولا أحد!|هالسفرة من أربع مزارع وجار عنيد، كل، كل")],6500,'price:1;prop:lantern'),
 M('nc_export',0,41,'The first shipload # أول شحنة',[
  st('talk','port','A buyer is waiting at the dry port # مشتري ينتظر بالميناء الجاف',who=('b',('Ms. Layan','الأستاذة ليان')),say="They want something with a name and a place. Not 'mixed vegetables'. A place. I said I know one. Please do not make me a liar. # يبون شي له اسم ومكان، مو «خضار مشكلة»، مكان، قلت لهم أعرف واحد، تكفى لا تطلعني كذابة"),
  st('work','farm','Paint your sign on the boxes # ارسم علامتك على الصناديق',prop='crates',count=6,ring=10,verb='Paint a box # ارسم على صندوق',rest=1),
  give('port','Bring 250 kg of vegetables # جب 250 كجم خضار',('b',('Ms. Layan','الأستاذة ليان')),'crops',250,say="I opened one box to check. Then I ate it. The box says 249 now. # فتحت صندوق أفحصه، وأكلته، صاروا 249",rest=2),
  st('drive','port','The ship leaves tonight: bring the papers # السفينة تمشي الليلة: ودّ الأوراق',pace=7,extra=120,rest=2,back=1,fail='Wrong stamp. There is always a wrong stamp. # الختم غلط، دايم فيه ختم غلط'),
  st('talk','port','Watch it go # شوفها وهي تمشي',who=('b',('Ms. Layan','الأستاذة ليان')),say="In nine days someone far away opens that box and reads the name of your road. Out loud. Wrongly, but out loud. # بعد تسعة أيام أحد بعيد بيفتح الصندوق ويقرا اسم طريقكم بصوت عالي، غلط، بس بصوت عالي")],8000,'price:1'),
 M('nc_race',0,41,'The small jockey # الفارس الصغير',[
  st('talk','camel_market','Mishari found a horse for Little Noura # مشاري لقى فرس لنورة',who=('a',('Mishari','مشاري')),say="Noura wants to ride in the children's race. She is brave. The horse is not. The horse is afraid of buckets. # نورة تبي تدخل سباق الصغار، هي شجاعة، الفرس لا، الفرس تخاف من الأسطل"),
  st('find','camel_market','Take the buckets out of sight # خبّ الأسطل',prop='crates',count=4,ring=12,verb='Hide it # خبّه'),
  st('work','n_alotaibi','Build a practice track # سوّ مضمار تدريب',prop='site',count=6,ring=12,verb='Set a pole # ركّب عمود',rest=2),
  give('n_alotaibi','Pay for a sack of training dates: 600 # ادفع قيمة كيس تمر للتدريب: 600',OTA,None,0,600,say="Noura ate half, the horse the other half. Both are faster. # نورة أكلت النص والفرس النص، والثنتين صاروا أسرع",rest=2),
  st('talk','camel_market','Race evening # ليلة السباق',who=('b',('Little Noura','نورة الصغيرة')),when='night',rest=1,say="FOURTH! Out of five!|The fifth one was looking at a bucket. We taught him that. # الرابعة! من خمسة!|الخامس كان يطالع سطل، حنا علمناه")],6000,'hearts:buyer;prop:flag')]
dc=[M('dc_school',0,41,'A second classroom # فصل تاني',[
  st('talk','village','The library is too small already # المكتبة بقت ضيقة',who=HAS,say="Nagat's shelf is full, and the little ones read on the stairs. We build a room. Three steps, no hurry. She hears about it every Thursday on the phone. # رف نجاة اتملا، والصغيرين بيقروا على السلم، هنبني أوضة، تلات خطوات وعلى مهلنا، وبتسمع الأخبار كل خميس في التليفون"),
  st('drive','brick_kiln','Fetch the bricks # هات الطوب'),
  st('work','brick_kiln','Load the bricks # حمّل الطوب',prop='rocks',count=6,ring=10,verb='Lift # شيل'),
  give('village','Feed the builders: 50 kg from the greenhouse # أكّل البنّايين: 50 كيلو من الصوبة',HAS,'crops',50,say="Good food, straight walls. That is the whole science. # أكل كويس، حيطة عدلة، هو ده العلم كله",rest=2),
  st('work','village','Build the wall with everyone # ابني الحيطة مع الكل',prop='site',count=8,ring=12,verb='Lay a brick # رص طوبة',rest=2),
  st('talk','village','Open the door # افتح الباب',who=HAS,when='night',say="Listen. Thirty children, and not one sound. They are reading.|...No. They found the biscuit tin. Run! # اسمع، تلاتين عيّل ومفيش صوت، بيقروا|...لأ، لقوا علبة البسكوت، اجري!")],2500,'price:1'),
 M('dc_boat',0,41,"The rayyes's last boat # آخر مركب للريس",[
  st('talk','ferry','Rayyes Abdo wants to build one more boat # الريس عبده عايز يبني مركب أخيرة',who=('c',('Rayyes Abdo','الريس عبده')),say="My hands remember every plank. My back remembers too, but it complains. Lend me yours for a week. # إيدي فاكرة كل لوح، وضهري كمان فاكر، بس بيشتكي، سلّفني ضهرك أسبوع"),
  st('work','ferry','Set the ribs of the boat # ركّب ضلوع المركب',prop='site',count=6,ring=10,verb='Hold and nail # امسك ودق',rest=1),
  give('ferry','Buy the sailcloth: 400 # اشتري قماش القلع: 400',('c',('Rayyes Abdo','الريس عبده')),None,0,400,say="Good cloth. It smells like wind already. # قماش كويس، ريحته هوا من دلوقتي",rest=2),
  st('work','ferry','Paint her blue # ادهنها أزرق',prop='boat',count=5,ring=10,verb='Paint # ادهن',rest=2),
  st('talk','ferry','Into the water # على المية',who=('c',('Rayyes Abdo','الريس عبده')),when='night',say="She floats! Every one of them floats, and every time I am surprised.|I named her after your grandmother. She also never listened to me. # عامت! كلهم بيعوموا، وكل مرة أستغرب|سميتها على اسم ستك، هي كمان ما كانتش بتسمع كلامي")],2500,'price:1;prop:boat'),
 M('dc_moulid',0,41,'The biggest fair # أكبر مولد',[
  st('talk','moulid','Karim is planning. Everyone is afraid # كريم بيخطط، والكل خايف',who=KAR,say="This year: the biggest fair on the canal! I have a list. It is mostly lights. Do not make that face, an electrician will look at it. # السنة دي أكبر مولد على الترعة! معايا قايمة، أغلبها لمبات، ما تعملش الوش ده، هجيب كهربائي"),
  give('moulid','Bring 120 kg of vegetables for the stalls # هات 120 كيلو خضار للعربيات',KAR,'crops',120,say="The stalls are full, and the stall owners fuller. # العربيات مليانة، وأصحابها أكتر",rest=2),
  st('find','moulid','Hang the coloured lanterns # علّق الفوانيس الملونة',prop='lantern',count=6,ring=14,verb='Hang one # علّق واحد',rest=2),
  st('talk','moulid','The night of the fair # ليلة المولد',who=KAR,when='night',rest=1,say="Look at the swing boats! Look at the children! Look, the lights are STILL on!|...I touched nothing. That is my secret. # بص على المراجيح! بص على العيال! بص، النور لسه شغال!|...ما لمستش حاجة، هو ده السر")],2800,'hearts:buyer;prop:lantern'),
 M('dc_rail',0,41,'A wagon of our own # عربية قطر لينا',[
  st('talk','station','The station master makes an offer # ناظر المحطة عنده عرض',who=('c',('The station master','ناظر المحطة')),say="One empty wagon a month goes to the capital. Empty! It hurts me. Fill it with the name of this village, and it is yours. # عربية فاضية كل شهر بتروح مصر، فاضية! بتوجعني، املوها باسم البلد دي، وهي ليكم"),
  st('work','farm','Mark the boxes # علّم الصناديق',prop='crates',count=6,ring=10,verb='Mark a box # علّم صندوق',rest=1),
  give('station','Bring 200 kg of vegetables # هات 200 كيلو خضار',('c',('The station master','ناظر المحطة')),'crops',200,say="Weighed, stamped, and I stole one cucumber. That is the fee. # اتوزنت واتختمت، وسرقت خيارة، دي العمولة",rest=2),
  st('drive','station','Bring the papers before departure # هات الورق قبل ما يتحرك',pace=7,extra=110,rest=2,fail='The stamp was upside down. He is strict about that. # الختم مقلوب، وهو في دي ما بيهزرش'),
  st('talk','station','Wave # شاور له',who=('c',('The station master','ناظر المحطة')),say="Thirty years I have waved at trains. Today one of them is carrying people I know.|...In boxes. You understand what I mean. # تلاتين سنة بشاور للقطورات، النهارده فيهم ناس أعرفهم|...في صناديق، إنت فاهم قصدي")],3000,'price:1')]
ne=[M('ne_race',0,1,'The ninety-second race # سباق التسعين ثانية',[
  st('talk','camel_market','Enter the truck race around the track # ادخل سباق الوانيتات',who=('a',('Mishari','مشاري')),say="Camels ran this morning. Now it is the farm trucks. To the dealer's sign, and the loser buys the tea. # الإبل خلصت الصبح، والحين دور الوانيتات، لين لوحة المعرض، والخسران عليه الشاي"),
  st('drive','dealer','Reach the sign first # وصل اللوحة أول واحد',pace=9,extra=30,fail='Second place. The tea was very expensive. # الثاني، والشاي طلع غالي'),
  st('talk','dealer','Collect the prize # خذ الجايزة',who=('a',('Mishari','مشاري')),say="You drive like your farm depends on it. Here, the prize. And you owe me a tea anyway. # تسوق كأن مزرعتك عليها، خذ الجايزة، والشاي عليك بكل الأحوال")],400,'')]
de=[M('de_night',0,1,'Water night # ليلة المية',[
  st('talk','field','The turn comes at 20:00: meet the neighbours at your field # النوبة الساعة 8: قابل الجيران عند غيطك',when='night',who=HAS,say="The water is on its way. Four gates, one after the other, and quickly: open one too late and it runs into Fathy's living room. # المية جاية، أربع بوابات ورا بعض وبسرعة: لو اتأخرت في واحدة تدخل صالة فتحي"),
  st('work','field','First gate # البوابة الأولى',when='night',prop='pipe',count=2,ring=10,pace=1.5,extra=45,verb='Open the gate # افتح البوابة',fail='The water was faster. From the first gate again! # المية كانت أسرع، من أول بوابة تاني!'),
  st('work','field','Second gate # البوابة التانية',when='night',prop='pipe',count=2,ring=16,pace=1.5,extra=40,back=2,verb='Open the gate # افتح البوابة',fail='The water was faster. From the first gate again! # المية كانت أسرع، من أول بوابة تاني!'),
  st('work','field','Third gate # البوابة التالتة',when='night',prop='pipe',count=2,ring=22,pace=1.5,extra=40,back=3,verb='Open the gate # افتح البوابة',fail='The water was faster. From the first gate again! # المية كانت أسرع، من أول بوابة تاني!'),
  st('work','field','Last gate # آخر بوابة',when='night',prop='pipe',count=2,ring=28,pace=1.5,extra=40,back=4,verb='Open the gate # افتح البوابة',fail='The water was faster. From the first gate again! # المية كانت أسرع، من أول بوابة تاني!'),
  st('talk','field','Listen to the water # اسمع المية',when='night',who=HAS,say="Hear it? That sound is older than the road, the school and me.|Every field drinks. Go to sleep, my dear. # سامع؟ الصوت ده أقدم من الطريق والمدرسة ومني|كل الغيطان بتشرب، روح نام يا حبيبي")],150,'')]
def add(name,f,c,e):
    p=R+'Story/'+name; d=json.load(open(p)); d['favours'],d['commissions'],d['events']=f,c,e; json.dump(d,open(p,'w'),ensure_ascii=False,indent=1)
body=_src.split("save('najd.json'")[1]
exec("save('najd.json'"+body)
add('najd.json',nf,nc,ne); add('delta.json',df,dc,de)
loc2="""Nobody here knows you well enough yet # ما أحد هنا يعرفك زين للحين
The neighbours are already coming # الجيران جايين خلاص
Call from the fire after 18:00 # ناد من عند النار بعد 18:00
They helped you - help one of them first # ساعدوك - ساعد واحد منهم أول
They have their own work this week - ask again in a few days # عندهم شغلهم هذا الأسبوع - اسأل بعد كم يوم
{0} neighbours are coming tomorrow at 07:00 # {0} من الجيران جايين بكرة الساعة 07:00
[E] Take the coffee tray # [E] خذ صينية القهوة
[E] Call the neighbours for tomorrow # [E] ناد الجيران لبكرة
{0} neighbours can come. No wage: coffee and bread for everyone, {1} {2}. # يقدر يجي {0} من الجيران. بدون أجرة: قهوة وخبز للكل، {1} {2}.
[1] - [4] Choose   [Esc] Not today # [1] - [4] اختر   [Esc] مو اليوم
Raise the building together # نرفع البناء سوا
Clean the ditches and water everything # ننظف السواقي ونسقي كل شي
Shut the farm before the storm # نقفل المزرعة قبل العاصفة
Harvest and sow the fields # نحصد ونزرع الحقول
The neighbours are here! # وصلوا الجيران!
The neighbours come at 07:00 # الجيران يوصلون 07:00
Working together: {0} jobs done # نشتغل سوا: {0} شغلات خلصت
take the coffee tray at the fire # خذ صينية القهوة من عند النار
bring the cups # وزّع الفناجين
The coffee is ready - carry the tray round while it is hot # القهوة جاهزة - وزّعها وهي حارة
Hot coffee for everyone - they work a quarter faster # قهوة حارة للكل - صاروا أسرع بالربع
A bit cold, but nobody says so # باردة شوي، بس ما أحد قال شي
One mat, one meal - sit with them # سفرة وحدة - اقعد معهم
{0} neighbours, {1} jobs, one meal. You owe each of them a favour. # {0} جيران، {1} شغلات، وسفرة وحدة. لكل واحد منهم عندك فزعة.
{0} calls: now they need you # {0} ينادي: الحين هم يحتاجونك
Market day # يوم السوق
Market day tomorrow: {0}, 08:00 - 12:00 # يوم السوق بكرة: {0}، 08:00 - 12:00
Water night tonight at 20:00 - meet at your field # ليلة المية الليلة الساعة 20:00 - موعدنا عند غيطك
Water night tomorrow at 20:00 # ليلة المية بكرة الساعة 20:00
[E] Join the auction # [E] ادخل المزاد
The auction is over for today # المزاد خلص اليوم
Lot {0} of 3: {1} # القطعة {0} من 3: {1}
Highest bid: {0} {1} - {2} # أعلى سعر: {0} {1} - {2}
you # أنت
another buyer # مشتري ثاني
[1] Bid {0}   [2] Let it go   [Esc] Leave # [1] زايد {0}   [2] خلها   [Esc] اطلع
Sold to you for {0} {1} # رسا عليك بـ {0} {1}
Another buyer took it for {0} {1} # أخذها غيرك بـ {0} {1}
The pen is full or the purse is empty # الحظيرة مليانة أو الفلوس ما تكفي
A new season job: {0} # شغلة الموسم: {0}
From up here you see three glints - go and look # من فوق تشوف ثلاث لمعات - رح شوفها"""
p=R+'Loc/9c_story.json'; d=json.load(open(p)); d['entries']+=[dict(en=two(l)[0],ar=two(l)[1]) for l in loc2.split('\n')]; json.dump(d,open(p,'w'),ensure_ascii=False,indent=1)
meta(R+'faza.json')
