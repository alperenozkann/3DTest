using UnityEngine;

/// <summary>Rock too steep to walk on: she turns to it, leans in and climbs on hands and feet. A hand or a foot stays where it was put until it is its turn to move on.</summary>
public partial class ScoutPlayer
{
    [Header("Steep rock")]
    [Tooltip("Steepness in degrees from which she needs her hands.")]
    [SerializeField] private float handsFrom = 42f;
    [Tooltip("Steepest rock she can still hold on to.")]
    [SerializeField] private float steepest = 62f;
    [Tooltip("Speed along the rock.")]
    [SerializeField] private float scrambleSpeed = 0.60f;
    [SerializeField] private float scrambleHurry = 1.05f;
    [Tooltip("Hips above the rock, and how far they are pushed towards it.")]
    [SerializeField] private float rockHips = 0.80f;
    [SerializeField] private float rockIn = 0.18f;
    [Tooltip("Distance of the shoulders from the rock.")]
    [SerializeField] private float rockGap = 0.46f;

    private class Grasp
    {
        public Vector3 At, From; public Quaternion Turn = Quaternion.identity, FromTurn = Quaternion.identity; public float Swing = 1f, Length = 0.3f, Lift, Weight; public bool Placed;
        public Vector3 Now; public Quaternion NowTurn = Quaternion.identity;
        public bool Moving { get { return Swing < 1f; } }
    }

    private const float ArmReach = 0.52f, PalmAhead = 0.060f, PalmThick = 0.030f, TorsoLength = 0.434f;

    private readonly Grasp[] holds = { new Grasp(), new Grasp(), new Grasp(), new Grasp() }; // left hand, right hand, left foot, right foot
    private readonly Vector3[] fingersTo = new Vector3[2], palmTo = new Vector3[2];
    private readonly Transform[,][] fingers = new Transform[2, 4][];
    private Vector3 rockNormal = Vector3.up, creep;
    private float rockLevel, steepness, scramble, gait, still, flatTime, walkable, reachWork, glance, duck;

    private Vector3 Uphill { get { Vector3 u = -Flat(rockNormal); return u.sqrMagnitude > 1e-5f ? u.normalized : transform.forward; } }

    /// <summary>Rise of the rock for a step along v.</summary>
    private static float Rise(Vector3 normal, Vector3 v) { return -(normal.x * v.x + normal.z * v.z) / Mathf.Max(0.2f, normal.y); }

    private float RockHeight(Vector3 at) { return transform.position.y + rockLevel + Rise(rockNormal, at - transform.position); }

    private static bool Touch(Vector3 at, float y, out RaycastHit hit) { return Physics.Raycast(new Vector3(at.x, y + 1.30f, at.z), Vector3.down, out hit, 2.7f, Solid, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.25f; }

    private void FindPalms()
    {
        walkable = controller.slopeLimit;
        HumanBodyBones[,] first = { { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal }, { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal } };
        for (int i = 0; i < 2; i++)
        {
            Transform hand = arms[i].Foot;
            for (int f = 0; f < 4; f++)
            {
                Transform a = animator.GetBoneTransform(first[i, f]), b = animator.GetBoneTransform(first[i, f] + 1), c = animator.GetBoneTransform(first[i, f] + 2);
                fingers[i, f] = a == null || b == null || c == null ? new Transform[0] : new[] { a, b, c };
            }
            if (fingers[i, 1].Length == 0 || fingers[i, 0].Length == 0 || fingers[i, 3].Length == 0) { fingersTo[i] = Vector3.forward; palmTo[i] = Vector3.down; continue; }
            Vector3 along = (fingers[i, 1][0].position - hand.position).normalized, across = fingers[i, 0][0].position - fingers[i, 3][0].position, palm = Vector3.Cross(across, along).normalized * (i == 0 ? 1f : -1f);
            fingersTo[i] = Quaternion.Inverse(hand.rotation) * along;
            palmTo[i] = Quaternion.Inverse(hand.rotation) * palm;
        }
    }

    // ---- is this rock? ------------------------------------------------------------------------------------------------
    /// <summary>Measures the slope round the feet, and in the direction she wants to go.</summary>
    private void Feel(Vector3 wish, bool moving, float dt)
    {
        Vector3 p = transform.position, sum = Vector3.zero, at = Vector3.zero;
        int got = 0;
        for (int i = 0; i < 7; i++)
        {
            Vector3 o = i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.40f;
            if (!Touch(p + o, p.y, out RaycastHit hit)) continue;
            sum += hit.normal; at += hit.point; got++;
        }
        Vector3 n = got >= 5 ? sum.normalized : Vector3.up;
        float level = 0f;
        if (got > 0) { at /= got; level = at.y + Rise(n, p - at) - p.y; }

        // At the foot of a rock what counts is the face in front.
        if (moving || mode == Mode.Scramble)
        {
            Vector3 d = moving ? wish.normalized : transform.forward;
            if (Touch(p + d * 0.34f, p.y, out RaycastHit a) && Touch(p + d * 0.56f, p.y, out RaycastHit b))
            {
                Vector3 m = (a.normal + b.normal).normalized, u = -Flat(m).normalized;
                if (Vector3.Angle(m, Vector3.up) > handsFrom && Vector3.Dot(u, d) > 0.5f && Mathf.Abs(b.point.y - a.point.y - Rise(m, b.point - a.point)) < 0.06f) { n = m; level = a.point.y + Rise(m, p - a.point) - p.y; }
            }
        }
        float k = 1f - Mathf.Exp(-10f * dt);
        rockNormal = Vector3.Slerp(rockNormal, n, k);
        rockLevel = Mathf.Lerp(rockLevel, Mathf.Clamp(level, -0.6f, 0.3f), k * 1.5f > 1f ? 1f : k * 1.5f);
        steepness = Vector3.Angle(rockNormal, Vector3.up);
    }

    private bool TooSteep { get { return steepness > handsFrom && controller.enabled && controller.isGrounded && item == null && errand == null && !hoodBusy && (mode == Mode.Ground || mode == Mode.Stop || mode == Mode.Turn || mode == Mode.Pivot || (mode == Mode.Land && modeTime > 0.22f)); } }

    private void BeginScramble()
    {
        creep = Vector3.ClampMagnitude(transform.forward * speed + carry, 3f);
        speed = 0f; yawVelocity = 0f; carry = Vector3.zero;
        crouched = false;
        gait = 0.999f; still = 0f; flatTime = 0f;
        controller.slopeLimit = steepest;
        for (int i = 0; i < 4; i++)
        {
            Grasp h = holds[i];
            h.Swing = 1f; h.Placed = i > 1;
            if (i < 2) continue;
            Vector3 f = legs[i - 2].Foot.position;
            h.At = h.Now = Touch(f, transform.position.y, out RaycastHit hit) ? hit.point : f;
            h.Turn = h.NowTurn = transform.rotation;
        }
        Enter(Mode.Scramble);
        Play("Idle", 0.25f);
    }

    private void EndScramble()
    {
        controller.slopeLimit = walkable;
        speed = Mathf.Max(0f, Vector3.Dot(creep, transform.forward));
        carry = creep - transform.forward * speed;
        creep = Vector3.zero;
        Enter(Mode.Ground);
    }

    private void Scrambling(Vector3 wish, bool moving, bool run, float dt)
    {
        Vector3 up = Uphill, want = Vector3.zero;
        float off = Vector3.SignedAngle(transform.forward, up, Vector3.up);
        if (moving)
        {
            // Every push of arms and legs carries her on a little.
            Vector3 d = wish.normalized;
            float rise = Rise(rockNormal, d), v = (run ? scrambleHurry : scrambleSpeed) * (1f + 0.26f * Mathf.Sin(gait * 4f * Mathf.PI - 0.6f));
            want = d * (v / Mathf.Sqrt(1f + rise * rise) * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(50f, 110f, Mathf.Abs(off))));
        }
        creep = Vector3.MoveTowards(creep, want, (creep.sqrMagnitude > want.sqrMagnitude ? 6f : 3f) * dt);
        carry = creep;
        speed = 0f;
        yawVelocity = Mathf.Lerp(yawVelocity, Mathf.Clamp(off * 7f, -320f, 320f), 1f - Mathf.Exp(-12f * dt));
        transform.Rotate(0f, yawVelocity * dt, 0f);
        flatTime = steepness < handsFrom - 6f ? flatTime + dt : 0f;
        if (flatTime > 0.06f) EndScramble();
    }

    // ---- hands and feet, one after the other --------------------------------------------------------------------------
    /// <summary>Left hand with right foot, right hand with left foot. Standing still, everything goes back to a comfortable place.</summary>
    private void Pace(float dt, out Vector3 travel, out float stridden)
    {
        Vector3 v = mode == Mode.Scramble ? Flat(controller.velocity) : Vector3.zero;
        float rise = Rise(rockNormal, v), along = Mathf.Sqrt(v.sqrMagnitude + rise * rise);
        travel = v + Vector3.up * rise;
        stridden = 0f;
        if (along > 0.10f)
        {
            float length = Mathf.Lerp(0.42f, 0.60f, Mathf.InverseLerp(0.35f, 1.05f, along)), cycle = length / along;
            stridden = length;
            still = 0f;
            int was = Mathf.FloorToInt(gait * 2f);
            gait += dt / cycle;
            int now = Mathf.FloorToInt(gait * 2f);
            if (now != was) { int pair = now & 1; Raise(holds[pair], Mathf.Clamp(cycle * 0.40f, 0.17f, 0.42f), 0.06f); Raise(holds[3 - pair], Mathf.Clamp(cycle * 0.44f, 0.18f, 0.46f), 0.055f); }
        }
        else
        {
            still += dt;
            gait = Mathf.Ceil(gait * 2f - 0.02f) * 0.5f - 0.001f; // the next push starts at once
        }
    }

    private static void Raise(Grasp h, float length, float lift)
    {
        if (!h.Placed || h.Moving) return;
        h.From = h.At; h.FromTurn = h.Turn; h.Swing = 0f; h.Length = length; h.Lift = lift;
    }

    /// <summary>Moves one hold towards its place. Rest is where it would like to be if she stood still.</summary>
    private void Shift(Grasp h, Vector3 rest, Quaternion turn, Vector3 travel, float stridden, float dt)
    {
        if (!h.Moving) { h.Now = h.At; h.NowTurn = h.Turn; return; }
        h.Swing = Mathf.Min(1f, h.Swing + dt / h.Length);
        if (h.Swing <= 0f) { h.Now = h.From; h.NowTurn = h.FromTurn; return; } // not yet lifted
        Vector3 to = rest + travel * ((1f - h.Swing) * h.Length) + (stridden > 0f ? travel.normalized * (stridden * 0.28f) : Vector3.zero), n = rockNormal;
        if (Touch(to, RockHeight(to), out RaycastHit hit)) { to = hit.point; n = hit.normal; }
        float s = h.Swing * h.Swing * (3f - 2f * h.Swing);
        h.Now = Vector3.Lerp(h.From, to, s) + n * (h.Lift * Mathf.Sin(Mathf.PI * Mathf.Min(1f, h.Swing * 1.05f)));
        h.NowTurn = Quaternion.Slerp(h.FromTurn, turn, s);
        if (h.Swing < 1f) return;
        h.At = h.Now = to; h.Turn = h.NowTurn = turn;
    }

    /// <summary>Hips over the feet, shoulders within reach of the rock, feet on their holds. Runs before the legs are placed.</summary>
    private void OnRock(float dt)
    {
        float w = Mathf.SmoothStep(0f, 1f, scramble), cos = Mathf.Cos(steepness * Mathf.Deg2Rad);
        Vector3 p = transform.position, up = Uphill, side = Vector3.Cross(Vector3.up, up), right = transform.right;
        Vector3 travel; float stridden;
        Pace(dt, out travel, out stridden);
        bool going = stridden > 0f;
        float busy = reachWork = Mathf.MoveTowards(reachWork, going ? 1f : 0f, dt * 3f), swing = Mathf.Sin(gait * 2f * Mathf.PI) * busy, facing = Mathf.Clamp01(Vector3.Dot(transform.forward, up) * 0.5f + 0.5f);
        Vector3 foot = new Vector3(p.x, p.y + rockLevel, p.z), slope = (up + Vector3.up * Rise(rockNormal, up)).normalized, flank = (right + Vector3.up * Rise(rockNormal, right)).normalized;

        // Feet.
        int worst = -1; float most = 1f;
        for (int i = 0; i < 2; i++)
        {
            float sg = i == 0 ? -1f : 1f;
            Grasp h = holds[2 + i];
            Vector3 rest = foot + flank * (sg * 0.135f) + slope * Mathf.Lerp(i == 0 ? 0.07f : -0.10f, i == 0 ? 0.01f : -0.03f, busy);
            Quaternion turn = Quaternion.AngleAxis(sg * 9f, Vector3.up) * transform.rotation;
            Shift(h, rest, turn, travel, stridden, dt);
            float far = Vector3.Distance(h.At, rest) / 0.09f + Quaternion.Angle(h.Turn, turn) / 40f;
            if (far > most) { most = far; worst = 2 + i; }
            Leg l = legs[i];
            float raise = Mathf.Max(0f, h.Now.y - (Touch(h.Now, RockHeight(h.Now), out RaycastHit under) ? under.point.y : h.Now.y));
            Quaternion yaw = Quaternion.Euler(0f, Mathf.DeltaAngle(transform.eulerAngles.y, h.NowTurn.eulerAngles.y), 0f);
            l.At = Vector3.Lerp(l.At, new Vector3(h.Now.x, p.y + SoleHeight + raise, h.Now.z), w);
            l.Turn = Quaternion.Slerp(Quaternion.identity, yaw, w) * l.Turn; l.ToeTurn = Quaternion.Slerp(Quaternion.identity, yaw, w) * l.ToeTurn; l.Ahead = yaw * l.Ahead;
            l.Hip.rotation = Quaternion.AngleAxis(sg * 16f * w, Vector3.up) * l.Hip.rotation; // knees a little outwards, away from the rock
        }
        if (!going && still > 0.10f && !holds[2].Moving && !holds[3].Moving && worst > 0) Raise(holds[worst], 0.30f, 0.05f);

        // Hips and back.
        pelvis = Mathf.Lerp(pelvis, 0f, w);
        Vector3 at = foot + up * (rockIn * facing) + Vector3.up * (rockHips + 0.0125f * Mathf.Max(0f, steepness - 45f) - 0.03f * busy) + right * (0.022f * swing);
        hips.position = Vector3.Lerp(hips.position, at, w);
        float high = hips.position.y - RockHeight(hips.position), gap = rockGap - 0.05f * busy;
        float bend = Mathf.Acos(Mathf.Clamp((gap / cos - high) / TorsoLength * cos, -1f, 1f)) * Mathf.Rad2Deg - steepness;
        duck = Mathf.Lerp(duck, Mathf.Clamp(bend, 6f, 56f) * Mathf.Lerp(-0.25f, 1f, facing), 1f - Mathf.Exp(-10f * dt));
        float b = duck * w * 1.10f;
        Quaternion twist = Quaternion.AngleAxis(5f * swing * w, Vector3.up);
        hips.rotation = Quaternion.AngleAxis(-3f * swing * w, Vector3.up) * Quaternion.AngleAxis(b * 0.45f, side) * hips.rotation;
        spine.rotation = twist * Quaternion.AngleAxis(b * 0.30f, side) * spine.rotation;
        chest.rotation = twist * Quaternion.AngleAxis(b * 0.25f, side) * chest.rotation;

        // The eyes look for the next hold.
        float ways = Mathf.Clamp(Vector3.Dot(travel, right) / 0.5f, -1f, 1f), down = Mathf.Clamp01(-Vector3.Dot(travel, up) / 0.35f);
        glance = Mathf.Lerp(glance, ways * 34f + down * 30f, 1f - Mathf.Exp(-6f * dt));
        Quaternion eyes = Quaternion.AngleAxis(glance * 0.5f * w, Vector3.up) * Quaternion.AngleAxis(-b * 0.52f + down * 14f * w, side);
        neck.rotation = eyes * neck.rotation;
        head.rotation = eyes * head.rotation;
    }

    /// <summary>Palms on the rock, wherever the shoulders can reach it. Runs after hips and legs are in place.</summary>
    private void Palms(float dt)
    {
        Vector3 up = Uphill, slope = (up + Vector3.up * Rise(rockNormal, up)).normalized, right = transform.right;
        float cos = Mathf.Cos(steepness * Mathf.Deg2Rad), rise = Rise(rockNormal, Flat(controller.velocity));
        Vector3 travel = mode == Mode.Scramble ? Flat(controller.velocity) + Vector3.up * rise : Vector3.zero;
        float along = travel.magnitude, stridden = along > 0.10f ? Mathf.Lerp(0.42f, 0.60f, Mathf.InverseLerp(0.35f, 1.05f, along)) : 0f;
        bool facing = Vector3.Dot(transform.forward, up) > 0.45f;
        int worst = -1; float most = 1f;
        for (int i = 0; i < 2; i++)
        {
            float sg = i == 0 ? -1f : 1f;
            Leg a = arms[i]; Grasp h = holds[i];
            Vector3 s = a.Hip.position;
            float gap = (s.y - RockHeight(s)) * cos, half = Mathf.Sqrt(Mathf.Max(0f, ArmReach * ArmReach - gap * gap));
            bool can = mode == Mode.Scramble && facing && gap < ArmReach * 1.02f;
            Vector3 rest = s - rockNormal * gap + slope * (half * Mathf.Lerp(i == 0 ? 0.78f : 0.18f, 0.40f, reachWork)) + right * (sg * 0.05f);
            Vector3 ahead = Vector3.ProjectOnPlane(slope + right * (sg * 0.20f), rockNormal).normalized;
            Quaternion turn = Quaternion.LookRotation(ahead, rockNormal) * Quaternion.Inverse(Quaternion.LookRotation(fingersTo[i], -palmTo[i]));
            if (can && !h.Placed)
            {
                // From where the hand is now on to the rock.
                h.Placed = true; h.Weight = 1f;
                h.At = a.Foot.position + a.Foot.rotation * fingersTo[i] * PalmAhead + a.Foot.rotation * palmTo[i] * PalmThick; h.Turn = a.Foot.rotation;
                Raise(h, 0.34f + 0.10f * i, 0.03f);
            }
            if (!can) { h.Placed = false; h.Swing = 1f; }
            h.Weight = Mathf.MoveTowards(h.Weight, can ? 1f : 0f, dt * 5f);
            if (h.Weight <= 0f) continue;
            if (can) Shift(h, rest, turn, travel, stridden, dt);
            float far = Vector3.Distance(h.At, rest) / 0.11f;
            if (Vector3.Distance(h.At, s) > ArmReach + 0.035f) far += 2f;
            if (can && !h.Moving && far > most) { most = far; worst = i; }

            Vector3 wrist = h.Now - h.NowTurn * fingersTo[i] * PalmAhead - h.NowTurn * palmTo[i] * PalmThick;
            float g = Mathf.SmoothStep(0f, 1f, h.Weight);
            Quaternion free = a.Foot.rotation;
            Reach(a, Vector3.Lerp(a.Foot.position, wrist, g), transform.forward);
            a.Foot.rotation = Quaternion.Slerp(free, h.NowTurn, g);
            Spread(i, g * (h.Moving ? 0.45f : 0.80f));
        }
        if (worst >= 0 && !holds[1 - worst].Moving && (still > 0.10f || most > 2.6f)) Raise(holds[worst], stridden > 0f ? 0.20f : 0.32f, 0.05f);
    }

    /// <summary>Fingers lie flat on the rock instead of being curled.</summary>
    private void Spread(int i, float w)
    {
        Vector3 n = arms[i].Foot.rotation * palmTo[i];
        for (int f = 0; f < 4; f++)
        {
            Transform[] c = fingers[i, f];
            for (int j = 0; j < c.Length - 1; j++)
            {
                Vector3 d = c[j + 1].position - c[j].position, flat = Vector3.ProjectOnPlane(d, n);
                if (flat.sqrMagnitude < 1e-8f || Vector3.Dot(d, arms[i].Foot.rotation * fingersTo[i]) < 0f) flat = arms[i].Foot.rotation * fingersTo[i];
                c[j].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(d, flat), w) * c[j].rotation;
            }
        }
    }
}
