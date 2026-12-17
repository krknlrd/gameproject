using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Firstgame.Level
{
    /// <summary>Makes a 2D light flicker like a fire (smooth noise on intensity and radius).</summary>
    [RequireComponent(typeof(Light2D))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField] float intensityVariation = 0.25f;
        [SerializeField] float radiusVariation = 0.08f;
        [SerializeField] float speed = 6f;

        Light2D light2D;
        float baseIntensity;
        float baseRadius;
        float seed;

        void Awake()
        {
            light2D = GetComponent<Light2D>();
            baseIntensity = light2D.intensity;
            baseRadius = light2D.pointLightOuterRadius;
            seed = Random.Range(0f, 100f);
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;
            light2D.intensity = baseIntensity * (1f + n * intensityVariation);
            light2D.pointLightOuterRadius = baseRadius * (1f + n * radiusVariation);
        }
    }
}
