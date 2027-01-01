using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Renders clip poses side by side for review.</summary>
public static class ScoutSheet
{
    public static string Shoot(string file, string clip, float from, float to, int count, float yaw, float spacing, float height, bool cape, int w = 2000, int h = 620, float centreY = 0.85f)
    {
        AnimationClip c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_" + clip + ".anim");
        GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab"); List<GameObject> all = new List<GameObject>(); Vector3 o = new Vector3(0f, 400f, 0f);
        RuntimeAnimatorController ac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/TestArea/Animations/ScoutTest.controller");
        for (int i = 0; i < count; i++)
        {
            GameObject g = Object.Instantiate(pf); g.hideFlags = HideFlags.DontSave; g.GetComponent<Animator>().runtimeAnimatorController = ac; g.GetComponent<LODGroup>().ForceLOD(0);
            c.SampleAnimation(g, c.length * Mathf.Lerp(from, to, count > 1 ? (float)i / (count - 1) : 0f));
            g.transform.SetPositionAndRotation(o + Vector3.right * (i - (count - 1) * 0.5f) * spacing, Quaternion.Euler(0f, yaw, 0f));
            if (!cape) foreach (SkinnedMeshRenderer r in g.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.name.StartsWith("Mesh_Cape")) r.enabled = false;
            all.Add(g);
        }
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.hideFlags = HideFlags.DontSave; q.transform.position = o + Vector3.down * 0.05f; q.transform.localScale = new Vector3(60f, 0.1f, 6f); all.Add(q);
        GameObject lg = new GameObject("l") { hideFlags = HideFlags.DontSave }; Light li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.2f; lg.transform.rotation = Quaternion.Euler(35f, 20f, 0f); all.Add(lg);
        GameObject cg = new GameObject("cam") { hideFlags = HideFlags.DontSave }; Camera cam = cg.AddComponent<Camera>(); all.Add(cg); cam.orthographic = true; cam.orthographicSize = height * 0.5f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f); cam.farClipPlane = 30f;
        bool fog = RenderSettings.fog; RenderSettings.fog = false; Light sun = RenderSettings.sun; bool son = sun != null && sun.enabled; if (sun != null) sun.enabled = false;
        cg.transform.SetPositionAndRotation(o + new Vector3(0f, centreY, -8f), Quaternion.identity);
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; cam.aspect = (float)w / h; cam.Render(); cam.Render(); RenderTexture.active = rt;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); System.IO.File.WriteAllBytes("C:/UnityAssets/HeroCharacter/previews/" + file + ".png", t.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; rt.Release(); RenderSettings.fog = fog; if (sun != null) sun.enabled = son; foreach (GameObject g in all) Object.DestroyImmediate(g); return file;
    }

    /// <summary>Side view of a move with its root travel: ground for the roll, a wall with its edge for hanging and climbing.</summary>
    public static string Move(string file, string clip, float from, float to, int count, float yaw, float spacing, float height, bool ledge, int w, int h, float centreY)
    {
        AnimationClip c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_" + clip + ".anim"); ScoutMoveSet m = AssetDatabase.LoadAssetAtPath<ScoutMoveSet>("Assets/TestArea/Animations/ScoutMoves.asset"); GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab"); List<GameObject> all = new List<GameObject>(); Vector3 o = new Vector3(0f, 400f, 0f); RuntimeAnimatorController ac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/TestArea/Animations/ScoutTest.controller");
        for (int i = 0; i < count; i++)
        {
            float u = Mathf.Lerp(from, to, count > 1 ? (float)i / (count - 1) : 0f); GameObject p = new GameObject("p") { hideFlags = HideFlags.DontSave }, g = Object.Instantiate(pf); g.hideFlags = HideFlags.DontSave; g.GetComponent<Animator>().runtimeAnimatorController = ac; g.GetComponent<LODGroup>().ForceLOD(0); c.SampleAnimation(g, c.length * u); g.transform.SetParent(p.transform, false);
            if (clip == "Pivot") { float way = 0f; for (int j = 0; j < 64; j++) way += ScoutMoveSet.PivotSpeed((j + 0.5f) / 64f * u) * u / 64f * ScoutMoveSet.PivotLength; g.transform.localRotation = Quaternion.Euler(0f, 180f * ScoutMoveSet.PivotTurn(u), 0f); g.transform.localPosition = new Vector3(0f, 0f, way); }
            Vector3 root = clip == "Pivot" ? g.transform.localPosition : !ledge ? Vector3.zero : clip.StartsWith("Climb") ? new Vector3(0f, m.ClimbUp.Evaluate(u), m.ClimbForward.Evaluate(u)) : Vector3.zero; g.transform.localPosition = root;
            foreach (SkinnedMeshRenderer r in g.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.name.StartsWith("Mesh_Cape")) r.enabled = false;
            if (clip == "Lift" || clip == "Carry" || clip == "LiftLow" || clip == "Lower") { GameObject b = Object.Instantiate(EnvImport.Model("FirewoodBundle")); b.hideFlags = HideFlags.DontSave; b.transform.SetParent(p.transform, false); float e = clip == "Lift" ? u : 1f; b.transform.localPosition = clip == "LiftLow" || clip == "Lower" ? new Vector3(0f, m.LowUp.Evaluate(clip == "Lower" ? 1f - u : u), m.LowForward.Evaluate(clip == "Lower" ? 1f - u : u)) : new Vector3(0f, m.LiftUp.Evaluate(e), m.LiftForward.Evaluate(e)); }
            if (ledge) { GameObject q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.hideFlags = HideFlags.DontSave; q.transform.SetParent(p.transform, false); q.transform.localPosition = new Vector3(0f, ScoutMoveSet.LedgeHeight - 1.5f, ScoutMoveSet.WallGap + 0.25f); q.transform.localScale = new Vector3(0.9f, 3f, 0.5f); }
            p.transform.SetPositionAndRotation(o + Vector3.right * (i - (count - 1) * 0.5f) * spacing, Quaternion.Euler(0f, yaw, 0f)); all.Add(p);
        }
        if (!ledge) { GameObject q = GameObject.CreatePrimitive(PrimitiveType.Cube); q.hideFlags = HideFlags.DontSave; q.transform.position = o + Vector3.down * 0.05f; q.transform.localScale = new Vector3(60f, 0.1f, 6f); all.Add(q); }
        GameObject lg = new GameObject("l") { hideFlags = HideFlags.DontSave }; Light li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.2f; lg.transform.rotation = Quaternion.Euler(35f, 20f, 0f); all.Add(lg); GameObject cg = new GameObject("cam") { hideFlags = HideFlags.DontSave }; Camera cam = cg.AddComponent<Camera>(); all.Add(cg); cam.orthographic = true; cam.orthographicSize = height * 0.5f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f); cam.farClipPlane = 30f;
        bool fog = RenderSettings.fog; RenderSettings.fog = false; Light sun = RenderSettings.sun; bool son = sun != null && sun.enabled; if (sun != null) sun.enabled = false; cg.transform.SetPositionAndRotation(o + new Vector3(0f, centreY, -8f), Quaternion.identity);
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; cam.aspect = (float)w / h; cam.Render(); cam.Render(); RenderTexture.active = rt; Texture2D t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); System.IO.File.WriteAllBytes("C:/UnityAssets/HeroCharacter/previews/" + file + ".png", t.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; rt.Release(); RenderSettings.fog = fog; if (sun != null) sun.enabled = son; foreach (GameObject g in all) Object.DestroyImmediate(g); return file;
    }

    /// <summary>Thigh and knee angles of the left leg over one cycle, next to textbook values for normal walking.</summary>
    public static string Gait(string clip)
    {
        AnimationClip c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_" + clip + ".anim"); GameObject g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab")); g.hideFlags = HideFlags.DontSave; Transform h = null, k = null, a = null, hp = null; foreach (Transform t in g.GetComponentsInChildren<Transform>()) { if (t.name == "LeftUpperLeg") h = t; if (t.name == "LeftLowerLeg") k = t; if (t.name == "LeftFoot") a = t; if (t.name == "Hips") hp = t; }
        System.Func<Transform, Transform, float> lean = (x, y) => Mathf.Atan2(y.position.z - x.position.z, x.position.y - y.position.y) * Mathf.Rad2Deg; float bt = lean(h, k), bs = lean(k, a); float[] nt = { 20f, 17f, 9f, 0f, -7f, -11f, -4f, 10f, 18f, 22f, 20f }, nk = { 4f, 17f, 17f, 9f, 5f, 12f, 37f, 60f, 48f, 17f, 4f }; if (clip == "Run") { nt = new[] { 27f, 19f, 0f, -20f, -24f, -6f, 20f, 37f, 42f, 34f, 27f }; nk = new[] { 17f, 38f, 38f, 21f, 30f, 72f, 98f, 82f, 38f, 13f, 17f }; } string s = clip + " phase: thigh (normal) | knee (normal) | hips y | ankle z y\n";
        for (int i = 0; i <= 20; i++) { float p = i / 20f; c.SampleAnimation(g, c.length * p); float t = lean(h, k), n = lean(k, a); s += p.ToString("F2") + ": " + (t - bt).ToString("F0") + (i % 2 == 0 ? " (" + nt[i / 2] + ")" : "") + " | " + (t - n - bt + bs).ToString("F0") + (i % 2 == 0 ? " (" + nk[i / 2] + ")" : "") + " | " + hp.position.y.ToString("F3") + " | " + (a.position.z - h.position.z).ToString("F2") + " " + a.position.y.ToString("F3") + "\n"; }
        Object.DestroyImmediate(g); return s;
    }

    /// <summary>Largest sideways slide of a planted foot (metres) when the body travels at the given speed.</summary>
    public static string Slide(string clip, float speed, float stance)
    {
        AnimationClip c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/TestArea/Animations/Scout_" + clip + ".anim"); GameObject g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Prefabs/Scout.prefab")); g.hideFlags = HideFlags.DontSave; Transform toe = null, ft = null, hip = null; foreach (Transform t in g.GetComponentsInChildren<Transform>()) { if (t.name == "LeftToes") toe = t; if (t.name == "LeftFoot") ft = t; if (t.name == "Hips") hip = t; }
        string s = clip + " ball world z / y / x:"; for (int i = 0; i <= 8; i++) { float p = stance * i / 8f; c.SampleAnimation(g, c.length * p); s += "\n" + p.ToString("F2") + "  " + (toe.position.z + speed * c.length * p).ToString("F3") + " / " + toe.position.y.ToString("F3") + " / " + toe.position.x.ToString("F3") + "  ankle y " + ft.position.y.ToString("F3") + " hip " + hip.position.ToString("F3"); } Object.DestroyImmediate(g); return s;
    }
}
