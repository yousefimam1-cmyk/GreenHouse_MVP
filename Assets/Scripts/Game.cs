using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>Starts everything: stock on the shelves, the player, customers, goals. Sample data only.</summary>
    [DefaultExecutionOrder(-100)]
    public class Game : MonoBehaviour
    {
        public static Game Me { get; private set; }
        /// <summary>Slots somebody is about to use.</summary>
        public static readonly HashSet<ShelfSlot> Claimed = new HashSet<ShelfSlot>();

        public Economy Shop { get; private set; }
        public Player Player { get; private set; }
        public readonly List<Customer> Customers = new List<Customer>();
        /// <summary>Slots of the open shelves.</summary>
        public readonly List<ShelfSlot> Slots = new List<ShelfSlot>();
        /// <summary>Who waits at the till, first one pays.</summary>
        public readonly List<Customer> Line = new List<Customer>();
        /// <summary>The customer at the till with a pair, or null. Set Served to take the payment.</summary>
        public Customer Paying => Line.Count > 0 && Line[0].Now == Customer.Step.Pay ? Line[0] : null;
        public bool Served;
        public Component MirrorUser { get; private set; }

        readonly Dictionary<Spot.Kind, Transform> spots = new Dictionary<Spot.Kind, Transform>();
        readonly List<List<ShelfSlot>> shelves = new List<List<ShelfSlot>>();
        int open; float nextVisitor = 1.5f, store = 20, stocker = 8; bool robot; Staff staff;

        public Transform Spot(Spot.Kind k) => spots[k];

        void Awake()
        {
            Me = this; Claimed.Clear();
            robot = Environment.GetCommandLineArgs().Contains("-robot");
            foreach (var s in FindObjectsByType<Spot>(FindObjectsSortMode.None)) spots[s.kind] = s.transform;
            foreach (Spot.Kind k in Enum.GetValues(typeof(Spot.Kind))) if (!spots.ContainsKey(k)) { Debug.LogError("Game: no spot " + k); enabled = false; return; }

            // one group per piece of furniture: the nearest wall shelf first, the rest by distance
            var from = spots[UnityRoom.Spot.Kind.PlayerStart].position;
            var groups = FindObjectsByType<ShelfSlot>(FindObjectsSortMode.None).GroupBy(s => s.transform.parent)
                .Select(g => g.OrderByDescending(s => s.transform.position.y).ThenBy(s => s.transform.localPosition.x).ThenBy(s => s.transform.localPosition.z).ToList()).OrderBy(g => (g[0].transform.parent.position - from).sqrMagnitude).ToList();
            var first = groups.Where(g => g.Count > 8).DefaultIfEmpty(groups.FirstOrDefault()).First();
            if (first != null) { groups.Remove(first); groups.Insert(0, first); }
            shelves.AddRange(groups);

            Shop = robot ? new Economy(null, null, 7) : Economy.Open(Application.persistentDataPath);
            if (robot) UnityEngine.Random.InitState(7);
        }

        void Start()
        {
            Hud.Ensure();
            Hud.Coins(Shop.Coins); ShowGoal();
            Shop.CoinsChanged += Hud.Coins; Shop.GoalChanged += _ => ShowGoal(); Shop.Unlocked += Opened;
            Shop.GoldenArrived += () => { Hud.Toast(Strings.T("A golden pair is in the stock box", "نظارة ذهبية في صندوق المخزون")); Sound.Play(Sound.Id.Chime, Spot(UnityRoom.Spot.Kind.StockBox).position); };
            Strings.Changed += ShowGoal;
            while (open < Mathf.Min(OpenCount, shelves.Count)) Open(open == 0 ? 1f : .6f);
            Player = Player.Create(Spot(UnityRoom.Spot.Kind.PlayerStart));
            if (Shop.HasTillStaff) staff = Staff.Create(Spot(UnityRoom.Spot.Kind.TillStaff).GetComponent<Spot>());
            for (int i = 0; i < 4; i++) Customers.Add(Customer.Create(i + 1));
        }

        int OpenCount => Shop.Has(Unlock.GrandShop) ? shelves.Count : Shop.Shelves;

        void Open(float fill)
        {
            var g = shelves[open++]; Slots.AddRange(g);
            for (int i = 0; i < g.Count; i++) if (!g[i].item && (fill >= 1 || (i * 7 + open) % 10 < fill * 10)) Put(Pair.Make((i * 5 + open * 3) % Glasses.Count), g[i]);
        }

        /// <summary>Opens and fills every shelf (pictures, tests).</summary>
        public void FillAll()
        {
            while (open < shelves.Count) Open(1);
            foreach (var s in Slots) if (!s.item && !Claimed.Contains(s)) Put(Pair.Make(UnityEngine.Random.Range(0, Glasses.Count)), s);
        }

        void Opened(Unlock u)
        {
            Hud.Toast(Strings.T("Open: ", "جديد: ") + Name(u)); Sound.Play(Sound.Id.Chime, Player.transform.position);
            while (open < Mathf.Min(OpenCount, shelves.Count)) Open(.6f);
            if (u == Unlock.TillStaff && !staff) staff = Staff.Create(Spot(UnityRoom.Spot.Kind.TillStaff).GetComponent<Spot>());
        }

        // ---------- goals ----------
        static string Name(Unlock u)
        {
            switch (u)
            {
                case Unlock.Shelf2: return Strings.T("a second shelf", "الرف الثاني");
                case Unlock.Shelf3: return Strings.T("a third shelf", "الرف الثالث");
                case Unlock.Shelf4: return Strings.T("a fourth shelf", "الرف الرابع");
                case Unlock.Shelf5: return Strings.T("a fifth shelf", "الرف الخامس");
                case Unlock.Shelf6: return Strings.T("a sixth shelf", "الرف السادس");
                case Unlock.CarryTwo: return Strings.T("carry two pairs", "حمل نظارتين");
                case Unlock.CarryThree: return Strings.T("carry three pairs", "حمل ثلاث نظارات");
                case Unlock.FastPlace: return Strings.T("faster placing", "ترتيب أسرع");
                case Unlock.TillStaff: return Strings.T("a till assistant", "مساعد الصندوق");
                case Unlock.Stocker: return Strings.T("a stock assistant", "مساعد المخزون");
                default: return Strings.T("the grand shop", "المتجر الكبير");
            }
        }

        void ShowGoal()
        {
            var g = Shop.CurrentGoal; string text = g.Text;
            if (g.Id == "first_sale") text = Strings.T("Make your first sale", "بِع أول نظارة");
            else if (g.Id == "star") text = Strings.T("Earn the next shop star", "اكسب النجمة التالية");
            else if (g.Id.StartsWith("unlock_") && Enum.TryParse(g.Id.Substring(7), out Unlock u)) text = Strings.T("Next: ", "التالي: ") + Name(u);
            Hud.Goal(text, g.Progress);
        }

        // ---------- stock ----------
        /// <summary>A new pair out of the stock box.</summary>
        public Pair NewPair() => Pair.Make(UnityEngine.Random.Range(0, Glasses.Count), Shop.TakeGolden());

        public void Put(Pair p, ShelfSlot s)
        {
            s.item = p.gameObject; s.design = p.design;
            p.transform.SetParent(null, false); p.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); Glasses.SetFold(p.gameObject, 0);
        }

        public ShelfSlot EmptySlot(bool reachable = false) => Slots.Where(s => !s.item && !Claimed.Contains(s) && (!reachable || Handy(s))).OrderBy(_ => UnityEngine.Random.value).FirstOrDefault();

        static bool Handy(ShelfSlot s) { float y = s.transform.position.y; return y > .7f && y < 1.62f; }

        /// <summary>A filled slot for a customer: at hand height, free, and no other customer right there.</summary>
        public ShelfSlot Interesting(ShelfSlot not, Vector3 from)
        {
            ShelfSlot best = null; float low = float.MaxValue;
            foreach (var s in Slots)
            {
                if (!s.item || s == not || !Handy(s) || Claimed.Contains(s)) continue;
                var at = s.transform.position + s.transform.forward * .56f; bool taken = false;
                foreach (var c in Claimed) if (c != not) { var d = c.transform.position + c.transform.forward * .56f - at; d.y = 0; if (d.magnitude < .85f) { taken = true; break; } }
                foreach (var w in Locomotion.All) { if (taken) break; var d = w.transform.position - at; d.y = 0; if (d.magnitude < .8f && (w.transform.position - from).sqrMagnitude > .01f) taken = true; }
                if (taken) continue;
                float cost = UnityEngine.Random.value * 6 + Vector3.Distance(from, at) * .4f;
                if (cost < low) { low = cost; best = s; }
            }
            return best;
        }

        public void Sold(Pair p) { Shop.Sell(p && p.golden); Served = false; Sound.Play(Sound.Id.Coin, Spot(UnityRoom.Spot.Kind.Till).position + Vector3.up); }

        // ---------- mirror and till ----------
        /// <summary>Where to stand to see the face well.</summary>
        public Vector3 MirrorStand() { var s = Spot(UnityRoom.Spot.Kind.Mirror); return s.position + s.forward * .28f; }
        public bool TakeMirror(Component who) { if (MirrorUser && MirrorUser != who) return false; MirrorUser = who; return true; }
        public void FreeMirror(Component who) { if (MirrorUser == who) MirrorUser = null; }
        public Vector3 LinePlace(int n) { var t = Spot(UnityRoom.Spot.Kind.Till); return n <= 0 ? TillEdge : t.position - t.right * (.85f * n) - t.forward * .1f; }

        /// <summary>Over the middle of the counter, where customer and assistant can both reach.</summary>
        public Vector3 HandOver => Vector3.Lerp(TillEdge, StaffEdge, .5f) + Vector3.up * 1.1f;
        /// <summary>Customer side and staff side, close to the counter.</summary>
        public Vector3 TillEdge { get { var t = Spot(UnityRoom.Spot.Kind.Till); return t.position + t.forward * .22f; } }
        public Vector3 StaffEdge { get { var t = Spot(UnityRoom.Spot.Kind.TillStaff); return t.position + t.forward * .26f; } }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            Shop.Tick(dt);
            if ((store -= dt) < 0) { store = 20; Shop.Store(); }
            if ((nextVisitor -= dt) < 0) { nextVisitor = Send() ? Shop.CustomerInterval * UnityEngine.Random.Range(.6f, 1.3f) * (robot ? .3f : 1) : 1; }
            if (Shop.HasStocker && (stocker -= dt) < 0)
            {
                stocker = 8; var s = EmptySlot();
                if (s) { Put(NewPair(), s); Sound.Play(Sound.Id.Place, s.transform.position); }
            }
        }

        bool Send()
        {
            var c = Customers.Where(x => x.Now == Customer.Step.Away && !x.gameObject.activeSelf).OrderBy(_ => UnityEngine.Random.value).FirstOrDefault();
            if (!c) return false;
            float side = UnityEngine.Random.value < .5f ? -4 : 4;
            for (int i = 0; i < 2; i++, side = -side)
            {
                var at = new Vector3(side, 0, -3);
                if (Locomotion.All.Any(l => (l.transform.position - at).magnitude < 1.2f)) continue;
                c.Begin(at, new Vector3(-side, 0, -3)); return true;
            }
            return false;
        }

        void OnApplicationQuit() => Shop?.Store();
        void OnDestroy() { Strings.Changed -= ShowGoal; if (Me == this) Me = null; }
    }
}
