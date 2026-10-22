using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ChernobylVR.Core
{
    /// <summary>
    /// =========================================================================================
    /// REACTOR CORE SIMULATION - GŁÓWNY SYSTEM SYMULACJI RDZENIA REAKTORA
    /// =========================================================================================
    /// Dedykowany skrypt dla Gameplay Designera do symulacji i balansu reaktora jądrowego (VR/PC).
    /// 
    /// SYMULOWANE PARAMETRY:
    /// 1. CoreTemperature (°C):
    ///    - Rośnie liniowo z czasem (ciepło powyłączeniowe / rozpad).
    ///    - Przyspiesza gwałtownie, gdy ReactorPower wykracza poza 'zieloną strefę' [minSafePower, maxSafePower].
    ///    - Przyspiesza przy każdej aktywnej awarii/błędzie (active failures).
    ///    - Chłodzenie (przepływ chłodziwa * sprawność pomp) przeciwdziała nagrzewaniu.
    ///    - Przekroczenie criticalTemperature wywołuje UnityEvent OnMeltdown.
    /// 
    /// 2. PrimaryCircuitPressure (MPa):
    ///    - Rośnie przy intensywnym chłodzeniu (dławienie hydrodynamiczne i gwałtowne odparowanie).
    ///    - Gwałtownie SKACZE (udar hydrauliczny) w momencie zablokowania pomp (TriggerPumpBlockade).
    ///    - Przy trwającej blokadzie gwałtownie rośnie z powodu braku cyrkulacji i wrzenia w rdzeniu.
    /// 
    /// 3. ReactorPower (MW):
    ///    - Gracz musi utrzymać moc w bezpiecznym przedziale [minSafePower, maxSafePower].
    ///    - Zależy od pozycji prętów kontrolnych (Control Rods: 0 = wyciągnięte/max moc, 1 = wsunięte/0 MW).
    /// 
    /// INTEGRACJA Z VR:
    /// - Metody publiczne (SetPumpEfficiency, SetCoolantFlow, TriggerPumpBlockade, itp.) są przygotowane
    ///   do bezpośredniego podpięcia pod UnityEventy w HurricaneVR (HVRPhysicsLever, HVRPhysicsDial).
    /// =========================================================================================
    /// </summary>
    [AddComponentMenu("ChernobylVR/Reactor Core Simulation")]
    public class ReactorCoreSimulation : MonoBehaviour
    {
        public static ReactorCoreSimulation Instance { get; private set; }

        // =========================================================================================
        // 1. TEMPERATURA RDZENIA (CoreTemperature)
        // =========================================================================================
        [Header("=== 1. TEMPERATURA RDZENIA (°C) ===")]
        [Tooltip("Aktualna temperatura rdzenia w °C.")]
        [SerializeField] private float _coreTemperature = 300f;

        [Tooltip("Temperatura początkowa po resecie lub starcie symulacji.")]
        [SerializeField] private float _initialTemperature = 300f;

        [Tooltip("Temperatura otoczenia — minimalna możliwa temperatura wychłodzonego rdzenia.")]
        [SerializeField] private float _ambientTemperature = 25f;

        [Tooltip("KRYTYCZNA temperatura rdzenia — jej przekroczenie powoduje stopienie rdzenia (Meltdown).")]
        [SerializeField] private float _criticalTemperature = 1000f;

        [Tooltip("Temperatura ostrzegawcza (żółta strefa na wskaźnikach).")]
        [SerializeField] private float _warningTemperature = 700f;

        [Header("Dynamika Cieplna")]
        [Tooltip("Podstawowy liniowy przyrost temperatury z czasem (°C/s) wynikający z pracy rdzenia.")]
        [SerializeField] private float _baseHeatGrowthRate = 6.0f;

        [Tooltip("Maksymalny dodatkowy przyrost temp. (°C/s), gdy moc przekracza maxSafePower.")]
        [SerializeField] private float _overpowerHeatMultiplier = 35.0f;

        [Tooltip("Dodatkowy przyrost temp. (°C/s) przy pracy poniżej minSafePower (niestabilność termohydrauliczna / ksenonowa).")]
        [SerializeField] private float _underpowerHeatMultiplier = 15.0f;

        [Tooltip("Dodatkowy przyrost temp. (°C/s) generowany przez KAŻDĄ aktywną awarię/błąd.")]
        [SerializeField] private float _failureHeatRateMultiplier = 12.0f;

        [Tooltip("Maksymalna wydajność odbioru ciepła przez chłodziwo (°C/s) przy 100% przepływu i sprawnych pompach.")]
        [SerializeField] private float _maxCoolingEfficiency = 45.0f;

        // =========================================================================================
        // 2. CIŚNIENIE OBIEGU PIERWOTNEGO (PrimaryCircuitPressure)
        // =========================================================================================
        [Header("=== 2. CIŚNIENIE OBIEGU PIERWOTNEGO (MPa) ===")]
        [Tooltip("Aktualne ciśnienie w obiegu pierwotnym w megapaskalach (MPa).")]
        [SerializeField] private float _primaryCircuitPressure = 15.5f;

        [Tooltip("Nominalne ciśnienie robocze (punkt równowagi układu).")]
        [SerializeField] private float _nominalPressure = 15.5f;

        [Tooltip("Krytyczne dopuszczalne ciśnienie obiegu (np. zadziałanie zaworów bezpieczeństwa / rozsadzenie rur).")]
        [SerializeField] private float _criticalPressure = 25.0f;

        [Tooltip("Ostrzegawcze wysokie ciśnienie.")]
        [SerializeField] private float _warningPressure = 19.0f;

        [Header("Wpływ Chłodzenia na Ciśnienie")]
        [Tooltip("Próg przepływu chłodziwa (0..1), powyżej którego chłodzenie staje się 'intensywne' i zaczyna podnosić ciśnienie.")]
        [Range(0.5f, 0.95f)]
        [SerializeField] private float _intenseCoolingThreshold = 0.75f;

        [Tooltip("Maksymalne tempo wzrostu ciśnienia (MPa/s) przy maksymalnym, intensywnym chłodzeniu.")]
        [SerializeField] private float _intenseCoolingPressureRate = 2.5f;

        [Header("Blokada Pomp Cyrkulacyjnych")]
        [Tooltip("Gwałtowny, natychmiastowy skok ciśnienia (MPa) w chwili zablokowania pomp (udar hydrauliczny / water hammer).")]
        [SerializeField] private float _pumpBlockadeInstantSpike = 4.0f;

        [Tooltip("Ciągły gwałtowny wzrost ciśnienia (MPa/s) w trakcie trwania blokady pomp (brak cyrkulacji, lokalne wrzenie chłodziwa).")]
        [SerializeField] private float _pumpBlockadeContinuousRiseRate = 3.0f;

        [Tooltip("Prędkość powrotu ciśnienia (MPa/s) do wartości nominalnej w normalnych, bezpiecznych warunkach.")]
        [SerializeField] private float _pressureRecoveryRate = 1.2f;

        // =========================================================================================
        // 3. MOC REAKTORA (ReactorPower)
        // =========================================================================================
        [Header("=== 3. MOC REAKTORA (MW) ===")]
        [Tooltip("Aktualna moc cieplna reaktora w Megawatach (MW).")]
        [SerializeField] private float _reactorPower = 1600f;

        [Tooltip("Początkowa moc reaktora.")]
        [SerializeField] private float _initialPower = 1600f;

        [Tooltip("Maksymalna dopuszczalna konstrukcyjna moc cieplna reaktora.")]
        [SerializeField] private float _maxPower = 3200f;

        [Tooltip("Dolna granica BEZPIECZNEJ 'zielonej' strefy mocy (MW). Poniżej tego reaktor staje się niestabilny.")]
        [SerializeField] private float _minSafePower = 1200f;

        [Tooltip("Górna granica BEZPIECZNEJ 'zielonej' strefy mocy (MW). Powyżej tego reaktor ulega przegrzaniu.")]
        [SerializeField] private float _maxSafePower = 2000f;

        [Tooltip("Szybkość dążenia mocy reaktora do mocy zadanej prętami (MW/s) — bezwładność neutroniczna rdzenia.")]
        [SerializeField] private float _powerChangeRate = 350f;

        // =========================================================================================
        // STEROWANIE GRACZA (VR INTERACTION HOOKS)
        // =========================================================================================
        [Header("=== INTERAKCJA GRACZA / STANY ELEMENTÓW ===")]
        [Tooltip("Wydajność pomp cyrkulacyjnych (0 = zatrzymane, 1 = pełna wydajność).")]
        [Range(0f, 1f)]
        [SerializeField] private float _pumpEfficiency = 1.0f;

        [Tooltip("Przepływ chłodziwa przez rdzeń (0 = zawór zamknięty, 1 = maksymalny przepływ).")]
        [Range(0f, 1f)]
        [SerializeField] private float _coolantFlow = 0.6f;

        [Tooltip("Stan zablokowania pomp cyrkulacyjnych (np. awaria mechaniczna, zawór odcinający).")]
        [SerializeField] private bool _isPumpBlocked = false;

        [Tooltip("Położenie prętów kontrolnych (0 = całkowicie wyciągnięte / max reaktywność, 1 = całkowicie wsunięte / wygaszenie).")]
        [Range(0f, 1f)]
        [SerializeField] private float _controlRodInsertion = 0.5f;

        // =========================================================================================
        // AWARIE I BŁĘDY (FAILURES)
        // =========================================================================================
        [Header("=== AWARIE I BŁĘDY ===")]
        [Tooltip("Liczba aktywnych awarii w systemie reaktora.")]
        [SerializeField] private int _activeFailuresCount = 0;

        private readonly HashSet<string> _activeFailureNames = new HashSet<string>();

        // =========================================================================================
        // DEBUG GUI & KLAWIATURA
        // =========================================================================================
        [Header("=== BALANS & DEBUG GUI ===")]
        [Tooltip("Czy wyświetlać podręczne okno OnGUI do testowania balansu rozgrywki.")]
        [SerializeField] private bool _showDebugGUI = true;

        [Tooltip("Czy włączyć skróty klawiaturowe do testów w edytorze.")]
        [SerializeField] private bool _enableKeyboardShortcuts = true;

        [Tooltip("Klawisz do włączania/wyłączania okna GUI (domyślnie Tab).")]
        [SerializeField] private KeyCode _toggleGuiKey = KeyCode.Tab;

        // =========================================================================================
        // EVENTY UNITY
        // =========================================================================================
        [Header("=== EVENTY ROZGRYWKI (UNITY EVENTS) ===")]
        [Tooltip("Wywoływany jednorazowo w momencie stopienia rdzenia (CoreTemperature >= criticalTemperature).")]
        public UnityEvent OnMeltdown;

        [Tooltip("Zdarzenie informujące o zmianie temperatury rdzenia (przekazuje wartość w °C).")]
        public UnityEvent<float> OnTemperatureChanged;

        [Tooltip("Zdarzenie informujące o zmianie ciśnienia w obiegu (przekazuje wartość w MPa).")]
        public UnityEvent<float> OnPressureChanged;

        [Tooltip("Zdarzenie informujące o zmianie mocy reaktora (przekazuje wartość w MW).")]
        public UnityEvent<float> OnPowerChanged;

        [Tooltip("Wywoływane, gdy moc wchodzi (true) lub wychodzi (false) z bezpiecznego zielonego zakresu.")]
        public UnityEvent<bool> OnPowerSafeZoneChanged;

        [Tooltip("Wywoływane, gdy pompy zostają zablokowane (true) lub odblokowane (false).")]
        public UnityEvent<bool> OnPumpBlockadeChanged;

        [Tooltip("Wywoływane po wciśnięciu awaryjnego wygaszenia AZ-5 / SCRAM.")]
        public UnityEvent OnEmergencyScram;

        // Flagi wewnętrzne
        private bool _hasMeltedDown = false;
        private bool _isPowerInSafeZone = true;
        private bool _isSimulationActive = true;
        private Rect _guiWindowRect = new Rect(20, 20, 360, 480);

        // =========================================================================================
        // WŁAŚCIWOŚCI PUBLICZNE (GETTERY DOSTĘPNE DLA INNYCH SKRYPTÓW / UI)
        // =========================================================================================
        public float CoreTemperature => _coreTemperature;
        public float PrimaryCircuitPressure => _primaryCircuitPressure;
        public float ReactorPower => _reactorPower;
        public float MinSafePower => _minSafePower;
        public float MaxSafePower => _maxSafePower;
        public float CriticalTemperature => _criticalTemperature;
        public float CriticalPressure => _criticalPressure;
        public float PumpEfficiency => _pumpEfficiency;
        public float CoolantFlow => _coolantFlow;
        public float ControlRodInsertion => _controlRodInsertion;
        public bool IsPumpBlocked => _isPumpBlocked;
        public bool IsPowerInSafeZone => _isPowerInSafeZone;
        public bool HasMeltedDown => _hasMeltedDown;
        public int ActiveFailuresCount => _activeFailuresCount;
        public bool IsSimulationActive => _isSimulationActive;

        // =========================================================================================
        // CYKL ŻYCIA MONOBEHAVIOUR
        // =========================================================================================
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureInstance()
        {
            if (Instance == null && FindAnyObjectByType<ReactorCoreSimulation>() == null)
            {
                GameObject gameLogic = GameObject.Find("GAME_LOGIC");
                if (gameLogic != null)
                {
                    gameLogic.AddComponent<ReactorCoreSimulation>();
                    Debug.Log("[ReactorCoreSimulation] Automatycznie zainicjalizowano panel symulacji na obiekcie 'GAME_LOGIC'.");
                }
                else
                {
                    GameObject go = new GameObject("ReactorCoreSimulation_Manager");
                    go.AddComponent<ReactorCoreSimulation>();
                    DontDestroyOnLoad(go);
                    Debug.Log("[ReactorCoreSimulation] Utworzono obiekt ReactorCoreSimulation_Manager.");
                }
            }
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Debug.LogWarning($"[ReactorCoreSimulation] Wykryto zduplikowaną instancję na obiekcie {gameObject.name}. Usuwanie komponentu.");
                Destroy(this);
                return;
            }

            _showDebugGUI = true;
            ResetSimulation();
        }

        private void Start()
        {
            // Natychmiastowe rozesłanie wartości początkowych do zegarów i UI
            BroadcastParameters();
        }

        private void Update()
        {
            HandleKeyboardInput();

            if (!_isSimulationActive) return;

            SimulateStep(Time.deltaTime);
            BroadcastParameters();

            // Synchronizacja z ReactorCore w scenie (jeśli istnieje)
            if (ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null)
            {
                var p = ReactorCore.Instance.Parameters;
                p.coreTemp = _coreTemperature;
                p.coolantPressure = _primaryCircuitPressure;
                p.power = _reactorPower;
            }
        }

        // =========================================================================================
        // GŁÓWNY SILNIK SYMULACJI (KROK CZASOWY)
        // =========================================================================================
        private void SimulateStep(float dt)
        {
            // -------------------------------------------------------------------------------------
            // A. SYMULACJA MOCY REAKTORA (ReactorPower)
            // -------------------------------------------------------------------------------------
            // Pręty włożone na 100% (1.0) -> moc dąży do 0 MW.
            // Pręty wyciągnięte (0.0) -> moc dąży do _maxPower.
            float targetPower = Mathf.Lerp(_maxPower, 0f, _controlRodInsertion);
            _reactorPower = Mathf.MoveTowards(_reactorPower, targetPower, _powerChangeRate * dt);
            _reactorPower = Mathf.Clamp(_reactorPower, 0f, _maxPower);

            // Sprawdzanie 'zielonego' zakresu mocy
            bool currentSafeState = (_reactorPower >= _minSafePower && _reactorPower <= _maxSafePower);
            if (currentSafeState != _isPowerInSafeZone)
            {
                _isPowerInSafeZone = currentSafeState;
                OnPowerSafeZoneChanged?.Invoke(_isPowerInSafeZone);
            }

            // -------------------------------------------------------------------------------------
            // B. SYMULACJA TEMPERATURY RDZENIA (CoreTemperature)
            // -------------------------------------------------------------------------------------
            // 1. Bazowy liniowy wzrost temperatury:
            float heatGeneration = _baseHeatGrowthRate;

            // 2. Przyspieszenie nagrzewania, gdy moc jest POZA bezpiecznym zakresem:
            if (_reactorPower > _maxSafePower)
            {
                // Przekroczenie górnej granicy: im wyższa moc, tym gwałtowniejsze nagrzewanie
                float overpowerFraction = (_reactorPower - _maxSafePower) / Mathf.Max(1f, _maxPower - _maxSafePower);
                heatGeneration += overpowerFraction * _overpowerHeatMultiplier;
            }
            else if (_reactorPower < _minSafePower)
            {
                // Praca poniżej dolnej granicy: niestabilność ksenonowa / dławienie obiegu
                float underpowerFraction = (_minSafePower - _reactorPower) / Mathf.Max(1f, _minSafePower);
                heatGeneration += underpowerFraction * _underpowerHeatMultiplier;
            }

            // 3. Przyspieszenie nagrzewania wynikające z aktywnych awarii:
            if (_activeFailuresCount > 0)
            {
                heatGeneration += _activeFailuresCount * _failureHeatRateMultiplier;
            }

            // 4. Efektywność chłodzenia:
            // Jeśli pompy są zablokowane, brak wymuszonej cyrkulacji chłodziwa (spadek odbioru ciepła niemal do zera)
            float effectivePump = _isPumpBlocked ? 0.05f : _pumpEfficiency; // 0.05f = śladowa konwekcja naturalna
            float effectiveCooling = _maxCoolingEfficiency * _coolantFlow * effectivePump;

            // Bilans termiczny i aplikacja zmiany:
            float deltaTemp = (heatGeneration - effectiveCooling) * dt;
            _coreTemperature = Mathf.Clamp(_coreTemperature + deltaTemp, _ambientTemperature, _criticalTemperature + 150f);

            // Sprawdzenie krytycznego warunku Meltdown:
            if (!_hasMeltedDown && _coreTemperature >= _criticalTemperature)
            {
                TriggerMeltdown();
            }

            // -------------------------------------------------------------------------------------
            // C. SYMULACJA CIŚNIENIA OBIEGU PIERWOTNEGO (PrimaryCircuitPressure)
            // -------------------------------------------------------------------------------------
            // 1. Ciśnienie rośnie przy intensywnym chłodzeniu (dławienie zaworów, szybkie parowanie w kontakcie z gorącymi rurami):
            if (_coolantFlow > _intenseCoolingThreshold && !_isPumpBlocked)
            {
                float intenseFactor = (_coolantFlow - _intenseCoolingThreshold) / (1f - _intenseCoolingThreshold);
                _primaryCircuitPressure += intenseFactor * _intenseCoolingPressureRate * dt;
            }

            // 2. Ciśnienie gwałtownie rośnie w trakcie trwającej blokady pomp (wrzenie wody w zamkniętej objętości rdzenia):
            if (_isPumpBlocked)
            {
                _primaryCircuitPressure += _pumpBlockadeContinuousRiseRate * dt;
            }
            // 3. Naturalny powrót do ciśnienia nominalnego (gdy warunki są stabilne i brak blokady):
            else if (_coolantFlow <= _intenseCoolingThreshold)
            {
                _primaryCircuitPressure = Mathf.MoveTowards(_primaryCircuitPressure, _nominalPressure, _pressureRecoveryRate * dt);
            }

            _primaryCircuitPressure = Mathf.Clamp(_primaryCircuitPressure, 0.1f, _criticalPressure + 10f);
        }

        // =========================================================================================
        // PUBLICZNE METODY MODYFIKUJĄCE STAN (DLA DŹWIGNI, POKRĘTEŁ VR I INNYCH SKRYPTÓW)
        // =========================================================================================

        /// <summary>
        /// Ustawia sprawność/wydajność pomp chłodzących (0.0 do 1.0).
        /// Podepnij pod suwaki, przełączniki lub pokrętła obrotów pomp w VR.
        /// </summary>
        public void SetPumpEfficiency(float val)
        {
            _pumpEfficiency = Mathf.Clamp01(val);
        }

        /// <summary>
        /// Ustawia stopień otwarcia zaworu przepływu chłodziwa (0.0 do 1.0).
        /// Podepnij pod fizyczne koło zaworu chłodziwa w VR (np. HVRPhysicsDial).
        /// </summary>
        public void SetCoolantFlow(float val)
        {
            _coolantFlow = Mathf.Clamp01(val);
        }

        /// <summary>
        /// Włącza lub wyłącza blokadę pomp cyrkulacyjnych.
        /// Gdy isBlocked = true, natychmiast wywołuje skok ciśnienia (udar hydrauliczny).
        /// </summary>
        public void TriggerPumpBlockade(bool isBlocked)
        {
            if (_isPumpBlocked == isBlocked) return;

            _isPumpBlocked = isBlocked;

            if (_isPumpBlocked)
            {
                // Gwałtowny skok ciśnienia w momencie zatrzymania/zablokowania
                _primaryCircuitPressure += _pumpBlockadeInstantSpike;
                Debug.LogWarning($"[ReactorCoreSimulation] POMPY ZABLOKOWANE! Udar ciśnienia: +{_pumpBlockadeInstantSpike:F1} MPa! Ciśnienie: {_primaryCircuitPressure:F2} MPa");
            }
            else
            {
                Debug.Log("[ReactorCoreSimulation] Blokada pomp usunięta. Cyrkulacja przywrócona.");
            }

            OnPumpBlockadeChanged?.Invoke(_isPumpBlocked);
        }

        /// <summary>
        /// Ustawia stopień wsunięcia prętów kontrolnych (0 = wyciągnięte/maksymalna moc, 1 = wsunięte/wygaszenie).
        /// Idealne do podpięcia pod fizyczną wajchę sterującą w VR (HVRPhysicsLever).
        /// </summary>
        public void SetControlRodInsertion(float val)
        {
            _controlRodInsertion = Mathf.Clamp01(val);
        }

        /// <summary>
        /// Bezpośrednie ustawienie mocy reaktora (np. do testów lub skryptów narracyjnych).
        /// </summary>
        public void SetReactorPower(float val)
        {
            _reactorPower = Mathf.Clamp(val, 0f, _maxPower);
        }

        /// <summary>
        /// Rejestruje lub usuwa nazwaną awarię/błąd w reaktorze (np. "WaterLeak", "TurbineTrip", "SensorFailure").
        /// Każda unikalna aktywna awaria zwiększa tempo nagrzewania rdzenia.
        /// </summary>
        public void TriggerFailure(string failureName, bool active)
        {
            if (string.IsNullOrEmpty(failureName)) return;

            if (active)
            {
                if (_activeFailureNames.Add(failureName))
                {
                    _activeFailuresCount = _activeFailureNames.Count;
                    Debug.LogWarning($"[ReactorCoreSimulation] Aktywowano awarię: '{failureName}'. Łącznie aktywnych awarii: {_activeFailuresCount}");
                }
            }
            else
            {
                if (_activeFailureNames.Remove(failureName))
                {
                    _activeFailuresCount = _activeFailureNames.Count;
                    Debug.Log($"[ReactorCoreSimulation] Usunięto awarię: '{failureName}'. Pozostało aktywnych: {_activeFailuresCount}");
                }
            }
        }

        /// <summary>
        /// Ręczne ustawienie liczby aktywnych awarii (np. do szybkiego testowania balansu).
        /// </summary>
        public void SetActiveFailuresCount(int count)
        {
            _activeFailuresCount = Mathf.Max(0, count);
        }

        /// <summary>
        /// Inkrementacja liczby awarii (+1).
        /// </summary>
        public void AddFailure()
        {
            _activeFailuresCount++;
            Debug.LogWarning($"[ReactorCoreSimulation] Dodano awarię. Łącznie aktywnych: {_activeFailuresCount}");
        }

        /// <summary>
        /// Dekrementacja liczby awarii (-1).
        /// </summary>
        public void RemoveFailure()
        {
            if (_activeFailuresCount > 0)
            {
                _activeFailuresCount--;
                Debug.Log($"[ReactorCoreSimulation] Zmniejszono liczbę awarii do: {_activeFailuresCount}");
            }
        }

        /// <summary>
        /// Czyści wszystkie zarejestrowane awarie.
        /// </summary>
        public void ClearAllFailures()
        {
            _activeFailureNames.Clear();
            _activeFailuresCount = 0;
            Debug.Log("[ReactorCoreSimulation] Wszystkie awarie usunięte.");
        }

        /// <summary>
        /// Awaryjny zrzut prętów kontrolnych (AZ-5 / SCRAM).
        /// Natychmiast wsuwa pręty do 100% i dąży do wygaszenia reakcji łańcuchowej.
        /// </summary>
        public void EmergencyScram()
        {
            _controlRodInsertion = 1.0f;
            OnEmergencyScram?.Invoke();
            Debug.LogWarning("[ReactorCoreSimulation] !!! AZ-5 / EMERGENCY SCRAM AKTYWOWANY !!! Wsuwanie prętów kontrolnych.");
        }

        /// <summary>
        /// Wymuszenie stopienia rdzenia (Meltdown) — natychmiastowe zakończenie gry.
        /// </summary>
        public void TriggerMeltdown()
        {
            if (_hasMeltedDown) return;

            _hasMeltedDown = true;
            _coreTemperature = Mathf.Max(_coreTemperature, _criticalTemperature);
            Debug.LogError($"[ReactorCoreSimulation] !!! MELTDOWN RDZENIA !!! Temperatura przekroczyła {_criticalTemperature:F0}°C!");
            OnMeltdown?.Invoke();
        }

        /// <summary>
        /// Przywraca stan początkowy symulacji (przydatne do restartu poziomu i testów).
        /// </summary>
        public void ResetSimulation()
        {
            _coreTemperature = _initialTemperature;
            _primaryCircuitPressure = _nominalPressure;
            _reactorPower = _initialPower;
            _pumpEfficiency = 1.0f;
            _coolantFlow = 0.6f;
            _controlRodInsertion = 0.5f;
            _isPumpBlocked = false;
            _hasMeltedDown = false;
            _activeFailureNames.Clear();
            _activeFailuresCount = 0;
            _isPowerInSafeZone = (_reactorPower >= _minSafePower && _reactorPower <= _maxSafePower);
            _isSimulationActive = true;

            BroadcastParameters();
            Debug.Log("[ReactorCoreSimulation] Symulacja zresetowana do parametrów początkowych.");
        }

        // =========================================================================================
        // ROZSYŁANIE EVENTÓW
        // =========================================================================================
        private void BroadcastParameters()
        {
            OnTemperatureChanged?.Invoke(_coreTemperature);
            OnPressureChanged?.Invoke(_primaryCircuitPressure);
            OnPowerChanged?.Invoke(_reactorPower);
        }

        // =========================================================================================
        // OBSŁUGA KLAWIATURY DO SZYBKICH TESTÓW BALANSU
        // =========================================================================================
        private void HandleKeyboardInput()
        {
            if (!_enableKeyboardShortcuts) return;

            // 1. Przełączanie widoczności GUI debugowania (domyślnie Tab)
            if (IsKeyPressed(_toggleGuiKey))
            {
                _showDebugGUI = !_showDebugGUI;
            }

            // 2. Klawisz 'B' -> Przełącznik blokady pomp
            if (IsKeyPressed(KeyCode.B))
            {
                TriggerPumpBlockade(!_isPumpBlocked);
            }

            // 3. Klawisz 'F' -> Dodanie awarii (+1), 'V' -> Usunięcie awarii (-1)
            if (IsKeyPressed(KeyCode.F))
            {
                AddFailure();
            }
            if (IsKeyPressed(KeyCode.V))
            {
                RemoveFailure();
            }

            // 4. Klawisz Spacja / Backspace -> Awaryjny SCRAM (AZ-5)
            if (IsKeyPressed(KeyCode.Backspace))
            {
                EmergencyScram();
            }

            // 5. Klawisz 'R' -> Reset symulacji
            if (IsKeyPressed(KeyCode.R))
            {
                ResetSimulation();
            }

            // 6. Strzałki Góra/Dół -> Regulacja prętów kontrolnych (Moc)
            if (IsKeyHeld(KeyCode.UpArrow))
            {
                SetControlRodInsertion(_controlRodInsertion - 0.2f * Time.deltaTime); // wyciąganie = wzrost mocy
            }
            if (IsKeyHeld(KeyCode.DownArrow))
            {
                SetControlRodInsertion(_controlRodInsertion + 0.2f * Time.deltaTime); // wsuwanie = spadek mocy
            }

            // 7. Strzałki Lewo/Prawo -> Regulacja przepływu chłodziwa
            if (IsKeyHeld(KeyCode.RightArrow))
            {
                SetCoolantFlow(_coolantFlow + 0.3f * Time.deltaTime);
            }
            if (IsKeyHeld(KeyCode.LeftArrow))
            {
                SetCoolantFlow(_coolantFlow - 0.3f * Time.deltaTime);
            }
        }

        private bool IsKeyPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                switch (key)
                {
                    case KeyCode.Tab: return Keyboard.current.tabKey.wasPressedThisFrame;
                    case KeyCode.F1: return Keyboard.current.f1Key.wasPressedThisFrame;
                    case KeyCode.B: return Keyboard.current.bKey.wasPressedThisFrame;
                    case KeyCode.F: return Keyboard.current.fKey.wasPressedThisFrame;
                    case KeyCode.V: return Keyboard.current.vKey.wasPressedThisFrame;
                    case KeyCode.R: return Keyboard.current.rKey.wasPressedThisFrame;
                    case KeyCode.Backspace: return Keyboard.current.backspaceKey.wasPressedThisFrame;
                    case KeyCode.Space: return Keyboard.current.spaceKey.wasPressedThisFrame;
                }
            }
#endif
            try
            {
                return Input.GetKeyDown(key);
            }
            catch
            {
                return false;
            }
        }

        private bool IsKeyHeld(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                switch (key)
                {
                    case KeyCode.UpArrow: return Keyboard.current.upArrowKey.isPressed;
                    case KeyCode.DownArrow: return Keyboard.current.downArrowKey.isPressed;
                    case KeyCode.LeftArrow: return Keyboard.current.leftArrowKey.isPressed;
                    case KeyCode.RightArrow: return Keyboard.current.rightArrowKey.isPressed;
                }
            }
#endif
            try
            {
                return Input.GetKey(key);
            }
            catch
            {
                return false;
            }
        }

        // =========================================================================================
        // ONGUI - INTERAKTYWNY PANEL DEBUGOWANIA BALANSU W PLAY MODE
        // =========================================================================================
        private void OnGUI()
        {
            // Przechwytywanie klawisza Tab / F1 wewnątrz silnika IMGUI (działa zawsze, nawet bez aktywnego Input System)
            Event e = Event.current;
            if (e != null && e.isKey && e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Tab || e.keyCode == KeyCode.F1)
                {
                    _showDebugGUI = !_showDebugGUI;
                    e.Use();
                }
            }

            if (!_showDebugGUI)
            {
                // Dyskretny, zawsze dostępny przycisk w lewym górnym rogu ekranu, gdy okno jest zwinięte
                GUI.color = Color.white;
                GUI.backgroundColor = new Color(0.15f, 0.15f, 0.15f, 0.9f);
                if (GUI.Button(new Rect(10, 10, 170, 28), "☢ POKAŻ PANEL [Tab]"))
                {
                    _showDebugGUI = true;
                }
                GUI.backgroundColor = Color.white;
                return;
            }

            // Rysowanie zgrabnego okna debugowania
            _guiWindowRect = GUI.Window(0x435A52, _guiWindowRect, DrawDebugWindow, "☢ REAKTOR: PANEL BALANSU & DEBUGU");
        }

        private void DrawDebugWindow(int windowId)
        {
            GUILayout.BeginVertical();

            // Pasek z przyciskiem zamykania
            GUILayout.BeginHorizontal();
            GUI.color = Color.yellow;
            GUILayout.Label("TRYB TESTOWY BALANSU", GUILayout.Width(190));
            GUI.color = Color.white;
            GUI.backgroundColor = new Color(0.8f, 0.3f, 0.3f);
            if (GUILayout.Button("SCHOWAJ [Tab]", GUILayout.Height(20)))
            {
                _showDebugGUI = false;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(2);

            // Status Meltdown
            if (_hasMeltedDown)
            {
                GUI.color = Color.red;
                GUILayout.Box("!!! MELTDOWN RDZENIA REAKTORA !!!", GUILayout.Height(30));
                GUI.color = Color.white;
            }

            // 1. TEMPERATURA
            Color tempColor = _coreTemperature >= _criticalTemperature ? Color.red :
                              _coreTemperature >= _warningTemperature ? Color.yellow : Color.green;
            GUI.color = tempColor;
            GUILayout.Label($"Temperatura rdzenia: {_coreTemperature:F1} °C  (Krytyczna: {_criticalTemperature:F0} °C)");
            GUI.color = Color.white;

            // 2. CIŚNIENIE
            Color pressColor = _primaryCircuitPressure >= _criticalPressure ? Color.red :
                               _primaryCircuitPressure >= _warningPressure ? Color.yellow : Color.cyan;
            GUI.color = pressColor;
            string pressureExtra = _isPumpBlocked ? " [BLOKADA POMP!]" :
                                   (_coolantFlow > _intenseCoolingThreshold ? " [INTENSYWNE CHŁODZENIE]" : "");
            GUILayout.Label($"Ciśnienie obiegu: {_primaryCircuitPressure:F2} MPa {pressureExtra}");
            GUI.color = Color.white;

            // 3. MOC
            GUI.color = _isPowerInSafeZone ? Color.green : Color.red;
            string safeZoneText = _isPowerInSafeZone ? "W NORMIE (ZIELONA STREFA)" : "POZA NORMĄ! ZAGROŻENIE!";
            GUILayout.Label($"Moc reaktora: {_reactorPower:F0} MW [{safeZoneText}]");
            GUILayout.Label($"Bezpieczny zakres: {_minSafePower:F0} MW - {_maxSafePower:F0} MW");
            GUI.color = Color.white;

            GUILayout.Space(6);
            GUILayout.Box("", GUILayout.Height(2)); // Separator
            GUILayout.Space(4);

            // SUWAKI KONTROLNE
            GUILayout.Label($"Pręty kontrolne (Włożenie): {(_controlRodInsertion * 100f):F0}% [0=Max, 1=Stop]");
            _controlRodInsertion = GUILayout.HorizontalSlider(_controlRodInsertion, 0f, 1f);

            GUILayout.Label($"Przepływ chłodziwa: {(_coolantFlow * 100f):F0}% {( _coolantFlow > _intenseCoolingThreshold ? "(Wysoki opór!)" : "")}");
            _coolantFlow = GUILayout.HorizontalSlider(_coolantFlow, 0f, 1f);

            GUILayout.Label($"Wydajność pomp: {(_pumpEfficiency * 100f):F0}%");
            _pumpEfficiency = GUILayout.HorizontalSlider(_pumpEfficiency, 0f, 1f);

            GUILayout.Space(6);

            // KONTROLA STANU I AWARII
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Aktywne awarie: {_activeFailuresCount}", GUILayout.Width(140));
            if (GUILayout.Button("+1 Awaria", GUILayout.Height(22))) AddFailure();
            if (GUILayout.Button("-1 Awaria", GUILayout.Height(22))) RemoveFailure();
            GUILayout.EndHorizontal();

            // PRZYCISKI AKCJI
            GUILayout.Space(4);
            GUI.backgroundColor = _isPumpBlocked ? Color.red : Color.gray;
            string pumpBtnText = _isPumpBlocked ? "ODBLOKUJ POMPY CYRKULACYJNE" : "ZABLOKUJ POMPY (SKOK CIŚNIENIA)";
            if (GUILayout.Button(pumpBtnText, GUILayout.Height(26)))
            {
                TriggerPumpBlockade(!_isPumpBlocked);
            }
            GUI.backgroundColor = Color.white;

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
            if (GUILayout.Button("AZ-5 (SCRAM)", GUILayout.Height(26)))
            {
                EmergencyScram();
            }
            GUI.backgroundColor = new Color(0.4f, 0.8f, 1f);
            if (GUILayout.Button("RESET STANU", GUILayout.Height(26)))
            {
                ResetSimulation();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUI.color = Color.gray;
            GUILayout.Label("Skróty: [Tab]=GUI, [B]=Pompy, [F/V]=Awarie, [↑/↓]=Moc, [←/→]=Chłodziwo, [Backspace]=AZ-5, [R]=Reset", GUI.skin.label);
            GUI.color = Color.white;

            GUILayout.EndVertical();

            // Umożliwia przeciąganie okna myszką
            GUI.DragWindow(new Rect(0, 0, 10000, 25));
        }

        // =========================================================================================
        // CONTEXT MENU (DOSTĘPNE POD PRAWYM KLAWISZEM MYSZY NA KOMPONENCIE W INSPEKTORZE)
        // =========================================================================================
        [ContextMenu("Debug: Przełącz Blokadę Pomp (TriggerPumpBlockade)")]
        private void ContextTogglePumpBlockade() => TriggerPumpBlockade(!_isPumpBlocked);

        [ContextMenu("Debug: Wymuś Meltdown (TriggerMeltdown)")]
        private void ContextForceMeltdown() => TriggerMeltdown();

        [ContextMenu("Debug: Dodaj Awarię (+1 Failure)")]
        private void ContextAddFailure() => AddFailure();

        [ContextMenu("Debug: Usuń Awarię (-1 Failure)")]
        private void ContextRemoveFailure() => RemoveFailure();

        [ContextMenu("Debug: Wyczyść Wszystkie Awarie")]
        private void ContextClearFailures() => ClearAllFailures();

        [ContextMenu("Debug: Awaryjny SCRAM / AZ-5")]
        private void ContextEmergencyScram() => EmergencyScram();

        [ContextMenu("Debug: Zresetuj Symulację")]
        private void ContextResetSimulation() => ResetSimulation();
    }
}
