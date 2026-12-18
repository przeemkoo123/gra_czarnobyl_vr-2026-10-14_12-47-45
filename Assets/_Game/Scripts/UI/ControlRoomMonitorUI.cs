using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Zarządza dwoma radzieckimi terminalami CRT z lat 80. w pokoju sterowni:
    /// - Lewy terminal: samouczek, lista etapów, instrukcje z centrali i alarmy ratunkowe.
    /// - Prawy terminal: zegar testu, parametry rdzenia, pasek zagrożenia wybuchem z odliczaniem sekund i status pomp.
    /// </summary>
    public class ControlRoomMonitorUI : MonoBehaviour
    {
        [Header("Referencje lewego monitora (Instrukcje)")]
        [SerializeField] private TMP_Text _stepHeaderText;
        [SerializeField] private TMP_Text _narrativeText;
        [SerializeField] private TMP_Text _actionTaskText;
        [SerializeField] private TMP_Text _checklistText;
        [SerializeField] private Image _alertBannerBg;
        [SerializeField] private TMP_Text _alertBannerText;

        [Header("Referencje prawego monitora (Parametry)")]
        [SerializeField] private TMP_Text _timerHeaderText;
        [SerializeField] private TMP_Text _tempValueText;
        [SerializeField] private Image _tempFillBar;
        [SerializeField] private TMP_Text _powerValueText;
        [SerializeField] private Image _powerFillBar;
        [SerializeField] private TMP_Text _pressureValueText;
        [SerializeField] private Image _pressureFillBar;
        [SerializeField] private TMP_Text _instabilityText;
        [SerializeField] private Image _instabilityFillBar;
        [SerializeField] private TMP_Text _devicesStatusText;

        private static readonly Color PhosphorGreen = new Color(0.28f, 0.96f, 0.44f, 1f);
        private static readonly Color SovietAmber = new Color(1.0f, 0.74f, 0.18f, 1f);
        private static readonly Color AlarmRed = new Color(1.0f, 0.24f, 0.18f, 1f);
        private static readonly Color TubeCyan = new Color(0.35f, 0.94f, 1.0f, 1f);

        private void Update()
        {
            UpdateLeftMonitor();
            UpdateRightMonitor();
        }

        private void UpdateLeftMonitor()
        {
            var proc = ReactorProcedureManager.Instance;
            if (proc == null) return;

            if (_stepHeaderText != null) _stepHeaderText.text = proc.StepTitle;
            if (_narrativeText != null) _narrativeText.text = proc.NarrativeText;
            if (_actionTaskText != null) _actionTaskText.text = proc.ActionTaskText;

            if (_checklistText != null)
            {
                int cur = proc.StepNumber;
                string[] labels =
                {
                    "1. [SAMOUCZEK] Pompy chłodzące (POMPA 2)",
                    "2. [SAMOUCZEK] Zawór chłodziwa (> 50%)",
                    "3. [SAMOUCZEK] Dźwignia mocy (> 1700 MW)",
                    "4. [SAMOUCZEK] Upust pary i AZ-5",
                    "5. [TEST] Ustawienie mocy 1650–2150 MW",
                    "6. [TEST] Restart uszkodzonej Pompy 1",
                    "7. [TEST] Przetrwanie testu (norma do 00:00)",
                    "8. [FINAŁ] Wygaszenie reaktora AZ-5"
                };

                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < labels.Length; i++)
                {
                    int stepNum = i + 1;
                    if (stepNum < cur || proc.CompletedStepCount >= 8)
                        sb.Append("<color=#55EE77>[OK] ");
                    else if (stepNum == cur)
                        sb.Append("<color=#FFD455>[>>] ");
                    else
                        sb.Append("<color=#6A826E>[  ] ");

                    sb.Append(labels[i]).Append("</color>\n");
                }
                _checklistText.text = sb.ToString();
            }

            if (_alertBannerBg != null && _alertBannerText != null)
            {
                string alert = proc.ActiveAlertText;
                if (!string.IsNullOrEmpty(alert))
                {
                    bool flash = Mathf.PingPong(Time.time * 4f, 1f) > 0.35f;
                    _alertBannerBg.color = flash
                        ? new Color(0.75f, 0.12f, 0.10f, 0.95f)
                        : new Color(0.45f, 0.08f, 0.06f, 0.95f);
                    _alertBannerText.color = Color.white;
                    _alertBannerText.text = "ALARM: " + alert;
                }
                else if (proc.IsInTutorial)
                {
                    _alertBannerBg.color = new Color(0.14f, 0.22f, 0.08f, 0.92f);
                    _alertBannerText.color = SovietAmber;
                    _alertBannerText.text = "TRYB SZKOLENIOWY: REAKTOR ZABEZPIECZONY PRZED WYBUCHEM";
                }
                else
                {
                    _alertBannerBg.color = new Color(0.06f, 0.20f, 0.10f, 0.92f);
                    _alertBannerText.color = PhosphorGreen;
                    _alertBannerText.text = "SYSTEM ЭВМ-86: WSZYSTKIE PARAMETRY W NORMIE";
                }
            }
        }

        private void UpdateRightMonitor()
        {
            var core = ReactorCore.Instance;
            var flow = GameFlowManager.Instance;
            if (core == null || core.Parameters == null) return;

            var p = core.Parameters;

            // Czas testu
            if (_timerHeaderText != null && flow != null)
            {
                if (flow.IsGameEnded)
                {
                    _timerHeaderText.color = flow.State == GameFlowManager.GameState.Victory ? TubeCyan : AlarmRed;
                    _timerHeaderText.text = flow.State == GameFlowManager.GameState.Victory
                        ? "WYNIK: TEST ZALICZONY!"
                        : "WYNIK: EKSPLOZJA RDZENIA!";
                }
                else if (!flow.IsCountdownStarted)
                {
                    _timerHeaderText.color = SovietAmber;
                    _timerHeaderText.text = "SAMOUCZEK W TOKU — POZNAJ PULPIT";
                }
                else if (flow.IsAZ5Unlocked)
                {
                    _timerHeaderText.color = AlarmRed;
                    _timerHeaderText.text = "CZAS 00:00 — WCIŚNIJ AZ-5!";
                }
                else
                {
                    TimeSpan ts = TimeSpan.FromSeconds(flow.RemainingTime);
                    _timerHeaderText.color = flow.RemainingTime <= 25f ? SovietAmber : PhosphorGreen;
                    _timerHeaderText.text = $"CZAS TESTU: {ts.Minutes:D2}:{ts.Seconds:D2}";
                }
            }

            // 1. Temperatura
            if (_tempValueText != null)
            {
                _tempValueText.color = core.IsTempOutOfNorm ? AlarmRed : PhosphorGreen;
                _tempValueText.text = $"TEMPERATURA: {p.coreTemp:F0}°C   [norma {p.coreTempSafeMin:F0}–{p.coreTempSafeMax:F0}°C]";
            }
            if (_tempFillBar != null)
            {
                _tempFillBar.fillAmount = Mathf.Clamp01(p.coreTemp / Mathf.Max(1f, p.coreTempMax));
                _tempFillBar.color = core.IsTempOutOfNorm ? AlarmRed : (p.coreTemp > p.coreTempSafeMax * 0.85f ? SovietAmber : PhosphorGreen);
            }

            // 2. Moc
            if (_powerValueText != null)
            {
                _powerValueText.color = core.IsPowerOutOfNorm ? AlarmRed : PhosphorGreen;
                _powerValueText.text = $"MOC RDZENIA: {p.power:F0} MW   [norma {p.powerSafeMin:F0}–{p.powerSafeMax:F0} MW]";
            }
            if (_powerFillBar != null)
            {
                _powerFillBar.fillAmount = Mathf.Clamp01(p.power / Mathf.Max(1f, p.powerMax));
                _powerFillBar.color = core.IsPowerOutOfNorm ? AlarmRed : PhosphorGreen;
            }

            // 3. Ciśnienie
            if (_pressureValueText != null)
            {
                _pressureValueText.color = core.IsPressureOutOfNorm ? AlarmRed : PhosphorGreen;
                _pressureValueText.text = $"CIŚNIENIE: {p.coolantPressure:F1} MPa   [norma {p.coolantPressureSafeMin:F0}–{p.coolantPressureSafe:F1} MPa]";
            }
            if (_pressureFillBar != null)
            {
                _pressureFillBar.fillAmount = Mathf.Clamp01(p.coolantPressure / Mathf.Max(1f, p.coolantPressureMax));
                _pressureFillBar.color = core.IsPressureOutOfNorm ? AlarmRed : (p.coolantPressure > p.coolantPressureSafe * 0.9f ? SovietAmber : TubeCyan);
            }

            // 4. Zagrożenie wybuchem + czas na reakcję
            float instab = core.Instability;
            float secLeft = core.EstimatedSecondsToMeltdown;
            if (_instabilityText != null)
            {
                _instabilityText.color = instab > 0.6f ? AlarmRed : (instab > 0.15f || secLeft >= 0f ? SovietAmber : PhosphorGreen);
                string eta = secLeft >= 0f ? $"  (WYBUCH ZA ~{Mathf.CeilToInt(secLeft)} s!)" : "";
                _instabilityText.text = $"ZAGROŻENIE WYBUCHEM: {(instab * 100f):F0}%{eta}";
            }
            if (_instabilityFillBar != null)
            {
                _instabilityFillBar.fillAmount = instab;
                _instabilityFillBar.color = instab > 0.6f ? AlarmRed : (instab > 0.15f ? SovietAmber : PhosphorGreen);
            }

            // 5. Status urządzeń
            if (_devicesStatusText != null)
            {
                string p1 = core.IsPumpTripped(0) ? "<color=#FF4433>AWARIA</color>" : (core.IsPumpSwitchOn(0) ? "<color=#55EE77>WŁ.</color>" : "<color=#FFAA33>WYŁ.</color>");
                string p2 = core.IsPumpTripped(1) ? "<color=#FF4433>AWARIA</color>" : (core.IsPumpSwitchOn(1) ? "<color=#55EE77>WŁ.</color>" : "<color=#FFAA33>WYŁ.</color>");
                string valveColor = core.CoolantFlow > p.intenseCoolingThreshold ? "#FFAA33" : "#77EEAA";
                _devicesStatusText.text =
                    $"POMPA 1: {p1}   |   POMPA 2: {p2}   |   ZAWÓR: <color={valveColor}>{(core.CoolantFlow * 100f):F0}%</color>\n" +
                    "PC: [LPM/E] przycisk/pompa · [LPM+Mysz/Scroll] wajcha/zawór";
            }
        }
    }
}
