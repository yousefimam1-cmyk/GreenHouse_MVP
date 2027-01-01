#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario borrow: ask for a car of the traffic, get in, drive, bring it back; then the traffic going round a
/// vehicle left in its lane, and the tractor's tool lifting for the road.</summary>
public partial class SladePlaytest
{
    // new cars appear 170 m or more away, so the nearest moving one is taken wherever it is and we go to it
    private static TrafficSim.Car NearestCar(WorldTraffic traffic, Vector3 from)
    {
        TrafficSim.Car best = null; float d = float.MaxValue;
        foreach (var c in traffic.Sim.Cars) { float m = (c.pos - from).sqrMagnitude; if (c.speed > 3f && !c.Turning && m < d) { d = m; best = c; } }
        return best;
    }

    private IEnumerator BorrowBody()
    {
        yield return CloseAll(); var ow = OpenWorld.Instance; var b = BorrowedCar.Instance; var traffic = WorldTraffic.Instance;
        Need(ow != null && ow.IsBuilt && b != null && traffic != null && traffic.Sim != null, "no world or no traffic");
        var player = Minimap.Anchor();
        // wait at the roadside a little ahead of a car that is on its way
        TrafficSim.Car car = null; float t0 = Time.time;
        var line = Route(ow, DeliveryZone.LoadingBay.transform.position, 320f); Need(line.Count > 40, "no road");
        yield return Teleport(ow.OnGround(line[30]), 2f, "the roadside"); yield return Game(6f);
        while (car == null && Time.time - t0 < 60f)
        {
            car = NearestCar(traffic, Minimap.Anchor().position);
            if (car == null) yield return Game(1f);
        }
        Need(car != null, "no car came by, cars in the traffic " + traffic.Sim.Cars.Count + ", spawned " + traffic.Sim.Spawned);
        Vector3 fwd = Quaternion.Euler(0f, car.yaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, fwd);
        Vector3 wait = car.pos + fwd * 24f + side * 3.2f;
        yield return Teleport(ow.OnGround(wait), 0.6f, "ahead of a car"); t0 = Time.time;
        while (BorrowedCar.Prompt == null && Time.time - t0 < 25f)
        {
            if (car.speed < 0.3f && Vector3.Distance(Minimap.Anchor().position, ow.OnGround(car.pos)) > 3.5f) yield return Teleport(ow.OnGround(car.pos + Quaternion.Euler(0f, car.yaw, 0f) * Vector3.right * 2f), 0.5f, "beside the stopped car");
            yield return Game(0.5f);
        }
        Expect(BorrowedCar.Prompt != null, "no button beside a car that should have stopped (speed " + car.speed.ToString("F1") + ")");
        Vector3 carAt = ow.OnGround(car.pos);
        yield return Aim(() => carAt + Vector3.up * 1f); yield return Shot("borrow_ask", 12);
        yield return Press(Key.E); yield return Game(1.5f);
        if (b.Car == null) { Note("robot: asked once more (in a hurry)"); b.Look(Minimap.Anchor()); b.Ask(); yield return Game(1.5f); }
        Need(b.Car != null, "the car was not lent");
        var v = b.Car; Vector3 origin = v.transform.position;
        if (b.Owner != null) { Vector3 o = b.Owner.position; yield return Aim(() => (o + v.transform.position) * 0.5f + Vector3.up); }
        yield return Shot("borrow_lent", 12);
        yield return Use(v, "borrowed car"); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the borrowed car"); if (CutsceneDirector.Busy) yield return Film("borrow");
        yield return Game(1f); yield return Shot("borrow_in", 10);
        float yaw = v.transform.eulerAngles.y;
        Hold(Key.W, true); yield return Game(4f); yield return Shot("borrow_drive", 3); ReleaseAll(); Hold(Key.Space, true); yield return Game(2f); ReleaseAll();
        Expect(Vector3.Distance(v.transform.position, origin) > 10f, "it did not drive");
        v.RescueTo(ow.OnGround(origin + fwd * 70f), yaw); yield return Game(1.5f);
        v.RescueTo(origin, yaw); yield return Game(1f);
        yield return Press(Key.E); yield return Game(2f);
        Expect(!b.Lent, "bringing it back did not return it"); yield return Shot("borrow_returned", 10);

        // our pickup left standing in a lane: the traffic honks and goes round it
        var truck = FarmTruck.Instance; car = null; t0 = Time.time;
        while (car == null && Time.time - t0 < 60f)
        {
            car = NearestCar(traffic, truck.transform.position);
            if (car == null) yield return Game(1f);
        }
        if (car != null)
        {
            fwd = Quaternion.Euler(0f, car.yaw, 0f) * Vector3.forward;
            truck.RescueTo(ow.OnGround(car.pos + fwd * 45f), car.yaw); yield return Game(0.5f);
            yield return Use(truck, "truck"); yield return Until(() => Vehicle.Current == truck, 10f, "sitting in the truck"); if (CutsceneDirector.Busy) yield return Film("borrow_truck");
            float dodge = 0f; int honks = traffic.Sim.Honks; t0 = Time.time; bool shot = false;
            while (Time.time - t0 < 30f)
            {
                dodge = Mathf.Max(dodge, Mathf.Abs(car.dodge));
                if (!shot && Mathf.Abs(car.dodge) > 2f && Vector3.Distance(ow.OnGround(car.pos), truck.transform.position) < 12f) { shot = true; yield return Shot("traffic_round", 2); }
                if (Vector3.Dot(ow.OnGround(car.pos) - truck.transform.position, fwd) > 10f) break;
                yield return null;
            }
            Note("traffic: went " + dodge.ToString("F1") + " m out of its lane, " + (traffic.Sim.Honks - honks) + " honks, " + (Time.time - t0).ToString("F0") + " s");
            Expect(Vector3.Dot(ow.OnGround(car.pos) - truck.transform.position, fwd) > 5f, "the car never got past");
            yield return Press(Key.E); yield return Game(1f);
        }
        else Note("no car came to try going round");

        // the tool down at speed on a road is lifted
        var tr = Tractor.Instance; if (tr.ActiveImplement != Implement.Plow) tr.Attach(Implement.Plow);
        Vector3 first = line[11] - line[10];
        tr.RescueTo(ow.OnGround(line[10]), Mathf.Atan2(first.x, first.z) * Mathf.Rad2Deg); yield return Game(1f);
        yield return Use(tr, "tractor"); yield return Until(() => Vehicle.Current == tr, 10f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("borrow_tractor");
        tr.SetLowered(true); yield return Game(1.5f); yield return Shot("tool_down", 8);
        t0 = Time.time; int at = 10;
        while (tr.ImplementLowered && Time.time - t0 < 20f)
        {
            Vector3 p = tr.transform.position; while (at < line.Count - 4 && Vector3.Distance(line[at], p) < 6f) at++;
            float err = Vector3.SignedAngle(Vector3.ProjectOnPlane(tr.transform.forward, Vector3.up), Vector3.ProjectOnPlane(line[at] - p, Vector3.up), Vector3.up);
            Hold(Key.W, true); Hold(Key.D, err > 3f); Hold(Key.A, err < -3f); yield return null;
        }
        Note("tool: " + (tr.ImplementLowered ? "still down" : "lifted") + " at " + (tr.Speed * 3.6f).ToString("F0") + " km/h after " + (Time.time - t0).ToString("F0") + " s");
        Expect(!tr.ImplementLowered, "the tool was not lifted on the road");
        yield return Game(1f); yield return Shot("tool_up", 6); ReleaseAll();
        yield return Press(Key.E); yield return Game(1f);
    }
}
#endif
