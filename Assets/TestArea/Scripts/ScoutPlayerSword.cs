using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Weapon slots on the keys 1, 2 and 3, and the sword: drawing and sheathing it, standing ready, three cuts in a row and the parry. The upper body follows the recorded moves of a real fighter, the feet are placed on the spot, so they always fit the ground and the opponent.</summary>
public partial class ScoutPlayer
{
    public enum Weapon { None, Sword }

    [Header("Weapons")]
    [Tooltip("What the keys 1, 2 and 3 draw.")]
    [SerializeField] private Weapon[] slots = { Weapon.Sword, Weapon.None, Weapon.None };
    [Tooltip("Walking speed behind the raised sword.")]
    [SerializeField] private float guardSpeed = 0.95f;

    [Tooltip("Recorded moves of a sword fighter.")]
    [SerializeField] private SwordMoves swordMoves;

    private enum Deed { None, Draw, Stow }

    private const float DrawLength = 0.78f, StowLength = 0.95f, SheathDepth = 0.56f, SheathTilt = 34f, GripAhead = 0.078f, GripDeep = 0.026f, GripSlant = 12f, GuardRaise = 9f;
    private static readonly float[] CutLength = { 0.82f, 0.78f, 1.05f }, CutChain = { 0.47f, 0.45f, 0.66f }, CutFrom = { 0.20f, 0.15f, 0.25f }, CutTo = { 0.42f, 0.39f, 0.44f }, CutBack = { 0.46f, 0.44f, 0.60f }, CutSink = { 1f, 1f, 0.55f }, CutReach = { 0.98f, 0.98f, 1.12f }, CutAim = { -12f, 0f, 0f }, CutStride = { 0.42f, 0.40f, 0.58f }, StrideFrom = { 0.03f, 0.02f, 0.08f }, StrideTo = { 0.28f, 0.26f, 0.37f };

    private static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    /// <summary>Time in a cut against time in the recorded move: a shortened wind-up, then the blow as fast as the fighter struck it.</summary>
    private static readonly float[][] BeatAt = { new[] { 0f, 0.18f, 0.37f, 0.47f }, new[] { 0f, 0.13f, 0.37f, 0.45f }, new[] { 0f, 0.22f, 0.41f, 0.62f } };
    private static readonly float[][] BeatTo = { new[] { 0.10f, 0.31f, 0.50f, 0.60f }, new[] { 0.72f, 0.89f, 1.13f, 1.17f }, new[] { 0.20f, 0.41f, 0.60f, 0.80f } };

    private Transform sword, scabbard, mouth;
    private SwordTrail trail;
    private Vector3 sheathedAt, scabbardAt, mouthAt, creepGuard;
    private Quaternion sheathedTurn, scabbardTurn;
    private Transform[] thumb = new Transform[0];
    private int drawn = -1, slotWanted = -1, combo;
    private readonly bool[] slotHeld = new bool[3];
    private Deed deed;
    private readonly Transform[] joints = new Transform[SwordMoves.Joints];
    private readonly Quaternion[] now = new Quaternion[SwordMoves.Joints], goal = new Quaternion[SwordMoves.Joints], other = new Quaternion[SwordMoves.Joints], start = new Quaternion[SwordMoves.Joints];
    private Vector3 nowHips, goalHips, otherHips, startHips;
    private int idleMove, slashMove, lungeMove, blockMove, hitMove;
    private float trunk, leftArm, rightArm, idleTime;
    private bool inHand, strikeHeld, guardHeld, leadRight, struckWorld, hoodAfter;
    private float deedTime, strikeWanted = -9f, cutTime, cutEnd = -9f, cutYaw, cutDistance, hold, alert, parry, recoil, recoilSpeed, armed, aided, footing, stanceLength = 0.40f, emptySlot = -9f, reel;
    private Vector3 reelTo;
    private TrainingDummy foe, struckFoe;
    private readonly Vector3[] edgeWas = new Vector3[5];
    private bool edgeKnown;

    /// <summary>For tests: buttons in place of the real mouse, 1 = left, 2 = right. Below zero the real mouse counts.</summary>
    public static int TestButtons = -1;

    public Weapon Slot(int i) { return i < slots.Length ? slots[i] : Weapon.None; }
    /// <summary>Slot in the hand, -1 for empty hands.</summary>
    public int Drawn { get { return drawn; } }
    /// <summary>When the last empty slot was asked for.</summary>
    public float EmptySlotTime { get { return emptySlot; } }
    public bool Parrying { get { return mode == Mode.Guard && parry > 0.55f; } }
    private bool SwordBusy { get { return deed != Deed.None || inHand; } }

    // ---- small helpers -----------------------------------------------------------------------------------------------
    /// <summary>Smooth curve through the given points that never runs backwards.</summary>
    private static float Beat(float[] x, float[] y, float t)
    {
        int n = x.Length, i = 0; if (t <= x[0]) return y[0]; if (t >= x[n - 1]) return y[n - 1];
        while (t > x[i + 1]) i++;
        float d = x[i + 1] - x[i], s = (y[i + 1] - y[i]) / d, a = i == 0 ? s : Mean((y[i] - y[i - 1]) / (x[i] - x[i - 1]), s), b = i == n - 2 ? s : Mean(s, (y[i + 2] - y[i + 1]) / (x[i + 2] - x[i + 1])), u = (t - x[i]) / d, u2 = u * u, u3 = u2 * u;
        return y[i] * (2f * u3 - 3f * u2 + 1f) + a * d * (u3 - 2f * u2 + u) + y[i + 1] * (-2f * u3 + 3f * u2) + b * d * (u3 - u2);
    }

    private static float Mean(float a, float b) { return a * b <= 0f ? 0f : 2f * a * b / (a + b); }

    private static float Ease(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

    private void FindSword()
    {
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true)) { if (t.name == "Sword") sword = t; else if (t.name == "Scabbard") scabbard = t; else if (t.name == "SheathMouth") mouth = t; }
        if (sword != null) trail = sword.GetComponent<SwordTrail>();
        if (sword == null || scabbard == null || mouth == null || swordMoves == null || swordMoves.Find("Slash") < 0) { sword = null; return; }
        for (int i = 0; i < joints.Length; i++) joints[i] = animator.GetBoneTransform(SwordMoves.Bones[i]);
        idleMove = swordMoves.Find("Idle"); slashMove = swordMoves.Find("Slash"); lungeMove = swordMoves.Find("Lunge"); blockMove = swordMoves.Find("Block"); hitMove = swordMoves.Find("Hit");
        swordMoves.Sample(idleMove, 0f, true, now, out nowHips);
        sheathedAt = sword.localPosition; sheathedTurn = sword.localRotation; scabbardAt = scabbard.localPosition; scabbardTurn = scabbard.localRotation; mouthAt = hips.InverseTransformPoint(mouth.position);
        Transform a = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal), b = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate), c = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
        if (a != null && b != null && c != null) thumb = new[] { a, b, c };
    }

    // ---- what the player wants -----------------------------------------------------------------------------------------
    private void ReadWeapons(Keyboard keys)
    {
        if (Pressed(keys.digit1Key.isPressed, ref slotHeld[0])) slotWanted = 0;
        if (Pressed(keys.digit2Key.isPressed, ref slotHeld[1])) slotWanted = 1;
        if (Pressed(keys.digit3Key.isPressed, ref slotHeld[2])) slotWanted = 2;
    }

    private void ReadMouse()
    {
        Mouse mouse = Mouse.current;
        bool test = TestButtons >= 0, caught = test || (mouse != null && Cursor.lockState == CursorLockMode.Locked), left = test ? (TestButtons & 1) != 0 : mouse != null && mouse.leftButton.isPressed, right = test ? (TestButtons & 2) != 0 : mouse != null && mouse.rightButton.isPressed;
        if (Pressed(left, ref strikeHeld) && caught) strikeWanted = 0.32f; // the click that catches the cursor is not a blow
        guardHeld = caught && right;
    }

    private bool HandsFree { get { return errand == null && Loose; } }
    private bool Loose { get { return !hoodBusy && item == null && !Handing && mode != Mode.Roll && mode != Mode.Hang && mode != Mode.Climb && mode != Mode.Scramble && mode != Mode.Stagger; } }
    private bool CanFight { get { return inHand && deed == Deed.None && HandsFree && steepness < 36f && controller.isGrounded && (mode == Mode.Ground || mode == Mode.Stop || mode == Mode.Turn || mode == Mode.Guard || (mode == Mode.Land && modeTime > 0.16f)); } }

    private void Weapons(Vector3 wish, bool moving, float dt)
    {
        if (sword == null) return;
        strikeWanted -= dt; alert -= dt; hold -= dt;
        if (slotWanted >= 0)
        {
            int s = slotWanted; slotWanted = -1;
            if (Slot(s) == Weapon.None) emptySlot = Time.time;
            else if (HandsFree && deed == Deed.None && mode != Mode.Strike) { deed = drawn == s ? Deed.Stow : Deed.Draw; deedTime = 0f; if (deed == Deed.Draw) drawn = s; }
        }
        if (deed != Deed.None)
        {
            deedTime += dt;
            if (!Loose && mode != Mode.Stagger) Sheathe();
            else if (deed == Deed.Draw) { if (deedTime > DrawLength * 0.34f) inHand = true; if (deedTime >= DrawLength) { deed = Deed.None; alert = 4f; } }
            else { if (deedTime > StowLength * 0.72f) inHand = false; if (deedTime >= StowLength) { deed = Deed.None; drawn = -1; } }
        }
        if (inHand && (mode == Mode.Hang || mode == Mode.Climb || mode == Mode.Scramble)) Sheathe(); // these need both hands
        if (hoodAfter && !SwordBusy) { hoodAfter = false; if (CanAct && item == null && hood != null) StartCoroutine(ToggleHood()); }
        if (!CanFight) return;
        if (strikeWanted > 0f) { if (crouched) SetCrouch(false); else BeginCut(wish, moving); }
        else if (guardHeld && mode != Mode.Guard) { if (crouched) SetCrouch(false); else { creepGuard = transform.forward * speed + carry; speed = 0f; yawVelocity = 0f; Enter(Mode.Guard); Play("Idle", 0.16f); } }
    }

    /// <summary>At once, without a move of its own.</summary>
    private void Sheathe() { deed = Deed.None; inHand = false; drawn = -1; alert = 0f; }

    /// <summary>Hands are needed: put the sword away first. True once they are free.</summary>
    private bool PutAway()
    {
        if (!SwordBusy) return true;
        if (deed == Deed.None) { deed = Deed.Stow; deedTime = 0f; }
        return false;
    }

    // ---- cuts ---------------------------------------------------------------------------------------------------------
    private void BeginCut(Vector3 wish, bool moving)
    {
        bool on = mode == Mode.Strike || Time.time - cutEnd < 0.30f;
        float pace0 = Mathf.Max(speed, Flat(carry).magnitude);
        combo = on ? (combo + 1) % 3 : 0;
        strikeWanted = -1f; cutTime = 0f; System.Array.Copy(now, start, now.Length); startHips = nowHips; struckWorld = false; struckFoe = null; edgeKnown = false; alert = 5f;
        stanceLength = combo == 2 ? 0.60f : 0.44f;
        foe = TrainingDummy.Nearest(transform.position, moving ? wish : transform.forward, 2.7f, 75f);
        cutDistance = CutStride[combo] + 0.13f * pace0;
        cutYaw = moving ? Quaternion.LookRotation(wish).eulerAngles.y : transform.eulerAngles.y;
        if (foe != null) { Vector3 to = Flat(foe.transform.position - transform.position); cutYaw = Quaternion.LookRotation(to).eulerAngles.y + CutAim[combo]; cutDistance = Mathf.Clamp(to.magnitude - CutReach[combo], -0.12f, cutDistance + 0.52f); }
        speed = 0f; yawVelocity = 0f; carry = Vector3.zero; creepGuard = Vector3.zero;
        StandOn(); footing = Mathf.Max(footing, 0.01f);
        Stride();
        Enter(Mode.Strike);
        Play("Idle", 0.12f);
    }

    private void Striking(Vector3 wish, bool moving, float dt)
    {
        float was = cutTime;
        cutTime += dt * (hold > 0f ? 0.06f : 1f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, cutYaw, 0f), 900f * dt);
        float a = StrideFrom[combo], b = StrideTo[combo], x0 = Mathf.InverseLerp(a, b, was), x1 = Mathf.InverseLerp(a, b, cutTime);
        carry = transform.forward * (cutDistance * (Glide(x1) - Glide(x0)) / Mathf.Max(dt, 1e-4f));
        speed = 0f;
        if (cutTime > CutChain[combo])
        {
            if (strikeWanted > 0f) { BeginCut(wish, moving); return; }
            if (guardHeld) { cutEnd = Time.time; creepGuard = Vector3.zero; Enter(Mode.Guard); return; }
            if (moving && cutTime > CutChain[combo] + 0.10f) { cutEnd = Time.time; Enter(Mode.Ground); return; }
        }
        if (cutTime >= CutLength[combo]) { cutEnd = Time.time; Enter(Mode.Ground); }
    }

    /// <summary>The step that goes with a cut. With room ahead the foot behind (or the one just in the air) passes to the front, otherwise the front foot only follows the body.</summary>
    private void Stride()
    {
        Grasp l = holds[2], r = holds[3];
        float apart = Vector3.Dot(r.Now - l.Now, Quaternion.Euler(0f, cutYaw, 0f) * Vector3.forward);
        bool level = Mathf.Abs(apart) < 0.08f;
        if (cutDistance > 0.36f) leadRight = l.Moving != r.Moving ? r.Moving : level ? combo != 1 : apart < 0f;
        else if (!level) leadRight = apart > 0f;
        Grasp lead = leadRight ? r : l, other = leadRight ? l : r;
        if (other.Moving) other.Length = Mathf.Min(other.Length, 0.10f);
        lead.From = lead.Moving ? lead.Now : lead.At; lead.FromTurn = lead.Moving ? lead.NowTurn : lead.Turn;
        float late = combo == 2 ? 0.10f : 0f; // while the arm is raised high she still stands on both feet
        lead.Length = StrideTo[combo] - 0.01f - late; lead.Swing = -late / lead.Length; lead.Lift = Mathf.Lerp(0.025f, 0.055f, Mathf.Abs(cutDistance) / 0.4f);
    }

    private static float Glide(float x) { return x * x * (3f - 2f * x); }

    // ---- parry --------------------------------------------------------------------------------------------------------
    private void Guarding(Vector3 wish, bool moving, float dt)
    {
        alert = 4f;
        foe = TrainingDummy.Nearest(transform.position, transform.forward, 3.2f, 110f);
        Vector3 face = foe != null ? Flat(foe.transform.position - transform.position) : Flat(cameraTransform.forward);
        float off = Vector3.SignedAngle(transform.forward, face, Vector3.up);
        yawVelocity = Mathf.Lerp(yawVelocity, Mathf.Clamp(off * 8f, -360f, 360f), 1f - Mathf.Exp(-14f * dt));
        transform.Rotate(0f, yawVelocity * dt, 0f);
        creepGuard = Vector3.MoveTowards(creepGuard, moving ? wish.normalized * (guardSpeed * Share(false)) : Vector3.zero, 5.5f * dt);
        carry = creepGuard; speed = 0f; stanceLength = 0.42f;
        if (guardHeld) return;
        speed = Mathf.Max(0f, Vector3.Dot(creepGuard, transform.forward)); carry = Vector3.zero;
        Enter(Mode.Ground);
    }

    /// <summary>Something hits her. True when the sword was in the way.</summary>
    public bool Struck(Vector3 push, Vector3 from)
    {
        if (mode == Mode.Stagger || mode == Mode.Roll || mode == Mode.Hang || mode == Mode.Climb || mode == Mode.Air || Handing) return false;
        bool stopped = Parrying && Vector3.Angle(transform.forward, Flat(from - transform.position)) < 100f;
        if (view != null) view.Kick(stopped ? 0.6f : 1.1f);
        if (stopped) { recoilSpeed += 2.6f; creepGuard += push * 0.45f; return true; }
        reel = 1f; reelTo = transform.InverseTransformDirection(push.normalized); creepGuard = push; speed = 0f; yawVelocity = 0f; crouched = false; deed = deed == Deed.Draw ? Deed.None : deed;
        StandOn(); Enter(Mode.Stagger); Play("Idle", 0.10f);
        return false;
    }

    private void Staggering(float dt)
    {
        creepGuard = Vector3.MoveTowards(creepGuard, Vector3.zero, 4.2f * dt); carry = creepGuard; speed = 0f; stanceLength = 0.36f;
        if (modeTime > 0.72f) { carry = Vector3.zero; Enter(Mode.Ground); }
    }

    // ---- standing with the sword --------------------------------------------------------------------------------------
    /// <summary>Plants both feet where they are.</summary>
    private void StandOn()
    {
        if (footing > 0.5f) return;
        for (int i = 2; i < 4; i++)
        {
            Grasp h = holds[i]; Vector3 f = legs[i - 2].Foot.position;
            h.Swing = 1f; h.Placed = true; h.At = h.Now = Touch(f, transform.position.y, out RaycastHit hit) ? hit.point : f; h.Turn = h.NowTurn = transform.rotation;
        }
        gait = 0.999f; still = 0f;
    }

    /// <summary>Feet, hips and back. Runs before the legs are placed.</summary>
    private void SwordBody(float dt)
    {
        if (sword == null) return;
        bool planted = mode == Mode.Strike || mode == Mode.Guard || mode == Mode.Stagger || (mode == Mode.Ground && inHand && alert > 0f && speed < 0.10f && !crouched && steepness < 36f && deed == Deed.None);
        if (planted && footing <= 0f) { StandOn(); if (mode == Mode.Ground) { leadRight = false; stanceLength = 0.40f; } }
        footing = Mathf.MoveTowards(footing, planted ? 1f : 0f, dt * 6f);

        // the pose of this moment, out of the recorded moves
        bool parrying = mode == Mode.Guard, cutting = mode == Mode.Strike;
        parry = Mathf.MoveTowards(parry, parrying ? 1f : 0f, dt * (parrying ? 8.5f : 5f));
        recoilSpeed += (-260f * recoil - 22f * recoilSpeed) * dt; recoil += recoilSpeed * dt; idleTime += dt;
        if (cutting)
        {
            float back = Ease(CutBack[combo], CutLength[combo], cutTime), into = Ease(0f, 0.10f, cutTime);
            swordMoves.Sample(combo == 2 ? lungeMove : slashMove, Beat(BeatAt[combo], BeatTo[combo], cutTime), false, goal, out goalHips); goalHips.y *= CutSink[combo];
            if (back > 0f) { swordMoves.Sample(idleMove, idleTime, true, other, out otherHips); Blend(goal, other, back); goalHips = Vector3.Lerp(goalHips, otherHips, back); }
            for (int i = 0; i < now.Length; i++) now[i] = Quaternion.Slerp(start[i], goal[i], into);
            nowHips = Vector3.Lerp(startHips, goalHips, into);
        }
        else
        {
            if (parrying) { swordMoves.Sample(blockMove, modeTime < 0.2f ? 0.03f + modeTime * 1.2f : 0.33f - 0.06f * Mathf.Cos((modeTime - 0.2f) * 1.6f), false, goal, out goalHips); goalHips.y *= 0.5f; }
            else if (mode == Mode.Stagger && modeTime < 0.45f) swordMoves.Sample(hitMove, modeTime * 0.85f, false, goal, out goalHips);
            else swordMoves.Sample(idleMove, idleTime, true, goal, out goalHips);
            float k = 1f - Mathf.Exp(-(parrying || mode == Mode.Stagger ? 22f : 10f) * dt);
            Blend(now, goal, k); nowHips = Vector3.Lerp(nowHips, goalHips, k);
        }

        // how much of it she takes over: standing all of it, on the way the legs and the free arm swing as always
        float on = Mathf.SmoothStep(0f, 1f, armed) * (mode == Mode.Roll || Busy ? 0f : 1f), pace = Mathf.Max(speed, Flat(carry).magnitude); bool fight = cutting || parrying || mode == Mode.Stagger;
        trunk = Mathf.MoveTowards(trunk, parrying ? 0.68f : fight ? 1f : planted ? 0.8f : 0f, dt * (fight ? 9f : 4f));
        leftArm = Mathf.MoveTowards(leftArm, fight || planted ? 1f : 0f, dt * (fight ? 9f : 3.5f));
        rightArm = Mathf.MoveTowards(rightArm, fight ? 1f : crouched ? 0.25f : pace < 0.15f ? 1f : pace < 2f ? 0.70f : 0.45f, dt * (fight ? 9f : 3f));

        float drawTurn = 0f, drawBend = 0f, s = Mathf.Sin(Mathf.Clamp01(modeTime / 0.72f) * Mathf.PI) * (mode == Mode.Stagger ? 1f : 0f), w = Mathf.SmoothStep(0f, 1f, trunk) * on;
        reel = mode == Mode.Stagger ? 1f : Mathf.MoveTowards(reel, 0f, dt * 5f);
        if (deed != Deed.None) { float u = Draught, k = Ease(0.02f, 0.28f, u) * (1f - Ease(0.60f, 0.92f, u)); drawTurn = -40f * k; drawBend = 9f * k; }
        Quaternion face = transform.rotation, un = Quaternion.Inverse(face);
        if (w > 0f)
        {
            hips.position += face * (nowHips * w); hips.rotation = Quaternion.Slerp(hips.rotation, face * now[0], w);
            for (int i = 1; i < 6; i++) if (joints[i] != null) joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation, now[i], w);
        }
        float yaw = drawTurn + reelTo.x * 22f * s, pitch = drawBend + reelTo.z * 16f * s - 55f * recoil * parry, roll = -reelTo.x * 18f * s;
        if (s > 0f) hips.position += Vector3.down * (0.05f * s);
        if (yaw != 0f || pitch != 0f || roll != 0f)
        {
            Turn(hips, face, un, yaw * 0.35f, 0f, 0f); Turn(spine, face, un, yaw * 0.28f, pitch * 0.45f, roll * 0.5f); Turn(chest, face, un, yaw * 0.37f, pitch * 0.55f, roll * 0.5f);
            Turn(neck, face, un, -yaw * 0.45f, -pitch * 0.35f, -roll * 0.4f); Turn(head, face, un, -yaw * 0.45f, -pitch * 0.35f, -roll * 0.4f);
        }
        if (footing > 0f) Footwork(dt);
    }

    private static void Blend(Quaternion[] a, Quaternion[] b, float w) { for (int i = 0; i < a.Length; i++) a[i] = Quaternion.Slerp(a[i], b[i], w); }

    /// <summary>Shoulder, upper arm, forearm and hand of one side take the pose of the recorded move.</summary>
    private void Take(int first, float w) { if (w > 0f) for (int i = first; i < first + 4; i++) if (joints[i] != null) joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation, now[i], w); }

    private static void Turn(Transform t, Quaternion face, Quaternion un, float yaw, float pitch, float roll) { t.rotation = face * Quaternion.Euler(pitch, yaw, roll) * un * t.rotation; }

    private void Footwork(float dt)
    {
        float w = Mathf.SmoothStep(0f, 1f, footing);
        Vector3 p = transform.position, v = Flat(controller.velocity), foot = new Vector3(p.x, p.y + rockLevel, p.z), ahead = transform.forward + Vector3.up * Rise(rockNormal, transform.forward), right = transform.right + Vector3.up * Rise(rockNormal, transform.right);
        float rise = Rise(rockNormal, v), along = Mathf.Sqrt(v.sqrMagnitude + rise * rise), stridden = 0f;
        Vector3 travel = v + Vector3.up * rise;
        if ((mode == Mode.Guard || mode == Mode.Stagger) && along > 0.12f)
        {
            float length = mode == Mode.Stagger ? 0.55f : Mathf.Lerp(0.36f, 0.62f, along / 0.95f), cycle = length / along;
            stridden = length; still = 0f;
            int was = Mathf.FloorToInt(gait * 2f); gait += dt / cycle; int now = Mathf.FloorToInt(gait * 2f);
            if (now != was) Raise(holds[2 + (now & 1)], Mathf.Clamp(cycle * 0.42f, 0.16f, 0.34f), 0.045f);
        }
        else { still += dt; gait = Mathf.Ceil(gait * 2f - 0.02f) * 0.5f - 0.001f; }
        int worst = -1; float most = 1f, left = mode == Mode.Strike ? cutDistance * (1f - Glide(Mathf.InverseLerp(StrideFrom[combo], StrideTo[combo], cutTime))) : 0f; // way the body still has to go in this cut
        for (int i = 0; i < 2; i++)
        {
            float sg = i == 0 ? -1f : 1f; bool lead = (i == 1) == leadRight; Grasp h = holds[2 + i];
            Vector3 rest = foot + right * (sg * (lead ? 0.095f : 0.120f)) + ahead * ((lead ? 0.52f : -0.48f) * stanceLength + left);
            if (mode == Mode.Strike && !lead && Vector3.Dot(h.At - p, transform.forward) < -0.62f) Raise(h, 0.20f, 0.05f); // the leg is no longer
            Quaternion turn = transform.rotation * Quaternion.Euler(0f, sg * (lead ? 6f : 32f), 0f);
            Shift(h, rest, turn, mode == Mode.Strike ? Vector3.zero : travel, stridden, dt);
            float far = Vector3.Distance(h.At, rest) / (mode == Mode.Strike ? 0.16f : 0.08f) + Quaternion.Angle(h.Turn, turn) / 45f;
            if (!h.Moving && far > most) { most = far; worst = 2 + i; }
            Leg l = legs[i];
            float raise = Mathf.Max(0f, h.Now.y - (Touch(h.Now, RockHeight(h.Now), out RaycastHit under) ? under.point.y : h.Now.y));
            Quaternion yaw = Quaternion.Euler(0f, Mathf.DeltaAngle(transform.eulerAngles.y, h.NowTurn.eulerAngles.y), 0f);
            l.At = Vector3.Lerp(l.At, new Vector3(h.Now.x, p.y + SoleHeight + raise, h.Now.z), w);
            l.Turn = Quaternion.Slerp(Quaternion.identity, yaw, w) * l.Turn; l.ToeTurn = Quaternion.Slerp(Quaternion.identity, yaw, w) * l.ToeTurn; l.Ahead = yaw * l.Ahead;
            l.Hip.rotation = Quaternion.AngleAxis(sg * (lead ? 6f : 14f) * w, Vector3.up) * l.Hip.rotation;
        }
        if (stridden <= 0f && worst > 0 && !holds[2].Moving && !holds[3].Moving && (mode != Mode.Strike ? still > 0.08f : cutTime > StrideTo[combo])) Raise(holds[worst], 0.24f, 0.04f);
    }

    /// <summary>Progress of drawing; sheathing is the same move backwards, a little slower.</summary>
    private float Draught { get { return deed == Deed.Draw ? Mathf.Clamp01(deedTime / DrawLength) : deed == Deed.Stow ? 1f - Mathf.Clamp01(deedTime / StowLength) : inHand ? 1f : 0f; } }

    // ---- hands and blade ------------------------------------------------------------------------------------------------
    /// <summary>Arms, fingers, sword and scabbard. Runs after hips and legs are in place.</summary>
    private void SwordArms(float dt)
    {
        if (sword == null) return;
        bool free = mode != Mode.Roll && !Busy && mode != Mode.Scramble && !Handing && !hoodBusy && item == null;
        float u = Draught;
        armed = Mathf.MoveTowards(armed, free && (inHand || deed != Deed.None) ? 1f : 0f, dt * (free ? 7f : 12f));
        float tilt = deed == Deed.None ? 0f : Ease(0.03f, 0.27f, u) * (1f - Ease(0.66f, 0.92f, u));

        // the scabbard is tipped forward to meet the hand
        Quaternion tip = Quaternion.Inverse(hips.rotation) * Quaternion.AngleAxis(SheathTilt * tilt, transform.right) * hips.rotation;
        scabbard.localRotation = tip * scabbardTurn; scabbard.localPosition = mouthAt + tip * (scabbardAt - mouthAt);
        Vector3 slot = hips.TransformPoint(mouthAt + tip * (sheathedAt - mouthAt)); Quaternion slotTurn = hips.rotation * tip * sheathedTurn;
        if (armed <= 0f) { sword.SetPositionAndRotation(slot, slotTurn); aided = Mathf.MoveTowards(aided, 0f, dt * 6f); return; }

        Quaternion face = transform.rotation; Vector3 origin = transform.position;
        float weight = Mathf.SmoothStep(0f, 1f, armed), roll = 0f, out01 = deed == Deed.None ? 1f : Ease(0.60f, 0.98f, u), holdSheath = deed == Deed.None ? 0f : Ease(0.02f, 0.22f, u) * (1f - Ease(0.70f, 0.94f, u));
        Take(6, weight * Mathf.SmoothStep(0f, 1f, leftArm)); Take(10, weight * Mathf.SmoothStep(0f, 1f, rightArm) * out01);

        Leg r = arms[1]; Vector3 f = fingersTo[1], palm = palmTo[1], thumbSide = Vector3.Cross(palm, f).normalized, localTip = thumbSide * Mathf.Cos(GripSlant * Mathf.Deg2Rad) + f * Mathf.Sin(GripSlant * Mathf.Deg2Rad), localEdge = f * Mathf.Cos(GripSlant * Mathf.Deg2Rad) - thumbSide * Mathf.Sin(GripSlant * Mathf.Deg2Rad);
        Quaternion inGrip = Quaternion.LookRotation(localEdge, localTip); Vector3 grip = f * GripAhead + palm * GripDeep;

        Straighten(arms[0], fingersTo[0], weight * leftArm); Straighten(r, f, weight * rightArm * out01);

        // drawing and sheathing: the right hand goes to the hilt and along the scabbard
        if (deed != Deed.None)
        {
            Quaternion swordTurn = r.Foot.rotation * inGrip, freeTurn = r.Foot.rotation; Vector3 hand = r.Foot.position + r.Foot.rotation * grip, freeAt = r.Foot.position;
            Vector3 axis = slotTurn * Vector3.up, on = slot - axis * (Ease(0.30f, 0.68f, u) * SheathDepth), over = origin + face * V(0.10f, 1.36f, 0.44f); float arc = Mathf.Sin(out01 * Mathf.PI), w = weight * (deed == Deed.Draw ? Ease(0f, 0.28f, u) : Ease(0.02f, 0.26f, u));
            hand = Vector3.Lerp(on, hand, out01) + (over - Vector3.Lerp(on, hand, 0.5f)) * (arc * 0.45f);
            Quaternion q = Quaternion.Slerp(slotTurn, swordTurn, out01);
            roll = 60f * (1f - Ease(0.50f, 0.90f, u));
            Quaternion turnHand = Quaternion.AngleAxis(roll, q * Vector3.up) * q * Quaternion.Inverse(inGrip);
            Vector3 local = Quaternion.Inverse(face) * (hand - origin), pole = Vector3.Lerp(V(0.55f, -0.85f, -0.25f), V(0.95f, -0.10f, 0.15f), Mathf.InverseLerp(1.22f, 1.60f, local.y)) + V(0f, 0f, 0.75f) * Mathf.InverseLerp(0.05f, -0.25f, local.x);
            Elbow(r, Vector3.Lerp(freeAt, hand - turnHand * grip, w), face * pole, w * (1f - out01));
            Wrist(r, Quaternion.Slerp(freeTurn, turnHand, w));
        }
        // the raised sword gives way a little when it is hit
        if (parry > 0f) { r.Hip.rotation = Quaternion.AngleAxis(-GuardRaise * parry * weight, transform.right) * r.Hip.rotation; r.Knee.rotation = Quaternion.AngleAxis(-230f * recoil * parry * weight, transform.right) * r.Knee.rotation; }
        Close(1, deed == Deed.None ? weight : Ease(0.16f, 0.30f, u));

        // meanwhile the left hand steadies the scabbard
        aided = Mathf.MoveTowards(aided, free && deed != Deed.None ? 1f : 0f, dt * 7f);
        if (holdSheath > 0f && aided > 0f)
        {
            float g = Mathf.SmoothStep(0f, 1f, aided) * holdSheath; Leg a = arms[0]; Quaternion was = a.Foot.rotation;
            Vector3 atMouth = hips.TransformPoint(mouthAt) - transform.right * 0.030f + Vector3.down * 0.045f, along = V(0.35f, -0.35f, 0.85f).normalized, inner = Vector3.ProjectOnPlane(V(1f, 0f, -0.35f), along).normalized;
            Quaternion open = face * Quaternion.LookRotation(along, -inner) * Quaternion.Inverse(Quaternion.LookRotation(fingersTo[0], -palmTo[0]));
            Elbow(a, Vector3.Lerp(a.Foot.position, atMouth - open * fingersTo[0] * PalmAhead - open * palmTo[0] * PalmThick * 0.6f, g), face * V(-0.60f, -0.80f, -0.20f), g);
            Wrist(a, Quaternion.Slerp(was, open, g));
        }

        if (inHand && deed == Deed.None) { Clear(r, grip, inGrip, 0.7f); Clear(r, grip, inGrip, 0f); }

        // the sword sits firmly in the fist
        Quaternion held = r.Foot.rotation * inGrip * Quaternion.Inverse(Quaternion.AngleAxis(roll, Vector3.up)); Vector3 heldAt = r.Foot.position + r.Foot.rotation * grip;
        if (!inHand) { sword.SetPositionAndRotation(slot, slotTurn); return; }
        float into = deed == Deed.None ? 0f : 1f - Ease(0.34f, 0.66f, u); // as long as it is in the scabbard it follows that
        Vector3 slide = slot - (slotTurn * Vector3.up) * Mathf.Clamp(Vector3.Dot(slot - heldAt, slotTurn * Vector3.up), 0f, 0.7f);
        sword.SetPositionAndRotation(Vector3.Lerp(heldAt, slide, into), Quaternion.Slerp(held, slotTurn, into));
        Bite();
    }

    /// <summary>A wrist bends only so far; beyond that it gives way less and less.</summary>
    private static void Straighten(Leg a, Vector3 fingers, float w)
    {
        Vector3 along = a.Foot.position - a.Knee.position, f = a.Foot.rotation * fingers; float bend = Vector3.Angle(along, f);
        if (bend > 24f && w > 0f) a.Foot.rotation = Quaternion.AngleAxis((bend - 24f) * 0.65f * w, Vector3.Cross(f, along)) * a.Foot.rotation;
    }

    /// <summary>The point of the sword stays above the ground: first the forearm lifts it, then the wrist.</summary>
    private static void Clear(Leg r, Vector3 grip, Quaternion inGrip, float forearm)
    {
        Vector3 hand = r.Foot.position + r.Foot.rotation * grip, blade = r.Foot.rotation * inGrip * Vector3.up * 0.72f, tip = hand + blade;
        if (!Physics.Raycast(new Vector3(tip.x, hand.y + 0.12f, tip.z), Vector3.down, out RaycastHit hit, 2f, Solid, QueryTriggerInteraction.Ignore)) return;
        float lack = hit.point.y + 0.05f - tip.y; if (lack <= 0f) return;
        Vector3 flat = Flat(blade); if (flat.sqrMagnitude < 1e-4f) flat = r.Foot.forward * 0.1f;
        float down = Mathf.Clamp((blade.y + lack) / 0.72f, -0.95f, 0.95f); Quaternion lift = Quaternion.FromToRotation(blade, flat.normalized * Mathf.Sqrt(1f - down * down) + Vector3.up * down);
        if (forearm > 0f) r.Knee.rotation = Quaternion.Slerp(Quaternion.identity, lift, forearm) * r.Knee.rotation; else r.Foot.rotation = lift * r.Foot.rotation;
    }

    /// <summary>Two-bone reach with a say in where the elbow goes.</summary>
    private static void Elbow(Leg a, Vector3 goal, Vector3 pole, float w)
    {
        if (w <= 0f) return;
        Vector3 s = a.Hip.position, e = a.Knee.position, h = a.Foot.position, to = goal - s;
        float u = (e - s).magnitude, l = (h - e).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(u - l) + 0.03f, (u + l) * 0.997f);
        to.Normalize();
        Vector3 own = Vector3.ProjectOnPlane(e - s, to).normalized, side = Vector3.Slerp(own, Vector3.ProjectOnPlane(pole, to).normalized, w).normalized;
        float c = Mathf.Clamp((u * u + d * d - l * l) / (2f * u * d), -1f, 1f);
        Vector3 elbow = s + to * (u * c) + side * (u * Mathf.Sqrt(1f - c * c));
        a.Hip.rotation = Quaternion.FromToRotation(e - s, elbow - s) * a.Hip.rotation;
        e = a.Knee.position;
        a.Knee.rotation = Quaternion.FromToRotation(a.Foot.position - e, s + to * d - e) * a.Knee.rotation;
    }

    /// <summary>Turns the hand; half of the twist goes into the forearm, as in a real arm.</summary>
    private static void Wrist(Leg a, Quaternion want)
    {
        Vector3 d = (a.Foot.position - a.Knee.position).normalized; Quaternion q = want * Quaternion.Inverse(a.Foot.rotation);
        float twist = 2f * Mathf.Atan2(q.x * d.x + q.y * d.y + q.z * d.z, q.w) * Mathf.Rad2Deg; twist = Mathf.DeltaAngle(0f, twist);
        a.Knee.rotation = Quaternion.AngleAxis(twist * 0.5f, d) * a.Knee.rotation;
        a.Foot.rotation = want;
    }

    /// <summary>Closes the fist round the grip.</summary>
    private void Close(int i, float w)
    {
        if (w <= 0f) return;
        Quaternion h = arms[i].Foot.rotation; Vector3 f = h * fingersTo[i], p = h * palmTo[i], side = Vector3.Cross(p, f).normalized * (i == 1 ? 1f : -1f);
        for (int k = 0; k < 4; k++)
        {
            Transform[] c = fingers[i, k]; if (c.Length == 0) continue;
            for (int j = 0; j < 2; j++)
            {
                float a = (j == 0 ? 58f : 142f) * Mathf.Deg2Rad; Vector3 to = f * Mathf.Cos(a) + p * Mathf.Sin(a);
                c[j].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c[j + 1].position - c[j].position, to), w) * c[j].rotation;
            }
            c[2].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(38f, Vector3.Cross(f, p)), w) * c[2].rotation;
        }
        if (i != 1 || thumb.Length == 0) return;
        Vector3 t1 = (f * 0.80f + p * 0.62f + side * 0.15f).normalized, t2 = (f * 0.30f + p * 0.62f - side * 0.55f).normalized;
        thumb[1].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(thumb[2].position - thumb[1].position, t1), w) * thumb[1].rotation;
        thumb[2].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(t1, t2), w * 0.8f) * thumb[2].rotation;
    }

    /// <summary>What does the edge meet on its way?</summary>
    private void Bite()
    {
        bool live = mode == Mode.Strike && cutTime > CutFrom[combo] && cutTime < CutTo[combo];
        if (trail != null) trail.On = live;
        if (!live) { edgeKnown = false; return; }
        for (int i = 0; i < 5; i++)
        {
            Vector3 at = sword.position + sword.up * Mathf.Lerp(0.16f, 0.69f, i / 4f), was = edgeWas[i]; edgeWas[i] = at;
            if (!edgeKnown || (at - was).sqrMagnitude < 1e-6f) continue;
            if (!Physics.Linecast(was, at, out RaycastHit hit, Solid, QueryTriggerInteraction.Collide)) continue;
            TrainingDummy d = hit.collider.GetComponentInParent<TrainingDummy>();
            if (d != null) { if (struckFoe == d) continue; struckFoe = d; d.Hit(hit.point, (at - was).normalized, combo == 2 ? 1.25f : 1f); hold = combo == 2 ? 0.085f : 0.055f; if (view != null) view.Kick(combo == 2 ? 0.9f : 0.5f); }
            else if (!struckWorld && !hit.collider.isTrigger) { struckWorld = true; Dust(hit.point, 5, 0.8f); if (view != null) view.Kick(0.35f); }
        }
        edgeKnown = true;
    }
}
