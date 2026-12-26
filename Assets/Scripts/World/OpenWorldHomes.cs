using System.Collections.Generic;
using UnityEngine;

/// <summary>Every home of the map with its front door (HomeMissions gives each a family). Ids are the place and the order the
/// houses are built in, the same in every game: "old_village.3", "town.12", "hamlet2.5".</summary>
public partial class OpenWorld
{
    public struct Home
    {
        public string id, place; public Vector3 door; public float yaw;
        /// <summary>Where one stands to knock.</summary>
        public Vector3 Step(float d = 1.5f) => door + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * d;
    }
    public readonly List<Home> Homes = new List<Home>();

    /// <summary>local: x, direction out of the house, z in the frame of the place.</summary>
    private void AddHomes(Transform place, string id, List<Vector3> local)
    {
        if (local == null) return;
        for (int i = 0; i < local.Count; i++)
        {
            var h = new Home { id = id + "." + i, place = id, yaw = Mathf.Repeat(place.eulerAngles.y + local[i].y, 360f) };
            Vector3 p = place.TransformPoint(new Vector3(local[i].x, 0f, local[i].z)); h.door = OnGround(p); Homes.Add(h);
        }
    }
}
