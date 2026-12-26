using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>Game-feel feedback driven by GameEvents: floating "+72 kg" text and a pop on harvested plants.</summary>
public class FeedbackFX : MonoBehaviour
{
    private void OnEnable()
    {
        GameEvents.Harvested += OnHarvest;
        GameEvents.Delivered += OnDelivered;
    }

    private void OnDisable()
    {
        GameEvents.Harvested -= OnHarvest;
        GameEvents.Delivered -= OnDelivered;
    }

    private void OnHarvest(Cropbed bed, float kg)
    {
        if (bed == null) return;
        Float(bed.transform.position + Vector3.up * 1.6f, "+" + kg.ToString("F0") + " " + Loc.Raw("kg"), UiTheme.Good);
        if (GameSettings.ReduceMotion) return;   // no scale punch
        bed.transform.DOKill(true);
        bed.transform.DOPunchScale(Vector3.one * 0.06f, 0.35f, 6, 0.6f);
    }

    private void OnDelivered(float kg, int money)
    {
        var truck = FarmTruck.Instance;
        if (truck != null) Float(truck.transform.position + Vector3.up * 3f, "+" + money.ToString("N0") + " " + Loc.Raw("SAR"), UiTheme.Accent);   // the map's currency, in the player's language
    }

    public static void Float(Vector3 pos, string text, Color color)
    {
        var go = new GameObject("Float Text");
        go.transform.position = pos;
        var t = go.AddComponent<TextMeshPro>();
        Loc.ApplyFont(t);
        t.text = Loc.Display(text);   // Arabic units ("كجم", the map's currency) need shaping and the Arabic font
        t.fontSize = 5f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        Loc.ExcludeFromScene(t);
        go.AddComponent<Billboard>().keepText = true;
        if (!GameSettings.ReduceMotion) go.transform.DOMoveY(pos.y + 1.8f, 1.4f).SetEase(Ease.OutCubic);   // Reduce motion: it only fades
        t.DOFade(0f, 1.4f).SetEase(Ease.InQuad).OnComplete(() => Destroy(go));
    }
}
