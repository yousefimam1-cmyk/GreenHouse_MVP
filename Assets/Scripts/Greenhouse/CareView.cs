using UnityEngine;

/// <summary>
/// What the care of a smart greenhouse looks like: motor roof windows, grow lights and shade cloth, the bumblebee box
/// with its bees, and a little rail robot with a camera that marks a sick plant. It only reads the house's state, so a
/// partner's or the hired worker's action is seen the same way. Plants droop and the air shimmers when it is too hot.
/// </summary>
public class CareView : MonoBehaviour
{
    private GreenhouseManager house;
    private Transform root, lid, shade, robot, mark, shimmer, cure;
    private readonly Transform[] windows = new Transform[4], bees = new Transform[10];
    private Renderer[] lamps = new Renderer[8], cureDots;
    private Material lampOn, lampOff;
    private float open, cover, curing = -1f, slow;
    private bool hot, droop, night;
    private readonly bool[] good = new bool[CareSim.Count];
    private int treated;
    private AudioSource sound;

    /// <summary>The cure in use or next: soap spray and ladybirds take turns.</summary>
    public bool Ladybirds => (treated & 1) == 0 && treated > 0;

    private static Transform Cube(Transform parent, string name, Vector3 at, Vector3 size, Material m)
    {
        var g = Build.Part(PrimitiveType.Cube, parent, at, size, m, name);
        var c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
        return g.transform;
    }

    private static Transform Empty(Transform parent, string name, Vector3 at)
    {
        var g = new GameObject(name).transform; g.SetParent(parent, false); g.localPosition = at; return g;
    }

    private void Start()
    {
        house = GetComponent<GreenhouseManager>(); var shell = GreenhouseHouse.Of(house);
        if (house == null || shell == null) { enabled = false; return; }
        root = Empty(shell, "Care", Vector3.zero);
        float ridge = GreenhouseHouse.Eave + GreenhouseHouse.Rise, w = GreenhouseHouse.HalfWidth, l = GreenhouseHouse.HalfLength;
        var frame = Build.Mat(new Color(0.75f, 0.77f, 0.8f), 0.5f, 0.6f);
        var pane = Build.Mat(new Color(0.72f, 0.86f, 0.9f), 0.8f, 0.2f);
        for (int i = 0; i < 4; i++)
        {   // hinged at the ridge, swinging up
            float side = i % 2 == 0 ? -1f : 1f, z = i < 2 ? -l * 0.45f : l * 0.45f;
            windows[i] = Empty(root, "Roof window", new Vector3(side * 0.06f, ridge + 0.04f, z));
            Cube(windows[i], "Pane", new Vector3(side * 0.55f, 0f, 0f), new Vector3(1.05f, 0.03f, 2.2f), pane);
            Cube(windows[i], "Edge", new Vector3(side * 1.09f, 0f, 0f), new Vector3(0.06f, 0.06f, 2.26f), frame);
        }
        lampOn = Build.Mat(new Color(1f, 0.62f, 0.86f), 0.3f, 0f, new Color(3.2f, 1.4f, 2.6f));
        lampOff = Build.Mat(new Color(0.55f, 0.55f, 0.58f), 0.4f, 0.3f);
        for (int i = 0; i < lamps.Length; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f, z = (i / 2 - 1.5f) * l * 0.42f;
            lamps[i] = Cube(root, "Grow light", new Vector3(side * w * 0.42f, GreenhouseHouse.Eave - 0.15f, z), new Vector3(0.22f, 0.07f, 1.6f), lampOff).GetComponent<Renderer>();
        }
        shade = Empty(root, "Shade cloth", new Vector3(-w + 0.1f, GreenhouseHouse.Eave + 0.08f, 0f));
        var cloth = Build.Mat(new Color(0.16f, 0.25f, 0.18f), 0.05f);
        for (int i = 0; i < 12; i++) Cube(shade, "Strip", new Vector3((i + 0.5f) * (w * 2f - 0.2f) / 12f, 0f, 0f), new Vector3((w * 2f - 0.2f) / 12f * 0.86f, 0.02f, l * 2f - 0.3f), cloth);

        var box = Empty(root, "Bee box", new Vector3(w - 0.35f, 1.15f, -l + 1.4f));
        Cube(box, "Box", Vector3.zero, new Vector3(0.4f, 0.3f, 0.55f), Build.Mat(new Color(0.9f, 0.7f, 0.25f), 0.2f));
        Cube(box, "Stand", new Vector3(0f, -0.65f, 0f), new Vector3(0.08f, 1f, 0.08f), frame);
        lid = Empty(box, "Lid hinge", new Vector3(0.2f, 0.16f, 0f));
        Cube(lid, "Lid", new Vector3(-0.21f, 0f, 0f), new Vector3(0.44f, 0.04f, 0.6f), Build.Mat(new Color(0.35f, 0.25f, 0.15f), 0.2f));
        var black = Build.Mat(new Color(0.08f, 0.06f, 0.04f), 0.3f); var yellow = Build.Mat(new Color(1f, 0.75f, 0.1f), 0.3f);
        for (int i = 0; i < bees.Length; i++)
        {
            bees[i] = Empty(root, "Bee", Vector3.zero);
            Cube(bees[i], "Body", Vector3.zero, new Vector3(0.05f, 0.045f, 0.075f), yellow);
            Cube(bees[i], "Stripe", Vector3.zero, new Vector3(0.053f, 0.048f, 0.022f), black);
            Cube(bees[i], "Wings", new Vector3(0f, 0.035f, 0f), new Vector3(0.1f, 0.004f, 0.035f), pane);
        }

        Cube(root, "Rail", new Vector3(0f, GreenhouseHouse.Eave - 0.45f, 0f), new Vector3(0.07f, 0.07f, l * 2f - 0.6f), frame);
        robot = Empty(root, "Rail robot", new Vector3(0f, GreenhouseHouse.Eave - 0.6f, 0f));
        Cube(robot, "Body", Vector3.zero, new Vector3(0.28f, 0.2f, 0.34f), Build.Mat(new Color(0.93f, 0.94f, 0.95f), 0.6f));
        Cube(robot, "Camera", new Vector3(0f, -0.16f, 0f), new Vector3(0.12f, 0.12f, 0.12f), black);
        Cube(robot, "Eye", new Vector3(0f, -0.23f, 0f), new Vector3(0.06f, 0.02f, 0.06f), Build.Mat(new Color(0.2f, 0.9f, 1f), 0.5f, 0f, new Color(0.3f, 1.6f, 2f)));
        mark = Empty(root, "Sick mark", Vector3.zero);
        var red = Build.Mat(new Color(0.9f, 0.15f, 0.1f), 0.3f, 0f, new Color(1.8f, 0.2f, 0.1f));
        Cube(mark, "Bang", new Vector3(0f, 0.16f, 0f), new Vector3(0.09f, 0.28f, 0.09f), red);
        Cube(mark, "Dot", new Vector3(0f, -0.06f, 0f), new Vector3(0.09f, 0.09f, 0.09f), red);

        shimmer = Empty(root, "Heat shimmer", Vector3.zero);
        var haze = Build.Mat(new Color(1f, 0.9f, 0.7f), 0.9f);
        for (int i = 0; i < 18; i++) Cube(shimmer, "Haze", new Vector3(Mathf.Sin(i * 2.4f) * w * 0.7f, i % 6 * 0.4f, (i - 8.5f) * 0.9f), new Vector3(0.22f, 0.008f, 0.008f), haze);

        cure = Empty(root, "Cure", Vector3.zero);
        cureDots = new Renderer[14];
        for (int i = 0; i < cureDots.Length; i++) cureDots[i] = Cube(cure, "Drop", Vector3.zero, Vector3.one * 0.045f, pane).GetComponent<Renderer>();
        cure.gameObject.SetActive(false);

        sound = gameObject.AddComponent<AudioSource>(); sound.spatialBlend = 1f; sound.maxDistance = 25f; sound.playOnAwake = false;
        for (int i = 1; i < CareSim.Count; i++) good[i] = house.Good((Care)i);
        open = good[(int)Care.Air] ? 1f : 0f;
        Look(); Move(0f);
    }

    /// <summary>The action the player (or worker, or partner) just did: 2 to 5 seconds of movement and its sound.</summary>
    public void Play(Care c)
    {
        if (root == null) return;
        good[(int)c] = true;
        var clip = ProceduralAudio.Get(c == Care.Air ? "engine" : c == Care.Light ? "step2" : c == Care.Bees ? "wind" : "step1");
        if (clip != null && sound != null) sound.PlayOneShot(clip, 0.5f * GameSettings.UiVolume);
        if (c == Care.Plant) { treated++; curing = 0f; cure.position = mark.position; cure.gameObject.SetActive(true);
            var m = Ladybirds ? Build.Mat(new Color(0.85f, 0.1f, 0.08f), 0.5f) : Build.Mat(new Color(0.85f, 0.95f, 1f), 0.9f);
            foreach (var r in cureDots) r.sharedMaterial = m; }
        Look();
    }

    private void Look()
    {
        float hour = TownLife.Hour; night = hour >= 18f || hour < 6f; hot = hour >= 11f && hour < 16f;
        var lamp = night && good[(int)Care.Light] ? lampOn : lampOff;
        foreach (var r in lamps) r.sharedMaterial = lamp;
        shimmer.gameObject.SetActive(hot && !good[(int)Care.Air]);
        bool tired = hot && !good[(int)Care.Air];
        if (tired != droop)
        {
            droop = tired;
            foreach (var bed in house.Cropbeds) if (bed != null && bed.foliage != null)
                foreach (var f in bed.foliage) if (f != null) f.transform.localRotation *= Quaternion.Euler(droop ? 11f : -11f, 0f, 0f);
        }
        mark.gameObject.SetActive(!good[(int)Care.Plant]);
    }

    private void Update()
    {
        if (root == null) return;
        if ((slow -= Time.deltaTime) <= 0f)
        {
            slow = 0.5f;
            for (int i = 1; i < CareSim.Count; i++) { bool now = house.Good((Care)i); if (now && !good[i]) Play((Care)i); good[i] = now; }
            Look();
        }
        var cam = Camera.main;
        if (cam == null || (cam.transform.position - root.position).sqrMagnitude < 3600f) Move(Time.deltaTime);   // nothing to see from far off
    }

    private void Move(float dt)
    {
        float t = Time.time, w = GreenhouseHouse.HalfWidth, l = GreenhouseHouse.HalfLength;
        bool air = good[(int)Care.Air] && (EventDirector.Instance == null || !EventDirector.Instance.IsClosed(house));
        open = Mathf.MoveTowards(open, air ? 1f : 0f, dt / 3f);
        for (int i = 0; i < 4; i++) windows[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -1f : 1f) * Mathf.Lerp(-4f, 32f, open));   // flat on the roof when shut, raised when open
        cover = Mathf.MoveTowards(cover, hot && good[(int)Care.Light] ? 1f : 0f, dt / 2.5f);
        shade.localScale = new Vector3(Mathf.Lerp(0.05f, 1f, cover), 1f, 1f);
        bool out_ = good[(int)Care.Bees] && !night;
        lid.localRotation = Quaternion.Euler(0f, 0f, good[(int)Care.Bees] ? -75f : 0f);
        for (int i = 0; i < bees.Length; i++)
        {
            if (bees[i].gameObject.activeSelf != out_) bees[i].gameObject.SetActive(out_);
            if (!out_) continue;
            float a = t * (0.5f + i * 0.04f) + i * 1.7f;
            var to = new Vector3(Mathf.Sin(a) * w * 0.65f, 0.9f + Mathf.Sin(a * 3.1f) * 0.25f, Mathf.Sin(a * 0.6f + i) * l * 0.75f);
            bees[i].localPosition = to; bees[i].localRotation = Quaternion.Euler(0f, a * 80f, Mathf.Sin(t * 40f + i) * 12f);
        }
        bool sick = !good[(int)Care.Plant];
        var rp = robot.localPosition;
        float goal = sick || curing >= 0f ? -l * 0.35f : Mathf.Sin(t * 0.25f) * (l - 1f);
        rp.z = Mathf.MoveTowards(rp.z, goal, dt * 1.6f); robot.localPosition = rp;
        mark.localPosition = new Vector3(-1.1f, 1.35f + Mathf.Sin(t * 4f) * 0.07f, -l * 0.35f);
        if (shimmer.gameObject.activeSelf) shimmer.localPosition = new Vector3(Mathf.Sin(t * 2f) * 0.08f, 0.8f + Mathf.Repeat(t * 0.35f, 0.9f), 0f);
        if (curing < 0f) return;
        curing += dt;
        for (int i = 0; i < cureDots.Length; i++)
        {
            float k = Mathf.Repeat(curing * 0.8f + i / (float)cureDots.Length, 1f), a = i * 2.4f;
            cureDots[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.35f * k, 0.4f - k * 0.8f, Mathf.Sin(a) * 0.35f * k);
        }
        if (curing >= 4f) { curing = -1f; cure.gameObject.SetActive(false); }
    }
}
