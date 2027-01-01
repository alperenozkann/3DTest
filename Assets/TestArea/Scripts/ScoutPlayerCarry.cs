using System;
using UnityEngine;

/// <summary>Errands: walking to a spot by itself, lifting something, carrying it in both arms and throwing it into the fire.</summary>
public partial class ScoutPlayer
{
    private const float LiftLength = ScoutMoveSet.LiftLength, FeedLength = ScoutMoveSet.FeedLength, LiftGrab = ScoutMoveSet.LiftGrab, FeedRelease = ScoutMoveSet.FeedRelease;

    private Transform item, thrown;
    private Action errand, landed;
    private Vector3 spot, spotOffset, itemFrom, throwFrom, throwTo;
    private Quaternion itemTurn, itemGoal;
    private readonly Vector3[] gripAt = new Vector3[2];
    private readonly Quaternion[] gripTurn = new Quaternion[2];
    private float spotYaw, errandTime, pace = 99f, throwTime;
    private bool arrived, armsReady, low, insisting;
    private Action released;

    /// <summary>Something rests in the arms and can be handed over.</summary>
    public bool Carrying { get { return item != null && !Handing; } }

    private bool Handing { get { return mode == Mode.Lift || mode == Mode.Lower || mode == Mode.Feed; } }

    /// <summary>On the way to something, lifting or throwing.</summary>
    public bool Handling { get { return errand != null || Handing; } }

    /// <summary>Free to start an errand.</summary>
    public bool CanAct { get { return errand == null && !hoodBusy && (mode == Mode.Ground || mode == Mode.Stop || mode == Mode.Turn); } }

    /// <summary>Walks to a standing place, turns and lifts the thing in front.</summary>
    public void PickUp(Transform what, Vector3 stand, float yaw, bool fromGround)
    {
        if (!CanAct || item != null) return;
        PutAway();
        Go(stand, yaw, () => { low = fromGround; item = what; itemFrom = what.position; itemTurn = what.rotation; itemGoal = Nearest(itemTurn); Begin(Mode.Lift, low ? "LiftLow" : "Lift", 0.15f); });
    }

    /// <summary>Puts the load on the ground in front of her, or as near to the front as there is room. False: no room anywhere.</summary>
    public bool PutDown(Action onDown)
    {
        if (!CanAct || !Carrying) return false;
        foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 95f, -95f, 135f, -135f, 180f })
        {
            float yaw = transform.eulerAngles.y + turn;
            if (!Resting(transform.position, yaw, out Vector3 at, out Quaternion q)) continue;
            Go(transform.position, yaw, () =>
            {
                low = true; itemGoal = Nearest(item.rotation); itemTurn = Quaternion.Angle(q, itemGoal) < 90f ? q : q * Quaternion.Euler(0f, 180f, 0f); itemFrom = at; released = onDown;
                Begin(Mode.Lower, "Lower", 0.13f);
            });
            return errand != null;
        }
        return false;
    }

    /// <summary>Ground at about her height and nothing in the way.</summary>
    public bool CanStand(Vector3 at)
    {
        Vector3 p = transform.position;
        return Ground(at, p.y + 1f, out float y) && Mathf.Abs(y - p.y) < 0.6f && !Physics.CheckCapsule(new Vector3(at.x, y + 0.66f, at.z), new Vector3(at.x, y + 1.35f, at.z), 0.24f, Solid, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Is there level, free ground for the load at arm's length in that direction?</summary>
    private bool Resting(Vector3 from, float yaw, out Vector3 at, out Quaternion q)
    {
        Quaternion face = Quaternion.Euler(0f, yaw, 0f);
        Vector3 f = face * Vector3.forward, r = face * Vector3.right, c = from + f * ScoutMoveSet.LowReach;
        at = c; q = face;
        float top = from.y + 0.6f;
        if (Physics.SphereCast(from + Vector3.up * 0.62f, 0.12f, f, out RaycastHit _, ScoutMoveSet.LowReach + 0.05f, Solid, QueryTriggerInteraction.Ignore)) return false;
        if (!Ground(c + r * 0.2f, top, out float a) || !Ground(c - r * 0.2f, top, out float b) || !Ground(c + f * 0.1f, top, out float d) || !Ground(c - f * 0.1f, top, out float e)) return false;
        float y = (a + b + d + e) * 0.25f;
        if (Mathf.Abs(y - from.y) > 0.27f || Mathf.Abs(a - b) > 0.22f || Mathf.Abs(d - e) > 0.13f || Depth > 0.1f) return false;
        Vector3 along = new Vector3(0f, a - b, 0f) + r * 0.4f, ahead = new Vector3(0f, d - e, 0f) + f * 0.2f, n = Vector3.Cross(ahead, along).normalized;
        q = Quaternion.LookRotation(Vector3.ProjectOnPlane(f, n), n);
        at.y = y; at += n * (ScoutMoveSet.LowHeight - 0.008f);
        return !Physics.CheckBox(at + n * 0.14f, new Vector3(0.27f, 0.10f, 0.12f), q, Solid, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Walks to a standing place, turns and throws the load to a point in front.</summary>
    public void ThrowInto(Vector3 stand, float yaw, Vector3 target, Action onLanded)
    {
        if (!CanAct || !Carrying) return;
        Go(stand, yaw, () => { throwTo = target; landed = onLanded; Begin(Mode.Feed, "Feed", 0.12f); });
    }

    private void Go(Vector3 stand, float yaw, Action then)
    {
        SetCrouch(false);
        if (crouched) return;
        spot = stand; spotYaw = yaw; errand = then; errandTime = 0f;
        arrived = Flat(spot - transform.position).magnitude < 0.34f;
        insisting = true;
    }

    private void Begin(Mode next, string clip, float fade)
    {
        speed = yawVelocity = 0f;
        armsReady = false;
        spotOffset = Flat(transform.position - spot);
        Enter(next);
        Play(clip, fade);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>The bundle looks the same from both sides: turn it the short way.</summary>
    private Quaternion Nearest(Quaternion from)
    {
        Quaternion a = Quaternion.Euler(0f, spotYaw, 0f), b = Quaternion.Euler(0f, spotYaw + 180f, 0f);
        return Quaternion.Angle(from, a) < Quaternion.Angle(from, b) ? a : b;
    }

    /// <summary>Steers the player while an errand is under way. Any movement key pressed after its start gives control back.</summary>
    private void Errand(ref Vector3 wish, ref bool moving, ref bool run, float dt)
    {
        pace = 99f;
        if (errand == null) return;
        errandTime += dt;
        if (!moving) insisting = false;
        else if (insisting && errandTime < 2.5f) { moving = false; wish = Vector3.zero; } // still held from before
        if (moving || errandTime > 5f || mode == Mode.Air || mode == Mode.Roll || mode == Mode.Hang || mode == Mode.Climb) { errand = null; return; }
        Vector3 to = Flat(spot - transform.position);
        float d = to.magnitude;
        if (!arrived) arrived = d < 0.10f || (d < 0.34f && Vector3.Angle(transform.forward, to) > 60f);
        if (!arrived) { wish = to / d; moving = true; run = false; pace = Mathf.Clamp(d * 3f, 0.5f, walkSpeed); return; }
        if (speed > 0.15f || mode != Mode.Ground) return;
        float turn = Mathf.DeltaAngle(transform.eulerAngles.y, spotYaw);
        if (Mathf.Abs(turn) > 50f) { BeginTurn(turn); return; }
        if (Mathf.Abs(turn) > 1.5f) { transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, spotYaw, 0f), 240f * dt); return; }
        if (!PutAway()) return;
        Action act = errand;
        errand = null;
        act();
    }

    /// <summary>Lifting and throwing happen on the spot; the last centimetres are made up with the first bend of the knees.</summary>
    private void OnTheSpot(float dt)
    {
        speed = 0f;
        float t = modeTime / 0.40f, was = Mathf.SmoothStep(0f, 1f, t - dt / 0.40f), now = Mathf.SmoothStep(0f, 1f, t);
        if (now > was) controller.Move(-spotOffset * (now - was));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, spotYaw, 0f), 90f * dt);
        if (mode == Mode.Lift && !armsReady && modeTime > HandLength * 0.80f) { armsReady = true; animator.CrossFadeInFixedTime("Carry", 0.24f, 1, 0f); }
        if (mode != Mode.Lift && !armsReady && modeTime > 0.13f) { armsReady = true; animator.CrossFadeInFixedTime("Empty", 0.12f, 1); } // only once the body has taken over the pose of the arms
        if (modeTime >= HandLength) Enter(Mode.Ground);
    }

    private float HandLength { get { return mode == Mode.Feed ? FeedLength : mode == Mode.Lower ? ScoutMoveSet.LowerLength : low ? ScoutMoveSet.LowLength : LiftLength; } }

    /// <summary>After all posing: the load follows the hands, the hands follow the load while it is being lifted.</summary>
    private void HoldItem(float dt)
    {
        if (thrown != null) Fly(dt);
        if (item == null && mode != Mode.Lower) return;

        if (mode == Mode.Lift || mode == Mode.Lower)
        {
            // Putting down is picking up backwards.
            float u = Mathf.Clamp01(modeTime / HandLength), grab = low ? ScoutMoveSet.LowGrab : LiftGrab; if (mode == Mode.Lower) u = 1f - u;
            float take = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(grab, 0.66f, u)), near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.34f, u));
            Vector3 path = transform.position + Vector3.up * ((low ? moves.LowUp : moves.LiftUp).Evaluate(u) + sunk) + transform.forward * (low ? moves.LowForward : moves.LiftForward).Evaluate(u), at = Vector3.Lerp(itemFrom, path, take);
            if (item != null)
            {
                Quaternion turned = Quaternion.Slerp(itemTurn, itemGoal, take);
                float over = mode == Mode.Lower ? Mathf.SmoothStep(0f, 1f, modeTime / 0.30f) : 1f; // out of the arms without a jump
                if (over < 1f) { InArms(out Vector3 p, out Quaternion q); item.SetPositionAndRotation(Vector3.Lerp(p, at, over), Quaternion.Slerp(q, turned, over)); }
                else item.SetPositionAndRotation(at, turned);
            }
            for (int i = 0; i < 2; i++)
            {
                Leg a = arms[i];
                Quaternion turn = a.Foot.rotation;
                Reach(a, a.Foot.position + Vector3.ClampMagnitude(at - path, 0.3f) * near, transform.forward);
                a.Foot.rotation = turn;
                if (item == null || mode == Mode.Lower) continue;
                gripAt[i] = Quaternion.Inverse(a.Foot.rotation) * (item.position - a.Foot.position);
                gripTurn[i] = Quaternion.Inverse(a.Foot.rotation) * item.rotation;
            }
            if (item == null || mode != Mode.Lower || u > grab - 0.03f) return;
            item = null;
            Action down = released;
            released = null;
            if (down != null) down();
            return;
        }

        InArms(out Vector3 held, out Quaternion heldTurn);
        item.SetPositionAndRotation(held, heldTurn);
        if (mode != Mode.Feed || modeTime < FeedLength * FeedRelease) return;
        thrown = item; item = null; throwFrom = thrown.position; throwTime = 0f;
    }

    /// <summary>Where the load is while both hands hold it.</summary>
    private void InArms(out Vector3 at, out Quaternion turn)
    {
        Transform l = arms[0].Foot, r = arms[1].Foot;
        at = (l.position + l.rotation * gripAt[0] + r.position + r.rotation * gripAt[1]) * 0.5f;
        turn = Quaternion.Slerp(l.rotation * gripTurn[0], r.rotation * gripTurn[1], 0.5f);
    }

    private void Fly(float dt)
    {
        throwTime += dt;
        float length = Mathf.Sqrt(2f * Mathf.Max(0.05f, throwFrom.y - throwTo.y) / 9.81f), t = Mathf.Clamp01(throwTime / length);
        Vector3 at = Vector3.Lerp(throwFrom, throwTo, t);
        at.y = throwFrom.y + (throwTo.y - throwFrom.y) * t * t;
        thrown.position = at;
        if (t < 1f) return;
        thrown = null;
        Action then = landed;
        landed = null;
        if (then != null) then();
    }
}
