using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Editor helper: renders several views of the open scene into one picture.</summary>
public static class EnvShot
{
    /// <summary>Seven numbers per view: position, look-at point, field of view (negative = orthographic half height).</summary>
    public static string Sheet(string file, float[] v, int w, int h, int cols, bool foliage)
    {
        int n = v.Length / 7, rows = (n + cols - 1) / cols; Texture2D sheet = new Texture2D(cols * w, rows * h, TextureFormat.RGB24, false);
        GameObject go = new GameObject("shot") { hideFlags = HideFlags.HideAndDontSave }; Camera c = go.AddComponent<Camera>(); UniversalAdditionalCameraData d = go.AddComponent<UniversalAdditionalCameraData>();
        d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; c.nearClipPlane = 0.05f; c.farClipPlane = 900f; c.allowHDR = true; Terrain t = Terrain.activeTerrain; bool had = t != null && t.drawTreesAndFoliage; if (t != null) t.drawTreesAndFoliage = foliage;
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        try
        {
            for (int i = 0; i < n; i++)
            {
                int o = i * 7; Vector3 p = new Vector3(v[o], v[o + 1], v[o + 2]), l = new Vector3(v[o + 3], v[o + 4], v[o + 5]); Vector3 f = l - p; go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, Mathf.Abs(f.normalized.y) > 0.99f ? Vector3.forward : Vector3.up));
                c.orthographic = v[o + 6] < 0f; if (c.orthographic) c.orthographicSize = -v[o + 6]; else c.fieldOfView = v[o + 6]; c.targetTexture = rt; c.aspect = (float)w / h; c.Render(); c.Render();
                RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, w, h), (i % cols) * w, (rows - 1 - i / cols) * h);
            }
            sheet.Apply(); System.IO.File.WriteAllBytes("C:/UnityAssets/HeroCharacter/previews/" + file, sheet.EncodeToJPG(88));
        }
        finally { RenderTexture.active = null; c.targetTexture = null; rt.Release(); Object.DestroyImmediate(go); Object.DestroyImmediate(sheet); if (t != null) t.drawTreesAndFoliage = had; }
        return n + " views";
    }
}
