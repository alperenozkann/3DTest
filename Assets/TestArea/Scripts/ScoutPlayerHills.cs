using UnityEngine;

/// <summary>Hills, water and load: how steep the ground is, what that costs, how she leans into it and how she stands on it.</summary>
public partial class ScoutPlayer
{
    [Header("Hills, water, load")]
    [Tooltip("Share of the speed left on a 30 degree climb.")]
    [SerializeField] private float uphillSpeed = 0.64f;
    [Tooltip("Share of the speed left with something in the arms.")]
    [SerializeField] private float loadedWalk = 0.80f;
    [SerializeField] private float loadedRun = 0.72f;
    [Tooltip("Surface of the pond.")]
    [SerializeField] private Renderer water;

    private const float SoleHeight = 0.089f, BallAhead = 0.110f, HeelBehind = -0.052f; // of the boots, from the ankle

    private float climb, across, stride = 1f, stance, upright, heave, strain, breath;
    private readonly float[] onThigh = new float[2];

    /// <summary>Steepness ahead (+ rising) and to the right (+ rising), in degrees.</summary>
    private void Survey(float dt)
    {
        Vector3 p = transform.position, f = transform.forward * 0.32f, r = transform.right * 0.28f;
        bool ground = mode != Mode.Air && mode != Mode.Hang && mode != Mode.Climb;
        float k = 1f - Mathf.Exp(-9f * dt);
        climb = Mathf.Lerp(climb, ground ? Steep(p + f, p - f, 0.64f) : 0f, k);
        across = Mathf.Lerp(across, ground ? Steep(p + r, p - r, 0.56f) : 0f, k);
        stride = climb < 0f ? Mathf.Lerp(1f, 0.74f, Mathf.InverseLerp(-7f, -32f, climb)) : Mathf.Lerp(1f, 0.86f, Mathf.InverseLerp(7f, 32f, climb));
    }

    private float Steep(Vector3 a, Vector3 b, float apart)
    {
        float y = transform.position.y;
        if (!Ground(a, y + 0.7f, out float ya) || ya < y - 0.6f) ya = y;
        if (!Ground(b, y + 0.7f, out float yb) || yb < y - 0.6f) yb = y;
        return Mathf.Clamp(Mathf.Atan2(ya - yb, apart) * Mathf.Rad2Deg, -46f, 46f);
    }

    private float Depth { get { return water == null || !Inside(water.bounds, transform.position) ? 0f : Mathf.Max(0f, water.bounds.max.y - transform.position.y); } }

    private static bool Inside(Bounds b, Vector3 p) { return p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z; }

    /// <summary>What a climb, water and a load leave of the speed.</summary>
    private float Share(bool run)
    {
        float k = climb > 0f ? Mathf.Lerp(1f, uphillSpeed, Mathf.InverseLerp(5f, 30f, climb)) : Mathf.Lerp(1f, 0.86f, Mathf.InverseLerp(-12f, -30f, climb));
        k *= Mathf.Lerp(1f, run ? 0.58f : 0.68f, Mathf.InverseLerp(29f, 41f, Mathf.Abs(climb))); // steeper than that nobody runs
        if (item != null) k *= run ? loadedRun : loadedWalk;
        return k * Mathf.Lerp(1f, run ? 0.38f : 0.62f, Mathf.InverseLerp(0.15f, 0.70f, Depth));
    }

    /// <summary>Uphill the body leans in, works with every step and is out of breath at the top; downhill it sits back. Standing still, the weight goes over the feet.</summary>
    private void Hillside(float dt)
    {
        bool on = mode == Mode.Ground || mode == Mode.Stop, still = mode == Mode.Ground && speed < 0.12f && !crouched;
        // Only real slopes change the stance, not stairs.
        float tilt = Mathf.Max(Vector3.Angle(legs[0].Normal, Vector3.up), Vector3.Angle(legs[1].Normal, Vector3.up)), slope = Mathf.InverseLerp(4f, 10f, tilt);
        stance = Mathf.MoveTowards(stance, still ? slope : 0f, dt * (still ? 3f : 6f));
        float s = Mathf.SmoothStep(0f, 1f, stance), up = Mathf.InverseLerp(5f, 30f, climb), pace01 = Mathf.InverseLerp(0.2f, walkSpeed, speed);

        float gain = climb > 0f ? Mathf.Lerp(0.34f * pace01, 0.30f, s) : Mathf.Lerp(0.15f * pace01, 0.05f, s);
        bool working = on && climb > 8f && speed > 0.6f;
        strain = Mathf.Clamp01(strain + dt * (working ? up * (0.10f + 0.07f * speed) : -0.10f));
        upright = Mathf.Lerp(upright, on ? Mathf.Clamp(climb * gain, -6f, 11f) + Mathf.InverseLerp(25f, 40f, climb) * Mathf.Lerp(9f * pace01, 15f, s) + 4f * strain * (1f - pace01) : 0f, 1f - Mathf.Exp(-7f * dt));

        // Every step is a push: the chest dips as the leg takes the weight.
        float beat = state == "Move" ? Mathf.Sin(4f * Mathf.PI * Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) + 0.6f) : 0f;
        heave = Mathf.Lerp(heave, on ? beat * up * pace01 * 2.6f : 0f, 1f - Mathf.Exp(-16f * dt));
        breath += dt * Mathf.Lerp(1.8f, 3.1f, strain);
        float air = Mathf.Sin(breath * 2f) * strain * (1f - 0.6f * pace01) * 2.4f;

        Vector3 right = transform.right;
        float down = on ? Mathf.InverseLerp(-7f, -32f, climb) * pace01 : 0f, steps = state == "Move" ? stride : 1f;
        float lift = Mathf.InverseLerp(4f, 24f, Mathf.Abs(climb)) * s, side = Mathf.InverseLerp(4f, 24f, Mathf.Abs(across)) * s;
        hips.position += transform.forward * ((climb > 0f ? 0.035f : -0.020f) * lift * plant) + right * (Mathf.Sign(across) * 0.022f * side * plant) + Vector3.down * ((0.020f * Mathf.Max(lift, side) + 0.035f * down) * plant);
        hips.rotation = Quaternion.AngleAxis(upright * 0.35f * plant, right) * hips.rotation;
        spine.rotation = Quaternion.AngleAxis(upright * (0.60f - 0.35f * plant) + heave * 0.4f, right) * spine.rotation;
        chest.rotation = Quaternion.AngleAxis(upright * 0.40f + heave * 0.6f - air, right) * chest.rotation;
        neck.rotation = Quaternion.AngleAxis(-upright * 0.45f - heave * 0.4f, right) * neck.rotation;
        head.rotation = Quaternion.AngleAxis(-upright * 0.45f - heave * 0.4f + air * 0.7f, right) * head.rotation;

        // One foot ahead along the slope, feet wider apart across it.
        Vector3 ahead = transform.forward;
        for (int i = 0; i < 2; i++)
        {
            float sg = i == 0 ? -1f : 1f;
            bool high = sg * across > 0f;
            legs[i].At += ahead * (Vector3.Dot(legs[i].At - hips.position, ahead) * (steps - 1f) * plant); // shorter steps, as quick as the speed asks for
            legs[i].At += ahead * (-sg * 0.085f * lift + (high ? -0.035f : 0.030f) * side) + right * (sg * (0.030f * side + 0.012f * lift));
            legs[i].Turn = Quaternion.AngleAxis(sg * 7f * lift, Vector3.up) * legs[i].Turn;
        }
    }

    /// <summary>Standing on a steep hillside, a hand rests on the thigh of the leg that stands higher. Runs after the legs are in place.</summary>
    private void Thighs(float dt)
    {
        float s = Mathf.SmoothStep(0f, 1f, stance) * Mathf.InverseLerp(25f, 33f, steepness);
        for (int i = 0; i < 2; i++)
        {
            Leg l = legs[i], a = arms[i];
            Vector3 h = l.Hip.position, k = l.Knee.position, d = (k - h).normalized, n = Vector3.ProjectOnPlane(Vector3.up * 0.5f + transform.forward * 0.85f, d).normalized, at = Vector3.Lerp(h, k, 0.66f) + n * 0.088f;
            float far = Vector3.Distance(a.Hip.position, at), want = item == null && !hoodBusy && mode == Mode.Ground ? s * Mathf.InverseLerp(30f, 42f, Vector3.Angle(d, Vector3.down)) * Mathf.InverseLerp(ArmReach + 0.07f, ArmReach + 0.01f, far) : 0f;
            onThigh[i] = Mathf.MoveTowards(onThigh[i], want, dt * (want > onThigh[i] ? 2.4f : 4.5f));
            if (onThigh[i] <= 0f) continue;
            float g = Mathf.SmoothStep(0f, 1f, onThigh[i]), sg = i == 0 ? -1f : 1f;
            Quaternion free = a.Foot.rotation, turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(d - transform.right * (sg * 0.55f), n).normalized, n) * Quaternion.Inverse(Quaternion.LookRotation(fingersTo[i], -palmTo[i]));
            Reach(a, Vector3.Lerp(a.Foot.position, at - turn * fingersTo[i] * PalmAhead - turn * palmTo[i] * PalmThick, g), transform.forward);
            a.Foot.rotation = Quaternion.Slerp(free, turn, g);
            Spread(i, g * 0.35f);
        }
    }

    /// <summary>The sole follows the ground only as far as an ankle bends. Beyond that the heel hangs in the air uphill and the toes downhill, like real feet.</summary>
    private static Quaternion Tread(Vector3 n, Vector3 toes, out float raise, out Quaternion toe)
    {
        Vector3 f = Flat(toes).normalized, r = Vector3.Cross(Vector3.up, f);
        float pitch = Mathf.Atan2(-Vector3.Dot(n, f), n.y), roll = Mathf.Atan2(-Vector3.Dot(n, r), n.y), p = Limit(pitch, pitch > 0f ? 0.25f : 0.33f), q = Limit(roll, 0.12f);
        raise = Mathf.Max(Above(pitch, p, BallAhead), Above(pitch, p, HeelBehind)) - SoleHeight - Mathf.Min(0.010f, 0.06f * Mathf.Abs(pitch - p)) + 0.022f * Mathf.Abs(roll - q);
        toe = Quaternion.AngleAxis(-Mathf.Clamp(pitch - p, -0.16f, 0.45f) * Mathf.Rad2Deg, r);
        return Quaternion.AngleAxis(-p * Mathf.Rad2Deg, r) * Quaternion.AngleAxis(q * Mathf.Rad2Deg, f);
    }

    /// <summary>Height the ankle needs so that one point of the sole just touches the slope.</summary>
    private static float Above(float slope, float p, float z) { return Mathf.Tan(slope) * (z * Mathf.Cos(p) + SoleHeight * Mathf.Sin(p)) + SoleHeight * Mathf.Cos(p) - z * Mathf.Sin(p); }

    private static float Limit(float x, float most) { return most * (float)System.Math.Tanh(x / most); }
}
