using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ArmPose = ScoutRig.ArmPose;

/// <summary>Forward roll, hanging from a ledge, moving along it and climbing up. All clips stay in place; the travel goes into ScoutMoveSet.</summary>
public static partial class ScoutClips
{
    private const string MovePath = "Assets/TestArea/Animations/ScoutMoves.asset";
    private const float HL = ScoutMoveSet.LedgeHeight, ZW = ScoutMoveSet.WallGap;

    private static Quaternion Rx(float d) { return ScoutRig.Rx(d); }
    private static Quaternion Ry(float d) { return ScoutRig.Ry(d); }
    private static Quaternion Rz(float d) { return ScoutRig.Rz(d); }

    /// <summary>Smooth path through (t, x, y, z) points.</summary>
    private static Vector3 Path(float t, params float[] k)
    {
        int n = k.Length / 4; Vector3 v = Vector3.zero; float[] a = new float[n * 2]; for (int c = 0; c < 3; c++) { for (int i = 0; i < n; i++) { a[i * 2] = k[i * 4]; a[i * 2 + 1] = k[i * 4 + 1 + c]; } v[c] = Key(t, false, a); } return v;
    }

    // ---- roll -------------------------------------------------------------------------------------------------------
    private static float rollFeet = float.NaN, rollShift;

    /// <summary>u: 0 standing, .24 hands down, .30 - .62 on the back, .67 feet down, 1 standing. hips: pelvis in the world.</summary>
    private static void RollPose(ScoutRig r, float u, Vector3 hips)
    {
        float th = Key(u, false, 0f, 2f, .08f, 14f, .16f, 42f, .24f, 78f, .30f, 110f, .36f, 148f, .42f, 186f, .50f, 234f, .58f, 278f, .66f, 318f, .72f, 343f, .79f, 366f, .86f, 374f, .93f, 367f, 1f, 362f);
        float curl = Key(u, false, 0f, -1f, .08f, 14f, .16f, 36f, .24f, 56f, .30f, 72f, .36f, 80f, .44f, 78f, .56f, 68f, .64f, 58f, .72f, 44f, .80f, 24f, .88f, 8f, 1f, -1f);
        float neck = Key(u, false, 0f, -1f, .08f, -20f, .15f, -22f, .21f, 14f, .27f, 58f, .32f, 68f, .42f, 64f, .54f, 52f, .62f, 34f, .70f, 4f, .78f, -18f, .88f, -12f, 1f, 0f), tw = Key(u, false, 0f, 0f, .14f, -10f, .26f, -22f, .44f, -18f, .60f, -6f, .72f, 0f, 1f, 0f);
        r.BodyAt(hips - Vector3.forward * rollShift, Rx(th) * Ry(tw * 0.4f), Rx(th + curl) * Ry(tw), Rx(th + curl + neck) * Ry(tw * 0.4f));
        for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1f : 1f, hip, knee, w, pitch, yaw = sg * 11f, z; string side = Sides[s]; Vector3 at, pole = Ry(sg * 16f) * Vector3.forward + Vector3.up * 0.3f;
            if (s == 0) { hip = Key(u, false, .30f, 70f, .36f, 97f, .42f, 116f, .50f, 126f, .58f, 123f, .66f, 108f, .72f, 112f); knee = Key(u, false, .30f, 54f, .36f, 80f, .42f, 116f, .50f, 137f, .58f, 139f, .66f, 130f); }
            else { hip = Key(u, false, .18f, 14f, .24f, 25f, .30f, 47f, .36f, 80f, .42f, 106f, .50f, 123f, .58f, 122f, .66f, 107f); knee = Key(u, false, .18f, 8f, .24f, 24f, .30f, 44f, .36f, 74f, .42f, 110f, .50f, 135f, .58f, 139f, .66f, 131f); }
            r.LegFk(side, hip, knee, 4f, 9f, Key(u, false, .20f, 38f, .40f, 30f, .55f, 8f, .64f, -10f), 0f);
            if (u < 0.40f)
            {
                if (s == 1) { w = 1f - SS(.185f, .25f, u); pitch = Key(u, false, 0f, 0f, .05f, 6f, .19f, 60f, .25f, 70f); at = ScoutRig.AnkleAt(.092f, -.055f - rollShift, pitch, yaw); }
                else { float step = SS(0f, .125f, u); w = 1f - SS(.305f, .36f, u); pitch = Key(u, false, 0f, 0f, .05f, 12f, .11f, -8f, .15f, 0f, .21f, 8f, .31f, 62f, .36f, 72f); at = ScoutRig.AnkleAt(-.095f, Mathf.Lerp(.012f, .46f, step) - rollShift, pitch, yaw); at.y += 0.06f * Mathf.Sin(Mathf.PI * step); }
                r.LegReach(side, w, at, Ry(yaw) * Rx(pitch), Ry(yaw) * Rx(Mathf.Max(0f, pitch - 42f) + Mathf.Min(0f, pitch)), pole);
            }
            else if (u > 0.60f && !float.IsNaN(rollFeet))
            {
                w = SS(.612f + s * .018f, .675f + s * .018f, u); pitch = Key(u, false, .60f, 16f, .68f, 12f, .74f, 15f, .82f, 5f, .90f, 0f, 1f, 0f); yaw = sg * IdleFeet[s].y; z = rollFeet + (s == 0 ? .035f : -.032f) - rollShift; at = ScoutRig.AnkleAt(IdleFeet[s].x, z, pitch, yaw);
                r.LegReach(side, w, at, Ry(yaw) * Rx(pitch), Ry(yaw), pole);
            }
            float o = s * 3f, plant = SS(.10f, .225f, u) * (1f - SS(.335f, .42f, u));
            ArmPose a = new ArmPose { Flex = Key(u, false, 0f, -2f + o, .08f, 35f, .16f, 72f, .36f, 78f, .44f, 64f, .60f, 58f, .70f, 74f, .80f, 46f, .90f, 12f, 1f, -2f + o), Abd = Key(u, false, 0f, 9.5f, .16f, 22f, .42f, 20f, .60f, 18f, .72f, 22f, .86f, 16f, 1f, 9.5f), Rot = Key(u, false, 0f, 30f, .2f, 34f, .46f, 48f, .62f, 42f, .8f, 28f, 1f, 30f), Elbow = Key(u, false, 0f, 17f + s * 4f, .10f, 40f, .20f, 56f, .40f, 72f, .50f, 82f, .62f, 62f, .72f, 36f, .84f, 32f, 1f, 17f + s * 4f), Pron = 26f, WristFwd = 3f, WristIn = 5f, Curl = Key(u, false, 0f, 21f, .16f, 10f, .34f, 12f, .48f, 32f, .70f, 20f, 1f, 21f) };
            r.Arm(side, a); a.Curl = Mathf.Lerp(a.Curl, 7f, plant); a.Clav = 0f;
            r.Reach(side, plant, new Vector3(sg * .19f, .052f, 1.0f - rollShift), new Vector3(-sg * .22f, 0f, .975f), Vector3.down, new Vector3(sg * .85f, .25f, -.5f), a);
        }
    }

    private static float[] Smooth(float[] a, float sigma)
    {
        int n = a.Length, k = Mathf.CeilToInt(sigma * 3f); float[] o = new float[n]; for (int i = 0; i < n; i++) { float m = 0f, w = 0f; int span = Mathf.Min(k, Mathf.Min(i, n - 1 - i)); for (int j = -span; j <= span; j++) { float g = Mathf.Exp(-0.5f * j * j / (sigma * sigma)); m += a[i + j] * g; w += g; } o[i] = m / w; } return o;
    }

    /// <summary>Lets the curled body roll over the ground: its lowest point touches the floor and does not slip.</summary>
    private static string SolveRoll(ScoutRig r, int n, out Vector3[] hips, out float[] travel)
    {
        string[] parts = { "Body", "Tunic", "LeatherBodice", "Head" }; ScoutBody b = new ScoutBody(r.Root); r.Reset(); List<int[]> use = new List<int[]>(); rollShift = 0f; rollFeet = float.NaN; string log = "";
        foreach (string name in parts) { ScoutBody.Part p = b.Parts[name]; b.Bake(p); List<int> l = new List<int>(); for (int i = 0; i < p.W.Length; i++) if (!ScoutBody.IsArm(p.Bone[i]) && (name != "Tunic" || p.W[i].y > 0.93f) && (name != "Body" || p.W[i].y > 0.52f)) l.Add(i); use.Add(l.ToArray()); }
        Func<float, Vector3, Vector3[]> skin = (u, at) => { r.Reset(); RollPose(r, u, at); List<Vector3> o = new List<Vector3>(); for (int k = 0; k < parts.Length; k++) { ScoutBody.Part p = b.Parts[parts[k]]; b.Bake(p); foreach (int i in use[k]) o.Add(p.W[i] - at); } return o.ToArray(); };
        Func<Vector3[], float> low = v => { float m = 9f; foreach (Vector3 x in v) m = Mathf.Min(m, x.y); return m; };
        Func<Vector3[], Vector3[], float> slip = (p0, p1) => { float l0 = low(p0), l1 = low(p1), sum = 0f, w = 0f; for (int i = 0; i < p0.Length; i++) { float a = Mathf.Exp((l0 - p0[i].y) / 0.012f) + Mathf.Exp((l1 - p1[i].y) / 0.012f); if (a < 1e-3f) continue; sum += a * (p1[i].z - p0[i].z); w += a; } return sum / w; };
        Func<float, float, float> max = (x, y) => 0.5f * (x + y + Mathf.Sqrt((x - y) * (x - y) + 0.02f * 0.02f));
        Func<float, Vector3> way = u => new Vector3(0f, Key(u, false, 0f, .859f, .08f, .80f, .16f, .66f, .24f, .575f, .30f, .575f, .36f, .50f, .42f, .33f, .48f, .1f), Key(u, false, 0f, .045f, .08f, .15f, .16f, .37f, .24f, .63f, .30f, .83f, .36f, 1.03f));
        hips = new Vector3[n + 1]; int f1 = Mathf.RoundToInt(.31f * n), f2 = Mathf.RoundToInt(.665f * n); Vector3[] was = null, now;
        for (int f = 0; f <= f2; f++)
        {
            float u = (float)f / n; Vector3 h = way(u); if (f <= f1) { now = f == f1 ? skin(u, h) : null; if (now != null) h.y = max(h.y, -low(now)); }
            else { h.z = hips[f - 1].z + (hips[f - 1].z - hips[f - 2].z); now = skin(u, h); float k = Mathf.Clamp01((f - f1) / 4f); h.z = hips[f - 1].z + Mathf.Lerp(hips[f - 1].z - hips[f - 2].z, -slip(was, now), k); h.y = max(h.y, -low(now)); }
            hips[f] = h; was = now;
        }
        r.Reset(); RollPose(r, (float)f2 / n, hips[f2]); rollFeet = (r.B["LeftFoot"].position.z + r.B["RightFoot"].position.z) * 0.5f + 0.02f; float end = rollFeet + .068f, u2 = (float)f2 / n, u1 = (f2 - 1f) / n; log += "contact from " + hips[f1].z.ToString("F2") + " to " + hips[f2].ToString("F2") + " feet " + rollFeet.ToString("F2") + " end " + end.ToString("F2");
        for (int f = f2 + 1; f <= n; f++) { float u = (float)f / n; hips[f] = new Vector3(0f, Key(u, false, u1, hips[f2 - 1].y, u2, hips[f2].y, .735f, .33f, .80f, .54f, .88f, .75f, .95f, .845f, 1f, .859f), Key(u, false, u1, hips[f2 - 1].z, u2, hips[f2].z, .74f, Mathf.Lerp(hips[f2].z, end, .56f), .82f, end - .05f, .91f, end - .006f, 1f, end)); }
        float[] y = Smooth(hips.Select(h => h.y).ToArray(), 1.2f), zz = Smooth(hips.Select(h => h.z).ToArray(), 1.6f); for (int f = 0; f <= n; f++) { hips[f] = new Vector3(0f, y[f], zz[f]); if (f > f1) hips[f].y = Mathf.Max(y[f], -low(skin((float)f / n, hips[f])) - 0.006f); }
        // the root follows the centre of mass, which moves far more evenly than the pelvis
        Func<float, Vector3, float> mass = (u, at) => { r.Reset(); RollPose(r, u, at); return 0.38f * r.B["Hips"].position.z + 0.36f * r.B["UpperChest"].position.z + 0.08f * r.B["Head"].position.z + 0.09f * (r.B["LeftLowerLeg"].position.z + r.B["RightLowerLeg"].position.z); }; float[] com = new float[n + 1]; for (int f = 0; f <= n; f++) com[f] = mass((float)f / n, hips[f]);
        float c0 = com[0], c1 = com[n] - (zz[n] - zz[0]); for (int f = 0; f <= n; f++) com[f] -= Mathf.Lerp(c0, c1, (float)f / n);
        for (int f = 0; f <= n; f++) { com[f] = Mathf.Lerp(com[f], com[n], SS(.70f, .96f, (float)f / n)); if (f > 0) com[f] = Mathf.Clamp(com[f], com[f - 1], Mathf.Max(com[f - 1], com[n])); } travel = Smooth(com, 2.4f); log += "\n hips y / speed:"; for (int f = 3; f <= n; f += 3) log += " " + ((float)f / n).ToString("F2") + ":" + hips[f].y.ToString("F2") + "/" + ((travel[f] - travel[f - 3]) * n / 3f / ScoutMoveSet.RollLength).ToString("F1");
        return log;
    }

    // ---- hanging ----------------------------------------------------------------------------------------------------
    /// <summary>Hand on the edge. push 0: fingers hooked over it, 1: palm flat on top.</summary>
    private static void Grip(ScoutRig r, int s, float k, Vector3 move, float push, float clav)
    {
        if (k <= 0f) return; float sg = s == 0 ? -1f : 1f; string side = Sides[s];
        Vector3 at = Vector3.Lerp(new Vector3(sg * .19f, HL - .067f, ZW - .050f), new Vector3(sg * .21f, HL + .050f, ZW + .065f), push) + move, fingers = Vector3.Slerp(new Vector3(-sg * .10f, .90f, .43f), new Vector3(-sg * .30f, -.05f, .95f), push).normalized, palm = Vector3.Slerp(new Vector3(0f, -.43f, .90f), new Vector3(0f, -1f, -.05f), push).normalized;
        r.Reach(side, k, at, fingers, palm, Vector3.Slerp(new Vector3(sg * .75f, -.60f, -.30f).normalized, new Vector3(sg * .75f, .25f, -.70f).normalized, push), new ArmPose { Curl = 15f, Clav = clav * k }); if (k > 0.5f) r.Fingers(side, Mathf.Lerp(62f, 10f, push), Mathf.Lerp(14f, 10f, push), Mathf.Lerp(8f, 8f, push), Mathf.Lerp(30f, 12f, push));
    }

    private const float WallPitch = -47f;
    private static Vector3 WallAnkle(Vector3 ball, float pitch, float yaw) { return ball - Ry(yaw) * Rx(pitch) * new Vector3(0f, -ScoutRig.Ankle, ScoutRig.Ball); }
    private static readonly Vector3[] Balls = { new Vector3(-.12f, .40f, ZW - .030f), new Vector3(.13f, .52f, ZW - .030f) };

    private static void WallFoot(ScoutRig r, int s, float k, Vector3 ball, float lift)
    {
        float sg = s == 0 ? -1f : 1f, pitch = WallPitch + 26f * lift, yaw = sg * 14f; ball.z -= 0.07f * lift; ball.y += 0.03f * lift; r.LegReach(Sides[s], k, WallAnkle(ball, pitch, yaw), Ry(yaw) * Rx(pitch), Ry(yaw) * Rx(pitch - 24f * (1f - lift)), new Vector3(sg * .50f, .45f, .75f));
    }

    /// <summary>w: loop phase, wall 1: feet against the wall, 0: legs dangling free.</summary>
    private static void HangPose(ScoutRig r, float w, float wall)
    {
        float br = Sin(2f * w), sh = Sin(w), free = 1f - wall; Vector3 mid = new Vector3(.006f * sh, Mathf.Lerp(1.425f, 1.452f, wall) + .004f * br, Mathf.Lerp(.135f + .012f * sh, .06f, wall)); float pitch = Mathf.Lerp(-5f - 2.5f * sh, 10f, wall), curl = Mathf.Lerp(4f, -5f, wall) + br;
        r.BodyByShoulders(mid, Rz(1.2f * sh) * Rx(pitch), Rx(pitch + curl), Ry(3f * sh) * Rx(Mathf.Lerp(-8f, -16f, wall) - br));
        for (int s = 0; s < 2; s++) { float q = s == 0 ? 0f : .13f; r.LegFk(Sides[s], 7f + s * 6f + 4f * Sin(w - .12f - q) * free, 15f + s * 11f + 5f * Sin(w - .22f - q) * free, 2f, 5f, 34f, 0f); WallFoot(r, s, wall, Balls[s], 0f); r.Arm(Sides[s], new ArmPose { Flex = 160f, Abd = 14f, Elbow = 25f, Curl = 20f }); Grip(r, s, 1f, Vector3.zero, 0f, 12f); }
    }

    /// <summary>The hands take the edge, the body swings in, the legs meet the wall and give.</summary>
    private static void Catch(ScoutRig r, float u, bool free)
    {
        if (free) { Swing(r, u); return; }
        float k = SS(.62f, 1f, u), wall = SS(.10f, .36f, u); Vector3 mid = Path(u, 0f, 0f, 1.50f, -.02f, .22f, 0f, 1.415f, .035f, .42f, 0f, 1.405f, .085f, .66f, 0f, 1.447f, .068f, 1f, 0f, 1.452f, .06f); float pitch = Key(u, false, 0f, 3f, .24f, -7f, .46f, 15f, .70f, 12f, 1f, 10f), curl = Key(u, false, 0f, 2f, .30f, 10f, .5f, 4f, 1f, -5f);
        r.BodyByShoulders(mid, Rx(pitch), Rx(pitch + curl), Rx(Key(u, false, 0f, -14f, .35f, 4f, .6f, -8f, 1f, -16f)));
        for (int s = 0; s < 2; s++) { r.LegFk(Sides[s], Key(u, false, 0f, 14f + s * 8f, .3f, 36f, .6f, 40f), Key(u, false, 0f, 30f + s * 10f, .3f, 62f, .6f, 60f), 3f, 6f, 24f, 0f); WallFoot(r, s, wall, Balls[s] + Vector3.down * (.03f * (1f - k)), 0f); r.Arm(Sides[s], new ArmPose { Flex = 160f, Abd = 14f, Elbow = 25f, Curl = 20f }); Grip(r, s, 1f, Vector3.zero, 0f, Key(u, false, 0f, 6f, .35f, 18f, 1f, 12f)); }
    }

    /// <summary>Catching an edge with nothing below it: the legs swing through and come to rest.</summary>
    private static void Swing(ScoutRig r, float u)
    {
        float pitch = Key(u, false, 0f, 3f, .20f, -13f, .46f, 8f, .73f, -8f, 1f, -5f); r.BodyByShoulders(Path(u, 0f, 0f, 1.50f, -.02f, .18f, 0f, 1.405f, .06f, .42f, 0f, 1.432f, .13f, .70f, 0f, 1.421f, .135f, 1f, 0f, 1.425f, .135f), Rx(pitch), Rx(pitch + Key(u, false, 0f, 2f, .25f, 9f, .5f, -3f, 1f, 4f)), Rx(Key(u, false, 0f, -14f, .3f, -2f, .6f, -9f, 1f, -8f)));
        for (int s = 0; s < 2; s++) { float o = s * 6f, k = s * 11f, d = s * .03f; r.LegFk(Sides[s], Key(u - d, false, 0f, 14f + o, .20f, 42f + o, .48f, -2f + o, .75f, 13f + o, 1f - d, 7f + o), Key(u - d, false, 0f, 30f + k, .24f, 34f + k, .50f, 26f + k, .76f, 13f + k, 1f - d, 15f + k), 2f, 5f, 34f, 0f); r.Arm(Sides[s], new ArmPose { Flex = 160f, Abd = 14f, Elbow = 25f, Curl = 20f }); Grip(r, s, 1f, Vector3.zero, 0f, Key(u, false, 0f, 6f, .2f, 18f, 1f, 12f)); }
    }

    /// <summary>One hand-over-hand step along the edge; the root moves steadily by ShimmyStep.</summary>
    private static void Shimmy(ScoutRig r, float u, float dir, bool free)
    {
        const float step = ScoutMoveSet.ShimmyStep; float root = step * u; int lead = dir > 0f ? 1 : 0; float sway = Sin(u - .08f), bob = Cos(2f * (u - .22f)); if (free) r.BodyByShoulders(new Vector3(dir * .024f * sway, 1.424f - .008f * bob, .132f), Rz(-dir * 7f * Sin(u - .16f)) * Rx(-4f), Rz(-dir * 2.5f * sway) * Rx(0f), Ry(dir * 16f) * Rx(-7f)); else r.BodyByShoulders(new Vector3(dir * .022f * sway, 1.446f - .008f * bob, .062f), Rz(-dir * 4f * sway) * Rx(11f), Rz(-dir * 1.5f * sway) * Rx(6f), Ry(dir * 16f) * Rx(-9f));
        for (int s = 0; s < 2; s++)
        {
            bool first = s == lead; float a = first ? SS(.02f, .42f, u) : SS(.50f, .92f, u), up = Mathf.Sin(Mathf.PI * a), f = first ? SS(.24f, .56f, u) : SS(.66f, .96f, u), lift = Mathf.Sin(Mathf.PI * f); if (free) r.LegFk(Sides[s], 7f + s * 6f + 5f * Sin(2f * u - .2f + s * .3f), 17f + s * 11f + 6f * Sin(2f * u - .35f + s * .3f), 2f + (s == 0 ? -1f : 1f) * -dir * 5f * Sin(u - .24f), 5f, 34f, 0f); else r.LegFk(Sides[s], 60f, 75f, 5f, 10f, 0f, 0f);
            WallFoot(r, s, free ? 0f : 1f, Balls[s] + Vector3.right * dir * (step * f - root), lift); r.Arm(Sides[s], new ArmPose { Flex = 160f, Abd = 14f, Elbow = 25f, Curl = 20f }); Grip(r, s, 1f, new Vector3(dir * (step * a - root), .032f * up, -.012f * up), .10f * up, 12f);
        }
    }

    private static Vector3 climbEnd;

    private static readonly Vector3 KneeAt = new Vector3(-.10f, HL + .058f, ZW + .078f);

    /// <summary>Pull up, turn the hands over, push, kneel on the edge with the left knee, set the right foot beside it, stand. Root of the hang stays at the origin.</summary>
    private static void ClimbPose(ScoutRig r, float u, Vector3 shift, bool free)
    {
        Vector3 e = climbEnd, mid = Path(u, 0f, 0f, 1.452f, .06f, .08f, 0f, 1.425f, .045f, .20f, .01f, 1.60f, .09f, .32f, .01f, 1.86f, .13f, .42f, 0f, 2.06f, .20f, .52f, -.01f, 2.24f, .35f, .60f, -.02f, 2.35f, .52f, .67f, -.02f, 2.43f, .62f, .75f, -.01f, 2.60f, .68f, .84f, -.005f, 2.84f, .66f, .93f, e.x * .8f, 3.08f, e.z + .01f, 1f, e.x, e.y, e.z);
        float pitch = Key(u, false, 0f, 10f, .20f, 6f, .32f, 4f, .42f, 16f, .52f, 42f, .60f, 58f, .67f, 56f, .75f, 42f, .84f, 24f, .93f, 8f, 1f, 2f), curl = Key(u, false, 0f, -5f, .30f, 3f, .50f, 16f, .62f, 22f, .72f, 20f, .84f, 12f, .93f, 5f, 1f, -1f), side = SS(.46f, .58f, u) * (1f - SS(.68f, .80f, u));
        Quaternion pq = Ry(5f * side) * Rz(-5f * side) * Rx(pitch), tq = Ry(2f * side) * Rx(pitch + curl), hq = Rx(Key(u, false, 0f, -16f, .20f, -24f, .40f, 0f, .58f, 14f, .70f, 20f, .84f, 10f, 1f, .5f)); r.BodyByShoulders(mid - shift, pq, tq, hq);
        float kneel = SS(.57f, .63f, u) * (1f - SS(.765f, .83f, u)); if (kneel > 0f) { Vector3 d = r.B["LeftUpperLeg"].position + shift - KneeAt; float thigh = (r.Bind("LeftLowerLeg") - r.Bind("LeftUpperLeg")).magnitude; r.BodyByShoulders(mid - shift + d * ((thigh / d.magnitude - 1f) * kneel), pq, tq, hq); } // the body turns about the knee on the stone
        float top = HL + ScoutRig.Ankle, zl = ZW + ScoutMoveSet.ClimbDepth + IdleFeet[0].z, zr = ZW + ScoutMoveSet.ClimbDepth + IdleFeet[1].z;
        for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1f : 1f, yaw = sg * Mathf.Lerp(14f, IdleFeet[s].y, SS(.6f, .9f, u)), pt, kick = free ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / .42f)) : 0f; Vector3 at; r.LegFk(Sides[s], pitch + 5f + s * 6f + 18f * kick, 20f + s * 9f + 24f * kick, 3f, 5f, 26f, 0f);
            if (s == 0)
            {
                Vector3 l0 = WallAnkle(Balls[0], WallPitch, -14f), l1 = WallAnkle(new Vector3(-.12f, 1.06f, ZW - .03f), WallPitch, -14f); at = Path(u, 0f, l0.x, l0.y, l0.z, .235f, l0.x, l0.y, l0.z, .305f, l0.x, .76f, l0.z - .06f, .375f, l1.x, l1.y, l1.z, 1f, l1.x, l1.y, l1.z); pt = WallPitch;
                if (!free) r.LegReach(Sides[0], 1f - SS(.50f, .58f, u), at - shift, Ry(yaw) * Rx(pt), Ry(yaw) * Rx(pt + 24f), new Vector3(-.50f, .45f, .75f));
                Vector3 knee = Path(u, .46f, -.26f, 1.62f, ZW - .09f, .53f, -.25f, HL - .06f, ZW - .085f, .575f, -.20f, HL + .085f, ZW - .04f, .62f, KneeAt.x, KneeAt.y, KneeAt.z, 1f, KneeAt.x, KneeAt.y, KneeAt.z), shin = Path(u, .46f, .20f, -1f, -.25f, .53f, .12f, -.85f, -.55f, .62f, .02f, -.05f, -1f, 1f, .02f, -.05f, -1f); pt = Key(u, false, .46f, 20f, .53f, 60f, .62f, 105f, .80f, 90f);
                r.Kneel(Sides[0], SS(.465f, .575f, u), knee - shift, shin, Ry(-6f) * Rx(pt), Ry(-6f) * Rx(pt - 8f));
                at = Path(u, .76f, -.09f, HL + .052f, ZW - .32f, .81f, -.12f, top + .05f, ZW - .22f, .86f, -.13f, top + .11f, ZW, .905f, -.11f, top + .06f, ZW + .17f, .95f, IdleFeet[0].x, top, zl, 1f, IdleFeet[0].x, top, zl); pt = Key(u, false, .76f, 95f, .81f, 70f, .86f, 32f, .905f, 6f, .95f, 0f, 1f, 0f);
                r.LegReach(Sides[0], SS(.765f, .85f, u), at - shift, Ry(yaw) * Rx(pt), Ry(yaw) * Rx(Mathf.Max(0f, pt - 38f)), new Vector3(-.12f, .30f, 1f));
            }
            else
            {
                Vector3 r0 = WallAnkle(Balls[1], WallPitch, 14f), r1 = WallAnkle(new Vector3(.12f, .78f, ZW - .03f), WallPitch, 14f);
                at = Path(u, 0f, r0.x, r0.y, r0.z, .135f, r0.x, r0.y, r0.z, .185f, r0.x, .62f, r0.z - .05f, .235f, r1.x, r1.y, r1.z, .385f, r1.x, r1.y, r1.z, .47f, .13f, 1.07f, .15f, .57f, .14f, 1.44f, .13f, .635f, .16f, 1.72f, .09f, .69f, .19f, top + .05f, .20f, .735f, .17f, top + .09f, .44f, .78f, IdleFeet[1].x, top, zr, 1f, IdleFeet[1].x, top, zr);
                pt = Key(u, false, 0f, WallPitch, .385f, WallPitch, .47f, 12f, .57f, 34f, .635f, 46f, .69f, 26f, .735f, -4f, .78f, 0f, 1f, 0f);
                r.LegReach(Sides[1], !free ? 1f : SS(.58f, .69f, u), at - shift, Ry(yaw) * Rx(pt), Ry(yaw) * Rx(pt > 0f ? Mathf.Max(0f, pt - 38f) : pt - 24f * Mathf.InverseLerp(-20f, WallPitch, pt)), Vector3.Slerp(new Vector3(.50f, .45f, .75f).normalized, new Vector3(.24f, .30f, 1f).normalized, SS(.56f, .72f, u)));
            }
            float o = s * 3f; r.Arm(Sides[s], new ArmPose { Flex = Key(u, false, .60f, 62f, .74f, 40f, .86f, 14f, 1f, -2f + o), Abd = Key(u, false, .60f, 26f, .80f, 24f, 1f, 9.5f), Rot = 30f, Elbow = Key(u, false, .60f, 30f, .78f, 46f, .90f, 34f, 1f, 17f + s * 4f), Pron = 26f, WristFwd = 3f, WristIn = 5f, Curl = Key(u, false, .60f, 14f, 1f, 21f) });
            Grip(r, s, s == 0 ? 1f - SS(.73f, .82f, u) : 1f - SS(.60f, .70f, u), -shift, SS(.35f, .50f, u), Key(u, false, 0f, 12f, .3f, 6f, .5f, 0f));
        }
    }

    private static string SolveClimb(ScoutRig r, int n, out Vector3[] root)
    {
        r.Reset(); Idle(r, 0f, Vector3.zero, Quaternion.identity, 0f); climbEnd = r.Shoulders + new Vector3(0f, HL, ZW + ScoutMoveSet.ClimbDepth); Vector3[] h = new Vector3[n + 1]; for (int f = 0; f <= n; f++) { r.Reset(); ClimbPose(r, (float)f / n, Vector3.zero, false); h[f] = r.B["Hips"].position; }
        Vector3 last = h[n] - new Vector3(0f, HL, ZW + ScoutMoveSet.ClimbDepth); float[] y = new float[n + 1], z = new float[n + 1]; for (int f = 0; f <= n; f++) { Vector3 o = Vector3.Lerp(h[0], last, SS(0f, 1f, (float)f / n)); y[f] = h[f].y - o.y; z[f] = h[f].z - o.z; }
        y = Smooth(y, 2f); z = Smooth(z, 2f); root = new Vector3[n + 1]; string log = "climb root:"; for (int f = 0; f <= n; f++) { root[f] = new Vector3(0f, y[f], z[f]); if (f % 8 == 0 || f == n) log += " " + ((float)f / n).ToString("F2") + ":" + y[f].ToString("F2") + "/" + z[f].ToString("F2"); }
        return log;
    }

    // ---- carrying a bundle ------------------------------------------------------------------------------------------
    private static readonly Vector3 HoldAt = new Vector3(0f, 1.155f, .185f), BenchAt = new Vector3(0f, .57f, ScoutMoveSet.LiftReach); // in the bind space of the chest / in front of the root

    private static Vector3 Held(ScoutRig r) { Transform c = r.B["UpperChest"]; return c.position + r.Thorax * (HoldAt - r.Bind("UpperChest")); }

    /// <summary>b 0: upright, 1: bent down to something at knee height. load 1: leaning back a little against the weight.</summary>
    private static void Stoop(ScoutRig r, float b, float load, float breath)
    {
        float up = Mathf.Clamp01(1f - b); r.Body(new Vector3(.016f * up, -.012f - .27f * b + .0015f * breath, .045f - .10f * b), Ry(-3f * up) * Rx(2f + 34f * b - load) * Rz(1.8f * up), Ry(1.5f * up) * Rx(1f + 62f * b - 3.5f * load - .8f * breath) * Rz(-1.2f * up), Rx(.5f + 32f * b + .5f * breath));
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f, heel = (s == 1 ? 14f : 4f) * b, yaw = sg * IdleFeet[s].y; r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, heel, yaw), heel, yaw, 0f, 3f + 15f * b); IdleArm(r, s, breath, 0f, 0f); }
    }

    /// <summary>Both hands at the load. under 0: fingers pushed below its near edge, 1: it rests on hands and forearms.</summary>
    private static void Embrace(ScoutRig r, float k, Vector3 at, float tilt, float under, float low = 0f)
    {
        for (int s = 0; s < 2; s++)
        {
            float sg = s == 0 ? -1f : 1f; Quaternion q = Rx(tilt); Vector3 wrist = at + q * Vector3.Lerp(Vector3.Lerp(new Vector3(sg * .165f, -.104f, -.195f), new Vector3(sg * .180f, -.050f, -.190f), low), new Vector3(sg * .155f, -.158f, -.075f), under), fingers = q * Vector3.Slerp(new Vector3(-sg * .10f, -.03f - .30f * low, .99f), new Vector3(-sg * .24f, .12f, .96f), under).normalized;
            r.Reach(Sides[s], k, wrist, fingers, q * new Vector3(0f, 1f, -.08f), new Vector3(sg * .75f, -.60f, -.45f), new ArmPose { Curl = Mathf.Lerp(Mathf.Lerp(21f, 8f, k), 38f, under * k), Clav = 0f });
        }
    }

    private static Vector3 LiftPose(ScoutRig r, float u)
    {
        Stoop(r, Key(u, false, 0f, 0f, .36f, 1f, .47f, 1f, .72f, .42f, .90f, .04f, 1f, 0f), SS(.50f, .95f, u), 0f); Vector3 at = Vector3.Lerp(BenchAt, Held(r), SS(ScoutMoveSet.LiftGrab, .90f, u)); Embrace(r, SS(.04f, .33f, u), at, 0f, SS(.42f, .64f, u)); return at;
    }

    /// <summary>b 1: squatting low with a long back, hands at the ground.</summary>
    private static void Squat(ScoutRig r, float b, float load)
    {
        float up = 1f - b; r.Body(new Vector3(.016f * up, -.012f - .485f * b, .045f - .145f * b), Ry(-3f * up) * Rx(2f + 44f * b - load) * Rz(1.8f * up), Ry(1.5f * up) * Rx(1f + 79f * b - 3.5f * load) * Rz(-1.2f * up), Rx(.5f + 40f * b));
        for (int s = 0; s < 2; s++) { float sg = s == 0 ? -1f : 1f, heel = (s == 1 ? 30f : 17f) * b, yaw = sg * IdleFeet[s].y; r.Leg(Sides[s], ScoutRig.AnkleAt(IdleFeet[s].x, IdleFeet[s].z, heel, yaw), heel, yaw, 0f, 3f + 27f * b); IdleArm(r, s, 0f, 0f, 0f); }
    }

    private static readonly Vector3 GroundAt = new Vector3(0f, ScoutMoveSet.LowHeight, ScoutMoveSet.LowReach);

    private static Vector3 LowPose(ScoutRig r, float u)
    {
        Squat(r, Key(u, false, 0f, 0f, .36f, 1f, .49f, 1f, .68f, .58f, .86f, .08f, 1f, 0f), SS(.52f, .95f, u)); float t = SS(ScoutMoveSet.LowGrab, .90f, u), under = SS(.56f, .80f, u); Vector3 at = Vector3.Lerp(GroundAt, Held(r), t) + Vector3.forward * (.05f * Mathf.Sin(Mathf.PI * t));
        // on the way up the load hangs from straight arms until the forearms get under it
        Vector3 hang = at + Vector3.Lerp(new Vector3(0f, -.050f, -.190f), new Vector3(0f, -.158f, -.075f), under) - r.Shoulders; float arm = ((r.Bind("LeftLowerArm") - r.Bind("LeftUpperArm")).magnitude + (r.Bind("LeftHand") - r.Bind("LeftLowerArm")).magnitude) * 0.965f; if (hang.magnitude > arm) at -= hang.normalized * ((hang.magnitude - arm) * SS(.44f, .54f, u));
        Embrace(r, SS(.05f, .35f, u), at, 0f, under, 1f); return at;
    }

    private static void CarryPose(ScoutRig r, float w) { Stoop(r, 0f, 1f, Sin(w)); Embrace(r, 1f, Held(r), 0f, 1f); }

    /// <summary>A short swing down and forward, letting go at knee height, then back up.</summary>
    private static void FeedPose(ScoutRig r, float u)
    {
        Stoop(r, Key(u, false, 0f, 0f, .15f, .06f, .46f, .92f, .56f, .88f, .80f, .28f, 1f, 0f), 1f - SS(.38f, .55f, u), 0f); Vector3 end = new Vector3(0f, .66f, .55f), at = u < ScoutMoveSet.FeedRelease ? Vector3.Lerp(Held(r), end, SS(.14f, ScoutMoveSet.FeedRelease, u)) : end + Vector3.forward * (.05f * SS(ScoutMoveSet.FeedRelease, .60f, u)); Embrace(r, 1f - SS(.52f, .84f, u), at, 14f * SS(.20f, .46f, u), 1f);
    }

    private static string BakeCarry(ScoutRig r, ScoutMoveSet m)
    {
        const int n = 81; float[] y = new float[n + 1], z = new float[n + 1]; for (int f = 0; f <= n; f++) { r.Reset(); Vector3 at = LiftPose(r, (float)f / n); y[f] = at.y; z[f] = at.z; } m.LiftUp = Line(y); m.LiftForward = Line(z);
        for (int f = 0; f <= n; f++) { r.Reset(); Vector3 at = LowPose(r, (float)f / n); y[f] = at.y; z[f] = at.z; } m.LowUp = Line(y); m.LowForward = Line(z); r.Bake("LiftLow", ScoutMoveSet.LowLength, 96, false, u => LowPose(r, u), 0f); r.Bake("Lower", ScoutMoveSet.LowerLength, 84, false, u => LowPose(r, 1f - u), 0f);
        r.Bake("Lift", ScoutMoveSet.LiftLength, n, false, u => LiftPose(r, u), 0f); r.Bake("Carry", 3f, 36, true, u => CarryPose(r, u), 0f); r.Bake("Feed", ScoutMoveSet.FeedLength, 69, false, u => FeedPose(r, u), 0f); return "\nlift ends at " + y[n].ToString("F2") + " / " + z[n].ToString("F2");
    }

    [MenuItem("Tools/Scout/Bake Carrying")]
    public static string BakeCarry()
    {
        string log; using (ScoutRig r = new ScoutRig()) { ScoutMoveSet m = AssetDatabase.LoadAssetAtPath<ScoutMoveSet>(MovePath); log = BakeCarry(r, m); EditorUtility.SetDirty(m); } AssetDatabase.SaveAssets(); return log;
    }

    private static AnimationCurve Line(float[] v)
    {
        int n = v.Length - 1; Keyframe[] k = new Keyframe[n + 1]; for (int i = 0; i <= n; i++) { float t = (v[Mathf.Min(n, i + 1)] - v[Mathf.Max(0, i - 1)]) * n / (Mathf.Min(n, i + 1) - Mathf.Max(0, i - 1)); k[i] = new Keyframe((float)i / n, v[i], t, t); } return new AnimationCurve(k);
    }

    [MenuItem("Tools/Scout/Bake Roll and Ledge Moves")]
    public static string BakeMoves()
    {
        string log; using (ScoutRig r = new ScoutRig()) { AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_Idle.anim"); log = Moves(r, null); } AssetDatabase.SaveAssets(); return log;
    }

    private static string Moves(ScoutRig r, float[] idle)
    {
        string log = "\nroll "; ScoutMoveSet m = AssetDatabase.LoadAssetAtPath<ScoutMoveSet>(MovePath); if (m == null) { m = ScriptableObject.CreateInstance<ScoutMoveSet>(); AssetDatabase.CreateAsset(m, MovePath); }
        const int nr = 60, nc = 90; Vector3[] hips, root; float[] travel; log += SolveRoll(r, nr, out hips, out travel); m.RollForward = Line(travel);
        r.Bake("Roll", ScoutMoveSet.RollLength, nr, false, u => { int f = Mathf.RoundToInt(u * nr); rollShift = travel[f]; RollPose(r, u, hips[f]); }, 0f, idle); rollShift = 0f;
        r.Bake("HangCatch", ScoutMoveSet.CatchLength, 28, false, u => Catch(r, u, false), 0f); r.Bake("HangCatchFree", ScoutMoveSet.SwingLength, 48, false, u => Catch(r, u, true), 0f); r.Bake("HangIdle", 4f, 48, true, u => HangPose(r, u, 1f), 0f); r.Bake("HangFree", 2.6f, 40, true, u => HangPose(r, u, 0f), 0f);
        r.Bake("HangLeft", ScoutMoveSet.ShimmyLength, 44, true, u => Shimmy(r, u, -1f, false), 0f); r.Bake("HangRight", ScoutMoveSet.ShimmyLength, 44, true, u => Shimmy(r, u, 1f, false), 0f); r.Bake("HangLeftFree", ScoutMoveSet.ShimmyLength, 44, true, u => Shimmy(r, u, -1f, true), 0f); r.Bake("HangRightFree", ScoutMoveSet.ShimmyLength, 44, true, u => Shimmy(r, u, 1f, true), 0f);
        log += "\n" + SolveClimb(r, nc, out root); m.ClimbUp = Line(root.Select(v => v.y).ToArray()); m.ClimbForward = Line(root.Select(v => v.z).ToArray()); r.Bake("Climb", ScoutMoveSet.ClimbLength, nc, false, u => ClimbPose(r, u, root[Mathf.RoundToInt(u * nc)], false), 0f); r.Bake("ClimbFree", ScoutMoveSet.ClimbLength, nc, false, u => ClimbPose(r, u, root[Mathf.RoundToInt(u * nc)], true), 0f);
        log += BakeCarry(r, m); EditorUtility.SetDirty(m); return log;
    }
}
