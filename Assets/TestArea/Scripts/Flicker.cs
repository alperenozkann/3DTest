using UnityEngine;

/// <summary>Fire and candle light: uneven brightness and a slightly wandering position.</summary>
public class Flicker : MonoBehaviour
{
    [SerializeField] private float amount = 0.28f;
    [SerializeField] private float speed = 3.4f;
    [SerializeField] private float wander = 0.025f;

    /// <summary>1 = the brightness set on the light.</summary>
    public float Strength { get; set; } = 1f;

    private Light source;
    private float level, seed;
    private Vector3 rest;

    private void Awake() { source = GetComponent<Light>(); level = source.intensity; rest = transform.localPosition; seed = transform.position.x * 7.3f + transform.position.z * 3.1f; }

    private void Update()
    {
        float t = Time.time * speed, n = Mathf.PerlinNoise(seed, t) * 0.65f + Mathf.PerlinNoise(seed + 9f, t * 2.7f) * 0.35f;
        source.intensity = level * Strength * (1f - amount + 2f * amount * n);
        transform.localPosition = rest + new Vector3(Mathf.PerlinNoise(t * 0.8f, seed) - 0.5f, Mathf.PerlinNoise(t, seed + 4f) - 0.5f, Mathf.PerlinNoise(seed + 2f, t * 0.9f) - 0.5f) * (2f * wander);
    }
}
