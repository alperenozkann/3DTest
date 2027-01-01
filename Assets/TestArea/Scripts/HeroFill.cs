using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>A faint light from beside the camera that reaches only the character, so that she stays readable in dark rooms and deep shade.</summary>
public class HeroFill : MonoBehaviour
{
    [SerializeField] private Transform hero;
    [SerializeField, Range(0f, 2f)] private float indoors = 0.80f;
    [SerializeField, Range(0f, 2f)] private float outdoors = 0.42f;

    private const uint HeroLayer = 4u;
    private static readonly Vector3[] Sides = { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
    private readonly Color[] found = new Color[5];
    private Light lamp;

    private void Start()
    {
        GameObject g = new GameObject("Hero fill");
        g.transform.SetParent(transform, false);
        g.transform.localRotation = Quaternion.Euler(20f, -26f, 0f);
        lamp = g.AddComponent<Light>();
        lamp.type = LightType.Directional;
        lamp.shadows = LightShadows.None;
        lamp.color = new Color(1f, 0.95f, 0.88f);
        lamp.intensity = 0f;
        g.AddComponent<UniversalAdditionalLightData>().renderingLayers = HeroLayer;
        foreach (Renderer r in hero.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= HeroLayer;
    }

    private void LateUpdate()
    {
        LightProbes.GetInterpolatedProbe(hero.position + Vector3.up * 1.1f, null, out SphericalHarmonicsL2 light);
        light.Evaluate(Sides, found);
        float around = 0f;
        foreach (Color c in found) around += c.grayscale / found.Length;
        lamp.intensity = Mathf.Lerp(lamp.intensity, Mathf.Lerp(indoors, outdoors, Mathf.InverseLerp(0.12f, 0.45f, around)), 1f - Mathf.Exp(-3f * Time.deltaTime));
    }
}
