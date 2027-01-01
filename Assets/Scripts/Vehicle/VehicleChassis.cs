using UnityEngine;

/// <summary>
/// One spring-damper value solved exactly (closed form), so it moves the same at 30, 60 or 144 steps a second and can never
/// blow up on a slow frame. zeta 1 = no overshoot, below 1 = a little bounce.
/// </summary>
public struct SpringValue
{
    public float x, v;

    public float Step(float target, float omega, float zeta, float dt)
    {
        if (dt <= 0f) return x;
        float d = x - target;
        if (zeta >= 0.999f)
        {
            float e = Mathf.Exp(-omega * dt), t = (v + omega * d) * dt;
            x = target + (d + t) * e;
            v = (v - omega * t) * e;
        }
        else
        {
            float a = zeta * omega, wd = omega * Mathf.Sqrt(1f - zeta * zeta), e = Mathf.Exp(-a * dt), c = Mathf.Cos(wd * dt), s = Mathf.Sin(wd * dt);
            x = target + e * (d * c + (v + a * d) / wd * s);
            v = e * (v * c - (a * v + omega * omega * d) / wd * s);
        }
        return x;
    }

    /// <summary>Same for an angle in degrees (takes the short way round).</summary>
    public float StepAngle(float target, float omega, float zeta, float dt) => Step(x + Mathf.DeltaAngle(x, target), omega, zeta, dt);

    public void Set(float value) { x = value; v = 0f; }
}

/// <summary>
/// How the vehicle sits and turns (plain C#, stepped by Vehicle.FixedUpdate; the engine and brakes are Drivetrain):
/// - steering: a front wheel angle for the wheelbase, less of it as speed rises (never more sideways force than the tyres
///   have on this ground), the heading follows with a little inertia;
/// - grip: turning leaves the old direction of travel behind as sideways speed that the tyres take back quickly on asphalt,
///   slowly on sand and in mud, so loose ground slides wide but always comes back by itself;
/// - suspension: ride height, pitch and roll follow the ground under the four corners through springs; over a crest the
///   vehicle gets light and lands softly instead of being glued to the ground.
/// All solutions are closed-form: the feel does not depend on the step length.
/// </summary>
public sealed class VehicleChassis
{
    // ---------------------------------------------------------------- spec
    public float wheelbase = 2.9f, maxSteerDeg = 32f, maxYawRate = 70f;
    public float rideHeight = 0.55f, halfBase = 1.6f, halfTrack = 0.9f;
    public float springOmega = 12f;                       // ride: lower = softer
    public float tyreGrip = 1f, looseGrip = 1f;           // tyre type: road / off-road grip factors

    // ---------------------------------------------------------------- state
    /// <summary>Heading change now (degrees / s) and the front wheels' angle that makes it (degrees).</summary>
    public float YawRate { get; private set; }
    public float SteerAngle { get; private set; }
    /// <summary>Sideways speed of the body (m/s, + = sliding to its right).</summary>
    public float Lateral { get; private set; }
    /// <summary>Acceleration felt in the cabin (m/s^2): along and across the body.</summary>
    public float LongAccel { get; private set; }
    public float LatAccel { get; private set; }
    /// <summary>0 rolling cleanly .. 1 sliding (skid marks, tyre sound, dust).</summary>
    public float Skid { get; private set; }
    public bool Grounded { get; private set; } = true;
    /// <summary>Height of the body above its normal ride (m): + = light or in the air, - = pressed down.</summary>
    public float Travel { get; private set; }
    /// <summary>Speed into the ground on the step of a landing (m/s), else 0.</summary>
    public float LandingImpact { get; private set; }
    /// <summary>Absolute vertical speed of the body (m/s).</summary>
    public float VerticalSpeed { get; private set; }
    private SpringValue pitch, roll;
    public float PitchDeg => pitch.x;                     // + = nose up
    public float RollDeg => roll.x;                       // + = right side up
    /// <summary>Slope of the ground along the heading (sine, + = uphill).</summary>
    public float SlopeSin { get; private set; }
    private float lastSpeed;
    private bool fresh = true;

    public const float G = 9.81f;
    /// <summary>The body may hang this far above its ride height before the wheels leave the ground.</summary>
    public const float Droop = 0.22f;
    public const float MaxHop = 2.2f;                     // upward speed a crest may give (m/s): lively, never a stunt

    /// <summary>After a teleport: forget old motion.</summary>
    public void Reset(float speed = 0f)
    {
        YawRate = 0f; Lateral = 0f; LongAccel = LatAccel = 0f; Skid = 0f; VerticalSpeed = 0f; LandingImpact = 0f; lastSpeed = speed;
        pitch.v = 0f; roll.v = 0f; fresh = true;
    }

    /// <summary>Hit something: only this share of the sideways speed is left.</summary>
    public void Bump(float keep) { Lateral *= Mathf.Clamp01(keep); YawRate *= Mathf.Clamp01(keep); }

    // ---------------------------------------------------------------- steering and grip
    /// <summary>Sideways acceleration the tyres hold on this ground (m/s^2). Loose ground is kinder than physics.</summary>
    public float SideGrip(DriveSurface s, bool wet)
    {
        float mu = Drivetrain.SurfaceGrip(s, wet);
        return 7.8f * Mathf.Lerp(mu, 1f, 0.35f) * (Drivetrain.OffRoad(s) ? looseGrip : tyreGrip);
    }

    /// <summary>How fast the tyres take sideways speed back (1/s).</summary>
    public static float Recovery(DriveSurface s, bool wet)
    {
        switch (s)
        {
            case DriveSurface.Asphalt: return wet ? 9f : 14f;
            case DriveSurface.Field: return wet ? 3.2f : 6f;
            case DriveSurface.WetField: return 3.2f;
            case DriveSurface.Sand: return 4.5f;
            default: return wet ? 5f : 7.5f;
        }
    }

    /// <summary>Largest heading rate (degrees / s) at a speed: the turning circle when slow, the tyres' grip when fast.</summary>
    public float YawLimit(float speed, DriveSurface s, bool wet)
    {
        float v = Mathf.Abs(speed);
        if (v < 0.01f) return 0f;
        float lockRad = maxSteerDeg * Mathf.Deg2Rad;
        float circle = v * (Mathf.Sin(lockRad) / Mathf.Cos(lockRad)) / Mathf.Max(0.8f, wheelbase) * Mathf.Rad2Deg;
        float grip = SideGrip(s, wet) / v * Mathf.Rad2Deg * (1f - 0.22f * Mathf.Clamp01((v - 8f) / 14f));   // fast: a key held down is not a swerve
        return Mathf.Min(maxYawRate, Mathf.Min(circle, grip));
    }

    /// <summary>One step of steering. steer -1..1 (already smoothed), push = 0..1 loss of front grip (wheel spin, diff lock). Returns the heading change (degrees).</summary>
    public float StepTurn(float steer, float speed, DriveSurface s, bool wet, float push, bool braking, float dt)
    {
        if (dt <= 0f) return 0f;
        float target = steer * YawLimit(speed, s, wet) * (1f - Mathf.Clamp01(push)) * Mathf.Sign(speed);
        float k = Drivetrain.OffRoad(s) ? 8f : 11f;                         // the body needs a moment to turn in
        float old = YawRate, e = Mathf.Exp(-k * dt);
        YawRate = target + (old - target) * e;
        float turned = target * dt + (old - target) * (1f - e) / k;         // exact integral of the rate
        if (Mathf.Abs(speed) < 0.05f) { YawRate = 0f; turned = 0f; }

        // sideways speed: made by turning, taken back by the tyres
        float rec = Recovery(s, wet) * (braking && s != DriveSurface.Asphalt ? 0.65f : 1f);
        float settled = -speed * YawRate * Mathf.Deg2Rad / rec;
        Lateral = settled + (Lateral - settled) * Mathf.Exp(-rec * dt);
        float cap = 0.4f * Mathf.Abs(speed) + 0.2f;
        Lateral = Mathf.Clamp(Lateral, -cap, cap);
        Skid = Mathf.Clamp01((Mathf.Abs(Lateral) - 0.45f) / 2f);

        float v = Mathf.Max(Mathf.Abs(speed), 0.5f);
        float rad = Mathf.Atan2(Mathf.Abs(YawRate) * Mathf.Deg2Rad * Mathf.Max(0.8f, wheelbase), v);
        float shown = Mathf.Abs(speed) < 1.5f ? steer * maxSteerDeg : Mathf.Lerp(rad * Mathf.Rad2Deg * Mathf.Sign(YawRate * speed), steer * maxSteerDeg, 0.3f);
        SteerAngle = Mathf.Lerp(SteerAngle, Mathf.Clamp(shown, -maxSteerDeg, maxSteerDeg), 1f - Mathf.Exp(-14f * dt));

        float smooth = 1f - Mathf.Exp(-14f * dt);
        LongAccel = Mathf.Lerp(LongAccel, Mathf.Clamp((speed - lastSpeed) / dt, -14f, 14f), smooth);
        LatAccel = Mathf.Lerp(LatAccel, speed * YawRate * Mathf.Deg2Rad, smooth);
        lastSpeed = speed;
        return turned;
    }

    // ---------------------------------------------------------------- suspension
    /// <summary>
    /// One step of the ride. y = body origin height; the ground heights under the corners (front-right, front-left, rear-right,
    /// rear-left; NaN = nothing there) and under the middle. Returns the vertical speed to give the body for this step.
    /// </summary>
    public float StepRide(float y, float fr, float fl, float rr, float rl, float middle, float speed, float dt)
    {
        LandingImpact = 0f;
        if (dt <= 0f) return VerticalSpeed;
        int hits = 0; float sum = 0f;
        Add(fr, ref sum, ref hits); Add(fl, ref sum, ref hits); Add(rr, ref sum, ref hits); Add(rl, ref sum, ref hits);
        if (hits < 2)
        {   // nothing below: fall
            Grounded = false; SlopeSin = 0f; Travel = Droop;
            VerticalSpeed = Mathf.Max(VerticalSpeed - G * dt, -40f);
            return VerticalSpeed;
        }
        float mean = sum / hits;
        if (float.IsNaN(fr)) fr = float.IsNaN(fl) ? mean : fl; if (float.IsNaN(fl)) fl = fr;
        if (float.IsNaN(rr)) rr = float.IsNaN(rl) ? mean : rl; if (float.IsNaN(rl)) rl = rr;
        float nose = Mathf.Atan2((fr + fl - rr - rl) * 0.5f, 2f * halfBase), side = Mathf.Atan2((fr + rr - fl - rl) * 0.5f, 2f * halfTrack);
        nose = Mathf.Clamp(nose, -0.7f, 0.7f); side = Mathf.Clamp(side, -0.6f, 0.6f);
        SlopeSin = Mathf.Sin(nose);
        float ground = (fr + fl + rr + rl) * 0.25f;
        if (!float.IsNaN(middle)) ground = Mathf.Max(ground, middle - Vehicle.CrestClearance(rideHeight));

        float climb = speed * Mathf.Sin(nose);                                // the ground comes up this fast
        if (fresh) { pitch.Set(nose * Mathf.Rad2Deg); roll.Set(side * Mathf.Rad2Deg); VerticalSpeed = Mathf.Min(VerticalSpeed, climb); fresh = false; }
        float x = y - (ground + rideHeight), u = Mathf.Min(VerticalSpeed - climb, MaxHop);
        float nx, nu;
        if (x > Droop)
        {
            nu = Mathf.Max(u - G * dt, -40f);
            nx = x + (u + nu) * 0.5f * dt;
            Grounded = false;
        }
        else
        {
            if (!Grounded && u < -0.5f) LandingImpact = -u;
            Grounded = true;
            var ride = new SpringValue { x = x, v = u };
            nx = ride.Step(0f, springOmega, 1f, dt); nu = ride.v;
            float fastest = u - 1.8f * G * dt;                                // above its ride only weight pulls it down
            if (x > 0f && nu < fastest) { nu = fastest; nx = x + (u + nu) * 0.5f * dt; }
        }
        float low = -0.55f * rideHeight;                                      // bump stops
        if (nx < low) { nx = Mathf.Min(low, x + 8f * dt); nu = Mathf.Max(nu, 0f); }
        Travel = nx;
        VerticalSpeed = nu + climb;
        float air = Grounded ? 1f : 0.25f;
        pitch.Step(nose * Mathf.Rad2Deg, 13f * air, 1f, dt);
        roll.Step(side * Mathf.Rad2Deg, 13f * air, 1f, dt);
        return (nx - x) / dt + climb;
    }

    private static void Add(float h, ref float sum, ref int n) { if (!float.IsNaN(h)) { sum += h; n++; } }

    /// <summary>Attitude of the body for a heading.</summary>
    public Quaternion Rotation(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-pitch.x, 0f, roll.x);
}
