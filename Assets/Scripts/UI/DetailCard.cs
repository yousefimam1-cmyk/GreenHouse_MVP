using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The far side of a page: one big picture (a photo, the map, the thing itself or its icon), its name, a few facts as
/// lines or bars, and if wanted a gallery of small pictures or a text to read. Used by the farm pages, the menu and the
/// book. Keeps its objects: a refresh only writes texts.
/// </summary>
public class DetailCard
{
    public readonly RectTransform root;
    private readonly RectTransform factBox;
    private readonly Image plate, art, artIcon, glow;
    private readonly RawImage photo;
    private readonly TextMeshProUGUI eyebrow, name, words;
    private readonly List<Image> factIcon = new List<Image>(); private readonly List<TextMeshProUGUI> factText = new List<TextMeshProUGUI>(); private readonly List<RectTransform> factFill = new List<RectTransform>(), factTrack = new List<RectTransform>();
    private readonly List<Image> tile = new List<Image>(), tileArt = new List<Image>(), tileIcon = new List<Image>();
    public const float FactH = 48f, Pad = UiTheme.S6;
    /// <summary>The picture (the map puts pins on it).</summary>
    public RectTransform PhotoRect => photo.rectTransform;

    public DetailCard(Transform parent)
    {
        root = MenuKit.Rect("Card", parent, typeof(Image)); var bg = root.GetComponent<Image>(); UiKit.Plate(bg, UiTheme.Row); bg.raycastTarget = false;
        plate = UiKit.Plate(root, "Plate", UiTheme.Raised);
        glow = MenuKit.Rect("Glow", root, typeof(Image)).GetComponent<Image>(); glow.raycastTarget = false; glow.sprite = UiKit.Kit("glow"); glow.color = new Color(1f, 1f, 1f, 0.10f); glow.enabled = glow.sprite != null;
        photo = MenuKit.Rect("Photo", root, typeof(RawImage)).GetComponent<RawImage>(); photo.raycastTarget = false;
        art = ItemCard.ArtImage(root, "Art"); artIcon = UiKit.IconImage(root, "", 120f, UiTheme.TextDim);
        eyebrow = One(MenuKit.Text(root, UiTheme.Small, UiTheme.TextDim, "Kind"), UiTheme.Small);
        name = One(MenuKit.Text(root, UiTheme.Heading, UiTheme.Text, "Name"), UiTheme.Heading); name.fontStyle = FontStyles.Bold;
        factBox = MenuKit.Rect("Facts", root);
        words = MenuKit.Text(root, UiTheme.Body, UiTheme.TextDim, "Words"); words.lineSpacing = 10f; words.enableAutoSizing = true; words.fontSizeMin = UiTheme.Caption; words.fontSizeMax = UiTheme.Body; words.overflowMode = TextOverflowModes.Ellipsis;
    }

    internal static TextMeshProUGUI One(TextMeshProUGUI t, float size)
    {
        t.textWrappingMode = TextWrappingModes.NoWrap; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = UiTheme.Caption; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

    /// <summary>Fill the card; below = room kept free for buttons at its lower end.</summary>
    public void Show(TableDetail d, float x, float w, float h, float rowW, float below, bool rtl)
    {
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        MenuTable.Place(root, x, 0f, w, h, rowW, rtl);
        bool hc = GameSettings.HighContrast; root.GetComponent<Image>().color = hc ? MenuKit.RowHighContrast : UiTheme.Row;
        bool square = d.picture != null, wide = d.photo != null, book = d.gallery != null && d.gallery.Count > 0, read = !string.IsNullOrEmpty(d.words);
        bool pictured = square || wide || !string.IsNullOrEmpty(d.item) || !string.IsNullOrEmpty(d.icon);
        // a text to read or a gallery needs the room more than an icon does
        float artH = square ? Mathf.Min(w, h * 0.66f) : wide ? Mathf.Min(w * 0.5625f, h * 0.52f) : !pictured || book ? 0f : read && ItemCard.PictureOf(d.item) == null ? 0f : Mathf.Min(w * 0.62f, h * (read ? 0.30f : 0.42f));
        photo.gameObject.SetActive(square || wide); plate.gameObject.SetActive(artH > 0f && !square && !wide); glow.gameObject.SetActive(plate.gameObject.activeSelf);
        art.gameObject.SetActive(artH > 0f); artIcon.gameObject.SetActive(artH > 0f);
        if (square) { photo.texture = d.picture; photo.enabled = true; photo.uvRect = new Rect(0f, 0f, 1f, 1f); MenuTable.Place(photo.rectTransform, (w - artH) * 0.5f, 0f, artH, artH, w, rtl); art.enabled = artIcon.enabled = false; }
        else if (wide) { photo.texture = d.photo; MenuList.Crop(photo, w / artH); MenuTable.Place(photo.rectTransform, 0f, 0f, w, artH, w, rtl); art.enabled = artIcon.enabled = false; }
        else if (artH > 0f)
        {
            ItemCard.Picture(art, artIcon, d.item, d.icon, UiTheme.TextDim, false);
            MenuTable.Place(plate.rectTransform, 0f, 0f, w, artH, w, rtl); MenuTable.Place(glow.rectTransform, (w - artH * 1.5f) * 0.5f, -artH * 0.15f, artH * 1.5f, artH * 1.3f, w, rtl);
            MenuTable.Place(art.rectTransform, 16f, 10f, w - 32f, artH - 20f, w, rtl); float s = Mathf.Min(120f, artH * 0.5f); MenuTable.Place(artIcon.rectTransform, (w - s) * 0.5f, (artH - s) * 0.5f, s, s, w, rtl);
        }
        var side = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        float y = artH + UiTheme.S4, pad = Mathf.Min(Pad, w * 0.06f), inner = w - 2f * pad;
        bool brow = !string.IsNullOrEmpty(d.eyebrow); eyebrow.gameObject.SetActive(brow);
        if (brow) { Loc.ApplyFont(eyebrow); eyebrow.text = d.eyebrow; eyebrow.alignment = side; MenuTable.Place(eyebrow.rectTransform, pad, y, inner, 30f, w, rtl); y += 32f; }
        bool named = !string.IsNullOrEmpty(d.title); name.gameObject.SetActive(named);
        if (named) { Loc.ApplyFont(name); name.text = d.title; name.alignment = side; MenuTable.Place(name.rectTransform, pad, y, inner, 46f, w, rtl); y += 58f; }
        float room = h - y - below - UiTheme.S3, factH = Mathf.Min(FactH, d.facts.Count > 0 ? Mathf.Max(34f, room / d.facts.Count) : FactH);
        MenuTable.Place(factBox, pad, y, inner, Mathf.Max(0f, room), w, rtl);
        MenuTable.Facts(d.facts, factBox, inner, factH, rtl, factIcon, factText, factTrack, factFill, room);
        y += Mathf.Min(d.facts.Count, Mathf.FloorToInt(Mathf.Max(0f, room) / factH)) * factH + (d.facts.Count > 0 ? UiTheme.S3 : 0f); room = h - y - below - UiTheme.S5;
        bool text = read && room > 40f; words.gameObject.SetActive(text);
        if (text) { Loc.ApplyFont(words); words.text = d.words; words.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft; MenuTable.Place(words.rectTransform, pad, y, inner, room, w, rtl); }
        Gallery(book ? d.gallery : null, pad, y, inner, room, w, rtl);
    }

    // small pictures: what you have in colour, what is still missing as a shadow
    private void Gallery(List<TableDetail.Shown> list, float x0, float y0, float w, float h, float rowW, bool rtl)
    {
        int n = list != null ? list.Count : 0, cols = n <= 8 ? 4 : n <= 15 ? 5 : 6; const float gap = UiTheme.S2;
        while (n > 0 && cols < 10 && Mathf.Ceil(n / (float)cols) * ((w - gap * (cols - 1)) / cols + gap) > h + gap) cols++;
        float s = (w - gap * (cols - 1)) / cols;
        for (int i = 0; i < Mathf.Max(n, tile.Count); i++)
        {
            if (i >= tile.Count) { tile.Add(UiKit.Plate(root, "Tile " + i, UiTheme.Raised)); tileArt.Add(ItemCard.ArtImage(tile[i].transform, "Art")); tileIcon.Add(UiKit.IconImage(tile[i].transform, "", 40f, UiTheme.TextDim)); }
            bool on = i < n && (i / cols + 1) * (s + gap) <= h + gap + 0.5f; if (tile[i].gameObject.activeSelf != on) tile[i].gameObject.SetActive(on);
            if (!on) continue;
            var d = list[i]; MenuTable.Place(tile[i].rectTransform, x0 + i % cols * (s + gap), y0 + i / cols * (s + gap), s, s, rowW, rtl);
            UiKit.Plate(tile[i], d.have ? UiTheme.Raised : UiTheme.Row);
            ItemCard.Picture(tileArt[i], tileIcon[i], d.item, d.icon, d.have ? UiTheme.Text : UiTheme.TextMuted, false);
            MenuKit.Stretch(tileArt[i].rectTransform, 6f); float k = s * 0.5f; tileIcon[i].rectTransform.sizeDelta = new Vector2(k, k);
            if (!d.have) { tileArt[i].color = new Color(0f, 0f, 0f, 0.45f); if (tileIcon[i].enabled) tileIcon[i].color = UiTheme.Stroke; }
        }
    }
}
