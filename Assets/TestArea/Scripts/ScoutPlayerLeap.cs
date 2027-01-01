using UnityEngine;

/// <summary>Leaps: how far this one has to go, how much of an effort that is, and how the landing is caught.</summary>
public partial class ScoutPlayer
{
    [Header("Leaps")]
    [Tooltip("Fastest take-off when a gap asks for everything.")]
    [SerializeField] private float leapSpeed = 5.3f;
    [Tooltip("Highest rise when a gap asks for everything.")]
    [SerializeField] private float leapRise = 0.78f;
    [SerializeField] private ParticleSystem dust;

    private const float SaveLength = ScoutMoveSet.SaveLength;
    private static readonly int EffortId = Animator.StringToHash("Effort"), FlightId = Animator.StringToHash("Flight");

    private float effort, flightTime = 1f;
    private bool tooFar;

    private bool Leaping { get { return mode == Mode.Air && state.StartsWith("Leap"); } }

    private void Leap()
    {
        // Take off from whichever foot is on the ground, the other knee leads.
        float phase = state == "Move" ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;
        leapRight = phase < 0.45f || phase > 0.95f;

        float up = Mathf.Sqrt(2f * fallGravity * Mathf.Lerp(standingJump * 0.8f, runningJump, Mathf.InverseLerp(walkSpeed, runSpeed, speed)));
        tooFar = false;
        if (item == null) FitToGap(ref speed, ref up); else up *= 0.8f;
        float metres = Predict(speed, up, out flightTime);
        effort = Mathf.InverseLerp(0.9f, 4.1f, metres);
        carry = Vector3.zero;
        vertical = up;
        animator.SetFloat(FallId, up);
        animator.SetFloat(EffortId, effort);
        animator.SetFloat(FlightId, 0f);
        Enter(Mode.Air);
        Play(leapRight ? "LeapRight" : "LeapLeft", 0.10f);
        if (effort > 0.5f) Dust(transform.position - transform.forward * 0.2f, 5, 0.8f);
        if (view != null) view.Stretch(Mathf.InverseLerp(0.48f, 1f, effort));
    }

    /// <summary>A gap in front: put in just as much as it takes to get across, up to everything there is.</summary>
    private void FitToGap(ref float v, ref float up)
    {
        Vector3 from = transform.position, dir = transform.forward;
        float low = 0f, far = 0f, top = 0f;
        for (float d = 0.3f; d < 6.4f; d += 0.1f)
        {
            float h = Ground(from + dir * d, from.y + 1.5f, out float y) ? y - from.y : -20f;
            if (low == 0f) { if (d > 2.6f) return; if (h < -0.9f) low = h; continue; }
            if (h > low + 0.7f && h > -2.2f && h < 1.15f) { far = d; top = h; break; }
            low = Mathf.Min(low, h);
        }
        if (far == 0f) return;

        float fast = Mathf.Lerp(v, Mathf.Max(v, leapSpeed), Mathf.InverseLerp(walkSpeed, runSpeed * 0.9f, v)), high = Mathf.Sqrt(2f * fallGravity * leapRise), need = far + 0.30f, v0 = v, up0 = up, missing = 9f;
        for (int i = 0; i <= 10 && missing > 0f; i++)
        {
            v = Mathf.Lerp(v0, fast, i / 10f);
            up = Mathf.Lerp(up0, high, i / 10f);
            float s = up * up - 2f * fallGravity * top;
            missing = need - (s < 0f ? 0f : v * (up + Mathf.Sqrt(s)) / fallGravity);
        }
        tooFar = missing > 0.18f;
    }

    /// <summary>Follows the jump until it meets the ground. Returns the distance covered.</summary>
    private float Predict(float v, float up, out float time)
    {
        Vector3 from = transform.position, dir = transform.forward;
        for (time = 0.05f; time < 2.4f; time += 0.04f)
        {
            float y = from.y + up * time - 0.5f * fallGravity * time * time;
            if (up < fallGravity * time && Ground(from + dir * (v * time), y + 0.5f, out float floor) && y <= floor) break;
        }
        return v * time;
    }

    private static bool Ground(Vector3 at, float above, out float y)
    {
        bool found = Physics.Raycast(new Vector3(at.x, above, at.z), Vector3.down, out RaycastHit hit, 16f, Solid, QueryTriggerInteraction.Ignore);
        y = found ? hit.point.y : 0f;
        return found;
    }

    private void LeapPose()
    {
        float w = modeTime / flightTime;
        animator.SetFloat(FlightId, Mathf.Clamp01(w));
        if (tooFar && w > 0.5f) Play("LeapGrab", 0.20f);
    }

    // ---- landing out of a long leap -----------------------------------------------------------------------------------
    private void BeginSave()
    {
        brakeFrom = speed;
        yawVelocity = 0f;
        Enter(Mode.Save);
        Play(leapRight ? "SaveRight" : "SaveLeft", 0.06f);
    }

    /// <summary>The knees give way, one big step catches the rest of the speed; then she runs on or brakes.</summary>
    private void Saving(bool moving, float diff, float dt)
    {
        float u = modeTime / SaveLength;
        speed = ScoutMoveSet.SaveSpeed(Mathf.Clamp01(u)) * brakeFrom / 4.6f;
        bool onward = moving && Mathf.Abs(diff) < 100f;
        transform.Rotate(0f, onward ? Mathf.Clamp(diff * 4f, -130f, 130f) * dt : 0f, 0f);
        if (!onward && u > 0.36f) { BeginStop(); return; }
        if (u < ScoutMoveSet.SaveExit) return;
        Enter(Mode.Ground);
        animator.SetFloat(SpeedId, Mathf.Clamp(speed, walkSpeed, runSpeed));
        Play("Move", 0.12f, (leapRight ? 0.27f : 0.77f) * CycleAt(speed));
    }

    // ---- dust -----------------------------------------------------------------------------------------------------------
    private void Dust(Vector3 at, int count, float strength)
    {
        if (dust == null || Depth > 0.05f || !Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.4f, Solid, QueryTriggerInteraction.Ignore)) return;
        if (!(hit.collider is TerrainCollider)) count = Mathf.CeilToInt(count * 0.4f); // planks and stone are cleaner than the path
        dust.transform.SetPositionAndRotation(hit.point + Vector3.up * 0.04f, Quaternion.FromToRotation(Vector3.forward, hit.normal));
        ParticleSystem.MainModule m = dust.main;
        m.startSpeedMultiplier = 1.1f * strength;
        dust.Emit(count);
    }
}
