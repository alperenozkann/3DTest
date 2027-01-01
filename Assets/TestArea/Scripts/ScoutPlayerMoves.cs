using UnityEngine;

/// <summary>Forward roll and ledges: catching an edge in the air, hanging, moving along it, climbing up and letting go.</summary>
public partial class ScoutPlayer
{
    [Header("Roll and ledges")]
    [SerializeField] private ScoutMoveSet moves;
    [Tooltip("Highest edge above the feet that the hands still reach in the air.")]
    [SerializeField] private float reachHeight = 2.03f;
    [Tooltip("Lowest edge that is climbed instead of jumped at.")]
    [SerializeField] private float lowestClimb = 0.62f;

    private struct Ledge { public Vector3 Edge, Normal; public bool Wall; }

    private const float RollLength = ScoutMoveSet.RollLength, ClimbLength = ScoutMoveSet.ClimbLength, ShimmyLength = ScoutMoveSet.ShimmyLength, HangHeight = ScoutMoveSet.LedgeHeight, HangGap = ScoutMoveSet.WallGap;
    private const int Solid = ~(1 << 2);
    private const float DuckLength = 0.32f;
    private static readonly int MoveRateId = Animator.StringToHash("MoveRate");

    private readonly Leg[] arms = { new Leg(), new Leg() };
    private readonly Vector3[] gripShift = new Vector3[2];
    private Ledge ledge, nextLedge;
    private Vector3 snapOffset;
    private Quaternion snapTurn;
    private float snapTime = 0.2f, rollCarry, rollRate = 1f, rollYaw, rollWanted, climbFrom, grabLock, upHeld, downHeld, grip, stepTime;
    private int stepping;
    private float duckFrom;
    private bool rollHeld;

    private bool Busy { get { return mode == Mode.Roll || mode == Mode.Hang || mode == Mode.Climb; } }
    private float ClimbPhase { get { return Mathf.Clamp01(climbFrom + modeTime / ClimbLength); } }

    private void FindArms()
    {
        arms[0].Hip = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); arms[0].Knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); arms[0].Foot = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        arms[1].Hip = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); arms[1].Knee = animator.GetBoneTransform(HumanBodyBones.RightLowerArm); arms[1].Foot = animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    // ---- roll -------------------------------------------------------------------------------------------------------
    private void BeginRoll(Vector3 wish, bool moving, float skip)
    {
        rollWanted = 0f;
        rollCarry = Mathf.Max(speed, carry.magnitude);
        carry = Vector3.zero;
        rollRate = Mathf.Lerp(1f, 1.14f, Mathf.InverseLerp(walkSpeed, runSpeed, speed));
        rollYaw = moving ? Quaternion.LookRotation(wish).eulerAngles.y : transform.eulerAngles.y;
        crouched = false;
        yawVelocity = 0f;
        animator.SetFloat(MoveRateId, rollRate);
        Enter(Mode.Roll);
        modeTime = skip * RollLength / rollRate;
        Play("Roll", skip > 0f ? 0.08f : 0.10f, skip * RollLength);
    }

    /// <summary>The clip rolls without slipping when the body travels along the baked curve.</summary>
    private void Rolling(bool moving, float diff, float dt)
    {
        float from = Mathf.Clamp01((modeTime - dt) * rollRate / RollLength), to = Mathf.Clamp01(modeTime * rollRate / RollLength), fade = 1f - Mathf.Clamp01(modeTime / 0.24f);
        speed = Mathf.Max((moves.RollForward.Evaluate(to) - moves.RollForward.Evaluate(from)) / dt, 0f);
        speed += Mathf.Max(0f, rollCarry - speed) * fade * fade;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, rollYaw, 0f), 720f * dt);
        bool onward = moving && Mathf.Abs(diff) < 60f;
        if (to < (onward ? 0.87f : 0.99f)) return;
        speed = onward ? Mathf.Clamp(rollCarry, walkSpeed, runSpeed * 0.8f) : 0f;
        if (Blocked(StandHeight)) crouched = true;
        Enter(Mode.Ground);
    }

    private bool Blocked(float tall)
    {
        return Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.2f, Vector3.up, out RaycastHit _, tall - 0.65f, Solid, QueryTriggerInteraction.Ignore);
    }

    // ---- finding an edge ----------------------------------------------------------------------------------------------
    /// <summary>Looks for the top of a wall in front: a level surface between two heights above the feet, with a face below it and room above it.</summary>
    private static bool FindLedge(Vector3 root, Vector3 dir, float low, float high, float reach, out Ledge found)
    {
        found = new Ledge();
        for (float d = 0.30f; d <= reach; d += 0.09f)
        {
            Vector3 from = root + dir * d + Vector3.up * (high + 0.15f);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit top, high - low + 0.15f, Solid, QueryTriggerInteraction.Ignore) || top.normal.y < 0.75f || top.collider is TerrainCollider) continue;
            Vector3 eye = new Vector3(root.x, top.point.y - 0.07f, root.z) - dir * 0.15f;
            if (!Physics.Raycast(eye, dir, out RaycastHit face, d + 0.45f, Solid, QueryTriggerInteraction.Ignore)) continue;
            Vector3 n = Vector3.ProjectOnPlane(face.normal, Vector3.up);
            if (n.sqrMagnitude < 0.2f) continue;
            n.Normalize();
            if (Vector3.Dot(n, -dir) < 0.6f) continue;
            n = Facing(face.point, n);
            Vector3 edge = new Vector3(face.point.x, top.point.y, face.point.z);
            if (!Physics.Raycast(edge - n * 0.08f + Vector3.up * 0.2f, Vector3.down, out RaycastHit lip, 0.45f, Solid, QueryTriggerInteraction.Ignore) || lip.normal.y < 0.7f) continue;
            edge.y = lip.point.y;
            float h = edge.y - root.y;
            if (h < low || h > high || Physics.CheckSphere(edge - n * 0.10f + Vector3.up * 0.18f, 0.09f, Solid, QueryTriggerInteraction.Ignore)) continue;
            // A joint between two courses of stone is no edge: nothing may stand on top of it.
            if (Physics.Raycast(edge + n * 0.30f + Vector3.up * 0.13f, -n, 0.45f, Solid, QueryTriggerInteraction.Ignore) || Physics.Raycast(edge + n * 0.30f + Vector3.up * 0.32f, -n, 0.45f, Solid, QueryTriggerInteraction.Ignore)) continue;
            found.Edge = edge;
            found.Normal = n;
            found.Wall = Physics.Raycast(edge + n * 0.25f + Vector3.down * 1.30f, -n, 0.42f, Solid, QueryTriggerInteraction.Ignore) || Physics.Raycast(edge + n * 0.25f + Vector3.down * 1.46f, -n, 0.42f, Solid, QueryTriggerInteraction.Ignore);
            return true;
        }
        return false;
    }

    /// <summary>Direction of the wall as a whole: from one hand's width to the other, so that single bumpy stones do not turn the body.</summary>
    private static Vector3 Facing(Vector3 point, Vector3 n)
    {
        Vector3 right = Vector3.Cross(Vector3.up, n);
        if (!Physics.Raycast(point + n * 0.3f + right * 0.24f, -n, out RaycastHit a, 0.5f, Solid, QueryTriggerInteraction.Ignore) || !Physics.Raycast(point + n * 0.3f - right * 0.24f, -n, out RaycastHit b, 0.5f, Solid, QueryTriggerInteraction.Ignore)) return n;
        Vector3 across = Vector3.ProjectOnPlane(a.point - b.point, Vector3.up), wall = Vector3.Cross(across, Vector3.up).normalized;
        if (Vector3.Dot(wall, n) < 0f) wall = -wall;
        return Mathf.Abs(Vector3.Dot(a.point - b.point, n)) < 0.2f ? wall : n;
    }

    private static Vector3 HangRoot(Ledge l) { return l.Edge + l.Normal * HangGap + Vector3.down * HangHeight; }

    private static bool RoomToHang(Ledge l)
    {
        Vector3 p = l.Edge + l.Normal * (HangGap + 0.02f);
        return !Physics.CheckCapsule(p + Vector3.down * 1.35f, p + Vector3.down * 0.15f, 0.16f, Solid, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Height that is free above the place where a climb ends; 0 when there is nothing to stand on.</summary>
    private static float RoomOnTop(Ledge l)
    {
        Vector3 p = l.Edge - l.Normal * ScoutMoveSet.ClimbDepth;
        if (!Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out RaycastHit floor, 0.65f, Solid, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.65f) return 0f;
        if (Physics.CheckCapsule(p + Vector3.up * 0.46f, p + Vector3.up * 0.80f, 0.20f, Solid, QueryTriggerInteraction.Ignore)) return 0f; // something already stands there
        return Physics.SphereCast(p + Vector3.up * 0.30f, 0.18f, Vector3.up, out RaycastHit roof, 1.6f, Solid, QueryTriggerInteraction.Ignore) ? 0.48f + roof.distance : 3f;
    }

    // ---- catching and hanging -----------------------------------------------------------------------------------------
    /// <summary>In the air: take hold of an edge in front as soon as the hands reach it.</summary>
    private bool TryGrab()
    {
        if (grabLock > 0f || vertical > 1.9f || hoodBusy || item != null) return false;
        if (!FindLedge(transform.position, transform.forward, 1.55f, reachHeight, 0.85f, out Ledge l))
            // Came in too low to land, too high to hang: chest against the edge, scramble up.
            return vertical < 0.4f && speed > 1f && FindLedge(transform.position, transform.forward, 0.45f, 1.55f, 0.58f, out l) && RoomOnTop(l) > CrouchHeight && BeginClimb(l);
        Vector3 root = HangRoot(l);
        // Too low to hang with straight legs: go straight over the edge.
        if (Physics.Raycast(l.Edge + l.Normal * HangGap, Vector3.down, out RaycastHit below, HangHeight - 0.05f, Solid, QueryTriggerInteraction.Ignore)) return RoomOnTop(l) > CrouchHeight && BeginClimb(l);
        if (!RoomToHang(l)) return false;
        ledge = l;
        Hold(root);
        Enter(Mode.Hang);
        stepping = 0; upHeld = downHeld = 0f;
        Play(ledge.Wall ? "HangCatch" : "HangCatchFree", 0.09f);
        if (view != null) { view.Kick(0.5f); view.Stretch(0f); }
        return true;
    }

    private void Hold(Vector3 root)
    {
        snapOffset = transform.position - root;
        snapTurn = transform.rotation;
        snapTime = 0.17f + 0.22f * Mathf.Clamp01(snapOffset.magnitude);
        speed = vertical = yawVelocity = dip = dipVelocity = 0f;
        carry = Vector3.zero;
        controller.enabled = false;
        crouched = false;
    }

    private void Hanging(Vector3 wish, float dt)
    {
        float k = 1f - Mathf.SmoothStep(0f, 1f, modeTime / snapTime);
        Quaternion face = Quaternion.LookRotation(-ledge.Normal);
        Vector3 root = HangRoot(ledge);
        float side = Vector3.Dot(wish, face * Vector3.right), up = Vector3.Dot(wish, face * Vector3.forward);

        downHeld = up < -0.6f ? downHeld + dt : 0f;
        if (downHeld > 0.08f && modeTime > 0.38f) { stepping = 0; LetGo(); return; }

        if (stepping != 0)
        {
            stepTime += dt / ShimmyLength;
            float s = Mathf.Clamp01(stepTime);
            transform.SetPositionAndRotation(Vector3.Lerp(root, HangRoot(nextLedge), s), Quaternion.Slerp(face, Quaternion.LookRotation(-nextLedge.Normal), s));
            if (stepTime < 1f) return;
            ledge = nextLedge;
            int going = Mathf.Abs(side) > 0.5f ? (int)Mathf.Sign(side) : 0;
            if (going != stepping || !NextStep(going)) { stepping = 0; Play(ledge.Wall ? "HangIdle" : "HangFree", 0.16f); }
            else stepTime -= 1f;
            return;
        }

        transform.SetPositionAndRotation(root + snapOffset * k, Quaternion.Slerp(face, snapTurn, k));
        if (modeTime < 0.38f) return;
        if (state.StartsWith("HangCatch") && modeTime > (ledge.Wall ? ScoutMoveSet.CatchLength : ScoutMoveSet.SwingLength)) Play(ledge.Wall ? "HangIdle" : "HangFree", 0.12f);

        upHeld = up > 0.6f ? upHeld + dt : 0f;
        if (jumpWanted > 0f || upHeld > 0.22f)
        {
            jumpWanted = upHeld = 0f;
            if (RoomOnTop(ledge) > CrouchHeight) { BeginClimb(ledge); return; }
        }
        if (Mathf.Abs(side) > 0.6f && NextStep((int)Mathf.Sign(side))) { stepTime = 0f; Play((stepping > 0 ? "HangRight" : "HangLeft") + (ledge.Wall ? "" : "Free"), 0.10f); }
    }

    /// <summary>Is there more edge to that side? It may bend a little and rise or fall by a hand's breadth.</summary>
    private bool NextStep(int dir)
    {
        if (dir == 0) return false;
        Vector3 to = Vector3.Cross(Vector3.up, -ledge.Normal) * dir, at = HangRoot(ledge) + to * ScoutMoveSet.ShimmyStep;
        if (!FindLedge(at, -ledge.Normal, HangHeight - 0.14f, HangHeight + 0.14f, 0.72f, out Ledge l) || Vector3.Dot(l.Normal, ledge.Normal) < 0.8f || Mathf.Abs(Vector3.Dot(l.Edge - ledge.Edge, ledge.Normal)) > 0.2f || !RoomToHang(l)) return false;
        // The leading hand needs something to hold as well.
        if (!Physics.Raycast(l.Edge + to * 0.16f - l.Normal * 0.07f + Vector3.up * 0.18f, Vector3.down, 0.36f, Solid, QueryTriggerInteraction.Ignore)) return false;
        nextLedge = l;
        stepping = dir;
        return true;
    }

    private void LetGo()
    {
        controller.enabled = true;
        controller.Move(ledge.Normal * 0.05f);
        grabLock = 0.7f;
        vertical = -0.4f;
        Enter(Mode.Air);
        animator.SetFloat(FallId, -1.5f);
        Play("Air", 0.18f);
    }

    // ---- climbing -----------------------------------------------------------------------------------------------------
    /// <summary>Standing in front of something waist to head high: climb it instead of jumping against it.</summary>
    private bool TryClimb()
    {
        return !hoodBusy && FindLedge(transform.position, transform.forward, lowestClimb, HangHeight + 0.04f, 0.98f, out Ledge l) && RoomOnTop(l) > CrouchHeight && BeginClimb(l);
    }

    private bool BeginClimb(Ledge l)
    {
        ledge = l;
        if (view != null) view.Stretch(0f);
        climbFrom = mode == Mode.Hang ? 0f : moves.ClimbTime(HangHeight - (l.Edge.y - transform.position.y));
        Hold(HangRoot(l) + ClimbTravel(climbFrom, l));
        Enter(Mode.Climb);
        Play(ledge.Wall || climbFrom > 0.3f ? "Climb" : "ClimbFree", climbFrom > 0f ? 0.18f : 0.12f, climbFrom * ClimbLength);
        return true;
    }

    private Vector3 ClimbTravel(float u, Ledge l) { return Vector3.up * moves.ClimbUp.Evaluate(u) - l.Normal * moves.ClimbForward.Evaluate(u); }

    private void Climbing(bool moving, float diff)
    {
        float u = ClimbPhase, k = 1f - Mathf.SmoothStep(0f, 1f, modeTime / (snapTime + 0.04f)), room = 3f;
        transform.SetPositionAndRotation(HangRoot(ledge) + ClimbTravel(u, ledge) + snapOffset * k, Quaternion.Slerp(Quaternion.LookRotation(-ledge.Normal), snapTurn, k));
        Vector3 top = ledge.Edge - ledge.Normal * ScoutMoveSet.ClimbDepth + Vector3.up * 0.02f;
        if (u > 0.74f) room = RoomOnTop(ledge);
        bool low = room < StandHeight + 0.05f;
        if (low && u > 0.76f)
        {
            // No room to stand up: out of the kneeling straight into a crouch, body and pose together.
            if (state != "CrouchIdle") { Play("CrouchIdle", DuckLength); duckFrom = modeTime; }
            float w = Mathf.Clamp01((modeTime - duckFrom) / DuckLength);
            transform.position = Vector3.Lerp(transform.position, top, w);
            if (w < 1f) return;
        }
        else if (u < (moving && Mathf.Abs(diff) < 60f ? 0.90f : 1f)) return;
        transform.position = top;
        controller.enabled = true;
        crouched = low;
        vertical = -1f;
        airTime = 0f;
        speed = moving && !low ? 0.6f : 0f;
        Enter(Mode.Ground);
    }

    // ---- hands on an uneven edge --------------------------------------------------------------------------------------
    /// <summary>Moves each hand to where the stone really is, a few centimetres up, down, in or out.</summary>
    private void Hands(float dt)
    {
        bool on = mode == Mode.Hang || (mode == Mode.Climb && ClimbPhase < 0.60f);
        grip = Mathf.MoveTowards(grip, on ? 1f : 0f, dt * 7f);
        if (grip <= 0f) return;
        Vector3 n = mode == Mode.Hang ? -transform.forward : ledge.Normal, right = Vector3.Cross(Vector3.up, -n), edge = mode == Mode.Hang ? transform.position - n * HangGap + Vector3.up * HangHeight : ledge.Edge;
        for (int i = 0; i < 2; i++)
        {
            Leg a = arms[i];
            Vector3 hand = a.Foot.position, want = Vector3.zero, at = edge + right * Vector3.Dot(hand - edge, right);
            Quaternion turn = a.Foot.rotation;
            if (Physics.Raycast(at - n * 0.06f + Vector3.up * 0.2f, Vector3.down, out RaycastHit top, 0.4f, Solid, QueryTriggerInteraction.Ignore)) want += Vector3.up * Mathf.Clamp(top.point.y - edge.y, -0.10f, 0.10f);
            if (Physics.Raycast(at + n * 0.25f + Vector3.up * (want.y - 0.05f), -n, out RaycastHit face, 0.45f, Solid, QueryTriggerInteraction.Ignore)) want += n * Mathf.Clamp(Vector3.Dot(face.point - edge, n), -0.08f, 0.08f);
            gripShift[i] = Vector3.Lerp(gripShift[i], want, 1f - Mathf.Exp(-16f * dt));
            Reach(a, hand + gripShift[i] * grip, transform.forward);
            a.Foot.rotation = turn;
        }
    }
}
