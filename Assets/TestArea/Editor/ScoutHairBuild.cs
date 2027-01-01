using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Brings the long hair made by hair_long.py (Blender) into the scout prefab: meshes, material, bones and the swinging braid.</summary>
public static class ScoutHairBuild
{
    [Serializable] private class Data { public float[] v, n, t, uv, c, fit, bw, at; public int[] tri, bi; public string[] names; }

    private const string Source = "C:/UnityAssets/HeroCharacter/unity_export/hair_long_", Dir = "Assets/Characters/Scout/", Prefab = Dir + "Prefabs/Scout.prefab";

    private static Vector3 V3(float[] a, int i) { return new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]); }

    [MenuItem("Tools/Scout/Build Long Hair")]
    public static string Build()
    {
        string log = ""; Material mat = Look(); GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); Dictionary<string, Transform> b = new Dictionary<string, Transform>(); foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) b[t.name] = t; Transform head = b["Head"], chest = b["UpperChest"];
            Data d0 = JsonUtility.FromJson<Data>(File.ReadAllText(Source + "LOD0.json")), d1 = JsonUtility.FromJson<Data>(File.ReadAllText(Source + "LOD1.json")); log += "head off by " + (V3(d0.at, 0) - head.position).ToString("F4") + " chest " + chest.position.ToString("F3");
            Transform old = root.transform.Find("HairBones"); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject); Transform holder = new GameObject("HairBones").transform; holder.SetParent(root.transform, false);
            Transform[] bones = new Transform[d0.names.Length]; bones[0] = head; for (int i = 1; i < bones.Length; i++) { bones[i] = new GameObject(d0.names[i]).transform; bones[i].SetParent(holder, false); bones[i].localPosition = V3(d0.at, i); }
            SkinnedMeshRenderer like = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Mesh_Hair_LOD0"); Renderer[] made = { Part(root, "Mesh_HairLong_LOD0", d0, bones, mat, like, ref log), Part(root, "Mesh_HairLong_LOD1", d1, bones, mat, like, ref log) };
            LODGroup group = root.GetComponent<LODGroup>(); LOD[] lods = group.GetLODs(); for (int i = 0; i < lods.Length; i++) { List<Renderer> l = lods[i].renderers.Where(r => r != null && !r.name.StartsWith("Mesh_HairLong")).ToList(); l.Add(made[Mathf.Min(i, 1)]); lods[i].renderers = l.ToArray(); } group.SetLODs(lods);

            ScoutBraid braid = root.GetComponent<ScoutBraid>(); if (braid == null) braid = root.AddComponent<ScoutBraid>(); SerializedObject so = new SerializedObject(braid);
            so.FindProperty("head").objectReferenceValue = head; so.FindProperty("chest").objectReferenceValue = chest; so.FindProperty("headAt").vector3Value = head.position; so.FindProperty("chestAt").vector3Value = chest.position; so.FindProperty("headTurn").quaternionValue = Quaternion.Inverse(head.rotation); so.FindProperty("chestTurn").quaternionValue = Quaternion.Inverse(chest.rotation);
            SerializedProperty chains = so.FindProperty("chains"); chains.arraySize = 3; Func<string, Transform> bone = n => holder.Find(n);
            Fill(chains.GetArrayElementAtIndex(0), Enumerable.Range(0, 10).Select(i => bone("Braid" + i)).Append(bone("BraidEnd")).ToArray(), new[] { 0f, .25f, .60f, .90f, 1f, 1f, 1f, 1f, 1f, 1f, 1f }, new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0f, .004f, .010f, .018f, .028f }, new Vector3(-0.25f, 0.10f, 0.96f));
            int k = 1; foreach (string s in new[] { "LockL", "LockR" }) Fill(chains.GetArrayElementAtIndex(k++), new[] { bone(s + "0"), bone(s + "1"), bone(s + "2"), bone(s + "End") }, new[] { 0f, 0f, 0f, 0f }, new[] { 0f, .007f, .018f, .022f }, Vector3.zero);
            so.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets(); return log;
    }

    private static void Fill(SerializedProperty p, Transform[] bones, float[] onChest, float[] give, Vector3 away)
    {
        int n = bones.Length; foreach (string s in new[] { "Bones", "Rest", "OnChest", "Give" }) p.FindPropertyRelative(s).arraySize = n;
        for (int i = 0; i < n; i++) { p.FindPropertyRelative("Bones").GetArrayElementAtIndex(i).objectReferenceValue = bones[i]; p.FindPropertyRelative("Rest").GetArrayElementAtIndex(i).vector3Value = bones[i].position; p.FindPropertyRelative("OnChest").GetArrayElementAtIndex(i).floatValue = onChest[i]; p.FindPropertyRelative("Give").GetArrayElementAtIndex(i).floatValue = give[i]; }
        p.FindPropertyRelative("Out").vector3Value = away.normalized;
    }

    private static Renderer Part(GameObject root, string name, Data d, Transform[] bones, Material mat, SkinnedMeshRenderer like, ref string log)
    {
        int n = d.v.Length / 3; Vector3[] v = new Vector3[n], nn = new Vector3[n], fit = new Vector3[n]; Vector4[] t = new Vector4[n]; Vector2[] uv = new Vector2[n]; Color[] c = new Color[n]; BoneWeight[] w = new BoneWeight[n];
        for (int i = 0; i < n; i++) { v[i] = V3(d.v, i); nn[i] = V3(d.n, i).normalized; fit[i] = V3(d.fit, i); Vector3 s = V3(d.t, i); t[i] = new Vector4(s.x, s.y, s.z, 1f); uv[i] = new Vector2(d.uv[i * 2], d.uv[i * 2 + 1]); c[i] = new Color(d.c[i * 4], d.c[i * 4 + 1], d.c[i * 4 + 2], d.c[i * 4 + 3]); w[i] = new BoneWeight { boneIndex0 = d.bi[i * 2], boneIndex1 = d.bi[i * 2 + 1], weight0 = d.bw[i * 2], weight1 = d.bw[i * 2 + 1] }; }
        string path = Dir + "Model/" + name + ".asset"; Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = m == null; if (isNew) m = new Mesh(); else { m.ClearBlendShapes(); m.Clear(); }
        m.name = name; m.indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16; m.vertices = v; m.normals = nn; m.tangents = t; m.uv = uv; m.colors = c; m.triangles = d.tri; m.boneWeights = w; m.bindposes = bones.Select(x => x.worldToLocalMatrix).ToArray(); m.AddBlendShapeFrame("HoodFit", 100f, fit, null, null); m.RecalculateBounds(); m.UploadMeshData(false);
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        Transform at = root.transform.Find(name); GameObject g = at != null ? at.gameObject : new GameObject(name); g.transform.SetParent(root.transform, false); g.layer = like.gameObject.layer; SkinnedMeshRenderer r = g.GetComponent<SkinnedMeshRenderer>(); if (r == null) r = g.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = m; r.bones = bones; r.rootBone = bones[0]; r.sharedMaterial = mat; r.localBounds = new Bounds(Vector3.zero, Vector3.one * 1.5f); r.renderingLayerMask = like.renderingLayerMask; r.shadowCastingMode = like.shadowCastingMode; r.receiveShadows = like.receiveShadows; r.updateWhenOffscreen = false; r.skinnedMotionVectors = like.skinnedMotionVectors; log += "\n" + name + " verts " + n + " tris " + d.tri.Length / 3; return r;
    }

    private static Material Look()
    {
        string a = Dir + "Textures/T_HairLong_BaseColor.png", b = Dir + "Textures/T_HairLong_Normal.png"; TextureImporter ta = (TextureImporter)AssetImporter.GetAtPath(a), tb = (TextureImporter)AssetImporter.GetAtPath(b);
        ta.textureType = TextureImporterType.Default; ta.sRGBTexture = true; ta.alphaSource = TextureImporterAlphaSource.FromInput; ta.alphaIsTransparency = true; ta.mipmapEnabled = true; ta.mipMapsPreserveCoverage = true; ta.alphaTestReferenceValue = 0.42f; ta.maxTextureSize = 2048; ta.anisoLevel = 8; ta.wrapMode = TextureWrapMode.Repeat; ta.textureCompression = TextureImporterCompression.CompressedHQ; ta.SaveAndReimport();
        tb.textureType = TextureImporterType.NormalMap; tb.mipmapEnabled = true; tb.maxTextureSize = 2048; tb.anisoLevel = 8; tb.wrapMode = TextureWrapMode.Repeat; tb.textureCompression = TextureImporterCompression.CompressedHQ; tb.SaveAndReimport();
        string path = Dir + "Materials/MAT_HairLong.mat"; Material m = AssetDatabase.LoadAssetAtPath<Material>(path); bool isNew = m == null; if (isNew) m = new Material(Shader.Find("Scout/Hair")); m.shader = Shader.Find("Scout/Hair"); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(a)); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(b)); m.SetColor("_BaseColor", new Color(0.86f, 0.98f, 1.12f)); m.SetFloat("_Glow", 0.30f); m.SetFloat("_Shine", 0.15f); Material cap = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Materials/MAT_Hair_Alpha.mat"); cap.SetColor("_BaseColor", new Color(0.62f, 0.60f, 0.60f)); cap.SetColor("_SpecColor", new Color(0.05f, 0.04f, 0.035f)); cap.SetFloat("_Smoothness", 0.22f); cap.SetFloat("_Cutoff", 0.75f); EditorUtility.SetDirty(cap); // the old hair is only the ground under the new one now
         if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m;
    }
}
