"""The voices (invented from a description, "design") and the job lists for gen.py.
bake.py refs VOICE..      -> jobs.json: invent these voices, 3 tries each
bake.py test              -> test_eg.json, test_sa.json: 12 lines a map, plain and steered
bake.py all SEEDS         -> all_eg.json, all_sa.json: every line of lines.py
bake.py road SEEDS        -> road_eg.json, road_sa.json: the roadside lines without a clip
bake.py new SEEDS         -> new_eg.json, new_sa.json: only the lines without a clip yet"""
import json, os, sys
import lines
V = {
 'eg_elder': ('An old Egyptian farmer in his seventies, deep warm gravelly voice, slow, kind, natural Cairo Egyptian Arabic accent', 'أهلاً يا ابني، تعالى اقعد جنبي هنا على الترعة، الشاي لسه سخن، وأنا عندي حكاية من زمان عايز أقولهالك.'),
 'eg_woman': ('A motherly Egyptian woman in her fifties, warm lively voice, quick, natural Cairo Egyptian Arabic accent', 'يا حبيبي إنت جيت؟ ادخل ادخل، ده أنا عاملة فطير سخن، دوق وقولي رأيك، وما تقولش شبعان.'),
 'eg_man': ('An Egyptian man in his thirties, cheerful energetic voice, natural Cairo Egyptian Arabic accent', 'إزيك يا باشا، عامل إيه النهارده؟ أنا جاي من الغيط دلوقتي، والشغل كان كتير قوي بس الحمد لله.'),
 'eg_youth': ('A cheerful Egyptian teenage boy, bright young voice, excited, natural Cairo Egyptian Arabic accent', 'بص بص، شفت اللي أنا عملته؟ والله العظيم أنا اللي عملته لوحدي، ومحدش ساعدني خالص!'),
 'sa_elder': ('An old Saudi man in his seventies, deep calm dignified voice, slow, natural Najdi Saudi Arabic accent', 'حياك الله يا ولدي، اقعد وتقهو، القهوة توها مصبوبة، وعندي لك سالفة من أيام جدك الله يرحمه.'),
 'sa_woman': ('A motherly Saudi woman in her fifties, warm confident voice, natural Najdi Saudi Arabic accent', 'هلا والله، تفضل يا ولدي، البيت بيتك، توني مسوية قرصان، ذق وقل لي وش رايك.'),
 'sa_man': ('A Saudi man in his thirties, friendly energetic voice, natural Najdi Saudi Arabic accent', 'هلا بك يا أخوي، وش أخبارك اليوم؟ توني جاي من المزرعة، والشغل واجد بس الحمد لله.'),
 'sa_youth': ('A cheerful young Saudi man of eighteen, bright light energetic voice, natural Najdi Saudi Arabic accent', 'شف شف وش سويت! والله أنا اللي سويته لحالي، ومحد ساعدني أبد!'),
}
# The young men are the two men a little higher (ffmpeg asetrate x1.16): grown up, and still nobody's real voice
for r in ('eg', 'sa'): V[r + '_youth'] = V[r + '_man']; V[r + '_kid'] = V[r + '_woman']   # a child: the invented woman higher (x1.22) and not faster
def dump(name, jobs): json.dump(jobs, open(name, 'w', encoding='utf-8'), ensure_ascii=False, indent=1); print(name, len(jobs))
def jobs(region, seeds, only=None, both=False, new=False):
    for x in lines.rows(region):
        if '{' in x['text']: continue   # filled in by the game: text only
        if new and os.path.exists(os.path.join(lines.GAME, 'Voices', x['id'] + '.ogg')): continue
        if only and x['id'][3:] not in only: continue
        v = f"{region}_{x['voice']}"; st = x.get('say') or lines.steer(region, x['text'])
        for s in seeds:
            for tag, t in ((('p', x['text']), ('t', st)) if both else (('t', st),)):
                yield dict(id=f"{x['id']}{'.' + tag if both else ''}_s{s}", voice=v, ref_text=V[v][1], text=t, plain=x['text'], seed=s)
TEST = ['greet_elder2', 'greet_man1', 'greet_woman1', 'greet_youth1', 'shop_man1', 'mission_man2', 'mission_elder3', 'worker_man3', 'heat_man1', 'rain_elder1', 'worker_youth1', 'mission_woman3']
if __name__ == '__main__':
    m = sys.argv[1]
    if m == 'refs': dump('jobs.json', [dict(id=f'{k}_s{s}', voice=k, design=V[k][0], text=V[k][1], seed=s) for k in sys.argv[2:] for s in (7, 21, 33)])
    elif m == 'road':   # only the roadside lines that have no clip yet
        for r in ('eg', 'sa'): dump(f'road_{r}.json', [j for j in jobs(r, [int(x) for x in sys.argv[2].split(',')], new=True) if '_road_' in j['id']])
    else:
        for r in ('eg', 'sa'): dump(f'{m}_{r}.json', list(jobs(r, (7,), TEST, True) if m == 'test' else jobs(r, [int(x) for x in sys.argv[2].split(',')], new=m == 'new')))
