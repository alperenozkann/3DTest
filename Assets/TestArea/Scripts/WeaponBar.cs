using UnityEngine;

/// <summary>The three weapon slots at the bottom left of the screen.</summary>
public class WeaponBar : MonoBehaviour
{
    [SerializeField] private ScoutPlayer player;

    private static readonly Color Gold = new Color(0.95f, 0.78f, 0.42f);
    private float unit;
    private GUIStyle plate, frame, number, label, note;
    private Texture2D blade;
    private readonly float[] lit = new float[3];

    private Rect Box(float x, float y, float w, float h) { return new Rect(x * unit, y * unit, w * unit, h * unit); }
    private static void Tint(Color c, float a) { c.a = a; GUI.color = c; }

    private void Update() { for (int i = 0; i < 3; i++) lit[i] = Mathf.MoveTowards(lit[i], player.Drawn == i ? 1f : 0f, Time.deltaTime * 5f); }

    private void OnGUI()
    {
        if (player == null || Event.current.type != EventType.Repaint) return;
        Styles();
        const float size = 74f, gap = 10f; float y = 1080f - size - 24f;
        for (int i = 0; i < 3; i++)
        {
            float x = 24f + i * (size + gap); bool has = player.Slot(i) != ScoutPlayer.Weapon.None;
            Tint(Color.white, has ? 1f : 0.55f); GUI.Box(Box(x, y, size, size), GUIContent.none, plate);
            if (lit[i] > 0f) { Tint(Gold, lit[i]); GUI.Box(Box(x, y, size, size), GUIContent.none, frame); }
            Tint(has ? Color.white : new Color(1f, 1f, 1f), has ? 0.95f : 0.45f); GUI.Label(Box(x + 9f, y + 5f, 20f, 20f), (i + 1).ToString(), number);
            if (has) { Tint(Color.Lerp(Color.white, Gold, lit[i]), 0.95f); GUI.DrawTexture(Box(x + 15f, y + 15f, 46f, 46f), blade); }
            else { Tint(Color.white, 0.40f); GUI.Label(Box(x, y + 26f, size, 24f), "boş", label); }
        }
        float t = Time.time - player.EmptySlotTime;
        if (t < 1.6f) { Tint(Color.white, Mathf.Clamp01((1.6f - t) * 2f)); GUI.Label(Box(28f, y - 30f, 320f, 24f), "Bu yuva henüz boş", note); }
        GUI.color = Color.white;
    }

    private void Styles()
    {
        float k = Mathf.Max(0.5f, Screen.height / 1080f);
        if (plate != null && Mathf.Abs(k - unit) < 0.01f) return;
        unit = k;
        plate = Round(new Color(0.055f, 0.062f, 0.075f, 0.74f), 12, 0f); frame = Round(Color.white, 12, 2.5f);
        number = Text(14, FontStyle.Bold, TextAnchor.UpperLeft); label = Text(15, FontStyle.Normal, TextAnchor.MiddleCenter); note = Text(17, FontStyle.Bold, TextAnchor.MiddleLeft);
        if (blade != null) return;
        // a small sword from lower left to upper right
        const int n = 96; blade = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float a = (x + 0.5f) / n * 2f - 1f, b = (y + 0.5f) / n * 2f - 1f, l = (a + b) * 0.7071f, s = Mathf.Abs(a - b) * 0.7071f, d = -1f;
                if (l > -0.42f) d = Mathf.Max(d, Mathf.Min(0.085f * Mathf.Clamp01((1.18f - l) * 3.2f) - s, 1.18f - l)); // blade
                d = Mathf.Max(d, Mathf.Min(0.34f - s, 0.065f - Mathf.Abs(l + 0.47f)));                                // guard
                d = Mathf.Max(d, Mathf.Min(0.060f - s, 0.24f - Mathf.Abs(l + 0.74f)));                                // grip
                d = Mathf.Max(d, 0.115f - Mathf.Sqrt(s * s + (l + 1.04f) * (l + 1.04f)));                              // pommel
                blade.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(d * n * 0.35f + 0.5f)));
            }
        blade.Apply();
    }

    private GUIStyle Text(int size, FontStyle weight, TextAnchor anchor)
    {
        GUIStyle s = new GUIStyle { font = GUI.skin.font, fontSize = Mathf.RoundToInt(size * unit), fontStyle = weight, alignment = anchor };
        s.normal.textColor = Color.white; return s;
    }

    /// <summary>Rounded plate, or only its rim.</summary>
    private GUIStyle Round(Color c, int corner, float rim)
    {
        int r = Mathf.Max(3, Mathf.RoundToInt(corner * unit)), n = r * 2 + 4; float w = rim * unit; Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r))), dy = Mathf.Max(0f, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r))), edge = dx > 0f || dy > 0f ? r - Mathf.Sqrt(dx * dx + dy * dy) : r, side = Mathf.Min(edge, Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y)) + 0.5f);
                t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(edge + 0.5f) * (rim > 0f ? Mathf.Clamp01(w - side + 0.5f) : 1f)));
            }
        t.Apply(); GUIStyle s = new GUIStyle { border = new RectOffset(r, r, r, r) }; s.normal.background = t; return s;
    }
}
