using UnityEngine;

/// <summary>Root travel of the moves whose clips are baked in place, shared by the clip baker and the player.</summary>
public class ScoutMoveSet : ScriptableObject
{
    public const float RollLength = 0.98f, CatchLength = 0.46f, SwingLength = 0.95f, ShimmyLength = 0.72f, ShimmyStep = 0.28f, ClimbLength = 1.65f;

    /// <summary>Picking something up: length, normalised moment of the grip, distance to stand from it. Throwing it into the fire: length and moment of letting go.</summary>
    public const float LiftLength = 1.35f, LiftGrab = 0.44f, LiftReach = 0.50f, FeedLength = 1.15f, FeedRelease = 0.47f;

    /// <summary>The same from the ground, squatting; putting down is this backwards.</summary>
    public const float LowLength = 1.60f, LowerLength = 1.40f, LowGrab = 0.46f, LowReach = 0.50f, LowHeight = 0.135f;

    /// <summary>About-face at a run: length and the normalised moment from which the run simply goes on.</summary>
    public const float PivotLength = 0.56f, PivotExit = 0.86f;

    /// <summary>How much of the turn is done (0..1).</summary>
    public static float PivotTurn(float u) { return Ease(0.14f, 0.74f, u); }

    /// <summary>Speed along the old direction for a run of 4 m/s; negative once the way back has begun.</summary>
    public static float PivotSpeed(float u) { return u < 0.38f ? 4f * Mathf.Pow(1f - u / 0.38f, 1.3f) : -3.3f * Ease(0.38f, 1.02f, u); }

    /// <summary>Landing out of a long leap and running on: length and the normalised moment from which the run takes over.</summary>
    public const float SaveLength = 0.66f, SaveExit = 0.82f;

    /// <summary>Speed while the landing is caught, for a leap of 4.6 m/s.</summary>
    public static float SaveSpeed(float u) { return Mathf.Lerp(Mathf.Lerp(4.6f, 2.5f, Ease(0f, 0.42f, u)), 3.5f, Ease(0.40f, 1f, u)); }

    private static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * x * (x * (x * 6f - 15f) + 10f); }

    /// <summary>In a hang: height of the edge above the root, distance from the root to the wall, and how far behind the edge a climb ends.</summary>
    public const float LedgeHeight = 1.90f, WallGap = 0.36f, ClimbDepth = 0.26f;

    [Tooltip("Metres forward over normalised time.")] public AnimationCurve RollForward = new AnimationCurve();
    [Tooltip("Metres up over normalised time, from hanging to standing on the edge.")] public AnimationCurve ClimbUp = new AnimationCurve();
    [Tooltip("Metres forward over normalised time, from hanging to standing on the edge.")] public AnimationCurve ClimbForward = new AnimationCurve();

    [Tooltip("Height and distance of the load in front of the root while it is lifted, over normalised time.")] public AnimationCurve LiftUp = new AnimationCurve(), LiftForward = new AnimationCurve(), LowUp = new AnimationCurve(), LowForward = new AnimationCurve();

    /// <summary>Normalised time at which the climb has risen by the given height.</summary>
    public float ClimbTime(float metres)
    {
        float a = 0f, b = 1f;
        for (int i = 0; i < 18; i++) { float m = (a + b) * 0.5f; if (ClimbUp.Evaluate(m) < metres) a = m; else b = m; }
        return a;
    }
}
