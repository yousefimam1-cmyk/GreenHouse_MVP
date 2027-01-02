using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityRoom
{
    /// <summary>Goal bar, coins, crosshair with hint, toasts. Builds itself on first use; Menu comes with it.</summary>
    public class Hud : MonoBehaviour
    {
        public static readonly Color Glass = new Color(.055f, .14f, .11f, .84f);
        public static readonly Color Ink = new Color(.95f, .93f, .87f, 1f);
        public static readonly Color Brass = new Color(.78f, .62f, .32f, 1f);

        static Hud instance;
        static Font font;
        static Sprite round, dot;

        RectTransform canvas, goalFill;
        GameObject goalBox, coinBox, hintBox, cross, toasts;
        Text goalText, coinText, hintText;
        string goal, hint;
        float goalNow, goalTarget;
        int coins;
        readonly List<(CanvasGroup group, float until)> live = new List<(CanvasGroup, float)>();

        /// <summary>The next goal and how far along it is, 0..1.</summary>
        public static void Goal(string text, float progress)
        {
            var h = Ensure();
            h.goalTarget = Mathf.Clamp01(progress);
            if (h.goal == text) return;
            h.goal = text;
            h.goalNow = 0;
            h.goalText.text = Strings.Show(text, 48);
            h.goalBox.SetActive(!string.IsNullOrEmpty(text));
        }

        public static void Coins(int amount)
        {
            var h = Ensure();
            h.coins = amount;
            h.coinText.text = amount.ToString();
        }

        /// <summary>Line under the crosshair; null or empty hides it. Cheap to call every frame.</summary>
        public static void Hint(string text)
        {
            var h = Ensure();
            if (h.hint == text) return;
            h.hint = text;
            h.hintBox.SetActive(!string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) Fit(h.hintBox, h.hintText, Strings.Show(text));
        }

        public static void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var h = Ensure();
            if (h.live.Count >= 3) h.Drop(0);
            var box = Panel(h.toasts.transform, "Toast", Vector2.zero, new Vector2(300, 52));
            var label = Label(box.transform, 26, TextAnchor.MiddleCenter);
            box.AddComponent<LayoutElement>();
            Fit(box, label, Strings.Show(text));
            h.live.Add((box.AddComponent<CanvasGroup>(), Time.unscaledTime + 3f));
        }

        public static Hud Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("Hud");
            instance = go.AddComponent<Hud>();
            instance.Build();
            go.AddComponent<Menu>();
            return instance;
        }

        /// <summary>Crosshair and hint are hidden while the menu is open.</summary>
        internal static void Aim(bool show)
        {
            var h = Ensure();
            h.cross.SetActive(show);
            h.hintBox.SetActive(show && !string.IsNullOrEmpty(h.hint));
        }

        void Build()
        {
            canvas = Canvas(transform, "Screen", 10);
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            goalBox = Panel(canvas, "Goal", new Vector2(.5f, 1), new Vector2(620, 88));
            Place(goalBox, new Vector2(0, -28));
            goalText = Label(goalBox.transform, 28, TextAnchor.MiddleCenter);
            Stretch(goalText.rectTransform, new Vector2(16, 24), new Vector2(-16, -6));
            var track = Box(goalBox.transform, "Track", new Color(0, 0, 0, .4f), round);
            var t = track.rectTransform;
            t.anchorMin = Vector2.zero; t.anchorMax = new Vector2(1, 0);
            t.offsetMin = new Vector2(28, 14); t.offsetMax = new Vector2(-28, 24);
            goalFill = Box(track.transform, "Fill", Brass, null).rectTransform;
            Stretch(goalFill, Vector2.zero, Vector2.zero);
            goalBox.SetActive(false);

            coinBox = Panel(canvas, "Coins", Vector2.one, new Vector2(190, 64));
            Place(coinBox, new Vector2(-32, -28));
            var coin = Box(coinBox.transform, "Coin", Brass, dot).rectTransform;
            coin.anchorMin = coin.anchorMax = new Vector2(0, .5f);
            coin.anchoredPosition = new Vector2(36, 0); coin.sizeDelta = new Vector2(32, 32);
            coinText = Label(coinBox.transform, 32, TextAnchor.MiddleRight);
            Stretch(coinText.rectTransform, new Vector2(60, 0), new Vector2(-22, 0));
            coinText.text = "0";

            var c = Box(canvas, "Crosshair", new Color(Ink.r, Ink.g, Ink.b, .8f), dot);
            c.rectTransform.sizeDelta = new Vector2(7, 7);
            cross = c.gameObject;

            hintBox = Panel(canvas, "Hint", new Vector2(.5f, .5f), new Vector2(300, 48));
            Place(hintBox, new Vector2(0, -70));
            hintText = Label(hintBox.transform, 26, TextAnchor.MiddleCenter);
            hintBox.SetActive(false);

            toasts = new GameObject("Toasts", typeof(RectTransform), typeof(VerticalLayoutGroup));
            var r = (RectTransform)toasts.transform;
            r.SetParent(canvas, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 0);
            r.anchoredPosition = new Vector2(0, 80); r.sizeDelta = new Vector2(900, 240);
            var v = toasts.GetComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.LowerCenter; v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;

            Strings.Changed += Relabel;
        }

        void Relabel()
        {
            goalText.text = Strings.Show(goal, 48);
            if (!string.IsNullOrEmpty(hint)) Fit(hintBox, hintText, Strings.Show(hint));
        }

        void OnDestroy() { Strings.Changed -= Relabel; }

        void Drop(int i)
        {
            live[i].group.gameObject.SetActive(false);
            Destroy(live[i].group.gameObject);
            live.RemoveAt(i);
        }

        void Update()
        {
            goalNow = Mathf.MoveTowards(goalNow, goalTarget, Time.unscaledDeltaTime * .8f);
            goalFill.anchorMax = new Vector2(goalNow, 1);
            for (int i = live.Count - 1; i >= 0; i--)
            {
                float left = live[i].until - Time.unscaledTime;
                live[i].group.alpha = Mathf.Clamp01(left * 2);
                if (left <= 0) Drop(i);
            }
        }

        // ---- shared UI building blocks (also used by Menu) ----

        internal static RectTransform Canvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = .5f;
            return (RectTransform)go.transform;
        }

        internal static Image Box(Transform parent, string name, Color color, Sprite sprite)
        {
            if (round == null) { round = Disc(32, 12); dot = Disc(32, 0); }
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var i = go.GetComponent<Image>();
            i.color = color;
            i.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) i.type = Image.Type.Sliced;
            i.raycastTarget = false;
            return i;
        }

        /// <summary>Dark green glass with a thin brass line on top.</summary>
        internal static GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 size)
        {
            if (round == null) { round = Disc(32, 12); dot = Disc(32, 0); }
            var i = Box(parent, name, Glass, round);
            var r = i.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.sizeDelta = size;
            var line = Box(r, "Line", Brass, null).rectTransform;
            line.anchorMin = new Vector2(0, 1); line.anchorMax = Vector2.one;
            line.offsetMin = new Vector2(14, -3); line.offsetMax = new Vector2(-14, 0);
            return i.gameObject;
        }

        internal static Text Label(Transform parent, int size, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = TheFont();
            t.fontSize = size;
            t.alignment = align;
            t.color = Ink;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; // lines are wrapped by Strings.Show
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
            return t;
        }

        static void Fit(GameObject box, Text label, string text)
        {
            label.text = text;
            var size = new Vector2(Mathf.Max(220, label.preferredWidth + 48), Mathf.Max(48, label.preferredHeight + 18));
            ((RectTransform)box.transform).sizeDelta = size;
            var e = box.GetComponent<LayoutElement>();
            if (e != null) { e.preferredWidth = size.x; e.preferredHeight = size.y; }
        }

        static void Place(GameObject go, Vector2 at) => ((RectTransform)go.transform).anchoredPosition = at;

        internal static void Stretch(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = min; r.offsetMax = max;
        }

        // Fonts installed on the machine (they cover Arabic); Unity's built-in font otherwise. No font files shipped.
        static Font TheFont()
        {
            if (font != null) return font;
            string[] wanted = { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "Noto Naskh Arabic", "DejaVu Sans" };
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
            var found = System.Array.FindAll(wanted, installed.Contains);
            if (found.Length > 0) font = Font.CreateDynamicFontFromOSFont(found, 32);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }

        // white disc; corner > 0 makes a 9-sliced rounded box
        static Sprite Disc(int n, int corner)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float radius = corner > 0 ? corner : n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    float dx = px - Mathf.Clamp(px, radius, n - radius), dy = py - Mathf.Clamp(py, radius, n - radius);
                    float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                                 Vector4.one * corner);
        }
    }
}
