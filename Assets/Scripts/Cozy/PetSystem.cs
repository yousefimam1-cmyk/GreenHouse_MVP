using UnityEngine;

/// <summary>
/// Farm pets: the AmbientLife dog becomes a saluki (سلوقي) you can pet with E once a day (hearts + a small gift:
/// seeds, feed or a few riyals), the farm cat follows you at its own distance, and a falcon perch next to the farmhouse:
/// E flies the falcon (it circles and comes back) once a day for a small reward; five flights earn the Falconer title.
/// Saved under mazraa.cozy.*.
/// Pets are set up once the player exists (not at a fixed time), and a check every 2 s keeps them there on every
/// graphics preset and density: re-created if missing (primitive stand-in when a model is missing), switched back on,
/// renderers on and never culled by stale skinned bounds, brought back next to the player when far away or off the ground.
/// </summary>
[MazraaSystem(61)]
public class PetSystem : MonoBehaviour
{
    public static PetSystem Instance;

    public GameObject Saluki { get; private set; }
    public GameObject Cat { get; private set; }
    public GameObject Perch { get; private set; }
    public bool FalconFlying => flight != null;
    public int FalconFlights => SaveData.GetInt("mazraa.cozy.falconFlights", 0);
    public bool Ready { get; private set; }
    /// <summary>Times a pet had to be re-created or brought back (tests / diagnostics).</summary>
    public int Rescues { get; private set; }

    /// <summary>Further than this from the player on foot, a pet is brought back next to you.</summary>
    public const float LeashDistance = 60f;

    /// <summary>A falcon against the eagle it shares its shape with.</summary>
    private const float FalconSize = 0.72f;
    private AnimalBody flyer;
    private GameObject perchedBird, flight;
    private float flightTime;
    private Vector3 flightCenter;
    private const float FlightSeconds = 12f;

    private void Awake() => Instance = this;
    private void Start()
    {
        InvokeRepeating(nameof(Tick), 1.5f, 0.5f);   // AmbientLife spawns the dog and cat at 1.2 s
        GameEvents.NewGameStarted += OnNewGame;
    }
    private void OnDestroy() { GameEvents.NewGameStarted -= OnNewGame; if (Instance == this) Instance = null; }

    private void OnNewGame() { if (flight != null) EndFlight(false); }

    private float checkTimer;

    private void Tick()
    {
        var player = CozyFx.Player;
        if (player == null || (!player.gameObject.activeInHierarchy && Vehicle.Current == null)) return;   // menu / loading: wait for the player
        if (!Ready)
        {
            Ready = true;
            SetupSaluki();
            SetupCat();
            BuildPerch();
            checkTimer = 0f;
        }
        FilmCheck();
        checkTimer -= 0.5f;
        if (checkTimer <= 0f) { checkTimer = 2f; KeepPetsNear(); }
    }

    private bool filming;
    /// <summary>Pets are not in films and come back at your heel afterwards.</summary>
    public void FilmCheck()
    {
        bool film = CutsceneDirector.Instance != null && CutsceneDirector.Instance.IsPlaying; if (film == filming) return;
        filming = film;
        foreach (var pet in new[] { Saluki, Cat })
        {
            if (pet == null) continue;
            var b = pet.GetComponent<AnimalBody>(); if (b != null) b.Hidden = film;
            var a = pet.GetComponent<Actor>(); if (!film && a != null && !a.Held && CozyFx.Player != null && Vehicle.Current == null) a.CatchUp(CozyFx.Player);
        }
    }

    // ---------------- keeping them visible and near

    /// <summary>Re-create missing pets, switch them back on, and bring them next to the player when lost.</summary>
    public void KeepPetsNear()
    {
        if (!Ready) return;
        if (Saluki == null || Saluki.GetComponent<Actor>() == null) { SetupSaluki(); Rescues++; }
        if (Cat == null) { SetupCat(); Rescues++; }
        if (Perch == null) BuildPerch();
        Transform leader = Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player;
        foreach (var pet in new[] { Saluki, Cat })
        {
            if (pet == null) continue;
            if (!pet.activeSelf) { pet.SetActive(true); Rescues++; }
            MakeVisible(pet);
            var held = pet.GetComponent<Actor>(); if (leader == null || held != null && held.Held) continue;
            Vector3 p = pet.transform.position, l = leader.position;
            float flat = Mathf.Sqrt((p.x - l.x) * (p.x - l.x) + (p.z - l.z) * (p.z - l.z));
            float groundY = Build.GroundY(p);
            bool lost = flat > LeashDistance || p.y < groundY - 1.5f || float.IsNaN(p.x);
            if (lost)
            {
                var a = pet.GetComponent<Actor>();
                if (a != null) a.CatchUp(leader); else pet.transform.position = Build.GroundNear(l - leader.forward * 2.5f);
                Rescues++;
            }
        }
    }

    /// <summary>Renderers on, shadows on, and skinned meshes always updated (their bounds can lag behind an animated root and get culled).</summary>
    public static void MakeVisible(GameObject pet)
    {
        var bodies = pet.GetComponentsInChildren<AnimalBody>(true); var own = bodies.Length > 0 ? bodies[0] : null;
        if (own != null) own.Refresh();   // it shows and hides its own levels of detail
        foreach (var r in pet.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || (own != null && own.Model != null && r.transform.IsChildOf(own.Model.transform))) continue;
            if (!r.enabled) r.enabled = true;
            var sk = r as SkinnedMeshRenderer;
            if (sk != null) sk.updateWhenOffscreen = true;
        }
    }

    // ---------------- saluki

    private static Actor FindPet(string modelName)
    {
        Actor any = null;
        foreach (var a in FindObjectsByType<Actor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (a == null || a.mode != ActorMode.FollowPlayer) continue;
            if (a.name == "Actor " + modelName || a.name == (modelName == "dog" ? "Saluki" : "Cat")) return a;
            if (modelName == "dog" && any == null && !a.name.ToLowerInvariant().Contains("cat")) any = a;
        }
        return any;
    }

    private Vector3 NearPlayer(Vector3 offset)
    {
        var p = CozyFx.Player;
        Vector3 at = p != null ? p.position : CozyFx.FarmStart;
        return Build.GroundNear(at + offset);
    }

    private void SetupSaluki()
    {
        Actor dog = FindPet("dog");
        bool fresh = false;
        if (dog == null)
        {
            dog = Actor.Spawn("dog", 0.9f, false, ActorMode.FollowPlayer, NearPlayer(new Vector3(2f, 0, 1f)));
            if (dog != null) dog.speed = 2.2f;
            fresh = true;
        }
        GameObject go;
        if (dog != null)
        {
            go = dog.gameObject;
            dog.IsPet = true;
            if (go.name != "Saluki" || fresh)
            {
                go.name = "Saluki";
                // Salukis are slim, long-legged sighthounds: stretch the dog model and give it a sandy coat.
                if (dog.Body == null) foreach (Transform child in go.transform) child.localScale = Vector3.Scale(child.localScale, new Vector3(0.8f, 1.15f, 1.2f));
                if (dog.Body == null) CozyFx.Tint(go, new Color(0.88f, 0.76f, 0.58f), 0.6f);
            }
        }
        else
        {
            go = new GameObject("Saluki");
            go.transform.position = NearPlayer(new Vector3(2.5f, 0, 2f));
            var body = new GameObject("Model");
            body.transform.SetParent(go.transform, false);
            var coat = Build.Mat(new Color(0.86f, 0.74f, 0.56f), 0.3f);
            Build.Part(PrimitiveType.Capsule, body.transform, new Vector3(0, 0.55f, 0), new Vector3(0.3f, 0.45f, 0.3f), coat, "Body", new Vector3(90, 0, 0));
            Build.Part(PrimitiveType.Cube, body.transform, new Vector3(0, 0.85f, 0.45f), new Vector3(0.16f, 0.18f, 0.32f), coat, "Head");
            for (int i = 0; i < 4; i++)
                Build.Part(PrimitiveType.Cube, body.transform, new Vector3(i % 2 == 0 ? -0.1f : 0.1f, 0.22f, i < 2 ? 0.28f : -0.28f), new Vector3(0.06f, 0.45f, 0.06f), coat, "Leg");
            var a = Actor.Attach(go, body, ActorMode.FollowPlayer, true);   // a stand-in still follows you
            a.speed = 2.2f; a.IsPet = true;
        }
        if (go.GetComponent<CozyProp>() == null)
            CozyFx.MakeInteractable(go, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 1.2f), SalukiPrompt, () => { if (PettedToday) SetStayHome(!StayHome); else Pet(); });
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.isTrigger = true;   // looked at and petted, never in the way
        MakeVisible(go);
        Saluki = go;
    }

    // ---------------- cat

    private void SetupCat()
    {
        Actor cat = FindPet("cat");
        if (cat == null)
        {
            cat = Actor.Spawn("cat", 0.55f, false, ActorMode.FollowPlayer, NearPlayer(new Vector3(-2f, 0, 1.5f)));
            if (cat == null)
            {
                var go = new GameObject("Cat");
                go.transform.position = NearPlayer(new Vector3(-2f, 0, 1.5f));
                var body = new GameObject("Model");
                body.transform.SetParent(go.transform, false);
                var fur = Build.Mat(new Color(0.85f, 0.55f, 0.3f), 0.2f);
                Build.Part(PrimitiveType.Capsule, body.transform, new Vector3(0, 0.2f, 0), new Vector3(0.16f, 0.2f, 0.16f), fur, "Body", new Vector3(90, 0, 0));
                Build.Part(PrimitiveType.Sphere, body.transform, new Vector3(0, 0.3f, 0.22f), Vector3.one * 0.13f, fur, "Head");
                cat = Actor.Attach(go, body, ActorMode.FollowPlayer, true);
            }
            cat.speed = 1.4f; cat.followNear = 5f;
        }
        cat.IsPet = true;
        cat.gameObject.name = "Cat";
        MakeVisible(cat.gameObject);
        Cat = cat.gameObject;
    }

    public bool PettedToday => SaveData.GetInt("mazraa.cozy.petDay", 0) == CozyFx.Today;

    private string SalukiPrompt() => !PettedToday ? Loc.T("[E] Pet the saluki") : StayHome ? Loc.T("[E] Call the pets along") : Loc.T("[E] Tell the pets to stay home");

    // ---------------- on foot, riding along, or waiting at the farm gate

    public enum Ride { Foot, Home, Bed, Cab }
    public bool StayHome => SaveData.GetInt("mazraa.cozy.petsStay", 0) == 1;
    public void SetStayHome(bool stay)
    {
        SaveData.SetInt("mazraa.cozy.petsStay", stay ? 1 : 0); SaveData.Save();
        CozyFx.Alert(Loc.T(stay ? "The pets will wait at the farm gate" : "The pets come along"));
    }
    private readonly Ride[] rides = new Ride[2]; private readonly float[] hop = new float[2]; private readonly Vector3[] hopFrom = new Vector3[2];
    private Vector3 gate; private bool gateKnown; private const float HopSeconds = 0.45f;
    /// <summary>What the dog (0) or the cat (1) is doing (tests).</summary>
    public Ride RideOf(int pet) => rides[pet];
    public Vector3 GateSpot(int pet)
    {
        if (!gateKnown) { gate = PlayerSpot.Gate(CozyFx.FarmStart); gateKnown = true; }
        return Build.GroundNear(gate + new Vector3(pet == 0 ? 1.2f : -1.2f, 0f, 0f));
    }

    private void LateUpdate()
    {
        if (!Ready) return;
        Carry(0, Saluki); Carry(1, Cat);
    }

    private static float Flat2(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }

    private void Carry(int i, GameObject pet)
    {
        var a = pet != null ? pet.GetComponent<Actor>() : null; var p = CozyFx.Player; if (a == null || p == null) return;
        var v = Vehicle.Current; var was = rides[i]; var now = Ride.Foot;
        if (StayHome) now = Ride.Home;
        else if (v != null)
        {
            string kind = v.Def != null ? v.Def.kind : "";
            now = v.cargoRoot != null ? Ride.Bed : kind == "car" || kind == "van" || kind == "bus" || kind == "tuktuk" ? Ride.Cab : Ride.Home;
            if (now != Ride.Home && was != now && Flat2(pet.transform.position, v.transform.position) > 900f) now = Ride.Home;   // too far to jump in
        }
        else if (AnimalRide.Riding || was == Ride.Home && Flat2(pet.transform.position, p.position) > 225f) now = Ride.Home;   // waits at the gate until you come by
        if (now != was)
        {
            rides[i] = now; hopFrom[i] = pet.transform.position;
            hop[i] = now == Ride.Bed || was == Ride.Bed ? HopSeconds : 0f;
            if (now == Ride.Foot && was == Ride.Cab) a.CatchUp(p);
        }
        a.Held = now != Ride.Foot || hop[i] > 0f;
        var body = a.Body;
        if (body != null) { body.Carried = now == Ride.Bed || now == Ride.Cab; body.OnGround = !body.Carried && hop[i] <= 0f; body.Hidden = now == Ride.Cab || filming; }
        if (now == Ride.Home)
        {
            Vector3 spot = GateSpot(i);
            if (Flat2(pet.transform.position, spot) > 0.09f && (v != null ? Flat2(pet.transform.position, v.transform.position) : Flat2(pet.transform.position, p.position)) > 1600f) pet.transform.position = spot;   // out of sight: already there
            a.RunTo(spot, 6f);
            return;
        }
        if (!a.Held) return;
        if (now == Ride.Cab) { pet.transform.position = v.transform.position; return; }
        Vector3 to = now == Ride.Bed ? v.cargoRoot.TransformPoint(new Vector3(i == 0 ? -0.4f : 0.4f, 0.05f, i == 0 ? -0.2f : 0.25f)) : Build.GroundNear(a.HeelSpot(p));
        if (hop[i] > 0f)
        {
            hop[i] -= Time.deltaTime; float t = 1f - Mathf.Clamp01(hop[i] / HopSeconds);
            to = Vector3.Lerp(hopFrom[i], to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
        }
        pet.transform.position = to;
        if (now == Ride.Bed) pet.transform.rotation = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f);
    }

    /// <summary>Pet the saluki: once per in-game day, hearts and a small gift. Returns false if already petted today.</summary>
    public bool Pet()
    {
        Vector3 pos = Saluki != null ? Saluki.transform.position + Vector3.up * 1.1f : CozyFx.FarmStart;
        if (PettedToday)
        {
            CozyFx.Hearts(pos);
            CozyFx.Alert(Loc.T("The saluki wags its tail. Come back tomorrow for another gift."));
            return false;
        }
        SaveData.SetInt("mazraa.cozy.petDay", CozyFx.Today);
        SaveData.Save();
        CozyFx.Hearts(pos);
        var actor = Saluki != null ? Saluki.GetComponent<Actor>() : null;
        if (actor != null) actor.React("emote-yes", 1f);
        string gift = CozyFx.RandomGift(10, 30);
        CozyFx.Alert(Loc.Display(Loc.Raw("The saluki found a gift") + ": " + gift));
        GameEvents.RaiseCustom("petSaluki", 1f);
        return true;
    }

    // ---------------- falcon ----------------

    private void BuildPerch()
    {
        var p = CozyFx.Player;
        Vector3 fwd = p != null ? Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized : Vector3.forward;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        var root = new GameObject("Falcon Perch");
        root.transform.SetPositionAndRotation(Build.GroundNear(CozyFx.FarmStart - right * 4f - fwd * 2.5f), Quaternion.LookRotation(fwd));
        var wood = Build.Mat(new Color(0.45f, 0.3f, 0.18f), 0.2f);
        Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.7f, 0), new Vector3(0.12f, 0.7f, 0.12f), wood, "Post");
        Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 1.4f, 0), new Vector3(0.08f, 0.35f, 0.08f), wood, "Bar", new Vector3(0, 0, 90));
        Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.03f, 0), new Vector3(0.7f, 0.03f, 0.7f), Build.Mat(new Color(0.75f, 0.62f, 0.42f), 0.1f), "Base");
        perchedBird = NewFalcon(root.transform, new Vector3(0, 1.48f, 0));
        SignBoard.Stand(root.transform, new Vector3(0.75f, 0f, 0f), 0f, "Falcon", 0.7f, 0.28f, 1f);
        CozyFx.MakeInteractable(root, new Vector3(0, 0.9f, 0), new Vector3(0.9f, 1.8f, 0.9f), FalconPrompt, () => FlyFalcon());
        Perch = root;
    }

    private static GameObject NewFalcon(Transform parent, Vector3 localPos)
    {
        var holder = new GameObject("Falcon");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPos;
        holder.transform.localScale = Vector3.one * FalconSize;
        var own = AnimalBody.TryAttach(holder, "eagle", 3, "falcon");
        if (own != null) { own.OnGround = false; return holder; }
        holder.transform.localScale = Vector3.one;
        // ~1 m wingspan (a 0.55 m fit made the bird a hand-sized speck on the perch); perched birds play their idle loop
        var model = Build.TryModel("eagle", holder.transform, 0.95f, 0f);
        if (model != null)
        {
            var anim = model.GetComponentInChildren<Animation>();
            if (anim != null) foreach (AnimationState st in anim) if (st.name.ToLowerInvariant().Contains("idle")) { st.wrapMode = WrapMode.Loop; anim.CrossFade(st.name, 0.1f); break; }
            MakeVisible(holder);
        }
        else
        {
            var feathers = Build.Mat(new Color(0.55f, 0.45f, 0.35f), 0.3f);
            Build.Part(PrimitiveType.Sphere, holder.transform, new Vector3(0, 0.18f, 0), new Vector3(0.22f, 0.3f, 0.22f), feathers, "Body");
            Build.Part(PrimitiveType.Sphere, holder.transform, new Vector3(0, 0.38f, 0.03f), Vector3.one * 0.14f, feathers, "Head");
            Build.Part(PrimitiveType.Cube, holder.transform, new Vector3(0, 0.37f, 0.11f), new Vector3(0.04f, 0.04f, 0.06f), Build.Mat(new Color(0.9f, 0.75f, 0.2f), 0.4f), "Beak");
        }
        return holder;
    }

    public bool FlownToday => SaveData.GetInt("mazraa.cozy.falconDay", 0) == CozyFx.Today;

    private string FalconPrompt()
    {
        if (flight != null) return Loc.T("The falcon is hunting...");
        return FlownToday ? Loc.T("The falcon is resting - fly it again tomorrow") : Loc.T("[E] Fly the falcon");
    }

    /// <summary>Send the falcon up: it circles over the farm and returns with a reward. Once per in-game day.</summary>
    public bool FlyFalcon()
    {
        if (flight != null || Perch == null) return false;
        if (FlownToday) { CozyFx.Alert(Loc.T("The falcon is resting - fly it again tomorrow")); return false; }
        SaveData.SetInt("mazraa.cozy.falconDay", CozyFx.Today);
        SaveData.Save();
        if (perchedBird != null) perchedBird.SetActive(false);
        flightCenter = Perch.transform.position;
        flight = new GameObject("Falcon (flying)");
        flight.transform.position = flightCenter + Vector3.up * 1.5f;
        flight.transform.localScale = Vector3.one * FalconSize;
        var own = AnimalBody.TryAttach(flight, "eagle", 3, "falcon");
        if (own != null) { own.OnGround = false; own.Pose.Fly = 1f; flyer = own; }
        else flight.transform.localScale = Vector3.one;
        var model = own != null ? own.Model : Build.TryModel("eagle", flight.transform, 1.1f, 0f);
        if (own != null) { }
        else if (model == null) NewFalcon(flight.transform, Vector3.zero);
        else
        {
            MakeVisible(flight);
            var anim = model.GetComponentInChildren<Animation>();
            if (anim != null) foreach (AnimationState s in anim) if (s.name.ToLowerInvariant().Contains("fly")) { s.wrapMode = WrapMode.Loop; anim.CrossFade(s.name, 0.2f); break; }
        }
        flightTime = 0f;
        CozyFx.Alert(Loc.T("The falcon takes off!"));
        return true;
    }

    private void Update()
    {
        if (flight == null) return;
        flightTime += Time.deltaTime;
        float t = flightTime / FlightSeconds;
        // up, three wide circles, then glide back down to the perch
        float climb = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((1f - t) * 4f);
        float ang = t * Mathf.PI * 6f;
        float radius = 16f * climb;
        Vector3 p = flightCenter + new Vector3(Mathf.Cos(ang) * radius, 1.5f + 14f * climb, Mathf.Sin(ang) * radius);
        Vector3 dir = p - flight.transform.position;
        flight.transform.position = p;
        if (flyer != null) { flyer.Pose.Flap = t < 0.3f || t > 0.9f ? 1f : Mathf.Sin(flightTime * 1.4f) > 0.4f ? 1f : 0.05f; flyer.Pose.Bank = -25f * climb; }
        if (dir.sqrMagnitude > 1e-4f) flight.transform.rotation = flyer != null ? Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f) : Quaternion.LookRotation(dir.normalized);
        if (flightTime >= FlightSeconds) EndFlight(true);
    }

    private void EndFlight(bool reward)
    {
        if (flight != null) Destroy(flight);
        flight = null;
        if (perchedBird != null) perchedBird.SetActive(true);
        if (!reward) return;
        int flights = FalconFlights + 1;
        SaveData.SetInt("mazraa.cozy.falconFlights", flights);
        int sar = Prices.Reward(Random.Range(20, 51));
        if (EconomyManager.Instance != null) EconomyManager.Instance.AddMoney(sar);
        string msg = Loc.Raw("The falcon is back on the perch") + "  +" + sar + " " + Loc.Raw("SAR");
        if (flights >= 5 && SaveData.GetInt("mazraa.cozy.falconer", 0) == 0)
        {
            SaveData.SetInt("mazraa.cozy.falconer", 1);
            if (EconomyManager.Instance != null) EconomyManager.Instance.AddMoney(Prices.Reward(150));
            msg = Loc.Raw("Achievement: Falconer") + "  +" + Prices.Reward(150).ToString("N0") + " " + Loc.Raw("SAR");
            CollectionBook.Record("feats", "falconer");
        }
        SaveData.Save();
        if (Perch != null) FeedbackFX.Float(Perch.transform.position + Vector3.up * 2.5f, "+" + sar + " " + Loc.Raw("SAR"), new Color(1f, 0.8f, 0.25f));
        CozyFx.Alert(Loc.Display(msg));
        GameEvents.RaiseCustom("flyFalcon", 1f);
    }

    /// <summary>For tests: finish the current flight now.</summary>
    public void LandNow() { if (flight != null) EndFlight(true); }
}
