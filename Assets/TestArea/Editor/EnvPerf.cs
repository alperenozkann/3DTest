using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Play mode: switches parts of the scene off one after the other and notes the frame time.</summary>
public static class EnvPerf
{
    private static readonly FrameTiming[] one = new FrameTiming[1];
    private class Step { public string Name; public Action On, Off; }
    private static List<Step> steps; private static int at, frames; private static float from, gpu; private static int gpuCount; private static readonly StringBuilder log = new StringBuilder();

    public static string Begin()
    {
        Terrain t = Terrain.activeTerrain; UniversalRenderPipelineAsset rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; GameObject cottage = GameObject.Find("Cottage"), nature = GameObject.Find("Nature"), fx = GameObject.Find("Effects"), back = GameObject.Find("Backdrop"), player = GameObject.Find("Player"); Light sun = RenderSettings.sun; Light[] lamps = cottage.GetComponentsInChildren<Light>().Where(l => l.enabled).ToArray();
        int msaa = rp.msaaSampleCount, casc = rp.shadowCascadeCount; float sd = rp.shadowDistance, dd = t.detailObjectDistance, scale = rp.renderScale; UniversalAdditionalCameraData cam = Camera.main.GetUniversalAdditionalCameraData(); bool post = cam.renderPostProcessing; ScriptableRendererData rd = rp.rendererDataList[0]; List<ScriptableRendererFeature> feats = rd.rendererFeatures;
        steps = new List<Step> { new Step { Name = "all" }, S("no grass", () => t.detailObjectDistance = 0f, () => t.detailObjectDistance = dd), S("no trees+grass", () => t.drawTreesAndFoliage = false, () => t.drawTreesAndFoliage = true), S("no terrain", () => t.enabled = false, () => t.enabled = true), S("no lamps", () => Array.ForEach(lamps, l => l.enabled = false), () => Array.ForEach(lamps, l => l.enabled = true)), S("no cottage", () => cottage.SetActive(false), () => cottage.SetActive(true)), S("no rocks", () => nature.SetActive(false), () => nature.SetActive(true)), S("no effects", () => fx.SetActive(false), () => fx.SetActive(true)), S("no water/hills", () => back.SetActive(false), () => back.SetActive(true)),
            S("no sun shadow", () => sun.shadows = LightShadows.None, () => sun.shadows = LightShadows.Soft), S("msaa 1", () => rp.msaaSampleCount = 1, () => rp.msaaSampleCount = msaa), S("shadow 45m", () => rp.shadowDistance = 45f, () => rp.shadowDistance = sd), S("no post", () => cam.renderPostProcessing = false, () => cam.renderPostProcessing = post), S("no features", () => feats.ForEach(f => f.SetActive(false)), () => feats.ForEach(f => f.SetActive(true))), S("scale .75", () => rp.renderScale = 0.75f, () => rp.renderScale = scale), S("no player", () => player.GetComponentsInChildren<ScoutCape>().ToList().ForEach(c => c.enabled = false), () => player.GetComponentsInChildren<ScoutCape>().ToList().ForEach(c => c.enabled = true)), new Step { Name = "all again" } };
        log.Clear(); log.Append("msaa " + msaa + " cascades " + casc + " shadows " + sd + " gpu " + SystemInfo.graphicsDeviceName + " cpu " + SystemInfo.processorType + "\n"); at = -1; frames = 0; EditorApplication.update -= Tick; EditorApplication.update += Tick; Next(); return "started";
    }

    private static Step S(string n, Action on, Action off) { return new Step { Name = n, On = on, Off = off }; }
    private static void Next() { if (at >= 0 && steps[at].Off != null) steps[at].Off(); at++; if (at >= steps.Count) { EditorApplication.update -= Tick; steps = null; return; } if (steps[at].On != null) steps[at].On(); frames = Time.frameCount; from = -1f; gpu = 0f; gpuCount = 0; }

    private static void Tick()
    {
        if (steps == null || !Application.isPlaying) { EditorApplication.update -= Tick; return; }
        int n = Time.frameCount - frames; FrameTimingManager.CaptureFrameTimings(); if (from >= 0f && FrameTimingManager.GetLatestTimings(1, one) == 1 && one[0].gpuFrameTime > 0.0) { gpu += (float)one[0].gpuFrameTime; gpuCount++; } if (from < 0f) { if (n >= 12) { from = Time.realtimeSinceStartup; frames = Time.frameCount; } return; }
        if (n < 45) return; float ms = (Time.realtimeSinceStartup - from) * 1000f / n; log.Append(steps[at].Name + ": gpu " + (gpu / Mathf.Max(1, gpuCount)).ToString("F1") + " ms, frame " + ms.ToString("F1") + " ms\n"); Next();
    }

    public static string Result() { return (steps == null ? "done\n" : "running\n") + log; }
}
