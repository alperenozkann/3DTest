using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Measures how deep hands, sleeves and legs sink into other parts, clip by clip.</summary>
public static class ScoutAudit
{
    public static readonly string[] HandObstacles = { "Tunic", "LeatherBodice", "Belt_Pouches", "Body", "Boots", "Cowl", "Head", "Hair" };

    public class Hit { public float Depth; public int Count; public string Where = ""; }

    /// <summary>Depth of the arm of one side inside the body for the current pose.</summary>
    public static Hit Arm(ScoutBody b, MeshProbe q, string side, float ignore, bool glovesOnly = false)
    {
        Hit h = new Hit(); Dictionary<int, float> per = new Dictionary<int, float>();
        foreach (string pn in new[] { "Gloves", "Tunic" })
        {
            if (glovesOnly && pn == "Tunic") continue; ScoutBody.Part p = b.Parts[pn];
            for (int i = 0; i < p.W.Length; i++)
            {
                if (!p.Bone[i].StartsWith(side) || !ScoutBody.IsHand(p.Bone[i])) continue; float s; int t; Vector3 at, n; if (!q.Nearest(p.W[i], 0.07f, out s, out t, out at, out n)) continue;
                if (s < -ignore && Vector3.Dot((p.W[i] - at).normalized, n) < -0.5f) { h.Count++; float o; per.TryGetValue(t, out o); per[t] = Mathf.Max(o, -s); h.Depth = Mathf.Max(h.Depth, -s); }
            }
        }
        foreach (KeyValuePair<int, float> k in per) h.Where += ScoutBody.Names[k.Key] + ":" + (k.Value * 1000f).ToString("F0") + " "; return h;
    }

    public static void FillBody(ScoutBody b, MeshProbe q, bool hood) { q.Clear(b.Root.position); foreach (string s in HandObstacles) b.Fill(q, s, false); if (hood) b.Fill(q, "Hood_Up", false); }

    /// <summary>Trouser vertices that come out through the skirt although they start inside it.</summary>
    private static bool[] legInside;
    public static float LegPoke(ScoutBody b, MeshProbe q, bool reference, out int count)
    {
        ScoutBody.Part p = b.Parts["Body"]; q.Clear(b.Root.position); b.Fill(q, "Tunic", false); if (reference || legInside == null || legInside.Length != p.W.Length) legInside = new bool[p.W.Length]; float worst = 0f; count = 0;
        for (int i = 0; i < p.W.Length; i++)
        {
            float s; int t; Vector3 at, n; bool got = q.Nearest(p.W[i], 0.09f, out s, out t, out at, out n); float face = got ? Vector3.Dot((p.W[i] - at).normalized, n) : 0f;
            if (reference) legInside[i] = got && face < -0.7f; else if (legInside[i] && got && s > 0.002f && face > 0.6f && s < 0.05f) { count++; worst = Mathf.Max(worst, s); }
        }
        return worst;
    }

    public static string Clips(string names, int frames)
    {
        StringBuilder sb = new StringBuilder(); GameObject g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab")); g.hideFlags = HideFlags.DontSave; g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            ScoutBody b = new ScoutBody(g); MeshProbe q = new MeshProbe(); int c0; b.Bake(); LegPoke(b, q, true, out c0);
            foreach (string name in names.Split(','))
            {
                AnimationClip c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_" + name.Trim() + ".anim"); if (c == null) { sb.AppendLine(name + " missing"); continue; }
                sb.Append(name + ":"); float[] worst = new float[2]; string[] where = new string[2]; float[] at = new float[2]; int[] bad = new int[2]; float leg = 0f, legAt = 0f; int legN = 0;
                for (int f = 0; f <= frames; f++)
                {
                    float u = (float)f / frames; c.SampleAnimation(g, c.length * u); b.Bake(); FillBody(b, q, false);
                    for (int s = 0; s < 2; s++) { Hit h = Arm(b, q, s == 0 ? "Left" : "Right", 0.003f); if (h.Count > 0) bad[s]++; if (h.Depth > worst[s]) { worst[s] = h.Depth; where[s] = h.Where; at[s] = u; } }
                    int n; float l = LegPoke(b, q, false, out n); if (l > leg) { leg = l; legAt = u; legN = n; }
                }
                for (int s = 0; s < 2; s++) sb.Append((s == 0 ? " L " : " | R ") + (worst[s] * 1000f).ToString("F0") + "mm x" + bad[s] + "/" + (frames + 1) + (bad[s] > 0 ? " @" + at[s].ToString("F2") + " [" + where[s].Trim() + "]" : ""));
                sb.AppendLine(" | leg " + (leg * 1000f).ToString("F0") + "mm n" + legN + " @" + legAt.ToString("F2"));
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(g); }
        return sb.ToString();
    }

    public static string Geometry()
    {
        StringBuilder sb = new StringBuilder(); GameObject g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab")); g.hideFlags = HideFlags.DontSave; g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            ScoutBody b = new ScoutBody(g); b.Bake(); ScoutBody.Part p = b.Parts["Belt_Pouches"]; int[] id = new int[p.W.Length]; for (int i = 0; i < id.Length; i++) id[i] = i; Dictionary<Vector3, int> weld = new Dictionary<Vector3, int>();
            for (int i = 0; i < id.Length; i++) { int o; Vector3 k = new Vector3(Mathf.Round(p.W[i].x * 5000f), Mathf.Round(p.W[i].y * 5000f), Mathf.Round(p.W[i].z * 5000f)); if (weld.TryGetValue(k, out o)) id[i] = o; else weld[k] = i; }
            Func<int, int> root = null; root = i => { while (id[i] != i) i = id[i]; return i; }; for (int t = 0; t < p.Tris.Length; t += 3) { int a = root(p.Tris[t]), c = root(p.Tris[t + 1]), d = root(p.Tris[t + 2]); id[c] = a; id[root(d)] = a; }
            Dictionary<int, Bounds> isl = new Dictionary<int, Bounds>(); for (int i = 0; i < id.Length; i++) { int r = root(i); Bounds bb; if (!isl.TryGetValue(r, out bb)) bb = new Bounds(p.W[i], Vector3.zero); bb.Encapsulate(p.W[i]); isl[r] = bb; } foreach (Bounds bb in isl.Values) sb.AppendLine("belt part c=" + bb.center.ToString("F3") + " size=" + bb.size.ToString("F3"));
            // horizontal slices: half width, front and back of everything without arms, plus the cape
            foreach (string set in new[] { "Tunic,LeatherBodice,Belt_Pouches,Body,Boots,Cowl", "Cape" })
            {
                sb.AppendLine("slices " + set); for (float y = 0.05f; y < 1.45f; y += 0.075f) { float x0 = 9, x1 = -9, z0 = 9, z1 = -9, zc = 9; foreach (string s in set.Split(',')) { ScoutBody.Part q = b.Parts[s]; for (int i = 0; i < q.W.Length; i++) { Vector3 v = q.W[i]; if (Mathf.Abs(v.y - y) > 0.04f || ScoutBody.IsArm(q.Bone[i])) continue; x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); z0 = Mathf.Min(z0, v.z); z1 = Mathf.Max(z1, v.z); if (Mathf.Abs(v.x) < 0.04f) zc = Mathf.Min(zc, v.z); } } if (x0 < 8) sb.AppendLine("y=" + y.ToString("F2") + " x " + x0.ToString("F3") + ".." + x1.ToString("F3") + " z " + z0.ToString("F3") + ".." + z1.ToString("F3") + " backCentre " + zc.ToString("F3")); }
            }
            int inner = 0; foreach (bool k in b.Parts["Tunic"].Inner) if (k) inner++; sb.AppendLine("inner skirt tris " + inner);
            ScoutBody.Part cp = b.Parts["Cape"]; Vector2[] uv = cp.R.sharedMesh.uv; List<string> rows = new List<string>(); for (int i = 0; i < 40; i++) rows.Add(cp.W[i].ToString("F3") + uv[i].ToString("F3")); sb.AppendLine("cape v: " + string.Join(" ", rows.ToArray()));
        }
        finally { UnityEngine.Object.DestroyImmediate(g); }
        return sb.ToString();
    }
}
