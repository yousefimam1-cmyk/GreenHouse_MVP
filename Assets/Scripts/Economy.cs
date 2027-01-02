using System;

namespace UnityRoom
{
    /// <summary>Things that open as total sales grow, in this order.</summary>
    public enum Unlock { Shelf2, CarryTwo, Shelf3, FastPlace, TillStaff, Shelf4, CarryThree, Shelf5, Stocker, Shelf6, GrandShop }

    /// <summary>What the HUD shows. Id is stable (for translation), Text is English, Progress is 0..1.</summary>
    public struct Goal { public string Id, Text; public float Progress; }

    /// <summary>
    /// Sample-coin economy. No scene access. Game calls Tick every frame (unpaused), TakeGolden when a new pair
    /// leaves the stock box, Sell when a customer pays, and Store now and then.
    /// </summary>
    public class Economy
    {
        public const int PairPrice = 10, GoldenFactor = 10;

        // total sales that open each Unlock; CustomerInterval has one more entry (the start)
        static readonly int[] At = { 6, 22, 39, 59, 80, 106, 136, 169, 205, 244, 286 };
        static readonly float[] Interval = { 26, 22, 21, 19, 18, 15.5f, 13.5f, 12.5f, 11.5f, 10.5f, 9.5f, 9 };
        static readonly string[] Names = { "a second shelf", "carrying two boxes", "a third shelf", "faster placing",
            "a till assistant", "a fourth shelf", "carrying three boxes", "a fifth shelf", "a stock assistant", "a sixth shelf", "the grand shop" };
        const int StarEvery = 50;

        public event Action<int> CoinsChanged;
        public event Action<Unlock> Unlocked;   // not raised on load: read the properties then
        public event Action<Goal> GoalChanged;
        public event Action GoldenArrived;

        readonly SaveData data;
        readonly string path;
        readonly Random random;

        public Economy(SaveData start = null, string savePath = null, int seed = 0)
        {
            data = start ?? new SaveData();
            path = savePath;
            random = seed == 0 ? new Random() : new Random(seed);
            if (data.goldenIn <= 0 && !data.goldenReady) data.goldenIn = Next(8, 12);
        }

        /// <summary>Loads (or starts fresh) from folder, e.g. Application.persistentDataPath.</summary>
        public static Economy Open(string folder, int seed = 0)
        {
            var file = System.IO.Path.Combine(folder, Save.FileName);
            return new Economy(Save.Load(file), file, seed);
        }

        /// <summary>False if the disk refused; the game goes on.</summary>
        public bool Store() => path != null && Save.Write(path, data);

        public int Coins => data.coins;
        public int Sales => data.sales;
        public bool Has(Unlock u) => data.sales >= At[(int)u];
        public int Shelves => 1 + Count(Unlock.Shelf2, Unlock.Shelf3, Unlock.Shelf4, Unlock.Shelf5, Unlock.Shelf6);
        public int CarryCapacity => 1 + Count(Unlock.CarryTwo, Unlock.CarryThree);
        public float PlaceSeconds => Has(Unlock.FastPlace) ? .6f : 1.5f;
        public bool HasTillStaff => Has(Unlock.TillStaff);
        public bool HasStocker => Has(Unlock.Stocker);
        /// <summary>Average seconds between arriving customers.</summary>
        public float CustomerInterval => Interval[Level];
        /// <summary>Number of unlocks reached.</summary>
        public int Level { get { int n = 0; while (n < At.Length && data.sales >= At[n]) n++; return n; } }
        public bool GoldenReady => data.goldenReady;

        public Goal CurrentGoal
        {
            get
            {
                int s = data.sales, level = Level, from, to;
                string id, text;
                if (s == 0) { id = "first_sale"; text = "Make your first sale"; from = 0; to = 1; }
                else if (level < At.Length)
                {
                    id = "unlock_" + (Unlock)level; text = "Sell pairs to open " + Names[level];
                    from = level == 0 ? 1 : At[level - 1]; to = At[level];
                }
                else
                {
                    from = At[At.Length - 1] + (s - At[At.Length - 1]) / StarEvery * StarEvery; to = from + StarEvery;
                    id = "star"; text = "Earn the next shop star";
                }
                return new Goal { Id = id, Text = text, Progress = (float)(s - from) / (to - from) };
            }
        }

        public void Tick(float seconds)
        {
            if (data.goldenReady || !(seconds > 0)) return;
            data.goldenIn -= Math.Min(seconds, 1f);   // a long stall is not play time
            if (data.goldenIn > 0) return;
            data.goldenReady = true;
            GoldenArrived?.Invoke();
        }

        /// <summary>True if the pair now leaving the stock box is the golden one. Pass that flag to Sell later.</summary>
        public bool TakeGolden()
        {
            if (!data.goldenReady) return false;
            data.goldenReady = false;
            data.goldenIn = Next(12, 18);
            return true;
        }

        /// <summary>One pair paid for. Returns the coins earned.</summary>
        public int Sell(bool golden = false)
        {
            int before = Level, earned = PairPrice * (golden ? GoldenFactor : 1);
            data.coins += earned;
            data.sales++;
            CoinsChanged?.Invoke(data.coins);
            for (int i = before; i < Level; i++) Unlocked?.Invoke((Unlock)i);
            GoalChanged?.Invoke(CurrentGoal);
            return earned;
        }

        float Next(int minMinutes, int maxMinutes) => 60f * (minMinutes + (float)random.NextDouble() * (maxMinutes - minMinutes));
        int Count(params Unlock[] list) { int n = 0; foreach (var u in list) if (Has(u)) n++; return n; }
    }
}
