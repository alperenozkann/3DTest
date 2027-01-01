using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Real cloth for the cape and the tunic skirt. Every vertex is a particle: the cape hangs from under the cowl, the skirt from the
/// belt, and both are pushed out by the body, legs, arms, belt gear and the ground, so nothing can show through them.
/// </summary>
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public class ScoutCape : MonoBehaviour
{
    [Header("Air")]
    [SerializeField] private float gravity = 9.81f;
    [SerializeField] private float linearDrag = 0.30f;
    [SerializeField] private float quadraticDrag = 0.34f;
    [Tooltip("How much of jumping and falling the cloth feels. 1 = full physics; less keeps the cape from standing up over the head in short jumps.")]
    [SerializeField, Range(0f, 1f)] private float airborneLift = 0.55f;
    [SerializeField] private Vector3 wind = new Vector3(0.35f, 0f, 0.25f);
    [Tooltip("How far the cape is carried round when the body spins quickly. 0 = it stays behind and wraps itself around the body.")]
    [SerializeField, Range(0f, 1f)] private float spinAlong = 0.5f;

    [Header("Cloth")]
    [SerializeField, Range(1, 12)] private int iterations = 5;
    [SerializeField, Range(60, 480)] private int stepsPerSecond = 240;
    [SerializeField] private float damping = 1.2f;
    [SerializeField] private float margin = 0.007f;
    [SerializeField, Range(0f, 1f)] private float friction = 0.25f;
    [SerializeField] private bool simulateSkirt = true;

    private const int SkirtMask = 1, CapeMask = 2, Slots = 72;

    private struct Link { public int A, B; public float Rest, K; }
    private struct Skin { public int4 Bone; public float4 Weight; public float3 Local; }
    private struct Ball { public int Particle, Mask; public float Radius, Depth; }
    private struct Point { public int P, Next; public float Offset, Side, Ta, Tb, Tw; }

    private class Source
    {
        public SkinnedMeshRenderer R; public Vector3[] V, N, Root, RootN; public Vector4[] T; public int[] Tris, Index; public BoneWeight[] W; public Transform[] Bones; public Matrix4x4[] Bind; public string[] Name;
    }

    private class View { public Mesh Mesh; public int First, Count; }

    private readonly List<Transform> bones = new List<Transform>(); private readonly List<Matrix4x4> binds = new List<Matrix4x4>(); private readonly Dictionary<Transform, int> boneIndex = new Dictionary<Transform, int>();
    private readonly List<float3> startList = new List<float3>(); private readonly List<Skin> skinList = new List<Skin>(); private readonly List<float2> pinList = new List<float2>(); private readonly List<int> maskList = new List<int>();
    private readonly List<Link> linkList = new List<Link>(); private readonly List<int3> triList = new List<int3>(); private readonly List<int> anchorList = new List<int>(); private readonly List<float> reachList = new List<float>();
    private readonly List<Ball> ballList = new List<Ball>(); private readonly List<Skin> ballSkin = new List<Skin>(); private readonly List<Point> pointList = new List<Point>(); private readonly List<View> views = new List<View>();

    private NativeArray<float4x4> matrices; private NativeArray<Skin> skins; private NativeArray<float2> pins; private NativeArray<int> masks, anchors; private NativeArray<float> reach; private NativeArray<Link> links; private NativeArray<int3> tris;
    private NativeArray<float3> p, v, q, n, t0, t1, c0, c1, c, move, outP, outN; private NativeArray<float4> outT; private NativeArray<Ball> balls; private NativeArray<Skin> ballSkins; private NativeArray<Point> points; private NativeArray<int> near, nearCount;
    private Vector3 lastRoot; private float lastYaw; private bool ready, fresh = true; private int skirtCount, capeFrom, skirtTo;
    private float lastRise; private NativeArray<float3> g; private NativeArray<int> stray; private Transform[] legs; private Vector3 groundUp = Vector3.up; private float3x4 legWas;

    /// <summary>World-space cloth meshes, for tests: 0 = skirt (when simulated), last = cape.</summary>
    public int ViewCount { get { return views.Count; } }
    public Mesh ViewMesh(int i) { return views[i].Mesh; }
    public float Milliseconds { get; private set; }
    public string Info { get; private set; }
    public int MostNeighbours { get { int m = 0; if (ready) for (int i = 0; i < nearCount.Length; i++) m = Mathf.Max(m, nearCount[i]); return m; } }

    public void ResetCloth() { fresh = true; }

    /// <summary>False while the body hangs from its hands: the ground must not lift the cloth then.</summary>
    public bool OnFloor { get; set; } = true;

    /// <summary>Share of sudden steps the cape is simply carried along with, so that a lunge does not throw it over her head.</summary>
    public float Calm { get; set; }

    private void Awake()
    {
        Source cape = null, tunic = null; List<Source> body = new List<Source>();
        foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!r.name.EndsWith("_LOD0")) continue;
            bool isCape = r.name.StartsWith("Mesh_Cape"), isTunic = r.name.StartsWith("Mesh_Tunic");
            if (!isCape && !isTunic && !r.name.StartsWith("Mesh_LeatherBodice") && !r.name.StartsWith("Mesh_Belt") && !r.name.StartsWith("Mesh_Body") && !r.name.StartsWith("Mesh_Boots") && !r.name.StartsWith("Mesh_Gloves")) continue;
            if (!r.sharedMesh.isReadable) { Debug.LogWarning("ScoutCape needs Read/Write enabled on " + r.name + "; the cape stays rigid."); enabled = false; return; }
            Source s = Read(r); if (isCape) cape = s; else if (isTunic) tunic = s; else body.Add(s);
        }
        if (cape == null || tunic == null) { enabled = false; return; }

        bool[] skirt = Skirt(tunic);
        if (simulateSkirt)
        {
            views.Add(Cloth(tunic, skirt, 9f, 0.905f, 0.80f, 0.30f, 0.012f, 0.9f, 0.35f, 0.10f, SkirtMask, true)); skirtCount = startList.Count;
            SkirtBalls();
        }
        views.Add(Cloth(cape, null, 1.285f, 1.352f, 1.225f, 0.30f, 0f, 0.95f, 0.22f, 0.035f, CapeMask, false));

        Balls(tunic, 0.005f, (i, at, bone) => skirt[i] ? (simulateSkirt ? Vector3.zero : new Vector3(0.05f, 0.05f, CapeMask)) : bone.Contains("Arm") ? new Vector3(0.050f, 0.036f, 3f) : at.z < -0.03f && at.y < 1.36f && at.y > 0.93f && (at.y < 1.2f || tunic.RootN[i].z < -0.35f) ? new Vector3(0.036f, 0.055f, CapeMask) : Vector3.zero);
        foreach (Source s in body)
        {
            if (s.R.name.StartsWith("Mesh_LeatherBodice")) Balls(s, 0.005f, (i, at, bone) => at.z < -0.04f && at.y < 1.22f ? new Vector3(0.036f, 0.055f, CapeMask) : Vector3.zero);
            else if (s.R.name.StartsWith("Mesh_Belt")) Balls(s, 0.004f, (i, at, bone) => at.z < 0.0f ? new Vector3(0.024f, 0.018f, CapeMask) : Vector3.zero);
            else if (s.R.name.StartsWith("Mesh_Body")) Balls(s, 0.006f, (i, at, bone) => at.y > 0.45f ? new Vector3(0.036f, 0.050f, at.y > 0.60f && at.z > -0.05f ? SkirtMask : 3f) : Vector3.zero);
            else if (s.R.name.StartsWith("Mesh_Boots")) Balls(s, 0.004f, (i, at, bone) => new Vector3(0.050f, 0.036f, at.y > 0.36f ? 3f : CapeMask));
            else Balls(s, 0.002f, (i, at, bone) => bone.Contains("LowerArm") || bone.EndsWith("Hand") || bone.EndsWith("Proximal") ? new Vector3(0.045f, 0.024f, 3f) : Vector3.zero);
        }

        SheathBalls(tunic);

        int[] order = new int[ballList.Count]; for (int i = 0; i < order.Length; i++) order[i] = i; int[] rank = { 0, 0, 2, 1 }; Array.Sort(order, (x, y) => { int k = rank[ballList[x].Mask].CompareTo(rank[ballList[y].Mask]); return k != 0 ? k : x.CompareTo(y); });
        List<Ball> sorted = new List<Ball>(); List<Skin> sortedSkin = new List<Skin>(); foreach (int i in order) { sorted.Add(ballList[i]); sortedSkin.Add(ballSkin[i]); if (ballList[i].Mask == SkirtMask) capeFrom++; if ((ballList[i].Mask & SkirtMask) != 0) skirtTo++; } ballList.Clear(); ballList.AddRange(sorted); ballSkin.Clear(); ballSkin.AddRange(sortedSkin);
        string[] joint = { "LeftUpperLeg", "LeftLowerLeg", "RightUpperLeg", "RightLowerLeg" }; legs = new Transform[4]; for (int i = 0; i < 4; i++) legs[i] = bones.Find(b => b.name == joint[i]) ?? transform;
        Allocate(); BuildViews(cape, tunic, skirt); ready = true; lastRoot = transform.position;
        Info = "particles " + startList.Count + " (skirt " + skirtCount + ") links " + linkList.Count + " balls " + ballList.Count + " verts " + pointList.Count;
    }

    private Source Read(SkinnedMeshRenderer r)
    {
        Mesh m = r.sharedMesh; Source s = new Source { R = r, V = m.vertices, N = m.normals, T = m.tangents, Tris = m.triangles, W = m.boneWeights, Bones = r.bones, Bind = m.bindposes };
        Matrix4x4 k = transform.worldToLocalMatrix * r.transform.localToWorldMatrix; s.Root = new Vector3[s.V.Length]; s.RootN = new Vector3[s.V.Length]; s.Name = new string[s.V.Length];
        for (int i = 0; i < s.V.Length; i++) { s.Root[i] = k.MultiplyPoint3x4(s.V[i]); s.RootN[i] = k.MultiplyVector(s.N[i]).normalized; s.Name[i] = s.Bones[s.W[i].boneIndex0].name; }
        s.Index = new int[s.Bones.Length];
        for (int i = 0; i < s.Bones.Length; i++) { int at; if (!boneIndex.TryGetValue(s.Bones[i], out at)) { at = bones.Count; boneIndex[s.Bones[i]] = at; bones.Add(s.Bones[i]); binds.Add(s.Bind[i]); } s.Index[i] = at; }
        return s;
    }

    private static Skin MakeSkin(Source s, int i, Vector3 local)
    {
        BoneWeight w = s.W[i]; return new Skin { Bone = new int4(s.Index[w.boneIndex0], s.Index[w.boneIndex1], s.Index[w.boneIndex2], s.Index[w.boneIndex3]), Weight = new float4(w.weight0, w.weight1, w.weight2, w.weight3), Local = local };
    }

    private static Vector3Int Cell(Vector3 a) { return new Vector3Int(Mathf.RoundToInt(a.x * 4000f), Mathf.RoundToInt(a.y * 4000f), Mathf.RoundToInt(a.z * 4000f)); }

    /// <summary>The skirt halves are the tunic islands that reach below the hips.</summary>
    private static bool[] Skirt(Source s)
    {
        int[] id = new int[s.V.Length]; Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < id.Length; i++) { int o; id[i] = weld.TryGetValue(Cell(s.Root[i]), out o) ? o : i; if (id[i] == i) weld[Cell(s.Root[i])] = i; }
        Func<int, int> find = i => { while (id[i] != i) i = id[i]; return i; };
        for (int t = 0; t < s.Tris.Length; t += 3) { int a = find(s.Tris[t]); id[find(s.Tris[t + 1])] = a; id[find(s.Tris[t + 2])] = a; }
        Dictionary<int, float> low = new Dictionary<int, float>(); for (int i = 0; i < id.Length; i++) { int r = find(i); float y; if (!low.TryGetValue(r, out y) || s.Root[i].y < y) low[r] = s.Root[i].y; }
        bool[] k = new bool[id.Length]; for (int i = 0; i < k.Length; i++) k[i] = low[find(i)] < 0.65f && !s.Name[i].Contains("Arm") && !s.Name[i].Contains("Hand"); return k;
    }

    private View Cloth(Source s, bool[] use, float hem, float pinTop, float pinSoft, float softHigh, float softLow, float stretch, float shear, float bend, int mask, bool shell)
    {
        int count = s.V.Length, first = startList.Count; int[] particle = new int[count], bound = new int[count]; Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>(); Vector3 axis = new Vector3(0f, 0f, -0.055f);
        for (int i = 0; i < count; i++) { particle[i] = -1; bound[i] = -1; }
        if (shell)
        {
            // The hidden inner layer follows the outer one instead of being simulated.
            for (int i = 0; i < count; i++)
            {
                if (!use[i]) continue; Vector3 rad = s.Root[i] - axis; rad.y = 0f; if (Vector3.Dot(s.RootN[i], rad.normalized) > -0.05f) continue; float best = 0.022f * 0.022f; int hit = -1;
                for (int j = 0; j < count; j++) { if (!use[j] || Vector3.Dot(s.RootN[j], s.RootN[i]) > -0.2f) continue; Vector3 rj = s.Root[j] - axis; rj.y = 0f; if (Vector3.Dot(s.RootN[j], rj.normalized) <= -0.05f) continue; float d = (s.Root[j] - s.Root[i]).sqrMagnitude; if (d < best) { best = d; hit = j; } }
                bound[i] = hit;
            }
        }
        for (int i = 0; i < count; i++)
        {
            if ((use != null && !use[i]) || bound[i] >= 0) continue; int at;
            if (!weld.TryGetValue(Cell(s.Root[i]), out at))
            {
                at = startList.Count; weld[Cell(s.Root[i])] = at; startList.Add(s.Root[i]); skinList.Add(MakeSkin(s, i, s.V[i])); maskList.Add(mask); float y = s.Root[i].y, k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pinSoft, pinTop, y));
                pinList.Add(new float2(y >= pinTop ? 0f : 1f, y >= pinTop ? 1f : Mathf.Lerp(softLow, softHigh, k * k)));
            }
            particle[i] = at;
        }

        // triangles, edges and the vertices opposite each edge
        Dictionary<long, int[]> edges = new Dictionary<long, int[]>(); HashSet<long> diagonal = new HashSet<long>(); List<long> order = new List<long>();
        for (int t = 0; t < s.Tris.Length; t += 3)
        {
            int a = particle[s.Tris[t]], b = particle[s.Tris[t + 1]], d = particle[s.Tris[t + 2]]; if (a < 0 || b < 0 || d < 0 || a == b || b == d || a == d) continue; triList.Add(new int3(a, b, d)); int[] k = { a, b, d }; float longest = 0f; long which = 0;
            for (int e = 0; e < 3; e++)
            {
                int i = k[e], j = k[(e + 1) % 3], o = k[(e + 2) % 3]; long key = ((long)Mathf.Min(i, j) << 32) | (uint)Mathf.Max(i, j); int[] opp; if (!edges.TryGetValue(key, out opp)) { edges[key] = opp = new[] { o, -1 }; order.Add(key); } else opp[1] = o;
                float l = math.distance(startList[i], startList[j]); if (l > longest) { longest = l; which = key; }
            }
            diagonal.Add(which);
        }
        foreach (KeyValuePair<long, int[]> e in edges) if (e.Value[1] < 0) { int i = (int)(e.Key >> 32), j = (int)(e.Key & 0xffffffff); if (startList[i].y > hem && startList[j].y > hem) pinList[i] = pinList[j] = new float2(0f, 1f); }
        int linkStart = linkList.Count; Dictionary<int, List<int>> near = new Dictionary<int, List<int>>();
        foreach (long key in order)
        {
            int i = (int)(key >> 32), j = (int)(key & 0xffffffff); bool dia = diagonal.Contains(key); int[] opp = edges[key]; AddLink(i, j, dia ? shear : stretch); if (opp[1] >= 0 && opp[0] != opp[1]) AddLink(opp[0], opp[1], dia ? shear : bend);
            List<int> l; if (!near.TryGetValue(i, out l)) near[i] = l = new List<int>(); l.Add(j); if (!near.TryGetValue(j, out l)) near[j] = l = new List<int>(); l.Add(i);
        }
        linkList.Sort(linkStart, linkList.Count - linkStart, Comparer<Link>.Create((x, y) => Mathf.Max(startList[y.A].y, startList[y.B].y).CompareTo(Mathf.Max(startList[x.A].y, startList[x.B].y))));

        // the longest a particle may be from its nearest fixed point, along the cloth
        int total = startList.Count - first; float[] far = new float[total]; int[] from = new int[total]; for (int i = 0; i < total; i++) { bool fix = pinList[first + i].x == 0f; far[i] = fix ? 0f : 1e6f; from[i] = fix ? first + i : -1; }
        for (bool change = true; change;) { change = false; foreach (KeyValuePair<int, List<int>> k in near) foreach (int j in k.Value) { float l = far[k.Key - first] + math.distance(startList[k.Key], startList[j]); if (l < far[j - first] - 1e-5f) { far[j - first] = l; from[j - first] = from[k.Key - first]; change = true; } } }
        for (int i = 0; i < total; i++) { anchorList.Add(pinList[first + i].x == 0f ? -1 : from[i]); reachList.Add(far[i] * 1.01f); }

        // render vertices
        View view = new View { First = pointList.Count }; int[] outIndex = new int[count]; List<Vector2> uv = new List<Vector2>(), uvAll = new List<Vector2>(); s.R.sharedMesh.GetUVs(0, uvAll);
        for (int i = 0; i < count; i++)
        {
            outIndex[i] = -1; if (use != null && !use[i]) continue; int src = bound[i] >= 0 ? bound[i] : i, at = particle[src]; if (at < 0) continue; List<int> l; if (!near.TryGetValue(at, out l)) continue;
            Vector3 nn = s.RootN[src], e = (Vector3)(startList[l[0]] - startList[at]); e = Vector3.ProjectOnPlane(e, nn).normalized; Vector4 tl = s.T[i]; Vector3 tr = (transform.worldToLocalMatrix * s.R.transform.localToWorldMatrix).MultiplyVector(tl);
            outIndex[i] = pointList.Count - view.First; uv.Add(uvAll[i]);
            pointList.Add(new Point { P = at, Next = l[0], Offset = bound[i] >= 0 ? Mathf.Min(-0.002f, Vector3.Dot(s.Root[i] - s.Root[src], nn)) : 0f, Side = bound[i] >= 0 ? -1f : 1f, Ta = Vector3.Dot(tr, e), Tb = Vector3.Dot(tr, Vector3.Cross(nn, e)), Tw = tl.w });
        }
        view.Count = pointList.Count - view.First; List<int> idx = new List<int>();
        for (int t = 0; t < s.Tris.Length; t += 3) { int a = outIndex[s.Tris[t]], b = outIndex[s.Tris[t + 1]], d = outIndex[s.Tris[t + 2]]; if (a < 0 || b < 0 || d < 0) continue; idx.Add(a); idx.Add(b); idx.Add(d); }
        view.Mesh = new Mesh { name = s.R.name + "_Cloth" }; view.Mesh.MarkDynamic(); view.Mesh.SetVertices(new Vector3[view.Count]); view.Mesh.SetNormals(new Vector3[view.Count]); view.Mesh.SetTangents(new Vector4[view.Count]); view.Mesh.SetUVs(0, uv); view.Mesh.SetTriangles(idx, 0); view.Mesh.bounds = new Bounds(new Vector3(0f, 0.9f, -0.2f), Vector3.one * 3.2f);
        return view;
    }

    private void AddLink(int a, int b, float k)
    {
        if (pinList[a].x == 0f && pinList[b].x == 0f) return; linkList.Add(new Link { A = a, B = b, Rest = math.distance(startList[a], startList[b]), K = k });
    }

    /// <summary>Covers a skinned part with balls that touch its surface from the inside. rule: x spacing, y radius, z mask.</summary>
    private void Balls(Source s, float lift, Func<int, Vector3, string, Vector3> rule)
    {
        List<Vector3> taken = new List<Vector3>(); Matrix4x4 back = s.R.transform.worldToLocalMatrix * transform.localToWorldMatrix;
        // Vertices first, then face centres, so that large faces are covered as well. Linings and rims that face inwards are left out.
        for (int c = 0; c < s.V.Length + s.Tris.Length / 3; c++)
        {
            int i = c; Vector3 at, nn; if (c < s.V.Length) { at = s.Root[i]; nn = s.RootN[i]; } else { int t = (c - s.V.Length) * 3; i = s.Tris[t]; at = (s.Root[i] + s.Root[s.Tris[t + 1]] + s.Root[s.Tris[t + 2]]) / 3f; nn = (s.RootN[i] + s.RootN[s.Tris[t + 1]] + s.RootN[s.Tris[t + 2]]).normalized; }
            bool limb = at.y < 0.93f && (s.Name[i].Contains("Leg") || s.Name[i].Contains("Foot") || s.Name[i].Contains("Toes")), arm = s.Name[i].Contains("Arm") || s.Name[i].Contains("Hand"); Vector3 rad = limb ? new Vector3(at.x - Mathf.Sign(at.x) * 0.10f, 0f, at.z + 0.062f) : new Vector3(at.x * 0.8f, 0f, at.z + 0.055f); if (!arm && Vector3.Dot(nn, rad.normalized) < (limb ? -0.2f : 0.25f)) continue;
            Vector3 k = rule(i, at, s.Name[i]); if (k.y <= 0f) continue; bool free = true; foreach (Vector3 o in taken) if ((o - at).sqrMagnitude < k.x * k.x) { free = false; break; } if (!free) continue;
            taken.Add(at); ballList.Add(new Ball { Particle = -1, Mask = (int)k.z, Radius = k.y + lift, Depth = k.y }); ballSkin.Add(MakeSkin(s, i, back.MultiplyPoint3x4(at - nn * k.y)));
        }
    }

    /// <summary>The cape rests on the moving skirt, not on where the skirt would be without physics.</summary>
    private void SkirtBalls()
    {
        List<float3> taken = new List<float3>();
        for (int i = 0; i < startList.Count; i++) { float3 at = startList[i]; if (at.z > 0.0f) continue; bool free = true; foreach (float3 o in taken) if (math.distancesq(o, at) < 0.030f * 0.030f) { free = false; break; } if (!free) continue; taken.Add(at); ballList.Add(new Ball { Particle = i, Mask = CapeMask, Radius = 0.036f, Depth = 0.030f }); ballSkin.Add(skinList[i]); }
    }

    /// <summary>The cape falls over the scabbard on the left hip, the skirt stays inside it.</summary>
    private void SheathBalls(Source s)
    {
        Transform a = null, b = null; foreach (Transform t in GetComponentsInChildren<Transform>(true)) { if (t.name == "SheathMouth") a = t; else if (t.name == "SheathEnd") b = t; }
        int hips = bones.FindIndex(x => x.name == "Hips"); if (a == null || b == null || hips < 0) return;
        Matrix4x4 back = s.R.transform.worldToLocalMatrix * transform.localToWorldMatrix; // the points are kept in the space of the character, bind pose
        for (int i = 0; i <= 14; i++) { ballList.Add(new Ball { Particle = -1, Mask = i > 2 ? 3 : CapeMask, Radius = 0.030f, Depth = 0.024f }); ballSkin.Add(new Skin { Bone = new int4(hips, hips, hips, hips), Weight = new float4(1f, 0f, 0f, 0f), Local = back.MultiplyPoint3x4(Vector3.Lerp(a.localPosition, b.localPosition, i / 14f)) }); }
    }

    private void Allocate()
    {
        Allocator a = Allocator.Persistent; int k = startList.Count; matrices = new NativeArray<float4x4>(bones.Count, a); skins = new NativeArray<Skin>(skinList.ToArray(), a); pins = new NativeArray<float2>(pinList.ToArray(), a); masks = new NativeArray<int>(maskList.ToArray(), a); anchors = new NativeArray<int>(anchorList.ToArray(), a); reach = new NativeArray<float>(reachList.ToArray(), a);
        links = new NativeArray<Link>(linkList.ToArray(), a); tris = new NativeArray<int3>(triList.ToArray(), a); balls = new NativeArray<Ball>(ballList.ToArray(), a); ballSkins = new NativeArray<Skin>(ballSkin.ToArray(), a); points = new NativeArray<Point>(pointList.ToArray(), a);
        p = new NativeArray<float3>(k, a); v = new NativeArray<float3>(k, a); q = new NativeArray<float3>(k, a); n = new NativeArray<float3>(k, a); t0 = new NativeArray<float3>(k, a); t1 = new NativeArray<float3>(k, a);
        c0 = new NativeArray<float3>(ballList.Count, a); c1 = new NativeArray<float3>(ballList.Count, a); c = new NativeArray<float3>(ballList.Count, a); move = new NativeArray<float3>(ballList.Count, a);
        g = new NativeArray<float3>(k, a); stray = new NativeArray<int>(k, a);
        near = new NativeArray<int>(k * Slots, a); nearCount = new NativeArray<int>(k, a);
        outP = new NativeArray<float3>(pointList.Count, a); outN = new NativeArray<float3>(pointList.Count, a); outT = new NativeArray<float4>(pointList.Count, a);
    }

    private void OnDestroy()
    {
        if (!matrices.IsCreated) return; matrices.Dispose(); skins.Dispose(); pins.Dispose(); masks.Dispose(); anchors.Dispose(); reach.Dispose(); links.Dispose(); tris.Dispose(); balls.Dispose(); ballSkins.Dispose(); points.Dispose();
        p.Dispose(); v.Dispose(); q.Dispose(); n.Dispose(); t0.Dispose(); t1.Dispose(); c0.Dispose(); c1.Dispose(); c.Dispose(); move.Dispose(); outP.Dispose(); outN.Dispose(); outT.Dispose(); near.Dispose(); nearCount.Dispose(); g.Dispose(); stray.Dispose();
    }

    private void BuildViews(Source cape, Source tunic, bool[] skirt)
    {
        LODGroup group = GetComponent<LODGroup>(); LOD[] lods = group != null ? group.GetLODs() : new LOD[0];
        for (int i = 0; i < views.Count; i++)
        {
            bool isCape = i == views.Count - 1; SkinnedMeshRenderer src = isCape ? cape.R : tunic.R; GameObject g = new GameObject(isCape ? "Cloth_Cape" : "Cloth_Skirt") { layer = src.gameObject.layer }; g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = views[i].Mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = src.sharedMaterial; r.shadowCastingMode = src.shadowCastingMode; r.receiveShadows = src.receiveShadows; r.renderingLayerMask = src.renderingLayerMask;
            for (int l = 0; l < lods.Length; l++) if (isCape || l == 0) { Renderer[] o = lods[l].renderers; Array.Resize(ref o, o.Length + 1); o[o.Length - 1] = r; lods[l].renderers = o; }
        }
        foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name.StartsWith("Mesh_Cape")) r.forceRenderingOff = true;
        if (simulateSkirt)
        {
            Mesh top = Instantiate(tunic.R.sharedMesh); top.name = tunic.R.sharedMesh.name + "_NoSkirt"; List<int> keep = new List<int>(); for (int t = 0; t < tunic.Tris.Length; t += 3) if (!skirt[tunic.Tris[t]]) { keep.Add(tunic.Tris[t]); keep.Add(tunic.Tris[t + 1]); keep.Add(tunic.Tris[t + 2]); }
            top.SetTriangles(keep, 0); tunic.R.sharedMesh = top;
        }
        if (group != null) group.SetLODs(lods);
    }

    private void LateUpdate()
    {
        float real = Time.deltaTime, dt = Mathf.Min(real, 0.05f); if (!ready || dt <= 0f) return; System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        Vector3 root = transform.position, velocity = (root - lastRoot) / real; if ((root - lastRoot).sqrMagnitude > 1f) { fresh = true; velocity = Vector3.zero; lastRise = 0f; } Vector3 along = fresh ? Vector3.zero : new Vector3(root.x - lastRoot.x, 0f, root.z - lastRoot.z) * Calm; lastRoot = root; float plunge = Mathf.InverseLerp(3.4f, 5f, -velocity.y), lift = Mathf.Lerp(airborneLift, 1f, plunge), carry = (velocity.y - lastRise) * (1f - lift) / dt; lastRise = velocity.y; // long falls blow the cloth up, short jumps only lift it
        float yaw = transform.eulerAngles.y, spin = Mathf.DeltaAngle(lastYaw, yaw); lastYaw = yaw; spin = fresh ? 0f : spin * spinAlong * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(150f, 420f, Mathf.Abs(spin) / real));
        for (int i = 0; i < bones.Count; i++) matrices[i] = bones[i].localToWorldMatrix * binds[i];
        Vector3 ground = root, up = Vector3.up; RaycastHit hit; if (OnFloor && Physics.Raycast(root + Vector3.up * 0.6f - transform.forward * 0.2f, Vector3.down, out hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { ground = hit.point; if (hit.normal.y > 0.85f) up = hit.normal; } else ground = root + Vector3.down * 5f; // logs and rocks are steep: only their height counts, or the cape is swept aside
        groundUp = fresh ? up : Vector3.Slerp(groundUp, up, 1f - Mathf.Exp(-10f * dt)); up = groundUp;
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * stepsPerSecond), 2, 14); float3x4 leg = new float3x4(legs[0].position, legs[1].position, legs[2].position, legs[3].position); if (fresh) legWas = leg;
        new Solve
        {
            Fresh = fresh ? 1 : 0, Steps = steps, Iterations = iterations, Skirt = skirtCount, CapeFrom = capeFrom, SkirtTo = skirtTo, H = dt / steps, Clock = Time.time, Margin = margin, Friction = friction, Keep = Mathf.Exp(-damping * dt / steps), Gravity = new float3(0f, carry - gravity, 0f), Wind = wind + Vector3.up * (velocity.y * (1f - lift)), Edge = 0.12f + 0.40f * plunge, Travel = velocity, Ground = ground, Up = up, Linear = linearDrag, Quadratic = quadraticDrag,
            M = matrices, Skins = skins, Pin = pins, Mask = masks, Anchor = anchors, Reach = reach, Links = links, Tris = tris, Balls = balls, BallSkins = ballSkins, Points = points, P = p, V = v, Q = q, N = n, T0 = t0, T1 = t1, C0 = c0, C1 = c1, C = c, Move = move, OutP = outP, OutN = outN, OutT = outT, Near = near, NearCount = nearCount, Spin = spin * Mathf.Deg2Rad, Along = along, Root = root, ToLocal = transform.worldToLocalMatrix, G = g, Stray = stray, LegWas = legWas, LegNow = leg
        }.Run();
        fresh = false; legWas = leg;
        foreach (View w in views) { w.Mesh.SetVertices(outP, w.First, w.Count); w.Mesh.SetNormals(outN, w.First, w.Count); w.Mesh.SetTangents(outT, w.First, w.Count); }
        Milliseconds = Mathf.Lerp(Milliseconds, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
    }

    [BurstCompile(FloatMode = FloatMode.Fast)]
    private struct Solve : IJob
    {
        public int Fresh, Steps, Iterations, Skirt, CapeFrom, SkirtTo; public float Spin; public float3 Root, Along; public float H, Clock, Margin, Friction, Keep, Linear, Quadratic, Edge; public float3 Gravity, Wind, Travel, Ground, Up; public float4x4 ToLocal;
        [ReadOnly] public NativeArray<float4x4> M; [ReadOnly] public NativeArray<Skin> Skins; [ReadOnly] public NativeArray<float2> Pin; [ReadOnly] public NativeArray<int> Mask, Anchor; [ReadOnly] public NativeArray<float> Reach; [ReadOnly] public NativeArray<Link> Links; [ReadOnly] public NativeArray<int3> Tris; [ReadOnly] public NativeArray<Ball> Balls; [ReadOnly] public NativeArray<Skin> BallSkins; [ReadOnly] public NativeArray<Point> Points;
        public NativeArray<float3> P, V, Q, N, T0, T1, C0, C1, C, Move, OutP, OutN; public NativeArray<float4> OutT; public NativeArray<int> Near, NearCount, Stray; public NativeArray<float3> G; public float3x4 LegWas, LegNow;

        private float3 Place(in Skin s)
        {
            float4 l = new float4(s.Local, 1f); return (math.mul(M[s.Bone.x], l) * s.Weight.x + math.mul(M[s.Bone.y], l) * s.Weight.y + math.mul(M[s.Bone.z], l) * s.Weight.z + math.mul(M[s.Bone.w], l) * s.Weight.w).xyz;
        }

        private void Normals()
        {
            for (int i = 0; i < N.Length; i++) N[i] = 0f;
            for (int i = 0; i < Tris.Length; i++) { int3 t = Tris[i]; float3 a = P[t.x], k = math.cross(P[t.y] - a, P[t.z] - a); N[t.x] += k; N[t.y] += k; N[t.z] += k; }
            for (int i = 0; i < N.Length; i++) N[i] = math.normalizesafe(N[i], new float3(0f, 0f, -1f));
        }

        private void Collide(int from, int to)
        {
            float gap = from > 0 ? Margin + 0.008f : Margin; // the cape also has to clear laces, buckles and the belt
            for (int i = from; i < to; i++)
            {
                if (Pin[i].x == 0f || Stray[i] != 0) continue; float3 a = P[i];
                for (int e = i * Slots, stop = e + NearCount[i]; e < stop; e++)
                {
                    int b = Near[e]; Ball k = Balls[b]; float3 d = a - C[b]; float r = k.Radius + gap, s = math.dot(d, d); if (s >= r * r) continue;
                    float l = math.sqrt(math.max(s, 1e-10f)); float3 u = d / l; a += u * (r - l); float3 slip = a - Q[i] - Move[b]; slip -= u * math.dot(slip, u); a -= slip * Friction;
                }
                float h = math.dot(a - Ground, Up) - Margin; if (h < 0f && h > -0.30f) { a -= Up * h; float3 slip = a - Q[i]; slip -= Up * math.dot(slip, Up); a -= slip * 0.5f; }
                P[i] = a;
            }
        }

        /// <summary>Skirt cloth that slipped past a thigh is led back to its own side instead of staying caught behind the leg.</summary>
        private void Untangle(float f)
        {
            float3x4 leg = LegWas + (LegNow - LegWas) * f;
            for (int i = 0; i < Skirt; i++)
            {
                if (Pin[i].x == 0f) continue; int was = Stray[i], now = 0;
                for (int l = 0; l < 2; l++)
                {
                    float3 a = leg[l * 2], ab = leg[l * 2 + 1] - a, o = P[i] - a - ab * math.saturate(math.dot(P[i] - a, ab) / math.max(math.dot(ab, ab), 1e-6f)); float depth = math.dot(o, G[i]);
                    if (depth < (was == l + 1 ? 0.055f : -0.01f) && math.lengthsq(o - G[i] * depth) < 0.0049f) now = l + 1;
                }
                Stray[i] = now; if (now != 0) { float3 d = G[i] * 0.006f; P[i] += d; Q[i] += d; }
            }
        }

        public void Execute()
        {
            int count = P.Length;
            if (Spin != 0f) { quaternion turn = quaternion.RotateY(Spin); for (int i = Skirt; i < count; i++) { P[i] = Root + math.mul(turn, P[i] - Root); V[i] = math.mul(turn, V[i]); } }
            if (math.any(Along != 0f)) for (int i = Skirt; i < count; i++) P[i] += Along;
            for (int i = 0; i < count; i++) { T0[i] = T1[i]; T1[i] = Place(Skins[i]); }
            for (int b = 0; b < Balls.Length; b++) { C0[b] = C1[b]; C1[b] = Place(BallSkins[b]); }
            if (Fresh == 1) { for (int i = 0; i < count; i++) { T0[i] = P[i] = Q[i] = T1[i]; V[i] = 0f; } for (int b = 0; b < Balls.Length; b++) C[b] = C0[b] = C1[b]; }
            for (int i = 0; i < Skirt; i++) { G[i] = 0f; if (Fresh == 1) Stray[i] = 0; }
            for (int i = 0; i < Tris.Length; i++) { int3 t = Tris[i]; if (t.x >= Skirt) continue; float3 a = T1[t.x], k = math.cross(T1[t.y] - a, T1[t.z] - a); G[t.x] += k; G[t.y] += k; G[t.z] += k; }
            for (int i = 0; i < Skirt; i++) G[i] = math.normalizesafe(G[i], Up);
            // Balls that can matter to each particle during this frame.
            for (int b = 0; b < Balls.Length; b++) { int k = Balls[b].Particle; Move[b] = k < 0 ? C1[b] : C[b] + (T1[k] - T0[k]); }
            for (int i = 0; i < count; i++)
            {
                int found = 0; if (Pin[i].x > 0f) { float3 here = P[i], soon = here + T1[i] - T0[i]; int first = i < Skirt ? 0 : CapeFrom, stop = i < Skirt ? SkirtTo : Balls.Length; for (int b = first; b < stop && found < Slots; b++) { float r = Balls[b].Radius + 0.045f; r *= r; if (math.distancesq(Move[b], soon) < r || math.distancesq(C[b], here) < r) Near[i * Slots + found++] = b; } }
                NearCount[i] = found;
            }
            float gusty = math.length(Travel) * 0.10f + 0.04f;

            for (int step = 0; step < Steps; step++)
            {
                float f = (step + 1f) / Steps, now = Clock + H * step; Normals();
                for (int i = 0; i < count; i++)
                {
                    Q[i] = P[i]; if (Pin[i].x == 0f) { P[i] = math.lerp(T0[i], T1[i], f); continue; }
                    float3 a = P[i], w = Wind * new float3(1f, 0f, 1f) * (0.6f + 0.4f * math.sin(now * 0.9f + a.x * 0.7f + a.z * 0.5f)) + new float3(0f, Wind.y, 0f) + gusty * new float3(math.sin(now * 7.3f + a.y * 9f + a.x * 4f), 0.35f * math.sin(now * 5.1f + a.x * 11f + a.y * 6f), math.cos(now * 6.1f + a.y * 8f + a.x * 5f));
                    float3 air = w - V[i], k = N[i]; float head = math.dot(air, k); float3 vel = V[i] + H * (Gravity + k * (head * (Linear + Quadratic * math.min(math.abs(head), 6f))) + air * Edge);
                    P[i] = a + vel * H;
                }
                for (int it = 0; it < Iterations; it++)
                    for (int e = 0; e < Links.Length; e++)
                    {
                        Link k = Links[e]; float wa = Pin[k.A].x, wb = Pin[k.B].x; float3 d = P[k.B] - P[k.A]; float l = math.length(d); if (l < 1e-6f) continue; d *= (l - k.Rest) / (l * (wa + wb)) * k.K; P[k.A] += d * wa; P[k.B] -= d * wb;
                    }
                for (int i = 0; i < count; i++)
                {
                    float2 pin = Pin[i]; if (pin.x == 0f) continue; if (pin.y > 0f) P[i] += (math.lerp(T0[i], T1[i], f) - P[i]) * pin.y;
                    int at = Anchor[i]; if (at >= 0) { float3 d = P[i] - P[at]; float l = math.length(d); if (l > Reach[i]) P[i] -= d * (1f - Reach[i] / l); }
                }
                for (int b = 0; b < Balls.Length; b++) if (Balls[b].Particle < 0) { float3 at = math.lerp(C0[b], C1[b], f); Move[b] = at - C[b]; C[b] = at; }
                Untangle(f); Collide(0, Skirt);
                for (int b = 0; b < Balls.Length; b++) if (Balls[b].Particle >= 0) { int k = Balls[b].Particle; float3 at = P[k] - N[k] * Balls[b].Depth; Move[b] = at - C[b]; if (Fresh == 1 && step == 0) Move[b] = 0f; C[b] = at; }
                Collide(Skirt, count);
                for (int i = 0; i < count; i++) { float3 rel = ((P[i] - Q[i]) / H - Travel) * Keep, vel = Travel + rel; float s = math.length(rel); if (s > 12f) vel = Travel + rel * (12f / s); V[i] = vel; }
            }

            Normals();
            for (int i = 0; i < Points.Length; i++)
            {
                Point o = Points[i]; float3 k = N[o.P], e = P[o.Next] - P[o.P]; e = math.normalizesafe(e - k * math.dot(e, k), new float3(1f, 0f, 0f)); float3 t = e * o.Ta + math.cross(k, e) * o.Tb;
                OutP[i] = math.transform(ToLocal, P[o.P] + k * o.Offset); OutN[i] = math.rotate(ToLocal, k * o.Side); OutT[i] = new float4(math.rotate(ToLocal, t), o.Tw);
            }
        }
    }
}
