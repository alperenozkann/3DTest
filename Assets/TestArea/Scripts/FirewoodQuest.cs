using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>A small errand: fetch the firewood from the bench by the camp fire and throw it on the dying fire in the cottage. On the way it can be put down and picked up again anywhere.</summary>
public class FirewoodQuest : MonoBehaviour
{
    private enum Step { Fetch, Deliver, Done }

    [SerializeField] private ScoutPlayer player;
    [Tooltip("Length along the red axis.")]
    [SerializeField] private Transform bundle;
    [Tooltip("Where the wood ends up; the blue axis points out of the fireplace.")]
    [SerializeField] private Transform hearth;
    [SerializeField] private float throwDistance = 1.04f;
    [SerializeField] private float reach = 1.6f;

    [Header("Fire")]
    [SerializeField] private Flicker fireLight;
    [SerializeField] private Flicker glow;
    [SerializeField] private ParticleSystem flames;
    [SerializeField] private ParticleSystem embers;
    [SerializeField] private ParticleSystem smoke;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), EmissionColor = Shader.PropertyToID("_EmissionColor"), EmberCut = Shader.PropertyToID("_EmberCut");
    private static readonly Color Gold = new Color(0.95f, 0.78f, 0.42f), Green = new Color(0.62f, 0.86f, 0.52f);

    private Step step;
    private bool held, heldDrop, onGround;
    private float doneTime, shown, near, calm = 1f, loaded, noRoom = -9f;
    private float flameRate, emberRate, smokeRate;
    private Vector3 flamesAt;
    private ParticleSystem.MinMaxCurve flameSize;
    private Renderer[] wood;
    private MaterialPropertyBlock block;
    private BoxCollider solid;

    private void Start()
    {
        flameRate = flames.emission.rateOverTime.constant;
        emberRate = embers.emission.rateOverTime.constant;
        smokeRate = smoke.emission.rateOverTime.constant;
        flameSize = flames.main.startSize;
        flamesAt = flames.transform.position;
        SetFire(0f);
        wood = bundle.GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        foreach (Renderer r in wood) r.renderingLayerMask |= 4u; // the character's own soft light
        solid = bundle.gameObject.AddComponent<BoxCollider>(); // fits itself to the mesh
    }

    private void Update()
    {
        solid.enabled = step == Step.Fetch && !player.Handling;
        shown = Mathf.MoveTowards(shown, step == Step.Done && Time.time > doneTime + 7f ? 0f : 1f, Time.deltaTime * 1.2f);
        calm = Mathf.MoveTowards(calm, player.Handling ? 0f : 1f, Time.deltaTime * 6f);
        if (step == Step.Deliver && !player.Carrying && player.CanAct) return;

        bool close = InReach(out Vector3 stand, out float yaw);
        near = Mathf.MoveTowards(near, close ? 1f : 0f, Time.deltaTime * 6f);
        Keyboard keys = Keyboard.current;
        bool down = keys != null && keys.eKey.isPressed, pressed = down && !held, downG = keys != null && keys.gKey.isPressed, drop = downG && !heldDrop;
        held = down; heldDrop = downG;
        loaded = Mathf.MoveTowards(loaded, step == Step.Deliver && player.Carrying && !player.Handling ? 1f : 0f, Time.deltaTime * 4f);
        if (drop && player.Carrying && player.CanAct && !player.PutDown(() => { step = Step.Fetch; onGround = true; })) noRoom = Time.time;
        if (!pressed || !close || player.Handling) return;
        if (step == Step.Fetch) { player.PickUp(bundle, stand, yaw, onGround); StartCoroutine(AwaitLoad()); }
        else player.ThrowInto(stand, yaw, hearth.position, WoodLanded);
    }

    private IEnumerator AwaitLoad()
    {
        while (!player.Carrying) { if (player.CanAct) yield break; yield return null; }
        if (step != Step.Fetch) yield break;
        step = Step.Deliver;
        onGround = false;
    }

    /// <summary>Is the player close enough, and where would she stand?</summary>
    private bool InReach(out Vector3 stand, out float yaw)
    {
        stand = Vector3.zero; yaw = 0f;
        if (step == Step.Done || !player.CanAct) return false;
        Vector3 here = player.transform.position, from = step == Step.Fetch ? bundle.position : hearth.position, side = step == Step.Fetch ? bundle.forward : hearth.forward;
        side = Vector3.ProjectOnPlane(side, Vector3.up).normalized;
        if (step == Step.Fetch && Vector3.Dot(here - from, side) < 0f) side = -side;
        float off = step == Step.Deliver ? throwDistance : onGround ? ScoutMoveSet.LowReach : ScoutMoveSet.LiftReach;
        stand = from + side * off;
        if (onGround && !player.CanStand(stand)) { side = -side; stand = from + side * off; }
        stand.y = here.y;
        yaw = Quaternion.LookRotation(-side).eulerAngles.y;
        return Mathf.Abs(from.y - here.y) < 1.3f && (stand - here).magnitude < reach;
    }

    private void WoodLanded()
    {
        step = Step.Done;
        doneTime = Time.time;
        embers.Emit(45);
        foreach (Renderer r in wood) r.renderingLayerMask = 2u | 8u; // from now on lit like the hearth
        StartCoroutine(Blaze());
    }

    /// <summary>The fire catches, flares up and settles at its full size.</summary>
    private IEnumerator Blaze()
    {
        for (float t = 0f; t < 3.6f; t += Time.deltaTime)
        {
            SetFire(t < 1.3f ? Mathf.SmoothStep(0f, 1.45f, t / 1.3f) : Mathf.SmoothStep(1.45f, 1f, (t - 1.3f) / 2.3f));
            if (t < 1.2f && Random.value < Time.deltaTime * 14f) embers.Emit(3);
            flames.transform.position = flamesAt + Vector3.up * (0.09f * Mathf.SmoothStep(0f, 1f, t / 1.5f));
            Char(t / 9f);
            yield return null;
        }
        SetFire(1f);
        for (float t = 3.6f; t < 9f; t += Time.deltaTime) { Char(t / 9f); yield return null; }
        Char(1f);
    }

    private void SetFire(float k)
    {
        fireLight.Strength = glow.Strength = Mathf.LerpUnclamped(0.20f, 1f, k);
        Rate(flames, flameRate * Mathf.LerpUnclamped(0.28f, 1f, k));
        Rate(embers, emberRate * Mathf.LerpUnclamped(0.15f, 1f, k));
        Rate(smoke, smokeRate * Mathf.LerpUnclamped(0.35f, 1f, k));
        float size = Mathf.LerpUnclamped(0.48f, 1f, k);
        ParticleSystem.MainModule main = flames.main;
        main.startSize = new ParticleSystem.MinMaxCurve(flameSize.constantMin * size, flameSize.constantMax * size);
    }

    /// <summary>The wood turns black in the fire and glows in its cracks.</summary>
    private void Char(float k)
    {
        float v = Mathf.Lerp(1f, 0.16f, k);
        foreach (Renderer r in wood)
        {
            Material[] parts = r.sharedMaterials;
            for (int i = 0; i < parts.Length; i++)
            {
                Color c = parts[i].GetColor(BaseColor);
                block.SetColor(BaseColor, new Color(c.r * v, c.g * v * 0.94f, c.b * v * 0.88f));
                block.SetColor(EmissionColor, new Color(7f, 1.3f, 0.10f) * Mathf.Clamp01(k * 1.4f - 0.2f));
                block.SetFloat(EmberCut, 0.08f);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    private static void Rate(ParticleSystem p, float rate) { ParticleSystem.EmissionModule e = p.emission; e.rateOverTime = rate; }

    // ---- on screen ----------------------------------------------------------------------------------------------------
    private float unit;
    private GUIStyle panel, keyCap, small, title, line, prompt, letter, big, sub, metres;
    private Texture2D diamond, ring, check;

    private Rect Box(float x, float y, float w, float h) { return new Rect(x * unit, y * unit, w * unit, h * unit); }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        Styles();
        float w = Screen.width / unit;
        if (shown > 0f) Task(w);
        if (step != Step.Done && near < 1f && calm > 0f && Time.time > 1f) Marker(w, (1f - near) * calm);
        if (near > 0f && step != Step.Done) Prompt(w, 930f, "E", step == Step.Fetch ? "Odun demetini al" : "Odunları ocağa at", near);
        if (loaded > 0f) Prompt(w, 992f, "G", Time.time < noRoom + 1.6f ? "Burada yer yok" : "Yere bırak", loaded * 0.85f);
        if (step == Step.Done) Banner(w, Time.time - doneTime);
    }

    private void Task(float w)
    {
        const float wide = 372f;
        float x = w - wide - 24f, y = 24f;
        Tint(Color.white, shown);
        GUI.Box(Box(x, y, wide, 152f), GUIContent.none, panel);
        Tint(Gold, shown);
        GUI.Label(Box(x + 20f, y + 14f, 200f, 20f), "GÖREV", small);
        Tint(Color.white, shown);
        GUI.Label(Box(x + 20f, y + 32f, wide - 40f, 32f), "Sönen ocak", title);
        Row(x + 20f, y + 76f, onGround ? "Yerdeki odun demetini al" : "Banktaki odun demetini al", step == Step.Fetch, step != Step.Fetch);
        Row(x + 20f, y + 108f, "Odunları evdeki ocağa at", step == Step.Deliver, step == Step.Done);
    }

    private void Row(float x, float y, string text, bool active, bool finished)
    {
        Tint(finished ? Green : active ? Gold : Color.white, shown * (active || finished ? 1f : 0.45f));
        GUI.DrawTexture(Box(x, y + 4f, 18f, 18f), finished ? check : ring);
        Tint(finished ? Green : Color.white, shown * (active || finished ? 1f : 0.55f));
        GUI.Label(Box(x + 30f, y, 310f, 26f), text, line);
    }

    private void Marker(float w, float alpha)
    {
        Camera eye = Camera.main;
        if (eye == null) return;
        Vector3 goal = (step == Step.Fetch ? bundle.position + Vector3.up * 0.42f : hearth.position + Vector3.up * 0.55f) + Vector3.up * (0.05f * Mathf.Sin(Time.time * 2.6f)), v = eye.WorldToViewportPoint(goal);
        if (v.z < 0f) { v.x = v.x > 0.5f ? 0.03f : 0.97f; v.y = 0.45f; }
        float x = Mathf.Clamp(v.x, 0.03f, 0.97f) * w, y = (1f - Mathf.Clamp(v.y, 0.08f, 0.90f)) * 1080f, metre = Vector3.Distance(player.transform.position, goal);
        Tint(new Color(0f, 0f, 0f), alpha * 0.45f);
        GUI.DrawTexture(Box(x - 15f, y - 14f, 30f, 30f), diamond);
        Tint(Gold, alpha);
        GUI.DrawTexture(Box(x - 12f, y - 12f, 24f, 24f), diamond);
        if (metre < 3f) return;
        string text = Mathf.RoundToInt(metre) + " m";
        Tint(Color.black, alpha * 0.7f);
        GUI.Label(Box(x - 59f, y + 15f, 120f, 24f), text, metres);
        Tint(Color.white, alpha);
        GUI.Label(Box(x - 60f, y + 14f, 120f, 24f), text, metres);
    }

    private void Prompt(float w, float y, string key, string text, float alpha)
    {
        float wide = 74f + prompt.CalcSize(new GUIContent(text)).x / unit, x = (w - wide) * 0.5f;
        Tint(Color.white, alpha);
        GUI.Box(Box(x, y, wide, 54f), GUIContent.none, panel);
        GUI.Box(Box(x + 11f, y + 10f, 34f, 34f), GUIContent.none, keyCap);
        Tint(new Color(0.10f, 0.11f, 0.13f), alpha);
        GUI.Label(Box(x + 11f, y + 10f, 34f, 34f), key, letter);
        Tint(Color.white, alpha);
        GUI.Label(Box(x + 57f, y, wide, 54f), text, prompt);
    }

    private void Banner(float w, float t)
    {
        float alpha = Mathf.Clamp01((t - 0.9f) * 2f) * Mathf.Clamp01((6.2f - t) * 1.2f);
        if (alpha <= 0f) return;
        Tint(Color.white, alpha);
        GUI.Box(Box((w - 560f) * 0.5f, 205f, 560f, 128f), GUIContent.none, panel);
        Tint(Gold, alpha);
        GUI.Label(Box((w - 560f) * 0.5f, 222f, 560f, 54f), "Görev tamamlandı", big);
        Tint(Color.white, alpha);
        GUI.Label(Box((w - 560f) * 0.5f, 277f, 560f, 34f), "Ocak yeniden harlandı.", sub);
    }

    private static void Tint(Color c, float alpha) { c.a = alpha; GUI.color = c; }

    private void Styles()
    {
        float k = Mathf.Max(0.5f, Screen.height / 1080f);
        if (panel != null && Mathf.Abs(k - unit) < 0.01f) return;
        unit = k;
        if (diamond == null)
        {
            diamond = Draw(64, (x, y) => 0.86f - Mathf.Abs(x) - Mathf.Abs(y));
            ring = Draw(64, (x, y) => 0.12f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.74f));
            check = Draw(64, (x, y) => 0.15f - Mathf.Min(Away(x, y, -0.62f, 0.02f, -0.18f, -0.46f), Away(x, y, -0.18f, -0.46f, 0.66f, 0.50f)));
        }
        panel = Plate(new Color(0.055f, 0.062f, 0.075f, 0.74f), 14);
        keyCap = Plate(new Color(0.96f, 0.95f, 0.92f, 1f), 8);
        small = Text(13, FontStyle.Bold, TextAnchor.UpperLeft); title = Text(24, FontStyle.Bold, TextAnchor.UpperLeft); line = Text(17, FontStyle.Normal, TextAnchor.MiddleLeft); prompt = Text(19, FontStyle.Bold, TextAnchor.MiddleLeft); letter = Text(20, FontStyle.Bold, TextAnchor.MiddleCenter);
        big = Text(38, FontStyle.Bold, TextAnchor.MiddleCenter); sub = Text(20, FontStyle.Normal, TextAnchor.MiddleCenter); metres = Text(15, FontStyle.Bold, TextAnchor.UpperCenter);
    }

    private GUIStyle Text(int size, FontStyle weight, TextAnchor anchor)
    {
        GUIStyle s = new GUIStyle { font = GUI.skin.font, fontSize = Mathf.RoundToInt(size * unit), fontStyle = weight, alignment = anchor };
        s.normal.textColor = Color.white;
        return s;
    }

    /// <summary>Rounded plate that stretches without distorting its corners.</summary>
    private GUIStyle Plate(Color c, int corner)
    {
        int r = Mathf.Max(3, Mathf.RoundToInt(corner * unit)), n = r * 2 + 4;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r))), dy = Mathf.Max(0f, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
            }
        t.Apply();
        GUIStyle s = new GUIStyle { border = new RectOffset(r, r, r, r) };
        s.normal.background = t;
        return s;
    }

    /// <summary>White shape on a transparent square; the function is positive inside, in units of half the square.</summary>
    private static Texture2D Draw(int n, System.Func<float, float, float> inside)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(inside((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f) * n * 0.35f + 0.5f)));
        t.Apply();
        return t;
    }

    private static float Away(float x, float y, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)), px = x - ax - dx * t, py = y - ay - dy * t;
        return Mathf.Sqrt(px * px + py * py);
    }
}
