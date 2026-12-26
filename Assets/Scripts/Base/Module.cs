using System;
using TMPro;
using UnityEngine;

public enum ModuleType
{
    Irrigation,        // the house's water (GreenhouseWater), not a Module asset
    Nutrient,
    Energy,
    ClimateControl,
    Health,
    YieldProjection
}
[CreateAssetMenu(menuName = "Scriptables/Module")]
public class Module : ScriptableObject
{
    public ModuleType moduleType;
    public float nutrient;
    public float energy;
    public float climate;
    public float health;
    public float yieldProjection;
}
