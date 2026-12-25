"""Bake-off: writes refs_jobs.json (voices to invent) and test jobs for both regions."""
import json
V = {
 'eg_elder': ('An old Egyptian farmer in his seventies, deep warm gravelly voice, slow, kind, natural Cairo Egyptian Arabic accent', 'أهلاً يا ابني، تعالى اقعد جنبي هنا على الترعة، الشاي لسه سخن، وأنا عندي حكاية من زمان عايز أقولهالك.'),
 'eg_woman': ('A motherly Egyptian woman in her fifties, warm lively voice, quick, natural Cairo Egyptian Arabic accent', 'يا حبيبي إنت جيت؟ ادخل ادخل، ده أنا عاملة فطير سخن، دوق وقولي رأيك، وما تقولش شبعان.'),
 'eg_man': ('An Egyptian man in his thirties, cheerful energetic voice, natural Cairo Egyptian Arabic accent', 'إزيك يا باشا، عامل إيه النهارده؟ أنا جاي من الغيط دلوقتي، والشغل كان كتير قوي بس الحمد لله.'),
 'eg_youth': ('A cheerful Egyptian teenage boy, bright young voice, excited, natural Cairo Egyptian Arabic accent', 'بص بص، شفت اللي أنا عملته؟ والله العظيم أنا اللي عملته لوحدي، ومحدش ساعدني خالص!'),
 'sa_elder': ('An old Saudi man in his seventies, deep calm dignified voice, slow, natural Najdi Saudi Arabic accent', 'حياك الله يا ولدي، اقعد وتقهو، القهوة توها مصبوبة، وعندي لك سالفة من أيام جدك الله يرحمه.'),
 'sa_woman': ('A motherly Saudi woman in her fifties, warm confident voice, natural Najdi Saudi Arabic accent', 'هلا والله، تفضل يا ولدي، البيت بيتك، توني مسوية قرصان، ذق وقل لي وش رايك.'),
 'sa_man': ('A Saudi man in his thirties, friendly energetic voice, natural Najdi Saudi Arabic accent', 'هلا بك يا أخوي، وش أخبارك اليوم؟ توني جاي من المزرعة، والشغل واجد بس الحمد لله.'),
 'sa_youth': ('A young Saudi girl, bright playful child-like voice, natural Najdi Saudi Arabic accent', 'شف شف وش سويت! والله أنا اللي سويته لحالي، ومحد ساعدني أبد!'),
}
L = [('eg_elder', 'سِتَّك كانت شايلة جواباتها في علبة بسكوت، عارفها، الزرقا أم بسكوت مدوّر. المشكلة إن كان عندها تلاتة!'),
 ('eg_woman', 'يلّا بسرعة! الفطير البارد يعمل خناقة، والسُّخن يفُضّها.'),
 ('eg_man', 'يا زغلولة! إنتي أحسن بقرة من هنا لدمياط! والله العظيم!'),
 ('eg_youth', 'النور جِه! اسمع التصفيق! بيصقّفولي!'),
 ('eg_elder', 'المية ليها نوبة يا ابني، والناس كمان، ودلوقتي نوبتك إنت.'),
 ('eg_woman', 'صباح الفل! الجو حلو النهارده، قول يا رب يفضل كده.'),
 ('sa_elder', 'جَدّك كان يكتب كل شي، كل شي! مين عليه تيس، ومين للحين عنده السُّلَّم حقّه.'),
 ('sa_woman', 'خذ الدلّة وامش! القهوة الباردة إهانة، وهو يعِدّ الإهانات.'),
 ('sa_man', 'مشت! بس المكينة حِمَت، توصّلني البلدة؟ بسرعة؟'),
 ('sa_youth', 'الطيور تاكل بذورك وتضحك عليك، سمعتها.'),
 ('sa_elder', 'تعال يا ولدي، رجعنا جيران، حنّا الثلاثة.'),
 ('sa_man', 'السوق اليوم زين، والطماطم سعرها طيّب، الله يرزقك.')]
json.dump([dict(id=f'{k}_s{s}', voice=k, design=d, text=t, seed=s) for k, (d, t) in V.items() for s in (7, 21)], open('refs_jobs.json', 'w'), ensure_ascii=False, indent=1)
for r, engines in (('eg', ('vox', 'namaa_eg')), ('sa', ('vox', 'fasee7', 'namaa_sa'))):
    json.dump([dict(id=f'{r}{i:02d}_s{s}', voice=v + f'_s{s}', ref_text=V[v][1], text=t, seed=s) for i, (v, t) in enumerate(L) if v.startswith(r) for s in (7, 21)],
              open(f'test_{r}.json', 'w'), ensure_ascii=False, indent=1)
