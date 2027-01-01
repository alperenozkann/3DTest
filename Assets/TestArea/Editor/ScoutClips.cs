using System;
using UnityEditor;
using UnityEngine;
using ArmPose = ScoutRig.ArmPose;

/// <summary>Gait and action definitions for the test-area scout.</summary>
public static partial class ScoutClips
{
    private const float Tau = Mathf.PI * 2f;
    private static readonly string[] Sides = { "Left", "Right" };

    private static float Sin(float p) { return Mathf.Sin(p * Tau); }
    private static float Cos(float p) { return Mathf.Cos(p * Tau); }
    private static float Rep(float p) { return p - Mathf.Floor(p); }
    private static float SS(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * x * (x * (x * 6f - 15f) + 10f); }

    /// <summary>Smooth interpolation through (t, value) pairs.</summary>
    public static float Key(float t, bool loop, params float[] k)
    {
        int n = k.Length / 2; Func<int, float> T = i => k[((i % n + n) % n) * 2] + Mathf.Floor((float)i / n), V = i => k[((i % n + n) % n) * 2 + 1];
        if (loop) { t = Rep(t); if (t < k[0]) t += 1f; } else t = Mathf.Clamp(t, k[0], k[(n - 1) * 2]);
        int j = 0; while (j < n - 1 && t > k[(j + 1) * 2]) j++;
        if (!loop) { j = Mathf.Min(j, n - 2); T = i => k[Mathf.Clamp(i, 0, n - 1) * 2]; V = i => k[Mathf.Clamp(i, 0, n - 1) * 2 + 1]; }
        float t0 = T(j), t1 = T(j + 1), h = t1 - t0, u = Mathf.Clamp01((t - t0) / h), v0 = V(j), v1 = V(j + 1);
        Func<int, float> S = i => { float a = T(i) - T(i - 1), b = T(i + 1) - T(i); if (a < 1e-5f || b < 1e-5f) return 0f; float s0 = (V(i) - V(i - 1)) / a, s1 = (V(i + 1) - V(i)) / b; return s0 * s1 <= 0f ? 0f : 2f * s0 * s1 / (s0 + s1); };
        float m0 = S(j) * h, m1 = S(j + 1) * h, u2 = u * u, u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * v0 + (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) * v1 + (u3 - u2) * m1;
    }

    private static float Herm(float a, float b, float ma, float mb, float u) { float u2 = u * u, u3 = u2 * u; return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * ma + (-2 * u3 + 3 * u2) * b + (u3 - u2) * mb; }

    public class Gait
    {
        public float Speed, Cycle, Stance, Contact, Track, ToeOut, Clear, LiftHigh;
        public float[] Pitch, Lift;
        public float Stride { get { return Speed * Cycle; } }

        public float ToePitch(float p, float pitch) { p = Rep(p); return p < Stance ? Mathf.Max(0f, pitch - 42f) + Mathf.Min(0f, pitch) : Mathf.Lerp(Mathf.Max(0f, pitch - 42f), pitch, Mathf.Clamp01((p - Stance) / 0.12f)); }

        /// <summary>Ankle in body space. During stance the foot moves back at exactly the travel speed, so it never slides.</summary>
        public Vector3 AnklePos(float p, float sg, out float pitch, out float toe)
        {
            p = Rep(p); pitch = Key(p, true, Pitch); toe = ToePitch(p, pitch); float x = sg * Track, yaw = sg * ToeOut;
            if (p <= Stance) return ScoutRig.AnkleAt(x, Contact - Stride * p, pitch, yaw);
            float e = 0.004f, u = (p - Stance) / (1f - Stance), k = 1f - Stance;
            Vector3 a = At(Stance, sg), a1 = At(Stance - e, sg), b = At(0f, sg), b1 = At(e, sg);
            float z = Herm(a.z, b.z, (a.z - a1.z) / e * k * 0.8f, (b1.z - b.z) / e * k * 0.9f, u), y = Herm(a.y, b.y, (a.y - a1.y) / e * k * 0.8f, (b1.y - b.y) / e * k * 0.6f, u);
            if (Lift != null) y += Key(u, false, Lift);
            float need = Clear * Mathf.Sin(u * Mathf.PI) - ScoutRig.SoleLow(new Vector3(x, y, z), pitch, toe, yaw);
            y += need > 0f ? need : 0f;
            x += -sg * 0.012f * Mathf.Sin(u * Mathf.PI);
            return new Vector3(x, y, z);
        }

        private Vector3 At(float p, float sg) { return ScoutRig.AnkleAt(sg * Track, Contact - Stride * p, Key(p, true, Pitch), sg * ToeOut); }
    }

    public static readonly Gait WalkGait = new Gait { Speed = 1.35f, Cycle = 0.96f, Stance = 0.61f, Contact = 0.312f, Track = 0.047f, ToeOut = 6f, Clear = 0.016f,
        Pitch = new[] { 0f, -19f, 0.05f, -9f, 0.10f, 0f, 0.31f, 0f, 0.41f, 7f, 0.50f, 24f, 0.56f, 41f, 0.61f, 56f, 0.67f, 60f, 0.75f, 38f, 0.83f, 9f, 0.90f, -11f, 0.96f, -20f } };
    public static readonly Gait RunGait = new Gait { Speed = 4.0f, Cycle = 0.68f, Stance = 0.27f, Contact = 0.235f, Track = 0.026f, ToeOut = 5f, Clear = 0.05f,
        Pitch = new[] { 0f, -6f, 0.03f, 0f, 0.11f, 0f, 0.17f, 12f, 0.22f, 32f, 0.27f, 56f, 0.36f, 76f, 0.60f, 60f, 0.92f, -9f } };
    public static readonly Gait SneakGait = new Gait { Speed = 0.95f, Cycle = 1.12f, Stance = 0.63f, Contact = 0.33f, Track = 0.085f, ToeOut = 9f, Clear = 0.05f,
        Pitch = new[] { 0f, -10f, 0.07f, 0f, 0.34f, 0f, 0.46f, 14f, 0.56f, 32f, 0.63f, 46f, 0.71f, 44f, 0.82f, 12f, 0.93f, -9f } };

    /// <summary>Highest pelvis offset at which both feet can still reach their targets, minus the wanted bounce curve.</summary>
    private static float PelvisBase(ScoutRig r, Gait g, Func<float, float> bounce, float zOff, float maxDrop, float limit)
    {
        float best = 0f; float L = r.LegReach("Left") * limit;
        for (int i = 0; i < 100; i++)
        {
            float p = i / 100f, pi, to;
            for (int s = 0; s < 2; s++) { Vector3 a = g.AnklePos(p + s * 0.5f, s == 0 ? -1f : 1f, out pi, out to); Vector3 hip = r.Bind(Sides[s] + "UpperLeg"); float dz = a.z - (hip.z + zOff), dx = a.x - hip.x * 0.95f; float m = L * L - dz * dz - dx * dx; if (m <= 0f) return maxDrop; best = Mathf.Min(best, a.y + Mathf.Sqrt(m) - hip.y - bounce(p)); }
        }
        return Mathf.Max(best, maxDrop);
    }

    private static void Legs(ScoutRig r, Gait g, float p, float kneeOut)
    {
        for (int s = 0; s < 2; s++) { float pi, to, sg = s == 0 ? -1f : 1f; Vector3 a = g.AnklePos(p + s * 0.5f, sg, out pi, out to); r.Leg(Sides[s], a, pi, sg * g.ToeOut, to, kneeOut); }
    }

    private const float WalkBounce = 0.019f;

    [MenuItem("Tools/Scout/Bake Walk")]
    public static string BakeWalk()
    {
        string log; using (ScoutRig r = new ScoutRig()) { float hw = PelvisBase(r, WalkGait, p => WalkBounce * Mathf.Cos(2f * Tau * (p - 0.31f)), 0.062f, -0.09f, 0.997f); r.Bake("Walk", WalkGait.Cycle, 48, true, u => Walk(r, u, hw)); log = "walk pelvis " + hw.ToString("F3") + r.Log; } AssetDatabase.SaveAssets(); return log;
    }

    public static void Walk(ScoutRig r, float p, float h0)
    {
        float yaw = 7f * Cos(p), roll = -4.2f * Sin(p + 0.09f);
        r.Body(new Vector3(-0.021f * Sin(p - 0.05f), h0 + WalkBounce * Mathf.Cos(2f * Tau * (p - 0.31f)), 0.062f + 0.006f * Sin(2f * p)),
            ScoutRig.Ry(yaw) * ScoutRig.Rx(4f) * ScoutRig.Rz(roll),
            ScoutRig.Ry(-6.5f * Cos(p - 0.03f)) * ScoutRig.Rx(2.5f + 0.8f * Cos(2f * p)) * ScoutRig.Rz(1.6f * Sin(p + 0.05f)),
            ScoutRig.Ry(-0.8f * Cos(p)) * ScoutRig.Rx(1.5f - 0.7f * Cos(2f * p)) * ScoutRig.Rz(0.5f * Sin(p)));
        Legs(r, WalkGait, p, 2f);
        for (int s = 0; s < 2; s++)
        {
            // the arm is furthest forward as the opposite heel lands; forearm, wrist and fingers follow with a lag
            float q = p + (s == 0 ? 0.5f : 0f), sw = Cos(q - 0.03f), fwd = 0.5f + 0.5f * sw, lag = 0.5f + 0.5f * Cos(q - 0.10f), vel = -Sin(q - 0.10f);
            r.Arm(Sides[s], new ArmPose { Flex = Mathf.Lerp(-22f, 17f, fwd), Abd = Mathf.Lerp(10.5f, 5f, fwd), Rot = Mathf.Lerp(14f, 38f, lag), Elbow = Mathf.Lerp(13f, 37f, lag * lag * 0.45f + lag * 0.55f),
                Pron = Mathf.Lerp(38f, 20f, lag), WristFwd = -9f * vel + 3f, WristIn = Mathf.Lerp(2f, 11f, 0.5f + 0.5f * Cos(q - 0.16f)), Curl = 19f + 5f * Cos(q - 0.2f), Clav = 4f * sw });
        }
    }

    // ---- run: the planted foot is placed on the ground, the swinging leg follows measured joint angles ----------------
    private const float RunHips = -0.049f, RunBounce = 0.024f;
    private static Vector2 pushOff, touchDown; // thigh against the vertical (forward positive) and knee bend, in degrees

    private static Vector3 Along(float deg) { return new Vector3(0f, -Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)); }

    private static void RunBody(ScoutRig r, float p)
    {
        float yaw = 8f * Cos(p - 0.02f), roll = -4.5f * Sin(p + 0.10f);
        r.Body(new Vector3(-0.012f * Sin(p + 0.09f), RunHips - RunBounce * Mathf.Cos(2f * Tau * (p - 0.14f)), 0.055f),
            ScoutRig.Ry(yaw) * ScoutRig.Rx(9f) * ScoutRig.Rz(roll),
            ScoutRig.Ry(-10f * Cos(p - 0.03f)) * ScoutRig.Rx(10f + 1.5f * Cos(2f * (p - 0.12f))) * ScoutRig.Rz(2f * Sin(p + 0.1f)),
            ScoutRig.Ry(-1.5f * Cos(p)) * ScoutRig.Rx(2f + 1f * Cos(2f * (p - 0.16f))));
    }

    private static Vector2 LegAngles(ScoutRig r, float p)
    {
        float pi, to, a = (r.Bind("LeftUpperLeg") - r.Bind("LeftLowerLeg")).magnitude, b = (r.Bind("LeftLowerLeg") - r.Bind("LeftFoot")).magnitude; r.Reset(); RunBody(r, p); Vector3 v = RunGait.AnklePos(p, -1f, out pi, out to) - r.B["LeftUpperLeg"].position; float d = Mathf.Min(new Vector2(v.y, v.z).magnitude, (a + b) * 0.998f);
        return new Vector2(Mathf.Atan2(v.z, -v.y) + Mathf.Acos((a * a + d * d - b * b) / (2f * a * d)), Mathf.PI - Mathf.Acos((a * a + b * b - d * d) / (2f * a * b))) * Mathf.Rad2Deg;
    }

    private static void RunLegs(ScoutRig r, float p)
    {
        for (int s = 0; s < 2; s++)
        {
            float q = Rep(p + s * 0.5f), sg = s == 0 ? -1f : 1f, pitch, toe; string side = Sides[s]; Vector3 at;
            if (q <= RunGait.Stance) at = RunGait.AnklePos(q, sg, out pitch, out toe);
            else
            {
                Vector2 o = pushOff, t = touchDown; float a = (r.Bind(side + "UpperLeg") - r.Bind(side + "LowerLeg")).magnitude, b = (r.Bind(side + "LowerLeg") - r.Bind(side + "Foot")).magnitude, w = (q - RunGait.Stance) / (1f - RunGait.Stance);
                float thigh = Key(q, false, .245f, o.x + 4.5f, .27f, o.x, .33f, -23f, .40f, -18f, .47f, -6f, .54f, 8f, .61f, 21f, .68f, 31f, .75f, 37f, .80f, 38.5f, .86f, 37f, .93f, 33f, 1f, t.x, 1.03f, t.x - 1.5f), knee = Key(q, false, .245f, o.y + 1f, .27f, o.y, .33f, 30f, .40f, 53f, .47f, 77f, .54f, 94f, .60f, 99f, .66f, 94f, .73f, 74f, .80f, 48f, .86f, 29f, .92f, 17f, .96f, 14.5f, 1f, t.y, 1.03f, t.y + 6f);
                Vector3 hip = r.B[side + "UpperLeg"].position; at = hip + Along(thigh) * a + Along(thigh - knee) * b; at.x = sg * Mathf.Lerp(RunGait.Track, 0.050f, Mathf.Sin(Mathf.PI * w));
                pitch = knee - thigh + Key(q, false, .27f, 56f - o.y + o.x, .36f, 21f, .50f, 14f, .66f, 5f, .80f, -3f, .92f, -1f, 1f, -6f - t.y + t.x); toe = Mathf.Lerp(Mathf.Max(0f, 56f - 42f), pitch, Mathf.Clamp01((q - RunGait.Stance) / 0.10f));
            }
            r.Leg(side, at, pitch, sg * RunGait.ToeOut, toe, 1f);
        }
    }

    public static void Run(ScoutRig r, float p)
    {
        RunBody(r, p); RunLegs(r, p);
        for (int s = 0; s < 2; s++)
        {
            float q = p + (s == 0 ? 0.5f : 0f), sw = Cos(q - 0.02f), fwd = 0.5f + 0.5f * sw, lag = 0.5f + 0.5f * Cos(q - 0.07f), vel = -Sin(q - 0.08f);
            r.Arm(Sides[s], new ArmPose { Flex = Mathf.Lerp(-44f, 22f, fwd), Abd = Mathf.Lerp(15f, 9f, fwd), Rot = Mathf.Lerp(6f, 36f, lag), Elbow = 99f - 9f * Cos(q - 0.05f),
                Pron = Mathf.Lerp(12f, 2f, lag), WristFwd = -6f * vel, WristIn = Mathf.Lerp(0f, 9f, lag), Curl = 40f + 4f * lag, Clav = 8f * sw });
        }
    }

    public static readonly Vector3[] IdleFeet = { new Vector3(-0.088f, 11f, 0.012f), new Vector3(0.092f, 13f, -0.055f) }; // x, toe-out, z

    /// <summary>Relaxed standing pose with slow breathing and weight shift. w: 0..1 loop phase.</summary>
    public static void Idle(ScoutRig r, float w, Vector3 extra, Quaternion lean, float armSpread)
    {
        float br = Sin(w * 2f), sh = Sin(w);
        Vector3 pel = new Vector3(0.016f + 0.007f * sh, -0.012f + 0.0015f * br, 0.045f) + extra;
        r.Body(pel, lean * ScoutRig.Ry(-3f) * ScoutRig.Rx(2f) * ScoutRig.Rz(1.8f + 0.6f * sh), lean * ScoutRig.Ry(1.5f + 0.8f * sh) * ScoutRig.Rx(1f - 0.9f * br) * ScoutRig.Rz(-1.2f - 0.4f * sh),
            ScoutRig.Ry(3f * Sin(w + 0.2f)) * ScoutRig.Rx(0.5f + 0.5f * br));
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f; r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, 0f, sg * IdleFeet[s].y), 0f, sg * IdleFeet[s].y, 0f, 3f); }
        for (int s = 0; s < 2; s++) IdleArm(r, s, br, sh, armSpread);
    }

    private static void IdleArm(ScoutRig r, int s, float br, float sh, float spread)
    {
        r.Arm(Sides[s], new ArmPose { Flex = -2f + s * 3f + 0.8f * br + spread * 6f, Abd = 9.5f - 0.7f * br + spread * 14f, Rot = 30f, Elbow = 17f + s * 4f + 1f * br + spread * 14f, Pron = 28f, WristFwd = 3f, WristIn = 5f + 1f * sh, Curl = 21f + 2f * br, Clav = 0f });
    }

    public static void Sneak(ScoutRig r, float p, float amp, float h0, float br)
    {
        float c = Cos(p) * amp;
        r.Body(new Vector3(-0.024f * Sin(p - 0.05f) * amp, h0 + 0.010f * Mathf.Cos(2f * Tau * (p - 0.31f)) * amp + 0.003f * br, 0.02f),
            ScoutRig.Ry(7f * c) * ScoutRig.Rx(17f) * ScoutRig.Rz(-3f * Sin(p + 0.09f) * amp), ScoutRig.Ry(-6f * c) * ScoutRig.Rx(33f - br), ScoutRig.Ry(-1f * c) * ScoutRig.Rx(7f + br));
        if (amp > 0f) Legs(r, SneakGait, p, 9f);
        else
        {
            r.Leg("Left", ScoutRig.AnkleAt(-0.115f, 0.15f, 0f, -8f), 0f, -8f, 0f, 10f);
            r.Leg("Right", ScoutRig.AnkleAt(0.125f, -0.20f, 34f, 16f), 34f, 16f, 0f, 10f);
        }
        for (int s = 0; s < 2; s++)
        {
            float q = p + (s == 0 ? 0.5f : 0f), sw = Cos(q - 0.04f) * amp, lag = Cos(q - 0.12f) * amp;
            r.Arm(Sides[s], new ArmPose { Flex = 30f + 14f * sw + (amp > 0f ? 0f : (s == 0 ? 12f : -4f)), Abd = 19f, Rot = 24f + 9f * lag, Elbow = 80f + 11f * lag + br, Pron = 22f, WristFwd = -5f * Sin(q) * amp, WristIn = 8f, Curl = 30f, Clav = 4f * sw });
        }
    }

    // ---- one-shots ------------------------------------------------------------------------------------------------
    public const float StopLength = 0.72f, StopBrake = 0.46f, TurnLength = 0.62f;

    /// <summary>Distance covered (in units of the start speed * brake time) while braking to a halt.</summary>
    private static float Brake(float t) { float x = Mathf.Clamp01(t / StopBrake); return 4.0f * StopBrake * (x - x * x + x * x * x / 3f); }

    private static void FootTrack(ScoutRig r, int s, float t, float stepA, float stepB, float zFrom, float zPlant, float t2A, float t2B)
    {
        // world-space plants converted to body space by subtracting the braking distance
        float sg = s == 0 ? -1f : 1f, z, y = 0f, x = sg * 0.05f, pitch = 0f, idleZ = IdleFeet[s].z, total = Brake(9f), d = Brake(t);
        float plantW = zPlant + Brake(stepB), endW = idleZ + total, startW = zFrom + Brake(stepA);
        if (t < stepB) { float u = SS(stepA, stepB, t); z = Mathf.Lerp(startW, plantW, u) - d; y = 0.11f * Mathf.Sin(Mathf.PI * u); pitch = Mathf.Lerp(45f, -16f, u); }
        else if (t < t2A) { z = plantW - d; pitch = Key(t, false, stepB, -16f, stepB + 0.06f, 0f, Mathf.Max(stepB + 0.07f, t2A - 0.10f), 0f, t2A, z < -0.12f ? 30f : 6f); }
        else { float u = SS(t2A, t2B, t); z = Mathf.Lerp(plantW, endW, u) - d; y = 0.05f * Mathf.Sin(Mathf.PI * u); pitch = Mathf.Lerp(plantW - Brake(t2A) < -0.12f ? 30f : 6f, 0f, Mathf.Clamp01(u * 1.6f)); x = Mathf.Lerp(x, IdleFeet[s].x, u); }
        float yaw = sg * Mathf.Lerp(6f, IdleFeet[s].y, Mathf.Clamp01(t / 0.6f)); Vector3 a = ScoutRig.AnkleAt(x, z, pitch, yaw); a.y += y; r.Leg(Sides[s], a, pitch, yaw, Mathf.Max(0f, pitch - 42f) + Mathf.Min(0f, pitch), 3f);
    }

    public static void Stop(ScoutRig r, float u)
    {
        float t = u * StopLength, e = SS(0.42f, StopLength, t), lean = Key(t, false, 0f, 6f, 0.12f, -9f, 0.30f, -7f, 0.48f, 5f, StopLength, 0f), dip = Key(t, false, 0f, -0.07f, 0.17f, -0.135f, 0.36f, -0.10f, 0.52f, -0.035f, StopLength, -0.012f);
        r.Body(new Vector3(0.016f * e, dip, Key(t, false, 0f, 0.03f, 0.14f, -0.03f, 0.36f, -0.01f, 0.52f, 0.07f, StopLength, 0.045f)), ScoutRig.Ry(Key(t, false, 0f, 8f, 0.2f, 2f, 0.36f, -5f, StopLength, -3f)) * ScoutRig.Rx(lean * 0.6f + 2f * e) * ScoutRig.Rz(1.8f * e),
            ScoutRig.Ry(Key(t, false, 0f, -9f, 0.2f, 0f, 0.36f, 5f, StopLength, 1.5f)) * ScoutRig.Rx(lean + 1f * e) * ScoutRig.Rz(-1.2f * e), ScoutRig.Rx(Mathf.Lerp(3f, 0.5f, e) - lean * 0.25f));
        FootTrack(r, 0, t, -0.05f, 0.04f, 0.30f, 0.36f, 0.30f, 0.52f);
        FootTrack(r, 1, t, 0.00f, 0.24f, -0.42f, 0.22f, 0.50f, 0.66f);
        for (int s = 0; s < 2; s++)
        {
            float f = Key(t, false, 0f, s == 0 ? -20f : 18f, 0.18f, s == 0 ? 4f : 18f, 0.40f, s == 0 ? 8f : 2f, StopLength, -2f + s * 3f);
            r.Arm(Sides[s], new ArmPose { Flex = f, Abd = Key(t, false, 0f, 12f, 0.22f, 24f, 0.45f, 17f, StopLength, 9.5f), Rot = Key(t, false, 0f, 30f, 0.25f, 18f, StopLength, 30f), Elbow = Key(t, false, 0f, 112f, 0.20f, 88f, 0.46f, 34f, StopLength, 17f + s * 4f), Pron = 24f, WristFwd = Key(t, false, 0f, 0f, 0.25f, -8f, 0.45f, 9f, StopLength, 3f), WristIn = 5f, Curl = Mathf.Lerp(34f, 21f, e) });
        }
    }

    public static float TurnYaw(float u) { return SS(0.02f, 0.86f, u); }

    /// <summary>Stepping turn on the spot. The body yaw itself is driven by the controller with TurnYaw.</summary>
    public static void Turn(ScoutRig r, float u, float angle)
    {
        float dir = Mathf.Sign(angle), yaw = angle * TurnYaw(u), size = Mathf.Clamp01(Mathf.Abs(angle) / 180f); int lead = dir > 0f ? 1 : 0, trail = 1 - lead;
        float lead1 = SS(0.05f, 0.36f, u), lead2 = SS(0.66f, 0.94f, u), tr = SS(0.30f, 0.70f, u); float first = Mathf.Lerp(1f, 0.62f, size);
        float[] fy = new float[2], fl = new float[2];
        fy[lead] = angle * (first * lead1 + (1f - first) * lead2); fl[lead] = 0.07f * Mathf.Sin(Mathf.PI * lead1) + (first < 0.97f ? 0.045f * Mathf.Sin(Mathf.PI * lead2) : 0f);
        fy[trail] = angle * tr; fl[trail] = 0.075f * Mathf.Sin(Mathf.PI * tr);
        float dip = -0.012f - 0.035f * Mathf.Sin(Mathf.PI * u) * (0.5f + 0.5f * size), ahead = 14f * dir * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.25f)) * (0.4f + 0.6f * size);
        Quaternion inv = ScoutRig.Ry(-yaw);
        Vector3 sway = new Vector3(0.016f + dir * -0.03f * Mathf.Sin(Tau * u) * size, dip, 0.045f);
        r.Body(sway, ScoutRig.Ry(-3f + ahead * 0.1f) * ScoutRig.Rx(3f) * ScoutRig.Rz(1.8f - dir * 2f * Mathf.Sin(Mathf.PI * u)), ScoutRig.Ry(1.5f + ahead * 0.8f) * ScoutRig.Rx(3f * Mathf.Sin(Mathf.PI * u) + 1f) * ScoutRig.Rz(-1.2f), ScoutRig.Ry(ahead * 2f) * ScoutRig.Rx(1f));
        for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1f : 1f; Vector3 p = inv * (ScoutRig.Ry(fy[s]) * new Vector3(IdleFeet[s].x, 0f, IdleFeet[s].z)); float fyaw = fy[s] - yaw + sg * IdleFeet[s].y, pit = fl[s] * 260f;
            Vector3 a = ScoutRig.AnkleAt(p.x, p.z, 0f, fyaw); a.y += fl[s]; r.Leg(Sides[s], a, pit, fyaw, pit * 0.4f, 4f);
            float sw = Mathf.Sin(Mathf.PI * u) * size, fwd = (s == lead ? -1f : 1f);
            r.Arm(Sides[s], new ArmPose { Flex = -2f + s * 3f + 13f * sw * fwd, Abd = 9.5f + 7f * sw, Rot = 30f + 9f * sw * fwd, Elbow = 17f + s * 4f + 14f * sw, Pron = 28f, WristFwd = 3f - 7f * Mathf.Sin(Tau * u) * fwd * size, WristIn = 5f, Curl = 22f });
        }
    }

    private static float PivotWay(float u) { float z = 0f; for (int i = 0; i < 64; i++) z += ScoutMoveSet.PivotSpeed((i + 0.5f) / 64f * u) * u / 64f * ScoutMoveSet.PivotLength; return z; }

    /// <summary>About-face to the right out of a run: the left foot is planted ahead and brakes, the body swings round over it, the right foot takes the first step back.</summary>
    public static void Pivot(ScoutRig r, float u)
    {
        float yaw = 180f * ScoutMoveSet.PivotTurn(u), root = PivotWay(u), far = PivotWay(0.38f), busy = Mathf.Sin(Mathf.PI * SS(0.02f, 0.86f, u)); Quaternion inv = ScoutRig.Ry(-yaw), ry = ScoutRig.Ry(yaw);
        float low = Key(u, false, 0f, -0.05f, 0.15f, -0.095f, 0.38f, -0.165f, 0.60f, -0.135f, 0.86f, -0.062f, 1f, -0.05f), back = Key(u, false, 0f, 0.05f, 0.20f, -0.015f, 0.40f, -0.055f, 0.62f, -0.065f, 0.86f, -0.055f, 1f, -0.055f);
        float lean = Key(u, false, 0f, -9f, 0.15f, 4f, 0.38f, 16f, 0.60f, 17f, 0.86f, 10f, 1f, 9f), leanUp = Key(u, false, 0f, -10f, 0.15f, 7f, 0.38f, 22f, 0.60f, 25f, 0.86f, 13f, 1f, 10.5f);
        r.Body(inv * new Vector3(0f, low, back), inv * ScoutRig.Rx(-lean) * ry * ScoutRig.Ry(8f * busy), inv * ScoutRig.Rx(-leanUp) * ry * ScoutRig.Ry(24f * busy), inv * ScoutRig.Rx(-leanUp * 0.25f) * ry * ScoutRig.Ry(44f * busy) * ScoutRig.Rx(2f));

        // left: lands at .15, turns on its ball, leaves at .60 and folds up for the next stride
        Vector3 at; float pitch, turn, plantL = far + 0.235f, plantR = far - 0.27f;
        if (u < 0.60f) { float s = SS(-0.06f, 0.15f, u); turn = Key(u, false, 0f, 8f, 0.15f, 48f, 0.30f, 62f, 0.60f, 138f); pitch = Key(u, false, 0f, 4f, 0.13f, -9f, 0.19f, 0f, 0.42f, 3f, 0.60f, 46f); at = ScoutRig.AnkleAt(-0.035f, Mathf.Lerp(0.13f, plantL, s), pitch, turn); at.y += 0.11f * Mathf.Sin(Mathf.PI * s); }
        else { float s = (u - 0.60f) / 0.40f; Vector3 a = ScoutRig.AnkleAt(-0.035f, plantL, 46f, 138f); turn = Mathf.Lerp(138f, 176f, s); pitch = Key(s, false, 0f, 46f, 0.35f, 78f, 0.65f, 84f, 1f, 52f); at = new Vector3(Mathf.Lerp(a.x, 0.045f, SS(0f, 0.7f, s)), Key(s, false, 0f, a.y, 0.35f, 0.36f, 0.65f, 0.47f, 1f, 0.40f), Mathf.Lerp(a.z, PivotWay(1f) - 0.20f, Key(s, false, 0f, 0f, 0.35f, 0.24f, 0.65f, 0.62f, 1f, 1f))); }
        Plant(r, 0, at, root, yaw, pitch, turn);

        // right: swings through low, lands behind and carries the first step back
        { float s = SS(0.02f, 0.50f, u); turn = Mathf.Lerp(5f, 172f, SS(0.08f, 0.50f, u)) + 8f * SS(0.5f, 0.8f, u); pitch = Key(u, false, 0f, 52f, 0.12f, 60f, 0.30f, 26f, 0.47f, -7f, 0.53f, 0f, 0.72f, 0f, 0.86f, 15f, 1f, 50f); at = ScoutRig.AnkleAt(Mathf.Lerp(0.045f, -0.045f, s), Mathf.Lerp(-0.40f, plantR, s), pitch, turn); at.y += 0.13f * Mathf.Sin(Mathf.PI * s); }
        Plant(r, 1, at, root, yaw, pitch, turn);

        r.Arm("Left", new ArmPose { Flex = Key(u, false, 0f, -30f, 0.30f, 34f, 0.60f, 24f, 1f, -24f), Abd = Key(u, false, 0f, 13f, 0.34f, 42f, 0.62f, 27f, 1f, 12f), Rot = 18f, Elbow = Key(u, false, 0f, 98f, 0.34f, 66f, 0.66f, 84f, 1f, 100f), Pron = 10f, WristFwd = -6f * busy, Curl = 36f });
        r.Arm("Right", new ArmPose { Flex = Key(u, false, 0f, 16f, 0.30f, -28f, 0.60f, -12f, 1f, 14f), Abd = Key(u, false, 0f, 11f, 0.34f, 46f, 0.62f, 30f, 1f, 11f), Rot = 18f, Elbow = Key(u, false, 0f, 98f, 0.34f, 60f, 0.66f, 82f, 1f, 100f), Pron = 10f, WristFwd = -6f * busy, Curl = 36f });
    }

    /// <summary>Foot given in the world of the move, root travelling along z and turning.</summary>
    private static void Plant(ScoutRig r, int s, Vector3 at, float root, float yaw, float pitch, float turn) { at.z -= root; r.Leg(Sides[s], ScoutRig.Ry(-yaw) * at, pitch, turn - yaw, Mathf.Max(0f, pitch - 42f) + Mathf.Min(0f, pitch), 3f); }

    // ---- jump: crouch, push, rise, hang, fall, absorb ----------------------------------------------------------------
    public const float JumpStartLength = 0.27f, LandLength = 0.50f, LandHardLength = 1.05f;

    private static void BothArms(ScoutRig r, ArmPose left, ArmPose right) { r.Arm("Left", left); r.Arm("Right", right); }

    public static void JumpStart(ScoutRig r, float u)
    {
        float t = u * JumpStartLength, load = SS(0f, 0.145f, t), push = Mathf.Clamp01((t - 0.165f) / (JumpStartLength - 0.165f)), up = Mathf.Pow(push, 1.6f), bent = load * (1f - up);
        r.Body(new Vector3(0.016f * (1f - load), -0.012f * (1f - load) - 0.205f * bent + 0.05f * up, 0.045f - 0.03f * bent), ScoutRig.Rx(2f + 20f * bent), ScoutRig.Rx(1f + 30f * bent), ScoutRig.Rx(0.5f + 12f * bent - 6f * up));
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f, pit = 50f * SS(0.25f, 1f, push); r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, pit, sg * IdleFeet[s].y), pit, sg * IdleFeet[s].y, 0f, 3f + 5f * bent); }
        for (int s = 0; s < 2; s++) r.Arm(Sides[s], new ArmPose { Flex = Mathf.Lerp(Mathf.Lerp(-2f + s * 3f, -40f, load), 98f, Mathf.Pow(push, 1.15f)), Abd = Mathf.Lerp(9.5f, 17f, load), Rot = 26f, Elbow = Mathf.Lerp(Mathf.Lerp(17f, 26f, load), 38f, push), Pron = Mathf.Lerp(28f, 12f, push), WristFwd = Mathf.Lerp(3f, -10f, load * (1f - push)), WristIn = 5f, Curl = Mathf.Lerp(21f, 30f, load) });
    }

    /// <summary>Straight-up jump. kind 0: rising, 1: hanging at the top, 2: reaching for the ground, 3: long fall with arms and legs working.</summary>
    public static void Air(ScoutRig r, float w, int kind)
    {
        float a = Sin(w), b = Cos(w);
        if (kind == 0)
        {
            r.Body(new Vector3(0f, 0.05f, 0.03f), ScoutRig.Rx(-1f), ScoutRig.Rx(1f), ScoutRig.Rx(-7f)); r.LegBend("Left", -2f, 10f + a, 2f, 52f, 6f, 0f); r.LegBend("Right", 4f, 18f + b, 2f, 48f, 7f, 0f);
            BothArms(r, new ArmPose { Flex = 102f + a, Abd = 19f, Rot = 18f, Elbow = 36f, Pron = 10f, WristFwd = -4f, WristIn = 4f, Curl = 22f }, new ArmPose { Flex = 96f - a, Abd = 21f, Rot = 18f, Elbow = 40f, Pron = 10f, WristFwd = -4f, WristIn = 4f, Curl = 22f });
        }
        else if (kind == 1)
        {
            r.Body(new Vector3(0f, 0.04f, 0.03f), ScoutRig.Rx(7f), ScoutRig.Ry(2f * a) * ScoutRig.Rx(12f), ScoutRig.Rx(7f)); r.LegBend("Left", 38f + 2f * a, 64f, 4f, 26f, 6f, 6f); r.LegBend("Right", 24f - 2f * a, 52f, 4f, 32f, 7f, 6f);
            BothArms(r, new ArmPose { Flex = 46f + 3f * a, Abd = 36f, Rot = 20f, Elbow = 58f, Pron = 16f, WristFwd = -8f, WristIn = 2f, Curl = 16f }, new ArmPose { Flex = 33f - 3f * a, Abd = 41f, Rot = 18f, Elbow = 60f, Pron = 16f, WristFwd = -8f, WristIn = 2f, Curl = 16f });
        }
        else if (kind == 2)
        {
            r.Body(new Vector3(0f, 0f, 0.03f), ScoutRig.Rx(4f), ScoutRig.Rx(9f), ScoutRig.Rx(16f)); r.LegBend("Left", 21f + a, 27f, 5f, 9f, 8f, 0f); r.LegBend("Right", 12f - a, 22f, 5f, 13f, 9f, 0f);
            BothArms(r, new ArmPose { Flex = 14f + 4f * a, Abd = 56f + 3f * b, Rot = 10f, Elbow = 44f, Pron = 22f, WristFwd = -16f, WristIn = -4f, Curl = 9f }, new ArmPose { Flex = 3f - 4f * a, Abd = 52f - 3f * b, Rot = 10f, Elbow = 47f, Pron = 22f, WristFwd = -16f, WristIn = -4f, Curl = 9f });
        }
        else
        {
            r.Body(new Vector3(0f, 0.01f, 0.03f), ScoutRig.Rz(3f * a) * ScoutRig.Rx(9f + 3f * b), ScoutRig.Ry(6f * a) * ScoutRig.Rx(16f + 4f * b), ScoutRig.Rx(24f)); r.LegBend("Left", 30f + 17f * a, 46f + 14f * b, 6f, 22f, 8f, 4f); r.LegBend("Right", 14f - 17f * a, 42f - 14f * b, 6f, 24f, 9f, 4f);
            float c = Sin(2f * w), e = Cos(2f * w); BothArms(r, new ArmPose { Flex = 26f + 30f * c, Abd = 84f + 16f * e, Rot = 4f, Elbow = 28f + 8f * e, Pron = 24f, WristFwd = -14f, WristIn = -4f, Curl = 6f }, new ArmPose { Flex = 18f - 30f * c, Abd = 80f - 16f * e, Rot = 4f, Elbow = 30f - 8f * e, Pron = 24f, WristFwd = -14f, WristIn = -4f, Curl = 6f });
        }
    }

    /// <summary>Running leap off the left foot with the right knee leading (mirrored by the animator for the other side).</summary>
    public static void Leap(ScoutRig r, float w, int kind)
    {
        float a = Sin(w);
        if (kind == 0)
        {
            r.Body(new Vector3(0f, 0.03f, 0.05f), ScoutRig.Ry(-8f) * ScoutRig.Rx(6f), ScoutRig.Ry(10f) * ScoutRig.Rx(8f), ScoutRig.Rx(1f)); r.LegBend("Right", 66f + a, 84f, 1f, 12f, 4f, 0f); r.LegBend("Left", -24f, 12f - a, 1f, 66f, 5f, -14f);
            BothArms(r, new ArmPose { Flex = 46f, Abd = 9f, Rot = 36f, Elbow = 80f, Pron = 6f, WristIn = 6f, Curl = 40f, Clav = 6f }, new ArmPose { Flex = -46f, Abd = 19f, Rot = 10f, Elbow = 68f, Pron = 10f, Curl = 38f, Clav = -6f });
        }
        else if (kind == 1)
        {
            r.Body(new Vector3(0f, 0f, 0.05f), ScoutRig.Ry(-6f) * ScoutRig.Rx(7f), ScoutRig.Ry(7f) * ScoutRig.Rx(11f), ScoutRig.Rx(4f)); r.LegBend("Right", 53f + a, 56f, 2f, 8f, 4f, 0f); r.LegBend("Left", -27f - a, 46f, 2f, 60f, 5f, 0f);
            BothArms(r, new ArmPose { Flex = 42f + a, Abd = 27f, Rot = 26f, Elbow = 60f, Pron = 10f, WristFwd = -5f, WristIn = 4f, Curl = 28f, Clav = 5f }, new ArmPose { Flex = -36f - a, Abd = 37f, Rot = 8f, Elbow = 52f, Pron = 12f, WristFwd = -5f, Curl = 26f, Clav = -5f });
        }
        else
        {
            r.Body(new Vector3(0f, -0.05f, 0.05f), ScoutRig.Ry(-5f) * ScoutRig.Rx(6f), ScoutRig.Ry(6f) * ScoutRig.Rx(12f), ScoutRig.Rx(10f)); r.LegBend("Right", 33f, 18f + a, 2f, -10f, 5f, 0f); r.LegBend("Left", -7f, 62f, 2f, 48f, 5f, 0f);
            BothArms(r, new ArmPose { Flex = 27f + 2f * a, Abd = 42f, Rot = 18f, Elbow = 50f, Pron = 14f, WristFwd = -10f, Curl = 18f, Clav = 3f }, new ArmPose { Flex = -18f - 2f * a, Abd = 46f, Rot = 6f, Elbow = 46f, Pron = 14f, WristFwd = -10f, Curl = 18f, Clav = -3f });
        }
    }

    /// <summary>Small hop at a walk: the same pattern as the leap, but the body hardly has to work for it.</summary>
    public static void Hop(ScoutRig r, float w, int kind)
    {
        float a = Sin(w), k = kind == 0 ? 0f : kind == 1 ? 0.5f : 1f;
        r.Body(new Vector3(0f, Mathf.Lerp(0.03f, -0.03f, k), 0.045f), ScoutRig.Ry(-4f) * ScoutRig.Rx(4f), ScoutRig.Ry(5f) * ScoutRig.Rx(Mathf.Lerp(4f, 8f, k)), ScoutRig.Rx(Mathf.Lerp(1f, 8f, k)));
        r.LegBend("Right", kind == 0 ? 36f : kind == 1 ? 31f : 22f, kind == 0 ? 48f : kind == 1 ? 38f : 16f, 2f, kind == 2 ? -8f : 10f, 5f, 0f); r.LegBend("Left", kind == 0 ? -15f : kind == 1 ? -9f : -3f, kind == 0 ? 9f : kind == 1 ? 34f : 40f, 2f, kind == 0 ? 58f : 38f, 5f, 0f);
        BothArms(r, new ArmPose { Flex = Mathf.Lerp(22f, 14f, k) + a, Abd = Mathf.Lerp(10f, 22f, k), Rot = 28f, Elbow = Mathf.Lerp(34f, 40f, k), Pron = 20f, WristIn = 5f, Curl = 22f }, new ArmPose { Flex = Mathf.Lerp(-22f, -10f, k) - a, Abd = Mathf.Lerp(12f, 25f, k), Rot = 22f, Elbow = Mathf.Lerp(26f, 36f, k), Pron = 22f, Curl = 22f });
    }

    /// <summary>All-out leap: 0 push-off, 1 split, 2 stretched out with the arms thrown up, 3 folding forward with the feet reaching for the far side, 4 touch-down. 5: too short, hands going for the edge.</summary>
    public static void Long(ScoutRig r, float w, int kind)
    {
        float a = Sin(w), b = Cos(w);
        if (kind == 0)
        {
            r.Body(new Vector3(0f, 0.05f, 0.06f), ScoutRig.Ry(-10f) * ScoutRig.Rx(11f), ScoutRig.Ry(13f) * ScoutRig.Rx(14f), ScoutRig.Rx(1f)); r.LegBend("Right", 84f + a, 92f, 1f, 10f, 4f, 0f); r.LegBend("Left", -33f, 7f, 1f, 78f, 5f, -16f);
            BothArms(r, new ArmPose { Flex = 92f, Abd = 14f, Rot = 26f, Elbow = 58f, Pron = 8f, Curl = 32f, Clav = 8f }, new ArmPose { Flex = -54f, Abd = 24f, Rot = 8f, Elbow = 46f, Pron = 12f, Curl = 30f, Clav = -8f });
        }
        else if (kind == 1)
        {
            r.Body(new Vector3(0f, 0.04f, 0.05f), ScoutRig.Ry(-12f) * ScoutRig.Rx(4f), ScoutRig.Ry(14f) * ScoutRig.Rx(5f), ScoutRig.Rx(-4f)); r.LegBend("Right", 79f + 2f * a, 32f, 2f, -14f, 4f, 0f); r.LegBend("Left", -38f - 2f * a, 40f, 2f, 76f, 5f, 0f);
            BothArms(r, new ArmPose { Flex = 128f + 4f * a, Abd = 26f, Rot = 16f, Elbow = 32f, Pron = 10f, WristFwd = -8f, Curl = 14f, Clav = 8f }, new ArmPose { Flex = 24f + 8f * b, Abd = 72f + 5f * a, Rot = 6f, Elbow = 28f, Pron = 16f, WristFwd = -12f, Curl = 14f, Clav = -4f });
        }
        else if (kind == 2)
        {
            r.Body(new Vector3(0f, 0.03f, 0.03f), ScoutRig.Ry(-4f) * ScoutRig.Rx(-3f), ScoutRig.Ry(5f + 3f * a) * ScoutRig.Rx(1f), ScoutRig.Rx(-7f)); r.LegBend("Right", 38f + 7f * a, 60f, 3f, 28f, 5f, 0f); r.LegBend("Left", 2f - 7f * a, 74f, 3f, 62f, 6f, 0f);
            BothArms(r, new ArmPose { Flex = 143f + 9f * a, Abd = 24f + 7f * b, Rot = 12f, Elbow = 20f, Pron = 12f, WristFwd = -14f, WristIn = -3f, Curl = 8f, Clav = 10f }, new ArmPose { Flex = 126f - 9f * a, Abd = 31f - 7f * b, Rot = 10f, Elbow = 24f, Pron = 12f, WristFwd = -14f, WristIn = -3f, Curl = 8f, Clav = 8f });
        }
        else if (kind == 3)
        {
            r.Body(new Vector3(0f, -0.01f, 0.02f), ScoutRig.Rx(12f), ScoutRig.Ry(3f) * ScoutRig.Rx(31f), ScoutRig.Rx(11f)); r.LegBend("Right", 92f + a, 38f, 3f, -12f, 5f, 0f); r.LegBend("Left", 70f - a, 60f, 3f, -2f, 6f, 0f);
            BothArms(r, new ArmPose { Flex = 110f + 3f * a, Abd = 20f, Rot = 18f, Elbow = 14f, Pron = 14f, WristFwd = -12f, Curl = 7f, Clav = 10f }, new ArmPose { Flex = 98f - 3f * a, Abd = 24f, Rot = 16f, Elbow = 16f, Pron = 14f, WristFwd = -12f, Curl = 7f, Clav = 9f });
        }
        else if (kind == 4)
        {
            r.Body(new Vector3(0f, -0.05f, 0.02f), ScoutRig.Rx(10f), ScoutRig.Ry(4f) * ScoutRig.Rx(28f), ScoutRig.Rx(14f)); r.LegBend("Right", 56f, 18f + a, 3f, -14f, 5f, 0f); r.LegBend("Left", 22f, 62f, 3f, 24f, 6f, 0f);
            BothArms(r, new ArmPose { Flex = 62f + 3f * a, Abd = 40f, Rot = 14f, Elbow = 26f, Pron = 16f, WristFwd = -14f, Curl = 10f, Clav = 5f }, new ArmPose { Flex = 40f - 3f * a, Abd = 48f, Rot = 10f, Elbow = 30f, Pron = 16f, WristFwd = -14f, Curl = 10f, Clav = 3f });
        }
        else
        {
            r.Body(new Vector3(0f, 0.01f, 0.06f), ScoutRig.Rx(12f), ScoutRig.Ry(5f * a) * ScoutRig.Rx(19f), ScoutRig.Rx(-12f)); r.LegBend("Right", 22f + 14f * a, 54f + 8f * b, 3f, 46f, 5f, 0f); r.LegBend("Left", 2f - 14f * a, 50f - 8f * b, 3f, 56f, 6f, 0f);
            BothArms(r, new ArmPose { Flex = 148f + 6f * a, Abd = 12f, Rot = 16f, Elbow = 10f, Pron = 10f, WristFwd = -18f, Curl = 9f, Clav = 14f }, new ArmPose { Flex = 142f - 6f * a, Abd = 14f, Rot = 16f, Elbow = 12f, Pron = 10f, WristFwd = -18f, Curl = 9f, Clav = 13f });
        }
    }

    private static float SaveWay(float u) { float z = 0f; for (int i = 0; i < 64; i++) z += ScoutMoveSet.SaveSpeed((i + 0.5f) / 64f * u) * u / 64f * ScoutMoveSet.SaveLength; return z; }

    /// <summary>Coming down from a long leap: the right leg gives way deep, the trunk pitches forward, the arms row for balance, and one big step catches it all.</summary>
    public static void Save(ScoutRig r, float u)
    {
        float root = SaveWay(u), dip = Key(u, false, 0f, -0.05f, 0.15f, -0.235f, 0.30f, -0.225f, 0.46f, -0.105f, 0.58f, -0.135f, 0.80f, -0.07f, 1f, -0.05f), fold = Key(u, false, 0f, 28f, 0.17f, 47f, 0.34f, 43f, 0.55f, 27f, 0.80f, 15f, 1f, 10.5f), hip = Key(u, false, 0f, 12f, 0.17f, 27f, 0.34f, 25f, 0.60f, 16f, 1f, 9f), tw = Key(u, false, 0f, 4f, 0.18f, -8f, 0.45f, 9f, 0.80f, -7f, 1f, -9f);
        r.Body(new Vector3(0f, dip, Key(u, false, 0f, 0.01f, 0.18f, -0.035f, 0.45f, 0.04f, 1f, 0.055f)), ScoutRig.Ry(-tw * 0.7f) * ScoutRig.Rx(hip), ScoutRig.Ry(tw) * ScoutRig.Rx(fold), ScoutRig.Rx(Key(u, false, 0f, 14f, 0.18f, 22f, 0.45f, 10f, 1f, 2f)));
        float pitch, landL = SaveWay(0.44f) + 0.315f, nextR = SaveWay(1.04f) + 0.20f; Vector3 at;

        // right foot: down at 0, off at .38, next contact just after the end
        if (u < 0.38f) { pitch = Key(u, false, 0f, -14f, 0.05f, 0f, 0.22f, 2f, 0.38f, 50f); at = ScoutRig.AnkleAt(0.05f, 0.33f, pitch, 6f); }
        else { float s = (u - 0.38f) / 0.66f; Vector3 o = ScoutRig.AnkleAt(0.05f, 0.33f, 50f, 6f), e = ScoutRig.AnkleAt(0.03f, nextR, -8f, 5f); pitch = Key(s, false, 0f, 50f, 0.28f, 72f, 0.55f, 46f, 0.90f, -8f, 1f, -8f); at = new Vector3(Mathf.Lerp(o.x, e.x, s), Key(s, false, 0f, o.y, 0.28f, 0.34f, 0.55f, 0.36f, 0.85f, 0.17f, 1f, e.y), Mathf.Lerp(o.z, e.z, Key(s, false, 0f, 0f, 0.28f, 0.22f, 0.6f, 0.68f, 1f, 1f))); }
        Plant(r, 1, at, root, 0f, pitch, 5f);

        // left foot: trails, comes through, lands at .44, off at .82
        if (u < 0.44f) { float s = u / 0.44f; Vector3 e = ScoutRig.AnkleAt(-0.05f, landL, -10f, -6f); pitch = Key(s, false, 0f, 40f, 0.3f, 48f, 0.65f, 16f, 1f, -10f); at = new Vector3(-0.07f, Key(s, false, 0f, 0.30f, 0.3f, 0.30f, 0.65f, 0.25f, 1f, e.y), Mathf.Lerp(-0.22f, e.z, Key(s, false, 0f, 0f, 0.3f, 0.24f, 0.65f, 0.66f, 1f, 1f))); }
        else { pitch = Key(u, false, 0.44f, -10f, 0.49f, 0f, 0.64f, 2f, 0.82f, 52f, 1f, 74f); at = ScoutRig.AnkleAt(-0.05f, landL, Mathf.Min(pitch, 52f), -6f); if (u > 0.82f) { float s = (u - 0.82f) / 0.18f; at += new Vector3(0f, 0.16f * s, (SaveWay(u) - SaveWay(0.82f)) * 0.75f); } }
        Plant(r, 0, at, root, 0f, pitch, -6f);

        r.Arm("Left", new ArmPose { Flex = Key(u, false, 0f, 62f, 0.17f, 20f, 0.36f, -26f, 0.60f, 12f, 1f, 20f), Abd = Key(u, false, 0f, 40f, 0.17f, 58f, 0.40f, 40f, 0.70f, 20f, 1f, 10f), Rot = Key(u, false, 0f, 14f, 1f, 30f), Elbow = Key(u, false, 0f, 26f, 0.20f, 36f, 0.50f, 66f, 1f, 98f), Pron = 14f, WristFwd = Key(u, false, 0f, -14f, 0.4f, -8f, 1f, 0f), Curl = Key(u, false, 0f, 10f, 0.5f, 26f, 1f, 38f) });
        r.Arm("Right", new ArmPose { Flex = Key(u, false, 0f, 40f, 0.17f, 46f, 0.36f, 34f, 0.60f, -10f, 1f, -30f), Abd = Key(u, false, 0f, 48f, 0.17f, 52f, 0.40f, 34f, 0.70f, 24f, 1f, 14f), Rot = Key(u, false, 0f, 10f, 1f, 14f), Elbow = Key(u, false, 0f, 30f, 0.20f, 34f, 0.50f, 62f, 1f, 98f), Pron = 14f, WristFwd = Key(u, false, 0f, -14f, 0.4f, -8f, 1f, 0f), Curl = Key(u, false, 0f, 10f, 0.5f, 26f, 1f, 38f) });
    }

    private static void BakeLeaps(ScoutRig r)
    {
        string[] hop = { "HopRise", "HopTop", "HopFall" }, far = { "LongPush", "LongSplit", "LongStretch", "LongReach", "LongTouch", "LeapGrab" };
        for (int i = 0; i < 3; i++) { int k = i; r.Bake(hop[i], 1f, 12, true, u => Hop(r, u, k)); } for (int i = 0; i < far.Length; i++) { int k = i; r.Bake(far[i], 0.62f, 12, true, u => Long(r, u, k)); }
        r.Bake("Save", ScoutMoveSet.SaveLength, 40, false, u => Save(r, u));
    }

    [MenuItem("Tools/Scout/Bake Leaps")]
    public static string BakeLeaps() { string log; using (ScoutRig r = new ScoutRig()) { BakeLeaps(r); log = r.Log; } AssetDatabase.SaveAssets(); return log; }

    /// <summary>Touch-down on the balls of the feet, knees and hips soak up the fall, then back to standing.</summary>
    public static void Land(ScoutRig r, float u, bool hard)
    {
        float t = u * (hard ? LandHardLength : LandLength), end = hard ? LandHardLength : LandLength, e = SS(hard ? 0.45f : 0.20f, end, t), pit = 13f * (1f - SS(0f, 0.055f, t));
        float dip = hard ? Key(t, false, 0f, 0f, 0.14f, -0.385f, 0.25f, -0.415f, 0.45f, -0.36f, end, -0.012f) : Key(t, false, 0f, 0f, 0.115f, -0.165f, 0.20f, -0.135f, end, -0.012f), fold = hard ? Key(t, false, 0f, 9f, 0.16f, 40f, 0.27f, 45f, 0.48f, 36f, end, 1f) : Key(t, false, 0f, 9f, 0.13f, 25f, 0.23f, 20f, end, 1f);
        r.Body(new Vector3(0.016f * e, dip, Mathf.Lerp(0.03f, 0.045f, e) - 0.10f * Mathf.Clamp01(-dip) * (1f - e)), ScoutRig.Ry(-3f * e) * ScoutRig.Rx(fold * 0.62f + 1.4f * e) * ScoutRig.Rz(1.8f * e), ScoutRig.Ry(1.5f * e) * ScoutRig.Rx(fold) * ScoutRig.Rz(-1.2f * e), ScoutRig.Rx(hard ? Key(t, false, 0f, 16f, 0.18f, 30f, 0.40f, 18f, end, 0.5f) : Key(t, false, 0f, 16f, 0.13f, 21f, 0.26f, 10f, end, 0.5f)));
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f, heel = pit + (hard && s == 1 ? 16f * SS(0.05f, 0.14f, t) * (1f - SS(0.45f, 0.75f, t)) : 0f), yaw = sg * IdleFeet[s].y; r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, heel, yaw), heel, yaw, 0f, 3f + 26f * Mathf.Clamp01(-dip * 2.2f)); }
        for (int s = 0; s < 2; s++)
        {
            float o = s * 6f;
            if (hard) r.Arm(Sides[s], new ArmPose { Flex = Key(t, false, 0f, 14f - o * 1.8f, 0.13f, 38f, 0.26f, 40f, 0.50f, 30f, end, -2f + s * 3f), Abd = Key(t, false, 0f, 54f, 0.14f, 38f, 0.27f, 27f, 0.50f, 22f, end, 9.5f), Rot = 24f, Elbow = Key(t, false, 0f, 45f, 0.14f, 26f, 0.28f, 46f, 0.52f, 50f, end, 17f + s * 4f), Pron = 24f, WristFwd = Key(t, false, 0f, -16f, 0.14f, -22f, 0.32f, 8f, end, 3f), WristIn = 4f, Curl = Key(t, false, 0f, 9f, 0.2f, 16f, end, 21f) });
            else r.Arm(Sides[s], new ArmPose { Flex = Key(t, false, 0f, 14f - o * 1.8f, 0.12f, 6f, 0.23f, 12f, end, -2f + s * 3f), Abd = Key(t, false, 0f, 54f, 0.13f, 32f, 0.25f, 21f, end, 9.5f), Rot = 24f, Elbow = Key(t, false, 0f, 45f, 0.13f, 32f, 0.24f, 40f, end, 17f + s * 4f), Pron = 26f, WristFwd = Key(t, false, 0f, -16f, 0.13f, -14f, 0.26f, 9f, end, 3f), WristIn = 4f, Curl = Key(t, false, 0f, 9f, end, 21f) });
        }
    }

    // ---- hood ------------------------------------------------------------------------------------------------------
    public const float HoodLength = 1.35f;
    private static readonly Vector3 HoodPivot = new Vector3(0f, 1.42f, -0.10f);
    public static Vector3 HoodEdgePoint = new Vector3(0.088f, 1.56f, 0.035f);

    /// <summary>Where a point of the worn hood goes when it is pulled back by k (0..1), in bind space. Shared with the blend shape.</summary>
    public static Vector3 HoodPull(Vector3 p, float k, out Quaternion q)
    {
        Vector3 v = p - HoodPivot; float h = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.375f, 1.47f, p.y)); q = Quaternion.AngleAxis(-88f * k * h, Vector3.right); Vector3 e = q * new Vector3(0f, v.y, v.z); float s = Mathf.Lerp(1f, 0.74f, k * h);
        Vector3 o = HoodPivot + new Vector3(v.x * Mathf.Lerp(1f, 0.94f, k * h), e.y * s, e.z * s); o.y -= 0.012f * Mathf.Sin(Mathf.PI * k) * h; return o;
    }

    /// <summary>Both hands take the hood by its front edge, palms towards the head, and draw it back (or fetch it from behind and pull it on).</summary>
    public static void Hood(ScoutRig r, float u, bool off)
    {
        float back = Mathf.Min(ScoutHood.Back(u, off), 0.72f), inn = SS(0f, 0.27f, u), outt = off ? SS(0.60f, 1f, u) : SS(0.69f, 1f, u), reach = inn * (1f - outt), nod = Mathf.Sin(Mathf.PI * Mathf.Clamp01((u - 0.12f) / 0.72f));
        Quaternion head = ScoutRig.Rx(0.5f + 10f * nod); r.Body(new Vector3(0.016f, -0.012f, 0.045f), ScoutRig.Ry(-3f) * ScoutRig.Rx(2f) * ScoutRig.Rz(1.8f), ScoutRig.Ry(1.5f) * ScoutRig.Rx(1f + 2f * nod) * ScoutRig.Rz(-1.2f), head);
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f; r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, 0f, sg * IdleFeet[s].y), 0f, sg * IdleFeet[s].y, 0f, 3f); }
        for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1f : 1f, k = back / 0.72f; IdleArm(r, s, 0f, 0f, 0f); if (reach <= 0f) continue;
            Transform hd = r.B["Head"], hand = r.B[Sides[s] + "Hand"], elbow = r.B[Sides[s] + "LowerArm"], shoulder = r.B[Sides[s] + "UpperArm"]; Vector3 f0, p0; r.HandAxes(Sides[s], out f0, out p0); Vector3 rest = hand.position, restPole = elbow.position - Vector3.Lerp(shoulder.position, hand.position, 0.5f);
            Quaternion tilt; Vector3 edge = HoodPull(new Vector3(sg * HoodEdgePoint.x, HoodEdgePoint.y, HoodEdgePoint.z), back, out tilt); edge = hd.position + head * (edge - r.Bind("Head"));
            Vector3 fingers = head * Vector3.Slerp(new Vector3(-sg * 0.10f, 0.74f, -0.66f), new Vector3(-sg * 0.22f, 0.10f, -0.97f), k).normalized, palm = head * Vector3.Slerp(new Vector3(-sg * 0.97f, -0.10f, -0.20f), new Vector3(-sg * 0.95f, -0.28f, 0.10f), k).normalized;
            Vector3 grip = edge - fingers * 0.088f - palm * 0.030f, mid = r.B["UpperChest"].position + r.Thorax * (Vector3.Lerp(new Vector3(sg * 0.22f, 1.25f, 0.22f), new Vector3(sg * 0.33f, 1.36f, 0.10f), k) - r.Bind("UpperChest"));
            Vector3 at = Vector3.Lerp(Vector3.Lerp(rest, mid, reach), Vector3.Lerp(mid, grip, reach), reach); Quaternion turn = Quaternion.Slerp(Quaternion.LookRotation(f0, p0), Quaternion.LookRotation(fingers, Vector3.ProjectOnPlane(palm, fingers)), SS(0.05f, 0.92f, reach));
            Vector3 low = new Vector3(sg * 0.42f, -0.80f, -0.42f), top = Vector3.Slerp(new Vector3(sg * 0.80f, -0.85f, 0.05f), new Vector3(sg * 1f, 0.0f, 0.40f), k), pole = reach < 0.5f ? Vector3.Slerp(restPole.normalized, low.normalized, reach * 2f) : Vector3.Slerp(low.normalized, top.normalized, SS(0.5f, 1f, reach)); float hold = SS(0.86f, 0.99f, reach);
            r.HandTo(Sides[s], at, turn * Vector3.forward, turn * Vector3.up, pole, new ArmPose { Curl = Mathf.Lerp(Mathf.Lerp(21f, 14f, Mathf.Clamp01(reach * 2f)), 58f, hold), Clav = 10f * SS(0.2f, 1f, reach) });
        }
    }

    private static void BakeRun(ScoutRig r) { pushOff = LegAngles(r, RunGait.Stance); touchDown = LegAngles(r, 0f); r.Log += "\npush-off " + pushOff.ToString("F0") + " touch-down " + touchDown.ToString("F0"); r.Bake("Run", RunGait.Cycle, 42, true, u => Run(r, u)); }

    [MenuItem("Tools/Scout/Bake Pivot")]
    public static string BakePivot() { string log; using (ScoutRig r = new ScoutRig()) { r.Bake("Pivot", ScoutMoveSet.PivotLength, 34, false, u => Pivot(r, u)); log = r.Log; } AssetDatabase.SaveAssets(); return log; }

    [MenuItem("Tools/Scout/Bake Run")]
    public static string BakeRun() { string log; using (ScoutRig r = new ScoutRig()) { BakeRun(r); log = r.Log; } AssetDatabase.SaveAssets(); return log; }

    [MenuItem("Tools/Scout/Bake Animations")]
    public static string BakeAll()
    {
        HoodEdgePoint = ScoutSetup.HoodEdge(); string log = "hood edge " + HoodEdgePoint.ToString("F3") + " ";
        using (ScoutRig r = new ScoutRig())
        {
            float hw = PelvisBase(r, WalkGait, p => WalkBounce * Mathf.Cos(2f * Tau * (p - 0.31f)), 0.062f, -0.09f, 0.997f);
            log += "walk pelvis " + hw.ToString("F3");
            r.Bake("Idle", 5f, 100, true, u => Idle(r, u, Vector3.zero, Quaternion.identity, 0f)); float[] idle = { r.First[0], r.First[1] };
            r.Bake("Walk", WalkGait.Cycle, 48, true, u => Walk(r, u, hw));
            BakeRun(r);
            r.Bake("CrouchIdle", 4f, 48, true, u => Sneak(r, 0f, 0f, -0.30f, Sin(u)));
            r.Bake("CrouchWalk", SneakGait.Cycle, 48, true, u => Sneak(r, u, 1f, -0.24f, 0f));
            r.Bake("Stop", StopLength, 44, false, u => Stop(r, u));
            foreach (float a in new[] { -180f, -90f, 90f, 180f }) { float ang = a; r.Bake("Turn" + (a < 0 ? "L" : "R") + Mathf.Abs(a), TurnLength, 38, false, u => Turn(r, u, ang)); }
            r.Bake("Pivot", ScoutMoveSet.PivotLength, 34, false, u => Pivot(r, u));
            r.Bake("JumpStart", JumpStartLength, 27, false, u => JumpStart(r, u));
            string[] air = { "AirRise", "Jump", "AirFall", "AirLong" }; for (int i = 0; i < 4; i++) { int k = i; r.Bake(air[i], i == 3 ? 1.1f : 1f, 24, true, u => Air(r, u, k)); }
            string[] leap = { "LeapRise", "LeapTop", "LeapFall" }; for (int i = 0; i < 3; i++) { int k = i; r.Bake(leap[i], 1f, 16, true, u => Leap(r, u, k)); }
            BakeLeaps(r);
            r.Bake("Land", LandLength, 30, false, u => Land(r, u, false)); r.Bake("LandHard", LandHardLength, 60, false, u => Land(r, u, true));
            r.Bake("HoodOff", HoodLength, 80, false, u => Hood(r, u, true), 0f, idle); r.Bake("HoodOn", HoodLength, 80, false, u => Hood(r, u, false), 0f, idle);
            log += r.Log; r.Log = ""; log += Moves(r, idle);
        }
        AssetDatabase.SaveAssets(); return log;
    }
}
