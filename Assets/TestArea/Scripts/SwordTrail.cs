using System.Collections.Generic;
using UnityEngine;

/// <summary>A faint shimmer where the blade has just been, so that a fast cut can be read.</summary>
[DefaultExecutionOrder(160)]
public class SwordTrail : MonoBehaviour
{
    [SerializeField] private Material material;
    [Tooltip("Part of the blade that leaves the trail, from the hand.")]
    [SerializeField] private float from = 0.34f, to = 0.70f;
    [SerializeField] private float lasts = 0.11f;
    [SerializeField, Range(0f, 1f)] private float strength = 0.20f;

    private struct Cut { public Vector3 A, B; public float Time; }

    private readonly List<Cut> cuts = new List<Cut>();
    private readonly List<Vector3> v = new List<Vector3>();
    private readonly List<Color> c = new List<Color>();
    private readonly List<int> t = new List<int>();
    private Mesh mesh;
    private bool was;

    /// <summary>Set by the player while a cut is on its way.</summary>
    public bool On { get; set; }

    private void LateUpdate()
    {
        if (On && !was) cuts.Clear();
        was = On;
        if (On) cuts.Add(new Cut { A = transform.position + transform.up * from, B = transform.position + transform.up * to, Time = Time.time });
        while (cuts.Count > 0 && Time.time - cuts[0].Time > lasts) cuts.RemoveAt(0);
        On = false;
        if (cuts.Count < 2 || material == null) return;
        if (mesh == null) { mesh = new Mesh { name = "Sword trail", hideFlags = HideFlags.DontSave }; mesh.MarkDynamic(); }
        v.Clear(); c.Clear(); t.Clear();
        // rounded between the frames, so that the arc has no corners
        const int Fine = 4;
        for (int i = 0; i < cuts.Count - 1; i++)
        {
            Cut p = cuts[Mathf.Max(0, i - 1)], a = cuts[i], b = cuts[i + 1], n = cuts[Mathf.Min(cuts.Count - 1, i + 2)];
            for (int k = 0; k < (i == cuts.Count - 2 ? Fine + 1 : Fine); k++)
            {
                float u = k / (float)Fine, age = Mathf.Clamp01((Time.time - Mathf.Lerp(a.Time, b.Time, u)) / lasts), w = (1f - age) * (1f - age) * strength;
                v.Add(Round(p.A, a.A, b.A, n.A, u)); v.Add(Round(p.B, a.B, b.B, n.B, u)); c.Add(new Color(1f, 1f, 1f, 0f)); c.Add(new Color(1f, 1f, 1f, w));
            }
        }
        for (int i = 0; i + 3 < v.Count; i += 2) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i + 2); t.Add(i + 1); t.Add(i + 3); }
        mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, null, 0, null, false, false);
    }

    private static Vector3 Round(Vector3 p, Vector3 a, Vector3 b, Vector3 n, float u) { return 0.5f * (2f * a + (b - p) * u + (2f * p - 5f * a + 4f * b - n) * (u * u) + (3f * a - p - 3f * b + n) * (u * u * u)); }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
