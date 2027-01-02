using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The developing game: seeds, beds, crop ranks, tool tiers, drops, chests, the farm shop, licences, the home crew,
/// seed grafting, the buried plot, the pit with its sealed thing and the eggs. Pure rules (no scene), so tests can play hours
/// in a second. Coins are the farm's money.</summary>
[Serializable]
public class GrowCore
{
    public class Step { public string id, name; public int price; public Step(string i, string n, int p) { id = i; name = n; price = p; } }
    /// <summary>One ladder, in four stages: hands, shop, machines, people. Each is bought with money from the step before.</summary>
    public static readonly Step[] Steps = {
        new Step("gloves", "Gloves", 40), new Step("can", "Tin watering can", 100), new Step("hoe", "Hand hoe", 150), new Step("basket", "Big basket", 180),
        new Step("bed2", "Second bed", 300), new Step("broom", "Broom", 420), new Step("sickle", "Sickle", 420), new Step("hose", "Water hose", 450),
        new Step("shop", "Farm shop", 470), new Step("shovel", "Sand shovel", 550), new Step("barrow", "Wheelbarrow", 1100), new Step("licence2", "Medium farm licence", 1300),
        new Step("iron", "Iron hoe", 1500), new Step("bed3", "Third bed", 1700), new Step("harvester", "Harvest blade", 2000), new Step("drip", "Drip lines", 2400),
        new Step("cart", "Donkey cart", 2800), new Step("sweeper", "Push sweeper", 3500), new Step("tractor", "Tractor", 6000), new Step("licence3", "Big farm licence", 8000),
        new Step("pickup", "Pickup truck", 10000), new Step("blade", "Tractor blade", 13000), new Step("land", "More land", 17000), new Step("licence4", "Estate licence", 24000) };
    public static int IndexOf(string id) => Array.FindIndex(Steps, s => s.id == id);

    /// <summary>A kind of seed. model: the crop model's name; licence: the licence that opens it; price per pack of six.</summary>
    public class Seed { public string name, model; public int step, price, worth; public float grow; public Seed(string n, string m, int s, int p, int w, float g) { name = n; model = m; step = s; price = p; worth = w; grow = g; } }
    public static readonly Seed[] Seeds = {
        new Seed("Beans", "Beans", 0, 3, 2, 15f), new Seed("Lettuce", "Lettuce", 2, 9, 3, 18f), new Seed("Cucumber", "Cucumber", 5, 18, 5, 22f), new Seed("Tomato", "Tomato", 9, 30, 7, 26f),
        new Seed("Pepper", "Pepper", 12, 45, 9, 28f), new Seed("Eggplant", "Eggplant", 15, 60, 11, 30f), new Seed("Strawberry", "Strawberry", 20, 90, 14, 34f), new Seed("Cantaloupe", "Cantaloupe", 24, 120, 18, 40f) };

    [Serializable] public class Shelf { public string good; public float amount, price; }

    public const int Plants = 6, MaxBeds = 4, Land = 12, Pit = 3, MysteryDepth = 12, StrikesPerDay = 40, EggPrice = 120, Pack = 6, Pity = 50, DropPity = 90;
    public const float HatchSeconds = 180f;
    public static readonly int[] StrikeStages = { 15, 40, 70, 105, 150 };
    public static readonly string[] Breeds = { "Fayoumi chick", "Baladi chick", "Sinai chick", "Dandarawi chick" };
    public static readonly string[] Chests = { "Wooden chest", "Copper chest", "Silver chest", "Gold chest" };
    public static readonly int[] ChestCoins = { 40, 100, 250, 600 }, ChestSeeds = { 6, 6, 12, 18 };
    /// <summary>Chance of a rare find in each chest; the rest is coins, seeds and compost (shown to the player). Earned only.</summary>
    public static readonly float[] ChestRare = { 0.05f, 0.15f, 0.35f, 1f };
    public static readonly string[] RareDrops = { "Rare seeds", "Golden watering can part", "Outfit piece", "Garden decoration" };

    // the home crew: hired and paid through the farm's workers, trained here
    public const int Planter = 0, Waterer = 1, Picker = 2, Sweeper = 3, Stocker = 4, Cashier = 5, Driver = 6, Crew = 7;
    public static readonly string[] CrewNames = { "Planter", "Waterer", "Picker", "Sweeper", "Shelf stocker", "Cashier", "Tractor driver" };
    public static readonly string[] Traits = { "Green thumb", "Early riser", "Gentle hands", "Never tired", "Tidy", "Friendly", "Saves fuel" };
    public static readonly int[] HireCost = { 300, 250, 500, 400, 600, 800, 3000 }, TrainCost = { 900, 3000 };
    /// <summary>First licence that has a place for them.</summary>
    public static readonly int[] CrewLicence = { 2, 2, 2, 2, 2, 3, 3 };

    public bool small;                 // started small: the ladder runs
    public int step;
    public int[] seed = new int[Plants * MaxBeds];       // 0 = empty, else seed kind + 1
    public float[] grown = new float[Plants * MaxBeds];  // 0 = needs water
    public int[] rank = new int[Plants * MaxBeds];
    public int[] bag = new int[8];     // seeds owned, by kind
    public int chosen, savedKind = -1, savedCount, savedBonus, bestRank, bestKind, harvests, dry;
    public int basket, basketWorth, sacks, earned, compost, parts, goldParts, skinParts, decor, dropDry;
    public int[] chests = new int[4];
    public int[] land = new int[Land * Land];             // sand still on a cell
    public int landSeen;
    public int depth, clay, stones, roots, shell, strikes, strikesToday, strikeDay;
    public int[] pit = new int[Pit * Pit];
    public int shovel, bagLevel;
    public bool lamp, lift, water, opened;
    public int price = 1, shelfLevel, day = 1;           // price: 0 cheap, 1 fair, 2 high
    public bool cooler, sign, cashier;
    public List<Shelf> shelves = new List<Shelf>();
    public int wishKind = -1, wishLeft;
    public float custTimer = 6f;
    public int[] crew = new int[Crew];                    // level 0 = not hired
    public int[] crewAt = new int[Crew];                  // assigned bed, -1 = anywhere
    public float[] crewTimer = new float[Crew];
    public float egg = -1f;
    public int chicks;
    public int daySold, dayBest, dayRare, dayWages;       // the end of day card

    [NonSerialized] public Action<int> Earn = c => { };
    [NonSerialized] public Func<int, bool> Pay = c => false;
    [NonSerialized] public Func<string, int> Stars = id => 0;   // crop mastery stars
    [NonSerialized] public System.Random rng = new System.Random();
    [NonSerialized] public bool chance = true;
    /// <summary>Events for the world and the book: (what, detail).</summary>
    [NonSerialized] public Action<string, string> Said = (w, d) => { };
    [NonSerialized] public Action<int> Worked = n => { };

    public static GrowCore New(bool small)
    {
        var c = new GrowCore { small = small };
        for (int i = 0; i < c.land.Length; i++) c.land[i] = 1 + ((i * 7) % 5 == 0 ? 1 : 0);
        for (int i = 0; i < Crew; i++) c.crewAt[i] = -1;
        c.bag[0] = Pack * 2;
        c.FillLayer();
        return c;
    }

    public bool Has(string id) => step > IndexOf(id);
    public bool Climbing => small && step < Steps.Length;
    public Step Next => step < Steps.Length ? Steps[step] : null;
    /// <summary>1 small, 2 medium, 3 big, 4 estate.</summary>
    public int Licence => !small ? 4 : Has("licence4") ? 4 : Has("licence3") ? 3 : Has("licence2") ? 2 : 1;
    public int Stage4 => crew[0] + crew[1] + crew[2] + crew[3] + crew[4] + crew[5] + crew[6] > 0 ? 4 : Has("tractor") ? 3 : Has("shop") ? 2 : 1;

    public bool BuyNext(bool free = false)
    {
        var s = Next; if (s == null || (!free && !Pay(s.price))) return false;
        step++; Said("step", s.id);
        if (step % 5 == 0) Chest(Mathf.Min(3, step / 5 - 1));
        return true;
    }

    void Gain(int c) { if (c <= 0) return; earned += c; daySold += c; Earn(c); }

    // ---------------- tools ----------------
    int Tier(string a, string b, string c) => Has(c) ? 3 : Has(b) ? 2 : Has(a) ? 1 : 0;
    public int Hoe => Tier("hoe", "iron", "tractor");
    public int Can => Tier("can", "hose", "drip");
    public int Sickle => Tier("gloves", "sickle", "harvester");
    public int BasketTier => Tier("basket", "barrow", "cart");
    public int ToolPoints => Hoe + Can + Sickle + BasketTier + (goldParts >= 5 ? 2 : 0);
    static readonly int[] Widths = { 1, 2, 4, 6 }, Waters = { 1, 3, 12, 24 }, Baskets = { 6, 12, 30, 80 };
    public int PlantSize => Widths[Hoe];
    public int PickSize => Widths[Sickle];
    public int WaterSize => Waters[Can];
    public int BasketSize => Has("pickup") ? 160 : Baskets[BasketTier];

    // ---------------- seeds ----------------
    public int Beds => (Has("bed3") ? 3 : Has("bed2") ? 2 : 1) + (LandDone ? 1 : 0);
    public bool Open(int kind) => step >= Seeds[kind].step || !small;
    /// <summary>What the seed seller has today: beans always, and three of the opened kinds that change with the day.</summary>
    public List<int> Stock(int today)
    {
        var open = new List<int>(); for (int i = 1; i < Seeds.Length; i++) if (Open(i)) open.Add(i);
        var r = new System.Random(today * 7919 + 13);
        while (open.Count > 3) open.RemoveAt(r.Next(open.Count));
        open.Insert(0, 0); return open;
    }
    public bool BuySeeds(int kind)
    {
        if (kind < 0 || kind >= Seeds.Length || !Open(kind) || !Stock(day).Contains(kind) || !Pay(Seeds[kind].price)) return false;
        bag[kind] += Pack; chosen = kind; return true;
    }
    /// <summary>Keep seeds from the best plant picked: three seeds that keep part of its rank.</summary>
    public bool SaveSeeds()
    {
        if (bestRank <= 0) return false;
        savedKind = bestKind; savedCount = 3; savedBonus = bestRank * 2; bestRank = 0; return true;
    }
    /// <summary>Grafting table: three equal seeds become one of the next kind.</summary>
    public int CanMerge() { for (int i = 0; i < Seeds.Length - 1; i++) if (bag[i] >= 3 && Open(i + 1)) return i; return -1; }
    public int Merge()
    {
        int k = CanMerge(); if (k < 0) return -1;
        bag[k] -= 3; bag[k + 1]++; Said("graft", Seeds[k + 1].name);
        return k + 1;
    }

    /// <summary>The kind that would be planted now (-1 none).</summary>
    public int NextSeed()
    {
        if (savedCount > 0) return savedKind;
        if (bag[chosen] > 0) return chosen;
        for (int i = Seeds.Length - 1; i >= 0; i--) if (bag[i] > 0) return i;
        return -1;
    }

    public int Points(int kind, bool byHand) => ComeBackRules.RankPoints(ToolPoints, byHand, compost > 0, savedCount > 0 && kind == savedKind ? savedBonus : kind / 2, Stars(Seeds[kind].model.ToLowerInvariant()));

    // ---------------- beds ----------------
    public bool Ripe(int i) => seed[i] > 0 && grown[i] >= Seeds[seed[i] - 1].grow;
    public int Count(int what) { int n = 0; for (int i = 0; i < Beds * Plants; i++) if (what == 0 ? seed[i] == 0 : what == 1 ? seed[i] > 0 && grown[i] <= 0f : Ripe(i)) n++; return n; }

    int Each(int bed, int limit, Func<int, bool> act)
    {
        int n = 0;
        for (int k = 0; k < Beds * Plants && n < limit; k++) if (act((bed * Plants + k) % (Beds * Plants))) n++;
        return n;
    }

    bool Sow(int i, bool byHand, int extra)
    {
        if (seed[i] != 0) return false;
        int kind = NextSeed();
        if (kind < 0)   // never stuck without seeds: beans are always there, free when the purse is empty
        {
            if (!Pay(Seeds[0].price) && !byHand) return false;
            bag[0] += Pack; kind = 0;
        }
        // the rank is decided when it is sown and shows on the ripe plant
        int r = chance ? ComeBackRules.RankOf(rng.NextDouble(), Points(kind, byHand) + extra) : 0;
        if (chance && byHand) { if (++dry >= Pity && r < 2) r = 2; if (r >= 2) dry = 0; }
        if (savedCount > 0 && kind == savedKind) savedCount--; else bag[kind]--;
        if (compost > 0) compost--;
        seed[i] = kind + 1; rank[i] = r; grown[i] = Has("drip") ? 0.01f : 0f;
        return true;
    }
    public int Plant(int bed) => Each(bed, PlantSize, i => Sow(i, true, 0));

    bool Wet(int i) { if (seed[i] == 0 || grown[i] > 0f) return false; grown[i] = 0.01f; return true; }
    public int Water(int bed) => Each(bed, WaterSize, Wet);

    public static int Worth(int kind, int r) => Mathf.RoundToInt(Seeds[kind].worth * ComeBackRules.RankWorth[r]);

    public int Pick(int bed)
    {
        int n = Each(bed, Mathf.Min(PickSize, BasketSize - basket), i =>
        {
            if (!Ripe(i)) return false;
            int kind = seed[i] - 1, r = rank[i];
            basket++; basketWorth += Worth(kind, r); if (kind == wishKind && wishLeft > 0 && --wishLeft == 0) Chest(0);   /* a regular's wish, grown by you */ harvests++; seed[i] = 0; grown[i] = 0f;
            if (r > bestRank) { bestRank = r; bestKind = kind; }
            if (r > dayBest) dayBest = r;
            if (r > 0) Said("rank", r + ":" + kind);
            Drop("harvest");
            return true;
        });
        if (Has("pickup") && basket >= BasketSize) Sell();
        return n;
    }

    /// <summary>One press on a bed: pick what is ripe, else sow, else water. Returns 'p', 's', 'w' or '-'.</summary>
    public char Work(int bed)
    {
        if (Pick(bed) > 0) return 'p';
        if (Plant(bed) > 0) return 's';
        return Water(bed) > 0 ? 'w' : '-';
    }

    public const int FuelPerPass = 2;
    /// <summary>The tractor does every bed in one pass: harvest, sow and water, for fuel by the plant.</summary>
    public int TractorPass(bool byHand = true)
    {
        if (!Has("tractor")) return 0;
        int n = 0, worth = 0;
        for (int i = 0; i < Beds * Plants; i++)
        {
            bool did = false;
            if (Ripe(i) && (byHand || rank[i] < 2)) { int r = rank[i]; if (r > dayBest) dayBest = r; worth += Worth(seed[i] - 1, r); seed[i] = 0; grown[i] = 0f; did = true; }
            did |= Sow(i, false, 0); did |= Wet(i);
            if (did) n++;
        }
        if (n > 0) { Pay(n * (crew[Driver] > 0 ? 1 : FuelPerPass)); Gain(Shopped(worth)); }
        return n;
    }

    int Shopped(int worth) => Has("shop") ? Mathf.RoundToInt(worth * 1.2f) : worth;
    /// <summary>Everything carried is sold.</summary>
    public int Sell()
    {
        int c = Shopped(basketWorth) + sacks + clay * 2 + stones * 3 + roots * 4 + shell * 12 + parts * 10;
        basket = basketWorth = sacks = clay = stones = roots = shell = parts = 0;
        Gain(c); if (c > 0) Said("sold", c.ToString());
        return c;
    }
    public bool Carrying => basket + sacks + clay + stones + roots + shell + parts > 0;

    // ---------------- drops and chests ----------------
    public void Drop(string from)
    {
        if (!chance) return;
        bool rare = ++dropDry >= DropPity || rng.NextDouble() < 0.01;
        if (rare) { dropDry = 0; Rare(); return; }
        if (rng.NextDouble() >= 0.08) return;
        switch (rng.Next(4))
        {
            case 0: int k = 0; for (int i = 1; i < Seeds.Length; i++) if (Open(i) && rng.Next(3) == 0) k = i; bag[k]++; Said("drop", "Seeds"); break;
            case 1: compost++; Said("drop", "Compost"); break;
            case 2: Gain(5 + step); Said("drop", "Coins"); break;
            default: parts++; Said("drop", "Old part"); break;
        }
    }
    void Rare()
    {
        int r = rng.Next(RareDrops.Length);
        if (r == 0) { int best = 0; for (int i = 0; i < Seeds.Length; i++) if (Open(i)) best = i; savedKind = best; savedCount = 3; savedBonus = 8; }
        else if (r == 1) goldParts++; else if (r == 2) skinParts++; else decor++;
        dayRare++; Said("raredrop", RareDrops[r]);
    }

    public void Chest(int tier) { chests[tier]++; Said("chest", Chests[tier]); }
    public int ChestWaiting { get { int t = 3; while (t >= 0 && chests[t] == 0) t--; return t; } }
    /// <summary>Open the best chest waiting. Returns its tier (-1 none).</summary>
    public int OpenChest()
    {
        int t = ChestWaiting; if (t < 0) return -1;
        chests[t]--; Gain(ChestCoins[t]); compost += t + 1;
        var st = Stock(day); bag[st[st.Count - 1]] += ChestSeeds[t];
        if (chance && rng.NextDouble() < ChestRare[t]) Rare();
        return t;
    }

    // ---------------- the buried plot ----------------
    public int SweepWidth => Has("blade") ? 7 : Has("sweeper") ? 5 : Has("shovel") ? 3 : Has("broom") ? 2 : 1;
    public int SackSize => Has("blade") ? 200 : Has("sweeper") ? 100 : Has("barrow") ? 60 : Has("shovel") ? 25 : Has("broom") ? 16 : 10;
    public float Cleared { get { int n = 0; for (int i = 0; i < land.Length; i++) if (land[i] == 0) n++; return n / (float)land.Length; } }
    public bool LandDone => landSeen >= 4;
    public static readonly string[] LandFinds = { "Old stone path", "Buried well", "Old tractor", "Old mosaic" };

    /// <summary>One stroke of the tool around a cell. Returns the sand units taken.</summary>
    public int Sweep(int x, int y)
    {
        int w = SweepWidth, n = 0;
        for (int dy = 0; dy < w; dy++)
            for (int dx = 0; dx < w; dx++)
            {
                int cx = x - (w - 1) / 2 + dx, cy = y - (w - 1) / 2 + dy;
                if (cx < 0 || cy < 0 || cx >= Land || cy >= Land || sacks >= SackSize) continue;
                int i = cy * Land + cx; if (land[i] <= 0) continue;
                int take = Has("shovel") ? land[i] : 1;
                land[i] -= take; sacks += take; n += take;
            }
        while (landSeen < 4 && Cleared >= (landSeen + 1) * 0.25f - 0.001f)
        {
            Said("find", LandFinds[landSeen]); Chest(landSeen); landSeen++;
        }
        if (n > 0) { Worked(n); Drop("sand"); }
        return n;
    }

    // ---------------- the pit ----------------
    public bool PitOpen => step >= 4 || !small;
    public int BagSize => 8 << bagLevel;
    public int Bag => clay + stones + roots + shell;
    public bool AtMystery => depth >= MysteryDepth;
    public bool Dark => depth >= 6 && !lamp;
    void FillLayer() { for (int i = 0; i < pit.Length; i++) pit[i] = 1 + depth / 5; }

    /// <summary>One stroke in the pit. 0 = bag full, -1 = too dark.</summary>
    public int Dig()
    {
        if (Bag >= BagSize) return 0;
        if (Dark) return -1;
        int power = 1 + Mathf.Min(shovel, 2), cells = shovel >= 3 ? 3 : 1, done = 0;
        for (int i = 0; i < pit.Length && cells > 0; i++)
        {
            if (pit[i] <= 0) continue;
            pit[i] -= power; cells--; done++;
            if (pit[i] <= 0) { pit[i] = 0; Soil(); Drop("dig"); }
        }
        if (Array.TrueForAll(pit, v => v <= 0))
        {
            depth++; FillLayer(); Said("depth", depth.ToString());
            if (depth % 4 == 0) Chest(Mathf.Min(3, depth / 4 - 1));
            if (depth == 8 && !water) { water = true; Said("find", "Sweet water"); }
        }
        Worked(done);
        return done;
    }

    void Soil()
    {
        if (Bag >= BagSize) return;
        double r = chance ? rng.NextDouble() : 0.5;
        if (r < 0.04 && depth >= 2) { string f = depth >= 9 ? "Fossil" : depth >= 6 ? "Old pot" : "Old coin"; Gain(40 + depth * 5); Said("museum", f); return; }   // ancient things go to the museum
        if (depth < 3) clay++; else if (r > 0.75) roots++; else stones++;
    }

    public int Stage { get { int n = 0; foreach (var s in StrikeStages) if (strikes >= s) n++; return n; } }

    /// <summary>One careful strike on the sealed thing. 0 = enough for today or bag full.</summary>
    public int Strike(int today)
    {
        if (!AtMystery || opened) return 0;
        if (today != strikeDay) { strikeDay = today; strikesToday = 0; }
        if (strikesToday >= StrikesPerDay || Bag >= BagSize) return 0;
        int before = Stage;
        strikes++; strikesToday++;
        if (strikes % 3 == 0) shell++;
        if (Stage != before)
        {
            Said("stage", Stage.ToString());
            if (Stage == StrikeStages.Length) { opened = true; Chest(3); Said("find", "The wonder"); }
        }
        Worked(1);
        return 1;
    }

    public static readonly int[] ShovelCost = { 150, 500, 1500 }, BagCost = { 100, 300, 900 };
    public const int LampCost = 250, LiftCost = 400;
    public bool BuyPit(string what)
    {
        if (what == "shovel" && shovel < 3 && Pay(ShovelCost[shovel])) shovel++;
        else if (what == "bag" && bagLevel < 3 && Pay(BagCost[bagLevel])) bagLevel++;
        else if (what == "lamp" && !lamp && Pay(LampCost)) lamp = true;
        else if (what == "lift" && !lift && Pay(LiftCost)) lift = true;
        else return false;
        return true;
    }

    // ---------------- farm shop ----------------
    public static readonly float[] PriceMul = { 0.85f, 1f, 1.25f }, BuyChance = { 1f, 0.85f, 0.55f };
    public static readonly string[] PriceName = { "Cheap", "Fair", "High" };
    public int ShelfCount => 2 + Licence + shelfLevel;
    public int ShelfSize => cooler ? 40 : 20;
    public static readonly int[] ShelfCost = { 300, 600, 1200 };
    public const int CoolerCost = 700, SignCost = 500, CashierCost = 1500;
    public bool BuyShop(string what)
    {
        if (what == "shelf" && shelfLevel < 3 && Pay(ShelfCost[shelfLevel])) shelfLevel++;
        else if (what == "cooler" && !cooler && Pay(CoolerCost)) cooler = true;
        else if (what == "sign" && !sign && Pay(SignCost)) sign = true;
        else if (what == "cashier" && !cashier && Pay(CashierCost)) cashier = true;
        else return false;
        return true;
    }

    /// <summary>Put goods on the shelves (tops up, or takes a free shelf). Returns how much was taken.</summary>
    public float Shelve(string good, float have, float unitPrice)
    {
        var s = shelves.Find(x => x.good == good);
        float took = Mathf.Floor(Mathf.Min(have, ShelfSize - (s != null ? s.amount : 0f)));
        if (took < 1f || (s == null && shelves.Count >= ShelfCount)) return 0f;
        if (s == null) shelves.Add(s = new Shelf { good = good });
        s.price = unitPrice; s.amount += took;
        return took;
    }

    /// <summary>One customer at the counter. Returns the coins paid (0 = looked and left).</summary>
    public int Customer()
    {
        if (shelves.Count == 0) return 0;
        var s = shelves[rng.Next(shelves.Count)];
        if (chance && rng.NextDouble() > BuyChance[price]) { Said("customer", "0"); return 0; }
        float n = Mathf.Min(s.amount, 4f);
        int c = Mathf.Max(1, Mathf.RoundToInt(n * s.price * PriceMul[price]));
        s.amount -= n; if (s.amount <= 0f) shelves.Remove(s);
        Gain(c); Said("customer", c.ToString());
        return c;
    }

    public static bool Rush(float dayProgress) => dayProgress > 0.6f && dayProgress < 0.72f;

    // ---------------- crew ----------------
    public bool CanHire(int r) => Has("shop") && crew[r] == 0 && Licence >= CrewLicence[r] && (r != Driver || Has("tractor"));
    public bool Hire(int r) { if (!CanHire(r) || !Pay(HireCost[r])) return false; crew[r] = 1; Said("hired", r.ToString()); return true; }
    public bool Train(int r) { if (crew[r] < 1 || crew[r] > 2 || !Pay(TrainCost[crew[r] - 1])) return false; crew[r]++; return true; }
    /// <summary>Next plot (anywhere, bed 1, bed 2...).</summary>
    public void Assign(int r) { crewAt[r] = crewAt[r] + 1 >= Beds ? -1 : crewAt[r] + 1; }
    public float CrewEvery(int r) => (r == Driver ? 60f : r == Stocker || r == Sweeper ? 10f : 6f) / Mathf.Max(1, crew[r]);

    bool First(int r, Func<int, bool> act)
    {
        int from = crewAt[r] < 0 ? 0 : crewAt[r] * Plants, to = crewAt[r] < 0 ? Beds * Plants : from + Plants;
        for (int i = from; i < to; i++) if (act(i)) return true;
        return false;
    }

    /// <summary>One job of a hired hand. They leave rare plants, drops and chests to the farmer.</summary>
    public bool CrewJob(int r)
    {
        switch (r)
        {
            case Planter: return First(r, i => Sow(i, false, crew[r]));
            case Waterer: return First(r, Wet);
            case Picker: return First(r, i => { if (!Ripe(i) || rank[i] >= 2) return false; int c = Worth(seed[i] - 1, rank[i]); seed[i] = 0; grown[i] = 0f; Gain(Shopped(c)); return true; });
            case Sweeper:
                for (int i = 0; i < land.Length; i++) if (land[i] > 0) { land[i]--; Gain(1); return true; }
                return false;
            case Driver: return TractorPass(false) > 0;
            default: return false;   // stocker and cashier work in Tick and the shop
        }
    }

    /// <summary>A new morning: the seed seller's stock changes and a regular asks for a crop.</summary>
    public void NewDay(int today)
    {
        day = today; daySold = dayBest = dayRare = dayWages = 0;
        var st = Stock(today); wishKind = st[new System.Random(today * 31 + 5).Next(st.Count)]; wishLeft = 6;
    }

    // ---------------- eggs ----------------
    public bool BuyEgg() { if (egg >= 0f || !Pay(EggPrice)) return false; egg = HatchSeconds; return true; }

    // ---------------- time ----------------
    public void Tick(float dt, float dayProgress, bool shopSeen)
    {
        for (int i = 0; i < Beds * Plants; i++)
        {
            if (seed[i] == 0) continue;
            if (grown[i] <= 0f && (Has("drip") || water && i / Plants == 0)) grown[i] = 0.01f;
            if (grown[i] > 0f && !Ripe(i)) grown[i] += dt;
        }
        for (int r = 0; r < Crew; r++)
        {
            if (crew[r] == 0 || (crewTimer[r] -= dt) > 0f) continue;
            crewTimer[r] = CrewEvery(r);
            CrewJob(r);
        }
        if (shelves.Count > 0 && (shopSeen || cashier || crew[Cashier] > 0))
        {
            custTimer -= dt * (Rush(dayProgress) ? 2f : 1f) * (sign ? 1.5f : 1f) * (1f + 0.2f * crew[Cashier]);
            if (custTimer <= 0f) { custTimer = 12f; Customer(); }
        }
        if (egg > 0f) { egg -= dt; if (egg <= 0f) { egg = -1f; int b = chance ? rng.Next(Breeds.Length) : 0; chicks++; Said("chick", Breeds[b]); } }
    }
}
