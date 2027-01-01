using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Materials, model settings and prefabs for the Poly Haven (CC0) and home-made environment parts.</summary>
public static class EnvImport
{
    public const string Root = "Assets/TestArea/PH/", Old = "Assets/TestArea/";
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    public static Texture2D Tex(string n) { foreach (string e in new[] { ".jpg", ".png" }) { Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + n + e); if (t != null) return t; } return null; }

    private static Material Mat(string name, string shader, Action<Material> set, string folder = null)
    {
        string path = (folder ?? Root + "Materials/") + name + ".mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find(shader); m.enableInstancing = true; set(m); EditorUtility.SetDirty(m); mats[name] = m; return m;
    }

    private static Material Surf(string name, string tex, Color tint, Action<Material> more = null)
    {
        return Mat(name, "TestArea/Surface", m =>
        {
            if (tex != null) { m.SetTexture("_BaseMap", Tex(tex + "_D")); m.SetTexture("_BumpMap", Tex(tex + "_N")); m.SetTexture("_MaskMap", Tex(tex + "_M")); }
            m.SetColor("_BaseColor", tint); m.SetFloat("_RoughMin", 0.25f); m.SetFloat("_RoughMax", 1f); if (more != null) more(m);
        });
    }

    private static void Leafy(string name, string tex, Color tint, Color b, float sat, float trans, float wind, float windHeight, float root, float patch, string folder = null)
    {
        Mat(name, "TestArea/Foliage", m => { m.SetTexture("_BaseMap", Tex(tex + "_D")); m.SetTexture("_BumpMap", Tex(tex + "_N")); m.SetColor("_BaseColor", tint); m.SetColor("_TintB", b); m.SetFloat("_Saturation", sat); m.SetFloat("_Translucency", trans); m.SetFloat("_WindStrength", wind); m.SetFloat("_WindHeight", windHeight); m.SetFloat("_RootDarken", root); m.SetFloat("_PatchSize", patch); m.SetFloat("_Cutoff", 0.4f); }, folder);
    }

    private static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

    public static string Materials()
    {
        mats.Clear();
        Surf("M_HStone", "rustic_stone_wall", C(1.02f, 1.0f, 0.97f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_Saturation", 0.62f); });
        Surf("M_HPlaster", "white_rough_plaster", C(0.86f, 0.80f, 0.69f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_Flatten", 0.22f); m.SetColor("_Average", C(0.62f, 0.60f, 0.56f)); });
        Surf("M_HPlasterIn", "white_rough_plaster", C(0.88f, 0.80f, 0.67f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_Flatten", 0.58f); m.SetColor("_Average", C(0.66f, 0.63f, 0.57f)); m.SetFloat("_NormalStrength", 0.7f); });
        Surf("M_HBeam", "rough_wood", C(0.98f, 0.82f, 0.64f), m => m.SetFloat("_VertexTint", 1f));
        Surf("M_HPlank", "old_planks_02", C(1.25f, 1.06f, 0.86f), m => m.SetFloat("_VertexTint", 1f));
        Surf("M_HThatch", "reed_roof_04", C(0.88f, 0.84f, 0.77f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_NormalStrength", 1.3f); m.SetFloat("_RoughMin", 0.6f); m.SetColor("_MossColor", C(0.13f, 0.155f, 0.05f)); });
        Surf("M_HStraw", "reed_roof_04", C(0.80f, 0.75f, 0.66f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_Straw", 1f); m.EnableKeyword("_STRAW"); m.SetFloat("_Cull", 0f); m.renderQueue = 2450; });
        Surf("M_HIron", null, C(0.085f, 0.082f, 0.08f), m => { m.SetFloat("_RoughMax", 0.62f); m.SetFloat("_Metal", 0.7f); });
        Surf("M_HDark", null, C(0.02f, 0.018f, 0.016f)); Surf("M_HRope", null, C(0.30f, 0.23f, 0.13f)); Surf("M_HWaterDark", null, C(0.008f, 0.012f, 0.012f), m => m.SetFloat("_RoughMax", 0.06f));
        Surf("M_HLinen", "rough_linen", C(1.0f, 0.93f, 0.80f), m => { m.SetFloat("_Saturation", 0.0f); m.SetFloat("_VertexTint", 1f); m.SetColor("_BaseColor", C(1.55f, 1.42f, 1.20f)); });
        Surf("M_HWool", "wool_boucle", C(0.95f, 0.80f, 0.62f), m => m.SetFloat("_VertexTint", 1f)); Surf("M_HRug", "wool_boucle", C(0.78f, 0.34f, 0.22f), m => { m.SetFloat("_VertexTint", 1f); m.SetFloat("_Saturation", 0.5f); });
        Surf("M_BarkB", "bark_brown_02", C(1.05f, 1f, 0.95f), m => m.SetFloat("_Moss", 0.25f)); Surf("M_HCut", null, Color.white, m => { m.SetTexture("_BaseMap", Tex("T_LogEnd_D")); m.SetFloat("_VertexTint", 1f); });
        Mat("M_HGlass", "Universal Render Pipeline/Lit", m => { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_ZWrite", 0); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetColor("_BaseColor", new Color(0.52f, 0.60f, 0.54f, 0.24f)); m.SetFloat("_Smoothness", 0.93f); m.SetFloat("_Cull", 2f); m.doubleSidedGI = false; /* seen from inside the pane would mirror everything: draw its outer side only */ });
        foreach (string f in Directory.GetFiles(Root + "Textures", "*_D.jpg"))
        {
            string id = Path.GetFileNameWithoutExtension(f); id = id.Substring(0, id.Length - 2); string mn = "M_" + id; if (id.Contains("glass") || Tex(id + "_M") == null) continue; bool stone = id.StartsWith("rock_moss") || id.StartsWith("tree_stump") || id.StartsWith("dead_tree") || id.StartsWith("stone_fire"), brass = id.StartsWith("brass");
            Surf(mn, id, stone ? C(1.05f, 1.03f, 1f) : Color.white, m => { m.SetFloat("_Moss", id.StartsWith("rock_moss_set_01") ? 0.45f : stone ? 0.3f : 0f); m.SetFloat("_Metal", brass || id.Contains("chest") || id.Contains("barrel") || id.Contains("bucket") || id.Contains("axe") || id.Contains("lantern") ? 1f : 0f); if (id.StartsWith("rock_moss_set_01")) m.SetFloat("_Saturation", 0.7f); m.SetFloat("_RoughMin", brass ? 0.1f : 0.3f); });
        }
        Material lg = Mat("M_wooden_lantern_01_glass", "Universal Render Pipeline/Lit", m => { m.CopyPropertiesFromMaterial(mats["M_HGlass"]); m.SetColor("_BaseColor", new Color(0.8f, 0.66f, 0.42f, 0.35f)); }); Surf("M_wooden_broom_bristles", null, C(0.30f, 0.21f, 0.11f));
        Leafy("M_GrassPH", "T_GrassPH", C(0.80f, 0.92f, 0.72f), C(1.18f, 1.02f, 0.86f), 1.0f, 0.55f, 0.085f, 0.5f, 0.55f, 11f); Leafy("M_FlowersPH", "T_FlowersPH", C(0.80f, 0.84f, 0.80f), Color.white, 1f, 0.6f, 0.05f, 0.5f, 0.35f, 9f); Leafy("M_FernPH", "T_FernPH", C(1.0f, 1.0f, 0.9f), C(1.1f, 1.0f, 0.8f), 1f, 0.8f, 0.03f, 0.5f, 0.45f, 9f);
        Leafy("M_Leaf", "T_LeafPH", C(0.60f, 0.67f, 0.48f), C(1.16f, 1.04f, 0.88f), 0.72f, 0.70f, 0.10f, 6f, 0f, 16f); Leafy("M_Spruce", "T_FirPH", C(0.66f, 0.76f, 0.62f), C(1.14f, 1.04f, 0.92f), 0.9f, 0.45f, 0.18f, 10f, 0f, 21f, Old + "Materials/");
        Material rock = AssetDatabase.LoadAssetAtPath<Material>(Old + "Materials/M_Rock.mat"); rock.SetTexture("_BaseMap", Tex("mossy_rock_D")); rock.SetTexture("_BumpMap", Tex("mossy_rock_N")); rock.SetFloat("_Tiling", 0.42f); rock.SetColor("_BaseColor", C(1.12f, 1.06f, 0.96f)); EditorUtility.SetDirty(rock); mats["M_Rock"] = rock;
        Material bark = AssetDatabase.LoadAssetAtPath<Material>(Old + "Materials/M_Bark.mat"); bark.shader = Shader.Find("TestArea/Surface"); bark.SetTexture("_BaseMap", Tex("pine_bark_D")); bark.SetTexture("_BumpMap", Tex("pine_bark_N")); bark.SetTexture("_MaskMap", Tex("pine_bark_M")); bark.SetColor("_BaseColor", C(0.92f, 0.86f, 0.80f)); bark.SetFloat("_Saturation", 0.7f); bark.SetFloat("_Moss", 0.35f); EditorUtility.SetDirty(bark); mats["M_Bark"] = bark;
        AssetDatabase.SaveAssets(); return mats.Count + " materials";
    }

    private static Material Find(string slot)
    {
        Material m; slot = slot.Split('.')[0]; if (mats.TryGetValue(slot, out m) || mats.TryGetValue("M_" + slot, out m)) return m; if (slot.StartsWith("fern")) return mats["M_FernPH"]; return null;
    }

    /// <summary>Comma-separated model names; empty = all.</summary>
    public static string Only = "";

    public static string Models()
    {
        if (mats.Count == 0) Materials(); string log = ""; List<string> paths = AssetDatabase.FindAssets("t:Model", new[] { Root + "Models" }).Select(AssetDatabase.GUIDToAssetPath).ToList(); foreach (string s in "ABC".Select(x => "Spruce_" + x)) paths.Add(Old + "Models/" + s + ".fbx");
        foreach (string p in paths)
        {
            string n = Path.GetFileNameWithoutExtension(p); if (Only.Length > 0 && !Only.Split(',').Contains(n)) continue; ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(p); bool own = n == "House" || "Bed Bench Rug Shelf Sign Fence_A Fence_B Well Jetty GrassPH FirewoodBundle Shed".Split(' ').Contains(n) || n.StartsWith("Spruce") || n.StartsWith("Broad") || n.StartsWith("Bush") || n.StartsWith("Flower") || n.StartsWith("fern");
            mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.importNormals = own ? ModelImporterNormals.Import : ModelImporterNormals.Calculate; mi.normalSmoothingAngle = 62f; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Off; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(p)) { Material e = o as Material; if (e == null) continue; Material to = Find(e.name); if (to == null) log += n + ":" + e.name + "? "; else mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.name), to); }
            mi.SaveAndReimport();
        }
        return paths.Count + " models " + log;
    }

    public static GameObject Model(string n) { return AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Models/" + n + ".fbx"); }

    /// <summary>Prefab with two levels of detail out of the parts named x_LOD0 / x_LOD1.</summary>
    private static void Lod(string model, string part, string prefab, float h0, float h1, Action<GameObject, Mesh> collider)
    {
        GameObject src = Model(model); GameObject root = new GameObject(prefab); LOD[] l = new LOD[2];
        for (int k = 0; k < 2; k++)
        {
            Transform t = src.GetComponentsInChildren<Transform>().First(x => x.name == part + "_LOD" + k); GameObject g = new GameObject(t.name); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = t.GetComponent<MeshRenderer>().sharedMaterials; l[k] = new LOD(k == 0 ? h0 : h1, new Renderer[] { r });
        }
        LODGroup lg = root.AddComponent<LODGroup>(); lg.SetLODs(l); lg.RecalculateBounds(); if (collider != null) collider(root, root.transform.GetChild(1).GetComponent<MeshFilter>().sharedMesh); PrefabUtility.SaveAsPrefabAsset(root, Root + "Prefabs/" + prefab + ".prefab"); UnityEngine.Object.DestroyImmediate(root);
    }

    public static string Prefabs()
    {
        Action<GameObject, Mesh> mesh = (g, m) => g.AddComponent<MeshCollider>().sharedMesh = m; int n = 0;
        foreach (char c in "abcdef") { Lod("rock_moss_set_01", "rock_moss_set_01_" + c, "RockA_" + c, 0.16f, 0.012f, mesh); n++; } foreach (char c in "abcdefg") { Lod("rock_moss_set_02", "rock_moss_set_02_" + c, "RockB_" + c, 0.16f, 0.012f, mesh); n++; }
        Lod("tree_stump_01", "tree_stump_01_a", "Stump", 0.2f, 0.015f, mesh); Lod("dead_tree_trunk", "dead_tree_trunk_a", "DeadTrunk", 0.2f, 0.015f, mesh); foreach (char c in "abc") Lod("dry_branches_medium_01", "dry_branches_medium_01_" + c, "Branch_" + c, 0.15f, 0.03f, null);
        Action<GameObject, float, float> cap = (g, r, h) => { CapsuleCollider q = g.AddComponent<CapsuleCollider>(); q.radius = r; q.height = h; q.center = Vector3.up * h * 0.5f; };
        Lod("Spruce_D", "Spruce_D", "Spruce_D", 0.32f, 0.015f, (g, m) => cap(g, 0.26f, 5f)); Lod("Broad_A", "Broad_A", "Broad_A", 0.34f, 0.015f, (g, m) => cap(g, 0.24f, 3f)); Lod("Broad_B", "Broad_B", "Broad_B", 0.30f, 0.015f, (g, m) => cap(g, 0.17f, 2.4f)); Lod("Bush_A", "Bush_A", "Bush_A", 0.14f, 0.02f, null); Lod("Bush_B", "Bush_B", "Bush_B", 0.12f, 0.02f, null); n += 10;
        foreach (string s in new[] { "GrassPH", "Flower_Pink", "Flower_Yellow", "Flower_Weed", "Flower_Nettle" }) { Flat(s, s, s); n++; } foreach (char c in "abcd") { Flat("fern_02", "Fern_" + c, "FernPH_" + c); n++; }
        AssetDatabase.SaveAssets(); return n + " prefabs";
    }

    private static void Flat(string model, string part, string prefab)
    {
        Transform t = Model(model).GetComponentsInChildren<Transform>().First(x => x.GetComponent<MeshFilter>() != null && (x.name == part || Model(model).GetComponentsInChildren<MeshFilter>().Length == 1)); GameObject g = new GameObject(prefab); g.AddComponent<MeshFilter>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh; g.AddComponent<MeshRenderer>().sharedMaterials = t.GetComponent<MeshRenderer>().sharedMaterials; PrefabUtility.SaveAsPrefabAsset(g, Root + "Prefabs/" + prefab + ".prefab"); UnityEngine.Object.DestroyImmediate(g);
    }
}
