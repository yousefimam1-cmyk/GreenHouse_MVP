using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One short message at a time (ToastQueue) on a glass plate at the top centre: at most eight words, the whole text is in the details (hold Alt).</summary>
public class ToastView
{
    private const float MaxWidth = 820f;
    private readonly RectTransform panel;
    private readonly TextMeshProUGUI text;
    private readonly CanvasGroup group;

    public ToastView(Transform host)
    {
        var canvas = MenuKit.Canvas("Messages UI", host, 70);
        panel = MenuKit.Panel("Message", canvas.transform, 400f);
        panel.GetComponent<Image>().raycastTarget = false;
        panel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(38, 38, 26, 26);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -GameHUD.Edge);
        text = MenuKit.Text(panel, UiTheme.Body, UiTheme.Text);
        text.alignment = TextAlignmentOptions.Center;
        group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false;
        panel.gameObject.SetActive(false);
        TopStack.Add(panel, 2);
    }

    /// <summary>The words on the screen now ("" = none).</summary>
    public string Shown { get; private set; } = "";

    public void Show(string message)
    {
        Loc.ApplyFont(text);
        Shown = HudText.Short(message, HudText.MessageWords);
        text.text = UiKit.Keycaps(Glyphs.Apply(Shown));
        panel.sizeDelta = new Vector2(Mathf.Min(MaxWidth, text.GetPreferredValues(text.text).x + 84f), 0f);
        panel.gameObject.SetActive(true);
        group.DOKill();
        group.DOFade(1f, 0.15f).SetUpdate(true);
    }

    public void Hide()
    {
        Shown = "";
        group.DOKill();
        group.DOFade(0f, 0.25f).SetUpdate(true).OnComplete(() => { if (group.alpha <= 0.01f) panel.gameObject.SetActive(false); });
    }
}
