using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Third-person locomotion for the test area: starts, stops, free turning in any direction, about-faces, crouch, jumps, landings, hood and foot placement. Roll and ledges are in ScoutPlayerMoves.cs, steep rock in ScoutPlayerRock.cs, weapons in ScoutPlayerSword.cs, carrying in ScoutPlayerCarry.cs, long leaps in ScoutPlayerLeap.cs.</summary>
[RequireComponent(typeof(CharacterController))]
public partial class ScoutPlayer : MonoBehaviour
{
    private enum Mode { Ground, Stop, Turn, Pivot, Load, Air, Land, Save, Roll, Hang, Climb, Lift, Lower, Feed, Scramble, Strike, Guard, Stagger }

    [SerializeField] private Animator animator;
    [SerializeField] private Transform cameraTransform;

    [Header("Speeds (match the clips, or the feet will slide)")]
    [SerializeField] private float walkSpeed = 1.35f;
    [SerializeField] private float runSpeed = 4.0f;
    [SerializeField] private float crouchSpeed = 0.95f;

    [Header("Feel")]
    [SerializeField] private float acceleration = 4.5f;
    [SerializeField] private float deceleration = 5.5f;
    [Tooltip("Degrees per second the camera swings along when running sideways without the mouse. 0 = never.")]
    [SerializeField] private float cameraFollow = 38f;

    [Header("Jump (metres, close to what a person can do)")]
    [SerializeField] private float standingJump = 0.42f;
    [SerializeField] private float runningJump = 0.50f;
    [SerializeField] private float fallGravity = 11.5f;
    [SerializeField] private float hardLandingSpeed = 5.2f;

    private const float AboutFace = 125f, StopLength = 0.72f, StopBrake = 0.46f, TurnLength = 0.62f, PivotLength = ScoutMoveSet.PivotLength, HoodLength = 1.35f, LoadLength = 0.27f, LandLength = 0.50f, HardLength = 1.05f, StandHeight = 1.65f, CrouchHeight = 1.15f;

    private static readonly int SpeedId = Animator.StringToHash("Speed"), RateId = Animator.StringToHash("Rate"), AngleId = Animator.StringToHash("TurnAngle"), TurnRateId = Animator.StringToHash("TurnRate"), FallId = Animator.StringToHash("VSpeed");

    private class Leg { public Transform Hip, Knee, Foot, Toes; public float Offset; public Vector3 Normal = Vector3.up, At, Ahead; public Quaternion Turn, ToeTurn; }

    private CharacterController controller;
    private ScoutHood hood;
    private ScoutCape cloth;
    private ScoutCamera view;
    private Transform hips, spine, chest, neck, head;
    private readonly Leg[] legs = { new Leg(), new Leg() };
    private Vector3 startPosition, carry, course;
    private Mode mode;
    private string state = "";
    private float speed, vertical, modeTime, airTime, brakeFrom, turnFrom, turnAngle, turnDuration, yawVelocity, aim, look, lean, height = StandHeight, jumpWanted, pelvis, dip, dipVelocity, sunk, plant = 1f;
    private bool crouched, hoodBusy, spaceHeld, hoodHeld, respawnHeld, crouchHeld, leapRight, hard, blocked;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        hood = GetComponentInChildren<ScoutHood>();
        cloth = GetComponentInChildren<ScoutCape>();
        view = cameraTransform.GetComponent<ScoutCamera>();
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        legs[0].Hip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); legs[0].Knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); legs[0].Foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        legs[1].Hip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg); legs[1].Knee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg); legs[1].Foot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        legs[0].Toes = animator.GetBoneTransform(HumanBodyBones.LeftToes); legs[1].Toes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        FindArms();
        FindPalms();
        FindSword();
        startPosition = transform.position;
        Play("Idle", 0f);
    }

    private void Update()
    {
        Vector2 input = Vector2.zero;
        bool run = false;
        Keyboard keys = Keyboard.current;
        jumpWanted -= Time.deltaTime;
        rollWanted -= Time.deltaTime;
        if (keys != null)
        {
            input.x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            input.y = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            run = keys.leftShiftKey.isPressed;
            if (Pressed(keys.spaceKey.isPressed, ref spaceHeld)) jumpWanted = 0.12f;
            if (Pressed(keys.qKey.isPressed, ref rollHeld)) rollWanted = 0.15f;
            if (Pressed(keys.hKey.isPressed, ref hoodHeld) && CanAct && item == null && hood != null) { if (SwordBusy) { hoodAfter = true; PutAway(); } else StartCoroutine(ToggleHood()); }
            ReadWeapons(keys);
            if (Pressed(keys.cKey.isPressed, ref crouchHeld)) { if (mode == Mode.Hang && stepping == 0) LetGo(); else SetCrouch(!crouched); }
            if (Pressed(keys.rKey.isPressed, ref respawnHeld) && !Handing) Respawn();
        }
        ReadMouse();
        Tick(input, run, Time.deltaTime);
    }

    private void Tick(Vector2 input, bool run, float dt)
    {
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
        Vector3 wish = forward * input.y + Vector3.Cross(Vector3.up, forward) * input.x;
        bool moving = wish.sqrMagnitude > 0.01f;
        Errand(ref wish, ref moving, ref run, dt);
        blocked = moving && controller.enabled && Obstructed(ref wish);
        float diff = moving ? Vector3.SignedAngle(transform.forward, wish, Vector3.up) : 0f;
        if (run && moving && crouched) SetCrouch(false);
        aim = moving ? diff : 0f;
        modeTime += dt;
        grabLock -= dt;
        Survey(dt);
        Feel(wish, moving, dt);
        if (TooSteep) BeginScramble();
        Weapons(wish, moving, dt);
        carry = Vector3.MoveTowards(carry, Vector3.zero, 13f * dt);
        if (view != null && moving && errand == null && mode == Mode.Ground) view.Follow(input.x * cameraFollow * Mathf.InverseLerp(0.5f, runSpeed, speed));

        // On a ledge the hands carry the body: no gravity, no capsule.
        if (mode == Mode.Hang) { Hanging(wish, dt); return; }
        if (mode == Mode.Climb) { Climbing(moving, diff); return; }

        switch (mode)
        {
            case Mode.Ground: Ground(moving, run && !crouched, diff, dt); break;
            case Mode.Stop: Stopping(moving, diff); break;
            case Mode.Turn: Turning(moving, dt); break;
            case Mode.Pivot: Pivoting(); break;
            case Mode.Load: speed = Mathf.MoveTowards(speed, 0f, 2f * dt); if (modeTime >= LoadLength) TakeOff(standingJump * (item != null ? 0.6f : 1f), "Air", 0.05f); break;
            case Mode.Land: Landing(moving, dt); break;
            case Mode.Save: Saving(moving, diff, dt); break;
            case Mode.Air: Flying(moving, diff, dt); break;
            case Mode.Roll: Rolling(moving, diff, dt); break;
            case Mode.Lift: case Mode.Lower: case Mode.Feed: OnTheSpot(dt); break;
            case Mode.Scramble: Scrambling(wish, moving, run, dt); break;
            case Mode.Strike: Striking(wish, moving, dt); break;
            case Mode.Guard: Guarding(wish, moving, dt); break;
            case Mode.Stagger: Staggering(dt); break;
        }

        if (controller.isGrounded)
        {
            if (mode == Mode.Air && vertical <= 0f) TouchDown(moving && Mathf.Abs(diff) < 70f, wish);
            airTime = 0f;
            if (vertical <= 0f) vertical = -3f;
            bool free = mode == Mode.Ground || mode == Mode.Stop || mode == Mode.Turn || mode == Mode.Pivot || mode == Mode.Guard;
            if (rollWanted > 0f && !hoodBusy && item == null && errand == null && (free || (mode == Mode.Land && !hard))) BeginRoll(wish, moving, 0f);
            else if (jumpWanted > 0f && free) { if (item != null || !TryClimb()) Jump(); else { jumpWanted = 0f; return; } }
        }
        else
        {
            airTime += dt;
            if (mode == Mode.Air && TryGrab()) return;
            if (mode == Mode.Ground && jumpWanted > 0f && airTime < 0.13f && vertical <= 0f && speed > 0.6f && !crouched) Jump(); // a moment late over the edge still counts
            if (mode != Mode.Air && !Handing && airTime > (mode == Mode.Roll ? 0.32f : 0.16f)) { Enter(Mode.Air); Play("Air", 0.22f); vertical = Mathf.Max(vertical, -1.5f); }
            vertical = Mathf.Max(vertical - fallGravity * dt, -22f);
        }

        height = Mathf.MoveTowards(height, mode == Mode.Roll ? 0.95f : crouched ? CrouchHeight : StandHeight, (mode == Mode.Roll ? 6f : 2.5f) * dt);
        controller.height = height;
        controller.center = Vector3.up * (height * 0.5f + 0.035f);
        CollisionFlags hit = controller.Move((transform.forward * speed + carry + Vector3.up * vertical) * dt);
        if ((hit & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f; // a beam ends the jump
        if (transform.position.y < -30f) Respawn();
    }

    private void Ground(bool moving, bool run, float diff, float dt)
    {
        float yaw = 0f, angle = Mathf.Abs(diff);
        if (moving)
        {
            // Any direction is taken in an arc without breaking stride; only an about-face is a move of its own.
            if (!crouched && angle > AboutFace && speed > 2.2f) { BeginPivot(diff); return; }
            if (!crouched && angle > (speed < 0.35f ? 75f : AboutFace)) { BeginTurn(diff); return; }

            float share = Share(run), want = (crouched ? crouchSpeed : run ? runSpeed : walkSpeed) * share * Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(35f, 120f, angle));
            want = Mathf.Min(want, pace);
            if (blocked)
            {
                if (speed > 2.6f && angle < 50f) { BeginStop(); return; }
                want = 0f;
            }
            speed = Mathf.MoveTowards(speed, want, (want > speed ? acceleration * share : blocked ? 12f : deceleration) * dt);
            float limit = Mathf.Lerp(640f, 400f, speed / runSpeed);
            yaw = Mathf.Clamp(diff * 10f, -limit, limit);
        }
        else if (speed > 2.6f) { BeginStop(); return; }
        else speed = Mathf.MoveTowards(speed, 0f, deceleration * dt);

        // Eased yaw rate: the body follows an arc instead of snapping round.
        yawVelocity = Mathf.Lerp(yawVelocity, yaw, 1f - Mathf.Exp(-20f * dt));
        transform.Rotate(0f, yawVelocity * dt, 0f);

        bool walking = speed > 0.12f;
        float clip = Mathf.Clamp(speed, walkSpeed, runSpeed);
        animator.SetFloat(SpeedId, clip);
        animator.SetFloat(RateId, crouched ? Mathf.Clamp(speed / crouchSpeed, 0.4f, 1.2f) : Mathf.Clamp(speed / (clip * stride), 0.45f, 1.25f));
        if (crouched) Play(walking ? "CrouchMove" : "CrouchIdle", 0.22f, walking ? 0.30f : 0f);
        else Play(walking ? "Move" : "Idle", walking ? 0.14f : 0.26f, walking ? 0.72f : 0f);
    }

    /// <summary>A wall in the way: she runs along it where the angle allows, and stops in front of it otherwise.</summary>
    private bool Obstructed(ref Vector3 wish)
    {
        if (mode != Mode.Ground && mode != Mode.Stop && mode != Mode.Turn) return false;
        float r = controller.radius * 0.9f;
        Vector3 at = transform.position, dir = wish.normalized;
        if (!Physics.CapsuleCast(at + Vector3.up * (controller.stepOffset + 0.04f + r), at + Vector3.up * (Mathf.Max(height, CrouchHeight) - r), r, dir, out RaycastHit hit, 0.11f + speed * 0.05f, Solid, QueryTriggerInteraction.Ignore) || hit.normal.y > 0.45f || hit.normal.y < -0.85f) return false;
        Vector3 n = Flat(hit.normal).normalized, along = Vector3.ProjectOnPlane(dir, n);
        if (along.magnitude < 0.42f) return true;
        pace = Mathf.Min(pace, runSpeed * Mathf.Lerp(0.55f, 1f, along.magnitude));
        wish = along.normalized;
        return false;
    }

    private void BeginStop() { brakeFrom = speed; yawVelocity = 0f; Enter(Mode.Stop); Play("Stop", 0.07f); }

    private void Stopping(bool moving, float diff)
    {
        float x = Mathf.Clamp01(modeTime / StopBrake);
        speed = brakeFrom * (1f - x) * (1f - x);
        if (moving && !blocked) Enter(Mode.Ground);
        else if (modeTime > StopLength) { speed = 0f; Enter(Mode.Ground); }
    }

    /// <summary>Turning round from standing or at a walk: two quick steps, already moving off during the second.</summary>
    private void BeginTurn(float angle)
    {
        carry = transform.forward * speed;
        speed = 0f; yawVelocity = 0f; turnFrom = transform.eulerAngles.y; turnAngle = angle;
        turnDuration = Mathf.Lerp(0.26f, 0.38f, Mathf.InverseLerp(75f, 180f, Mathf.Abs(angle)));
        animator.SetFloat(AngleId, angle);
        animator.SetFloat(TurnRateId, TurnLength / turnDuration);
        Enter(Mode.Turn);
        Play("Turn", 0.06f);
    }

    private void Turning(bool moving, float dt)
    {
        float u = Mathf.Clamp01(modeTime / turnDuration), x = Mathf.Clamp01((u - 0.02f) / 0.84f);
        transform.rotation = Quaternion.Euler(0f, turnFrom + turnAngle * (x * x * x * (x * (x * 6f - 15f) + 10f)), 0f);
        if (moving && !blocked && u > 0.42f) speed = Mathf.MoveTowards(speed, Mathf.Min(walkSpeed * Share(false), pace), acceleration * 1.4f * dt);
        if (u >= 1f || (u > 0.76f && moving)) Enter(Mode.Ground);
    }

    /// <summary>About-face at a run: one foot brakes, the body swings round over it and pushes off the other way.</summary>
    private void BeginPivot(float angle)
    {
        brakeFrom = speed; course = transform.forward; speed = 0f; yawVelocity = 0f; turnFrom = transform.eulerAngles.y; turnAngle = angle;
        Enter(Mode.Pivot);
        Dust(transform.position + transform.forward * 0.45f, 7, 1f);
        Play(angle > 0f ? "PivotRight" : "PivotLeft", 0.07f);
    }

    private void Pivoting()
    {
        float u = modeTime / PivotLength, v = ScoutMoveSet.PivotSpeed(Mathf.Clamp01(u));
        transform.rotation = Quaternion.Euler(0f, turnFrom + turnAngle * ScoutMoveSet.PivotTurn(u), 0f);
        carry = v > 0f ? course * (v * brakeFrom / 4f) : Quaternion.Euler(0f, turnFrom + turnAngle, 0f) * Vector3.forward * -v;
        if (u < ScoutMoveSet.PivotExit) return;
        speed = -v;
        carry = Vector3.zero;
        Enter(Mode.Ground);
        animator.SetFloat(SpeedId, Mathf.Clamp(speed, walkSpeed, runSpeed));
        Play("Move", 0.10f, (turnAngle > 0f ? 0.61f : 0.11f) * CycleAt(speed));
    }

    /// <summary>Length in seconds of the walk-run blend at a speed.</summary>
    private float CycleAt(float v) { return Mathf.Lerp(0.96f, 0.68f, Mathf.InverseLerp(walkSpeed, runSpeed, v)); }

    // ---- jump -------------------------------------------------------------------------------------------------------
    private void Jump()
    {
        jumpWanted = 0f;
        if (crouched) { SetCrouch(false); return; }
        if (speed < 0.6f) { yawVelocity = 0f; Enter(Mode.Load); Play("JumpStart", 0.06f); return; }

        Leap();
    }

    private void TakeOff(float metres, string next, float fade)
    {
        vertical = Mathf.Sqrt(2f * fallGravity * metres);
        animator.SetFloat(FallId, vertical);
        Enter(Mode.Air);
        Play(next, fade);
    }

    private void Flying(bool moving, float diff, float dt)
    {
        animator.SetFloat(FallId, vertical, 0.035f, dt);
        if (Leaping) LeapPose();
        if (state != "Air" && (Leaping ? modeTime > flightTime * 1.3f + 0.1f : vertical < -5.5f)) Play("Air", 0.25f);
        carry = Vector3.zero;
        yawVelocity = Mathf.Lerp(yawVelocity, moving ? Mathf.Clamp(diff * 2f, -70f, 70f) : 0f, 1f - Mathf.Exp(-6f * dt));
        transform.Rotate(0f, yawVelocity * dt, 0f);
        speed = Mathf.MoveTowards(speed, moving ? Mathf.Max(speed, 0.9f) : speed * 0.9f, 1.2f * dt);
    }

    private void TouchDown(bool onward, Vector3 wish)
    {
        float impact = -vertical;
        bool leap = Leaping;
        float work = leap ? Mathf.InverseLerp(0.45f, 1f, effort) : 0f;
        if (view != null) { view.Kick(Mathf.Min(impact, 9f) * (0.16f + 0.10f * work)); view.Stretch(0f); }
        if (impact > 2.4f) Dust(transform.position + transform.forward * 0.15f, Mathf.RoundToInt(impact * 1.3f + 7f * work), 0.7f + 0.10f * impact);
        if (impact > hardLandingSpeed && onward && speed > 0.7f && !hoodBusy && item == null) BeginRoll(wish, true, 0.13f); // roll off a deep drop
        else if (impact > hardLandingSpeed) { hard = true; Enter(Mode.Land); Play("LandHard", 0.05f); }
        else if (leap && effort > 0.6f && speed > 2.4f) BeginSave();
        else if (onward && speed > 0.7f)
        {
            // Run on: the leading foot takes the weight and the knees give a little.
            dipVelocity -= impact * 0.55f;
            Enter(Mode.Ground);
            animator.SetFloat(SpeedId, Mathf.Clamp(speed, walkSpeed, runSpeed));
            Play("Move", 0.11f, (leap && leapRight ? 0.5f : 0f) * CycleAt(speed));
        }
        else if (impact > 1.7f) { hard = false; Enter(Mode.Land); Play("Land", 0.05f); }
        else { dipVelocity -= impact * 0.35f; Enter(Mode.Ground); }
    }

    private void Landing(bool moving, float dt)
    {
        speed = Mathf.MoveTowards(speed, 0f, (hard ? 16f : 9f) * dt);
        yawVelocity = 0f;
        if (modeTime > (hard ? (moving ? 0.72f : HardLength) : (moving ? 0.24f : LandLength))) Enter(Mode.Ground);
    }

    private void Enter(Mode next) { mode = next; modeTime = 0f; }

    private void Play(string next, float fade, float offset = 0f)
    {
        if (state == next) return;
        state = next;
        animator.CrossFadeInFixedTime(next, fade, 0, offset);
    }

    private void SetCrouch(bool on)
    {
        if (!on && Physics.SphereCast(transform.position + Vector3.up * 0.6f, 0.2f, Vector3.up, out RaycastHit _, StandHeight - 0.75f)) return;
        if (Busy || mode == Mode.Scramble || (on && item != null) || (on && (mode == Mode.Air || mode == Mode.Load || mode == Mode.Land))) return;
        crouched = on;
    }

    private IEnumerator ToggleHood()
    {
        hoodBusy = true;
        bool off = hood.HoodUp;
        animator.CrossFadeInFixedTime(off ? "HoodOff" : "HoodOn", 0.12f, 1, 0f);
        for (float t = 0f; t < HoodLength; t += Time.deltaTime)
        {
            hood.SetBack(ScoutHood.Back(t / HoodLength, off));
            yield return null;
        }
        hood.HoodUp = !off;
        animator.CrossFadeInFixedTime("Empty", 0.18f, 1);
        hoodBusy = false;
    }

    // ---- after the animator: lean into curves, look ahead, soak up landings, put the feet on the ground --------------------
    private void LateUpdate()
    {
        float dt = Time.deltaTime, want = mode == Mode.Ground ? Mathf.Clamp(-yawVelocity * speed * 0.014f, -16f, 16f) : 0f;
        foreach (Leg l in legs) { l.At = l.Foot.position; l.Turn = l.Foot.rotation; l.ToeTurn = l.Toes.rotation; l.Ahead = Flat(l.Toes.position - l.At); if (l.Ahead.sqrMagnitude < 0.0025f) l.Ahead = transform.forward; }

        // Into a curve the whole body tips over the feet, which stay where the clip puts them.
        lean = Mathf.Lerp(lean, want, 1f - Mathf.Exp(-9f * dt));
        Quaternion q = Quaternion.AngleAxis(lean * 0.34f, transform.forward);
        hips.position -= transform.right * (Mathf.Sin(lean * Mathf.Deg2Rad) * 0.42f * plant);
        hips.rotation = Quaternion.Slerp(Quaternion.identity, q, plant) * hips.rotation;
        spine.rotation = q * spine.rotation;
        chest.rotation = q * chest.rotation;

        // The eyes go first, chest and hips follow.
        look = Mathf.Lerp(look, mode == Mode.Ground || mode == Mode.Turn || mode == Mode.Stop || mode == Mode.Save ? Mathf.Clamp(aim, -75f, 75f) : 0f, 1f - Mathf.Exp(-14f * dt));
        chest.rotation = Quaternion.AngleAxis(look * 0.16f, Vector3.up) * chest.rotation;
        neck.rotation = Quaternion.AngleAxis(look * 0.24f, Vector3.up) * neck.rotation;
        head.rotation = Quaternion.AngleAxis(look * 0.30f, Vector3.up) * head.rotation;

        Hillside(Mathf.Min(dt, 0.04f));
        scramble = Mathf.MoveTowards(scramble, mode == Mode.Scramble ? 1f : 0f, dt * (mode == Mode.Scramble ? 3.6f : 5f));
        if (scramble > 0f) OnRock(Mathf.Min(dt, 0.04f));
        SwordBody(Mathf.Min(dt, 0.04f));
        Feet(Mathf.Min(dt, 0.04f));
        Thighs(Mathf.Min(dt, 0.04f));
        if (scramble > 0f) Palms(Mathf.Min(dt, 0.04f));
        SwordArms(Mathf.Min(dt, 0.04f));
        Hands(dt);
        HoldItem(dt);
        if (cloth != null) cloth.Calm = Mathf.MoveTowards(cloth.Calm, mode == Mode.Strike ? 0.85f : mode == Mode.Stagger ? 0.6f : 0f, dt * 6f);
        if (cloth != null) cloth.OnFloor = mode != Mode.Hang && (mode != Mode.Climb || ClimbPhase > 0.92f);
    }

    private void Feet(float dt)
    {
        dipVelocity += (-230f * dip - 21f * dipVelocity) * dt;
        dip = Mathf.Clamp(dip + dipVelocity * dt, -0.2f, 0.02f);
        bool ground = mode != Mode.Air && !Busy;
        plant = Mathf.MoveTowards(plant, ground ? 1f : 0f, dt * (ground ? 12f : 16f));
        float root = transform.position.y, low = 9f, drop = 0f;
        foreach (Leg l in legs)
        {
            float to = 0f; Vector3 n = Vector3.up;
            if (ground && Physics.Raycast(new Vector3(l.At.x, root + 0.55f, l.At.z), Vector3.down, out RaycastHit hit, 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f) { to = Mathf.Clamp(hit.point.y - root, -0.4f, 0.4f); n = hit.normal; }
            float k = Mathf.Max(Mathf.Max(scramble, footing), 1f - Mathf.Exp(-(modeTime < 0.1f && mode == Mode.Ground ? 60f : 22f) * dt));
            l.Offset = Mathf.Lerp(l.Offset, to, k); l.Normal = Vector3.Slerp(l.Normal, n, k);
            low = Mathf.Min(low, l.Offset);
            // The hips only sink as far as this leg cannot reach its ground by straightening.
            Vector3 h = l.Hip.position;
            float reach = ((l.Knee.position - h).magnitude + (l.Foot.position - l.Knee.position).magnitude) * 0.995f, side = new Vector2(l.At.x - h.x, l.At.z - h.z).magnitude;
            drop = Mathf.Max(drop, h.y - (l.At.y + l.Offset) - Mathf.Sqrt(Mathf.Max(0.01f, reach * reach - side * side)));
        }
        pelvis = Mathf.Lerp(pelvis, drop > 0f ? -Mathf.Min(drop, 0.4f) : Mathf.Clamp(low, 0f, 0.08f), 1f - Mathf.Exp(-13f * dt));
        sunk = 0f;
        if (plant <= 0f) return;
        sunk = (pelvis + dip) * plant;
        hips.position += Vector3.up * sunk;
        foreach (Leg l in legs)
        {
            float flat = Mathf.InverseLerp(0.24f, 0.12f, l.At.y - root) * plant;
            Quaternion sole = Tread(l.Normal, l.Ahead, out float raise, out Quaternion toe);
            Reach(l, l.At + Vector3.up * (l.Offset * plant + raise * flat), transform.forward);
            l.Foot.rotation = Quaternion.Slerp(Quaternion.identity, sole, flat) * l.Turn;
            l.Toes.rotation = Quaternion.Slerp(Quaternion.identity, toe * sole, flat) * l.ToeTurn;
        }
    }

    /// <summary>Two-bone reach that keeps the knee pointing where the animation had it.</summary>
    private static void Reach(Leg l, Vector3 goal, Vector3 forward)
    {
        Vector3 h = l.Hip.position, k = l.Knee.position, f = l.Foot.position, to = goal - h, axis = (f - h).normalized, bend = Vector3.ProjectOnPlane(k - h, axis);
        float a = (k - h).magnitude, b = (f - k).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.9985f);
        if (bend.sqrMagnitude < 1e-5f) bend = Vector3.ProjectOnPlane(forward, axis);
        to.Normalize();
        bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(axis, to) * bend, to).normalized;
        float c = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 knee = h + to * (a * c) + bend * (a * Mathf.Sqrt(1f - c * c));
        l.Hip.rotation = Quaternion.FromToRotation(k - h, knee - h) * l.Hip.rotation;
        k = l.Knee.position;
        l.Knee.rotation = Quaternion.FromToRotation(l.Foot.position - k, h + to * d - k) * l.Knee.rotation;
    }

    /// <summary>True only on the frame a held key goes down.</summary>
    private static bool Pressed(bool down, ref bool held)
    {
        bool started = down && !held;
        held = down;
        return started;
    }

    private void Respawn()
    {
        controller.enabled = false;
        stepping = 0;
        errand = null;
        transform.position = startPosition;
        controller.enabled = true;
        controller.slopeLimit = walkable;
        speed = vertical = yawVelocity = dip = dipVelocity = 0f;
        carry = creep = Vector3.zero;
        rockNormal = Vector3.up; steepness = 0f;
        crouched = false;
        Enter(Mode.Ground);
    }
}
