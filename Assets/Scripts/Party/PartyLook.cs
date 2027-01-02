using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>How a game looks and feels: the dressed field, the score panel and 3-2-1-GO, the result card, dust, pops and the camera nudge.</summary>
public partial class Party
{
    private static readonly Color Dust = new Color(0.78f, 0.66f, 0.46f), Gold = new Color(1f, 0.82f, 0.2f);
    private static readonly Color[] GameColour = { new Color(0.85f, 0.45f, 0.1f), new Color(0.2f, 0.5f, 0.25f), new Color(0.75f, 0.15f, 0.15f), new Color(0.15f, 0.35f, 0.65f), new Color(0.45f, 0.22f, 0.55f) };

    // ------------------------------------------------------------ the field

    private readonly List<Actor> fans = new List<Actor>();
    private float cheerIn; private bool cheering;

    private Material Paint(float r, float g, float b) => Build.Mat(new Color(r, g, b));
    private GameObject Box(Vector3 at, Vector3 size, Material m, float yaw = 0f, float roll = 0f) => Build.Part(PrimitiveType.Cube, look, at, size, m, "Part", new Vector3(0f, yaw, roll));
    private void Solid(GameObject go) => go.AddComponent<BoxCollider>();

    private void Bale(float x, float z, float yaw, bool solid)
    {
        Vector3 at = At(x, z) + Vector3.up * 0.28f;
        var b = Box(at, new Vector3(1.1f, 0.56f, 0.6f), Paint(0.83f, 0.7f, 0.38f), yaw);
        if (solid) Solid(b);
        foreach (float s in new[] { -0.28f, 0.28f }) Box(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(s, 0f, 0f), new Vector3(0.05f, 0.58f, 0.62f), Paint(0.55f, 0.36f, 0.2f), yaw);
    }

    private void Pole(Vector3 at, float height, float thick, Material m) => Build.Part(PrimitiveType.Cylinder, look, at + Vector3.up * (height * 0.5f), new Vector3(thick, height * 0.5f, thick), m, "Pole");

    /// <summary>A sagging string of coloured flags between two poles.</summary>
    private void Bunting(Vector3 a, Vector3 b)
    {
        var wood = Paint(0.5f, 0.35f, 0.2f);
        Pole(a, 3.2f, 0.12f, wood); Pole(b, 3.2f, 0.12f, wood);
        Material[] c = { Paint(0.85f, 0.2f, 0.15f), Paint(0.95f, 0.75f, 0.1f), Paint(0.15f, 0.55f, 0.3f), Paint(0.92f, 0.92f, 0.88f) };
        Vector3 d = b - a; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 90f;
        int n = Mathf.Max(2, (int)(d.magnitude / 0.8f));
        for (int i = 1; i < n; i++)
        {
            float u = i / (float)n;
            Box(Vector3.Lerp(a, b, u) + Vector3.up * (3.0f - Mathf.Sin(u * Mathf.PI) * 0.5f), new Vector3(0.28f, 0.28f, 0.02f), c[i % c.Length], yaw, 45f);
        }
    }

    private void Board(float x, float z, float yaw, string key, Color colour)
    {
        var foot = new GameObject("Game board").transform; foot.SetParent(look, false); foot.position = At(x, z);
        SignBoard.Stand(foot, Vector3.zero, yaw, key, 3.2f, 0.9f, 2.1f, colour);
    }

    private void Fan(float x, float z, float yaw, bool woman, int seed)
    {
        var a = Actor.Spawn(woman ? "Characters/character-female-b" : "Characters/character-male-a", 1.75f, true, ActorMode.Stand, At(x, z), look);
        if (a == null || a.Person == null) return;
        a.enabled = false;
        a.Person.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, woman, seed, "farmer"));
        a.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        a.Person.Play("idle", 0f);
        fans.Add(a);
    }

    private void Cheer(float dt)
    {
        if ((cheerIn -= dt) > 0f) return;
        cheering = !cheering; cheerIn = cheering ? 1.8f : 1.2f;
        foreach (var a in fans) if (a != null) { if (cheering) a.React("emote-yes", 1.8f); else a.Person.Play("idle", 0.2f); }
    }

    private void MakeLook()
    {
        lookOf = Now;
        if (look != null) Destroy(look.gameObject);
        look = null; flag = null; things.Clear(); stacks.Clear(); fans.Clear();
        if (Now == Game.None) return;
        look = new GameObject("Game " + Now).transform; look.SetParent(transform, false);
        Material white = Paint(0.94f, 0.93f, 0.9f), red = Paint(0.82f, 0.14f, 0.1f), black = Paint(0.08f, 0.08f, 0.08f), yellow = Paint(0.98f, 0.78f, 0.08f), earth = Paint(0.55f, 0.38f, 0.22f);
        // every field: bunting along the far side, bales in the corners, two neighbours cheering, its own coloured board
        for (int i = -1; i <= 0; i++) Bunting(At(i * 14f + 0.5f, 14f), At(i * 14f + 13.5f, 14f));   // behind the board, never across its name
        foreach (float x in new[] { -15f, 15f }) foreach (float z in new[] { -11.5f, 11.5f }) { Bale(x, z, 0f, false); Bale(x, z - Mathf.Sign(z) * 0.8f, 90f, false); }
        Fan(-4f, 11f, 180f, false, 7); Fan(4f, 11f, 180f, true, 12);
        Board(0f, 13f, 180f, GameNames[(int)Now], GameColour[(int)Now]);
        switch (Now)
        {
            case Game.Chickens:
                for (int i = 0; i < Chickens; i++)
                {
                    var hen = Actor.Spawn("chicken", 0.45f, false, ActorMode.Remote, At(0f, 0f), look);
                    var t = hen != null ? hen.transform : Melon(look, 0.35f);
                    if (i < Points.Count) t.position = Points[i];
                    things.Add(t);
                }
                for (float x = -13.5f; x <= 13.5f; x += 3f) { Bale(x, -10f, 0f, false); }
                break;
            case Game.Delivery:
                foreach (var b in Bumps) Build.Part(PrimitiveType.Cylinder, look, At(b, 0f) + Vector3.down * 0.55f, new Vector3(1.5f, 4.6f, 1.5f), earth, "Bump", new Vector3(90f, 0f, 0f));
                for (float x = -9f; x <= 8f; x += 2.6f) { Bale(x, -5.4f, 0f, true); Bale(x, 5.4f, 0f, true); }
                // the start arch and the finish mat
                foreach (float z in new[] { -4.6f, 4.6f }) Pole(At(-10.5f, z), 4f, 0.3f, red);
                Box(At(-10.5f, 0f) + Vector3.up * 4f, new Vector3(0.3f, 0.6f, 9.5f), yellow);
                Bunting(At(-10.5f, -4.6f), At(-10.5f, 4.6f));
                for (int i = 0; i < 6; i++) for (int k = 0; k < 8; k++) Box(At(Finish_ - 2.5f + i, -3.5f + k) + Vector3.up * 0.07f, new Vector3(1f, 0.03f, 1f), (i + k) % 2 == 0 ? white : black);
                foreach (float z in new[] { -4.6f, 4.6f }) Post(At(Finish_, z), red);
                break;
            case Game.Toss:
                float[] r = { 6.4f, 4f, 2f };
                for (int i = 0; i < 3; i++) Build.Part(PrimitiveType.Cylinder, look, Target + Vector3.up * (0.06f + i * 0.04f), new Vector3(r[i], 0.03f, r[i]), i == 1 ? white : i == 2 ? yellow : red, "Ring");
                // a standing bullseye behind, seen from the melon pile
                Vector3 back = Target + new Vector3(0f, 2.3f, 4f);
                foreach (float x in new[] { -1.5f, 1.5f }) Pole(Target + new Vector3(x, 0f, 4.15f), 2.4f, 0.16f, earth);
                for (int i = 0; i < 3; i++) Build.Part(PrimitiveType.Cylinder, look, back + Vector3.back * (i * 0.05f), new Vector3(r[i] * 0.55f, 0.04f, r[i] * 0.55f), i == 1 ? white : i == 2 ? yellow : red, "Bullseye", new Vector3(90f, 0f, 0f));
                foreach (float x in new[] { -3.6f, 3.6f }) { Post(Target + new Vector3(x, 0f, 0f), red); Bale(9.5f + x, -12f, 0f, false); }
                break;
            case Game.Football:
                foreach (float x in new[] { -14.6f, 14.6f })
                {
                    float deep = Mathf.Sign(x) * 1.4f;
                    foreach (float z in new[] { -3f, 3f }) { Pole(At(x, z), 2.8f, 0.3f, white); Pole(At(x + deep, z), 2.2f, 0.1f, white); }
                    Box(At(x, 0f) + Vector3.up * 2.8f, new Vector3(0.3f, 0.3f, 6.3f), white);
                    for (float z = -3f; z <= 3f; z += 0.75f) Box(At(x + deep, z) + Vector3.up * 1.1f, new Vector3(0.03f, 2.2f, 0.03f), white);
                    for (float y = 0.5f; y <= 2.2f; y += 0.55f) Box(At(x + deep, 0f) + Vector3.up * y, new Vector3(0.03f, 0.03f, 6f), white);
                }
                for (float z = -9f; z <= 9f; z += 1.5f) Box(At(0f, z) + Vector3.up * 0.06f, new Vector3(0.2f, 0.02f, 1f), white);
                var ball = new GameObject("Giant ball").transform; ball.SetParent(look, false); ball.position = At(0f, 0f);
                Build.Part(PrimitiveType.Sphere, ball, Vector3.up * 1.2f, Vector3.one * 2.4f, white, "Skin");
                for (int i = 0; i < 12; i++)
                {   // twelve dark patches, spread like a football's
                    float y = 1f - (i + 0.5f) / 6f, ring = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                    var n = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
                    Build.Part(PrimitiveType.Sphere, ball, Vector3.up * 1.2f + n * 1.04f, Vector3.one * 0.62f, black, "Patch");
                }
                things.Add(ball);
                break;
            case Game.Race:
                for (int i = 0; i < Flags; i++) Post(FlagAt(i), i == 0 ? Paint(0.2f, 0.65f, 0.3f) : red);
                flag = Build.Part(PrimitiveType.Sphere, look, Vector3.zero, Vector3.one * 0.7f, Build.Mat(Gold, 0.2f, 0f, new Color(1.6f, 1.2f, 0.2f)), "Next").transform;
                break;
        }
    }

    private void Post(Vector3 at, Material flagMat)
    {
        Pole(at, 2.8f, 0.14f, Paint(0.5f, 0.35f, 0.2f));
        Box(at + new Vector3(0.45f, 2.55f, 0f), new Vector3(0.9f, 0.55f, 0.05f), flagMat);
    }

    // ------------------------------------------------------------ score panel and 3-2-1-GO

    private Canvas hud; private RectTransform hudPanel;
    private TextMeshProUGUI hudName, hudScore, hudHint, hudBig;
    private int lastScore, lastLost; private Phase lastPhase; private float goFor;
    public string HudScore => hudScore != null && hudPanel.gameObject.activeSelf ? hudScore.text : "";

    private static TextMeshProUGUI Centre(Transform parent, float size, Color colour, string name)
    {
        var t = MenuKit.Text(parent, size, colour, name);
        t.alignment = TextAlignmentOptions.Center;
        return t;
    }

    private void MakeHud()
    {
        hud = MenuKit.Canvas("Party HUD", transform, 45);
        hudPanel = MenuKit.Panel("Game", hud.transform, 620f);
        hudPanel.anchorMin = hudPanel.anchorMax = hudPanel.pivot = new Vector2(0.5f, 1f);
        hudPanel.anchoredPosition = new Vector2(0f, -(UiTheme.Margin - UiTheme.ShadowInset));
        hudPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        TopStack.Add(hudPanel, 1);
        hudName = Centre(hudPanel, UiTheme.Body, UiTheme.Accent, "Name");
        hudScore = Centre(hudPanel, 56f, UiTheme.Text, "Score");
        hudHint = Centre(hudPanel, UiTheme.Small, UiTheme.TextDim, "Hint");
        hudBig = Centre(hud.transform, 180f, Gold, "Countdown");
        hudBig.rectTransform.sizeDelta = new Vector2(900f, 260f); hudBig.fontStyle = FontStyles.Bold;
    }

    private void TickHud(float dt)
    {
        if (hud == null) MakeHud();
        bool show = Running && !Busy;
        if (hudPanel.gameObject.activeSelf != show) hudPanel.gameObject.SetActive(show);
        if (lastPhase == Phase.Count && State == Phase.Play) { goFor = 0.8f; UiSounds.Play("ui_open"); }
        lastPhase = State;
        goFor -= dt;
        string big = State == Phase.Count ? NetText.I(Mathf.Clamp(Mathf.CeilToInt(Time_), 1, 3)) : State == Phase.Play && goFor > 0f ? Loc.T("GO!") : "";
        if (hudBig.gameObject.activeSelf != big.Length > 0) hudBig.gameObject.SetActive(big.Length > 0);
        if (big.Length > 0 && hudBig.text != big) { hudBig.text = big; UiSounds.Play("ui_click"); UiTween.Pop(hudBig.transform, 0.35f, 0.3f); }
        if (show)
        {
            Set(hudName, Loc.T(GameNames[(int)Now]));
            string clock = Mathf.CeilToInt(State == Phase.Play ? Time_ : Length[(int)Now]) + "s";
            string score = Now == Game.Race ? (Per.TryGetValue(Me, out int n) ? n : 0) + "/" + Flags : NetText.I(Score);
            // the score in the middle of the reading order: score first, the clock after it (mirrored in Arabic)
            Set(hudScore, Loc.IsArabic ? "<size=55%>" + clock + "</size>      " + score : score + "      <size=55%>" + clock + "</size>");
            Set(hudHint, Now == Game.Delivery && Lost > 0 ? Loc.T("Fallen: {0}", Lost) : Loc.T(Hints[(int)Now]));
        }
        if (Score > lastScore) { UiSounds.Play("boing"); UiTween.Pop(hudScore.transform, 0.3f, 0.35f); Nudge(0.5f); }
        if (Lost > lastLost) { Spilled(Lost - lastLost); Nudge(1f); }
        lastScore = Score; lastLost = Lost;
    }

    private static void Set(TextMeshProUGUI t, string s) { if (t.text != s) t.text = s; }

    private void ResultCard()
    {
        int i = (int)Now;
        string big = Now == Game.Race ? (Score > 0 ? Score + "s" : "-") : NetText.I(Score);
        string small = string.Format(Loc.Raw("Neighbour: {0}  Record: {1}"), Neighbour[i], Record) + (LastPrize > 0 ? "  +" + LastPrize + " " + Loc.Raw("SAR") : "");
        OpenMenu(Loc.Raw(GameNames[i]), new List<string> { Loc.Raw("Again") }, _ => NetActions.Do("party", "start", NetText.I(i)), big, small, "Leave", () => NetActions.Do("party", "stop"));
    }

    // ------------------------------------------------------------ juice

    private class Bit { public Transform t; public Vector3 v; public float life, max, size; public bool melon; }
    private readonly List<Bit> bits = new List<Bit>();
    private float nudge, nudgeBy;
    private Camera nudged;

    private void Puff(Vector3 at, Color c)
    {
        if (bits.Count > 60) return;
        var m = Build.Mat(c, 0f);
        for (int i = 0; i < 7; i++)
        {
            float a = i * 0.9f;
            var t = Build.Part(PrimitiveType.Sphere, transform, at, Vector3.one * 0.2f, m, "Puff").transform;
            t.position = at;
            bits.Add(new Bit { t = t, v = new Vector3(Mathf.Cos(a) * 1.3f, 0.8f + (i % 3) * 0.4f, Mathf.Sin(a) * 1.3f), life = 0.6f, max = 0.6f, size = 0.24f });
        }
    }

    /// <summary>Melons over the side: they bounce and roll away.</summary>
    private void Spilled(int count)
    {
        foreach (var kv in Per)
        {
            var s = Load_(kv.Key); if (s == null) continue;
            // over the side they go: the first smashes, the rest bounce away
            Smash.Burst(Smash.Kind.Melon, s.position + s.right * 1.2f, s.rotation, s.right * 3f - s.forward);
            if (FindPlayer() && Flat(s.position, player.position) < 12f) Smash.Laugh(s.position);
            for (int i = 1; i < Mathf.Min(count, 3); i++)
            {
                var t = Melon(transform, 0.42f); t.position = s.position + Vector3.up * 0.2f;
                bits.Add(new Bit { t = t, v = s.right * (i % 2 == 0 ? 2.2f : -2.2f) - s.forward * 1.5f + Vector3.up * 3f, life = 3.5f, max = 3.5f, size = 1f, melon = true });
            }
            Puff(s.position, Dust);
            return;
        }
    }

    private void Nudge(float by)
    {
        nudged = Camera.main;
        if (nudged == null || !nudged.enabled) foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && c.enabled) { nudged = c; break; }
        nudge = 0.25f; nudgeBy = by * GameSettings.ShakeScale;
    }

    private void TickJuice(float dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i];
            if (b.t == null || (b.life -= dt) <= 0f) { if (b.t != null) Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
            b.v.y -= (b.melon ? 9.8f : 3f) * dt;
            Vector3 p = b.t.position + b.v * dt;
            if (b.melon)
            {
                float floor = Arena.y + 0.02f;
                if (p.y < floor) { p.y = floor; b.v.y = -b.v.y * 0.35f; b.v.x *= 0.96f; b.v.z *= 0.96f; }
                b.t.Rotate(Vector3.right, 300f * dt, Space.Self);
            }
            else b.t.localScale = Vector3.one * (b.size * b.life / b.max);
            b.t.position = p;
        }
        if (nudge > 0f && (nudge -= dt) > 0f && nudged != null && nudgeBy > 0f) nudged.transform.position += Vector3.up * (Mathf.Sin(nudge * 70f) * nudge * 0.25f * nudgeBy);
    }
}
