#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenario fuel / fuel_delta: a roadside station from the road and from its forecourt, and the low-fuel guidance.</summary>
public partial class SladePlaytest
{
    private IEnumerator FuelBody()
    {
        yield return CloseAll(); var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt && ow.Layout.Fuels.Count > 0, "no stations");
        var v = FarmTruck.Instance; var L = ow.Layout;
        FuelSite site = L.Fuels.Find(f => L.Roads[f.road].highway) ?? L.Fuels[0]; var road = L.Roads[site.road];
        // the truck on the road, well before the station, facing it
        int from = site.idx > 6 ? site.idx - 6 : Mathf.Min(road.path.Count - 1, site.idx + 6);
        Vector3 at = road.path[from], ahead = road.path[site.idx] - at; float yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
        v.RescueTo(ow.OnGround(at), yaw); yield return Game(1f);
        yield return Use(v, "truck"); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the truck"); if (CutsceneDirector.Busy) yield return Film("vehicle_fuel");
        yield return Game(3f); yield return Shot("station_road_" + site.id, 20);
        var fuel = typeof(Vehicle).GetProperty("Fuel");
        fuel.SetValue(v, v.fuelCapacity * 0.12f); yield return Game(2f);
        Expect(FuelGuide.Active, "no guidance at 12 %");
        Note("fuel: guided to " + FuelGuide.Target.nameEn + " " + FuelGuide.Metres.ToString("F0") + " m by road, marker " + (WorldMap.Instance.Waypoint.HasValue ? "set" : "missing") + ", GPS " + GpsRoute.Instance.RouteLength.ToString("F0") + " m");
        yield return Shot("low_fuel_indicator", 10);
        yield return Game(0.5f); yield return Shot("low_fuel_blink", 2);
        int money = EconomyManager.Instance.Money; EconomyManager.Instance.AddMoney(2000);
        Vector3 fwd = Quaternion.Euler(0f, site.yaw, 0f) * Vector3.forward;
        v.RescueTo(ow.OnGround(site.pos + fwd * 8f), site.yaw + 90f); yield return Game(0.6f); yield return Shot("station_forecourt_" + site.id, 20);
        yield return Game(3f);
        Expect(v.Fuel > v.fuelCapacity * 0.9f, "the pumps did not fill: " + v.Fuel.ToString("F0"));
        Expect(!FuelGuide.Active, "guidance still on after filling");
        yield return Shot("station_filled_" + site.id, 10);
        yield return Press(UnityEngine.InputSystem.Key.E); yield return Game(1f);
    }
}
#endif
