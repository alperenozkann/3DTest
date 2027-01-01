using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Drives the player with scripted keys in play mode, records contact sheets and measures clipping while the cloth is live.</summary>
public static class ScoutPlayTest
{
    private class Step { public float At; public Key[] Keys; }
    private static List<Step> steps; private static readonly List<Color32[]> shots = new List<Color32[]>(); private static float start, next, every, from, to, size, centre; private static string file; private static StringBuilder log; private static int index, W, H, cols, frames; private static Keyboard kb; private static float[] yaws; private static GameObject cg; private static bool follow, measure, eye;
    private static ScoutBody body; private static MeshProbe probe; private static readonly Dictionary<string, float> worst = new Dictionary<string, float>(); private static readonly Dictionary<string, int> hits = new Dictionary<string, int>(); private static readonly Dictionary<string, string> when = new Dictionary<string, string>(); private static int measured;

    /// <summary>script: 't:Key+Key; t:' ... yaw list is relative to the world unless follow is set, then relative to the player.</summary>
    public static string Begin(string outFile, string script, float shotFrom, float shotTo, float interval, string camYaws, float orthoSize, float centreY, int w, int h, int columns, bool followPlayer, bool audit)
    {
        steps = new List<Step>(); foreach (string s in script.Split(';')) { string[] a = s.Trim().Split(':'); List<Key> k = new List<Key>(); if (a.Length > 1) foreach (string n in a[1].Split('+')) if (n.Trim().Length > 0) k.Add((Key)Enum.Parse(typeof(Key), n.Trim())); steps.Add(new Step { At = float.Parse(a[0], CultureInfo.InvariantCulture), Keys = k.ToArray() }); }
        eye = camYaws == "cam"; string[] y = (eye ? "0" : camYaws).Split(','); yaws = new float[y.Length]; for (int i = 0; i < y.Length; i++) yaws[i] = float.Parse(y[i], CultureInfo.InvariantCulture);
        Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; kb = null; foreach (InputDevice d in InputSystem.devices) if (d.name.StartsWith("TestKeys")) kb = (Keyboard)d; if (kb == null) kb = InputSystem.AddDevice<Keyboard>("TestKeys"); kb.MakeCurrent();
        shots.Clear(); worst.Clear(); hits.Clear(); when.Clear(); measured = 0; file = outFile; from = shotFrom; to = shotTo; every = interval; next = shotFrom; index = 0; frames = 0; log = new StringBuilder(); W = w; H = h; cols = columns; size = orthoSize; centre = centreY; follow = followPlayer; measure = audit; start = Time.time; Time.captureDeltaTime = 1f / 60f;
        GameObject scout = GameObject.Find("Player").GetComponentInChildren<Animator>().gameObject; body = new ScoutBody(scout); ScoutCape c = scout.GetComponent<ScoutCape>(); if (c != null) for (int i = 0; i < c.ViewCount; i++) body.AddView(i == c.ViewCount - 1 ? "CapeCloth" : "Skirt", c.ViewMesh(i)); probe = new MeshProbe();
        if (GameObject.Find("TestHook") == null) new GameObject("TestHook").AddComponent<ScoutTestHook>(); ScoutTestHook.Late = Frame; busy = false; return "started " + (c != null ? c.Info : "");
    }

    /// <summary>Near plane of the side cameras, to look into a room through its wall.</summary>
    public static float Near = 0.1f;

    private static bool busy; private static List<string> route; private static float leg;

    /// <summary>After Begin: walks by itself. Legs 'x,z,Key+Key' (the camera looks at the point) or '!Key,seconds' (press, then wait), '#name' saves the game view.</summary>
    public static string Route(string legs) { route = new List<string>(legs.Split(';')); leg = 0f; return route.Count + " legs"; }

    private static void Drive(GameObject pl, float t)
    {
        string[] a = route[0].Trim().Split(','); leg += Time.deltaTime; bool done;
        if (a[0][0] == '#') { if (leg <= Time.deltaTime) ScreenCapture.CaptureScreenshot("C:/UnityAssets/HeroCharacter/previews/" + a[0].Substring(1) + ".png"); done = leg > 0.05f; }
        else if (a[0][0] == '!') { InputSystem.QueueStateEvent(kb, leg < 0.15f && a[0].Length > 1 ? new KeyboardState((Key)Enum.Parse(typeof(Key), a[0].Substring(1))) : new KeyboardState()); done = leg > float.Parse(a[1], CultureInfo.InvariantCulture); }
        else
        {
            Vector3 to = new Vector3(float.Parse(a[0], CultureInfo.InvariantCulture), 0f, float.Parse(a[1], CultureInfo.InvariantCulture)) - pl.transform.position; to.y = 0f; Component cam = GameObject.Find("Main Camera").GetComponent("ScoutCamera"); FieldInfo f = cam.GetType().GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance); f.SetValue(cam, Mathf.MoveTowardsAngle((float)f.GetValue(cam), Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 220f * Time.deltaTime));
            List<Key> k = new List<Key>(); foreach (string n in a[2].Split('+')) k.Add((Key)Enum.Parse(typeof(Key), n)); InputSystem.QueueStateEvent(kb, new KeyboardState(k.ToArray())); done = to.magnitude < 0.45f || leg > 25f; if (leg > 25f) log.Append(" STUCK at " + pl.transform.position.ToString("F1") + " on the way to " + route[0]);
        }
        if (!done) return; log.Append("[" + t.ToString("F1") + " " + route[0] + " done] "); route.RemoveAt(0); leg = 0f; if (route.Count == 0) { InputSystem.QueueStateEvent(kb, new KeyboardState()); route = null; to = t + 0.1f; }
    }

    /// <summary>Puts the player somewhere (world x, z, metres above the ground, heading).</summary>
    public static string Place(float x, float z, float up, float yaw)
    {
        GameObject g = GameObject.Find("Player"); CharacterController k = g.GetComponent<CharacterController>(); RaycastHit h; float y = Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out h, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point.y : 0f; k.enabled = false; g.transform.SetPositionAndRotation(new Vector3(x, y + up + 0.02f, z), Quaternion.Euler(0f, yaw, 0f)); k.enabled = true;
        Component cam = GameObject.Find("Main Camera").GetComponent("ScoutCamera"); cam.GetType().GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(cam, yaw); return g.transform.position + " on " + (h.collider != null ? h.collider.name : "-") + " n=" + h.normal.ToString("F2");
    }

    public static string Status()
    {
        StringBuilder s = new StringBuilder(steps == null ? "done" : "running"); s.AppendLine(" measured " + measured); foreach (KeyValuePair<string, float> k in worst) s.AppendLine(k.Key + ": worst " + (k.Value * 1000f).ToString("F0") + "mm, bad " + hits[k.Key] + " @ " + when[k.Key]); ScoutCape c = GameObject.Find("Player") != null ? GameObject.Find("Player").GetComponentInChildren<ScoutCape>() : null; if (c != null) s.AppendLine("cloth ms " + c.Milliseconds.ToString("F2") + " most " + c.MostNeighbours); return s + log.ToString();
    }

    private static void Note(string what, float depth, string at) { float o; if (!worst.TryGetValue(what, out o)) { worst[what] = depth; hits[what] = 1; when[what] = at; } else { hits[what]++; if (depth > o) { worst[what] = depth; when[what] = at; } } }

    private static void Frame()
    {
        if (steps == null || busy) return; if (!Application.isPlaying) { Stop(); return; } busy = true;
        try
        {
            float t = Time.time - start; GameObject pl = GameObject.Find("Player"); frames++;
            if (route != null) Drive(pl, t);
            while (index < steps.Count && t >= steps[index].At) { InputSystem.QueueStateEvent(kb, new KeyboardState(steps[index].Keys)); index++; }
            Component sp = pl.GetComponent("ScoutPlayer"); BindingFlags fl = BindingFlags.NonPublic | BindingFlags.Instance; string state = (string)sp.GetType().GetField("state", fl).GetValue(sp);
            if (measure && t >= from && t <= to && frames % 4 == 0) Measure(t.ToString("F2") + " " + state);
            if (t >= next && next <= to)
            {
                next += every; log.Append(t.ToString("F2") + " " + state + " v=" + ((float)sp.GetType().GetField("speed", fl).GetValue(sp)).ToString("F1") + " y=" + pl.transform.position.y.ToString("F2") + " yaw=" + pl.transform.eulerAngles.y.ToString("F0") + " | ");
                if (cg == null) { cg = new GameObject("TestCam"); Camera n = cg.AddComponent<Camera>(); n.enabled = false; n.orthographic = true; n.nearClipPlane = Near; n.farClipPlane = 14f; n.clearFlags = CameraClearFlags.SolidColor; n.backgroundColor = new Color(0.6f, 0.66f, 0.72f); }
                Camera c = cg.GetComponent<Camera>(); c.orthographicSize = size;
                foreach (float yaw in yaws)
                {
                    Quaternion q = Quaternion.Euler(4f, yaw + (follow ? pl.transform.eulerAngles.y : 0f), 0f); cg.transform.SetPositionAndRotation(pl.transform.position + Vector3.up * centre - q * Vector3.forward * 4f, q); if (eye) { Camera m = Camera.main; cg.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation); c.orthographic = false; c.fieldOfView = m.fieldOfView; c.nearClipPlane = m.nearClipPlane; c.farClipPlane = m.farClipPlane; c.clearFlags = CameraClearFlags.Skybox; UnityEngine.Rendering.Universal.UniversalAdditionalCameraData ud = cg.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); if (ud == null) ud = cg.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); ud.renderPostProcessing = true; }
                    RenderTexture rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4); c.targetTexture = rt; c.aspect = (float)W / H; c.Render(); RenderTexture.active = rt; Texture2D x = new Texture2D(W, H, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, W, H), 0, 0); shots.Add(x.GetPixels32()); UnityEngine.Object.DestroyImmediate(x); RenderTexture.active = null; c.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
                }
            }
            if (index >= steps.Count && t > to) { Sheet(); Stop(); }
        }
        catch (Exception e) { log.AppendLine(e.ToString()); Stop(); }
        finally { busy = false; }
    }

    private static void Stop() { steps = null; route = null; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.ResetAndDisableNonBackgroundDevices; if (kb != null) { InputSystem.RemoveDevice(kb); kb = null; } Time.captureDeltaTime = 0f; ScoutTestHook.Late = null; if (cg != null) UnityEngine.Object.Destroy(cg); }

    /// <summary>One row per camera angle, frames from left to right, wrapped after the given number of columns.</summary>
    private static void Sheet()
    {
        int per = yaws.Length, count = shots.Count / per, wrap = (count + cols - 1) / cols; if (count == 0) return; Texture2D s = new Texture2D(cols * W, wrap * per * H, TextureFormat.RGB24, false); Color32[] clear = new Color32[s.width * s.height]; s.SetPixels32(clear);
        for (int i = 0; i < count; i++) for (int k = 0; k < per; k++) s.SetPixels32(i % cols * W, s.height - (i / cols * per + k + 1) * H, W, H, shots[i * per + k]); s.Apply(); System.IO.File.WriteAllBytes("C:/UnityAssets/HeroCharacter/previews/" + file + ".png", s.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(s); shots.Clear();
    }

    private static readonly string[] Solid = { "Tunic", "LeatherBodice", "Belt_Pouches", "Body", "Boots", "Skirt" };
    private static readonly Dictionary<string, int[]> edges = new Dictionary<string, int[]>();

    private static int[] Edges(ScoutBody.Part p)
    {
        int[] e; if (edges.TryGetValue(p.Name + p.Tris.Length, out e)) return e; HashSet<long> seen = new HashSet<long>(); List<int> l = new List<int>();
        for (int t = 0; t < p.Tris.Length; t += 3) for (int k = 0; k < 3; k++) { int a = p.Tris[t + k], b = p.Tris[t + (k + 1) % 3]; long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b); if (seen.Add(key)) { l.Add(a); l.Add(b); } }
        return edges[p.Name + p.Tris.Length] = l.ToArray();
    }

    /// <summary>Edges of a part that pierce the probe. side +1: how far they stick out in front, -1: how far they go in.</summary>
    private static float Pierce(ScoutBody.Part p, Predicate<int> use, float side, out int count, out string where)
    {
        int[] e = Edges(p); float worstDepth = 0f; count = 0; where = "";
        for (int i = 0; i < e.Length; i += 2)
        {
            if (!use(e[i]) || !use(e[i + 1])) continue; int t; Vector3 at, n; if (!probe.Crosses(p.W[e[i]], p.W[e[i + 1]], out t, out at, out n)) continue; count++;
            float d = Mathf.Max(side * Vector3.Dot(p.W[e[i]] - at, n), side * Vector3.Dot(p.W[e[i + 1]] - at, n)); if (d > worstDepth) { worstDepth = d; Vector3 l = body.Root.InverseTransformPoint(at); where = ScoutBody.Names[t] + " at " + l.ToString("F2"); }
        }
        return worstDepth;
    }

    private static void Measure(string at)
    {
        measured++; body.Bake(); ScoutBody.Part cape = body.Parts.ContainsKey("CapeCloth") ? body.Parts["CapeCloth"] : body.Parts["Cape"], skirt = body.Parts.ContainsKey("Skirt") ? body.Parts["Skirt"] : null; int c; string w; float d; float top = body.Root.position.y;
        probe.Clear(body.Root.position); body.Fill(probe, cape.Name, true);
        foreach (string name in Solid) { ScoutBody.Part p; if (!body.Parts.TryGetValue(name, out p)) continue; d = Pierce(p, i => !ScoutBody.IsArm(p.Bone[i]) && p.W[i].y < top + 1.26f, 1f, out c, out w); if (d > 0.002f) Note(name + " through cape", d, at + " n" + c + " " + w); }
        d = Pierce(body.Parts["Gloves"], i => true, 1f, out c, out w); if (d > 0.002f) Note("Gloves through cape", d, at + " n" + c + " " + w);
        if (skirt != null) { probe.Clear(body.Root.position); body.Fill(probe, "Skirt", true); foreach (string name in new[] { "Body", "Boots" }) { ScoutBody.Part p = body.Parts[name]; d = Pierce(p, i => p.W[i].y < top + 0.95f, 1f, out c, out w); if (d > 0.002f) Note(name + " through skirt", d, at + " n" + c + " " + w); } }
        probe.Clear(body.Root.position); foreach (string o in ScoutAudit.HandObstacles) body.Fill(probe, o, false); if (body.Parts["Hood_Up"].R.forceRenderingOff == false) body.Fill(probe, "Hood_Up", false); else body.Fill(probe, "Hood_Down", false);
        foreach (string side in new[] { "Left", "Right" }) { float m = 0f; int n = 0; string k = ""; foreach (string pn in new[] { "Gloves", "Tunic" }) { ScoutBody.Part p = body.Parts[pn]; d = Pierce(p, i => p.Bone[i].StartsWith(side) && ScoutBody.IsHand(p.Bone[i]), -1f, out c, out w); n += c; if (d > m) { m = d; k = w; } } if (m > 0.002f) Note(side + " arm in body", m, at + " n" + n + " " + k); }
        if (skirt != null) { probe.Clear(body.Root.position); body.Fill(probe, "Skirt", true); d = Pierce(body.Parts["Gloves"], i => true, -1f, out c, out w); if (d > 0.002f) Note("Gloves in skirt", d, at + " n" + c + " " + w); }
        ScoutBody.Part l0 = body.Parts["Gloves"]; probe.Clear(body.Root.position); body.Fill(probe, "Gloves", true, b => b.StartsWith("Left")); d = Pierce(l0, i => l0.Bone[i].StartsWith("Right"), -1f, out c, out w); if (d > 0.002f) Note("Hands in each other", d, at + " n" + c);
    }
}
