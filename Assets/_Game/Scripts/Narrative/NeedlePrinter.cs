using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace ChernobylVR.Narrative
{
    /// <summary>
    /// Obsługuje radziecką drukarkę igłową w sterowni.
    /// Okresowo lub na żądanie drukuje absurdalne polecenia z centrali partii.
    /// </summary>
    public class NeedlePrinter : MonoBehaviour
    {
        public static NeedlePrinter Instance { get; private set; }

        [Header("Komponenty drukarki")]
        [Tooltip("Punkt, z którego wysuwa się taśma papieru")]
        [SerializeField] private Transform _paperSpawnPoint;

        [Tooltip("Prefab papieru z tekstem (np. prosty arkusz z TextMeshPro)")]
        [SerializeField] private GameObject _paperSheetPrefab;

        [Tooltip("Dźwięk terkotu igieł drukarki")]
        [SerializeField] private AudioSource _printSound;

        [Header("Polecenia z Centrali Partii (Kolejka)")]
        [TextArea(2, 4)]
        [SerializeField] private List<string> _partyOrders = new List<string>()
        {
            "TOWARZYSZU!\nZmniejszyć moc o 200 MW. Miasto Kijów zaczyna wieczorny pochód proletariatu.",
            "PILNE Z GÓRY:\nWskaźnik 3.6 rentgena to norma zakładowa. Nie panikować, pracować dalej.",
            "DYREKTYWA BHP:\nWodę kapiącą na tablicę rozdzielczą przetrzeć szmatą bawełnianą.",
            "TEST TURBINY:\nUtrzymać ciśnienie chłodziwa. Po zakończeniu procedury wcisnąć przycisk AZ-5."
        };

        [Header("Timing")]
        [SerializeField] private float _firstPrintDelay = 15f;
        [SerializeField] private float _intervalBetweenPrints = 60f;

        private int _orderIndex = 0;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            StartCoroutine(PrintRoutine());
        }

        private IEnumerator PrintRoutine()
        {
            yield return new WaitForSeconds(_firstPrintDelay);

            while (_orderIndex < _partyOrders.Count)
            {
                PrintNextOrder();
                yield return new WaitForSeconds(_intervalBetweenPrints);
            }
        }

        /// <summary>
        /// Wywołaj aby wymusić natychmiastowy wydruk określonej wiadomości.
        /// </summary>
        public void PrintMessage(string message)
        {
            StartCoroutine(DoPrintAnimation(message));
        }

        public void PrintNextOrder()
        {
            if (_partyOrders.Count == 0) return;

            string text = _partyOrders[_orderIndex % _partyOrders.Count];
            _orderIndex++;
            PrintMessage(text);
        }

        private IEnumerator DoPrintAnimation(string text)
        {
            if (_printSound != null) _printSound.Play();

            // Jeśli jest prefab papieru, instancjonujemy go przy wylocie
            if (_paperSheetPrefab != null && _paperSpawnPoint != null)
            {
                GameObject paper = Instantiate(_paperSheetPrefab, _paperSpawnPoint.position, _paperSpawnPoint.rotation);
                
                // Ustaw tekst na papierze
                var tmp = paper.GetComponentInChildren<TextMeshPro>();
                if (tmp != null)
                {
                    tmp.text = text;
                }
            }

            Debug.Log($"[DRUKARKA IGŁOWA]:\n{text}");
            yield return null;
        }
    }
}
