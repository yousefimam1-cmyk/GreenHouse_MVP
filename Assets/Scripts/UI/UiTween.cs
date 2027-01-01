using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Easing curves of the design system (pure maths, covered by the headless tests).</summary>
public static class UiEase
{
    public static float OutCubic(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
    public static float InOutSine(float t) { t = Mathf.Clamp01(t); return 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI); }
    /// <summary>Overshoots to ~1.1 and settles on 1 (pop-in of a card or a number).</summary>
    public static float OutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }
    /// <summary>A decaying wobble that starts and ends on 0 (scale punch): peak near t = 0.15.</summary>
    public static float Punch(float t)
    {
        t = Mathf.Clamp01(t);
        return Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * (1f - t);
    }
    public static float ByName(string ease, float t)
    {
        switch (ease)
        {
            case "linear": return Mathf.Clamp01(t);
            case "out": return OutCubic(t);
            default: return InOutSine(t);
        }
    }
}

/// <summary>
/// Small UI tween runner on unscaled time (plays in paused menus), with no allocation per frame and no third-party
/// dependency: fade a CanvasGroup, pop a transform, count a number up, slide a panel in. Settings > Accessibility >
/// Reduce motion: movement and scale tweens jump to their end, fades stay but are short. Created on first use.
/// </summary>
public class UiTween : MonoBehaviour
{
    private enum Kind { Fade, Pop, Count, Slide }
    private class Item
    {
        public Kind kind; public float t, dur, a, b;
        public CanvasGroup group; public Transform tr; public RectTransform rt; public TMP_Text label;
        public Vector2 fromPos, toPos; public Func<int, string> format; public Action done;
        public UnityEngine.Object owner;
    }

    private static UiTween instance;
    private readonly List<Item> items = new List<Item>();
    private readonly Stack<Item> pool = new Stack<Item>();

    /// <summary>Tweens running now (tests).</summary>
    public static int ActiveCount => instance != null ? instance.items.Count : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; }

    private static UiTween Runner
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("UiTween");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<UiTween>();
            }
            return instance;
        }
    }

    private Item Add(Kind k, UnityEngine.Object owner, float dur, Action done)
    {
        // one tween of a kind per object: a new one replaces the old one (no fighting fades)
        for (int i = items.Count - 1; i >= 0; i--)
            if (items[i].kind == k && items[i].owner == owner) { Finish(items[i], false); pool.Push(items[i]); items.RemoveAt(i); }
        var it = pool.Count > 0 ? pool.Pop() : new Item();
        it.kind = k; it.owner = owner; it.t = 0f; it.dur = Mathf.Max(0.0001f, dur); it.done = done;
        it.group = null; it.tr = null; it.rt = null; it.label = null; it.format = null;
        items.Add(it);
        return it;
    }

    public static void Fade(CanvasGroup g, float to, float dur, Action done = null)
    {
        if (g == null) { done?.Invoke(); return; }
        if (GameSettings.ReduceMotion) dur = Mathf.Min(dur, 0.1f);
        var it = Runner.Add(Kind.Fade, g, dur, done);
        it.group = g; it.a = g.alpha; it.b = to;
    }

    /// <summary>Scale punch (harvest, purchase, a number that changed). Nothing happens with Reduce motion.</summary>
    public static void Pop(Transform t, float amount = 0.08f, float dur = 0.28f)
    {
        if (t == null || GameSettings.ReduceMotion) return;
        var it = Runner.Add(Kind.Pop, t, dur, null);
        it.tr = t; it.a = amount;
    }

    /// <summary>Count a label from one value to another (money, kg). format turns the number into the shown text.</summary>
    public static void Count(TMP_Text label, int from, int to, float dur, Func<int, string> format)
    {
        if (label == null || format == null) return;
        if (GameSettings.ReduceMotion || from == to) { label.text = format(to); return; }
        var it = Runner.Add(Kind.Count, label, dur, null);
        it.label = label; it.a = from; it.b = to; it.format = format;
        label.text = format(from);
    }

    /// <summary>Slide a panel from (rest position + offset) to its rest position.</summary>
    public static void SlideIn(RectTransform rt, Vector2 offset, float dur = 0.22f)
    {
        if (rt == null || GameSettings.ReduceMotion) return;
        var it = Runner.Add(Kind.Slide, rt, dur, null);
        it.rt = rt; it.toPos = rt.anchoredPosition; it.fromPos = it.toPos + offset;
        rt.anchoredPosition = it.fromPos;
    }

    private void Update() => Step(Time.unscaledDeltaTime);

    /// <summary>Advance every tween (Update calls this; tests call it directly).</summary>
    public static void StepAll(float dt) { if (instance != null) instance.Step(dt); }

    private void Step(float dt)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i];
            if (it.owner == null) { pool.Push(it); items.RemoveAt(i); continue; }   // the object was destroyed mid-tween
            it.t += dt / it.dur;
            if (it.t >= 1f)
            {
                items.RemoveAt(i);
                Finish(it, true);
                pool.Push(it);
                continue;
            }
            Apply(it, it.t);
        }
    }

    private static void Apply(Item it, float t)
    {
        switch (it.kind)
        {
            case Kind.Fade: it.group.alpha = Mathf.Lerp(it.a, it.b, UiEase.OutCubic(t)); break;
            case Kind.Pop: { float s = 1f + it.a * UiEase.Punch(t); it.tr.localScale = new Vector3(s, s, 1f); break; }
            case Kind.Count: it.label.text = it.format(Mathf.RoundToInt(Mathf.Lerp(it.a, it.b, UiEase.OutCubic(t)))); break;
            case Kind.Slide: it.rt.anchoredPosition = Vector2.Lerp(it.fromPos, it.toPos, UiEase.OutCubic(t)); break;
        }
    }

    private static void Finish(Item it, bool callback)
    {
        if (it.owner != null)
        {
            switch (it.kind)
            {
                case Kind.Fade: it.group.alpha = it.b; break;
                case Kind.Pop: it.tr.localScale = Vector3.one; break;
                case Kind.Count: it.label.text = it.format(Mathf.RoundToInt(it.b)); break;
                case Kind.Slide: it.rt.anchoredPosition = it.toPos; break;
            }
        }
        var done = it.done; it.done = null;
        if (callback) done?.Invoke();
    }
}
