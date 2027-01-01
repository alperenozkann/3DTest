using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Poses the scout prefab with IK/FK in the editor and bakes the result into humanoid clips.</summary>
public partial class ScoutRig : IDisposable
{
    public const float Ankle = 0.089f, Ball = 0.110f, Heel = 0.052f, Toe = 0.185f;
    public readonly GameObject Root;
    public readonly Dictionary<string, Transform> B = new Dictionary<string, Transform>();
    private readonly Dictionary<Transform, Vector3> lp = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Quaternion> lr = new Dictionary<Transform, Quaternion>();
    private readonly Dictionary<Transform, Quaternion> wr = new Dictionary<Transform, Quaternion>();
    private readonly Dictionary<Transform, Vector3> wp = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<string, Vector3> curlAxis = new Dictionary<string, Vector3>();
    private readonly HumanPoseHandler handler;
    public Quaternion Thorax = Quaternion.identity;

    public ScoutRig()
    {
        Root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab"));
        Root.hideFlags = HideFlags.DontSave;
        Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        handler = new HumanPoseHandler(Root.GetComponent<Animator>().avatar, Root.transform);
        foreach (Transform t in Root.GetComponentsInChildren<Transform>()) { B[t.name] = t; lp[t] = t.localPosition; lr[t] = t.localRotation; wr[t] = t.rotation; wp[t] = t.position; }
        foreach (string s in new[] { "Left", "Right" })
        {
            float sg = s == "Left" ? -1f : 1f;
            Vector3 across = wp[B[s + "LittleProximal"]] - wp[B[s + "IndexProximal"]];
            foreach (string f in new[] { "Index", "Middle", "Ring", "Little", "Thumb" })
                foreach (string j in new[] { "Proximal", "Intermediate", "Distal" })
                {
                    Transform t = B[s + f + j];
                    Vector3 dir = (wp[B[s + f + "Distal"]] - wp[B[s + f + "Proximal"]]).normalized;
                    Vector3 palm = Vector3.Cross(dir, across).normalized;
                    if (Vector3.Dot(palm, new Vector3(-sg, -1f, 0f)) < 0f) palm = -palm;
                    curlAxis[t.name] = Quaternion.Inverse(wr[t.parent]) * Vector3.Cross(dir, f == "Thumb" ? (palm + across.normalized * 0.8f).normalized : palm).normalized;
                }
        }
    }

    public void Dispose() { handler.Dispose(); UnityEngine.Object.DestroyImmediate(Root); }
    public static float Sg(string s) { return s == "Left" ? -1f : 1f; }
    public static Quaternion Rx(float d) { return Quaternion.AngleAxis(d, Vector3.right); }
    public static Quaternion Ry(float d) { return Quaternion.AngleAxis(d, Vector3.up); }
    public static Quaternion Rz(float d) { return Quaternion.AngleAxis(d, Vector3.forward); }
    public Vector3 Bind(string n) { return wp[B[n]]; }

    public void Reset() { foreach (KeyValuePair<Transform, Vector3> k in lp) { k.Key.localPosition = k.Value; k.Key.localRotation = lr[k.Key]; } Thorax = Quaternion.identity; }

    /// <summary>Pelvis offset is relative to the bind pose; the three rotations are world-space deltas from bind.</summary>
    public void Body(Vector3 pelvis, Quaternion pelvisRot, Quaternion thorax, Quaternion head)
    {
        Transform h = B["Hips"];
        h.position = wp[h] + pelvis;
        h.rotation = pelvisRot * wr[h];
        Thorax = thorax;
        Set("Spine", Quaternion.Slerp(pelvisRot, thorax, 0.30f));
        Set("Chest", Quaternion.Slerp(pelvisRot, thorax, 0.68f));
        Set("UpperChest", thorax);
        Set("Neck", Quaternion.Slerp(thorax, head, 0.45f));
        Set("Head", head);
    }

    private void Set(string n, Quaternion delta) { B[n].rotation = delta * wr[B[n]]; }

    private static Quaternion Frame(Vector3 dir, Vector3 axis) { return Quaternion.LookRotation(dir, axis); }

    /// <summary>Ankle position for a foot resting on the ground, pivoting on the ball (pitch above 0) or the heel (below 0).</summary>
    public static Vector3 AnkleAt(float x, float z, float pitch, float yaw)
    {
        Quaternion q = Ry(yaw); Vector3 f = q * Vector3.forward, a0 = new Vector3(x, Ankle, z);
        Vector3 pivot = pitch >= 0f ? a0 + f * Ball : a0 - f * Heel; pivot.y = 0f;
        return pivot + Quaternion.AngleAxis(pitch, q * Vector3.right) * (a0 - pivot);
    }

    public static float SoleLow(Vector3 ankle, float pitch, float toePitch, float yaw)
    {
        Quaternion q = Ry(yaw), p = Quaternion.AngleAxis(pitch, q * Vector3.right), t = Quaternion.AngleAxis(toePitch, q * Vector3.right); Vector3 f = q * Vector3.forward;
        Vector3 ball = ankle + p * (f * Ball + Vector3.down * Ankle), heel = ankle + p * (-f * Heel + Vector3.down * Ankle), tip = ball + t * (f * (Toe - Ball));
        return Mathf.Min(ball.y, Mathf.Min(heel.y, tip.y));
    }

    public float LegReach(string s) { return (wp[B[s + "UpperLeg"]] - wp[B[s + "LowerLeg"]]).magnitude + (wp[B[s + "LowerLeg"]] - wp[B[s + "Foot"]]).magnitude; }

    public void Leg(string s, Vector3 ankle, float pitch, float yaw, float toePitch, float kneeOut)
    {
        Transform u = B[s + "UpperLeg"], l = B[s + "LowerLeg"], f = B[s + "Foot"], t = B[s + "Toes"];
        float a = (wp[l] - wp[u]).magnitude, b = (wp[f] - wp[l]).magnitude;
        Vector3 to = ankle - u.position; float d = Mathf.Clamp(to.magnitude, 0.25f, (a + b) * 0.9985f); to.Normalize();
        Vector3 pole = Ry(yaw * 0.7f + kneeOut * Sg(s)) * Vector3.forward + Vector3.up * 0.25f;
        Vector3 bend = Vector3.ProjectOnPlane(pole, to).normalized, axis = Vector3.Cross(bend, to).normalized;
        float c = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 thigh = to * c + bend * Mathf.Sqrt(1f - c * c), knee = u.position + thigh * a, shin = (u.position + to * d - knee).normalized;
        Vector3 bAxis(Vector3 dir) { return Vector3.ProjectOnPlane(Vector3.Cross(Vector3.forward, Vector3.down), dir).normalized; }
        Vector3 du = (wp[l] - wp[u]).normalized, dl = (wp[f] - wp[l]).normalized;
        u.rotation = Frame(thigh, axis) * Quaternion.Inverse(Frame(du, bAxis(du))) * wr[u];
        l.rotation = Frame(shin, axis) * Quaternion.Inverse(Frame(dl, bAxis(dl))) * wr[l];
        Vector3 fd = wp[t] - wp[f]; float yaw0 = Mathf.Atan2(fd.x, fd.z) * Mathf.Rad2Deg;
        f.rotation = Ry(yaw) * Rx(pitch) * Ry(-yaw0) * wr[f];
        t.rotation = Ry(yaw) * Rx(toePitch) * Ry(-yaw0) * wr[t];
    }

    public struct ArmPose { public float Flex, Abd, Rot, Elbow, Pron, WristFwd, WristIn, Curl, Clav; }

    /// <summary>Extra abduction (degrees) that keeps the left / right arm clear of the body; filled in by Bake.</summary>
    public readonly float[] Extra = new float[2];
    /// <summary>Clearance used on the first frame of the clip baked last.</summary>
    public readonly float[] First = new float[2];
    private readonly ArmPose[] last = new ArmPose[2];
    private static int Id(string s) { return s == "Left" ? 0 : 1; }

    /// <summary>Flex: forward swing, Abd: away from the body, Rot: forearm turning inwards, Pron: palm turning back.</summary>
    public void Arm(string s, ArmPose p)
    {
        last[Id(s)] = p; p.Abd += Extra[Id(s)]; float sg = Sg(s);
        Transform cl = B[s + "Shoulder"];
        cl.rotation = Thorax * Ry(sg * -p.Clav) * wr[cl];
        Quaternion fx = Rx(-p.Flex);
        Vector3 d = fx * new Vector3(sg * Mathf.Sin(p.Abd * Mathf.Deg2Rad), -Mathf.Cos(p.Abd * Mathf.Deg2Rad), 0f);
        Vector3 g = Vector3.ProjectOnPlane(fx * Vector3.forward, d).normalized;
        Vector3 med = Vector3.ProjectOnPlane(new Vector3(-sg, 0f, 0f), d); med = Vector3.ProjectOnPlane(med, g).normalized;
        g = (g * Mathf.Cos(p.Rot * Mathf.Deg2Rad) + med * Mathf.Sin(p.Rot * Mathf.Deg2Rad)).normalized;
        ApplyArm(s, Thorax * d, Thorax * Vector3.Cross(d, g).normalized, p.Elbow, p.Pron);
        Hand(s, p);
    }

    private void ApplyArm(string s, Vector3 d, Vector3 k, float elbow, float pron)
    {
        float sg = Sg(s);
        Transform u = B[s + "UpperArm"], l = B[s + "LowerArm"], h = B[s + "Hand"];
        Vector3 du = (wp[l] - wp[u]).normalized, dl = (wp[h] - wp[l]).normalized;
        Vector3 ku = Vector3.Cross(du, Vector3.forward).normalized, kl = Vector3.ProjectOnPlane(ku, dl).normalized;
        u.rotation = Frame(d, k) * Quaternion.Inverse(Frame(du, ku)) * wr[u];
        Vector3 d2 = Quaternion.AngleAxis(elbow, k) * d;
        l.rotation = Quaternion.AngleAxis(sg * pron, d2) * Frame(d2, k) * Quaternion.Inverse(Frame(dl, kl)) * wr[l];
        h.localRotation = lr[h];
    }

    public void Hand(string s, ArmPose p)
    {
        Transform h = B[s + "Hand"], l = B[s + "LowerArm"];
        Vector3 dir = (h.position - l.position).normalized;
        Vector3 across = Quaternion.Inverse(wr[h]) * (wp[B[s + "IndexProximal"]] - wp[B[s + "LittleProximal"]]); // towards the thumb
        Vector3 thumb = Vector3.ProjectOnPlane(h.rotation * across, dir).normalized;
        Vector3 palm = Vector3.Cross(dir, thumb) * Sg(s);
        h.rotation = Quaternion.AngleAxis(p.WristFwd, Vector3.Cross(dir, thumb)) * Quaternion.AngleAxis(p.WristIn, Vector3.Cross(dir, palm)) * h.rotation;
        int i = 0;
        foreach (string f in new[] { "Index", "Middle", "Ring", "Little" })
        {
            float c = p.Curl * (0.75f + 0.17f * i++);
            Curl(s + f + "Proximal", c * 0.8f); Curl(s + f + "Intermediate", c); Curl(s + f + "Distal", c * 0.55f);
        }
        Curl(s + "ThumbProximal", p.Curl * 0.12f); Curl(s + "ThumbIntermediate", p.Curl * 0.28f); Curl(s + "ThumbDistal", p.Curl * 0.35f);
    }

    private void Curl(string n, float deg) { Transform t = B[n]; t.localRotation = Quaternion.AngleAxis(deg, curlAxis[n]) * lr[t]; }

    /// <summary>Two-bone IK to a wrist target given in thorax space (bind-pose world coordinates).</summary>
    public void ArmTo(string s, Vector3 target, Vector3 pole, float pron, ArmPose hand)
    {
        Transform cl = B[s + "Shoulder"];
        cl.rotation = Thorax * Rz(Sg(s) * hand.Clav) * wr[cl];
        Transform u = B[s + "UpperArm"], l = B[s + "LowerArm"], h = B[s + "Hand"], c = B["UpperChest"];
        Vector3 goal = c.position + Thorax * (target - wp[c]);
        float a = (wp[l] - wp[u]).magnitude, b = (wp[h] - wp[l]).magnitude;
        Vector3 to = goal - u.position; float d = Mathf.Clamp(to.magnitude, 0.12f, (a + b) * 0.995f); to.Normalize();
        Vector3 bend = Vector3.ProjectOnPlane(Thorax * pole, to).normalized; float cs = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 up = to * cs + bend * Mathf.Sqrt(1f - cs * cs), fore = (to * d - up * a).normalized, k = Vector3.Cross(up, fore).normalized;
        ApplyArm(s, up, k, Vector3.Angle(up, fore), pron);
        Hand(s, hand);
    }

    // ---- clearance ------------------------------------------------------------------------------------------------
    private struct Dot { public Transform Bone; public Vector3 Local; }
    private readonly List<Dot>[] dots = new List<Dot>[2]; private ScoutBody body; private MeshProbe probe; public string Log = "";

    private void Prepare()
    {
        if (body != null) return; body = new ScoutBody(Root); probe = new MeshProbe(); Reset(); body.Bake();
        for (int k = 0; k < 2; k++)
        {
            dots[k] = new List<Dot>(); List<Vector3> taken = new List<Vector3>(); string s = k == 0 ? "Left" : "Right";
            foreach (string pn in new[] { "Gloves", "Tunic" })
            {
                ScoutBody.Part p = body.Parts[pn];
                for (int i = 0; i < p.W.Length; i++)
                {
                    if (!p.Bone[i].StartsWith(s) || !ScoutBody.IsHand(p.Bone[i])) continue; bool free = true; foreach (Vector3 o in taken) if ((o - p.W[i]).sqrMagnitude < 0.011f * 0.011f) { free = false; break; } if (!free) continue;
                    taken.Add(p.W[i]); Transform b = B[p.Bone[i]]; dots[k].Add(new Dot { Bone = b, Local = b.InverseTransformPoint(p.W[i]) });
                }
            }
        }
    }

    private bool Free(int k, float gap)
    {
        foreach (Dot o in dots[k]) { float s; int t; Vector3 a, n; if (probe.Nearest(o.Bone.TransformPoint(o.Local), gap, out s, out t, out a, out n)) return false; } return true;
    }

    /// <summary>For every frame: the smallest outward swing at which neither arm touches the body, searched from the outside in.</summary>
    private float[][] Clearance(int frames, bool loop, Action<float> pose, float gap)
    {
        Prepare(); float[][] need = { new float[frames + 1], new float[frames + 1] }; string[] sides = { "Left", "Right" };
        for (int f = 0; f <= frames; f++)
        {
            Extra[0] = Extra[1] = 0f; Reset(); pose(loop && f == frames ? 0f : (float)f / frames); probe.Clear(Vector3.zero);
            foreach (string part in new[] { "Tunic", "LeatherBodice", "Belt_Pouches", "Body", "Boots", "Head", "Cowl" }) { body.Bake(body.Parts[part]); body.Fill(probe, part, false); }
            for (int k = 0; k < 2; k++)
            {
                ArmPose p = last[k]; float e = 40f; for (; e > 0f; e -= 1.25f) { Extra[k] = e; Arm(sides[k], p); if (!Free(k, gap)) break; }
                need[k][f] = e >= 40f ? -1f : Mathf.Max(0f, e + 1.25f); Extra[k] = 0f; Arm(sides[k], p);
            }
        }
        int span = Mathf.Max(1, frames / 24), count = loop ? frames : frames + 1;
        for (int k = 0; k < 2; k++)
        {
            float[] a = need[k], w = new float[frames + 1], o = new float[frames + 1]; for (int f = 0; f <= frames; f++) if (a[f] < 0f) { Log += " blocked@" + f; a[f] = f > 0 ? a[f - 1] : 0f; }
            Func<float[], int, float> at = (v, i) => loop ? v[((i % count) + count) % count] : v[Mathf.Clamp(i, 0, frames)];
            for (int f = 0; f <= frames; f++) { float m = 0f; for (int j = -span * 2; j <= span * 2; j++) m = Mathf.Max(m, at(a, f + j)); w[f] = m; }
            for (int f = 0; f <= frames; f++) { float m = 0f, z = 0f; for (int j = -span * 3; j <= span * 3; j++) { float g = Mathf.Exp(-0.5f * j * j / (span * span * 2.2f)); m += at(w, f + j) * g; z += g; } o[f] = m / z; }
            need[k] = o; float top = 0f; foreach (float x in o) top = Mathf.Max(top, x); Log += " " + top.ToString("F0");
        }
        Extra[0] = Extra[1] = 0f; return need;
    }

    // ---- hands placed exactly ---------------------------------------------------------------------------------------
    /// <summary>Finger direction and palm normal of a hand in the current pose (world space).</summary>
    public void HandAxes(string s, out Vector3 fingers, out Vector3 palm)
    {
        Transform h = B[s + "Hand"]; Quaternion q = h.rotation * Quaternion.Inverse(wr[h]); Vector3 f0, p0; BindAxes(s, out f0, out p0); fingers = q * f0; palm = q * p0;
    }

    private void BindAxes(string s, out Vector3 f, out Vector3 p)
    {
        f = (wp[B[s + "MiddleProximal"]] - wp[B[s + "Hand"]]).normalized; Vector3 thumb = Vector3.ProjectOnPlane(wp[B[s + "IndexProximal"]] - wp[B[s + "LittleProximal"]], f).normalized; p = Vector3.Cross(f, thumb) * Sg(s);
    }

    /// <summary>Wrist at a world position with a given finger direction and palm normal; the forearm takes up the twist like a real one.</summary>
    public void HandTo(string s, Vector3 wrist, Vector3 fingers, Vector3 palm, Vector3 pole, ArmPose hand)
    {
        Transform cl = B[s + "Shoulder"]; cl.rotation = Thorax * Rz(Sg(s) * hand.Clav) * wr[cl]; Transform u = B[s + "UpperArm"], l = B[s + "LowerArm"], h = B[s + "Hand"];
        float a = (wp[l] - wp[u]).magnitude, b = (wp[h] - wp[l]).magnitude; Vector3 to = wrist - u.position; float d = Mathf.Clamp(to.magnitude, 0.12f, (a + b) * 0.995f); to.Normalize();
        Vector3 bend = Vector3.ProjectOnPlane(pole, to).normalized; float cs = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f); Vector3 up = to * cs + bend * Mathf.Sqrt(1f - cs * cs), fore = (to * d - up * a).normalized, k = Vector3.Cross(up, fore).normalized;
        ApplyArm(s, up, k, Vector3.Angle(up, fore), 0f);
        Vector3 f0, p0; BindAxes(s, out f0, out p0); Vector3 have = Vector3.ProjectOnPlane(l.rotation * (Quaternion.Inverse(wr[l]) * p0), fore), want = Vector3.ProjectOnPlane(palm, fore);
        l.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(have, want, fore), -110f, 110f), fore) * l.rotation;
        palm = Vector3.ProjectOnPlane(palm, fingers).normalized; h.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(f0, p0)) * wr[h];
        int i = 0; foreach (string f in new[] { "Index", "Middle", "Ring", "Little" }) { float c = hand.Curl * (0.85f + 0.1f * i++); Curl(s + f + "Proximal", c * 0.75f); Curl(s + f + "Intermediate", c); Curl(s + f + "Distal", c * 0.6f); }
        Curl(s + "ThumbProximal", hand.Curl * 0.2f); Curl(s + "ThumbIntermediate", hand.Curl * 0.35f); Curl(s + "ThumbDistal", hand.Curl * 0.4f);
    }

    // ---- legs by joint angle, for poses in the air ------------------------------------------------------------------
    /// <summary>Hip and knee flexion in degrees; foot is the world pitch of the sole (positive = toes down).</summary>
    public void LegBend(string s, float hip, float knee, float side, float foot, float yaw, float toe)
    {
        Transform u = B[s + "UpperLeg"]; float a = (wp[B[s + "LowerLeg"]] - wp[u]).magnitude, b = (wp[B[s + "Foot"]] - wp[B[s + "LowerLeg"]]).magnitude, sg = Sg(s); Quaternion q = Ry(sg * yaw * 0.5f) * Rz(sg * side);
        Vector3 thigh = q * Rx(-hip) * Vector3.down, shin = q * Rx(-hip + knee) * Vector3.down; Leg(s, u.position + thigh * a + shin * b, foot, sg * yaw, foot + toe, 2f);
    }

    private static string Prop(string m)
    {
        foreach (string s in new[] { "Left", "Right" })
            foreach (string f in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                if (m.StartsWith(s + " " + f + " ")) return s + "Hand." + f + "." + m.Substring((s + " " + f + " ").Length);
        return m;
    }

    public AnimationClip Bake(string name, float length, int frames, bool loop, Action<float> pose, float gap = 0.007f, float[] keepExtra = null)
    {
        Log += "\n" + name + ":"; float[][] extra = gap > 0f ? Clearance(frames, loop, pose, gap) : null;
        string[] mus = HumanTrait.MuscleName; int n = mus.Length;
        AnimationCurve[] c = new AnimationCurve[n + 7]; for (int i = 0; i < c.Length; i++) c[i] = new AnimationCurve();
        HumanPose hp = new HumanPose(); Quaternion last = Quaternion.identity;
        for (int f = 0; f <= frames; f++)
        {
            float u = (float)f / frames, t = u * length;
            if (extra != null) { Extra[0] = extra[0][f]; Extra[1] = extra[1][f]; } else { Extra[0] = keepExtra != null ? keepExtra[0] : 0f; Extra[1] = keepExtra != null ? keepExtra[1] : 0f; }
            Reset(); pose(loop && f == frames ? 0f : u); handler.GetHumanPose(ref hp);
            for (int i = 0; i < n; i++) c[i].AddKey(new Keyframe(t, hp.muscles[i]));
            Quaternion q = hp.bodyRotation; if (f > 0 && Quaternion.Dot(last, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); last = q;
            float[] r = { hp.bodyPosition.x, hp.bodyPosition.y, hp.bodyPosition.z, q.x, q.y, q.z, q.w };
            for (int i = 0; i < 7; i++) c[n + i].AddKey(new Keyframe(t, r[i]));
        }
        First[0] = extra != null ? extra[0][0] : 0f; First[1] = extra != null ? extra[1][0] : 0f; Extra[0] = Extra[1] = 0f;
        string path = "Assets/TestArea/Animations/Scout_" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); bool isNew = clip == null;
        if (isNew) clip = new AnimationClip(); else clip.ClearCurves();
        clip.frameRate = 60f; string[] rt = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
        for (int i = 0; i < c.Length; i++)
        {
            Keyframe[] k = c[i].keys; int m = k.Length;
            for (int j = 0; j < m; j++)
            {
                int a = j - 1, b = j + 1; float dt = 2f;
                if (a < 0) { a = loop ? m - 2 : 0; if (!loop) dt = 1f; }
                if (b >= m) { b = loop ? 1 : m - 1; if (!loop) dt = 1f; }
                float tan = (k[b].value - k[a].value) / (dt * length / frames); k[j].inTangent = tan; k[j].outTangent = tan;
            }
            c[i].keys = k;
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), i < n ? Prop(mus[i]) : rt[i - n]), c[i]);
        }
        AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop; st.stopTime = length; st.loopBlendOrientation = st.loopBlendPositionY = st.loopBlendPositionXZ = true;
        st.keepOriginalOrientation = st.keepOriginalPositionY = st.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        if (isNew) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
        return clip;
    }
}
