using System.Collections.Generic;
using UnityEngine;

/// <summary>What a place offers, as data. Numbers are per use; hours = open from / to (24 h clock, same = always).</summary>
public struct PlaceAction
{
    public enum Do { Talk, Buy, Sell, Pay, Rest, Reveal, Material, Animal, Seeds, Feed, Gate, Beacon }
    public string place, action, en, ar, reply, replyAr, good;
    public Do what; public int money; public float amount, from, to, x, z; public bool daily; public string need;
    public PlaceAction(string place, string action, Do what, float x, float z, string en, string ar, string reply, string replyAr, int money = 0, string good = null, float amount = 0f, bool daily = false, float from = 0f, float to = 0f, string need = null)
    { this.place = place; this.action = action; this.what = what; this.x = x; this.z = z; this.en = en; this.ar = ar; this.reply = reply; this.replyAr = replyAr; this.money = money; this.good = good; this.amount = amount; this.daily = daily; this.from = from; this.to = to; this.need = need; }
}

/// <summary>
/// An activity at a place of the 4 x 4 km map: E does it (buy, sell at the place's price, pay for a ride, rest, open the
/// map from the tower...), answers in the region's dialect and raises WorldEvents.PlaceUsed(place, action). Actions whose
/// result belongs to another system (building materials) are only offered when that system has hooked in (GiveMaterial),
/// so the player never pays for nothing.
/// </summary>
public class PlaceActionSpot : Interactable
{
    public PlaceAction Def { get; private set; }
    public int Uses { get; private set; }
    /// <summary>Crafting / building hooks this up: (item, amount) -> taken into the player's store.</summary>
    public static System.Func<string, float, bool> GiveMaterial;
    /// <summary>The dam or barrage gate was opened (irrigation can listen; the arguments are place id and hours of water).</summary>
    public static event System.Action<string, float> GateOpened;
    /// <summary>Is the watchtower's beacon burning tonight?</summary>
    public static bool BeaconLit { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { GiveMaterial = null; GateOpened = null; BeaconLit = false; }

    public static PlaceActionSpot Create(Transform place, PlaceAction a, Vector3 pos)
    {
        var go = new GameObject("Action " + a.action);
        go.layer = 7;   // Interactable (InteractionController's mask)
        go.transform.SetParent(place, false);
        go.transform.position = pos;
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.1f, 0f); col.size = new Vector3(1.8f, 2.2f, 1.8f); col.isTrigger = true;
        var s = go.AddComponent<PlaceActionSpot>();
        s.Def = a;
        return s;
    }

    private static float Hour => WorldClock.Instance != null ? (6f + WorldClock.Instance.DayProgress * 24f) % 24f : 12f;
    private string DayKey => "mazraa.world.use." + Def.place + "." + Def.action;
    public static bool OpenAt(PlaceAction a, float hour) => a.from == a.to || (a.from < a.to ? hour >= a.from && hour < a.to : hour >= a.from || hour < a.to);
    public bool DoneToday => Def.daily && WorldClock.Instance != null && SaveData.GetInt(DayKey, 0) == WorldClock.Instance.Day;
    public bool Offered => Def.what != PlaceAction.Do.Material || GiveMaterial != null;
    public override bool CanInteract => Offered;

    public override string InteractionPrompt
    {
        get
        {
            if (!Offered) return "";
            string s = "[E] " + Loc.Raw(Def.en);
            if (Def.money > 0) s += " - " + Def.money.ToString("N0") + " " + Loc.Raw("SAR");
            if (!OpenAt(Def, Hour)) s += " (" + Loc.Raw("closed now") + ")"; else if (DoneToday) s += " (" + Loc.Raw("again tomorrow") + ")";
            return Loc.Display(s);
        }
    }

    public override void Interact()
    {
        base.Interact();
        string msg = Use();
        if (!string.IsNullOrEmpty(msg) && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg);
    }

    /// <summary>Do it. Returns what to tell the player.</summary>
    public string Use()
    {
        if (!Offered) return "";
        if (!OpenAt(Def, Hour)) return Loc.T("Closed now - open {0}:00 to {1}:00", Mathf.RoundToInt(Def.from), Mathf.RoundToInt(Def.to));
        if (DoneToday) return Loc.T("That was enough for today - come back tomorrow");
        var eco = EconomyManager.Instance;
        if (eco == null) return "";
        if (Def.money > 0 && eco.Money < Def.money) return Loc.T("Not enough money");
        string extra = "";
        switch (Def.what)
        {
            case PlaceAction.Do.Sell:
                extra = Sell(eco); if (extra == null) return Loc.T("You have nothing for them in your store");
                break;
            case PlaceAction.Do.Material: if (!GiveMaterial(Def.good, Def.amount)) return Loc.T("No room for that"); break;
            case PlaceAction.Do.Buy: eco.AddGood(Def.good, Def.amount); break;
            case PlaceAction.Do.Seeds: eco.AddSeeds(Def.good, Mathf.RoundToInt(Def.amount)); break;
            case PlaceAction.Do.Feed: eco.AddFeed(Def.amount); break;
            case PlaceAction.Do.Animal:
                { var d = eco.Animal(Def.good); if (d == null) return Loc.T("Not available"); if (eco.Owned(Def.good) >= d.max) return Loc.T("Your pen is full"); eco.AddAnimal(Def.good); break; }
            case PlaceAction.Do.Rest:
                if (Def.amount > 0f && WorldClock.Instance != null && !WorldClock.Instance.Sleep()) return Loc.T("Come back in the evening");
                if (PlayerLife.Instance != null) PlayerLife.Instance.Model.Drink();
                break;
            case PlaceAction.Do.Reveal: { var w = OpenWorld.Instance; if (w != null) extra = Loc.T("{0} places marked on your map", w.RevealAll()); break; }
            case PlaceAction.Do.Pay: if (!string.IsNullOrEmpty(Def.good)) Ride(Def.good); break;
            case PlaceAction.Do.Gate: GateOpened?.Invoke(Def.place, Def.amount); break;
            case PlaceAction.Do.Beacon: BeaconLit = true; break;
        }
        if (Def.money > 0) using (Ledger.As(Ledger.Purchases)) eco.AddMoney(-Def.money);
        else if (Def.money < 0) using (Ledger.As(Ledger.Sales)) eco.AddMoney(-Def.money);
        if (Def.daily && WorldClock.Instance != null) SaveData.SetInt(DayKey, WorldClock.Instance.Day);
        Uses++;
        WorldEvents.RaiseUsed(Def.place, Def.action);
        string say = Loc.IsArabic ? ArabicSay(Def.replyAr) : Def.reply;
        return string.IsNullOrEmpty(extra) ? say : say + "\n" + extra;
    }

    // The raft: you and the vehicle you came in are set down at the other landing.
    private static void Ride(string to)
    {
        var w = OpenWorld.Instance; var p = w?.Layout?.Poi(to); var player = GameObject.FindGameObjectWithTag("Player");
        if (p == null || player == null) return;
        Vector3 at = w.OnGround(p.pos + (p.gate - p.pos) * 0.8f, 0.1f);
        w.StreamNow(at);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = at;
        if (cc != null) cc.enabled = true;
    }

    private static string ArabicSay(string s) => Loc.Display(s);

    // Everything in the store that they take, at 1.x the farm's price, up to amount kg a visit.
    private string Sell(EconomyManager eco)
    {
        float left = Def.amount; int earned = 0; float kg = 0f;
        foreach (var id in Def.good.Split(','))
        {
            var g = eco.Good(id); if (g == null) continue;
            float n = Mathf.Min(left, Mathf.Floor(eco.Stored(id)));
            if (n < 1f || !eco.TakeGood(id, n)) continue;
            earned += Mathf.RoundToInt(n * g.price * PremiumFor(Def.place)); left -= n; kg += n;
        }
        if (kg <= 0f) return null;
        using (Ledger.As(Ledger.Sales)) eco.AddMoney(earned);
        return Loc.T("Sold {0} for {1} SAR", kg.ToString("N0"), earned.ToString("N0"));
    }
    /// <summary>What a place pays above the list price for bringing the goods all the way there.</summary>
    public static float PremiumFor(string place) => place == "old_village" ? 1.25f : place == "station" ? 1.08f : place == "moulid" ? 1.3f : 1.12f;
}

public partial class OpenWorld
{
    /// <summary>Every activity of the map that is built.</summary>
    public readonly List<PlaceActionSpot> Actions = new List<PlaceActionSpot>();

    private void BuildActions(Transform place, WorldPoi p)
    {
        foreach (var a in PlaceActions.All)
            if (a.place == p.id) Actions.Add(PlaceActionSpot.Create(place, a, OnGround(place.TransformPoint(new Vector3(a.x, 0f, a.z)))));
    }

    /// <summary>Mark every place of this map as known (the view from the watchtower). Fast travel still needs a visit.</summary>
    public int RevealAll()
    {
        int n = 0;
        foreach (var p in Layout.Pois) if (p.kind != PoiKind.Farm && p.kind != PoiKind.Land && !Seen(p) && !Known(p)) { SaveData.SetInt(KnownKey(BuiltRegion, p.id), 1); n++; }
        return n;
    }
    public static string KnownKey(string region, string id) => "mazraa.world.known." + region + "." + id;
    /// <summary>Seen from a viewpoint or visited: its name shows on the map.</summary>
    public bool Known(WorldPoi p) => p != null && (!p.Planned || Seen(p) || SaveData.GetInt(KnownKey(BuiltRegion, p.id), 0) == 1);
}

/// <summary>The activities of both maps (ids are the contract of PLACES.md).</summary>
public static class PlaceActions
{
    private const PlaceAction.Do Talk = PlaceAction.Do.Talk, Buy = PlaceAction.Do.Buy, Sell = PlaceAction.Do.Sell, Pay = PlaceAction.Do.Pay, Rest = PlaceAction.Do.Rest, Mat = PlaceAction.Do.Material;
    public static readonly PlaceAction[] All =
    {
        // ---- Najd
        new PlaceAction("old_village", "sell_dates", Sell, -3.2f, 14f, "Sell dates at the heritage souq", "بع التمر في سوق القرية", "Now that is a date! Hand it here.", "هذا التمر وإلا بلاش! هاته هنا.", 0, "dates,packed_dates,dates_sukkari,dates_khalas,dates_ajwa", 120f, false, 7f, 21f),
        new PlaceAction("old_village", "talk_elder", Talk, -9f, -30f, "Greet the elder", "سلّم على الشايب", "Your grandfather drank from our well, my son. The old one behind the ruins.", "جدّك شرب من بيرنا يا وليدي، القديمة اللي ورا الخرايب."),
        new PlaceAction("old_village", "buy_craft", Buy, -3.2f, 5f, "Buy a jar of sidr honey", "اشترِ برطمان عسل سدر", "Sidr honey, from the valley. Put a spoon in your coffee.", "عسل سدر من الوادي، ملعقة منه تسوى.", 300, "honey", 1f, false, 7f, 21f),
        new PlaceAction("old_village", "majlis_coffee", Rest, -11.4f, -33.5f, "Coffee in the majlis", "تقهوَ في المجلس", "Three cups, no less. Now you can carry on.", "ثلاثة فناجيل ما تنقص، الحين كمّل دربك."),
        new PlaceAction("marqab", "climb_tower", PlaceAction.Do.Reveal, 7f, 8f, "Look through the telescope", "طالع من الدربيل", "From up here the whole land is one page.", "من هنا الديرة كلها صفحة وحدة."),
        new PlaceAction("marqab", "light_beacon", PlaceAction.Do.Beacon, 9f, -1.2f, "Light the beacon", "شب نار المرقب", "The fire is up. They can see it from your farm.", "شبّت النار، يشوفونها من مزرعتك.", 0, null, 0f, true, 17.5f, 5f),
        new PlaceAction("oasis", "fill_tanker", PlaceAction.Do.Feed, 14f, 77f, "Load green fodder and water", "حمّل علف أخضر وموية", "Water is from God, the pump is from us.", "الموية من الله والمكينة علينا.", 60, null, 12f),
        new PlaceAction("oasis", "buy_offshoots", Buy, -20f, 45f, "Buy dates of the spring", "اشترِ تمر العين", "Sukkari, picked this morning.", "سكري، مقطوف الصبح.", 220, "dates_sukkari", 10f, false, 6f, 18f),
        new PlaceAction("oasis", "harvest_job", PlaceAction.Do.Pay, 30f, 42f, "Help with the date harvest", "ساعد في صرام النخل", "Good hands! Here is your share.", "كفو! هذا نصيبك.", -90, null, 0f, true, 6f, 17f),
        new PlaceAction("oasis", "swim_rest", Rest, 3f, 26f, "Rest by the spring", "ارتح عند العين", "Cool water, palm shade. Your strength is back.", "موية باردة وظل نخل، رجعت قوتك."),
        new PlaceAction("pivots", "contract_harvest", PlaceAction.Do.Pay, 24f, -16f, "Harvest shift for the manager", "وردية حصاد عند المدير", "The circle is cut. Fair pay for a fair day.", "خلّصنا الدائرة، وهذا أجرك.", -180, null, 0f, true, 6f, 18f),
        new PlaceAction("pivots", "contract_bale", PlaceAction.Do.Pay, 26f, 4f, "Stack bales", "رصّ البالات", "Straight stacks. I like that.", "رصّة عدلة، تعجبني.", -110, null, 0f, true, 6f, 18f),
        new PlaceAction("pivots", "sell_hay_bulk", Sell, -14f, -13f, "Sell fodder in bulk", "بع العلف بالجملة", "On the scale. We take it all.", "على الميزان، ناخذه كله.", 0, "alfalfa,berseem,sorghum,maize", 400f, false, 6f, 18f),
        new PlaceAction("camel_market", "buy_camel", PlaceAction.Do.Animal, -20f, 6f, "Buy a camel", "اشترِ بعير", "She is calm and she knows the way home.", "هادية وتعرف درب البيت.", 2600, "camel", 1f, false, 6f, 18f),
        new PlaceAction("camel_market", "sell_livestock", Sell, 20f, 4f, "Sell milk and wool", "بع الحليب والصوف", "Fresh! Bring more on Friday.", "طازج! جب زيادة يوم الجمعة.", 0, "camel_milk,goat_milk,milk,wool", 100f, false, 6f, 18f),
        new PlaceAction("camel_market", "auction_bid", Talk, 34f, 2f, "Watch the auction", "احضر الحراج", "Going once, going twice... and the uncle in the back scratches his ear. Sold!", "ألا أونه، ألا دووه... والعم اللي ورا حكّ إذنه، مبروك عليه!", 0, null, 0f, false, 7f, 12f),
        new PlaceAction("camel_market", "watch_race", Talk, 52f, 28f, "Look at the race track", "طالع ميدان السباق", "Race day is Friday afternoon. Bring your loudest friend.", "السباق عصر الجمعة، جب معك أعلى واحد صوت."),
        new PlaceAction("date_factory", "sell_dates_bulk", Sell, -18f, -5f, "Deliver dates to the dock", "سلّم التمر للرصيف", "Weighed, washed, on the belt.", "انوزن وانغسل وصار على السير.", 0, "dates,dates_sukkari,dates_khalas,dates_ajwa", 500f, false, 5f, 22f),
        new PlaceAction("date_factory", "press_dates", Buy, 8f, -5f, "Buy packed dates", "اشترِ تمر معبّى", "Boxed and pressed. Good for the road.", "مكنوز ومعبّى، زاد للطريق.", 260, "packed_dates", 5f, false, 5f, 22f),
        new PlaceAction("rest_stop", "hire_worker", Talk, 14f, -15f, "Ask about workers", "اسأل عن عمّال", "The board is empty by nine. Come early.", "اللوحة تفضى قبل تسع، تعال بدري.", 0, null, 0f, false, 6f, 22f),
        new PlaceAction("rest_stop", "eat_meal", Rest, -8f, -12.5f, "Eat a plate of mandi", "كُل صحن مندي", "Rice, lamb, silence. That is how you know it is good.", "رز ولحم وسكوت، كذا تعرف إنه زين.", 25),
        new PlaceAction("rest_stop", "roadside_sell", Sell, 41f, -11.6f, "Sell from the roadside stall", "بع من بسطة الطريق", "Drivers buy with one hand on the door.", "السواقين يشترون ويدهم على الباب.", 0, "watermelon,tomato,onion,potato,grapes,pomegranate", 80f, false, 6f, 23f),
        new PlaceAction("rest_stop", "fix_tyre", Talk, 9f, -16.4f, "Check the tyres", "افحص الكفرات", "Finished, by God! ... fine, I put some air in them. Free.", "منتهية والله! ... طيب، عبّيتها هوا، ببلاش.", 0, null, 0f, true, 7f, 23f),
        new PlaceAction("wadi_dam", "open_gate", PlaceAction.Do.Gate, -6f, -4.6f, "Open the dam gate", "افتح بوابة السد", "Hear that? The wadi is awake.", "سمعتها؟ صحى الوادي.", 0, null, 6f, true, 7f, 18f),
        new PlaceAction("wadi_dam", "read_gauge", Talk, 9f, 6f, "Read the water gauge", "اقرأ مقياس الموية", "The keeper writes the number down, and your name beside it.", "الحارس كتب الرقم وكتب اسمك جنبه."),
        new PlaceAction("red_dunes", "camp_night", Rest, 1f, 3f, "Spend the night at the camp", "بت ليلتك في المخيم", "Coffee, a song, and more stars than sand.", "قهوة وربابة ونجوم أكثر من الرمل.", 40, null, 1f, false, 18f, 6f),
        new PlaceAction("red_dunes", "falcon_show", Talk, 7f, 4.6f, "Meet the falcon", "سلّم على الصقر", "Do not look him in the eye first. Let him look at you.", "لا تطالع عينه أول، خله هو يطالعك.", 0, null, 0f, false, 6f, 22f),
        new PlaceAction("quarry", "buy_stone", Mat, -18f, 6f, "Buy a load of stone", "اشترِ حمولة حجر", "White as milk. Mind your fingers.", "أبيض مثل الحليب، انتبه لأصابعك.", 120, "stone", 40f, false, 6f, 18f),
        new PlaceAction("quarry", "buy_gravel", Mat, 10f, -5f, "Buy gravel", "اشترِ بطحاء", "Straight off the belt.", "من السير على طول.", 60, "gravel", 40f, false, 6f, 18f),
        new PlaceAction("quarry", "haul_job", PlaceAction.Do.Pay, 4f, 18f, "Work a shift at the crusher", "اشتغل وردية على الكسارة", "Now even your moustache is white. Here is your pay.", "حتى شنبك صار أبيض، تفضل أجرك.", -120, null, 0f, true, 6f, 18f),
        // ---- Nile Delta
        new PlaceAction("barrage", "turn_gate", PlaceAction.Do.Gate, 0f, 4f, "Turn the sluice gate", "لف بوابة الترعة", "One moment, let me finish my tea... there. The water is on its way to you.", "لحظة أخلّص الشاي... أهو. الميّه جيّالك في السكة.", 0, null, 6f, true, 6f, 18f),
        new PlaceAction("barrage", "picnic", Rest, -5f, 12.4f, "Sit in the garden", "اقعد في الجنينة", "River breeze and a cold drink. You feel new.", "هوا النيل وحاجة ساقعة، رجعت زي الفل."),
        new PlaceAction("bridge_cafe", "tea", Rest, -9.4f, -6.4f, "Glass of tea", "كباية شاي", "Four sugars, as God intended.", "أربع معالق سكر، زي ما ربنا خلق الشاي.", 5, null, 0f, false, 6f, 24f),
        new PlaceAction("bridge_cafe", "hear_prices", Talk, 5f, 0.5f, "Listen to the price talk", "اسمع كلام الأسعار", "\"Cotton goes up tomorrow, I swear on my moustache!\"", "\"القطن هيعلى بكرة، وحياة شنبي!\"", 0, null, 0f, false, 6f, 24f),
        new PlaceAction("bridge_cafe", "hire_worker", Talk, 9f, 14f, "Ask for a day worker", "اسأل على شغّيل", "They all left at eight, boss. Tomorrow, early.", "كلهم مشيوا الساعة تمانية يا ريّس، بكرة بدري.", 0, null, 0f, false, 6f, 20f),
        new PlaceAction("ferry", "ring_bell", Talk, 5f, 7.4f, "Ring the ferry bell", "اضرب جرس المعدّية", "\"Coming, coming! The goat is not dressed yet!\"", "\"جاي جاي! المعزة لسه ما لبستش!\""),
        new PlaceAction("ferry", "ride_ferry", Pay, -2f, 21f, "Cross to the island", "عدّي للجزيرة", "Hold the rail and do not stand where the goat stands.", "امسك في السور وما تقفش مكان المعزة.", 5, "island", 1f),
        new PlaceAction("island", "ride_back", Pay, 0f, 22f, "Cross back to the bank", "ارجع للبر", "Back to dry land, thank God.", "حمد لله على السلامة.", 5, "ferry", 1f),
        new PlaceAction("island", "pick_mango", Rest, 6f, -1.6f, "Eat a ripe mango", "كُل مانجة مستوية", "It drips to the elbow. That is how you know.", "بتنقّط لحد الكوع، يبقى حلوة.", 0, null, 0f, true),
        new PlaceAction("island", "turn_sakia", PlaceAction.Do.Pay, -15f, 12f, "Turn the water wheel", "لف الساقية", "Three rounds and the grove drinks. The owner slips you something.", "تلات لفّات والجنينة شربت، وصاحبها راضاك.", -60, null, 0f, true),
        new PlaceAction("fish_lake", "sell_fish", Sell, 12f, 22f, "Sell your fish", "بيع السمك بتاعك", "Eyes shining, gills red. I will take the lot.", "عينه بتلمع وخيشومه أحمر، هاخده كله.", 0, "fish_tilapia,fish_catfish,fish_carp,fish_hamour,fish_najil", 60f, false, 6f, 18f),
        new PlaceAction("fish_lake", "buy_fish", Buy, 15f, 22f, "Buy fresh tilapia", "اشتري بلطي طازة", "It was swimming when you left home.", "كان بيعوم وإنت خارج من بيتك.", 120, "fish_tilapia", 4f, false, 9f, 18f),
        new PlaceAction("station", "ship_by_rail", Sell, 0f, 14f, "Ship goods by rail", "اشحن بالقطر", "Stamped, loaded, gone. The clock is stopped, the train is not.", "اتختم واتحمّل ومشي. الساعة واقفة، القطر لأ.", 0, "wheat,rice,maize,potato,onion", 600f, false, 5f, 22f),
        new PlaceAction("station", "wait_train", Talk, 6f, 10f, "Ask about the train", "اسأل على القطر", "On time, more or less. More less than more.", "في ميعاده، تقريباً. يعني تقريباً أوي."),
        new PlaceAction("sugar_factory", "sell_beet", Sell, 6f, 25f, "Sell to the factory", "بيع للمصنع", "Over the weighbridge, please.", "على الميزان لو سمحت.", 0, "sorghum,maize,berseem", 500f, false, 6f, 22f),
        new PlaceAction("sugar_factory", "buy_molasses", PlaceAction.Do.Feed, 31f, -10f, "Buy molasses feed", "اشتري علف بالمولاس", "The cows will send you a thank-you letter.", "البقر هيبعتلك جواب شكر.", 90, null, 20f, false, 6f, 22f),
        new PlaceAction("brick_kiln", "buy_bricks", Mat, 11.6f, 1f, "Buy fired bricks", "اشتري طوب أحمر", "Still warm. Count them if you like.", "لسه سخن، عدّه لو عايز.", 150, "fired_brick", 60f, false, 5f, 18f),
        new PlaceAction("brick_kiln", "sell_straw", Sell, 26f, 9f, "Sell straw and stalks", "بيع القش والحطب", "The kiln eats everything.", "القمينة بتاكل أي حاجة.", 0, "maize,rice,cotton", 200f, false, 5f, 18f),
        new PlaceAction("brick_kiln", "haul_job", PlaceAction.Do.Pay, 6f, 8f, "Carry bricks", "شيل طوب", "Nobody dropped one. Until the horn.", "محدش وقّع طوبة، لحد ما الكلاكس ضرب.", -100, null, 0f, true, 5f, 18f),
        new PlaceAction("ezba", "bake_bread", Rest, 12f, 17f, "Fresh bread from the oven", "عيش سخن من الفرن", "Take it, take it! Cheese is on the way.", "خد خد! والجبنة جاية.", 0, null, 0f, true, 5f, 20f),
        new PlaceAction("ezba", "buy_pigeons", Buy, -30f, -28f, "Buy squab", "اشتري حمام", "Fat ones, from the tall tower.", "مدلّعين، من البرج العالي.", 140, "squab", 4f, false, 6f, 19f),
        new PlaceAction("ezba", "buy_buffalo", PlaceAction.Do.Animal, 20f, 7f, "Buy a cow", "اشتري بقرة", "She likes singing. Badly is fine.", "بتحب الغُنا، حتى لو وحش.", 1900, "cow", 1f, false, 6f, 19f),
        new PlaceAction("moulid", "weekly_market", Sell, -13f, 2f, "Sell at the fair ground", "بيع في الساحة", "Shout louder, they buy by ear!", "علّي صوتك، دول بيشتروا بودانهم!", 0, "crops,eggs,cheese,laban,honey,tomato,dates", 100f, true, 7f, 23f),
        new PlaceAction("moulid", "fair_game", PlaceAction.Do.Pay, 26f, 8f, "Ride the carousel", "اركب المرجيحة", "Grown men pay double. You looked young.", "الكبار بيدفعوا الضعف، بس شكلك صغير.", 5),
        new PlaceAction("moulid", "buy_sweets", Rest, 13f, 10f, "Buy a sugar horse", "اشتري حصان حلاوة", "Eat the head first. It is tradition.", "كُل الراس الأول، دي الأصول.", 10),
    };
}
