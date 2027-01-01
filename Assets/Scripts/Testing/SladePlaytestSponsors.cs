#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Scenarios sponsors, sponsors_delta: a picture of every sponsor slot in the world as a visitor sees it, the marks on the vehicles, the brand line in the shop.</summary>
public partial class SladePlaytest
{
    private IEnumerator SponsorBody()
    {
        yield return CloseAll(); WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.2f, Weather.Sunny);
        var ow = OpenWorld.Instance; Expect(SponsorWorld.Boards.Count >= 2, SponsorWorld.Boards.Count + " roadside boards");
        foreach (var b in SponsorWorld.Boards)
        {
            string n = b.slot.Replace('.', '_'); Vector3 c = b.pos + Vector3.up * 4f; Vector3 lane = Vector3.Cross(Vector3.up, b.dir) * 2f;
            yield return Tour(n + "_road", ow.OnGround(b.road - b.dir * 32f + lane) + Vector3.up * 1.7f, c - Vector3.up * 1.5f);
            yield return Tour(n + "_near", b.pos + b.go.transform.forward * 9f + Vector3.up * 2f, c);
        }
        var seen = new Dictionary<string, int>();
        foreach (var s in SponsorWorld.Spots)
        {
            seen.TryGetValue(s.slot, out int k); if (k >= (s.w > 1f ? 2 : 1)) continue; seen[s.slot] = k + 1;
            float d = Mathf.Max(1.5f, s.w * 1.9f); Vector3 from = s.pos + s.look * d + Vector3.Cross(Vector3.up, s.look) * d * 0.35f;
            if (s.w > 1f) from.y = Mathf.Max(ow.GroundY(from) + 1.7f, s.pos.y - 3f);
            yield return Tour("slot_" + s.slot.Replace('.', '_') + "_" + (k + 1), from, s.pos);
            if (s.w > 1f && k == 0) yield return Tour("slot_" + s.slot.Replace('.', '_') + "_street", ow.OnGround(s.pos + s.look * (d + 9f) + Vector3.Cross(Vector3.up, s.look) * 4f) + Vector3.up * 1.7f, s.pos - Vector3.up);
        }
        // the marks on the vehicles
        Vector3 at = DeliveryZone.LoadingBay.transform.position + new Vector3(26f, 0f, -26f);
        for (float r = 20f; r < 120f; r += 10f) { bool ok = false; for (int k = 0; k < 12 && !ok; k++) { var q = DeliveryZone.LoadingBay.transform.position + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * r; if (StuckRescue.Clear(Build.OnGround(q), 5f)) { at = q; ok = true; } } if (ok) break; }
        foreach (var id in new[] { "farm_pickup", "pickup_double", "farm_tractor", "sedan_old", "suv", "microbus", "truck_half", "water_tanker", "tuktuk" })
        {
            var d = VehicleCatalogue.Find(id); if (d == null || !VehicleModel.Exists(d)) { Note(id + ": not there"); continue; }
            var v = CatalogueVehicle.Create(d, "sponsor_" + id, at, 30f); yield return Game(1f); var t = v.transform;
            foreach (var h in t.GetComponentsInChildren<Transform>())
            {
                if (!h.name.StartsWith("Sponsor ") || h.name.EndsWith(".tanker")) continue;
                bool wheel = h.name.EndsWith("wheel"); string side = wheel ? "wheel" : Vector3.Dot(h.forward, t.forward) > 0.3f ? "grille" : "tail";
                yield return Tour("mark_" + id + "_" + side, h.position + h.forward * (wheel ? 0.55f : 1.7f) + Vector3.up * (wheel ? 0.1f : 0.35f) + h.right * (wheel ? 0f : 0.6f), h.position);
            }
            yield return Tour("mark_" + id + "_side", Eye(t, d.length, 80f), Mid(t) + Vector3.up * 0.6f);
            Destroy(v.gameObject); yield return null;
        }
        Fast(); ShopUI.Instance.OpenCategory("Seeds"); yield return Real(0.6f); yield return Shot("shop_seeds"); yield return CloseAll();
        ShopUI.Instance.OpenCategory("Vehicles"); yield return Real(0.6f); yield return Shot("shop_vehicles"); yield return CloseAll();
    }
}
#endif
