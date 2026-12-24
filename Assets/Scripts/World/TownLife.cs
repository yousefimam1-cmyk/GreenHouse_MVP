using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Runs a town's people (on the town's life object: only while the town is near).</summary>
public class TownLife : MonoBehaviour
{
    public NpcSim sim; private bool fresh = true; private int lastDay; private float lastHour;
    public static float Hour => WorldClock.Instance != null ? (6f + WorldClock.Instance.DayProgress * 24f) % 24f : 10f;
    /// <summary>The calendar day at this hour (WorldClock's day starts at 06:00).</summary>
    public static int Day { get { var c = WorldClock.Instance; return c == null ? 1 : c.Day + (c.DayProgress >= 0.75f ? 1 : 0); } }

    private void OnEnable() => fresh = true;
    private void Update()
    {
        if (sim == null) return;
        int day = Day; float hour = Hour, gone = (day - lastDay) * 24f + hour - lastHour;
        if (fresh || gone < -0.01f || gone > 1.5f) { sim.CatchUp(day, hour); fresh = false; } else sim.Step(Time.deltaTime, day, hour);
        lastDay = day; lastHour = hour;
    }
}
