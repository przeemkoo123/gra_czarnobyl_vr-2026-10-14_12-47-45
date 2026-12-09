using UnityEngine;

namespace ChernobylVR.Environment
{
    /// <summary>
    /// Simulates a realistic fluorescent tube flicker on a lamp's emissive tubes
    /// and an accompanying realtime fill light without modifying shared materials.
    /// </summary>
    public class FluorescentLampFlicker : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Renderer[] tubeRenderers;
        [SerializeField] private Light realtimeFillLight;

        [Header("Base Values")]
        [SerializeField] private Color baseEmissionColor = new Color(2.624f, 3.2f, 2.88f, 3.2f);
        [SerializeField] private float baseLightIntensity = 14f;

        [Header("Flicker Tuning")]
        [SerializeField, Range(0f, 0.25f)] private float subtleHumAmplitude = 0.08f;
        [SerializeField] private float minIntervalSeconds = 1.2f;
        [SerializeField] private float maxIntervalSeconds = 4.5f;
        [SerializeField] private float minDipDuration = 0.15f;
        [SerializeField] private float maxDipDuration = 0.45f;
        [SerializeField, Range(0.05f, 0.9f)] private float minDipMultiplier = 0.12f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _propBlock;
        private float _noiseSeed;
        private float _nextDipTime;
        private float _dipEndTime;
        private float _currentDipMin;

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
            _noiseSeed = Random.Range(0f, 1000f);
            // Trigger an initial flicker shortly after Play starts so it's immediately noticeable
            _nextDipTime = Time.time + Random.Range(0.4f, 2.0f);
            _dipEndTime = _nextDipTime + Random.Range(minDipDuration, maxDipDuration);
            _currentDipMin = minDipMultiplier;

            if (tubeRenderers == null || tubeRenderers.Length == 0)
            {
                tubeRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (realtimeFillLight != null)
            {
                baseLightIntensity = realtimeFillLight.intensity;
            }
        }

        private void Update()
        {
            float now = Time.time;

            // Subtle continuous Perlin hum
            float hum = (Mathf.PerlinNoise(_noiseSeed, now * 22f) - 0.5f) * 2f * subtleHumAmplitude;
            float factor = 1f + hum;

            // Periodic fluorescent stutter/dip
            if (now >= _nextDipTime && now < _dipEndTime)
            {
                float rapidPulse = Mathf.PerlinNoise(_noiseSeed + 71.3f, now * 55f);
                // Sharpen pulse so tubes clearly flash between dim and bright
                float sharp = Mathf.SmoothStep(0.15f, 0.85f, rapidPulse);
                factor = Mathf.Lerp(_currentDipMin, 0.95f, sharp);
            }
            else if (now >= _dipEndTime)
            {
                ScheduleNextDip(now);
            }

            factor = Mathf.Clamp(factor, 0.08f, 1.1f);

            if (realtimeFillLight != null)
            {
                realtimeFillLight.intensity = baseLightIntensity * factor;
            }

            if (tubeRenderers != null)
            {
                Color emissive = baseEmissionColor * factor;
                for (int i = 0; i < tubeRenderers.Length; i++)
                {
                    Renderer r = tubeRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_propBlock);
                    _propBlock.SetColor(EmissionColorId, emissive);
                    r.SetPropertyBlock(_propBlock);
                }
            }
        }

        private void ScheduleNextDip(float fromTime)
        {
            float wait = Random.Range(minIntervalSeconds, maxIntervalSeconds);
            float duration = Random.Range(minDipDuration, maxDipDuration);
            _nextDipTime = fromTime + wait;
            _dipEndTime = _nextDipTime + duration;
            _currentDipMin = Random.Range(minDipMultiplier, 0.45f);
        }
    }
}
