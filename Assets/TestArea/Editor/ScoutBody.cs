using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bakes the skinned scout into labelled triangle sets so that parts can be tested against each other.</summary>
public class ScoutBody
{
    public class Part { public string Name; public SkinnedMeshRenderer R; public Mesh Baked = new Mesh(); public int[] Tris; public string[] Bone; public bool[] Inner; public Vector3[] W = new Vector3[0]; public List<Vector3> L = new List<Vector3>(); public int[] Island; }
    public static readonly string[] Names = { "Tunic", "LeatherBodice", "Belt_Pouches", "Body", "Boots", "Cowl", "Head", "Hair", "Hood_Up", "Hood_Down", "Pauldron", "Gloves", "Cape", "Skirt", "CapeCloth" };
    public readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>(); public readonly Transform Root;

    public ScoutBody(GameObject g)
    {
        Root = g.transform;
        foreach (SkinnedMeshRenderer r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (string s in Names)
                if (r.name == "Mesh_" + s + "_LOD0")
                {
                    Part p = new Part { Name = s, R = r, Tris = r.sharedMesh.triangles }; BoneWeight[] w = r.sharedMesh.boneWeights; p.Bone = new string[w.Length]; for (int i = 0; i < w.Length; i++) p.Bone[i] = r.bones[w[i].boneIndex0].name;
                    Vector3[] v = r.sharedMesh.vertices; p.Inner = new bool[p.Tris.Length / 3];
                    if (s == "Tunic") for (int t = 0; t < p.Inner.Length; t++) { Vector3 a = v[p.Tris[t * 3]], b = v[p.Tris[t * 3 + 1]], c = v[p.Tris[t * 3 + 2]], m = Vector3.Cross(b - a, c - a), o = (a + b + c) / 3f; if (o.z < 0.90f && Mathf.Abs(o.x) < 0.24f) { Vector3 d = new Vector3(o.x, o.y - 0.055f, 0f); p.Inner[t] = m.x * d.x + m.y * d.y < 0f; } }
                    Parts[s] = p;
                }
    }

    /// <summary>Registers a mesh that is not skinned (the cloth views), given in the space of the character root.</summary>
    public void AddView(string name, Mesh m) { Part p = new Part { Name = name, Baked = m, Tris = m.triangles }; p.Bone = new string[m.vertexCount]; for (int i = 0; i < p.Bone.Length; i++) p.Bone[i] = name; p.Inner = new bool[p.Tris.Length / 3]; Parts[name] = p; }

    public void Bake() { foreach (Part p in Parts.Values) Bake(p); }

    public void Bake(Part p)
    {
        if (p.R != null) p.R.BakeMesh(p.Baked, true); p.Baked.GetVertices(p.L); if (p.W.Length != p.L.Count) p.W = new Vector3[p.L.Count]; Matrix4x4 m = p.R != null ? p.R.transform.localToWorldMatrix : Root.localToWorldMatrix; for (int i = 0; i < p.W.Length; i++) p.W[i] = m.MultiplyPoint3x4(p.L[i]);
    }

    public static bool IsArm(string b) { return b.Contains("Arm") || b.Contains("Hand") || b.Contains("Thumb") || b.Contains("Index") || b.Contains("Middle") || b.Contains("Ring") || b.Contains("Little"); }
    public static bool IsHand(string b) { return IsArm(b) && !b.Contains("UpperArm"); }

    /// <summary>Adds the outward-facing triangles of a part; sleeves can be left out.</summary>
    public void Fill(MeshProbe q, string part, bool withArms, Predicate<string> only = null)
    {
        Part p; if (!Parts.TryGetValue(part, out p)) return; int tag = Array.IndexOf(Names, part);
        for (int t = 0; t < p.Tris.Length; t += 3) { int a = p.Tris[t], b = p.Tris[t + 1], c = p.Tris[t + 2]; if (p.Inner[t / 3]) continue; if (!withArms && (IsArm(p.Bone[a]) || IsArm(p.Bone[b]) || IsArm(p.Bone[c]))) continue; if (only != null && !only(p.Bone[a])) continue; q.Add(p.W[a], p.W[b], p.W[c], tag); }
    }
}
