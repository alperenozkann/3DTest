using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Builds the test animator controller and the hood pull-back blend shapes.</summary>
public static class ScoutSetup
{
    private const string Dir = "Assets/TestArea/Animations/";

    private static AnimationClip Clip(string n) { return AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "Scout_" + n + ".anim"); }

    [MenuItem("Tools/Scout/Rebuild Controller")]
    public static string Controller()
    {
        AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Dir + "ScoutTest.controller");
        while (ac.layers.Length > 1) ac.RemoveLayer(1);
        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        foreach (ChildAnimatorState c in sm.states) sm.RemoveState(c.state);
        while (ac.parameters.Length > 0) ac.RemoveParameter(0);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float); ac.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        ac.AddParameter("TurnAngle", AnimatorControllerParameterType.Float); ac.AddParameter(new AnimatorControllerParameter { name = "TurnRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        ac.AddParameter("Effort", AnimatorControllerParameterType.Float); ac.AddParameter("Flight", AnimatorControllerParameterType.Float); ac.AddParameter("VSpeed", AnimatorControllerParameterType.Float); ac.AddParameter(new AnimatorControllerParameter { name = "MoveRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AnimatorState idle = sm.AddState("Idle"); idle.motion = Clip("Idle"); sm.defaultState = idle;
        Tree(ac, sm, "Move", "Speed", "Rate", new[] { "Walk", "Run" }, new[] { 1.35f, 4.0f });
        Tree(ac, sm, "Turn", "TurnAngle", "TurnRate", new[] { "TurnL180", "TurnL90", "TurnR90", "TurnR180" }, new[] { -180f, -90f, 90f, 180f });
        foreach (string n in new[] { "CrouchIdle", "Stop", "Land", "LandHard", "JumpStart" }) sm.AddState(n).motion = Clip(n);
        foreach (string n in new[] { "HangCatch", "HangCatchFree", "HangIdle", "HangFree", "HangLeft", "HangLeftFree", "HangRight", "HangRightFree", "Climb", "ClimbFree", "Lift", "LiftLow", "Lower", "Feed" }) sm.AddState(n).motion = Clip(n);
        sm.AddState("PivotRight").motion = Clip("Pivot"); AnimatorState pl = sm.AddState("PivotLeft"); pl.motion = Clip("Pivot"); pl.mirror = true;
        AnimatorState roll = sm.AddState("Roll"); roll.motion = Clip("Roll"); roll.speedParameterActive = true; roll.speedParameter = "MoveRate";
        AnimatorState cm = sm.AddState("CrouchMove"); cm.motion = Clip("CrouchWalk"); cm.speedParameterActive = true; cm.speedParameter = "Rate";
        Tree(ac, sm, "Air", "VSpeed", null, new[] { "AirLong", "AirFall", "Jump", "AirRise" }, new[] { -8f, -2.6f, 0f, 3f });
        // leaps: the further it has to go, the more the body stretches
        foreach (string n in new[] { "LeapRight", "LeapLeft" })
        {
            BlendTree far = Branch(ac, n + " effort", "Effort"); far.AddChild(Branch(ac, n + " hop", "VSpeed", new[] { "HopFall", "HopTop", "HopRise" }, new[] { -2.2f, 0f, 2.4f }), 0f); far.AddChild(Branch(ac, n + " leap", "VSpeed", new[] { "LeapFall", "LeapTop", "LeapRise" }, new[] { -2.6f, 0f, 3f }), 0.42f); far.AddChild(Branch(ac, n + " long", "Flight", new[] { "LongPush", "LongSplit", "LongStretch", "LongReach", "LongTouch" }, new[] { 0f, 0.26f, 0.53f, 0.80f, 1f }), 0.85f);
            AnimatorState st = sm.AddState(n); st.motion = far; st.mirror = n == "LeapLeft";
        }
        sm.AddState("LeapGrab").motion = Clip("LeapGrab"); sm.AddState("SaveRight").motion = Clip("Save"); AnimatorState sl = sm.AddState("SaveLeft"); sl.motion = Clip("Save"); sl.mirror = true;

        string mp = Dir + "ScoutArms.mask"; AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(mp);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, mp); }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            AvatarMaskBodyPart b = (AvatarMaskBodyPart)i;
            mask.SetHumanoidBodyPartActive(b, b == AvatarMaskBodyPart.LeftArm || b == AvatarMaskBodyPart.RightArm || b == AvatarMaskBodyPart.LeftFingers || b == AvatarMaskBodyPart.RightFingers || b == AvatarMaskBodyPart.Head);
        }
        EditorUtility.SetDirty(mask);
        AnimatorStateMachine up = new AnimatorStateMachine { name = "Arms", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(up, ac);
        ac.AddLayer(new AnimatorControllerLayer { name = "Arms", stateMachine = up, avatarMask = mask, defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override });
        up.defaultState = up.AddState("Empty"); up.AddState("HoodOff").motion = Clip("HoodOff"); up.AddState("HoodOn").motion = Clip("HoodOn"); up.AddState("Carry").motion = Clip("Carry");
        EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
        return "states " + sm.states.Length + " layers " + ac.layers.Length;
    }

    private static BlendTree Branch(AnimatorController ac, string name, string param, string[] clips = null, float[] at = null)
    {
        BlendTree t = new BlendTree { name = name, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, ac); for (int i = 0; clips != null && i < clips.Length; i++) t.AddChild(Clip(clips[i]), at[i]); return t;
    }

    private static AnimatorState Tree(AnimatorController ac, AnimatorStateMachine sm, string name, string param, string rate, string[] clips, float[] at)
    {
        BlendTree t = new BlendTree { name = name, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, ac);
        for (int i = 0; i < clips.Length; i++) t.AddChild(Clip(clips[i]), at[i]);
        AnimatorState s = sm.AddState(name); s.motion = t; if (rate != null) { s.speedParameterActive = true; s.speedParameter = rate; } return s;
    }

    /// <summary>Tucks the sleeve ends in where gloves and bracers cover them, so that they cannot poke through when the forearm twists.</summary>
    [MenuItem("Tools/Scout/Trim Sleeves")]
    public static string TrimSleeves()
    {
        const string prefab = "Assets/Characters/Scout/Prefabs/Scout.prefab"; GameObject root = PrefabUtility.LoadPrefabContents(prefab); GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Model/SK_Scout.fbx"); string log = "";
        try
        {
            foreach (string lod in new[] { "_LOD0", "_LOD1", "_LOD2" })
            {
                SkinnedMeshRenderer tunic = null, glove = null, target = null; foreach (SkinnedMeshRenderer r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (r.name == "Mesh_Tunic" + lod) tunic = r; if (r.name == "Mesh_Gloves" + lod) glove = r; } foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "Mesh_Tunic" + lod) target = r;
                Vector3 elbow = Vector3.zero, wrist = Vector3.zero; foreach (Transform b in src.GetComponentsInChildren<Transform>(true)) { if (b.name == "RightLowerArm") elbow = b.position; if (b.name == "RightHand") wrist = b.position; }
                System.Func<Vector3, float> along = x => Vector3.Dot(new Vector3(Mathf.Abs(x.x), x.y, x.z) - elbow, (wrist - elbow).normalized); float rim = 9f; Matrix4x4 gm = glove.transform.localToWorldMatrix, tm = tunic.transform.localToWorldMatrix; Vector3[] gv = glove.sharedMesh.vertices, tv = tunic.sharedMesh.vertices; foreach (Vector3 x in gv) rim = Mathf.Min(rim, along(gm.MultiplyPoint3x4(x)));
                Mesh m = tunic.sharedMesh; BoneWeight[] w = m.boneWeights; Transform[] bones = tunic.bones; Matrix4x4 inv = tm.inverse; int cut = 0;
                for (int i = 0; i < tv.Length; i++)
                {
                    Vector3 x = tm.MultiplyPoint3x4(tv[i]); float a = along(x); if (!ScoutBody.IsHand(bones[w[i].boneIndex0].name) || a < rim + 0.012f) continue;
                    Vector3 mid = elbow + (wrist - elbow).normalized * a; mid.x *= Mathf.Sign(x.x); tv[i] = inv.MultiplyPoint3x4(mid + (x - mid) * 0.76f); cut++;
                }
                string path = "Assets/Characters/Scout/Model/Mesh_Tunic" + lod + "_Trim.asset"; Mesh n = Object.Instantiate(m); n.name = "Mesh_Tunic" + lod + "_Trim"; n.vertices = tv; Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old == null) AssetDatabase.CreateAsset(n, path); else { EditorUtility.CopySerialized(n, old); Object.DestroyImmediate(n); n = old; EditorUtility.SetDirty(old); }
                target.sharedMesh = n; log += lod + " cut " + cut + " of " + tv.Length + " rim " + rim.ToString("F3") + "; ";
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets(); return log;
    }

    /// <summary>A plain cloth band under bodice and belt, so that no gap opens at the waist when the body bends.</summary>
    [MenuItem("Tools/Scout/Build Waist Band")]
    public static string WaistBand()
    {
        const string prefab = "Assets/Characters/Scout/Prefabs/Scout.prefab", path = "Assets/Characters/Scout/Model/Mesh_WaistBand.asset"; GameObject root = PrefabUtility.LoadPrefabContents(prefab); string log = "";
        try
        {
            ScoutBody b = new ScoutBody(root); b.Bake(); MeshProbe q = new MeshProbe(); q.Clear(root.transform.position); foreach (string n in new[] { "LeatherBodice", "Belt_Pouches", "Tunic" }) b.Fill(q, n, false);
            const int around = 28; float[] ys = { 0.925f, 0.950f, 0.975f, 1.000f, 1.030f, 1.065f, 1.100f }; List<Vector3> v = new List<Vector3>(), nv = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<BoneWeight> w = new List<BoneWeight>(); List<int> t = new List<int>(); ScoutBody.Part tunic = b.Parts["Tunic"]; SkinnedMeshRenderer r = tunic.R; BoneWeight[] tw = r.sharedMesh.boneWeights; Vector2[] tuv = r.sharedMesh.uv; int hips = 0, spine = 0; for (int i = 0; i < r.bones.Length; i++) { if (r.bones[i].name == "Hips") hips = i; if (r.bones[i].name == "Spine") spine = i; }
            Vector2 plain = Vector2.zero; float near = 9f; for (int i = 0; i < tunic.W.Length; i++) { float k = (tunic.W[i] - new Vector3(0.09f, 1.24f, -0.13f)).sqrMagnitude; if (k < near) { near = k; plain = tuv[i]; } }
            Matrix4x4 back = r.transform.worldToLocalMatrix; float[] prev = new float[around];
            for (int j = 0; j < ys.Length; j++) for (int i = 0; i <= around; i++)
            {
                float a = i % around * Mathf.PI * 2f / around; Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), o = new Vector3(0f, ys[j], -0.05f); int tag; Vector3 at, nn; float rad = q.Crosses(o + dir * 0.03f, o + dir * 0.24f, out tag, out at, out nn) ? (at - o).magnitude - 0.010f : prev[i % around]; if (j > 0) rad = Mathf.Min(rad, prev[i % around] + 0.010f); prev[i % around] = rad;
                v.Add(back.MultiplyPoint3x4(o + dir * rad)); nv.Add(back.MultiplyVector(dir)); uv.Add(plain + new Vector2((i % around) * 0.0004f, j * 0.0006f)); float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.955f, 1.045f, ys[j])); w.Add(new BoneWeight { boneIndex0 = hips, weight0 = 1f - k, boneIndex1 = spine, weight1 = k });
            }
            for (int j = 0; j + 1 < ys.Length; j++) for (int i = 0; i < around; i++) { int a = j * (around + 1) + i, c = a + around + 1; t.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c }); }
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = "Mesh_WaistBand"; m.SetVertices(v); m.SetNormals(nv); m.SetUVs(0, uv); m.boneWeights = w.ToArray(); m.bindposes = r.sharedMesh.bindposes; m.SetTriangles(t, 0);
            Vector3 x0 = r.transform.localToWorldMatrix.MultiplyPoint3x4(v[t[0]]), x1 = r.transform.localToWorldMatrix.MultiplyPoint3x4(v[t[1]]), x2 = r.transform.localToWorldMatrix.MultiplyPoint3x4(v[t[2]]); if (Vector3.Dot(Vector3.Cross(x1 - x0, x2 - x0), x0 - new Vector3(0f, x0.y, -0.05f)) < 0f) { for (int i = 0; i < t.Count; i += 3) { int k = t[i]; t[i] = t[i + 1]; t[i + 1] = k; } m.SetTriangles(t, 0); log += "flipped "; }
            m.RecalculateTangents(); m.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            Transform old = root.transform.Find("Mesh_WaistBand"); GameObject g = old != null ? old.gameObject : new GameObject("Mesh_WaistBand"); g.transform.SetParent(root.transform, false); g.transform.localPosition = r.transform.localPosition; g.transform.localRotation = r.transform.localRotation; g.transform.localScale = r.transform.localScale; g.layer = r.gameObject.layer;
            SkinnedMeshRenderer s = g.GetComponent<SkinnedMeshRenderer>(); if (s == null) s = g.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = m; s.bones = r.bones; s.rootBone = r.rootBone; s.localBounds = r.localBounds; s.sharedMaterial = r.sharedMaterial;
            LODGroup lg = root.GetComponent<LODGroup>(); LOD[] l = lg.GetLODs(); for (int i = 0; i < l.Length; i++) { List<Renderer> o = new List<Renderer>(l[i].renderers); o.RemoveAll(z => z == null || z == s); o.Add(s); l[i].renderers = o.ToArray(); } lg.SetLODs(l);
            PrefabUtility.SaveAsPrefabAsset(root, prefab); log += "band " + v.Count + " verts, radius " + prev[0].ToString("F3");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets(); return log;
    }

    /// <summary>Reloads a mesh asset so that the graphics card gets its new blend shape frames as well.</summary>
    public static void Refresh(string path)
    {
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) return; Resources.UnloadAsset(m); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    /// <summary>Most forward point of the hood rim at temple height, where the hands take hold of it.</summary>
    public static Vector3 HoodEdge()
    {
        Vector3 best = new Vector3(0.088f, 1.56f, -1f); GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Model/SK_Scout.fbx");
        foreach (SkinnedMeshRenderer r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "Mesh_Hood_Up_LOD0") foreach (Vector3 q in r.sharedMesh.vertices) { Vector3 b = r.transform.localToWorldMatrix.MultiplyPoint3x4(q); if (b.y > 1.545f && b.y < 1.58f && b.x > 0.04f && b.z > best.z) best = b; }
        return best;
    }

    [MenuItem("Tools/Scout/Build Hood Shapes")]
    public static string HoodShapes()
    {
        const string model = "Assets/Characters/Scout/Model/SK_Scout.fbx", prefab = "Assets/Characters/Scout/Prefabs/Scout.prefab"; string log = "";
        ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(model); mi.isReadable = true; mi.SaveAndReimport();
        Dictionary<string, Mesh> made = new Dictionary<string, Mesh>(); GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(model); MeshProbe down = new MeshProbe(); down.Clear(Vector3.zero);
        foreach (SkinnedMeshRenderer r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "Mesh_Hood_Down_LOD0") { Vector3[] hv = r.sharedMesh.vertices; int[] ht = r.sharedMesh.triangles; Matrix4x4 hw = r.transform.localToWorldMatrix; for (int i = 0; i < ht.Length; i += 3) down.Add(hw.MultiplyPoint3x4(hv[ht[i]]), hw.MultiplyPoint3x4(hv[ht[i + 1]]), hw.MultiplyPoint3x4(hv[ht[i + 2]]), 0); }
        foreach (SkinnedMeshRenderer r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!r.name.StartsWith("Mesh_Hood_Up")) continue;
            Mesh m = Object.Instantiate(r.sharedMesh); m.name = r.name + "_Shape"; Matrix4x4 w = r.transform.localToWorldMatrix, inv = w.inverse; Vector3[] v = m.vertices, n = m.normals, dv = new Vector3[v.Length], dn = new Vector3[v.Length]; m.ClearBlendShapes();
            // Pulled back by the hands up to 72 %, then it drops and settles into the shape of the lowered hood.
            float[] keys = { 0.12f, 0.24f, 0.36f, 0.48f, 0.60f, 0.72f, 0.86f, 1f }; Vector3[] end = new Vector3[v.Length], endN = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 b = w.MultiplyPoint3x4(v[i]); Quaternion q; Vector3 o = ScoutClips.HoodPull(b, 1.35f, out q); float sd; int tg; Vector3 at, nn; float h = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.375f, 1.47f, b.y));
                bool got = down.Nearest(o, 0.16f, out sd, out tg, out at, out nn); end[i] = got ? Vector3.Lerp(b, at - nn * 0.003f, Mathf.Max(h, 0.35f)) : o; endN[i] = got ? nn : q * w.MultiplyVector(n[i]);
            }
            foreach (float k in keys)
            {
                float m1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, k));
                for (int i = 0; i < v.Length; i++) { Quaternion q; Vector3 o = ScoutClips.HoodPull(w.MultiplyPoint3x4(v[i]), k, out q); o = Vector3.Lerp(o, end[i], m1); Vector3 nn = Vector3.Slerp(q * w.MultiplyVector(n[i]).normalized, endN[i], m1); dv[i] = inv.MultiplyPoint3x4(o) - v[i]; dn[i] = inv.MultiplyVector(nn) - n[i]; }
                m.AddBlendShapeFrame("HoodBack", k * 100f, dv, dn, null);
            }
            string path = "Assets/Characters/Scout/Model/" + r.name + "_Shape.asset"; Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) AssetDatabase.CreateAsset(m, path); else { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; EditorUtility.SetDirty(old); }
            made[r.name] = m; log += r.name + " " + m.vertexCount + "; ";
        }
        GameObject root = PrefabUtility.LoadPrefabContents(prefab);
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (made.ContainsKey(r.name) && r.sharedMesh != made[r.name]) { r.sharedMesh = made[r.name]; r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size * 1.6f); }
        PrefabUtility.SaveAsPrefabAsset(root, prefab); PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets(); foreach (string k in made.Keys) Refresh("Assets/Characters/Scout/Model/" + k + "_Shape.asset"); return log; // Read/Write stays on: the cloth needs the vertices at run time
    }
}
