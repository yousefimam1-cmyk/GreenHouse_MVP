using System.Collections.Generic;
using UnityEngine;

public enum TouchButton
{
    None, Context, Chip0, Chip1, Chip2, Chip3, Jump, Run, Tool, Pause, View, Chat, Map,
    Gas, Reverse, HandBrake, SteerLeft, SteerRight, Exit, Wheel,
    Close, Up, Down, Left, Right, Ok, PagePrev, PageNext, ZoomIn, ZoomOut, Travel, Town,
    Ring0, Ring1, Ring2, Ring3, Ring4, Ring5, Ring6, Ring7,
}

/// <summary>Screen rectangle in pixels, origin bottom left (like touch positions).</summary>
public struct TouchRect
{
    public float x, y, w, h;
    public TouchRect(float x, float y, float w, float h) { this.x = x; this.y = y; this.w = w; this.h = h; }
    public static TouchRect Around(float cx, float cy, float w, float h) => new TouchRect(cx - w * 0.5f, cy - h * 0.5f, w, h);
    public float Right => x + w;
    public float Top => y + h;
    public Vector2 Center => new Vector2(x + w * 0.5f, y + h * 0.5f);
    public bool Contains(Vector2 p) => p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
    public TouchRect Grow(float d) => new TouchRect(x - d, y - d, w + 2f * d, h + 2f * d);
    public bool Overlaps(TouchRect o) => x < o.Right - 0.5f && o.x < Right - 0.5f && y < o.Top - 0.5f && o.y < Top - 0.5f;
    public bool Inside(TouchRect o) => x >= o.x - 0.5f && y >= o.y - 0.5f && Right <= o.Right + 0.5f && Top <= o.Top + 0.5f;
}

/// <summary>What the layout needs to know about the device.</summary>
public struct TouchScreenInfo
{
    public float width, height, dpi;
    public TouchRect safe;

    public TouchScreenInfo(float width, float height, float dpi, TouchRect safe) { this.width = width; this.height = height; this.dpi = dpi; this.safe = safe; }

    /// <summary>"-mazraa-dpi 420" on the command line: a PC window with the sizes of a phone (robot pictures). 0 = what the screen says.</summary>
    private static readonly float Dpi = DpiArg();
    private static float DpiArg() { try { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-mazraa-dpi"), d; return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out d) ? d : 0f; } catch (System.Exception) { return 0f; } }

    public static TouchScreenInfo Now()
    {
        var s = Screen.safeArea;
        return new TouchScreenInfo(Screen.width, Screen.height, Dpi > 1f ? Dpi : Screen.dpi, new TouchRect(s.x, s.y, s.width, s.height));
    }

    /// <summary>Pixels per dp. A missing or silly dpi is corrected so the short side is never outside 320..1000 dp.</summary>
    public float Density
    {
        get
        {
            float shortSide = Mathf.Max(1f, Mathf.Min(width, height));
            float d = dpi > 1f ? dpi / 160f : shortSide / 400f;
            return Mathf.Clamp(d, shortSide / 1000f, shortSide / 320f);
        }
    }
    public float ShortDp => Mathf.Min(width, height) / Density;
    public bool Tablet => ShortDp >= 600f;
    public bool Same(TouchScreenInfo o) => width == o.width && height == o.height && dpi == o.dpi && safe.x == o.safe.x && safe.y == o.safe.y && safe.w == o.safe.w && safe.h == o.safe.h;
}

public enum TouchMode { None, Walk, Drive, Menu, Panel, Map, Cinematic, Ring }

/// <summary>What the player chose in Settings > Controls (and the language side of the HUD).</summary>
public struct TouchPrefs
{
    public bool leftHanded, rtl;
    public int size;        // percent
    public int steer;       // 0 slider, 1 buttons, 2 tilt
    public int chips;       // extra actions on screen now (0..4)
    public int ring;        // items on the open ring (0..8)
    public int page;        // ring page (a new page is drawn anew)
    public bool chat, noView;
    public bool framed;     // a full-screen page whose rows and buttons are tapped themselves: no arrows, no chips over it
}

/// <summary>
/// Where every touch control goes, in pixels, for one screen, mode and hand. Sizes are in dp (1/160 inch): nothing you
/// tap is under 48 dp, everything stays inside the safe area (notch, rounded corners, gesture bar). The thumb side is
/// mirrored for left-handed players; the top strip (minimap, pause, camera) follows the language like the HUD.
/// </summary>
public class TouchLayout
{
    public const float MinTarget = 48f, Margin = 16f, Gap = 8f, MiniDp = 104f;

    public readonly TouchScreenInfo Info;
    public readonly TouchMode Mode;
    public readonly TouchPrefs Prefs;
    public TouchRect StickZone, SteerZone, StickRest, SliderRest;
    public bool HasStick, HasSlider, HasLook, HasDrag;
    public readonly List<TouchButton> Buttons = new List<TouchButton>();
    private readonly Dictionary<TouchButton, TouchRect> rects = new Dictionary<TouchButton, TouchRect>();
    private readonly float d, scale;

    public static bool Round(TouchButton b) => !(b >= TouchButton.Chip0 && b <= TouchButton.Chip3) && b != TouchButton.Gas && b != TouchButton.Reverse && b != TouchButton.Travel && b != TouchButton.Town;

    /// <summary>dp to pixels.</summary>
    public float Dp(float dp) => dp * d;
    /// <summary>A control's size: the player's size setting, a bit bigger on tablets, never under 48 dp.</summary>
    private float S(float dp) => Mathf.Max(MinTarget, dp * scale) * d;

    public TouchLayout(TouchScreenInfo info, TouchMode mode, TouchPrefs prefs)
    {
        Info = info; Mode = mode; Prefs = prefs;
        d = info.Density;
        float want = Mathf.Clamp(prefs.size <= 0 ? 100 : prefs.size, 80, 140) / 100f * (info.Tablet ? 1.15f : 1f);
        // the biggest sizes only where there is room for both thumbs
        scale = Mathf.Min(want, Mathf.Max(1f, Mathf.Min(info.safe.w / d / 640f, info.safe.h / d / 330f)));
        switch (mode)
        {
            case TouchMode.Walk: Top(); Walk(); break;
            case TouchMode.Drive: Top(); Drive(); break;
            case TouchMode.Menu: HasDrag = true; CloseButton(); Pages(); break;
            case TouchMode.Panel: HasDrag = true; CloseButton(); if (!prefs.framed) Pad(); Pages(); break;
            case TouchMode.Map: HasDrag = true; CloseButton(); MapButtons(); break;
            case TouchMode.Ring: Ring(); break;
        }
    }

    public bool TryGet(TouchButton b, out TouchRect r) => rects.TryGetValue(b, out r);
    public TouchRect Get(TouchButton b) { TouchRect r; rects.TryGetValue(b, out r); return r; }

    /// <summary>The button under a finger: a direct hit first, else the nearest one within 6 dp of its edge.</summary>
    public bool Hit(Vector2 p, out TouchButton b)
    {
        for (int i = 0; i < Buttons.Count; i++) if (rects[Buttons[i]].Contains(p)) { b = Buttons[i]; return true; }
        float best = float.MaxValue; b = TouchButton.None;
        for (int i = 0; i < Buttons.Count; i++)
        {
            var r = rects[Buttons[i]];
            if (!r.Grow(Dp(6f)).Contains(p)) continue;
            var c = r.Center; float dx = c.x - p.x, dy = c.y - p.y, q = dx * dx + dy * dy;
            if (q < best) { best = q; b = Buttons[i]; }
        }
        return b != TouchButton.None;
    }

    // ---------------------------------------------------------------- placing

    private TouchRect Safe => Info.safe;
    private TouchRect Mirror(TouchRect r) => new TouchRect(Safe.x + Safe.Right - r.Right, r.y, r.w, r.h);
    private void Put(TouchButton b, TouchRect r) { Buttons.Add(b); rects[b] = r; }
    /// <summary>x = distance of the left edge from the action thumb's side, y from the bottom (both inside the safe area).</summary>
    private TouchRect Side(float fromSide, float bottom, float w, float h)
    {
        var r = new TouchRect(Safe.Right - fromSide - w, Safe.y + bottom, w, h);
        return Prefs.leftHanded ? Mirror(r) : r;
    }
    private TouchRect Other(float fromSide, float bottom, float w, float h)
    {
        var r = new TouchRect(Safe.x + fromSide, Safe.y + bottom, w, h);
        return Prefs.leftHanded ? Mirror(r) : r;
    }
    private float M => Dp(Margin);
    private float G => Dp(Gap);

    /// <summary>Free strip at the bottom between the two thumbs while driving (x and width in pixels): the speed dial.</summary>
    public void DialGap(out float from, out float width)
    {
        TouchRect l = Prefs.steer == 1 ? Get(Prefs.leftHanded ? TouchButton.SteerLeft : TouchButton.SteerRight) : Prefs.steer == 0 ? SliderRest : Other(0f, 0f, M, M);
        TouchRect r = Get(TouchButton.Exit);
        if (Prefs.leftHanded) { var t = l; l = r; r = t; }
        from = l.Right + G; width = r.x - G - from;
    }

    /// <summary>Free strip at the bottom between the stick half and the action buttons on foot: details of the prompt.</summary>
    public void PromptGap(out float from, out float width)
    {
        TouchRect l = StickRest, r = Get(Prefs.chips >= 3 ? TouchButton.Chip2 : Prefs.chips >= 1 ? TouchButton.Chip0 : TouchButton.Jump);
        if (Prefs.leftHanded) { var t = l; l = r; r = t; }
        from = l.Right + G; width = r.x - G - from;
    }

    /// <summary>Minimap box (top, on the side the HUD leaves free).</summary>
    public TouchRect MiniRect
    {
        get
        {
            float s = Dp(MiniDp);
            var r = new TouchRect(Safe.x + G, Safe.Top - G - s, s, s);
            return Prefs.rtl ? Mirror(r) : r;
        }
    }

    private void Top()
    {
        var mini = MiniRect;
        Put(TouchButton.Map, mini);
        float s = Dp(MinTarget), x = Safe.x + G + mini.w + G, y = Safe.Top - G - s;
        foreach (var b in new[] { TouchButton.Pause, TouchButton.View, TouchButton.Chat })
        {
            if (b == TouchButton.Chat && !Prefs.chat || b == TouchButton.View && Prefs.noView) continue;
            bool upright = Info.height > Info.width;   // no room beside the map for buttons and the clock: under the map
            if (upright) y = b == TouchButton.Pause ? mini.y - G - s : y - G - s;
            var r = new TouchRect(upright ? (Prefs.rtl ? Safe.x + Safe.w - G - s : Safe.x + G) : x, y, s, s);
            Put(b, Prefs.rtl && !upright ? Mirror(r) : r);
            x += s + G;
        }
    }

    private void Chips(System.Func<int, TouchRect> at)
    {
        for (int i = 0; i < Mathf.Min(4, Prefs.chips); i++) Put(TouchButton.Chip0 + i, at(i));
    }

    private void Walk()
    {
        HasLook = HasStick = true;
        float ctx = S(84f), mid = S(56f), small = S(48f), chipW = Mathf.Max(Dp(96f), Dp(96f) * scale);
        Put(TouchButton.Context, Side(M, M, ctx, ctx));
        float col = M + ctx + G + Dp(2f);
        Put(TouchButton.Jump, Side(col, M, mid, mid));
        Put(TouchButton.Tool, Side(col, M + mid + G, mid, mid));
        float chip = col + mid + G + Dp(2f);
        Chips(i => Side(chip + (i / 2) * (chipW + G), M + (i % 2) * (small + G), chipW, small));
        Put(TouchButton.Run, Other(M, M, small, small));
        // stick: the lower part of the other half; the resting ring shows where the thumb usually lands
        float zoneW = Safe.w * 0.4f, zoneH = Mathf.Max(Dp(170f), Safe.h * 0.62f);
        var mini = MiniRect;
        if (!Prefs.rtl != Prefs.leftHanded) zoneH = Mathf.Min(zoneH, mini.y - Safe.y - Dp(4f));   // the minimap is above it
        StickZone = Other(0f, 0f, zoneW, zoneH);
        float rest = Dp(112f);
        StickRest = Other(M + small + Dp(20f), M + Dp(6f), rest, rest);
    }

    private void Drive()
    {
        HasLook = true;
        float pedalW = S(72f), small = S(48f), chipW = Mathf.Max(Dp(96f), Dp(96f) * scale);
        Put(TouchButton.Gas, Side(M, M, pedalW, Dp(112f) * scale));
        Put(TouchButton.Reverse, Side(M + pedalW + G, M, pedalW, Dp(88f) * scale));
        float a = M + 2f * (pedalW + G), b = a + small + G;
        Put(TouchButton.HandBrake, Side(a, M, small, small));
        Put(TouchButton.Wheel, Side(a, M + small + G, small, small));
        Put(TouchButton.Exit, Side(b, M, small, small));
        float h = S(64f), w = Dp(200f) * Mathf.Min(scale, 1.1f), chipsY = M;
        if (Prefs.steer == 0) { HasSlider = true; SliderRest = Other(M, M, w, h); SteerZone = Other(0f, 0f, w + 2f * M, h + M + Dp(6f)); chipsY = M + h + Dp(6f) + G; }
        else if (Prefs.steer == 1) { float s = S(72f); Put(TouchButton.SteerLeft, SteerAt(0, s)); Put(TouchButton.SteerRight, SteerAt(1, s)); chipsY = M + s + G; }
        Chips(i => Other(M + (i % 2) * (chipW + G), chipsY + (i / 2) * (small + G), chipW, small));
    }

    // left arrow always left of the right one, also when mirrored
    private TouchRect SteerAt(int i, float s)
    {
        if (Prefs.leftHanded) i = 1 - i;
        return Other(M + i * (s + Dp(16f)), M, s, s);
    }

    /// <summary>Arabic pages have their title and menu column on the right: there the buttons go left. (The list of places stays left in both languages.)</summary>
    private bool TopLeft => Prefs.rtl && (Mode == TouchMode.Panel || Mode == TouchMode.Menu);

    private void CloseButton()
    {
        float s = Dp(MinTarget);
        var r = new TouchRect(Safe.Right - G - s, Safe.Top - G - s, s, s);
        Put(TouchButton.Close, TopLeft ? Mirror(r) : r);
    }

    private void Pad()
    {
        float s = S(48f), ok = S(48f);
        Put(TouchButton.Left, Side(M + ok + s + 2f * G, M + s + G, s, s));
        Put(TouchButton.Ok, Side(M + s + G, M + s + G, ok, ok));
        Put(TouchButton.Right, Side(M, M + s + G, s, s));
        if (Prefs.leftHanded) { var l = rects[TouchButton.Left]; rects[TouchButton.Left] = rects[TouchButton.Right]; rects[TouchButton.Right] = l; }
        Put(TouchButton.Up, Side(M + s + G, M + ok + s + 2f * G, s, s));
        Put(TouchButton.Down, Side(M + s + G, M, s, s));
        float chipW = Mathf.Max(Dp(96f), Dp(96f) * scale);
        Chips(i => Other(M + (i % 2) * (chipW + G), M + (i / 2) * (s + G), chipW, s));
    }

    // next to the close button, so turning pages never covers the page
    private void Pages()
    {
        var c = rects[TouchButton.Close];
        float step = c.w + G, dir = TopLeft ? 1f : -1f;
        var near = new TouchRect(c.x + dir * step, c.y, c.w, c.h);
        var far = new TouchRect(c.x + dir * 2f * step, c.y, c.w, c.h);
        Put(TouchButton.PageNext, TopLeft ? far : near);     // the arrow pointing right is always the one on the right
        Put(TouchButton.PagePrev, TopLeft ? near : far);
    }

    private void MapButtons()
    {
        var c = rects[TouchButton.Close];
        float s = Dp(MinTarget), y = c.y;
        foreach (var b in new[] { TouchButton.ZoomIn, TouchButton.ZoomOut }) { y -= s + G; Put(b, new TouchRect(c.x, y, s, s)); }
        // place list: up / down / waypoint / fast travel, stacked at the bottom of the same column
        float by = Safe.y + G;
        foreach (var b in new[] { TouchButton.Down, TouchButton.Up }) { Put(b, new TouchRect(c.x, by, s, s)); by += s + G; }
        float side = TopLeft ? c.Right + G : c.x - G;
        Put(TouchButton.Ok, new TouchRect(TopLeft ? side : side - s, Safe.y + G, s, s));
        float tw = Dp(110f);
        Put(TouchButton.Travel, new TouchRect(TopLeft ? side + s + G : side - s - G - tw, Safe.y + G, tw, s));
        Put(TouchButton.Town, new TouchRect(TopLeft ? side + s + G + tw + G : side - s - G - tw - G - tw, Safe.y + G, tw, s));   // one press to the nearest town
    }

    private void Ring()
    {
        int n = Mathf.Clamp(Prefs.ring, 0, 8);
        if (n == 0) return;
        float s = S(60f), cx = Safe.x + Safe.w * 0.5f, cy = Safe.y + Safe.h * 0.5f;
        float need = n < 2 ? 0f : (s + Dp(6f)) / (2f * Mathf.Sin(Mathf.PI / n));
        if (n >= 7) need = Mathf.Max(need, 1.5f * s);   // the corners of the diagonal ones
        float r = Mathf.Min(Mathf.Max(need, Dp(92f)), Safe.h * 0.5f - s * 0.5f - Dp(4f));
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.PI * 0.5f - i * 2f * Mathf.PI / n;   // clock order from the top
            Put(TouchButton.Ring0 + i, TouchRect.Around(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, s, s));
        }
    }
}
