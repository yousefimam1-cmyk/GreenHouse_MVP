# Arabic dialect: Slade's choice

The game's Arabic is written in **Gulf (Najdi-leaning) dialect** today. That fits the base map. The Egypt map and the
Egyptian audience would read more naturally in Egyptian. Nothing was changed: only full stops and ellipses were removed
(286 lines). Pick one of the three options at the bottom.

Ten lines as they are now (Gulf) next to an Egyptian version. English is the key in the game.

| # | English | Gulf (in the game now) | Egyptian (proposal) |
|---|---|---|---|
| 1 | No feed | ما فيه علف | مفيش علف |
| 2 | Bigger truck bed | صندوق وانيت أكبر | صندوق عربية أكبر |
| 3 | Healthy | صحته زينة | صحته كويسة |
| 4 | Out of season - slow | مو موسمه - بطيء | مش موسمه - بطيء |
| 5 | Nothing to collect yet | ما فيه شي تجمعه للحين | مفيش حاجة تجمعها لسه |
| 6 | The pen is full for this animal | الحظيرة مليانة من هالحيوان | الحظيرة مليانة من الحيوان ده |
| 7 | Truck is full - drive to the market | الوانيت مليان - رح السوق | العربية مليانة - اطلع على السوق |
| 8 | Start the well first to get water | شغّل البئر أول عشان الماء | شغّل البير الأول عشان المية |
| 9 | Not enough money | الفلوس ما تكفي | الفلوس مش مكفية |
| 10 | You're family now. Anything you need, just ask | صرت من الأهل، أي شي تبيه بس قول | بقيت من أهل البيت، أي حاجة تعوزها قول بس |

Size of the job (measured by `plan/mazraa/tools/scan.py`): about 2,700 Arabic strings; roughly 110 contain a Gulf-only word
(`ما فيه` 14, `وانيت` 12, `زين` 16, `مو` 11, `وش` 9, `للحين` 7, `هال` 7, `الحين` 6, `تبي` 5, `حبحب` 5, `ليش` 3, `سُق` 8).
Most of the rest is neutral and reads fine in both.

## Options
- **A. Keep Gulf everywhere.** No work. Egyptian players understand it; it will not sound like home.
- **B. Dialect per map (recommended).** Base map stays Gulf, the Nile Delta pack gets Egyptian for its own lines
  (`Resources/Data/**/93_egypt.json` already holds them separately), shared UI stays neutral. About 110 lines to review.
- **C. Egyptian everywhere.** About 110 lines rewritten, the base map loses its local voice.

Already Egyptian: the six cutscenes and the first-day checklist written in the UX pass. If you choose A or B, tell me
and I will give the base-map cutscenes a Gulf voice.
