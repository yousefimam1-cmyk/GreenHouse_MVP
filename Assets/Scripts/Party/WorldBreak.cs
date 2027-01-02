using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A jar, a stack of crates or a weak wooden fence standing in a village or by a road: Party breaks it (on the host) and
/// mends it the next day. Only world scenery gets this (PlaceModel); bought decorations, mission things and goods never do.
/// </summary>
public class WorldBreak : MonoBehaviour
{
    public static readonly List<WorldBreak> All = new List<WorldBreak>();
    public Smash.Kind kind;
    public bool broken;
    private string key;
    public string Key => key ?? (key = Mathf.RoundToInt(transform.position.x * 2f) + "_" + Mathf.RoundToInt(transform.position.z * 2f));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    public static void Add(GameObject go, Smash.Kind kind)
    {
        var b = go.AddComponent<WorldBreak>(); b.kind = kind; All.Add(b);
        if (Party.Instance != null) b.Set(Party.Instance.Gone(b.Key));
    }

    public void Set(bool gone)
    {
        if (broken == gone) return;
        broken = gone;
        for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(!gone);
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = !gone;
    }
}
