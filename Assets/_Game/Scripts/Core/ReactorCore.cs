using System;
using UnityEngine;

namespace ChernobylVR.Core
{
    /// <summary>
    /// Główny silnik symulacji reaktora. Jeden egzemplarz na scenie (Singleton).
    /// Stanowi jedyne źródło prawdy o temperaturze, mocy, ciśnieniu, pompach i niestabilności.
    /// </summary>
    public class ReactorCore : MonoBehaviour
    {
        public static ReactorCore Instance { get; private set; }

        [Header("Konfiguracja")]
        [SerializeField] private ReactorParameters _params;

        [Header("Tryb natychmiastowego startu")]
        [SerializeField] private bool _autoStartOnAwake = true;

        // --- Mnożniki i stan sterowania gracza ---
        private float _controlRodInsertion = 0.625f; // 0 = wyciągnięte (max moc), 1 = wbite (stop) -> 0.625 = 1200 MW
        private float _coolantFlow = 0f;             // 0 = zawór zamknięty, 1 = pełny przepływ
        private bool _isRunning = false;

        // --- Stan 2 pomp chłodzących ---
        private readonly bool[] _pumpSwitchOn = new bool[2] { true, false };
        private readonly bool[] _pumpTripped = new bool[2] { false, false };

        // --- Zaburzenia i tryb bezpiecznego rozruchu ---
        private bool _hazardChecksEnabled = false;
        private float _powerDriftOffset = 0f;
        private float _powerDriftMWPerSec = 0f;
        private float _extraHeatPerSec = 0f;
        private float _extraPressurePerSec = 0f;

        // --- Niestabilność i diagnostyka ---
        private float _instability = 0f;
        private float _lastInstabilityRate = 0f;
        private string _lastMeltdownCause = string.Empty;

        // --- Statystyki rundy ---
        public float PeakTemp { get; private set; }
        public float PeakPressure { get; private set; }
        public float PeakPower { get; private set; }
        public int SteamVentsUsed { get; private set; }
        public int PumpRestartsCount { get; private set; }

        // --- Eventy ---
        public static event Action<float> OnCoreTempChanged;       // 0-1 (normalized)
        public static event Action<float> OnPowerChanged;          // 0-1 (normalized)
        public static event Action<float> OnCoolantPressureChanged;// 0-1 (normalized)
        public static event Action<float> OnInstabilityChanged;    // 0-1
        public static event Action<bool> OnCoreTempWarning;
        public static event Action<bool> OnPowerWarning;
        public static event Action<bool> OnPressureWarning;
        public static event Action<int, bool, bool> OnPumpStateChanged; // index, isOn, isTripped
        public static event Action OnSteamVented;
        public static event Action OnMeltdown;
        public static event Action<string> OnMeltdownWithCause;

        public float CoreTemp => _params != null ? _params.coreTemp : 0f;
        public float Power => _params != null ? _params.power : 0f;
        public float CoolantPressure => _params != null ? _params.coolantPressure : 0f;
        public float CoolantFlow => _coolantFlow;
        public float ControlRodInsertion => _controlRodInsertion;
        public float Instability => _instability;
        public float CurrentInstabilityRate => _lastInstabilityRate;
        public float EstimatedSecondsToMeltdown => _lastInstabilityRate > 0.001f ? Mathf.Max(0f, (1f - _instability) / _lastInstabilityRate) : -1f;
        public ReactorParameters Parameters => _params;
        public bool IsRunning => _isRunning;
        public bool IsHazardChecksEnabled => _hazardChecksEnabled;
        public string LastMeltdownCause => _lastMeltdownCause;

        public int ActiveWorkingPumpCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _pumpSwitchOn.Length; i++)
                {
                    if (_pumpSwitchOn[i] && !_pumpTripped[i]) count++;
                }
                return count;
            }
        }

        public bool IsTempOutOfNorm => _params != null &&
            (_params.coreTemp > _params.coreTempSafeMax || _params.coreTemp < _params.coreTempSafeMin);

        public bool IsPowerOutOfNorm => _params != null &&
            (_params.power > _params.powerSafeMax || _params.power < _params.powerSafeMin);

        public bool IsPressureOutOfNorm => _params != null &&
            (_params.coolantPressure > _params.coolantPressureSafe || _params.coolantPressure < _params.coolantPressureSafeMin);

        public int OutOfNormCount =>
            (IsTempOutOfNorm ? 1 : 0) +
            (IsPowerOutOfNorm ? 1 : 0) +
            (IsPressureOutOfNorm ? 1 : 0);

        void Awake()
        {
            Instance = this;

            if (_params == null)
            {
                Debug.LogWarning("[ReactorCore] Nie przypisano ReactorParameters w Inspectorze. Tworzę tymczasowe domyślne parametry.");
                _params = ScriptableObject.CreateInstance<ReactorParameters>();
            }

            ResetInternalState();

            if (_autoStartOnAwake)
            {
                StartReactor();
            }
        }

        void Start()
        {
            BroadcastValues();
            BroadcastAllPumpStates();
        }

        void Update()
        {
            if (!_isRunning || _params == null) return;

            SimulateStep(Time.deltaTime);
            CheckWarnings();
            CheckCritical();
            BroadcastValues();
        }

        private void ResetInternalState()
        {
            _params.ResetToStart();
            _controlRodInsertion = Mathf.Clamp01(1f - (_params.powerStart / Mathf.Max(1f, _params.powerMax)));
            _coolantFlow = _params.coolantFlowRate;
            _pumpSwitchOn[0] = true;
            _pumpSwitchOn[1] = false;
            _pumpTripped[0] = false;
            _pumpTripped[1] = false;
            _params.activeCoolantPumps = ActiveWorkingPumpCount;

            _hazardChecksEnabled = false;
            _powerDriftOffset = 0f;
            _powerDriftMWPerSec = 0f;
            _extraHeatPerSec = 0f;
            _extraPressurePerSec = 0f;
            _instability = 0f;
            _lastMeltdownCause = string.Empty;

            PeakTemp = _params.coreTemp;
            PeakPressure = _params.coolantPressure;
            PeakPower = _params.power;
            SteamVentsUsed = 0;
            PumpRestartsCount = 0;
        }

        private void SimulateStep(float dt)
        {
            // 1. Moc reaktora: bazowo zależy od prętów + aktywny dryf zaburzeń
            if (Mathf.Abs(_powerDriftMWPerSec) > 0.01f)
            {
                _powerDriftOffset = Mathf.Clamp(_powerDriftOffset + _powerDriftMWPerSec * dt, -1400f, 1400f);
            }
            else
            {
                _powerDriftOffset = Mathf.MoveTowards(_powerDriftOffset, 0f, 180f * dt);
            }

            float rodTargetPower = Mathf.Lerp(_params.powerMax, 0f, _controlRodInsertion);
            float targetPower = Mathf.Clamp(rodTargetPower + _powerDriftOffset, 0f, _params.powerMax);
            _params.power = Mathf.MoveTowards(_params.power, targetPower, _params.powerChangeRate * dt);

            // Podczas Kroku 1 (rozruch) trzymamy temperaturę i ciśnienie łagodnie w strefie startowej
            if (!_hazardChecksEnabled)
            {
                float warmTargetTemp = Mathf.Lerp(_params.coreTempStart, 320f, Mathf.InverseLerp(0f, 2000f, _params.power));
                if (ActiveWorkingPumpCount >= 2 && _coolantFlow >= 0.45f)
                {
                    warmTargetTemp = Mathf.Max(260f, warmTargetTemp - 25f);
                }

                _params.coreTemp = Mathf.MoveTowards(_params.coreTemp, warmTargetTemp, 22f * dt);
                _params.coolantPressure = Mathf.MoveTowards(_params.coolantPressure, _params.coolantPressureStart, 1.5f * dt);
                _instability = Mathf.MoveTowards(_instability, 0f, 0.25f * dt);
                RecordPeaks();
                return;
            }

            // 2. Nagrzewanie i chłodzenie rdzenia
            float normalizedPower = _params.power / Mathf.Max(1f, _params.powerMax);
            float heatRate = normalizedPower * _params.heatRateMultiplier + _extraHeatPerSec;

            if (_params.power > _params.powerSafeMax)
            {
                float overFrac = (_params.power - _params.powerSafeMax) / Mathf.Max(1f, _params.powerMax - _params.powerSafeMax);
                heatRate += 14f * (0.5f + overFrac);
            }
            else if (_params.power < _params.powerSafeMin)
            {
                // Niestabilność ksenonowa przy za niskiej mocy
                float underFrac = (_params.powerSafeMin - _params.power) / Mathf.Max(1f, _params.powerSafeMin);
                heatRate += 8f * (0.4f + underFrac);
            }

            int workingPumps = ActiveWorkingPumpCount;
            _params.activeCoolantPumps = workingPumps;

            float flowEffectiveness = Mathf.Lerp(0.15f, 1.0f, _coolantFlow);
            // Chłodzenie słabnie poniżej 260°C (woda obiegowa w reaktorze sama ma ok. 220-260°C)
            float thermalHead = Mathf.Clamp(Mathf.InverseLerp(190f, 275f, _params.coreTemp), 0.15f, 1f);
            float coolRate = workingPumps * _params.coolRatePerPump * flowEffectiveness * thermalHead;

            _params.coreTemp += (heatRate - coolRate) * dt;
            _params.coreTemp = Mathf.Clamp(_params.coreTemp, 210f, _params.coreTempMax);

            // 3. Ciśnienie chłodziwa (kompromis: za duży przepływ podnosi ciśnienie!)
            float pressureDelta = _extraPressurePerSec;

            if (_params.coreTemp > _params.coreTempSafeMax)
            {
                float overheatFactor = (_params.coreTemp - _params.coreTempSafeMax)
                                       / Mathf.Max(1f, _params.coreTempMax - _params.coreTempSafeMax);
                pressureDelta += (0.8f + overheatFactor * 2.8f);
            }

            if (_coolantFlow > _params.intenseCoolingThreshold && workingPumps > 0)
            {
                float intenseFactor = (_coolantFlow - _params.intenseCoolingThreshold)
                                      / Mathf.Max(0.01f, 1f - _params.intenseCoolingThreshold);
                pressureDelta += intenseFactor * _params.intenseCoolingPressureRate;
            }

            if (Mathf.Abs(pressureDelta) > 0.001f)
            {
                _params.coolantPressure += pressureDelta * dt;
            }
            else
            {
                _params.coolantPressure = Mathf.MoveTowards(
                    _params.coolantPressure, _params.coolantPressureStart, 1.0f * dt);
            }

            _params.coolantPressure = Mathf.Clamp(_params.coolantPressure, 0.5f, _params.coolantPressureMax);

            // 4. Niestabilność rdzenia (przekroczenie norm na dłuższy czas prowadzi do wybuchu — gracz ma zawsze kilkanaście sekund na reakcję)
            int outCount = OutOfNormCount;
            if (outCount > 0)
            {
                float rate = outCount * _params.instabilityRisePerParam;
                if (_params.coreTemp >= _params.coreTempMax || _params.coolantPressure >= _params.coolantPressureMax)
                {
                    rate = Mathf.Max(rate, 0.11f);
                }
                // Limit maksymalnego tempa: nawet przy kilku błędach naraz gracz ma kilkanaście sekund na ratunek
                rate = Mathf.Min(rate, 0.085f);
                _lastInstabilityRate = rate;
                _instability = Mathf.Clamp01(_instability + rate * dt);
            }
            else
            {
                _lastInstabilityRate = 0f;
                _instability = Mathf.Clamp01(_instability - _params.instabilityDecayRate * dt);
            }

            RecordPeaks();
        }

        private void RecordPeaks()
        {
            if (_params.coreTemp > PeakTemp) PeakTemp = _params.coreTemp;
            if (_params.coolantPressure > PeakPressure) PeakPressure = _params.coolantPressure;
            if (_params.power > PeakPower) PeakPower = _params.power;
        }

        private void CheckWarnings()
        {
            OnCoreTempWarning?.Invoke(IsTempOutOfNorm);
            OnPowerWarning?.Invoke(IsPowerOutOfNorm);
            OnPressureWarning?.Invoke(IsPressureOutOfNorm);
        }

        private void CheckCritical()
        {
            if (!_hazardChecksEnabled) return;

            bool tempCrit = _params.coreTemp >= _params.coreTempMax;
            bool pressCrit = _params.coolantPressure >= _params.coolantPressureMax;
            bool instabCrit = _instability >= 1f;

            if (instabCrit)
            {
                _lastMeltdownCause = BuildMeltdownCause(tempCrit, pressCrit);
                _isRunning = false;
                OnMeltdown?.Invoke();
                OnMeltdownWithCause?.Invoke(_lastMeltdownCause);
                Debug.LogError($"[ReactorCore] !!! MELTDOWN / EKSPLOZJA RDZENIA !!! Przyczyna: {_lastMeltdownCause}");
            }
        }

        private string BuildMeltdownCause(bool tempCrit, bool pressCrit)
        {
            if (tempCrit)
                return $"Przekroczono temperaturę krytyczną rdzenia ({_params.coreTemp:F0}°C / {_params.coreTempMax:F0}°C)! Stopienie kanałów paliwowych.";
            if (pressCrit)
                return $"Ciśnienie pary rozsadziło obieg pierwotny ({_params.coolantPressure:F1} MPa / {_params.coolantPressureMax:F1} MPa)!";

            if (IsTempOutOfNorm && IsPressureOutOfNorm)
                return $"Zbyt długie przeciążenie temperatury ({_params.coreTemp:F0}°C) i ciśnienia ({_params.coolantPressure:F1} MPa) wywołało eksplozję parową!";
            if (IsTempOutOfNorm)
                return _params.coreTemp > _params.coreTempSafeMax
                    ? $"Rdzeń przegrzewał się zbyt długo ({_params.coreTemp:F0}°C > {_params.coreTempSafeMax:F0}°C) — brak wystarczającego chłodzenia!"
                    : $"Zbyt niskie wychłodzenie rdzenia ({_params.coreTemp:F0}°C) doprowadziło do szoku termicznego!";
            if (IsPressureOutOfNorm)
                return $"Zbyt długo utrzymywane nadciśnienie ({_params.coolantPressure:F1} MPa) rozerwało pokrywy reaktora!";
            if (IsPowerOutOfNorm)
                return _params.power > _params.powerSafeMax
                    ? $"Nieopanowany skok mocy ({_params.power:F0} MW) doprowadził do wybuchu reaktywności!"
                    : $"Praca poniżej bezpiecznej mocy ({_params.power:F0} MW) wywołała niestabilność ksenonową i skok mocy!";

            return "Niestabilność parametrów reaktora przekroczyła limit bezpieczeństwa!";
        }

        private void BroadcastValues()
        {
            if (_params == null) return;
            OnCoreTempChanged?.Invoke(_params.coreTemp / Mathf.Max(1f, _params.coreTempMax));
            OnPowerChanged?.Invoke(_params.power / Mathf.Max(1f, _params.powerMax));
            OnCoolantPressureChanged?.Invoke(_params.coolantPressure / Mathf.Max(1f, _params.coolantPressureMax));
            OnInstabilityChanged?.Invoke(_instability);
        }

        private void BroadcastAllPumpStates()
        {
            for (int i = 0; i < _pumpSwitchOn.Length; i++)
            {
                OnPumpStateChanged?.Invoke(i, _pumpSwitchOn[i], _pumpTripped[i]);
            }
        }

        // --- Publiczne API sterowania ---

        public void SetControlRodInsertion(float value01)
        {
            _controlRodInsertion = Mathf.Clamp01(value01);
        }

        public void SetCoolantFlow(float value01)
        {
            _coolantFlow = Mathf.Clamp01(value01);
            if (_params != null) _params.coolantFlowRate = _coolantFlow;
        }

        public void SetPumpState(int pumpIndex, bool isOn)
        {
            if (pumpIndex < 0 || pumpIndex >= _pumpSwitchOn.Length) return;

            bool prevOn = _pumpSwitchOn[pumpIndex];
            _pumpSwitchOn[pumpIndex] = isOn;

            // Restart awaryjnej pompy: wyłączenie i ponowne włączenie usuwa usterkę
            if (_pumpTripped[pumpIndex] && !prevOn && isOn)
            {
                _pumpTripped[pumpIndex] = false;
                PumpRestartsCount++;
                Debug.Log($"[ReactorCore] Pompa {pumpIndex + 1} została zrestartowana i przywrócona do pracy!");
            }

            if (_params != null) _params.activeCoolantPumps = ActiveWorkingPumpCount;
            OnPumpStateChanged?.Invoke(pumpIndex, _pumpSwitchOn[pumpIndex], _pumpTripped[pumpIndex]);
        }

        public bool IsPumpSwitchOn(int pumpIndex)
        {
            if (pumpIndex < 0 || pumpIndex >= _pumpSwitchOn.Length) return false;
            return _pumpSwitchOn[pumpIndex];
        }

        public bool IsPumpTripped(int pumpIndex)
        {
            if (pumpIndex < 0 || pumpIndex >= _pumpTripped.Length) return false;
            return _pumpTripped[pumpIndex];
        }

        public void TripPump(int pumpIndex)
        {
            if (pumpIndex < 0 || pumpIndex >= _pumpTripped.Length) return;
            _pumpTripped[pumpIndex] = true;
            if (_params != null) _params.activeCoolantPumps = ActiveWorkingPumpCount;
            OnPumpStateChanged?.Invoke(pumpIndex, _pumpSwitchOn[pumpIndex], true);
            Debug.LogWarning($"[ReactorCore] AWARIA POMPY {pumpIndex + 1}! Wymagany restart przełącznikiem.");
        }

        public void ClearPumpTrip(int pumpIndex)
        {
            if (pumpIndex < 0 || pumpIndex >= _pumpTripped.Length) return;
            if (!_pumpTripped[pumpIndex]) return;
            _pumpTripped[pumpIndex] = false;
            PumpRestartsCount++;
            if (_params != null) _params.activeCoolantPumps = ActiveWorkingPumpCount;
            OnPumpStateChanged?.Invoke(pumpIndex, _pumpSwitchOn[pumpIndex], false);
        }

        public void SetActivePumps(int count)
        {
            if (_params != null) _params.activeCoolantPumps = Mathf.Clamp(count, 0, 4);
        }

        public void TogglePump(bool isOn)
        {
            int delta = isOn ? 1 : -1;
            if (_params != null) SetActivePumps(_params.activeCoolantPumps + delta);
        }

        /// <summary>
        /// Awaryjny upust pary — natychmiast obniża ciśnienie chłodziwa o podaną wartość (MPa).
        /// </summary>
        public void ReleasePressure(float amount)
        {
            if (!_isRunning || _params == null || amount <= 0f) return;
            _params.coolantPressure = Mathf.Max(_params.coolantPressureSafeMin, _params.coolantPressure - amount);
            SteamVentsUsed++;
            OnSteamVented?.Invoke();
            BroadcastValues();
            Debug.Log($"[ReactorCore] Upust pary! Ciśnienie spadło o {amount:F1} MPa (aktualnie: {_params.coolantPressure:F1} MPa).");
        }

        public void SetHazardChecksEnabled(bool enabled)
        {
            _hazardChecksEnabled = enabled;
        }

        public void ApplyPressureSpike(float amountMPa)
        {
            if (!_isRunning || _params == null) return;
            _params.coolantPressure = Mathf.Clamp(_params.coolantPressure + amountMPa, 0.5f, _params.coolantPressureMax - 1.5f);
            BroadcastValues();
        }

        public void SetDisturbance(float powerDriftMWPerSec, float extraHeatPerSec, float extraPressurePerSec)
        {
            _powerDriftMWPerSec = powerDriftMWPerSec;
            _extraHeatPerSec = extraHeatPerSec;
            _extraPressurePerSec = extraPressurePerSec;
        }

        public void ClearDisturbance()
        {
            _powerDriftMWPerSec = 0f;
            _extraHeatPerSec = 0f;
            _extraPressurePerSec = 0f;
        }

        public void ForceMeltdownForTest(string cause)
        {
            if (!_isRunning) return;
            _instability = 1f;
            _lastMeltdownCause = string.IsNullOrEmpty(cause) ? "Testowa eksplozja rdzenia." : cause;
            _isRunning = false;
            OnMeltdown?.Invoke();
            OnMeltdownWithCause?.Invoke(_lastMeltdownCause);
        }

        public void StartReactor()
        {
            _isRunning = true;
            Debug.Log("[ReactorCore] Reaktor URUCHOMIONY — symulacja aktywna.");
        }

        public void StopReactor()
        {
            _isRunning = false;
            _controlRodInsertion = 1f;
            ClearDisturbance();
            if (_params != null) _params.power = 0f;
            BroadcastValues();
            Debug.Log("[ReactorCore] Reaktor ZATRZYMANY (Awaryjny SCRAM / AZ-5).");
        }

        public void RestartReactor()
        {
            ResetInternalState();
            _isRunning = true;
            BroadcastValues();
            BroadcastAllPumpStates();
            Debug.Log("[ReactorCore] Reaktor ZRESETOWANY — symulacja aktywna.");
        }
    }
}
