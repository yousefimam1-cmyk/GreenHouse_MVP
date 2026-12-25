"""Every spoken line, one row: category | voice | when | text. Two maps, two dialects; written for speech, not translated.
when: "" always, am 05-12, pm 17-04. `python3 lines.py` writes Assets/Resources/Data/Voices/lines.json (what the game reads)
and jobs_eg.json / jobs_sa.json (what gen.py speaks). STEER respells a word for the engine only; the subtitle keeps the normal spelling."""
import json, os, sys
EG = """
greet|elder|am|صباح الخير يا ابني، نورت البلد.
greet|elder||أهلاً يا ابني، تعالى اقعد، الشاي على النار.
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
STEER = {'eg': {}, 'sa': {}}
HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '../../Assets/Resources')

def rows(region):
    n = {}
    for l in (EG if region == 'eg' else SA).strip().splitlines():
        cat, voice, when, text = l.split('|'); k = f'{region}_{cat}_{voice}'; n[k] = n.get(k, 0) + 1
        yield dict(id=f'{k}{n[k]}', region=region, cat=cat, voice=voice, when=when, text=text)
def steer(region, text):
    out = []
    for w in text.split(' '):
        core = w.strip('،.؟!'); out.append(w.replace(core, STEER[region].get(core, core)) if core else w)
    return ' '.join(out)
if __name__ == '__main__':
    print({r: len(list(rows(r))) for r in ('eg', 'sa')})
