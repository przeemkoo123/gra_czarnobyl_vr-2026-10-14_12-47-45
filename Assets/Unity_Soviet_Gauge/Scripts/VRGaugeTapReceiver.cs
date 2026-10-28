using UnityEngine;

namespace ChernobylVR.Instruments
{
    /// <summary>
    /// Odbiornik fizycznych uderzeń dłoni VR w manometr.
    /// Wymaga Collidera (BoxCollider lub MeshCollider z triggerem lub kolizją fizyczną)
    /// umieszczonego na obudowie lub szybce (Gauge_Glass).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class VRGaugeTapReceiver : MonoBehaviour
    {
        [Tooltip("Referencja do głównego kontrolera manometru (jeśli puste, szuka w rodzicu)")]
        [SerializeField] private AnalogGaugeController gaugeController;

        [Tooltip("Minimalna prędkość uderzenia, aby uznać je za puknięcie")]
        [SerializeField] private float minHitVelocity = 0.35f;

        [Tooltip("Tag obiektów rąk gracza (np. 'PlayerHand' lub 'GameController')")]
        [SerializeField] private string handTag = "PlayerHand";

        private float lastTapTime = 0f;
        private const float Cooldown = 0.25f;

        private void Awake()
        {
            if (gaugeController == null)
            {
                gaugeController = GetComponentInParent<AnalogGaugeController>();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryHandleTap(other.gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude >= minHitVelocity)
            {
                TryHandleTap(collision.gameObject);
            }
        }

        private void TryHandleTap(GameObject hittingObject)
        {
            if (Time.time - lastTapTime < Cooldown) return;

            // Sprawdzamy tag lub obecność komponentów dłoni VR
            string objName = hittingObject.name.ToLower();
            string parentName = hittingObject.transform.parent != null ? hittingObject.transform.parent.name.ToLower() : "";
            bool isHand = string.IsNullOrEmpty(handTag) || 
                          hittingObject.CompareTag(handTag) || 
                          objName.Contains("hand") || 
                          objName.Contains("controller") ||
                          parentName.Contains("hand") ||
                          parentName.Contains("controller");
            if (isHand && gaugeController != null)
            {
                lastTapTime = Time.time;
                gaugeController.TapGlass();
            }
        }
    }
}
