using System.Collections.Generic;
using UnityEngine;

public enum AnimalKind { Quadruped, Bird, Lizard, Fish }

/// <summary>How one kind of animal looks, moves and behaves (Scripts/Life/Animals). Economy values stay in the AnimalDefs.</summary>
public class AnimalSpecies
{
    public string id;
    public AnimalKind kind = AnimalKind.Quadruped;
    /// <summary>Coats (texture variants) from Tools/blender/animals; picked per animal and per map.</summary>
    public string[] coats = { "" };
    public float walk, run;            // m/s
    public float radius;               // rough body radius (m)
    public float halfLength, halfWidth;// footprint: an ellipse as long and wide as the animal
    public float shy;                  // a calm stranger closer than this makes a wary animal move off (m)
    public float flight;               // wildlife: runs or flies from this distance (m)
    public float leg;                  // hip height of the model (m), checks the imported size
    public float turn = 120f;          // degrees per second at a walk
    public bool grazer, ruminant, night, foldedSit, herd = true, pace, rideable;
    public float rideHeight, rideBack; // saddle point (m)

    private static readonly Dictionary<string, AnimalSpecies> table = new Dictionary<string, AnimalSpecies>();
    private static void Add(AnimalSpecies s) => table[s.id] = s;

    static AnimalSpecies()
    {
        Add(new AnimalSpecies { id = "camel", leg = 1.38f, walk = 1.15f, run = 6.5f, halfLength = 1.5f, halfWidth = 0.42f, radius = 0.85f, shy = 1.6f, flight = 7f, turn = 70f, grazer = true, ruminant = true, pace = true, rideable = true, rideHeight = 1.98f, rideBack = 0.02f });
        Add(new AnimalSpecies { id = "horse", leg = 1.17f, walk = 1.3f, run = 9f, halfLength = 1.25f, halfWidth = 0.38f, radius = 0.8f, shy = 2f, flight = 9f, turn = 90f, grazer = true, rideable = true, rideHeight = 1.40f, rideBack = 0.05f });
        Add(new AnimalSpecies { id = "donkey", leg = 0.901f, walk = 1.0f, run = 5f, halfLength = 0.95f, halfWidth = 0.3f, radius = 0.62f, shy = 1.6f, flight = 6f, turn = 100f, grazer = true, rideable = true, rideHeight = 1.05f, rideBack = -0.12f });
        Add(new AnimalSpecies { id = "cow", leg = 1.12f, coats = new[] { "baladi", "holstein" }, walk = 0.85f, run = 4.2f, halfLength = 1.15f, halfWidth = 0.42f, radius = 0.8f, shy = 1.8f, flight = 6f, turn = 70f, grazer = true, ruminant = true });
        Add(new AnimalSpecies { id = "buffalo", leg = 1.12f, walk = 0.75f, run = 3.8f, halfLength = 1.2f, halfWidth = 0.48f, radius = 0.88f, shy = 1.6f, flight = 5f, turn = 60f, grazer = true, ruminant = true });
        Add(new AnimalSpecies { id = "sheep", leg = 0.74f, coats = new[] { "najdi", "white" }, walk = 0.8f, run = 4.5f, halfLength = 0.62f, halfWidth = 0.27f, radius = 0.42f, shy = 2.6f, flight = 8f, turn = 150f, grazer = true, ruminant = true });
        Add(new AnimalSpecies { id = "goat", leg = 0.75f, coats = new[] { "ardi", "brown" }, walk = 0.9f, run = 4.8f, halfLength = 0.58f, halfWidth = 0.22f, radius = 0.38f, shy = 1.8f, flight = 7f, turn = 170f, grazer = true, ruminant = true });
        Add(new AnimalSpecies { id = "dog", leg = 0.63f, walk = 1.2f, run = 9f, halfLength = 0.5f, halfWidth = 0.15f, radius = 0.3f, shy = 0.6f, flight = 0f, turn = 260f, herd = false, foldedSit = true });
        Add(new AnimalSpecies { id = "cat", leg = 0.215f, coats = new[] { "tabby", "ginger" }, walk = 0.6f, run = 5f, halfLength = 0.3f, halfWidth = 0.09f, radius = 0.16f, shy = 1f, flight = 3f, turn = 300f, herd = false, foldedSit = true });
        Add(new AnimalSpecies { id = "fox", leg = 0.275f, walk = 0.75f, run = 7f, halfLength = 0.35f, halfWidth = 0.1f, radius = 0.18f, shy = 14f, flight = 15f, turn = 260f, night = true, herd = false, foldedSit = true });
        Add(new AnimalSpecies { id = "gerbil", leg = 0.036f, walk = 0.35f, run = 3f, halfLength = 0.08f, halfWidth = 0.03f, radius = 0.06f, shy = 5f, flight = 6f, turn = 500f, night = true, foldedSit = true });
        Add(new AnimalSpecies { id = "lizard", leg = 0.055f, kind = AnimalKind.Lizard, walk = 0.25f, run = 3.2f, halfLength = 0.3f, halfWidth = 0.1f, radius = 0.14f, shy = 5f, flight = 5f, turn = 220f, herd = false });
        Add(new AnimalSpecies { id = "chicken", leg = 0.17f, kind = AnimalKind.Bird, coats = new[] { "baladi", "white" }, walk = 0.4f, run = 1.3f, halfLength = 0.2f, halfWidth = 0.11f, radius = 0.17f, shy = 1.1f, flight = 2.5f, turn = 300f, grazer = true });
        Add(new AnimalSpecies { id = "pigeon", leg = 0.085f, kind = AnimalKind.Bird, coats = new[] { "blue", "white" }, walk = 0.3f, run = 12f, halfLength = 0.16f, halfWidth = 0.07f, radius = 0.12f, shy = 2.5f, flight = 4f, turn = 360f, grazer = true });
        Add(new AnimalSpecies { id = "hoopoe", leg = 0.066f, kind = AnimalKind.Bird, walk = 0.25f, run = 8f, halfLength = 0.13f, halfWidth = 0.05f, radius = 0.1f, shy = 5f, flight = 7f, turn = 360f, grazer = true, herd = false });
        Add(new AnimalSpecies { id = "egret", leg = 0.2f, kind = AnimalKind.Bird, walk = 0.35f, run = 8f, halfLength = 0.25f, halfWidth = 0.08f, radius = 0.2f, shy = 6f, flight = 9f, turn = 160f, grazer = true });
        Add(new AnimalSpecies { id = "eagle", leg = 0.15f, kind = AnimalKind.Bird, coats = new[] { "", "falcon" }, walk = 0.2f, run = 11f, halfLength = 0.3f, halfWidth = 0.13f, radius = 0.3f, shy = 20f, flight = 25f, turn = 160f, herd = false });
        Add(new AnimalSpecies { id = "fish", leg = 0.02f, kind = AnimalKind.Fish, walk = 0.25f, run = 1.6f, halfLength = 0.15f, halfWidth = 0.04f, radius = 0.12f, shy = 1.5f, flight = 2f, turn = 300f });
    }

    public static AnimalSpecies Get(string id) => id != null && table.TryGetValue(id, out var s) ? s : null;
    public static IEnumerable<AnimalSpecies> All => table.Values;

    /// <summary>The coat this animal wears: the local breed is the common one, a few are different.</summary>
    public string Coat(int seed, bool delta)
    {
        if (coats.Length < 2) return coats[0];
        int h = (seed * 7919 + 13) & 0xff;
        if (id == "cow") return coats[delta ? (h < 235 ? 0 : 1) : (h < 12 ? 0 : 1)];   // Baladi in the Delta, Holstein dairies in Najd
        if (id == "sheep") return coats[delta ? 1 : (h < 190 ? 0 : 1)];   // Najdi and white Harri in Najd; no Najdi sheep in the Delta
        if (id == "goat") return coats[delta ? 1 : (h < 235 ? 0 : 1)];   // Ardi in Najd, brown Baladi in the Delta
        if (id == "eagle") return coats[0];
        return coats[h < 175 ? 0 : 1];
    }
}
