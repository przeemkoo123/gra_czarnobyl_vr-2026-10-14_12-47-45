using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChernobylVR.Core
{
    /// <summary>
    /// Zarządza samouczkiem wprowadzającym do kontrolek pulpitu oraz uporządkowaną procedurą testu reaktora.
    /// Wskazuje również, które kontrolki wymagają natychmiastowej reakcji gracza (podświetlenie).
    /// </summary>
    public class ReactorProcedureManager : MonoBehaviour
    {
        public static ReactorProcedureManager Instance { get; private set; }

        public enum ProcedureStep
        {
            Tutorial1_Pumps = 1,
            Tutorial2_Valve = 2,
            Tutorial3_PowerLever = 3,
            Tutorial4_SteamAndAZ5 = 4,
            Test1_PowerRamp = 5,
            Test2_PumpFailure = 6,
            Test3_EnduranceTest = 7,
            Test4_FinalAZ5 = 8
        }

        [Flags]
        public enum ControlHighlightFlags
        {
            None = 0,
            Pump1 = 1 << 0,
            Pump2 = 1 << 1,
            CoolantValve = 1 << 2,
            ControlRodLever = 1 << 3,
            PressureRelief = 1 << 4,
            AZ5 = 1 << 5
        }

        public enum ControlHighlightTarget
        {
            None = 0,
            Pump1 = 1,
            Pump2 = 2,
            CoolantValve = 3,
            ControlRodLever = 4,
            PressureRelief = 5,
            AZ5 = 6
        }

        private enum DisturbanceKind
        {
            KievPowerSurge = 0,
            XenonDrop = 1,
            SteamPipeSpike = 2,
            Pump2Jam = 3,
            HeatWave = 4
        }

        public static event Action<ProcedureStep> OnStepAdvanced;
        public static event Action<string> OnNoticeTriggered;

        private ProcedureStep _currentStep = ProcedureStep.Tutorial1_Pumps;
        private int _completedStepCount = 0;
        private int _disturbancesResolved = 0;

        // Timery kroków
        private float _powerHoldTimer = 0f;
        private const float PowerHoldRequiredSeconds = 4.0f;
        private bool _steamVentedInTutorial = false;

        // Zaburzenia w głównym teście
        private bool _hasActiveDisturbance = false;
        private DisturbanceKind _activeDisturbance;
        private int _lastDisturbanceIndex = -1;
        private float _disturbanceTimer = 0f;
        private float _nextDisturbanceCooldown = 12f;
        private string _disturbanceAlertText = string.Empty;
        private ControlHighlightFlags _disturbanceHighlight = ControlHighlightFlags.None;

        // Auto-wygaszenie w finale
        private float _autoShutdownRemaining = 12f;
        private bool _autoVictoryTriggered = false;

        // Tymczasowe komunikaty
        private string _temporaryNotice = string.Empty;
        private float _temporaryNoticeTimer = 0f;

        public ProcedureStep CurrentStep => _currentStep;
        public int StepNumber => (int)_currentStep;
        public bool IsInTutorial => (int)_currentStep <= 4;
        public int CompletedStepCount => _completedStepCount;
        public int DisturbancesResolved => _disturbancesResolved;
        public float AutoShutdownRemaining => _autoShutdownRemaining;
        public bool HasActiveDisturbance => _hasActiveDisturbance;

        public string StepTitle { get; private set; } = string.Empty;
        public string NarrativeText { get; private set; } = string.Empty;
        public string ActionTaskText { get; private set; } = string.Empty;
        public string ActiveAlertText { get; private set; } = string.Empty;
        public ControlHighlightFlags HighlightedControls { get; private set; } = ControlHighlightFlags.Pump2;
        public Color HighlightColor { get; private set; } = new Color(1f, 0.82f, 0.2f);

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            ReactorCore.OnSteamVented += HandleSteamVented;
        }

        private void OnDisable()
        {
            ReactorCore.OnSteamVented -= HandleSteamVented;
        }

        private void Start()
        {
            EnterStep(ProcedureStep.Tutorial1_Pumps, playChime: false);
        }

        private void Update()
        {
            if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameEnded)
            {
                HighlightedControls = ControlHighlightFlags.None;
                return;
            }

            if (ReactorCore.Instance == null || !ReactorCore.Instance.IsRunning) return;

            // Opcjonalne pominięcie samouczka klawiszem Tab
            if (IsInTutorial && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                SkipTutorial();
                return;
            }

            if (_temporaryNoticeTimer > 0f)
            {
                _temporaryNoticeTimer -= Time.deltaTime;
                if (_temporaryNoticeTimer <= 0f)
                {
                    _temporaryNotice = string.Empty;
                }
            }

            UpdateCurrentStep(Time.deltaTime);
            UpdateAlertAndHighlight();
        }

        public void SkipTutorial()
        {
            if (!IsInTutorial) return;
            var core = ReactorCore.Instance;
            if (core != null)
            {
                core.SetPumpState(0, true);
                core.SetPumpState(1, true);
                core.SetCoolantFlow(Mathf.Max(core.CoolantFlow, 0.6f));
                core.ClearDisturbance();
            }
            EnterStep(ProcedureStep.Test1_PowerRamp, playChime: true);
        }

        private void EnterStep(ProcedureStep step, bool playChime)
        {
            _currentStep = step;
            var core = ReactorCore.Instance;

            switch (step)
            {
                case ProcedureStep.Tutorial1_Pumps:
                    _completedStepCount = 0;
                    core?.SetHazardChecksEnabled(false);
                    core?.ClearDisturbance();
                    StepTitle = "SAMOUCZEK 1/4 — POMPY CHŁODZĄCE";
                    NarrativeText = "Witaj na Bloku nr 4! Zanim ruszy test, poznaj pulpit. Dwa przełączniki POMPA 1 i POMPA 2 napędzają wodę chłodzącą rdzeń.";
                    ActionTaskText = "Przełącz podświetloną POMPĘ 2 (kliknij LPM/E lub przesuń w VR), aby ją włączyć.";
                    break;

                case ProcedureStep.Tutorial2_Valve:
                    _completedStepCount = 1;
                    core?.SetHazardChecksEnabled(false);
                    StepTitle = "SAMOUCZEK 2/4 — ZAWÓR CHŁODZIWA";
                    NarrativeText = "Czerwone koło ZAWÓR CHŁODZIWA reguluje przepływ wody (obniża TEMPERATURĘ). Uwaga: powyżej 78% rośnie też CIŚNIENIE!";
                    ActionTaskText = "Odkręć podświetlony ZAWÓR CHŁODZIWA powyżej 50% (LPM + ruch myszą / Scroll / ręka VR).";
                    break;

                case ProcedureStep.Tutorial3_PowerLever:
                    _completedStepCount = 2;
                    core?.SetHazardChecksEnabled(false);
                    StepTitle = "SAMOUCZEK 3/4 — DŹWIGNIA MOCY";
                    NarrativeText = "Duża DŹWIGNIA MOCY na środku steruje prętami kontrolnymi. W przód = większa MOC (MW) i więcej ciepła; do siebie = mniejsza MOC.";
                    ActionTaskText = "Popchnij podświetloną DŹWIGNIĘ MOCY lekko do przodu, aby ustawić MOC powyżej 1700 MW.";
                    break;

                case ProcedureStep.Tutorial4_SteamAndAZ5:
                    _completedStepCount = 3;
                    _steamVentedInTutorial = false;
                    core?.SetHazardChecksEnabled(false);
                    core?.ApplyPressureSpike(3.5f);
                    StepTitle = "SAMOUCZEK 4/4 — UPUST PARY I AZ-5";
                    NarrativeText = "Niebieski przycisk UPUST PARY zbija wysokie CIŚNIENIE. Czerwony AZ-5 wyłącza reaktor dopiero na koniec zmiany.";
                    ActionTaskText = "Wciśnij podświetlony przycisk UPUST PARY (po lewej), aby obniżyć ciśnienie i zacząć TEST!";
                    break;

                case ProcedureStep.Test1_PowerRamp:
                    _completedStepCount = 4;
                    _powerHoldTimer = 0f;
                    core?.ClearDisturbance();
                    core?.SetHazardChecksEnabled(true);
                    GameFlowManager.Instance?.StartCountdownTimer();
                    StepTitle = "TEST 1/4 — MOC TESTOWA";
                    NarrativeText = "Samouczek ukończony! Startuje zegar testu. Moskwa wymaga stabilnej mocy w przedziale 1650–2150 MW.";
                    ActionTaskText = "Ustaw DŹWIGNIĘ MOCY na 1650–2150 MW i utrzymaj przez 4 sekundy.";
                    break;

                case ProcedureStep.Test2_PumpFailure:
                    _completedStepCount = 5;
                    core?.ClearDisturbance();
                    core?.TripPump(0);
                    core?.SetDisturbance(0f, 6f, 0f);
                    StepTitle = "TEST 2/4 — AWARIA POMPY NR 1";
                    NarrativeText = "Alarm! Pompa nr 1 połknęła czapkę mechanika i stanęła! Temperatura rdzenia idzie w górę!";
                    ActionTaskText = "Przełącz POMPĘ 1 (wyłącz i włącz ponownie), aby ją zrestartować i zejść poniżej 530°C!";
                    break;

                case ProcedureStep.Test3_EnduranceTest:
                    _completedStepCount = 6;
                    core?.ClearDisturbance();
                    _hasActiveDisturbance = false;
                    _nextDisturbanceCooldown = 9f;
                    StepTitle = "TEST 3/4 — UTRZYMANIE STABILNOŚCI";
                    NarrativeText = "Dyrektor Diatłow twierdzi, że wykres jest 'za spokojny'! Utrzymaj wszystkie parametry w normie do końca czasu!";
                    ActionTaskText = "Reaguj na podświetlane kontrolki i utrzymuj TEMP., MOC oraz CIŚNIENIE w zielonej strefie.";
                    break;

                case ProcedureStep.Test4_FinalAZ5:
                    _completedStepCount = 7;
                    _hasActiveDisturbance = false;
                    _autoShutdownRemaining = 12f;
                    _autoVictoryTriggered = false;
                    core?.ClearDisturbance();
                    core?.ClearPumpTrip(0);
                    core?.ClearPumpTrip(1);
                    StepTitle = "TEST 4/4 — FINAŁ: PRZYCISK AZ-5";
                    NarrativeText = "CZAS TESTU DOBIEGŁ KOŃCA! Reaktor przetrwał próbę! Wciśnij czerwony przycisk AZ-5, aby zakończyć zmianę!";
                    ActionTaskText = "WCIŚNIJ PODŚWIETLONY PRZYCISK AZ-5 (lub utrzymaj stabilność 12 s do auto-wygaszenia)!";
                    break;
            }

            if (playChime)
            {
                OnStepAdvanced?.Invoke(step);
            }
        }

        private void UpdateCurrentStep(float dt)
        {
            var core = ReactorCore.Instance;
            if (core == null) return;

            switch (_currentStep)
            {
                case ProcedureStep.Tutorial1_Pumps:
                    bool p1 = core.IsPumpSwitchOn(0);
                    bool p2 = core.IsPumpSwitchOn(1);
                    ActionTaskText = $"• Pompa 1: {(p1 ? "WŁ." : "WŁĄCZ!")}   |   Pompa 2: {(p2 ? "OK!" : "KLIKNIJ POMPĘ 2!")}\n[Tab — pomiń samouczek]";
                    if (p1 && p2)
                        EnterStep(ProcedureStep.Tutorial2_Valve, playChime: true);
                    break;

                case ProcedureStep.Tutorial2_Valve:
                    ActionTaskText = $"Otwarcie zaworu: {(core.CoolantFlow * 100f):F0}% (cel: > 50%)\n[Tab — pomiń samouczek]";
                    if (core.CoolantFlow >= 0.48f)
                        EnterStep(ProcedureStep.Tutorial3_PowerLever, playChime: true);
                    break;

                case ProcedureStep.Tutorial3_PowerLever:
                    ActionTaskText = $"Aktualna MOC: {core.Power:F0} MW (cel: > 1700 MW)\n[Tab — pomiń samouczek]";
                    if (core.Power >= 1700f)
                        EnterStep(ProcedureStep.Tutorial4_SteamAndAZ5, playChime: true);
                    break;

                case ProcedureStep.Tutorial4_SteamAndAZ5:
                    ActionTaskText = $"Aktualne ciśnienie: {core.CoolantPressure:F1} MPa — wciśnij niebieski UPUST PARY!\n[Tab — pomiń samouczek]";
                    if (_steamVentedInTutorial)
                        EnterStep(ProcedureStep.Test1_PowerRamp, playChime: true);
                    break;

                case ProcedureStep.Test1_PowerRamp:
                    bool inTestBand = core.Power >= 1650f && core.Power <= 2150f;
                    _powerHoldTimer = inTestBand
                        ? _powerHoldTimer + dt
                        : Mathf.Max(0f, _powerHoldTimer - dt * 0.5f);

                    ActionTaskText = $"Ustaw DŹWIGNIĘ MOCY na 1650–2150 MW ({core.Power:F0} MW) — utrzymaj: {_powerHoldTimer:F1} / {PowerHoldRequiredSeconds:F0} s";
                    if (_powerHoldTimer >= PowerHoldRequiredSeconds)
                        EnterStep(ProcedureStep.Test2_PumpFailure, playChime: true);
                    break;

                case ProcedureStep.Test2_PumpFailure:
                    bool pump1Restarted = !core.IsPumpTripped(0) && core.IsPumpSwitchOn(0);
                    if (core.IsPumpTripped(0) && !core.IsPumpSwitchOn(0))
                        ActionTaskText = "Teraz przełącz POMPĘ 1 z powrotem na WŁĄCZONĄ, aby zakończyć restart!";
                    else if (!pump1Restarted)
                        ActionTaskText = "Przełącz podświetloną POMPĘ 1 (wyłącz i włącz ponownie)!";
                    else
                        ActionTaskText = $"Pompa 1 działa! Schłodź rdzeń poniżej 530°C (aktualnie: {core.CoreTemp:F0}°C).";

                    if (pump1Restarted && core.CoreTemp <= 530f)
                    {
                        core.ClearDisturbance();
                        EnterStep(ProcedureStep.Test3_EnduranceTest, playChime: true);
                    }
                    break;

                case ProcedureStep.Test3_EnduranceTest:
                    UpdateEnduranceDisturbances(dt);
                    if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsAZ5Unlocked)
                        EnterStep(ProcedureStep.Test4_FinalAZ5, playChime: true);
                    break;

                case ProcedureStep.Test4_FinalAZ5:
                    _autoShutdownRemaining = Mathf.Max(0f, _autoShutdownRemaining - dt);
                    ActionTaskText = $"WCIŚNIJ CZERWONY PRZYCISK AZ-5! (Auto-wygaszenie za {_autoShutdownRemaining:F0} s)";
                    if (!_autoVictoryTriggered && _autoShutdownRemaining <= 0f)
                    {
                        _autoVictoryTriggered = true;
                        _completedStepCount = 8;
                        GameFlowManager.Instance?.TriggerAutoVictory();
                    }
                    break;
            }
        }

        private void UpdateEnduranceDisturbances(float dt)
        {
            var core = ReactorCore.Instance;
            if (core == null) return;

            if (_hasActiveDisturbance)
            {
                _disturbanceTimer -= dt;
                bool resolvedEarly = false;
                if (_activeDisturbance == DisturbanceKind.Pump2Jam && !core.IsPumpTripped(1) && core.IsPumpSwitchOn(1))
                    resolvedEarly = true;
                else if (_activeDisturbance == DisturbanceKind.SteamPipeSpike && core.CoolantPressure <= 17.0f)
                    resolvedEarly = true;

                if (resolvedEarly || _disturbanceTimer <= 0f)
                    FinishActiveDisturbance();
            }
            else
            {
                _nextDisturbanceCooldown -= dt;
                if (_nextDisturbanceCooldown <= 0f)
                {
                    float remaining = GameFlowManager.Instance != null ? GameFlowManager.Instance.RemainingTime : 99f;
                    if (remaining > 8f) TriggerNextDisturbance();
                }
            }
        }

        private void TriggerNextDisturbance()
        {
            var core = ReactorCore.Instance;
            if (core == null) return;

            int count = Enum.GetValues(typeof(DisturbanceKind)).Length;
            int nextIndex = (_lastDisturbanceIndex + 1 + UnityEngine.Random.Range(0, count - 1)) % count;
            if (nextIndex == _lastDisturbanceIndex) nextIndex = (nextIndex + 1) % count;
            _lastDisturbanceIndex = nextIndex;

            _activeDisturbance = (DisturbanceKind)nextIndex;
            _hasActiveDisturbance = true;

            switch (_activeDisturbance)
            {
                case DisturbanceKind.KievPowerSurge:
                    _disturbanceTimer = 9f;
                    _disturbanceAlertText = "Kijów włączył czajniki — moc rośnie! Cofnij DŹWIGNIĘ MOCY!";
                    _disturbanceHighlight = ControlHighlightFlags.ControlRodLever;
                    core.SetDisturbance(+130f, 0f, 0f);
                    break;

                case DisturbanceKind.XenonDrop:
                    _disturbanceTimer = 9f;
                    _disturbanceAlertText = "Ksenon dusi rdzeń — moc spada! Popchnij DŹWIGNIĘ MOCY do przodu!";
                    _disturbanceHighlight = ControlHighlightFlags.ControlRodLever;
                    core.SetDisturbance(-120f, 0f, 0f);
                    break;

                case DisturbanceKind.SteamPipeSpike:
                    _disturbanceTimer = 8f;
                    _disturbanceAlertText = "Ciśnienie pary gwałtownie rośnie! Wciśnij UPUST PARY!";
                    _disturbanceHighlight = ControlHighlightFlags.PressureRelief;
                    core.ApplyPressureSpike(3.4f);
                    core.SetDisturbance(0f, 0f, 0.32f);
                    break;

                case DisturbanceKind.Pump2Jam:
                    _disturbanceTimer = 18f;
                    _disturbanceAlertText = "Pompa nr 2 przestała buczeć! Przełącz POMPĘ 2 (wyłącz i włącz)!";
                    _disturbanceHighlight = ControlHighlightFlags.Pump2;
                    core.TripPump(1);
                    core.SetDisturbance(0f, 6f, 0f);
                    break;

                case DisturbanceKind.HeatWave:
                    _disturbanceTimer = 9f;
                    _disturbanceAlertText = "Rdzeń grzeje jak samowar! Odkręć ZAWÓR CHŁODZIWA i zmniejsz lekko MOC!";
                    _disturbanceHighlight = ControlHighlightFlags.CoolantValve | ControlHighlightFlags.ControlRodLever;
                    core.SetDisturbance(0f, 14f, 0f);
                    break;
            }
        }

        private void FinishActiveDisturbance()
        {
            _hasActiveDisturbance = false;
            _disturbanceAlertText = string.Empty;
            _disturbanceHighlight = ControlHighlightFlags.None;
            _nextDisturbanceCooldown = UnityEngine.Random.Range(14f, 18f);
            ReactorCore.Instance?.ClearDisturbance();
            _disturbancesResolved++;
        }

        private void HandleSteamVented()
        {
            if (_currentStep == ProcedureStep.Tutorial4_SteamAndAZ5)
            {
                _steamVentedInTutorial = true;
            }
        }

        private void UpdateAlertAndHighlight()
        {
            var core = ReactorCore.Instance;
            if (core == null) return;

            if (!string.IsNullOrEmpty(_temporaryNotice))
            {
                ActiveAlertText = _temporaryNotice;
            }
            else if (core.IsHazardChecksEnabled && core.OutOfNormCount > 0)
            {
                ActiveAlertText = BuildParameterRescueHint(core);
            }
            else if (_hasActiveDisturbance && !string.IsNullOrEmpty(_disturbanceAlertText))
            {
                ActiveAlertText = _disturbanceAlertText;
            }
            else
            {
                ActiveAlertText = string.Empty;
            }

            HighlightedControls = DetermineHighlightFlags(core, out Color col);
            HighlightColor = col;
        }

        private string BuildParameterRescueHint(ReactorCore core)
        {
            var p = core.Parameters;
            if (p == null) return string.Empty;

            if (p.coolantPressure > p.coolantPressureSafe)
                return $"CIŚNIENIE ROŚNIE ({p.coolantPressure:F1} MPa)! Wciśnij UPUST PARY lub przykręć ZAWÓR!";
            if (core.IsPumpTripped(0))
                return "POMPA 1 ZACIĘTA! Przełącz wajchę POMPA 1 (wyłącz i włącz)!";
            if (core.IsPumpTripped(1))
                return "POMPA 2 ZACIĘTA! Przełącz wajchę POMPA 2 (wyłącz i włącz)!";
            if (p.coreTemp > p.coreTempSafeMax)
                return $"TEMPERATURA ZA WYSOKA ({p.coreTemp:F0}°C)! Odkręć ZAWÓR CHŁODZIWA i zmniejsz MOC!";
            if (p.power > p.powerSafeMax)
                return $"MOC ZA WYSOKA ({p.power:F0} MW)! Cofnij DŹWIGNIĘ MOCY do siebie!";
            if (p.power < p.powerSafeMin)
                return $"MOC ZA NISKA ({p.power:F0} MW)! Popchnij DŹWIGNIĘ MOCY do przodu!";
            if (p.coreTemp < p.coreTempSafeMin)
                return $"RDZEŃ ZA ZIMNY ({p.coreTemp:F0}°C)! Zwiększ MOC lub przykręć ZAWÓR!";

            return "UWAGA: Parametry poza normą!";
        }

        private ControlHighlightFlags DetermineHighlightFlags(ReactorCore core, out Color color)
        {
            // Kolor poświaty: pilny alarm = jaskrawopomarańczowy/czerwony, ciśnienie/chłodziwo = cyjan/bursztyn, samouczek = złoty
            if (core.IsHazardChecksEnabled)
            {
                ControlHighlightFlags flags = ControlHighlightFlags.None;

                if (core.IsPumpTripped(0)) flags |= ControlHighlightFlags.Pump1;
                if (core.IsPumpTripped(1)) flags |= ControlHighlightFlags.Pump2;
                if (core.Parameters != null && core.Parameters.coolantPressure > core.Parameters.coolantPressureSafe)
                    flags |= ControlHighlightFlags.PressureRelief;
                if (core.Parameters != null && core.Parameters.coreTemp > core.Parameters.coreTempSafeMax)
                {
                    if (!core.IsPumpSwitchOn(0) && !core.IsPumpTripped(0)) flags |= ControlHighlightFlags.Pump1;
                    if (!core.IsPumpSwitchOn(1) && !core.IsPumpTripped(1)) flags |= ControlHighlightFlags.Pump2;
                    if (core.CoolantFlow < 0.72f) flags |= ControlHighlightFlags.CoolantValve;
                    flags |= ControlHighlightFlags.ControlRodLever;
                }
                if (core.IsPowerOutOfNorm)
                    flags |= ControlHighlightFlags.ControlRodLever;

                if (flags != ControlHighlightFlags.None)
                {
                    color = (flags == ControlHighlightFlags.PressureRelief)
                        ? new Color(0.25f, 0.92f, 1.0f)
                        : new Color(1.0f, 0.35f, 0.12f);
                    return flags;
                }
            }

            switch (_currentStep)
            {
                case ProcedureStep.Tutorial1_Pumps:
                    color = new Color(1f, 0.85f, 0.22f);
                    return !core.IsPumpSwitchOn(0) ? ControlHighlightFlags.Pump1 : ControlHighlightFlags.Pump2;

                case ProcedureStep.Tutorial2_Valve:
                    color = new Color(0.25f, 0.92f, 1.0f);
                    return ControlHighlightFlags.CoolantValve;

                case ProcedureStep.Tutorial3_PowerLever:
                    color = new Color(1f, 0.85f, 0.22f);
                    return ControlHighlightFlags.ControlRodLever;

                case ProcedureStep.Tutorial4_SteamAndAZ5:
                    color = new Color(0.25f, 0.92f, 1.0f);
                    return ControlHighlightFlags.PressureRelief;

                case ProcedureStep.Test1_PowerRamp:
                    color = new Color(1f, 0.85f, 0.22f);
                    return ControlHighlightFlags.ControlRodLever;

                case ProcedureStep.Test2_PumpFailure:
                    color = new Color(1f, 0.35f, 0.12f);
                    return ControlHighlightFlags.Pump1;

                case ProcedureStep.Test3_EnduranceTest:
                    color = new Color(1f, 0.65f, 0.15f);
                    return _hasActiveDisturbance ? _disturbanceHighlight : ControlHighlightFlags.None;

                case ProcedureStep.Test4_FinalAZ5:
                    color = new Color(1f, 0.18f, 0.12f);
                    return ControlHighlightFlags.AZ5;

                default:
                    color = Color.yellow;
                    return ControlHighlightFlags.None;
            }
        }

        public bool IsControlHighlighted(ControlHighlightTarget target)
        {
            switch (target)
            {
                case ControlHighlightTarget.Pump1: return (HighlightedControls & ControlHighlightFlags.Pump1) != 0;
                case ControlHighlightTarget.Pump2: return (HighlightedControls & ControlHighlightFlags.Pump2) != 0;
                case ControlHighlightTarget.CoolantValve: return (HighlightedControls & ControlHighlightFlags.CoolantValve) != 0;
                case ControlHighlightTarget.ControlRodLever: return (HighlightedControls & ControlHighlightFlags.ControlRodLever) != 0;
                case ControlHighlightTarget.PressureRelief: return (HighlightedControls & ControlHighlightFlags.PressureRelief) != 0;
                case ControlHighlightTarget.AZ5: return (HighlightedControls & ControlHighlightFlags.AZ5) != 0;
                default: return false;
            }
        }

        public void ShowTemporaryNotice(string message, float duration = 4.5f)
        {
            _temporaryNotice = message;
            _temporaryNoticeTimer = duration;
            OnNoticeTriggered?.Invoke(message);
        }

        public void NotifyEarlyAZ5Press()
        {
            ShowTemporaryNotice("TOWARZYSZU! Jeszcze nie koniec zmiany! Dyrektor Diatłow nie pozwala naciskać AZ-5 przed czasem!", 4.5f);
        }
    }
}
