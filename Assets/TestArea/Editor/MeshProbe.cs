using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Uniform-grid triangle soup with signed nearest-point and segment queries. Used by the audit tools only.</summary>
public class MeshProbe
{
    private const float Cell = 0.04f; private const int NX = 60, NY = 64, NZ = 60;
    private readonly List<Vector3> a = new List<Vector3>(), b = new List<Vector3>(), c = new List<Vector3>(), n = new List<Vector3>();
    private readonly List<int> tag = new List<int>(); private readonly List<int>[] grid = new List<int>[NX * NY * NZ];
    private readonly List<int> used = new List<int>(); private int[] stamp = new int[0]; private int mark; public Vector3 Origin;

    public int Count { get { return a.Count; } }
    public void Clear(Vector3 origin) { foreach (int i in used) grid[i].Clear(); used.Clear(); a.Clear(); b.Clear(); c.Clear(); n.Clear(); tag.Clear(); Origin = origin - new Vector3(NX * Cell * 0.5f, 0.3f, NZ * Cell * 0.5f); }

    private void Range(Vector3 lo, Vector3 hi, out int x0, out int y0, out int z0, out int x1, out int y1, out int z1)
    {
        lo -= Origin; hi -= Origin;
        x0 = Mathf.Clamp((int)(lo.x / Cell), 0, NX - 1); y0 = Mathf.Clamp((int)(lo.y / Cell), 0, NY - 1); z0 = Mathf.Clamp((int)(lo.z / Cell), 0, NZ - 1);
        x1 = Mathf.Clamp((int)(hi.x / Cell), 0, NX - 1); y1 = Mathf.Clamp((int)(hi.y / Cell), 0, NY - 1); z1 = Mathf.Clamp((int)(hi.z / Cell), 0, NZ - 1);
    }

    public void Add(Vector3 p, Vector3 q, Vector3 r, int t)
    {
        Vector3 m = Vector3.Cross(q - p, r - p); float l = m.magnitude; if (l < 1e-10f) return;
        int id = a.Count; a.Add(p); b.Add(q); c.Add(r); n.Add(m / l); tag.Add(t);
        int x0, y0, z0, x1, y1, z1; Range(Vector3.Min(p, Vector3.Min(q, r)), Vector3.Max(p, Vector3.Max(q, r)), out x0, out y0, out z0, out x1, out y1, out z1);
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) { int k = (x * NY + y) * NZ + z; if (grid[k] == null) grid[k] = new List<int>(16); if (grid[k].Count == 0) used.Add(k); grid[k].Add(id); }
    }

    /// <summary>Signed distance to the nearest triangle (negative = behind its face). Returns false when nothing is closer than max.</summary>
    public bool Nearest(Vector3 p, float max, out float signed, out int t, out Vector3 point, out Vector3 normal)
    {
        if (stamp.Length < a.Count) { stamp = new int[a.Count + 4096]; mark = 0; } mark++;
        float best = max * max, facing = 0f; int hit = -1; point = p; int x0, y0, z0, x1, y1, z1; Range(p - Vector3.one * max, p + Vector3.one * max, out x0, out y0, out z0, out x1, out y1, out z1);
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++)
        {
            List<int> g = grid[(x * NY + y) * NZ + z]; if (g == null) continue;
            for (int i = 0; i < g.Count; i++)
            {
                int k = g[i]; if (stamp[k] == mark) continue; stamp[k] = mark;
                Vector3 q = Closest(p, a[k], b[k], c[k]), d = p - q; float s = d.sqrMagnitude; if (s > best + 1e-9f) continue;
                float f = Mathf.Abs(Vector3.Dot(d.normalized, n[k])); if (s < best - 1e-9f || f > facing) { best = Mathf.Min(best, s); facing = f; hit = k; point = q; }
            }
        }
        if (hit < 0) { signed = max; t = -1; normal = Vector3.zero; return false; }
        normal = n[hit]; t = tag[hit]; signed = Mathf.Sqrt(best) * (Vector3.Dot(p - point, normal) < 0f ? -1f : 1f); return true;
    }

    /// <summary>First triangle crossed by the segment.</summary>
    public bool Crosses(Vector3 p, Vector3 q, out int t, out Vector3 at, out Vector3 normal)
    {
        normal = Vector3.zero;
        if (stamp.Length < a.Count) { stamp = new int[a.Count + 4096]; mark = 0; } mark++;
        t = -1; at = p; int x0, y0, z0, x1, y1, z1; Range(Vector3.Min(p, q), Vector3.Max(p, q), out x0, out y0, out z0, out x1, out y1, out z1); Vector3 d = q - p; float best = 2f;
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++)
        {
            List<int> g = grid[(x * NY + y) * NZ + z]; if (g == null) continue;
            for (int i = 0; i < g.Count; i++)
            {
                int k = g[i]; if (stamp[k] == mark) continue; stamp[k] = mark; Vector3 e1 = b[k] - a[k], e2 = c[k] - a[k], h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-14f) continue;
                float f = 1f / det; Vector3 s = p - a[k]; float u = f * Vector3.Dot(s, h); if (u < 0f || u > 1f) continue; Vector3 w = Vector3.Cross(s, e1); float v = f * Vector3.Dot(d, w); if (v < 0f || u + v > 1f) continue; float r = f * Vector3.Dot(e2, w); if (r < 0f || r > 1f || r >= best) continue; best = r; t = tag[k]; at = p + d * r; normal = n[k];
            }
        }
        return t >= 0;
    }

    private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4; if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float den = 1f / (va + vb + vc); return a + ab * (vb * den) + ac * (vc * den);
    }
}
