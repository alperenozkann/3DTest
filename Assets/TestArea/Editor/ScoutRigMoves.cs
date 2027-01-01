using UnityEngine;

/// <summary>Posing helpers for moves in which the whole body turns over or hangs from the hands.</summary>
public partial class ScoutRig
{
    public Quaternion Pelvis = Quaternion.identity;

    public void BodyAt(Vector3 hips, Quaternion pelvis, Quaternion thorax, Quaternion head) { Pelvis = pelvis; Body(hips - Bind("Hips"), pelvis, thorax, head); }

    public Vector3 Shoulders { get { return (B["LeftUpperArm"].position + B["RightUpperArm"].position) * 0.5f; } }

    /// <summary>Places the body so that the middle between the shoulder joints is at the given point.</summary>
    public void BodyByShoulders(Vector3 mid, Quaternion pelvis, Quaternion thorax, Quaternion head)
    {
        Pelvis = pelvis; Body(Vector3.zero, pelvis, thorax, head); Body(mid - Shoulders, pelvis, thorax, head);
    }

    /// <summary>Leg by joint angles relative to the pelvis, whichever way up the body is. foot: pointing the toes, in degrees.</summary>
    public void LegFk(string s, float hip, float knee, float side, float twist, float foot, float toe)
    {
        float sg = Sg(s); Quaternion q = Pelvis * Ry(sg * twist) * Rz(sg * side); Transform u = B[s + "UpperLeg"], l = B[s + "LowerLeg"], f = B[s + "Foot"], t = B[s + "Toes"];
        u.rotation = q * Rx(-hip) * wr[u]; l.rotation = q * Rx(knee - hip) * wr[l]; f.rotation = q * Rx(knee - hip + foot) * wr[f]; t.rotation = q * Rx(knee - hip + foot + toe) * wr[t];
    }

    /// <summary>Two-bone leg to an ankle position; foot and toes are world turns of a flat, forward-pointing foot.</summary>
    public void LegTo(string s, Vector3 ankle, Quaternion foot, Quaternion toes, Vector3 pole)
    {
        Transform u = B[s + "UpperLeg"], l = B[s + "LowerLeg"], f = B[s + "Foot"], t = B[s + "Toes"]; float a = (wp[l] - wp[u]).magnitude, b = (wp[f] - wp[l]).magnitude;
        Vector3 to = ankle - u.position; float d = Mathf.Clamp(to.magnitude, 0.21f, (a + b) * 0.9985f); to.Normalize(); Vector3 bend = Vector3.ProjectOnPlane(pole, to).normalized, axis = Vector3.Cross(bend, to).normalized; float c = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 thigh = to * c + bend * Mathf.Sqrt(1f - c * c), knee = u.position + thigh * a, shin = (u.position + to * d - knee).normalized, du = (wp[l] - wp[u]).normalized, dl = (wp[f] - wp[l]).normalized, side = Vector3.Cross(Vector3.forward, Vector3.down);
        u.rotation = Frame(thigh, axis) * Quaternion.Inverse(Frame(du, Vector3.ProjectOnPlane(side, du).normalized)) * wr[u]; l.rotation = Frame(shin, axis) * Quaternion.Inverse(Frame(dl, Vector3.ProjectOnPlane(side, dl).normalized)) * wr[l];
        Vector3 fd = wp[t] - wp[f]; float yaw0 = Mathf.Atan2(fd.x, fd.z) * Mathf.Rad2Deg; f.rotation = foot * Ry(-yaw0) * wr[f]; t.rotation = toes * Ry(-yaw0) * wr[t];
    }

    /// <summary>Moves the leg from its present pose towards a planted one, k = 0..1.</summary>
    public void LegReach(string s, float k, Vector3 ankle, Quaternion foot, Quaternion toes, Vector3 pole)
    {
        if (k <= 0f) return; Transform u = B[s + "UpperLeg"], l = B[s + "LowerLeg"], f = B[s + "Foot"], t = B[s + "Toes"]; Quaternion fq = f.rotation, tq = t.rotation; Vector3 rest = l.position - Vector3.Lerp(u.position, f.position, 0.5f);
        LegTo(s, Vector3.Lerp(f.position, ankle, k), foot, toes, rest.sqrMagnitude > 1e-4f ? Vector3.Slerp(rest.normalized, pole.normalized, k) : pole); f.rotation = Quaternion.Slerp(fq, f.rotation, k); t.rotation = Quaternion.Slerp(tq, t.rotation, k);
    }

    /// <summary>Leg with the knee in the direction of a point and the shin along a line; k blends from the present pose.</summary>
    public void Kneel(string s, float k, Vector3 knee, Vector3 shin, Quaternion foot, Quaternion toes)
    {
        Transform u = B[s + "UpperLeg"], l = B[s + "LowerLeg"], f = B[s + "Foot"]; Vector3 kn = u.position + (knee - u.position).normalized * (wp[l] - wp[u]).magnitude, an = kn + shin.normalized * (wp[f] - wp[l]).magnitude; LegReach(s, k, an, foot, toes, kn - Vector3.Lerp(u.position, an, 0.5f));
    }

    /// <summary>Moves the arm from its present pose towards a hand placed in the world, k = 0..1.</summary>
    public void Reach(string s, float k, Vector3 wrist, Vector3 fingers, Vector3 palm, Vector3 pole, ArmPose hand)
    {
        if (k <= 0f) return; Transform h = B[s + "Hand"], e = B[s + "LowerArm"], u = B[s + "UpperArm"]; Vector3 f0, p0; HandAxes(s, out f0, out p0); Vector3 rest = e.position - Vector3.Lerp(u.position, h.position, 0.5f);
        Quaternion turn = Quaternion.Slerp(Quaternion.LookRotation(f0, p0), Quaternion.LookRotation(fingers, Vector3.ProjectOnPlane(palm, fingers)), k); HandTo(s, Vector3.Lerp(h.position, wrist, k), turn * Vector3.forward, turn * Vector3.up, Vector3.Slerp(rest.normalized, pole.normalized, k), hand);
    }

    public void Fingers(string s, float root, float middle, float tip, float thumb)
    {
        foreach (string f in new[] { "Index", "Middle", "Ring", "Little" }) { Curl(s + f + "Proximal", root); Curl(s + f + "Intermediate", middle); Curl(s + f + "Distal", tip); }
        Curl(s + "ThumbProximal", thumb * 0.3f); Curl(s + "ThumbIntermediate", thumb * 0.6f); Curl(s + "ThumbDistal", thumb * 0.7f);
    }
}
