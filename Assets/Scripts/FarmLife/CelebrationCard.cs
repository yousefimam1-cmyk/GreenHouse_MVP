using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Non-blocking celebration card at the top of the screen (level up, mastery star, heart event, festival, daily gift).
/// Two short lines (a name, what it brings): the long story is in the Farm life journal. Cards queue up and each stays
/// ~5 s (unscaled time), after the day card and before the messages; it never takes input, so play goes on underneath.
/// </summary>
public class CelebrationCard : MonoBehaviour
{
    public static CelebrationCard Instance { get; private set; }
    public const float Seconds = 5f;
    /// <summary>A card is on the screen.</summary>
    public static bool Showing => Instance != null && Instance.left > 0f && Instance.canvas != null && Instance.canvas.enabled && Instance.canvas.gameObject.activeSelf;
    /// <summary>Words on it now.</summary>
    public static int Words => Showing ? HudText.Words(Instance.text.text) : 0;

    private class Item { public string title, body, footer; }
    private readonly Queue<Item> queue = new Queue<Item>();
    private Canvas canvas;
    private TextMeshProUGUI text;
    private float left;

    /// <summary>Title / body of the card on screen (unshaped), for tests and logs.</summary>
    public string Current { get; private set; } = "";
    public int Queued => queue.Count;
    /// <summary>Every card shown since start (unshaped titles), newest last. For tests.</summary>
    public static readonly List<string> History = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { History.Clear(); }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Show(string title, string body, string footer)
    {
        if (Instance == null)
        {
            var host = GameManager.Instance != null ? GameManager.Instance.transform : null;
            var go = new GameObject("Celebration Card");
            if (host != null) go.transform.SetParent(host, false);
            go.AddComponent<CelebrationCard>();
        }
        History.Add(title);
        if (History.Count > 500) History.RemoveAt(0);
        Instance.queue.Enqueue(new Item { title = title, body = body, footer = footer });
        if (Instance.left <= 0f) Instance.Next();
    }

    private void Build()
    {
        if (canvas != null) return;
        canvas = MenuKit.Canvas("Celebration Card UI", transform, 70);
        var panel = MenuKit.Panel("Card", canvas.transform, 520f);
        panel.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1f);
        TopStack.Add(panel, 1);
        text = MenuKit.Text(panel, UiTheme.Body, UiTheme.Text);
        canvas.gameObject.SetActive(false);
    }

    private void Next()
    {
        if (queue.Count == 0) { left = 0f; Current = ""; if (canvas != null) canvas.gameObject.SetActive(false); return; }
        Build();
        var it = queue.Dequeue();
        Current = it.title + "\n" + it.body + (string.IsNullOrEmpty(it.footer) ? "" : "\n" + it.footer);
        Loc.ApplyFont(text);
        text.alignment = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        string body = HudText.Short(Loc.Display(it.body), 7);
        text.text = "<size=112%><color=" + UiTheme.AccentHex + "><b>" + HudText.Short(Loc.Display(it.title), 5) + "</b></color></size>" + (body == "" ? "" : "\n" + body);
        canvas.gameObject.SetActive(true);
        left = Seconds;
    }

    private void Update()
    {
        if (left <= 0f) return;
        bool covered = (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || (DaySummary.Instance != null && DaySummary.Instance.IsOpen);   // waits behind an open panel instead of lying over its title
        if (canvas != null && canvas.enabled == covered) canvas.enabled = !covered;
        if (covered) return;
        left -= Time.unscaledDeltaTime;
        if (left <= 0f) Next();
    }

    /// <summary>Hide the current card now (photo mode, tests).</summary>
    public void Skip() { left = 0f; Next(); }
}
