using System;
using UnityEngine;

/// <summary>Keeps the braid lying on collar and chest. Only its end and the loose locks beside the face give a little, never more than a few centimetres.</summary>
[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public class ScoutBraid : MonoBehaviour
{
    [Serializable]
    public class Chain
    {
        [Tooltip("From the root to the free end; the last one only marks the tip.")] public Transform[] Bones;
        [Tooltip("Place in the space of the character, in the bind pose.")] public Vector3[] Rest;
        [Tooltip("0 goes with the head, 1 with the chest.")] public float[] OnChest;
        [Tooltip("How far it may stray from its place, in metres. 0 = fixed.")] public float[] Give;
        [Tooltip("Away from the body; it never moves the other way. Zero: free in all directions.")] public Vector3 Out;
        [NonSerialized] public Vector3[] P, V, Was;
    }

    [SerializeField] private Transform head;
    [SerializeField] private Transform chest;
    [SerializeField] private Vector3 headAt, chestAt;
    [SerializeField] private Quaternion headTurn = Quaternion.identity, chestTurn = Quaternion.identity;
    [SerializeField] private Chain[] chains = new Chain[0];
    [Tooltip("Liveliness of the loose ends. 0 = everything stays fixed.")]
    [SerializeField, Range(0f, 1.5f)] private float sway = 1f;
    [SerializeField] private float stiffness = 190f, damping = 8f;

    private Vector3 lastRoot;
    private bool fresh = true;

    private void Awake()
    {
        foreach (Chain c in chains) { int n = c.Bones.Length; c.P = new Vector3[n]; c.V = new Vector3[n]; c.Was = new Vector3[n]; }
    }

    private void OnEnable() { fresh = true; }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || head == null || chest == null) return;
        if ((transform.position - lastRoot).sqrMagnitude > 1f) fresh = true;
        lastRoot = transform.position;

        Quaternion hq = head.rotation * headTurn, cq = chest.rotation * chestTurn;
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 200f), 2, 10);
        float h = dt / steps;
        foreach (Chain c in chains)
        {
            for (int i = 0; i < c.P.Length; i++)
            {
                Quaternion q = Quaternion.Slerp(hq, cq, c.OnChest[i]);
                Vector3 to = Vector3.Lerp(head.position + hq * (c.Rest[i] - headAt), chest.position + cq * (c.Rest[i] - chestAt), c.OnChest[i]);
                float give = c.Give[i] * sway;
                if (fresh || give <= 0f) { c.P[i] = to; c.V[i] = Vector3.zero; c.Was[i] = to; continue; }

                Vector3 from = c.Was[i], carried = (to - from) / dt, tilt = (Vector3.down - q * Vector3.down) * 6f, side = q * c.Out;
                for (int s = 1; s <= steps; s++)
                {
                    Vector3 place = Vector3.Lerp(from, to, (float)s / steps), d = c.P[i] - place;
                    c.V[i] += (d * -stiffness - (c.V[i] - carried) * damping + tilt) * h;
                    d = c.P[i] + c.V[i] * h - place;
                    float away = Vector3.Dot(d, side);
                    if (away < 0f) d -= side * away;
                    d = Vector3.ClampMagnitude(d, give);
                    c.V[i] = carried + Vector3.ClampMagnitude((place + d - c.P[i]) / h - carried, 2.5f);
                    c.P[i] = place + d;
                }
                c.Was[i] = to;
            }
            Pose(c, hq, cq);
        }
        fresh = false;
    }

    /// <summary>Every bone points at the next one and keeps the twist of head and chest.</summary>
    private static void Pose(Chain c, Quaternion hq, Quaternion cq)
    {
        for (int i = 0; i < c.P.Length; i++)
        {
            int a = Mathf.Min(i, c.P.Length - 2);
            Quaternion q = Quaternion.Slerp(hq, cq, c.OnChest[i]);
            c.Bones[i].SetPositionAndRotation(c.P[i], Quaternion.FromToRotation(q * (c.Rest[a + 1] - c.Rest[a]), c.P[a + 1] - c.P[a]) * q);
        }
    }
}
