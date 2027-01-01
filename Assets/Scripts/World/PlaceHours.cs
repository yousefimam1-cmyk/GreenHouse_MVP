using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Switches people and animals of a place on and off by the hour (checked every 2 s).</summary>
public class PlaceHours : MonoBehaviour
{
    private readonly List<(GameObject go, float from, float to)> who = new List<(GameObject, float, float)>(); private float tick;
    public void Add(GameObject go, float from, float to) { if (from > 0f || to < 24f) { who.Add((go, from, to)); go.SetActive(In(TownLife.Hour, from, to)); } }
    public static bool In(float h, float from, float to) => h >= from && h < to;
    private void Update() { if ((tick -= Time.deltaTime) > 0f) return; tick = 2f; float h = TownLife.Hour; foreach (var w in who) if (w.go != null) { bool on = In(h, w.from, w.to); if (w.go.activeSelf != on) w.go.SetActive(on); } }
}
