using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Lays out the test area: ground, pond, paths, plants, rocks and the furnished cottage. Safe to run again.</summary>
public static class EnvBuild
{
    public static readonly Vector3 House = new Vector3(19f, -0.57f, 16f); public const float HouseYaw = 229f, Water = -1.75f, Pad = -0.55f;
    private static readonly Vector2[][] Paths =
    {
        new[] { new Vector2(4.2f, 7.5f), new Vector2(7f, 8.6f), new Vector2(10.5f, 9.3f), new Vector2(13.6f, 10.6f), new Vector2(15.6f, 12.3f) },
        new[] { new Vector2(14.2f, 11.1f), new Vector2(16.4f, 9.6f), new Vector2(18.6f, 8.4f), new Vector2(19.6f, 6.4f) },
        new[] { new Vector2(15.2f, 12.2f), new Vector2(13.6f, 14.6f), new Vector2(13.9f, 18.2f), new Vector2(16.2f, 21.2f) },
    };

    private static float SS(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
    private static float Noise(float x, float z, float s) { return Mathf.PerlinNoise(x / s + 41.3f, z / s + 17.9f); }

    private static float PathDistance(Vector2 p)
    {
        float d = 1e9f; foreach (Vector2[] l in Paths) for (int i = 0; i < l.Length - 1; i++) { Vector2 a = l[i], b = l[i + 1], ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); d = Mathf.Min(d, (a + ab * t - p).magnitude); } return d;
    }

    public static Vector3 FromHouse(float bx, float by, float bz) { return House + Quaternion.Euler(0f, HouseYaw, 0f) * new Vector3(-bx, bz, -by); }
    /// <summary>World point in the plan axes of the house model: x along the ridge, y to the back.</summary>
    private static Vector2 Plan(float x, float z) { Vector3 v = Quaternion.Euler(0f, -HouseYaw, 0f) * (new Vector3(x, 0f, z) - new Vector3(House.x, 0f, House.z)); return new Vector2(-v.x, -v.z); }
    private static float HouseGap(float x, float z) { Vector2 p = Plan(x, z); return new Vector2(Mathf.Max(0f, Mathf.Max(-4.1f - p.x, p.x - 4.8f)), Mathf.Max(0f, Mathf.Abs(p.y) - 2.7f)).magnitude; }

    // ---- ground ------------------------------------------------------------------------------------------------------
    public static string Ground()
    {
        Terrain t = Terrain.activeTerrain; TerrainData d = t.terrainData; Vector3 o = t.transform.position, s = d.size; int n = d.heightmapResolution; float[,] h = d.GetHeights(0, 0, n, n); int wet = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = o.x + s.x * i / (n - 1f), z = o.z + s.z * j / (n - 1f), y = h[j, i] * s.y + o.y, r = new Vector2(x - House.x + 1f, z - House.z + 1f).magnitude;
                y = Mathf.Lerp(y, Pad, SS(12.5f, 7.6f, r));
                if (x > 2f && x < 33f && z > -25f && z < 8f)
                {
                    float shore = new Vector2((x - 21f) / 7.5f, (z - 0.5f) / 5.6f).magnitude; y -= SS(1.25f, 0.35f, shore) * 0.55f; float deep = Mathf.Clamp01((-1.5f - y) / 0.75f); y -= deep * 0.30f + (Noise(x, z, 2.3f) - 0.5f) * 0.16f * deep; y = Mathf.Max(y, Water - 0.78f); if (y < Water) wet++;
                }
                h[j, i] = Mathf.Clamp01((y - o.y) / s.y);
            }
        d.SetHeights(0, 0, h);
        string[] tex = { "forest_leaves_02", "forrest_ground_01", "rocky_trail", "mossy_rock" }; float[] tile = { 4.1f, 3.3f, 2.7f, 5.2f }; Color[] tint = { new Color(0.62f, 0.58f, 0.52f), new Color(0.74f, 0.78f, 0.60f), new Color(0.80f, 0.74f, 0.66f), new Color(0.95f, 0.92f, 0.86f) };
        TerrainLayer[] l = d.terrainLayers; for (int k = 0; k < 4; k++) { l[k].diffuseTexture = EnvImport.Tex(tex[k] + "_D"); l[k].normalMapTexture = EnvImport.Tex(tex[k] + "_N"); l[k].normalScale = k == 2 ? 1.2f : 1f; l[k].tileSize = Vector2.one * tile[k]; l[k].smoothness = 0.05f; l[k].metallic = 0f; l[k].diffuseRemapMin = Vector4.zero; l[k].diffuseRemapMax = new Vector4(tint[k].r, tint[k].g, tint[k].b, 1f); EditorUtility.SetDirty(l[k]); }
        int m = d.alphamapWidth; float[,,] a = d.GetAlphamaps(0, 0, m, m);
        for (int j = 0; j < m; j++)
            for (int i = 0; i < m; i++)
            {
                float u = (i + 0.5f) / m, v = (j + 0.5f) / m, x = o.x + s.x * u, z = o.z + s.z * v, y = d.GetInterpolatedHeight(u, v) + o.y; if (x < 0f || x > 34f || z < -27f || z > 30f) continue;
                float wob = (Noise(x, z, 1.1f) - 0.5f) * 1.1f + (Noise(x, z, 0.35f) - 0.5f) * 0.5f, path = SS(1.25f, 0.45f, PathDistance(new Vector2(x, z)) + wob), yard = SS(1.5f, 0.2f, HouseGap(x, z) + wob * 0.9f); path = Mathf.Max(path, yard * 0.85f);
                float beach = SS(-1.38f, -1.62f, y + wob * 0.16f); path = Mathf.Max(path, beach * (y < Water ? 0.85f : 0.65f)); float near = SS(15f, 9f, new Vector2(x - House.x, z - House.z).magnitude);
                float f = Mathf.Lerp(a[j, i, 0], Mathf.Min(a[j, i, 0], 0.15f + 0.5f * SS(0.55f, 0.75f, Noise(x, z, 4f))), near), g = Mathf.Max(a[j, i, 1], near * 0.8f), rk = a[j, i, 3], old = a[j, i, 2]; path = Mathf.Max(path, old); float rest = 1f - path, sum = Mathf.Max(1e-4f, f + g + rk); a[j, i, 0] = f / sum * rest; a[j, i, 1] = g / sum * rest; a[j, i, 3] = rk / sum * rest; a[j, i, 2] = path;
            }
        d.SetAlphamaps(0, 0, a); t.Flush(); EditorUtility.SetDirty(d); return "ground, wet samples " + wet;
    }

    // ---- plants ------------------------------------------------------------------------------------------------------
    private static GameObject Pre(string n) { return AssetDatabase.LoadAssetAtPath<GameObject>(EnvImport.Root + "Prefabs/" + n + ".prefab") ?? AssetDatabase.LoadAssetAtPath<GameObject>(EnvImport.Old + "Prefabs/" + n + ".prefab"); }

    public static string Plants()
    {
        Terrain t = Terrain.activeTerrain; TerrainData d = t.terrainData; Vector3 o = t.transform.position, s = d.size; UnityEngine.Random.InitState(77); Func<float, float, float> H = (x, z) => t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
        string[] tree = { "Spruce_A", "Spruce_B", "Spruce_C", "Spruce_D", "Broad_A", "Broad_B", "Bush_A", "Bush_B" }; List<TreeInstance> keep = new List<TreeInstance>(); List<Vector2> at = new List<Vector2>(); TreeInstance[] had = d.treeInstances; int m = d.alphamapWidth; float[,,] a = d.GetAlphamaps(0, 0, m, m);
        Func<float, float, int, float> L = (x, z, k) => a[Mathf.Clamp((int)((z - o.z) / s.z * m), 0, m - 1), Mathf.Clamp((int)((x - o.x) / s.x * m), 0, m - 1), k];
        d.treePrototypes = tree.Select(n => new TreePrototype { prefab = Pre(n), bendFactor = 0f }).ToArray();
        Action<float, float, int, float> add = (x, z, k, sc) => { at.Add(new Vector2(x, z)); keep.Add(new TreeInstance { position = new Vector3((x - o.x) / s.x, 0f, (z - o.z) / s.z), prototypeIndex = k, heightScale = sc * UnityEngine.Random.Range(0.94f, 1.08f), widthScale = sc, rotation = UnityEngine.Random.value * 6.28f, color = Color.white, lightmapColor = Color.white }); };
        Func<float, float, float, bool> clear = (x, z, gap) => new Vector2(x - House.x, z - House.z).magnitude > 9.8f && PathDistance(new Vector2(x, z)) > gap && L(x, z, 2) < 0.2f && H(x, z) > Water + 0.25f;
        foreach (TreeInstance q in had) { if (q.prototypeIndex > 5) continue; float x = q.position.x * s.x + o.x, z = q.position.z * s.z + o.z; if (!clear(x, z, 2.6f)) continue; int k = q.prototypeIndex; if (k < 2 && UnityEngine.Random.value < 0.22f) k = 3; else if (k < 3 && Noise(x, z, 17f) > 0.60f && UnityEngine.Random.value < 0.55f) k = UnityEngine.Random.value < 0.6f ? 4 : 5; add(x, z, k, Mathf.Clamp(q.widthScale, 0.75f, 1.25f)); }
        int broad = 0, bush = 0;
        for (int i = 0; i < 9000 && (broad < 34 || bush < 95); i++)
        {
            float x = UnityEngine.Random.Range(-42f, 46f), z = UnityEngine.Random.Range(-45f, 60f); if (!clear(x, z, 2.4f)) continue; float near = at.Count == 0 ? 99f : at.Min(p => (p - new Vector2(x, z)).sqrMagnitude); bool edge = L(x, z, 1) > 0.25f && L(x, z, 0) > 0.05f || H(x, z) < Water + 0.7f;
            if (broad < 34 && edge && near > 20f && Mathf.Abs(x - 4f) > 5.5f) { add(x, z, UnityEngine.Random.value < 0.55f ? 4 : 5, UnityEngine.Random.Range(0.8f, 1.2f)); broad++; } else if (bush < 95 && near > 2.2f && Mathf.Abs(x - 4f) > 3.6f) { add(x, z, UnityEngine.Random.value < 0.5f ? 6 : 7, UnityEngine.Random.Range(0.7f, 1.35f)); bush++; }
        }
        d.SetTreeInstances(keep.ToArray(), true);

        Func<string, float, float, float, float, DetailPrototype> proto = (n, w0, w1, h0, h1) => new DetailPrototype { prototype = Pre(n), usePrototypeMesh = true, renderMode = DetailRenderMode.VertexLit, useInstancing = true, minWidth = w0, maxWidth = w1, minHeight = h0, maxHeight = h1, noiseSpread = 0.3f, healthyColor = Color.white, dryColor = Color.white, density = 1f, targetCoverage = 1f, alignToGround = 0.6f };
        d.detailPrototypes = new[] { proto("GrassPH", 0.75f, 1.2f, 0.65f, 1.2f), proto("GrassPH", 0.55f, 0.85f, 0.32f, 0.55f), proto("FernPH_a", 0.8f, 1.5f, 0.8f, 1.6f), proto("FernPH_d", 0.8f, 1.5f, 0.8f, 1.5f), proto("Flower_Pink", 0.8f, 1.15f, 0.7f, 1.1f), proto("Flower_Yellow", 0.7f, 1.05f, 0.6f, 1.0f), proto("Flower_Weed", 0.9f, 1.4f, 0.9f, 1.5f), proto("Flower_Nettle", 1.0f, 1.6f, 1.1f, 2.0f) };
        int r = d.detailResolution; int[][,] map = new int[8][,]; for (int k = 0; k < 8; k++) map[k] = new int[r, r]; Bounds ruin = GameObject.Find("Ruin").GetComponent<Renderer>().bounds; int count = 0;
        for (int j = 0; j < r; j++)
            for (int i = 0; i < r; i++)
            {
                float u = (i + 0.5f) / r, v = (j + 0.5f) / r, x = o.x + s.x * u, z = o.z + s.z * v, y = d.GetInterpolatedHeight(u, v) + o.y; float path = L(x, z, 2), forest = L(x, z, 0), grass = L(x, z, 1), rock = L(x, z, 3), gap = HouseGap(x, z); if (y < Water + 0.04f || gap < 0.12f || path > 0.72f || rock > 0.6f || d.GetSteepness(u, v) > 38f) continue;
                float q = UnityEngine.Random.value, clump = Noise(x, z, 3.1f), tall = grass * (0.42f + 0.5f * SS(0.35f, 0.62f, clump)) * (1f - path) * SS(0.5f, 0.0f, path) + forest * 0.035f; bool shore = y < Water + 0.55f && x > 0f && x < 34f && z < 9f; if (shore) tall = Mathf.Max(tall, 0.45f * SS(0.3f, 0.6f, clump)); if (gap < 2.2f) tall *= 0.25f;
                if (q < tall) { map[0][j, i] = 1; count++; } else if (UnityEngine.Random.value < (grass * 0.55f + forest * 0.10f + path * 0.10f) * (1f - 0.7f * path)) { map[1][j, i] = 1; count++; }
                float e = UnityEngine.Random.value, fern = forest * 0.030f * SS(0.45f, 0.7f, Noise(x, z, 6.3f)) + forest * 0.004f; if (e < fern) map[UnityEngine.Random.value < 0.5f ? 2 : 3][j, i] = 1;
                float bloom = grass * (1f - path); if (UnityEngine.Random.value < bloom * 0.11f * SS(0.58f, 0.74f, Noise(x + 50f, z, 5.2f))) map[4][j, i] = 1; if (UnityEngine.Random.value < bloom * 0.10f * SS(0.52f, 0.72f, Noise(x, z + 90f, 4.4f)) + (gap < 7f ? 0.02f * bloom : 0f)) map[5][j, i] = 1; if (UnityEngine.Random.value < bloom * 0.07f * SS(0.55f, 0.75f, Noise(x - 70f, z, 4.9f))) map[6][j, i] = 1; if (gap > 0.60f && gap < 1.5f && Plan(x, z).y > -2.4f && UnityEngine.Random.value < 0.22f * SS(0.4f, 0.6f, Noise(x, z, 1.7f))) map[7][j, i] = 1;
                if (x > ruin.min.x - 0.2f && x < ruin.max.x + 0.2f && z > ruin.min.z + 0.6f && z < ruin.max.z - 0.6f) { map[0][j, i] = 0; }
            }
        for (int k = 0; k < 8; k++) d.SetDetailLayer(0, 0, k, map[k]); t.detailObjectDistance = 62f; t.detailObjectDensity = 1f; t.treeDistance = 400f; t.treeBillboardDistance = 400f; t.Flush(); EditorUtility.SetDirty(d); return "trees " + keep.Count + " broad " + keep.Count(q => q.prototypeIndex == 4 || q.prototypeIndex == 5) + " bushes " + bush + " grass " + count;
    }

    // ---- loose things ---------------------------------------------------------------------------------------------------
    private static Transform parent;
    private static GameObject Put(GameObject src, string name, Vector3 at, Quaternion rot, float scale, bool collide = false, bool shadows = true)
    {
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(src); g.name = name; g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, rot); g.transform.localScale = Vector3.one * scale; if (collide) foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; if (!shadows) foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; return g;
    }

    private static Transform Fresh(string n) { GameObject g = GameObject.Find(n); if (g != null) UnityEngine.Object.DestroyImmediate(g); parent = new GameObject(n).transform; return parent; }
    private static Vector3 OnGround(float x, float z, float sink = 0f) { Terrain t = Terrain.activeTerrain; return new Vector3(x, t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y - sink, z); }

    public static string Rocks()
    {
        GameObject old = GameObject.Find("Rocks"); List<Vector4> spots = new List<Vector4>(); if (old != null) { foreach (Transform c in old.transform) spots.Add(new Vector4(c.position.x, c.position.z, c.eulerAngles.y, c.localScale.x)); UnityEngine.Object.DestroyImmediate(old); }
        else { string saved = EditorPrefs.GetString("EnvRocks", ""); foreach (string q in saved.Split('|')) { string[] w = q.Split(';'); if (w.Length == 4) spots.Add(new Vector4(float.Parse(w[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[3], System.Globalization.CultureInfo.InvariantCulture))); } }
        EditorPrefs.SetString("EnvRocks", string.Join("|", spots.Select(q => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1};{2};{3}", q.x, q.y, q.z, q.w)))); Fresh("Nature"); UnityEngine.Random.InitState(5); int n = 0;
        foreach (Vector4 q in spots) { if (HouseGap(q.x, q.y) < 2.5f || PathDistance(new Vector2(q.x, q.y)) < 1.3f) continue; bool big = q.w > 1.25f && UnityEngine.Random.value < 0.6f; string p = big ? "RockA_" + "abcdef"[n % 6] : "RockB_" + "abcdefg"[n % 7]; Put(Pre(p), p, OnGround(q.x, q.y, 0.10f * q.w), Quaternion.Euler(UnityEngine.Random.Range(-6f, 6f), q.z, UnityEngine.Random.Range(-6f, 6f)), q.w * (big ? 0.8f : 0.95f)); n++; }
        for (int i = 0, k = 0; i < 6000 && k < 34; i++) { float x = UnityEngine.Random.Range(4f, 31f), z = UnityEngine.Random.Range(-22f, 8f); Vector3 g = OnGround(x, z); if (g.y < Water - 0.22f || g.y > Water + 0.16f || (new Vector2(x, z) - new Vector2(19.6f, 5f)).magnitude < 2.6f) continue; float sc = Mathf.Pow(UnityEngine.Random.value, 2f) * 0.62f + 0.16f; Put(Pre("RockB_" + "abcdefg"[k % 7]), "Shore rock", g - Vector3.up * 0.12f * sc, Quaternion.Euler(UnityEngine.Random.Range(-9f, 9f), UnityEngine.Random.value * 360f, UnityEngine.Random.Range(-9f, 9f)), sc); k++; n++; }
        float[,] st = { { -4.5f, 6.5f, 20f, 1f }, { 9.2f, 14.2f, 110f, 0.8f }, { -10.4f, -10.8f, 200f, 1.1f }, { 27.5f, 11f, 60f, 0.9f }, { 0.5f, 27f, 300f, 0.95f } }; for (int i = 0; i < 5; i++) Put(Pre("Stump"), "Stump", OnGround(st[i, 0], st[i, 1], 0.09f), Quaternion.Euler(0f, st[i, 2], 0f), st[i, 3]);
        float[,] dt = { { 13.2f, -6.4f, 35f, 1f, 0.02f }, { -9.5f, 4f, 100f, 1.15f, 0.06f }, { 26f, 21f, 160f, 1f, 0.05f } }; for (int i = 0; i < 3; i++) { Vector3 g = OnGround(dt[i, 0], dt[i, 1], 0f); Vector3 up = Terrain.activeTerrain.terrainData.GetInterpolatedNormal((g.x + 85f) / 170f, (g.z + 85f) / 170f); Put(Pre("DeadTrunk"), "Dead trunk", g - up * dt[i, 4], Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, dt[i, 2], 0f), dt[i, 3]); }
        for (int i = 0, k = 0; i < 3000 && k < 46; i++) { float x = UnityEngine.Random.Range(-30f, 38f), z = UnityEngine.Random.Range(-30f, 45f); if (HouseGap(x, z) < 1.4f) continue; Vector3 g = OnGround(x, z); if (g.y < Water + 0.05f) continue; Vector3 up = Terrain.activeTerrain.terrainData.GetInterpolatedNormal((x + 85f) / 170f, (z + 85f) / 170f); Put(Pre("Branch_" + "abc"[k % 3]), "Branch", g - up * 0.01f, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f), UnityEngine.Random.Range(0.8f, 1.4f)); k++; }
        return "rocks " + n;
    }

    /// <summary>A ruined wall a little higher than a person can reach: the place to try hanging, moving along an edge and climbing.</summary>
    public static string OldWall()
    {
        Vector2 c = new Vector2(-3.6f, 11.4f); const float yaw = 22f; Terrain t = Terrain.activeTerrain; TerrainData d = t.terrainData; Vector3 o = t.transform.position, s = d.size; Quaternion q = Quaternion.Euler(0f, yaw, 0f); float low = 9f, high = -9f;
        for (int i = -6; i <= 6; i++) for (int j = -1; j <= 1; j++) { Vector3 w = q * new Vector3(i * 0.55f, 0f, j * 0.3f); float y = OnGround(c.x + w.x, c.y + w.z).y; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
        Fresh("Old wall"); Put(EnvImport.Model("OldWall"), "Old wall", new Vector3(c.x, low - 0.02f, c.y), q, 1f, true);
        Func<float, float, Vector2> local = (x, z) => { Vector3 w = Quaternion.Inverse(q) * new Vector3(x - c.x, 0f, z - c.y); return new Vector2(Mathf.Abs(w.x), w.z); };
        TreeInstance[] had = d.treeInstances; TreeInstance[] keep = had.Where(x => { Vector2 l = local(x.position.x * s.x + o.x, x.position.z * s.z + o.z); return l.x > 5.2f || Mathf.Abs(l.y) > 3.4f; }).ToArray(); d.SetTreeInstances(keep, true);
        int r = d.detailResolution, gone = 0; for (int k = 0; k < d.detailPrototypes.Length; k++) { int[,] m = d.GetDetailLayer(0, 0, r, r, k); for (int j = 0; j < r; j++) for (int i = 0; i < r; i++) { if (m[j, i] == 0) continue; Vector2 l = local(o.x + s.x * (i + 0.5f) / r, o.z + s.z * (j + 0.5f) / r); if (l.x < 3.4f && Mathf.Abs(l.y) < 0.36f) { m[j, i] = 0; gone++; } } d.SetDetailLayer(0, 0, k, m); }
        GameObject nature = GameObject.Find("Nature"); int moved = 0; if (nature != null) foreach (Transform x in nature.transform.Cast<Transform>().ToArray()) { Vector2 l = local(x.position.x, x.position.z); if (l.x < 3.8f && Mathf.Abs(l.y) < 1.9f) { UnityEngine.Object.DestroyImmediate(x.gameObject); moved++; } }
        t.Flush(); EditorUtility.SetDirty(d); return "old wall base " + low.ToString("F2") + " .. " + high.ToString("F2") + " trees removed " + (had.Length - keep.Length) + " grass " + gone + " rocks " + moved;
    }

    /// <summary>Four open sheds in a row behind the ruin. Gaps between the roofs: 2.1, 3.2 and 4.6 m - the last one only goes with the hands.</summary>
    public static string Roofs()
    {
        Transform root = Fresh("Sheds"); float[] at = { -3.3f, 1.4f, 7.2f, 14.4f }; const float z = 24.2f, level = 0.10f; string log = "";
        for (int i = 0; i < at.Length; i++)
        {
            GameObject s = Put(EnvImport.Model("Shed"), "Shed", new Vector3(at[i], level, z), Quaternion.Euler(0f, i == 2 ? 0f : 180f, 0f), 1f);
            BoxCollider roof = s.AddComponent<BoxCollider>(); roof.center = new Vector3(0f, 2.26f, 0f); roof.size = new Vector3(2.6f, 0.18f, 3.0f); BoxCollider wall = s.AddComponent<BoxCollider>(); wall.center = new Vector3(0f, 0.69f, -1.275f); wall.size = new Vector3(2.3f, 1.2f, 0.05f);
            for (int k = 0; k < 4; k++) { BoxCollider p = s.AddComponent<BoxCollider>(); p.center = new Vector3(k % 2 == 0 ? -1f : 1f, 0.68f, k < 2 ? -1.18f : 1.18f); p.size = new Vector3(0.16f, 2.76f, 0.16f); }
            Trample(new Vector3(at[i] - 1.2f, 0f, z), new Vector3(at[i] + 1.2f, 0f, z), 1.9f);
        }
        Trample(new Vector3(at[0] - 2.6f, 0f, z), new Vector3(at[3], 0f, z), 1.2f);
        Func<string, float, float, float, float, GameObject> Prop = (n, x, dz, yaw, size) => { GameObject g = Put(EnvImport.Model(n), n, OnGround(x, z + dz), Quaternion.Euler(0f, yaw, 0f), size, true); Bounds b = g.GetComponentInChildren<Renderer>().bounds; foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds); g.transform.position += Vector3.up * (OnGround(x, z + dz).y - b.min.y); return g; };
        for (int k = 0; k < 2; k++) { GameObject c = Prop("wooden_crate_01", at[0] - 1.78f, 0.1f + k * 0.03f, 88f + k * 7f, 1.28f); Bounds b = c.GetComponentInChildren<Renderer>().bounds; c.transform.position += Vector3.up * (b.size.y * k); } // a step up to the first roof
        Prop("wine_barrel_01", at[0] + 0.55f, 0.75f, 20f, 1f); Prop("wine_barrel_01", at[0] - 0.35f, 0.70f, 75f, 1f); Prop("wicker_basket_02", at[1] - 0.6f, 0.75f, 0f, 1f); Prop("wooden_crate_01", at[1] + 0.45f, 0.65f, 12f, 1.15f); Prop("FirewoodBundle", at[2] + 0.5f, -0.85f, 8f, 1.15f); Prop("FirewoodBundle", at[2] - 0.15f, -0.80f, -6f, 1.1f); Prop("wine_barrel_01", at[3] - 0.5f, 0.70f, 40f, 1f); Prop("wooden_bucket_02", at[3] + 0.35f, 0.75f, 0f, 1f);
        Terrain t = Terrain.activeTerrain; TerrainData d = t.terrainData; TreeInstance[] had = d.treeInstances, keep = had.Where(x => { Vector3 w = Vector3.Scale(x.position, d.size) + t.transform.position; return !at.Any(a => Mathf.Abs(w.x - a) < 3.4f && Mathf.Abs(w.z - z) < 3.9f); }).ToArray(); d.SetTreeInstances(keep, true); t.Flush(); EditorUtility.SetDirty(d);
        GameObject nature = GameObject.Find("Nature"); int gone = 0; if (nature != null) foreach (Transform x in nature.transform.Cast<Transform>().ToArray()) if (x.position.x > at[0] - 3f && x.position.x < at[3] + 1.6f && Mathf.Abs(x.position.z - z) < 2.1f) { UnityEngine.Object.DestroyImmediate(x.gameObject); gone++; }
        foreach (Transform x in root.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(x.gameObject, StaticEditorFlags.BatchingStatic);
        return "sheds" + log + " trees removed " + (had.Length - keep.Length) + " things moved " + gone;
    }

    /// <summary>Hearth slab, coals and logs: the strong light of the fire leaves them out, they have a soft glow of their own.</summary>
    public const uint HearthLayers = 2u | 8u;

    /// <summary>The errand: firewood on the bench by the camp fire, the fireplace of the cottage as its goal.</summary>
    public static string Quest()
    {
        Transform cottage = GameObject.Find("Cottage").transform, effects = GameObject.Find("Effects").transform, root = Fresh("Quest"); Transform bench = cottage.Cast<Transform>().Where(x => x.name == "Bench").OrderBy(x => (x.position - new Vector3(12.9f, x.position.y, 7.3f)).sqrMagnitude).First();
        GameObject wood = Put(EnvImport.Model("FirewoodBundle"), "Firewood", bench.position + Vector3.up * 0.47f, bench.rotation * Quaternion.Euler(0f, 5f, 0f), 1f); wood.transform.position += Vector3.up * (bench.position.y + 0.47f - wood.GetComponentInChildren<Renderer>().bounds.min.y);
        Transform hearth = new GameObject("Hearth").transform; hearth.SetParent(root, false); hearth.SetPositionAndRotation(FromHouse(-3.04f, 0f, 0.52f), Quaternion.LookRotation(FromHouse(1f, 0f, 0f) - FromHouse(0f, 0f, 0f)));
        int hidden = 0; foreach (Transform x in effects) if (x.name == "Fire log" && x.position.y > FromHouse(0f, 0f, 0.43f).y) { x.gameObject.SetActive(false); hidden++; } // room for the new wood
        FirewoodQuest q = root.gameObject.AddComponent<FirewoodQuest>(); SerializedObject so = new SerializedObject(q); so.FindProperty("player").objectReferenceValue = GameObject.Find("Player").GetComponent<ScoutPlayer>(); so.FindProperty("bundle").objectReferenceValue = wood.transform; so.FindProperty("hearth").objectReferenceValue = hearth; so.FindProperty("fireLight").objectReferenceValue = GameObject.Find("Fire light").GetComponent<Flicker>();
        so.FindProperty("flames").objectReferenceValue = effects.Find("Fire").GetComponent<ParticleSystem>(); so.FindProperty("embers").objectReferenceValue = effects.Find("Embers").GetComponent<ParticleSystem>(); so.FindProperty("smoke").objectReferenceValue = effects.Find("Chimney smoke").GetComponent<ParticleSystem>(); so.ApplyModifiedPropertiesWithoutUndo();
        cottage.GetComponentsInChildren<Renderer>().First(x => x.name == "In_HearthSlab").renderingLayerMask = HearthLayers;
        GameObject gl = new GameObject("Hearth glow"); gl.transform.SetParent(root, false); gl.transform.position = FromHouse(-2.63f, 0f, 0.93f); Light li = gl.AddComponent<Light>(); li.type = LightType.Point; li.color = new Color(1f, 0.56f, 0.26f); li.intensity = 2.2f; li.range = 3.2f; li.lightmapBakeType = LightmapBakeType.Realtime; li.renderingLayerMask = 8; gl.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>().renderingLayers = 8u; so.FindProperty("glow").objectReferenceValue = gl.AddComponent<Flicker>(); so.ApplyModifiedPropertiesWithoutUndo();
        Trample(new Vector3(11.9f, 0f, 7.2f), new Vector3(10.0f, 0f, 8.9f), 0.75f); Trample(new Vector3(12.9f, 0f, 7.3f), new Vector3(12.2f, 0f, 5.6f), 1.15f); Trample(new Vector3(10.6f, 0f, 5f), new Vector3(12.2f, 0f, 5.6f), 1.0f);
        return "quest: wood at " + wood.transform.position.ToString("F2") + " logs hidden " + hidden;
    }

    /// <summary>Takes the tall grass and flowers away along a line.</summary>
    public static void Trample(Vector3 a, Vector3 b, float radius)
    {
        Terrain t = Terrain.activeTerrain; TerrainData d = t.terrainData; Vector3 o = t.transform.position; Undo.RegisterCompleteObjectUndo(d, "Trample"); float sx = d.size.x / d.detailWidth, sz = d.size.z / d.detailHeight; a.y = b.y = 0f;
        int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radius - o.x) / sx), z0 = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - radius - o.z) / sz), w = Mathf.CeilToInt((Mathf.Abs(a.x - b.x) + 2f * radius) / sx) + 1, h = Mathf.CeilToInt((Mathf.Abs(a.z - b.z) + 2f * radius) / sz) + 1;
        for (int k = 0; k < d.detailPrototypes.Length; k++)
        {
            int[,] m = d.GetDetailLayer(x0, z0, w, h, k); for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) { Vector3 p = new Vector3(o.x + (x0 + x + .5f) * sx, 0f, o.z + (z0 + z + .5f) * sz), n = a + (b - a) * Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude); if ((p - n).magnitude < radius * (.88f + .24f * Mathf.PerlinNoise(p.x * 1.7f, p.z * 1.7f))) m[z, x] = 0; } d.SetDetailLayer(x0, z0, k, m);
        }
        EditorUtility.SetDirty(d);
    }

    private static Transform house, room;
    private static GameObject Prop(string model, float bx, float by, float bz, float yaw, float scale, bool drop, bool collide, bool inside)
    {
        Vector3 at = FromHouse(bx, by, bz); if (drop) { Physics.SyncTransforms(); RaycastHit hit; if (Physics.Raycast(at + Vector3.up * 0.02f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point; }
        parent = house; GameObject g = Put(EnvImport.Model(model), model, at, Quaternion.Euler(0f, HouseYaw - yaw, 0f), scale, collide); foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) { r.probeAnchor = inside ? room : null; if (scale < 0.3f) r.shadowCastingMode = ShadowCastingMode.Off; } return g;
    }

    private static Light Lamp(string n, Vector3 at, Color c, float intensity, float range, bool shadow, bool flicker)
    {
        GameObject g = new GameObject(n); g.transform.SetParent(house, false); g.transform.position = at; Light l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowStrength = 0.9f; l.lightmapBakeType = LightmapBakeType.Realtime; g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(); if (flicker) g.AddComponent<Flicker>(); return l;
    }

    public static string Cottage()
    {
        house = Fresh("Cottage"); house.SetPositionAndRotation(House, Quaternion.Euler(0f, HouseYaw, 0f)); room = new GameObject("Room centre").transform; room.SetParent(house, false); room.position = FromHouse(-1.2f, 0f, 1.7f);
        GameObject g = Put(EnvImport.Model("House"), "House", House, Quaternion.Euler(0f, HouseYaw, 0f), 1f);
        foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name == "House_COL") { r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; r.enabled = false; continue; }
            bool inside = r.name.StartsWith("In_"); r.lightProbeUsage = inside ? LightProbeUsage.BlendProbes : LightProbeUsage.Off; r.probeAnchor = inside ? room : null; if (r.name == "Glass" || r.name == "Fringe") r.shadowCastingMode = ShadowCastingMode.Off;
        }
        const float F = 0.30f, U = 2.60f;
        Prop("wooden_table_02", -1.95f, -1.50f, F, 0f, 0.9f, false, true, true); Prop("wooden_stool_02", -1.95f, -0.78f, F, 6f, 1.05f, false, true, true); Prop("wooden_stool_02", -0.92f, -1.62f, F, 82f, 1.05f, false, true, true); Prop("wooden_stool_02", -1.85f, 0.92f, F, -38f, 1.05f, false, true, true);
        Prop("wooden_candlestick", -2.32f, -1.62f, 1.6f, 0f, 1f, true, false, true); GameObject bowl = Prop("wooden_bowl_01", -1.80f, -1.42f, 1.6f, 30f, 1f, true, false, true); for (int i = 0; i < 4; i++) { float an = i * 1.7f; Prop("food_apple_01", -1.80f + Mathf.Cos(an) * 0.062f, -1.42f + Mathf.Sin(an) * 0.062f, 0f, i * 80f, 0.92f, false, false, true).transform.position = bowl.transform.position + house.rotation * new Vector3(-Mathf.Cos(an) * 0.062f, 0.032f + (i == 3 ? 0.05f : 0f), -Mathf.Sin(an) * 0.062f); }
        Prop("carved_wooden_plate", -1.45f, -1.66f, 1.6f, 0f, 1f, true, false, true); Prop("Bed", 2.17f, 1.78f, F, 90f, 1f, false, true, true); Prop("treasure_chest", 2.95f, -0.30f, F, -90f, 1f, false, true, true); Prop("wooden_bookshelf_worn", 2.96f, -1.52f, F, -90f, 1f, false, true, true); Prop("wooden_crate_01", 2.15f, -2.08f, F, 3f, 1f, false, true, true);
        Prop("wine_barrel_01", 0.25f, 1.93f, F, 20f, 0.98f, false, true, true); Prop("wine_barrel_01", -0.55f, 1.95f, F, 140f, 0.98f, false, true, true); Prop("wicker_basket_02", -2.55f, 1.62f, F, 15f, 1f, false, true, true); Prop("wooden_bucket_01", 1.48f, -2.08f, F, 40f, 1f, false, true, true); Prop("Rug", -1.42f, 0.02f, F, 90f, 1f, false, false, true); Prop("Shelf", -0.18f, 2.33f, 1.46f, 180f, 1f, false, true, true);
        Prop("ceramic_pot", -0.45f, 2.21f, 1.75f, 25f, 0.8f, true, false, true); Prop("wooden_bowl_01", 0.12f, 2.21f, 1.75f, 70f, 0.68f, true, false, true); Prop("brass_pot_02", -0.10f, 2.21f, 2.15f, 12f, 0.62f, true, false, true); Prop("wooden_candlestick", 0.26f, 2.21f, 2.15f, 0f, 0.9f, true, false, true); Prop("carved_wooden_plate", -0.55f, 2.21f, 2.15f, 0f, 0.8f, true, false, true);
        Prop("wooden_candlestick", -2.86f, -0.72f, 2.2f, 0f, 1f, true, false, true); Prop("ceramic_pot", -2.86f, 0.62f, 2.2f, 200f, 0.85f, true, false, true); Prop("brass_pan_01", -2.86f, 0.05f, 2.2f, 80f, 1f, true, false, true); Prop("brass_pot_02", -2.42f, 0.66f, 1f, 35f, 0.95f, true, true, true);
        Prop("wicker_basket_02", 2.72f, -1.85f, U, 70f, 0.9f, false, true, true); Prop("wooden_crate_01", 2.92f, 0.95f, U, -90f, 1f, false, true, true); Prop("wooden_lantern_01", 2.95f, 0.80f, 3.6f, 20f, 1f, true, false, true); Prop("Rug", 2.05f, -0.2f, U, 0f, 0.9f, false, false, true);
        GameObject broom = Prop("wooden_broom", 1.36f, -2.13f, F, 10f, 1f, false, false, true); broom.transform.rotation = house.rotation * Quaternion.Euler(-7f, 0f, 0f);
        // outside
        Prop("Bench", -2.20f, -3.06f, 0.02f, 0f, 1f, false, true, false); Prop("wine_barrel_01", 3.75f, -2.95f, 0.02f, 60f, 1f, false, true, false); Prop("wooden_bucket_02", 2.75f, -3.15f, 0.02f, 10f, 1f, false, true, false); Prop("wooden_bucket_01", -3.20f, -3.05f, 0.02f, 80f, 1f, false, true, false); Prop("Well", -4.9f, -6.2f, 0.0f, 25f, 1f, false, true, false); GameObject wb = Prop("wooden_bucket_01", -4.45f, -6.0f, 1.2f, 0f, 0.95f, true, true, false); wb.name = "Well bucket";
        parent = house; GameObject stump = Put(Pre("Stump"), "Chopping block", FromHouse(6.1f, -1.4f, -0.12f), Quaternion.Euler(0f, 40f, 0f), 0.62f); Physics.SyncTransforms(); RaycastHit top; Vector3 axe = stump.transform.position + Vector3.up * 0.4f; if (Physics.Raycast(axe + Vector3.up, Vector3.down, out top, 3f)) axe = top.point; GameObject ax = Put(EnvImport.Model("wooden_axe"), "Axe", axe + Vector3.up * 0.60f + house.rotation * new Vector3(0.05f, 0f, -0.16f), house.rotation * Quaternion.Euler(196f, 20f, 0f), 1.05f);
        Put(EnvImport.Model("stone_fire_pit"), "Fire pit", OnGround(12.2f, 5.6f, 0.03f), Quaternion.Euler(0f, 30f, 0f), 1f, true); Put(EnvImport.Model("Bench"), "Bench", OnGround(10.6f, 5.0f, 0.02f), Quaternion.Euler(0f, 70f, 0f), 1f, true); Put(EnvImport.Model("Bench"), "Bench", OnGround(12.9f, 7.3f, 0.02f), Quaternion.Euler(0f, 195f, 0f), 1f, true);
        Put(EnvImport.Model("Sign"), "Sign", OnGround(6.0f, 6.6f), Quaternion.Euler(0f, -35f, 0f), 1f, true); Put(EnvImport.Model("Jetty"), "Jetty", new Vector3(19.7f, Water + 0.34f, 6.3f), Quaternion.Euler(0f, 0f, 0f), 1f, true);
        Fence(new[] { new Vector2(9.4f, 12.0f), new Vector2(11.6f, 14.9f), new Vector2(11.4f, 19.0f), new Vector2(13.6f, 22.6f) }); Fence(new[] { new Vector2(17.2f, 10.9f), new Vector2(21.6f, 9.0f), new Vector2(25.6f, 11.2f) });
        Lamp("Fire light", FromHouse(-2.72f, 0f, 0.78f), new Color(1f, 0.62f, 0.32f), 6.5f, 7.5f, true, true); Lamp("Table candle", FromHouse(-2.32f, -1.62f, 1.42f), new Color(1f, 0.70f, 0.38f), 1.6f, 3.6f, false, true); Lamp("Mantel candle", FromHouse(-2.80f, -0.72f, 2.06f), new Color(1f, 0.70f, 0.38f), 1.3f, 3.2f, false, true); Lamp("Loft lantern", FromHouse(2.80f, 0.80f, 3.45f), new Color(1f, 0.70f, 0.40f), 2.2f, 4.5f, false, true);
        SkyFill(); return "cottage " + house.childCount + " parts";
    }

    /// <summary>
    /// Daylight that falls in through the windows and the open door: baked area lights for the light probes (which also light the character)
    /// and soft lights without shadows that only reach the interior (rendering layer 2), so that nobody is overexposed when standing next to one.
    /// </summary>
    public static string SkyFill()
    {
        house = GameObject.Find("Cottage").transform; foreach (Light o in house.GetComponentsInChildren<Light>()) if (o.name.StartsWith("Daylight")) UnityEngine.Object.DestroyImmediate(o.gameObject); Color sky = new Color(0.80f, 0.90f, 1f); int n = 0;
        Action<float, float, float, float, float, float, float, Vector2, float> add = (x, y, z, dx, dy, power, range, size, baked) =>
        {
            Vector3 at = FromHouse(x, y, z), to = FromHouse(x + dx, y + dy, z - 0.45f); Light l = Lamp("Daylight " + n, at, sky, power, range, false, false); l.type = LightType.Spot; l.spotAngle = 150f; l.innerSpotAngle = 60f; l.transform.rotation = Quaternion.LookRotation(to - at); Interior(l);
            GameObject g = new GameObject("Daylight area " + n++); g.transform.SetParent(house, false); g.transform.SetPositionAndRotation(FromHouse(x, y, z - 0.05f), Quaternion.LookRotation(FromHouse(x + dx, y + dy, z) - at)); Light a = g.AddComponent<Light>(); a.type = LightType.Rectangle; a.areaSize = size; a.color = sky; a.intensity = baked; a.range = 12f; a.lightmapBakeType = LightmapBakeType.Baked; a.shadows = LightShadows.Soft;
        };
        Vector2 w = new Vector2(0.80f, 0.80f); add(-2.2f, -2.28f, 1.70f, 0f, 1f, 3.6f, 6f, w, DayPower); add(2.45f, -2.28f, 1.70f, 0f, 1f, 3.6f, 6f, w, DayPower); add(-2.15f, 2.28f, 1.70f, 0f, -1f, 4.2f, 6f, w, DayPower); add(2.05f, 2.28f, 1.70f, 0f, -1f, 4.2f, 6f, w, DayPower); add(3.20f, 0f, 3.50f, -1f, 0f, 2.8f, 6f, w * 0.75f, DayPower); add(0.6f, -2.40f, 1.45f, 0f, 1f, 7.5f, 7f, new Vector2(0.95f, 1.9f), DayPower * 0.5f);
        Light fill = Lamp("Daylight fill", FromHouse(-0.6f, 0f, 2.75f), new Color(1f, 0.95f, 0.88f), 1.1f, 7f, false, false); Interior(fill);
        foreach (Renderer r in house.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = r.name.StartsWith("In_") || r.probeAnchor != null ? 3u : 1u; return "fill " + n;
    }

    private const float DayPower = 11f;
    private static void Interior(Light l) { l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>().renderingLayers = 2u; }

    private static void Fence(Vector2[] line)
    {
        parent = house; int n = 0; for (int i = 0; i < line.Length - 1; i++) { Vector2 a = line[i], b = line[i + 1]; float len = (b - a).magnitude; int k = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f)); for (int j = 0; j < k; j++) { Vector2 p = Vector2.Lerp(a, b, (float)j / k), q = Vector2.Lerp(a, b, (j + 1f) / k); Vector3 P = OnGround(p.x, p.y), Q = OnGround(q.x, q.y), dir = Q - P; float pitch = Mathf.Asin(dir.normalized.y) * Mathf.Rad2Deg; Put(EnvImport.Model(n % 5 == 3 ? "Fence_B" : "Fence_A"), "Fence", P, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)) * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, -pitch), dir.magnitude / 2.4f, true); n++; } }
    }
}
