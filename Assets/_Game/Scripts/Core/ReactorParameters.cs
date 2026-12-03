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
        public float coreTemp = 300f;

        [Tooltip("Temperatura startowa (reset po restarcie gry)")]
        public float coreTempStart = 300f;

        [Tooltip("Temperatura eksplozji — game over")]
        public float coreTempMax = 1000f;

        [Tooltip("Górna granica bezpiecznego zakresu (zielona strefa)")]
        public float coreTempSafeMax = 450f;

        [Tooltip("Dolna granica bezpiecznego zakresu")]
        public float coreTempSafeMin = 200f;

        [Header("=== MOC REAKTORA ===")]
        [Tooltip("Aktualna moc w MW")]
        public float power = 1600f;

        [Tooltip("Moc startowa")]
        public float powerStart = 1600f;

        [Tooltip("Maksymalna moc reaktora")]
        public float powerMax = 3200f;

        [Tooltip("Minimalna moc (poniżej → niestabilność)")]
        public float powerMin = 200f;

        [Tooltip("Bezpieczny zakres mocy — górna granica")]
        public float powerSafeMax = 2400f;

        [Tooltip("Bezpieczny zakres mocy — dolna granica")]
        public float powerSafeMin = 800f;

        [Header("=== CIŚNIENIE CHŁODZIWA ===")]
        [Tooltip("Aktualne ciśnienie chłodziwa w MPa")]
        public float coolantPressure = 15.7f;

        [Tooltip("Ciśnienie startowe")]
        public float coolantPressureStart = 15.7f;

        [Tooltip("Ciśnienie przy którym następuje eksplozja")]
        public float coolantPressureMax = 25f;

        [Tooltip("Górna granica bezpiecznego ciśnienia")]
        public float coolantPressureSafe = 18f;

        [Header("=== POMPY CHŁODZĄCE ===")]
        [Range(0, 4)]
        [Tooltip("Liczba aktywnych pomp chłodzących")]
        public int activeCoolantPumps = 2;

        [Range(0, 4)]
        [Tooltip("Liczba aktywnych pomp na starcie (reset po restarcie gry)")]
        public int activeCoolantPumpsStart = 2;

        [Tooltip("Przepływ chłodziwa (0 = brak, 1 = pełny)")]
        [Range(0f, 1f)]
        public float coolantFlowRate = 1f;

        [Header("=== WSPÓŁCZYNNIKI SYMULACJI ===")]
        [Tooltip("Szybkość wzrostu temperatury przy pełnej mocy (°C/s) — przy 50% mocy daje 60°C/s")]
        public float heatRateMultiplier = 120f;

        [Tooltip("Skuteczność chłodzenia na pompę (°C/s) — 2 pompy po 30 dają 60°C/s")]
        public float coolRatePerPump = 30f;

        [Tooltip("Szybkość zmiany mocy reaktora (MW/s)")]
        public float powerChangeRate = 400f;

        /// <summary>
        /// Resetuje wszystkie wartości do stanu startowego.
        /// </summary>
        public void ResetToStart()
        {
            coreTemp        = coreTempStart;
            power           = powerStart;
            coolantPressure = coolantPressureStart;
            activeCoolantPumps = activeCoolantPumpsStart;
            coolantFlowRate = 1f;
        }
    }
}
