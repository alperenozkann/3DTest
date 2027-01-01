using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Plays the game with random keys for minutes on end and notes everything that should not happen, with a picture of the first cases of each kind.</summary>
public static class ScoutMonkey
{
    private const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    private static readonly Vector3[] Spots = { new Vector3(-6.3f, 0f, -14f), new Vector3(18.2f, -.2f, 15.5f), new Vector3(12f, 0f, 8.3f), new Vector3(-4.6f, 0f, 9.6f), new Vector3(-5.4f, 0f, 24f), new Vector3(1.4f, 2.5f, 24.2f), new Vector3(7.2f, 2.5f, 24.2f), new Vector3(16f, 0f, 3.5f), new Vector3(4.6f, 0f, 17f), new Vector3(20.5f, 0f, 20.5f), new Vector3(-14f, 0f, 2f), new Vector3(30f, 0f, 2f), new Vector3(20.6f, 2.1f, 15.2f), new Vector3(12.4f, 0f, 8.2f), new Vector3(13.2f, 0f, 8.1f), new Vector3(35.5f, 0f, -2.5f) };
    private static System.Random rnd; private static Keyboard kb; private static float end, next, hop, swing, t0, spotTime; private static int spot, frames; private static Vector3 last, anchor; private static float anchorTime, modeSince; private static string mode = ""; private static GameObject player; private static Component scout, view; private static FieldInfo fMode, fState, fSpeed, fYaw, fPitch; private static bool jumped;
    private static readonly Dictionary<string, int> count = new Dictionary<string, int>(); private static readonly Dictionary<string, string> first = new Dictionary<string, string>(); private static readonly Dictionary<string, float> lastNote = new Dictionary<string, float>(); private static readonly Dictionary<string, int> modes = new Dictionary<string, int>(); private static int shots; private static Camera eye; private static int errors; private static string error = "";

    public static string Begin(float seconds, int seed, float step)
    {
        Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; kb = null; foreach (InputDevice d in InputSystem.devices) if (d.name.StartsWith("TestKeys")) kb = (Keyboard)d; if (kb == null) kb = InputSystem.AddDevice<Keyboard>("TestKeys"); kb.MakeCurrent();
        foreach (InputDevice d in InputSystem.devices) if (d is Mouse) InputSystem.DisableDevice(d);
        rnd = new System.Random(seed); player = GameObject.Find("Player"); scout = player.GetComponent("ScoutPlayer"); view = GameObject.Find("Main Camera").GetComponent("ScoutCamera"); fMode = scout.GetType().GetField("mode", Any); fState = scout.GetType().GetField("state", Any); fSpeed = scout.GetType().GetField("speed", Any); fYaw = view.GetType().GetField("yaw", Any); fPitch = view.GetType().GetField("pitch", Any);
        count.Clear(); first.Clear(); lastNote.Clear(); modes.Clear(); shots = 0; frames = 0; errors = 0; error = ""; t0 = Time.time; end = Time.time + seconds; next = hop = 0f; spot = seed % Spots.Length; Time.captureDeltaTime = step; last = player.transform.position; anchor = last; anchorTime = Time.time; jumped = true;
        Application.logMessageReceived -= Heard; Application.logMessageReceived += Heard; if (GameObject.Find("TestHook") == null) new GameObject("TestHook").AddComponent<ScoutTestHook>(); ScoutTestHook.Late = Frame; return "monkey on " + seconds + " s";
    }

    private static void Heard(string m, string s, LogType t) { if (t == LogType.Log) return; errors++; if (error.Length < 900) error += t + ": " + m + "\n" + (s.Length > 260 ? s.Substring(0, 260) : s) + "\n"; }

    private static void Note(string what, string detail, bool picture)
    {
        float l; if (lastNote.TryGetValue(what, out l) && Time.time - l < 2.5f) return; lastNote[what] = Time.time; int c; count.TryGetValue(what, out c); count[what] = c + 1; string line = (Time.time - t0).ToString("F1") + "s " + player.transform.position.ToString("F1") + " " + fMode.GetValue(scout) + "/" + fState.GetValue(scout) + " " + detail;
        if (c < 4) first[what] = (c > 0 ? first[what] + "\n      " : "") + line + (picture && c < 2 && shots < 16 ? " [pic " + shots + "]" : ""); if (picture && c < 2 && shots < 16) Shoot("mk_" + shots++);
    }

    private static void Shoot(string n)
    {
        Camera m = Camera.main; if (eye == null) { eye = new GameObject("MonkeyCam").AddComponent<Camera>(); eye.enabled = false; } Transform p = player.transform; RenderTexture rt = new RenderTexture(900, 420, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Texture2D x = new Texture2D(900, 420, TextureFormat.RGB24, false);
        eye.targetTexture = rt; eye.nearClipPlane = 0.05f; eye.farClipPlane = 300f; eye.rect = new Rect(0f, 0f, 0.5f, 1f); eye.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation); eye.fieldOfView = m.fieldOfView; eye.Render(); eye.rect = new Rect(0.5f, 0f, 0.5f, 1f); Vector3 c = p.position + Vector3.up * 0.9f; eye.transform.position = c + p.right * 2.3f + Vector3.up * 0.5f - p.forward * 0.5f; eye.transform.LookAt(c); eye.fieldOfView = 50f; eye.Render();
        RenderTexture.active = rt; x.ReadPixels(new Rect(0, 0, 900, 420), 0, 0); System.IO.File.WriteAllBytes("C:/UnityAssets/HeroCharacter/previews/" + n + ".png", x.EncodeToPNG()); RenderTexture.active = null; eye.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(x);
    }

    private static void Frame()
    {
        if (!Application.isPlaying || player == null) { Stop(); return; } float t = Time.time; if (t > end) { Stop(); return; } frames++; CharacterController k = player.GetComponent<CharacterController>(); string now = fMode.GetValue(scout).ToString(); Vector3 at = player.transform.position; int n; modes.TryGetValue(now, out n); modes[now] = n + 1;

        // ---- what must not happen
        if (float.IsNaN(at.x + at.y + at.z)) { Note("NaN", "", false); Stop(); return; }
        float ground = Terrain.activeTerrain.SampleHeight(at) + Terrain.activeTerrain.transform.position.y; if (at.y < ground - 0.25f) Note("under the ground", "ground " + ground.ToString("F2"), true);
        if (!jumped && (at - last).magnitude > 0.16f + 9f * Time.deltaTime) Note("jump in position", (at - last).magnitude.ToString("F2") + " m from " + last.ToString("F2") + " was " + mode, false);
        if (now != mode) { mode = now; modeSince = t; } float limit = now == "Air" ? 3.5f : now == "Ground" || now == "Hang" ? 1e9f : 2.2f; if (t - modeSince > limit) { Note("stuck in " + now, "", true); modeSince = t; }
        if (at.y < -1.75f - 0.85f) Note("deep in the water", "", true);
        float speed = (float)fSpeed.GetValue(scout); Vector3 flat = at - anchor; flat.y = 0f; if (flat.magnitude > 0.5f || speed < 1f || now != "Ground") { anchor = at; anchorTime = t; } else if (t - anchorTime > 1.2f) { Collider[] c = Physics.OverlapCapsule(at + Vector3.up * 0.4f, at + Vector3.up * 1.4f, 0.36f, ~(1 << 2)); string s = ""; foreach (Collider x in c) if (!(x is TerrainCollider)) s += x.name + " "; Note("runs on the spot", "v " + speed.ToString("F1") + " against " + s, true); anchorTime = t; }
        if (now == "Ground") foreach (Collider x in Physics.OverlapCapsule(at + Vector3.up * 0.45f, at + Vector3.up * Mathf.Max(0.5f, k.height - 0.35f), 0.10f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (x != k && !(x is TerrainCollider)) { Note("inside " + x.name, "", true); break; }
        Camera cam = Camera.main; foreach (Collider x in Physics.OverlapSphere(cam.transform.position, 0.06f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (x != k) { Note("camera in " + x.name, "", true); break; }
        if (cam.transform.position.y < ground - 50f) Note("camera lost", "", false); float ch = Terrain.activeTerrain.SampleHeight(cam.transform.position) + Terrain.activeTerrain.transform.position.y; if (cam.transform.position.y < ch) Note("camera under the ground", "", true);
        Animator an = player.GetComponentInChildren<Animator>(); Vector3 head = an.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.08f; if ((now == "Ground" && k.height > 1.6f) || now == "Air") foreach (Collider x in Physics.OverlapSphere(head, 0.05f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (x != k) { Note("head in " + x.name, "", true); break; }
        string st = (string)fState.GetValue(scout); AnimatorStateInfo si = an.GetCurrentAnimatorStateInfo(0); if (!an.IsInTransition(0) && st.Length > 0 && !si.IsName(st)) Note("animation is not " + st, "", false);
        last = at; jumped = false;

        // ---- random play
        if (t > hop) { hop = t + 16f; spot = (spot + 1 + rnd.Next(3)) % Spots.Length; Vector3 s = Spots[spot]; if (s.y == 0f) s.y = Terrain.activeTerrain.SampleHeight(s) + Terrain.activeTerrain.transform.position.y; if (now != "Hang" && now != "Climb" && now != "Lift" && now != "Feed") { k.enabled = false; player.transform.position = s + Vector3.up * 0.05f; k.enabled = true; jumped = true; last = player.transform.position; anchor = last; anchorTime = t; } else hop = t + 1f; }
        if (t > swing) { swing = t + 0.5f + (float)rnd.NextDouble() * 2.5f; yawRate = rnd.NextDouble() < 0.5 ? 0f : ((float)rnd.NextDouble() - 0.5f) * 260f; pitchGoal = -5f + (float)rnd.NextDouble() * 35f; }
        fYaw.SetValue(view, (float)fYaw.GetValue(view) + yawRate * Time.deltaTime); fPitch.SetValue(view, Mathf.MoveTowards((float)fPitch.GetValue(view), pitchGoal, 20f * Time.deltaTime));
        if (t > next)
        {
            next = t + 0.12f + (float)rnd.NextDouble() * 1.1f; List<Key> keys = new List<Key>(); double d = rnd.NextDouble(); if (d < 0.50) keys.Add(Key.W); else if (d < 0.60) { keys.Add(Key.W); keys.Add(Key.D); } else if (d < 0.70) { keys.Add(Key.W); keys.Add(Key.A); } else if (d < 0.77) keys.Add(Key.A); else if (d < 0.84) keys.Add(Key.D); else if (d < 0.92) keys.Add(Key.S); if (rnd.NextDouble() < 0.62) keys.Add(Key.LeftShift);
            double e = rnd.NextDouble(); if (e < 0.24) { keys.Add(Key.Space); next = t + 0.10f + (float)rnd.NextDouble() * 0.3f; } else if (e < 0.31) keys.Add(Key.Q); else if (e < 0.35) keys.Add(Key.C); else if (e < 0.37) keys.Add(Key.H); else if (e < 0.41) keys.Add(Key.E); else if (e < 0.42) keys.Add(Key.G); else if (e < 0.425) { keys.Add(Key.R); jumped = true; } else if (e < 0.48) keys.Add(Key.Digit1); double h = rnd.NextDouble(); ScoutPlayer.TestButtons = h < 0.22 ? 1 : h < 0.32 ? 2 : 0; InputSystem.QueueStateEvent(kb, new KeyboardState(keys.ToArray())); if (keys.Contains(Key.R)) respawn = t + 0.2f;
        }
        if (t < respawn) jumped = true;
    }

    private static float yawRate, pitchGoal, respawn;

    public static void Stop()
    {
        ScoutPlayer.TestButtons = -1; ScoutTestHook.Late = null; Time.captureDeltaTime = 0f; Application.logMessageReceived -= Heard; if (kb != null) { InputSystem.QueueStateEvent(kb, new KeyboardState()); InputSystem.RemoveDevice(kb); kb = null; } foreach (InputDevice d in InputSystem.devices) if (d is Mouse) InputSystem.EnableDevice(d); InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.ResetAndDisableNonBackgroundDevices; if (eye != null) UnityEngine.Object.Destroy(eye.gameObject);
    }

    public static string Report()
    {
        StringBuilder s = new StringBuilder((ScoutTestHook.Late != null ? "running " : "done ") + (Time.time - t0).ToString("F0") + " s, frames " + frames + ", errors " + errors + "\n" + error); foreach (KeyValuePair<string, int> m in modes) s.Append(m.Key + " " + (100f * m.Value / Mathf.Max(1, frames)).ToString("F1") + "%  "); s.Append("\n"); foreach (KeyValuePair<string, int> c in count) s.AppendLine("* " + c.Key + " x" + c.Value + "\n      " + first[c.Key]); return s.ToString();
    }
}
