using UnityEngine;

namespace ChernobylVR.Environment
{
    /// <summary>
    /// Symuluje starą lampę jarzeniową pod sufitem (świetlówki z subtelnym drżeniem 50 Hz
    /// oraz opcjonalnym migotaniem zużytego zapłonnika).
    /// Synchronizuje jasność źródła światła i emisję świetlówek przez MaterialPropertyBlock.
    /// </summary>
    public class FluorescentLamp : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Referencje")]
        [SerializeField] private Light _lampLight;
        [SerializeField] private Renderer[] _tubeRenderers;

        [Header("Parametry bazowe")]
        [SerializeField] private float _baseIntensity = 20f;
        [SerializeField] private Color _emissionColor = new Color(0.82f, 1.0f, 0.90f, 1f);
        [SerializeField] private float _emissionStrength = 3.2f;

        [Header("Symulacja starej świetlówki")]
        [Tooltip("Delikatne drżenie 50 Hz widoczne nawet przy sprawnej lampie.")]
        [SerializeField] private float _subtleHumAmplitude = 0.025f;

        [Tooltip("Czy ta lampa ma zużyty zapłonnik i okresowo migocze.")]
        [SerializeField] private bool _enableFlicker = false;

        [Tooltip("Średnia liczba epizodów migotania na minutę.")]
        [SerializeField] private float _flickerEventsPerMinute = 5f;

        [Tooltip("Minimalny mnożnik jasności podczas migotania.")]
        [Range(0.05f, 0.95f)]
        [SerializeField] private float _minFlickerMultiplier = 0.2f;

        [Tooltip("Czas trwania pojedynczej serii migotania (sekundy).")]
        [SerializeField] private Vector2 _burstDurationRange = new Vector2(0.18f, 0.85f);

        private MaterialPropertyBlock _propBlock;
        private float _noiseSeed;
        private float _burstTimeRemaining;
        private float _nextBurstTimer;

        private void Awake()
        {
            EnsureReferences();
            _propBlock = new MaterialPropertyBlock();
            _noiseSeed = Random.Range(0f, 1000f);
            ScheduleNextBurst();
            ApplyOutput(1f);
        }

        private void OnValidate()
        {
            EnsureReferences();
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            ApplyOutput(1f);
        }

        private void Update()
        {
            float factor = 1f;

            // Delikatne drżenie sieciowe (lekko rozstrojona stara świetlówka)
            if (_subtleHumAmplitude > 0f)
            {
                float hum = Mathf.Sin(Time.time * 47f + _noiseSeed) * 0.5f
                          + (Mathf.PerlinNoise(_noiseSeed, Time.time * 14f) - 0.5f);
                factor += hum * _subtleHumAmplitude;
            }

            // Okresowe migotanie zużytego zapłonnika
            if (_enableFlicker)
            {
                if (_burstTimeRemaining > 0f)
                {
                    _burstTimeRemaining -= Time.deltaTime;
                    float n = Mathf.PerlinNoise(_noiseSeed + 31.7f, Time.time * 42f);
                    // Ostre przeskoki między zgaśnięciem a zapłonem
                    float burst = n < 0.42f
                        ? _minFlickerMultiplier
                        : Mathf.Lerp(_minFlickerMultiplier, 1.05f, (n - 0.42f) / 0.58f);
                    factor *= burst;
                }
                else
                {
                    _nextBurstTimer -= Time.deltaTime;
                    if (_nextBurstTimer <= 0f)
                    {
                        _burstTimeRemaining = Random.Range(_burstDurationRange.x, _burstDurationRange.y);
                        ScheduleNextBurst();
                    }
                }
            }

            ApplyOutput(Mathf.Clamp(factor, 0f, 1.15f));
        }

        /// <summary>
        /// Wyzwala krótkie mignięcie lampy (np. przy skoku napięcia / zdarzeniu losowym).
        /// </summary>
        public void TriggerPowerDip(float duration = 0.4f)
        {
            _burstTimeRemaining = Mathf.Max(_burstTimeRemaining, duration);
        }

        private void ScheduleNextBurst()
        {
            float meanInterval = _flickerEventsPerMinute > 0.01f ? 60f / _flickerEventsPerMinute : 60f;
            _nextBurstTimer = Random.Range(meanInterval * 0.4f, meanInterval * 1.6f);
        }

        private void EnsureReferences()
        {
            if (_lampLight == null)
            {
                _lampLight = GetComponentInChildren<Light>(true);
            }

            if (_tubeRenderers == null || _tubeRenderers.Length == 0)
            {
                var all = GetComponentsInChildren<MeshRenderer>(true);
                var tubes = new System.Collections.Generic.List<Renderer>();
                foreach (var r in all)
                {
                    if (r.gameObject.name.StartsWith("Swietlowka"))
                    {
                        tubes.Add(r);
                    }
                }
                _tubeRenderers = tubes.ToArray();
            }
        }

        private void ApplyOutput(float multiplier)
        {
            if (_lampLight != null)
            {
                _lampLight.intensity = _baseIntensity * multiplier;
            }

            if (_tubeRenderers != null && _propBlock != null)
            {
                Color hdrEmission = _emissionColor * (_emissionStrength * multiplier);
                for (int i = 0; i < _tubeRenderers.Length; i++)
                {
                    var r = _tubeRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_propBlock);
                    _propBlock.SetColor(EmissionColorId, hdrEmission);
                    r.SetPropertyBlock(_propBlock);
                }
            }
        }
    }
}
