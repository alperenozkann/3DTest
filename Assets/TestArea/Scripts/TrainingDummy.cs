using System.Collections.Generic;
using UnityEngine;

/// <summary>A quintain: a straw figure on a turning post. Hit it and it swings round, and its long arm comes back at whoever stands there.</summary>
public class TrainingDummy : MonoBehaviour
{
    [Tooltip("The part that turns; the long arm is its red axis.")]
    [SerializeField] private Transform figure;
    [SerializeField] private ParticleSystem straw;
    [Tooltip("Reach of the long arm from the post, and its height.")]
    [SerializeField] private float armReach = 1.02f;
    [SerializeField] private float armHeight = 1.36f;
    [SerializeField] private float friction = 0.34f;

    private static readonly List<TrainingDummy> all = new List<TrainingDummy>();
    private float speed, rock, rockSpeed, rest;
    private Vector3 rockAxis = Vector3.right;
    private ScoutPlayer player;

    /// <summary>Turning speed, degrees per second.</summary>
    public float Speed { get { return speed; } }

    private void OnEnable() { all.Add(this); }
    private void OnDisable() { all.Remove(this); }
    private void Start() { player = FindFirstObjectByType<ScoutPlayer>(); }

    public static TrainingDummy Nearest(Vector3 from, Vector3 towards, float range, float angle)
    {
        TrainingDummy best = null;
        foreach (TrainingDummy d in all)
        {
            Vector3 to = d.transform.position - from; if (Mathf.Abs(to.y) > 1f) continue; to.y = 0f;
            if (to.magnitude > range || Vector3.Angle(towards, to) > angle) continue;
            range = to.magnitude; best = d;
        }
        return best;
    }

    public void Hit(Vector3 point, Vector3 along, float force)
    {
        Vector3 off = point - transform.position; off.y = 0f;
        float push = off.x * along.z - off.z * along.x, sign = Mathf.Abs(push) > 0.02f ? -Mathf.Sign(push) : 1f;
        speed = Mathf.Clamp(speed * 0.25f + sign * 385f * force * Mathf.Lerp(0.75f, 1.15f, Mathf.Clamp01(Mathf.Abs(push) * 5f)), -560f, 560f);
        rockAxis = Vector3.Cross(Vector3.up, new Vector3(along.x, 0f, along.z)).normalized; rockSpeed += 42f * force; rest = 0.10f;
        if (straw == null) return;
        straw.transform.SetPositionAndRotation(point, Quaternion.LookRotation(along + Vector3.up * 0.5f));
        straw.Emit(Mathf.RoundToInt(16 * force));
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f), before = figure.eulerAngles.y;
        rest -= dt;
        speed = Mathf.MoveTowards(speed * Mathf.Exp(-friction * dt), 0f, 24f * dt);
        rockSpeed += (-170f * rock - 5.5f * rockSpeed) * dt; rock += rockSpeed * dt;
        figure.rotation = Quaternion.AngleAxis(rock, rockAxis) * Quaternion.Euler(0f, before + speed * dt, 0f);
        if (player == null) return;
        Vector3 to = player.transform.position - transform.position; float up = to.y; to.y = 0f;
        if (Mathf.Abs(speed) < 95f || rest > 0f) { GiveWay(to, up, dt); return; }

        // does the long arm sweep over her?
        if (to.magnitude > armReach + 0.24f || to.magnitude < 0.3f || up > armHeight || up < armHeight - 1.75f) return;
        float at = Mathf.DeltaAngle(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - 90f, before), step = speed * dt, wide = Mathf.Asin(Mathf.Min(0.9f, (player.Parrying ? 0.40f : 0.22f) / to.magnitude)) * Mathf.Rad2Deg; // the raised sword stops it sooner than her shoulder
        bool meets = step > 0f ? at <= -wide + step && at > -wide - 14f + step * 0f : at >= wide + step && at < wide + 14f;
        if (!meets) return;
        Vector3 sweep = Vector3.Cross(Vector3.up, to.normalized) * Mathf.Sign(speed);
        float power = Mathf.Clamp01(Mathf.Abs(speed) / 330f);
        bool parried = player.Struck(sweep * (1.5f * power) + to.normalized * (0.9f * power), transform.position + to * 0.8f + sweep * -0.3f);
        if (straw != null) { straw.transform.SetPositionAndRotation(transform.position + to.normalized * 0.95f + Vector3.up * armHeight, Quaternion.LookRotation(Vector3.up - sweep * 0.5f)); straw.Emit(parried ? 12 : 6); }
        speed *= parried ? -0.38f : 0.22f; rest = 0.35f; rockSpeed += 14f;
    }

    /// <summary>Hardly turning any more, it lets itself be pushed aside instead of sticking in her.</summary>
    private void GiveWay(Vector3 to, float up, float dt)
    {
        float d = to.magnitude; if (d > armReach + 0.20f || d < 0.2f || up > armHeight || up < armHeight - 1.75f) return;
        float at = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - 90f, wide = Mathf.Asin(Mathf.Min(0.95f, 0.34f / d)) * Mathf.Rad2Deg;
        for (int i = 0; i < 2; i++)
        {
            if (i == 1 && d > 0.98f) break; // the shield arm is shorter
            float off = Mathf.DeltaAngle(at + 180f * i, figure.eulerAngles.y); if (Mathf.Abs(off) > wide) continue;
            figure.rotation = Quaternion.Euler(0f, Mathf.Sign(off) * Mathf.Min(wide - Mathf.Abs(off), 150f * dt), 0f) * figure.rotation; speed *= Mathf.Exp(-6f * dt);
        }
    }
}
