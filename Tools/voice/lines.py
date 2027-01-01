"""Every spoken line, one row: category | voice | when | text. Two maps, two dialects; written for speech, not translated.
when: "" always, am 05-12, pm 17-04. `python3 lines.py` writes Assets/Resources/Data/Voices/lines.json (what the game reads)
and jobs_eg.json / jobs_sa.json (what gen.py speaks). STEER respells a word for the engine only; the subtitle keeps the normal spelling."""
import json, os, re, sys
EG = """
greet|elder|am|صباح الخير يا ابني، نورت البلد.
greet|elder||أهلاً يا ابني، تعالى استريح، الشاي على النار.
greet|elder|pm|مساء الخير يا ابني، ربنا يقويك.
greet|man||إزيك يا باشا، عامل إيه النهارده؟
greet|man|am|صباح الفل يا جار، يومك حلو إن شاء الله.
greet|man|pm|مساء الورد، لسه شغال؟ كفاية كده النهارده.
greet|woman||أهلاً يا حبيبي، إنت فين من زمان؟
greet|woman|am|صباح النور، فطرت ولا لسه؟
greet|woman|pm|مساء الخير يا ابني، ما تنساش تتعشى.
greet|youth||إزيك؟ الزرعة بتاعتك بقت حلوة قوي.
greet|youth|am|صباح الخير! هتزرع إيه النهارده؟
greet|youth|pm|مساء الخير، يلا نروح، الدنيا ضلمت.
shop|man||اتفضل يا باشا، كل حاجة موجودة.
shop|man||البذور لسه واصلة النهارده الصبح.
shop|man||خد راحتك، واللي يعجبك شاور عليه.
shop|man||الأسعار النهارده كويسة، ما تفوتهاش.
shop|elder||أهلاً بزبوني الغالي، عايز إيه النهارده؟
shop|elder||المحل محلك يا ابني، اتفضل.
shop|woman||اتفضل، عندي كل اللي نفسك فيه.
shop|woman||قول عايز إيه، وأنا أجيبهولك.
mission|elder||تعالى يا ابني، عايزك في موضوع.
mission|elder||محدش هيعرف يعملها غيرك.
mission|elder||عندي ليك حكاية لازم تسمعها.
mission|man||كويس إنك جيت، محتاج مساعدتك.
mission|man||عندي ليك مشوار صغير، ومش هتندم.
mission|man||اسمعني كويس، الموضوع ده مهم.
mission|woman||الحقني يا ابني، عندي مشكلة.
mission|woman||ربنا بعتك ليا في وقتك.
mission|woman||تعالى، عايزة أقولك على حاجة.
mission|youth||بص، في حاجة غريبة لازم تشوفها.
mission|youth||تعالى بسرعة، عايزك ضروري.
mission|youth||تيجي تساعدني؟ مش هنتأخر.
worker|man||حاضر يا ريس، هبدأ على طول.
worker|man||الشغل ماشي تمام، ما تقلقش.
worker|man||خلصت اللي عليا، في حاجة تانية؟
worker|youth||أنا جاهز، أبدأ منين؟
worker|youth||خلصت يا ريس، تعالى شوف بنفسك.
worker|youth||تعبت شوية، بس الشغل حلو.
rain|elder||المطرة دي خير يا ابني، سيب الزرع يشرب.
rain|man||الدنيا بتمطر، لم الحاجة قبل ما تتبل.
rain|woman||ادخل بسرعة، هتاخد برد.
rain|youth||مطر! الغيط هيبقى كله طين.
heat|elder||الحر صعب النهارده، اسقي الزرع بدري.
heat|man||الجو نار النهارده، اشرب مية كتير.
heat|woman||اقعد في الضل شوية، الشمس حامية.
heat|youth||الدنيا حر قوي، نفسي في عصير قصب.
storm|elder||الهوا شايل تراب، اقفل الصوبة.
storm|man||في عاصفة جاية، ادخل جوه بسرعة.
clear|man||الجو حلو النهارده، يوم شغل بجد.
clear|woman||الشمس طلعت، الحمد لله.
bump|man||حاسب يا عم! بص قدامك!
bump|elder||براحة يا ابني، أنا راجل كبير.
bump|woman||يا لهوي! على مهلك!
bump|youth||إيه ده؟ خلي بالك!
"""
SA = """
greet|elder|am|صباح الخير يا ولدي، حياك الله.
greet|elder||هلا والله، اقعد تقهو، القهوة جاهزة.
greet|elder|pm|مساء الخير يا ولدي، الله يقويك.
greet|man||هلا والله، وش أخبارك اليوم؟
greet|man|am|صباح الخير يا جار، يومك طيب إن شاء الله.
greet|man|pm|مساء الخير، للحين تشتغل؟ ارتح شوي.
greet|woman||هلا يا وليدي، وينك ما تنشاف؟
greet|woman|am|صباح النور، أفطرت وإلا باقي؟
greet|woman|pm|مساء الخير يا وليدي، لا تنسى العشا.
greet|youth||هلا! مزرعتك صايرة حلوة مرة.
greet|youth|am|صباح الخير، وش بتزرع اليوم؟
greet|youth|pm|مساء الخير، خلنا نرجع، الدنيا ظلمت.
shop|man||حياك الله، كل اللي تبيه موجود.
shop|man||البذور توها واصلة اليوم.
shop|man||خذ راحتك، وآمر باللي تبي.
shop|man||الأسعار اليوم زينة، لا تفوتك.
shop|elder||هلا بالغالي، وش تبي اليوم؟
shop|elder||المحل محلك يا ولدي، تفضل.
shop|woman||تفضل، عندي كل اللي بخاطرك.
shop|woman||قل لي وش تبي، وأجيبه لك.
mission|elder||تعال يا ولدي، أبيك بموضوع.
mission|elder||ما يقدر عليها إلا أنت.
mission|elder||عندي لك سالفة لازم تسمعها.
mission|man||زين إنك جيت، محتاج فزعتك.
mission|man||عندي لك مشوار قصير، وما تندم.
mission|man||اسمعني زين، الموضوع مهم.
mission|woman||الحق علي يا وليدي، عندي مشكلة.
mission|woman||الله جابك بوقتك.
mission|woman||تعال، أبي أقول لك شي.
mission|youth||شف، فيه شي غريب لازم تشوفه.
mission|youth||تعال بسرعة، أبيك ضروري.
mission|youth||تجي تساعدني؟ ما نطول.
worker|man||أبشر، ببدأ الحين.
worker|man||الشغل ماشي تمام، لا تشيل هم.
worker|man||خلصت اللي عندي، تامر بشي ثاني؟
worker|youth||أنا جاهز، من وين أبدأ؟
worker|youth||خلصت، تعال شف بنفسك.
worker|youth||تعبت شوي، بس الشغل زين.
rain|elder||هذا مطر خير يا ولدي، خل الزرع يشرب.
rain|man||السما تمطر، لم الأغراض قبل تتبلل.
rain|woman||ادخل بسرعة، لا يجيك برد.
rain|youth||مطر! يا زين ريحة الأرض.
heat|elder||الحر شديد اليوم، اسق زرعك بدري.
heat|man||الجو نار اليوم، اشرب موية واجد.
heat|woman||اقعد بالظل شوي، الشمس حارة.
heat|youth||الجو حر مرة، أبي لبن بارد.
storm|elder||العجاج جاي، سكر البيت المحمي.
storm|man||فيه غبار جاي، ادخل داخل بسرعة.
clear|man||الجو زين اليوم، يوم شغل.
clear|woman||طلعت الشمس، الحمد لله.
bump|man||انتبه يا أخوي! شف قدامك!
bump|elder||شوي شوي يا ولدي، أنا شايب.
bump|woman||يا ويلي! على هونك!
bump|youth||وش ذا؟ انتبه!
"""
EN = """Good morning, my child, the village is brighter with you.
Welcome, my child, come and sit, the tea is on the fire.
Good evening, my child, may God give you strength.
How are you, boss? How is it going today?
Good morning, neighbour, have a lovely day.
Good evening, still working? That's enough for today.
Hello, dear, where have you been?
Good morning, have you had breakfast yet?
Good evening, my child, don't forget your dinner.
Hi! Your crops look really good now.
Good morning! What will you plant today?
Good evening, let's go home, it's getting dark.
Come in, boss, we have everything.
The seeds came in just this morning.
Take your time, and point at what you like.
Prices are good today, don't miss them.
Welcome to my dearest customer, what would you like today?
The shop is yours, my child, come in.
Come in, I have everything you could want.
Tell me what you need and I'll get it for you.
Come here, my child, I need you for something.
Nobody can do it but you.
I have a story you must hear.
Good that you came, I need your help.
I have a small errand for you, you won't regret it.
Listen well, this matters.
Help me, my child, I have a problem.
God sent you just in time.
Come, I want to tell you something.
Look, there is something strange you must see.
Come quickly, I really need you.
Will you help me? It won't take long.
Right away, chief, I'll start now.
Work is going well, don't worry.
I finished my part, anything else?
I'm ready, where do I start?
Finished! Come and see for yourself.
A bit tired, but the work is good.
This rain is a blessing, my child, let the crops drink.
It's raining, gather the things before they get wet.
Come inside, quick, you'll catch a cold.
@rain4
The heat is hard today, water your crops early.
It's burning today, drink plenty of water.
Sit in the shade a little, the sun is hot.
@heat4
The wind is full of dust, close the greenhouse.
A dust storm is coming, get inside, quick.
Lovely weather today, a proper working day.
The sun is out, thank God.
Watch out! Look where you're going!
Easy, my child, I'm an old man.
Oh dear! Slow down!
What was that? Be careful!"""
EN2 = {'eg': {'@rain4': "Rain! The field will be all mud.", '@heat4': "So hot! I'd love a sugar cane juice."},
       'sa': {'@rain4': "Rain! I love the smell of the ground.", '@heat4': "So hot! I want some cold laban."}}
STEER = {
 'eg': {'إزيك': 'اِزَّيَّك', 'النهارده': 'النَّهارْده', 'قوي': 'أَوي', 'بقت': 'بَأِت', 'حلوة': 'حِلوة', 'حلو': 'حِلو', 'جيت': 'جيت', 'مش': 'مِش', 'ليك': 'ليك', 'ليا': 'لِيّا',
        'صغير': 'صُغَيَّر', 'لازم': 'لازِم', 'خلصت': 'خَلَّصْت', 'اللي': 'اللّي', 'عليا': 'عَلَيّا', 'تانية': 'تانْية', 'منين': 'مِنين', 'مية': 'مَيَّة', 'المطرة': 'المَطَرة', 'سيب': 'سيب', 'الزرع': 'الزَّرع', 'يشرب': 'يِشرَب',
        'أقولك': 'أَؤولَّك', 'تعالى': 'تَعالى', 'الجو': 'الجَوّ', 'عايزة': 'عايْزة', 'الزرعة': 'الزَّرعة', 'اتفضل': 'اِتفَضَّل', 'هتندم': 'هَتِندَم', 'نار': 'نار', 'أبدأ': 'أَبدَأ'},
 'sa': {'قصير': 'گِصير'}}
HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '../../Assets/Resources')

YOU = {'eg': dict(e='يا ابني', m='يا باشا', w='يا حبيبي', y='يا صاحبي', k='يا عمو'), 'sa': dict(e='يا ولدي', m='يا أخوي', w='يا وليدي', y='يالغالي', k='يا عم'),
       'en': dict(e='my child', m='brother', w='dear', y='my friend', k='uncle')}
WHO = dict(e='elder', m='man', w='woman', y='youth', k='kid')
def talk(region):
    """The rows of talk.txt, spoken by each voice they name: one line per voice and variant."""
    n = {}
    for l in open(os.path.join(HERE, 'talk.txt'), encoding='utf-8'):
        if l.startswith('#') or not l.strip(): continue
        cat, voices, when, eg, sa, en = l.rstrip('\n').split('|'); n[cat] = n.get(cat, 0) + 1
        for v in voices:
            def fill(t, d): return re.sub('<(.*?)>', r'\1' if v == 'w' else '', t.replace('{y}', YOU[d][v]))
            text = fill(eg if region == 'eg' else sa, region)
            yield dict(id=f'{region}_{cat}{n[cat]}_{WHO[v]}', region=region, cat=cat, voice=WHO[v], when=when, text=text if text[-1] in '؟!' else text + '.', en=fill(en, 'en'))
CLIP = lambda id: os.path.exists(os.path.join(GAME, 'Voices', id + '.ogg'))
def first(region):
    n = {}
    for l, en in zip((EG if region == 'eg' else SA).strip().splitlines(), EN.splitlines()):
        cat, voice, when, text = l.split('|'); k = f'{region}_{cat}_{voice}'; n[k] = n.get(k, 0) + 1
        yield dict(id=f'{k}{n[k]}', region=region, cat=cat, voice=voice, when=when, text=text, en=EN2[region].get(en, en))
def world(region):
    """The roadside lines the world code asks for by id (new_lines_world7.json: id, region, cat, voice, when, ar, en)."""
    for x in json.load(open(os.path.join(HERE, 'new_lines_world7.json'), encoding='utf-8'))['lines']:
        if x['region'] == region:
            t = x['ar']; yield dict(id=x['id'], region=region, cat=x['cat'], voice=x['voice'], when=x['when'], text=t if t[-1] in '؟!' else t + '.', en=x['en'])
def rows(region):
    # retry.json: {id: a second wording, with the vowels the engine needs}; the subtitle keeps only the shadda
    f = os.path.join(HERE, 'retry.json'); again = json.load(open(f, encoding='utf-8')) if os.path.exists(f) else {}
    for x in [*first(region), *talk(region), *world(region)]:
        if x['id'] in again: x = dict(x, say=again[x['id']], text=re.sub('[\u064b-\u0650\u0652]', '', again[x['id']]))
        yield x
def steer(region, text):
    out = []
    for w in text.split(' '):
        core = w.strip('،.؟!'); out.append(w.replace(core, STEER[region].get(core, core)) if core else w)
    return ' '.join(out)
if __name__ == '__main__':
    game = [dict(id=x['id'], region=r, cat=x['cat'], voice=x['voice'], when=x['when'], ar=x['text'].rstrip('.'), en=x['en'], rec=CLIP(x['id'])) for r in ('eg', 'sa') for x in rows(r)]
    json.dump(dict(lines=game), open(os.path.join(GAME, 'Data/Voices/lines.json'), 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
    print(len(game), 'lines,', sum(x['rec'] for x in game), 'recorded')
