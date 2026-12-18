using UnityEngine;

namespace ChernobylVR.Core
{
    /// <summary>
    /// ScriptableObject przechowujący wszystkie parametry reaktora.
    /// Tworzy się przez: Assets → Create → ChernobylVR → Reactor Parameters
    /// Można edytować wartości w Inspector podczas Play Mode (live tuning).
    /// </summary>
    [CreateAssetMenu(fileName = "ReactorParameters", menuName = "ChernobylVR/Reactor Parameters")]
    public class ReactorParameters : ScriptableObject
    {
        [Header("=== TEMPERATURA RDZENIA ===")]
        [Tooltip("Aktualna temperatura rdzenia w °C")]
        public float coreTemp = 280f;

        [Tooltip("Temperatura startowa (reset po restarcie gry)")]
        public float coreTempStart = 280f;

        [Tooltip("Temperatura eksplozji — game over")]
        public float coreTempMax = 950f;

        [Tooltip("Górna granica bezpiecznego zakresu (zielona strefa)")]
        public float coreTempSafeMax = 550f;

        [Tooltip("Dolna granica bezpiecznego zakresu")]
        public float coreTempSafeMin = 200f;

        [Header("=== MOC REAKTORA ===")]
        [Tooltip("Aktualna moc w MW")]
        public float power = 1200f;

        [Tooltip("Moc startowa")]
        public float powerStart = 1200f;

        [Tooltip("Maksymalna moc reaktora")]
        public float powerMax = 3200f;

        [Tooltip("Minimalna moc (poniżej → niestabilność)")]
        public float powerMin = 200f;

        [Tooltip("Bezpieczny zakres mocy — górna granica")]
        public float powerSafeMax = 2200f;

        [Tooltip("Bezpieczny zakres mocy — dolna granica")]
        public float powerSafeMin = 1000f;

        [Header("=== CIŚNIENIE CHŁODZIWA ===")]
        [Tooltip("Aktualne ciśnienie chłodziwa w MPa")]
        public float coolantPressure = 14.5f;

        [Tooltip("Ciśnienie startowe")]
        public float coolantPressureStart = 14.5f;

        [Tooltip("Dolna granica bezpiecznego ciśnienia (MPa)")]
        public float coolantPressureSafeMin = 10.0f;

        [Tooltip("Ciśnienie przy którym następuje eksplozja")]
        public float coolantPressureMax = 24.5f;

        [Tooltip("Górna granica bezpiecznego ciśnienia")]
        public float coolantPressureSafe = 18.5f;

        [Header("=== POMPY CHŁODZĄCE ===")]
        [Range(0, 4)]
        [Tooltip("Liczba aktywnych pomp chłodzących")]
        public int activeCoolantPumps = 1;

        [Range(0, 4)]
        [Tooltip("Liczba aktywnych pomp na starcie (reset po restarcie gry)")]
        public int activeCoolantPumpsStart = 1;

        [Tooltip("Przepływ chłodziwa (0 = brak, 1 = pełny)")]
        [Range(0f, 1f)]
        public float coolantFlowRate = 0.0f;

        [Header("=== WSPÓŁCZYNNIKI SYMULACJI ===")]
        [Tooltip("Szybkość wzrostu temperatury przy pełnej mocy (°C/s)")]
        public float heatRateMultiplier = 76f;

        [Tooltip("Skuteczność chłodzenia na pompę (°C/s)")]
        public float coolRatePerPump = 34f;

        [Tooltip("Szybkość zmiany mocy reaktora (MW/s)")]
        public float powerChangeRate = 320f;

        [Header("=== KOMPROMIS CHŁODZENIE vs CIŚNIENIE ===")]
        [Tooltip("Próg przepływu chłodziwa (0..1), powyżej którego ciśnienie zaczyna rosnąć")]
        [Range(0.5f, 0.95f)]
        public float intenseCoolingThreshold = 0.78f;

        [Tooltip("Tempo wzrostu ciśnienia (MPa/s) przy 100% otwarcia zaworu")]
        public float intenseCoolingPressureRate = 1.6f;

        [Header("=== SYSTEM NIESTABILNOŚCI (PRZEGRZANIE / WYBUCH) ===")]
        [Tooltip("Przyrost niestabilności na sekundę za każdy parametr poza normą (~0.055 = ~18 s tolerancji)")]
        public float instabilityRisePerParam = 0.055f;

        [Tooltip("Tempo spadku niestabilności na sekundę gdy wszystkie parametry są w normie")]
        public float instabilityDecayRate = 0.09f;

        /// <summary>
        /// Resetuje wszystkie wartości do stanu startowego.
        /// </summary>
        public void ResetToStart()
        {
            coreTemp = coreTempStart;
            power = powerStart;
            coolantPressure = coolantPressureStart;
            activeCoolantPumps = activeCoolantPumpsStart;
            coolantFlowRate = 0.0f;
        }
    }
}
