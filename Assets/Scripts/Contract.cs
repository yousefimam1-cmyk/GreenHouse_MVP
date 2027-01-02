using UnityEngine;

namespace UnityRoom
{
    /// <summary>One place for one pair of glasses. +z = the way the glasses look.</summary>
    public class ShelfSlot : MonoBehaviour { [System.NonSerialized] public GameObject item; [System.NonSerialized] public int design = -1; }

    /// <summary>A spot where a person stands. +z = the way they look.</summary>
    public class Spot : MonoBehaviour
    {
        public enum Kind { PlayerStart, Entry, Mirror, Till, TillStaff, StockBox }
        public Kind kind;
    }

    /// <summary>Flat mirror: z+ of this transform points into the room, size in metres.</summary>
    public class MirrorPlane : MonoBehaviour { public Vector2 size = new Vector2(.6f, .8f); }
}
