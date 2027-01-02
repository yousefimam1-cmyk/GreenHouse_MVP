using UnityEngine;

namespace UnityRoom
{
    /// <summary>A spot where a person stands. +z = the way they look.</summary>
    public class Spot : MonoBehaviour
    {
        public enum Kind { PlayerStart, Entry, Mirror, Till, TillStaff, StockBox }
        public Kind kind;
    }
}
