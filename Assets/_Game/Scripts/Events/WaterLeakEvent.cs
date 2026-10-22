using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.Events
{
    /// <summary>
    /// ZDARZENIE: Woda kapie na kable.
    /// Gracz musi chwycić szmatkę (HVRGrabbable) i przeciągnąć przez TriggerZone.
    /// 
    /// Setup w scenie:
    /// 1. GameObject z tym skryptem + ParticleSystem (krople wody) + AudioSource (kapanie)
    /// 2. Dziecko "WipeZone" z BoxCollider (trigger) — gracz musi tu wytrzeć szmatką
    /// 3. Osobny GameObject "Szmata" z HVRGrabbable + tag "Rag"
    /// </summary>
    public class WaterLeakEvent : ReactorEvent
    {
        [Header("Konfiguracja wycieku")]
        [SerializeField] private Collider _wipeZone;    // trigger zone na kablach
        [SerializeField] private ParticleSystem _spark; // iskry gdy woda na kablach

        [Tooltip("Ile razy gracz musi przetrzeć szmatkę po kablach")]
        [SerializeField] private int _wipesRequired = 3;

        private int _wipeCount = 0;
        private bool _ragInZone = false;

        void OnEnable()
        {
            _wipeCount = 0;
            _spark?.Play();

            // Reaktor trochę szybciej się nagrzewa podczas wycieku
            if (ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null)
                ReactorCore.Instance.Parameters.heatRateMultiplier *= 1.3f;
        }

        void OnDisable()
        {
            // Przywróć normalny współczynnik nagrzewania
            if (ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null)
                ReactorCore.Instance.Parameters.heatRateMultiplier /= 1.3f;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Rag"))
            {
                _ragInZone = true;
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Rag") && _ragInZone)
            {
                _ragInZone = false;
                _wipeCount++;
                Debug.Log($"[WaterLeak] Przetarcie {_wipeCount}/{_wipesRequired}");

                if (_wipeCount >= _wipesRequired)
                {
                    _spark?.Stop();
                    Resolve();
                }
            }
        }
    }
}
