using UnityEngine;

/// <summary>Switches the scout between hood-up and hood-down, with an optional smooth pull-back.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ScoutHood : MonoBehaviour
{
    [SerializeField] private bool hoodUp = true;

    private float back = -1f;

    public bool HoodUp
    {
        get { return hoodUp; }
        set { hoodUp = value; back = -1f; Apply(); }
    }

    /// <summary>0 = worn, 1 = lying behind the neck. Used while the hood animation plays.</summary>
    public void SetBack(float amount) { back = Mathf.Clamp01(amount); hoodUp = back < 0.97f; Apply(); }

    /// <summary>How far the hood is pulled back at a moment (0..1) of the take-off or put-on animation.</summary>
    public static float Back(float u, bool off)
    {
        if (off) { float fall = Mathf.Clamp01((u - 0.57f) / 0.13f); return 0.72f * Smooth(0.29f, 0.60f, u) + 0.28f * fall * fall; }
        return 1f - 0.28f * Smooth(0.28f, 0.39f, u) - 0.72f * Smooth(0.35f, 0.67f, u);
    }

    private static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

    private void OnEnable() { Apply(); }
    private void OnValidate() { back = -1f; Apply(); }

    private void Apply()
    {
        float weight = back < 0f ? (hoodUp ? 0f : 100f) : back * 100f;
        foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name.StartsWith("Mesh_Hood_Up"))
            {
                r.forceRenderingOff = !hoodUp;
                if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) r.SetBlendShapeWeight(0, weight);
            }
            else if (r.name.StartsWith("Mesh_Hood_Down")) r.forceRenderingOff = hoodUp;
            else if (r.name.StartsWith("Mesh_HairLong") && r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) r.SetBlendShapeWeight(0, 100f - weight); // pressed flat under the cloth
        }
    }
}
