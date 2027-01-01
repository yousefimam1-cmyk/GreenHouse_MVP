using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the open world tells the rest of the game (missions, records, co-op). The world raises, others listen:
/// PlaceReached(id) on arriving at a place (again after having been 150 m away), PlaceUsed(id, action) when an activity
/// there is finished, SecretFound(id) once per save. The same facts also go out as GameEvents.Custom
/// ("reach_id", "use_id_action", "secret_id"), so missions that are only data can count them.
/// </summary>
public static class WorldEvents
{
    public static event Action<string> PlaceReached;
    public static event Action<string, string> PlaceUsed;
    public static event Action<string> SecretFound;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { PlaceReached = null; PlaceUsed = null; SecretFound = null; }

    public static void RaiseReached(string id) { Safe(() => PlaceReached?.Invoke(id)); GameEvents.RaiseCustom("reach_" + id, 1f); }
    public static void RaiseUsed(string id, string action) { Safe(() => PlaceUsed?.Invoke(id, action)); GameEvents.RaiseCustom("use_" + id + "_" + action, 1f); }
    public static void RaiseSecret(string id) { Safe(() => SecretFound?.Invoke(id)); GameEvents.RaiseCustom("secret_" + id, 1f); }

    private static void Safe(Action a) { try { a(); } catch (Exception e) { Debug.LogException(e); } }
}
