using UnityEngine;

namespace ChernobylVR.Instruments
{
    /// <summary>
    /// Kontroler analogowego wskaźnika radzieckiego pulpitu (np. manometru pary, ciśnienia chłodziwa, temperatury).
    /// Obsługuje:
    /// - Płynny ruch fizycznej wskazówki (Needle) z bezwładnością
    /// - Kalibrację kątów min/max pod skalę tarczy (0 - 160 kgf/cm²)
    /// - Realistyczne drżenie igły (Perlin Noise) nasilające się w strefie ostrzegawczej (żółta/czerwona)
    /// - Mechanikę zacinania się igły i jej odwieszania po uderzeniu w szybkę (Tap to Unstick)
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    public class AnalogGaugeController : MonoBehaviour
    {
        [Header("Hierarchia Obiektów")]
        [Tooltip("Transform wskazówki (Gauge_Needle)")]
        [SerializeField] private Transform needleTransform;

        [Header("Oś Obrotu Wskazówki")]
        [Tooltip("Lokalna oś obrotu wskazówki w Unity (domyślnie Z - obrót na tarczy)")]
        [SerializeField] private Vector3 rotationAxis = Vector3.forward;

        [Header("Kalibracja Wartości")]
        [Tooltip("Minimalna wartość na tarczy (np. 0 kgf/cm²)")]
        [SerializeField] private float minValue = 0f;

        [Tooltip("Maksymalna wartość na tarczy (np. 160 kgf/cm²)")]
        [SerializeField] private float maxValue = 160f;

        [Header("Kalibracja Kątów Wskazówki (Stopnie)")]
        [Tooltip("Kąt wskazówki dla wartości minimalnej (0)")]
        [SerializeField] private float minAngle = -135f;

        [Tooltip("Kąt wskazówki dla wartości maksymalnej (160)")]
        [SerializeField] private float maxAngle = 135f;

        [Header("Wygładzanie Ruchu (Inercja)")]
        [Tooltip("Szybkość dążenia wskazówki do zadanej wartości")]
        [Range(1f, 30f)]
        [SerializeField] private float needleDamping = 8.5f;

        [Header("Drżenie / Szum (Perlin Noise Jitter)")]
        [Tooltip("Czy wskazówka ma naturalnie drżeć pod wpływem ciśnienia/wibracji reaktora?")]
        [SerializeField] private bool enableJitter = true;

        [Tooltip("Próg wartości, od którego drżenie gwałtownie wzrasta (np. żółte pole 100 kgf/cm²)")]
        [SerializeField] private float warningThreshold = 100f;

        [Tooltip("Podstawowa amplituda drżenia (w stopniach)")]
        [SerializeField] private float baseJitterAmplitude = 0.4f;

        [Tooltip("Maksymalna amplituda drżenia przy stanie krytycznym")]
        [SerializeField] private float criticalJitterAmplitude = 3.2f;

        [Tooltip("Częstotliwość drżenia")]
        [SerializeField] private float jitterFrequency = 22f;

        [Header("Mechanika Zacinania (Soviet Quirks)")]
        [Tooltip("Czy wskaźnik może losowo zaciąć się i wymagać puknięcia w obudowę?")]
        [SerializeField] private bool canGetStuck = true;

        [Tooltip("Szansa (0-1) na zacięcie, gdy wartość gwałtownie rośnie")]
        [Range(0f, 0.05f)]
        [SerializeField] private float stickProbability = 0.005f;

        [Tooltip("Dźwięk uderzenia w obudowę/szkło (opcjonalny)")]
        [SerializeField] private AudioSource tapAudioSource;
        [SerializeField] private AudioClip glassTapSound;

        [Header("Aktualny Stan (Podgląd w Inspektorze)")]
        [SerializeField] private float targetValue = 0f;
        [SerializeField] private float displayedValue = 0f;
        [SerializeField] private bool isStuck = false;

        private float currentStuckValue = 0f;
        private Quaternion initialNeedleLocalRotation;

        public float CurrentValue => displayedValue;
        public float TargetValue => targetValue;
        public bool IsStuck => isStuck;

        private void Awake()
        {
            if (needleTransform == null)
            {
                // Automatyczne wyszukiwanie obiektu wskazówki w hierarchii potomnej
                Transform found = transform.Find("Gauge_Needle");
                if (found != null)
                {
                    needleTransform = found;
                }
                else
                {
                    Debug.LogWarning($"[AnalogGaugeController] Nie przypisano 'needleTransform' w {gameObject.name}. Szukam obiektu zawierającego 'Needle'...", this);
                    foreach (Transform child in GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name.ToLower().Contains("needle"))
                        {
                            needleTransform = child;
                            break;
                        }
                    }
                }
            }

            if (needleTransform != null)
            {
                initialNeedleLocalRotation = needleTransform.localRotation;
            }
        }

        private void Start()
        {
            displayedValue = targetValue;
            UpdateNeedleRotation(displayedValue, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Sprawdzanie losowego zacięcia
            if (canGetStuck && !isStuck && Mathf.Abs(targetValue - displayedValue) > 10f)
            {
                if (Random.value < stickProbability * dt * 60f)
                {
                    isStuck = true;
                    currentStuckValue = displayedValue;
                }
            }

            // Dążenie do wartości zadanej
            float effectiveTarget = isStuck ? currentStuckValue : targetValue;
            displayedValue = Mathf.Lerp(displayedValue, effectiveTarget, dt * needleDamping);

            // Obliczanie drżenia (Jitter)
            float jitterAngle = 0f;
            if (enableJitter)
            {
                float normalizedValue = Mathf.InverseLerp(minValue, maxValue, displayedValue);
                float warningFactor = Mathf.InverseLerp(warningThreshold, maxValue, displayedValue);
                float amplitude = Mathf.Lerp(baseJitterAmplitude, criticalJitterAmplitude, warningFactor * warningFactor);

                float noise = (Mathf.PerlinNoise(Time.time * jitterFrequency, 0.37f) - 0.5f) * 2f;
                jitterAngle = noise * amplitude;
            }

            UpdateNeedleRotation(displayedValue, jitterAngle);
        }

        /// <summary>
        /// Ustawia docelową wartość manometru (wywoływane np. z ReactorCoreSimulation).
        /// </summary>
        /// <param name="newValue">Wartość fizyczna (np. ciśnienie w kgf/cm² lub MPa)</param>
        public void SetValue(float newValue)
        {
            targetValue = Mathf.Clamp(newValue, minValue, maxValue);
        }

        /// <summary>
        /// Uderzenie w szybkę manometru (Tap to Unstick).
        /// Odwiesza zaciętą wskazówkę i powoduje impuls drżenia.
        /// </summary>
        public void TapGlass()
        {
            if (tapAudioSource != null && glassTapSound != null)
            {
                tapAudioSource.PlayOneShot(glassTapSound);
            }

            if (isStuck)
            {
                isStuck = false;
            }

            // Impuls wstrząsu wskazówki po uderzeniu
            displayedValue += (Random.value - 0.5f) * 6f;
            displayedValue = Mathf.Clamp(displayedValue, minValue, maxValue);
        }

        private void UpdateNeedleRotation(float value, float jitter)
        {
            if (needleTransform == null) return;

            float t = Mathf.InverseLerp(minValue, maxValue, value);
            float targetAngle = Mathf.Lerp(minAngle, maxAngle, t) + jitter;

            // Zastosowanie obrotu wokół wybranej osi lokalnej
            needleTransform.localRotation = initialNeedleLocalRotation * Quaternion.AngleAxis(targetAngle, rotationAxis);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (needleTransform != null && !Application.isPlaying)
            {
                UpdateNeedleRotation(targetValue, 0f);
            }
        }
#endif
    }
}
