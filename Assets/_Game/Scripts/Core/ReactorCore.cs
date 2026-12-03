using System;
using UnityEngine;

namespace ChernobylVR.Core
{
    /// <summary>
    /// Główny silnik symulacji reaktora. Jeden egzemplarz na scenie (Singleton).
    /// </summary>
    public class ReactorCore : MonoBehaviour
    {
        public static ReactorCore Instance { get; private set; }

        [Header("Konfiguracja")]
        [SerializeField] private ReactorParameters _params;

        [Header("Tryb natychmiastowego startu (do testów)")]
        [SerializeField] private bool _autoStartOnAwake = true;

        // --- Mnożniki sterowane przez gracza ---
        private float _controlRodInsertion = 0.5f;  // 0 = wyciągnięte (max moc), 1 = wbite (stop)
        private float _coolantFlow         = 1f;     // 0 = brak, 1 = pełny
        private bool  _isRunning           = false;

        // --- Eventy ---
        public static event Action<float> OnCoreTempChanged;       // 0-1 (normalized)
        public static event Action<float> OnPowerChanged;          // 0-1 (normalized)
        public static event Action<float> OnCoolantPressureChanged;// 0-1 (normalized)
        public static event Action<bool>  OnCoreTempWarning;
        public static event Action<bool>  OnPowerWarning;
        public static event Action<bool>  OnPressureWarning;
        public static event Action        OnMeltdown;

        public float CoreTemp        => _params != null ? _params.coreTemp : 0f;
        public float Power           => _params != null ? _params.power : 0f;
        public float CoolantPressure => _params != null ? _params.coolantPressure : 0f;
        public ReactorParameters Parameters => _params;
        public bool IsRunning => _isRunning;

        void Awake()
        {
            Instance = this;

            // Zabezpieczenie: jeśli w Inspectorze nie podpięto assetu, stwórz domyślny w pamięci
            if (_params == null)
            {
                Debug.LogWarning("[ReactorCore] Nie przypisano ReactorParameters w Inspectorze. Tworzę tymczasowe domyślne parametry.");
                _params = ScriptableObject.CreateInstance<ReactorParameters>();
            }

            _params.ResetToStart();

            if (_autoStartOnAwake)
            {
                StartReactor();
            }
        }

        void Start()
        {
            // Natychmiastowe wysłanie pozycji startowych do zegarów/UI
            BroadcastValues();
        }

        void Update()
        {
            if (!_isRunning || _params == null) return;

            SimulateStep(Time.deltaTime);
            CheckWarnings();
            CheckCritical();
            BroadcastValues();
        }

        private void SimulateStep(float dt)
        {
            // Moc reaktora zależy od prętów
            float targetPower = Mathf.Lerp(_params.powerMax, 0f, _controlRodInsertion);
            _params.power = Mathf.MoveTowards(_params.power, targetPower, _params.powerChangeRate * dt);

            // Nagrzewanie rdzenia
            float normalizedPower = _params.power / _params.powerMax;
            float heatRate = normalizedPower * _params.heatRateMultiplier;
            float coolRate = _coolantFlow * _params.activeCoolantPumps * _params.coolRatePerPump;

            _params.coreTemp += (heatRate - coolRate) * dt;
            _params.coreTemp  = Mathf.Clamp(_params.coreTemp, 20f, _params.coreTempMax);

            // Ciśnienie
            if (_params.coreTemp > _params.coreTempSafeMax)
            {
                float overheatFactor = (_params.coreTemp - _params.coreTempSafeMax)
                                       / (_params.coreTempMax - _params.coreTempSafeMax);
                _params.coolantPressure += overheatFactor * 5f * dt;
            }
            else
            {
                _params.coolantPressure = Mathf.MoveTowards(
                    _params.coolantPressure, _params.coolantPressureStart, 2f * dt);
            }

            _params.coolantPressure = Mathf.Clamp(_params.coolantPressure, 0f, _params.coolantPressureMax);
        }

        private void CheckWarnings()
        {
            OnCoreTempWarning?.Invoke(
                _params.coreTemp > _params.coreTempSafeMax ||
                _params.coreTemp < _params.coreTempSafeMin);

            OnPowerWarning?.Invoke(
                _params.power > _params.powerSafeMax ||
                _params.power < _params.powerSafeMin);

            OnPressureWarning?.Invoke(
                _params.coolantPressure > _params.coolantPressureSafe);
        }

        private void CheckCritical()
        {
            if (_params.coreTemp >= _params.coreTempMax ||
                _params.coolantPressure >= _params.coolantPressureMax)
            {
                _isRunning = false;
                OnMeltdown?.Invoke();
                Debug.LogError($"[ReactorCore] !!! MELTDOWN / EKSPLOZJA RDZENIA !!! Temp: {_params.coreTemp:F0}°C");
            }
        }

        private void BroadcastValues()
        {
            OnCoreTempChanged?.Invoke(_params.coreTemp / _params.coreTempMax);
            OnPowerChanged?.Invoke(_params.power / _params.powerMax);
            OnCoolantPressureChanged?.Invoke(_params.coolantPressure / _params.coolantPressureMax);
        }

        public void SetControlRodInsertion(float value01)
        {
            _controlRodInsertion = Mathf.Clamp01(value01);
            Debug.Log($"[ReactorCore] Pręty kontrolne przestawione na: {(_controlRodInsertion * 100f):F0}%");
        }

        public void SetCoolantFlow(float value01)
        {
            _coolantFlow = Mathf.Clamp01(value01);
            _params.coolantFlowRate = _coolantFlow;
            Debug.Log($"[ReactorCore] Przepływ chłodziwa: {(_coolantFlow * 100f):F0}%");
        }

        public void SetActivePumps(int count)
        {
            _params.activeCoolantPumps = Mathf.Clamp(count, 0, 4);
        }

        public void TogglePump(bool isOn)
        {
            int delta = isOn ? 1 : -1;
            SetActivePumps(_params.activeCoolantPumps + delta);
        }

        /// <summary>
        /// Awaryjny upust pary — natychmiast obniża ciśnienie chłodziwa o podaną wartość (MPa).
        /// </summary>
        public void ReleasePressure(float amount)
        {
            if (!_isRunning || _params == null || amount <= 0f) return;
            _params.coolantPressure = Mathf.Max(0f, _params.coolantPressure - amount);
            BroadcastValues();
            Debug.Log($"[ReactorCore] Upust pary! Ciśnienie spadło o {amount:F1} MPa (aktualnie: {_params.coolantPressure:F1} MPa).");
        }

        public void StartReactor()
        {
            _isRunning = true;
            Debug.Log("[ReactorCore] Reaktor URUCHOMIONY — symulacja aktywna.");
        }

        public void StopReactor()
        {
            _isRunning = false;
            _controlRodInsertion = 1f; // Pręty wbite na 100%
            _params.power = 0f;        // Natychmiastowe wygaszenie reakcji
            BroadcastValues();
            Debug.Log("[ReactorCore] Reaktor ZATRZYMANY (Awaryjny SCRAM / AZ-5).");
        }

        public void RestartReactor()
        {
            if (_params != null)
                _params.ResetToStart();
            _controlRodInsertion = 0.5f;
            _coolantFlow = 1f;
            _isRunning = true;
            BroadcastValues();
            Debug.Log("[ReactorCore] Reaktor ZRESETOWANY — symulacja aktywna.");
        }
    }
}
