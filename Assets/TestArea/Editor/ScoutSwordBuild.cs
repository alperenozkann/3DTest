using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Brings the sword and its scabbard made by sword.py (Blender) into the scout prefab: meshes, materials and their place on the left hip.</summary>
public static class ScoutSwordBuild
{
    [Serializable] private class Data { public float[] v, n, uv, at, tip, edge, mouth, end; public int[] t0, t1, t2; }

    private const string Source = "C:/UnityAssets/HeroCharacter/unity_export/", Dir = "Assets/Characters/Scout/", Prefab = Dir + "Prefabs/Scout.prefab";

    private static Vector3 V3(float[] a, int i = 0) { return new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]); }

    [MenuItem("Tools/Scout/Build Sword")]
    public static string Build()
    {
        Material[] mats = { Metal("MAT_SwordSteel", Color.white), Metal("MAT_SwordBrass", new Color(1f, 0.70f, 0.33f)), Leather() };
        Data ds = JsonUtility.FromJson<Data>(File.ReadAllText(Source + "sword.json")), dc = JsonUtility.FromJson<Data>(File.ReadAllText(Source + "scabbard.json"));
        GameObject root = PrefabUtility.LoadPrefabContents(Prefab); string log = "";
        try
        {
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform hips = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Hips"); Renderer like = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Mesh_Belt_Pouches_LOD0" || r.name.StartsWith("Mesh_Belt"));
            foreach (string n in new[] { "Sword", "Scabbard" }) { Transform old = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject); }
            Transform scabbard = Part("Scabbard", dc, mats, like, ref log); scabbard.SetParent(root.transform, false);
            foreach (KeyValuePair<string, float[]> p in new Dictionary<string, float[]> { { "SheathMouth", dc.mouth }, { "SheathEnd", dc.end } }) { Transform t = new GameObject(p.Key).transform; t.SetParent(scabbard, false); t.localPosition = V3(p.Value); }
            Transform sword = Part("Sword", ds, mats, like, ref log); sword.SetParent(root.transform, false); sword.localPosition = V3(dc.at); sword.localRotation = Quaternion.LookRotation(V3(dc.edge), V3(dc.tip));
            scabbard.SetParent(hips, true); sword.SetParent(hips, true);
            SerializedObject tr = new SerializedObject(sword.gameObject.AddComponent<SwordTrail>()); tr.FindProperty("material").objectReferenceValue = Shimmer(); tr.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets(); return log;
    }

    [Serializable] private class Prop { public float[] v, n, uv; public int[] tri, count; public string[] mats; }

    /// <summary>The turning straw figure for practice, from quintain.py.</summary>
    [MenuItem("Tools/Scout/Place Training Dummy")]
    public static string Dummy() { return Dummy(new Vector3(4.1f, 0f, 10.6f), 195f); }

    public static string Dummy(Vector3 at, float yaw)
    {
        GameObject old = GameObject.Find("Training dummy"); if (old != null) { at = old.transform.position; yaw = old.transform.eulerAngles.y; UnityEngine.Object.DestroyImmediate(old); }
        Terrain land = Terrain.activeTerrain; at.y = land.SampleHeight(at) + land.transform.position.y - 0.015f;
        string log = ""; GameObject root = new GameObject("Training dummy"); root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Transform stand = Solid("QuintainBase", "quintain_base", root.transform, ref log), figure = Solid("QuintainFigure", "quintain_figure", root.transform, ref log);
        CapsuleCollider post = stand.gameObject.AddComponent<CapsuleCollider>(); post.center = new Vector3(0f, 0.45f, 0f); post.height = 1.1f; post.radius = 0.11f;
        foreach (float a in new[] { -20f, 70f }) { GameObject foot = new GameObject("Foot"); foot.transform.SetParent(stand, false); foot.transform.localRotation = Quaternion.Euler(0f, a, 0f); BoxCollider b = foot.AddComponent<BoxCollider>(); b.center = new Vector3(0f, 0.055f, 0f); b.size = new Vector3(1.24f, 0.11f, 0.11f); }
        CapsuleCollider trunk = figure.gameObject.AddComponent<CapsuleCollider>(); trunk.center = new Vector3(0f, 1.34f, 0f); trunk.height = 0.90f; trunk.radius = 0.17f;
        foreach (Vector4 q in new[] { new Vector4(0.60f, 0.90f, 0.15f, 0f), new Vector4(-0.52f, 0.46f, 0.46f, 0.055f) }) { BoxCollider b = figure.gameObject.AddComponent<BoxCollider>(); b.isTrigger = true; b.center = new Vector3(q.x, 1.36f, q.w); b.size = new Vector3(q.y, q.z, 0.14f); }
        TrainingDummy d = root.AddComponent<TrainingDummy>(); SerializedObject so = new SerializedObject(d); so.FindProperty("figure").objectReferenceValue = figure; so.FindProperty("straw").objectReferenceValue = Straw(root.transform); so.ApplyModifiedPropertiesWithoutUndo();
        EnvBuild.Trample(at - root.transform.forward * 0.7f, at + root.transform.forward * 1.1f, 1.25f);
        return log + "at " + at.ToString("F2");
    }

    private static Transform Solid(string name, string file, Transform parent, ref string log)
    {
        Prop d = JsonUtility.FromJson<Prop>(File.ReadAllText(Source + file + ".json")); int n = d.v.Length / 3; Vector3[] v = new Vector3[n], nn = new Vector3[n]; Vector2[] uv = new Vector2[n]; Color[] c = new Color[n]; System.Random r = new System.Random(3);
        for (int i = 0; i < n; i++) { v[i] = V3(d.v, i); nn[i] = V3(d.n, i).normalized; uv[i] = new Vector2(d.uv[i * 2], d.uv[i * 2 + 1]); float k = 0.5f - 0.07f * Mathf.Clamp01(1f - v[i].y * 2.2f) + 0.02f * Mathf.PerlinNoise(v[i].x * 9f + 5f, v[i].y * 9f); c[i] = new Color(k, k * 0.99f, k * 0.97f, 0f); }
        string path = "Assets/TestArea/PH/Models/Mesh_" + name + ".asset"; Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = m == null; if (isNew) m = new Mesh(); else m.Clear();
        List<int> used = Enumerable.Range(0, d.count.Length).Where(i => d.count[i] > 0).ToList(); int[] from = new int[d.count.Length]; for (int i = 1; i < from.Length; i++) from[i] = from[i - 1] + d.count[i - 1];
        int sack = Array.IndexOf(d.mats, "M_HLinen"); for (int i = 0; i < d.count[sack]; i++) { int k = d.tri[from[sack] + i]; float w = 0.94f + 0.12f * Mathf.PerlinNoise(v[k].x * 13f + 3f, v[k].y * 11f + v[k].z * 7f) - 0.10f * Mathf.Clamp01(1.05f - v[k].y) * 2f; c[k] = new Color(0.235f * w, 0.200f * w, 0.145f * w, 0f); } // sackcloth, not bed linen
        m.name = "Mesh_" + name; m.vertices = v; m.normals = nn; m.uv = uv; m.colors = c; m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(d.tri.Skip(from[used[i]]).Take(d.count[used[i]]).ToArray(), i); m.RecalculateTangents(); m.RecalculateBounds(); m.UploadMeshData(false); if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer q = g.AddComponent<MeshRenderer>(); q.sharedMaterials = used.Select(i => AssetDatabase.LoadAssetAtPath<Material>("Assets/TestArea/PH/Materials/" + d.mats[i] + ".mat")).ToArray();
        log += name + " verts " + n + " tris " + d.tri.Length / 3 + " missing materials " + q.sharedMaterials.Count(x => x == null) + "\n"; return g.transform;
    }

    /// <summary>Bits of straw that fly off with every blow.</summary>
    private static ParticleSystem Straw(Transform parent)
    {
        string path = "Assets/TestArea/PH/Materials/M_FxStraw.mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")); AssetDatabase.CreateAsset(m, path); } m.SetColor("_BaseColor", new Color(0.66f, 0.52f, 0.28f)); EditorUtility.SetDirty(m);
        GameObject g = new GameObject("Straw"); g.transform.SetParent(parent, false); g.transform.localPosition = new Vector3(0f, 1.2f, 0f); ParticleSystem p = g.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule a = p.main; a.playOnAwake = false; a.loop = false; a.duration = 1f; a.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.25f); a.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.4f); a.startSize = new ParticleSystem.MinMaxCurve(0.0035f, 0.0065f); a.gravityModifier = 0.75f; a.simulationSpace = ParticleSystemSimulationSpace.World; a.maxParticles = 160; a.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.8f), new Color(0.72f, 0.62f, 0.45f));
        ParticleSystem.EmissionModule e = p.emission; e.rateOverTime = 0f; ParticleSystem.ShapeModule s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 38f; s.radius = 0.05f; ParticleSystem.LimitVelocityOverLifetimeModule l = p.limitVelocityOverLifetime; l.enabled = true; l.limit = 1.4f; l.dampen = 0.14f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.004f; r.lengthScale = 9f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return p;
    }

    private static Transform Part(string name, Data d, Material[] mats, Renderer like, ref string log)
    {
        int n = d.v.Length / 3; Vector3[] v = new Vector3[n], nn = new Vector3[n]; Vector2[] uv = new Vector2[n]; for (int i = 0; i < n; i++) { v[i] = V3(d.v, i); nn[i] = V3(d.n, i).normalized; uv[i] = new Vector2(d.uv[i * 2], d.uv[i * 2 + 1]); }
        string path = Dir + "Model/Mesh_" + name + ".asset"; Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = m == null; if (isNew) m = new Mesh(); else m.Clear();
        int[][] tris = { d.t0, d.t1, d.t2 }; List<int> used = Enumerable.Range(0, 3).Where(i => tris[i] != null && tris[i].Length > 0).ToList();
        m.name = "Mesh_" + name; m.vertices = v; m.normals = nn; m.uv = uv; m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(tris[used[i]], i); m.RecalculateTangents(); m.RecalculateBounds(); m.UploadMeshData(false); if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        GameObject g = new GameObject(name); g.layer = like.gameObject.layer; g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = used.Select(i => mats[i]).ToArray(); r.renderingLayerMask = like.renderingLayerMask; r.shadowCastingMode = like.shadowCastingMode; r.receiveShadows = true; log += name + " verts " + n + " tris " + used.Sum(i => tris[i].Length / 3) + "\n"; return g.transform;
    }

    private static Texture2D Tex(string n, bool normal, bool colour)
    {
        string p = Dir + "Textures/" + n + ".png"; TextureImporter t = (TextureImporter)AssetImporter.GetAtPath(p); t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = colour; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; t.mipmapEnabled = true; t.maxTextureSize = 1024; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Repeat; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    private static Material Lit(string name, string tex, Color tint, float normal)
    {
        string path = Dir + "Materials/" + name + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        Texture2D mask = Tex(tex + "_M", false, false); m.SetTexture("_BaseMap", Tex(tex + "_D", false, true)); m.SetColor("_BaseColor", tint); m.SetTexture("_BumpMap", Tex(tex + "_N", true, false)); m.SetFloat("_BumpScale", normal); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetTexture("_OcclusionMap", mask); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP"); m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
    }

    private static Material Shimmer()
    {
        string path = Dir + "Materials/MAT_SwordTrail.mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_SrcBlendAlpha", 1); m.SetInt("_DstBlendAlpha", 10); m.SetInt("_ZWrite", 0); m.SetFloat("_Cull", 0f); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetColor("_BaseColor", new Color(0.90f, 0.95f, 1f, 1f)); EditorUtility.SetDirty(m); return m;
    }

    private static Material Metal(string name, Color tint) { return Lit(name, "T_SwordSteel", tint, 1f); }
    private static Material Leather() { return Lit("MAT_SwordLeather", "T_SwordLeather", Color.white, 1f); }
}
