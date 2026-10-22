using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Obsługuje płynne ściemnianie ekranu (Fade to Black) w goglach VR w URP.
    /// Bazuje na lekkim Canvasie UI bez fizyki (zero kolizji z głową/rękami),
    /// gwarantując 100% brak drgań i pełne pokrycie obu oczu.
    /// </summary>
    public class VRScreenFader : MonoBehaviour
    {
        public static VRScreenFader Instance { get; private set; }

        [Header("Konfiguracja odległości i wielkości w VR")]
        [Tooltip("Odległość Canvasa od oczu w metrach (rekomendowane 0.8m - 1.0m dla ergonomii optyki VR)")]
        [SerializeField] private float _canvasDistance = 0.85f;

        [Tooltip("Rozmiar czcionki napisów końcowych")]
        [SerializeField] private float _fontSize = 20f;

        [Tooltip("Odstępy między liniami tekstu")]
        [SerializeField] private float _lineSpacing = 12f;

        [Tooltip("Szerokość i wysokość obszaru tekstu")]
        [SerializeField] private Vector2 _textBoxSize = new Vector2(950f, 550f);

        private Canvas _fadeCanvas;
        private CanvasGroup _canvasGroup;
        private Image _blackImage;
        private TextMeshProUGUI _creditsText;
        private Coroutine _fadeCoroutine;

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }
        }

        void Start()
        {
            // Canvas jest tworzony wyłącznie na żądanie (on-demand) w momencie zakończenia gry,
            // dzięki czemu podczas normalnej rozgrywki (chodzenia, rozglądania się) nie istnieje
            // żaden dodatkowy obiekt obciążający kamerę VR.
        }

        private void SetupFadeCanvas()
        {
            if (_canvasGroup != null) return;

            Camera cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) return;

            // Tworzymy obiekt Canvasa przypięty do kamery VR (BEZ ŻADNYCH COLLIDERÓW)
            // Umieszczony w odległości _canvasDistance (ok. 85 cm), w idealnej płaszczyźnie ogniskowej soczewek VR
            GameObject canvasObj = new GameObject("VR_Fade_Canvas");
            canvasObj.layer = 5; // Layer: UI
            canvasObj.transform.SetParent(cam.transform, false);
            canvasObj.transform.localPosition = new Vector3(0f, 0f, _canvasDistance);
            canvasObj.transform.localRotation = Quaternion.identity;
            canvasObj.transform.localScale = Vector3.one * 0.0008f; // Skala UI dopasowana do VR

            _fadeCanvas = canvasObj.AddComponent<Canvas>();
            _fadeCanvas.renderMode = RenderMode.WorldSpace;
            _fadeCanvas.worldCamera = cam; // Kluczowe w VR: przypisanie kamery głównej gwarantuje projekcję stereo w obu oczach
            _fadeCanvas.sortingOrder = 32767; // Na samym wierzchu wszystkiego

            _canvasGroup = canvasObj.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            // Materiał czerni z ZTest Always — używamy natywnego shadera URP / Unlit,
            // który w 100% wspiera Single Pass Instanced w obu oczach gogli VR.
            Material alwaysOnTopMat = null;
            Shader fadeShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (fadeShader == null) fadeShader = Shader.Find("Unlit/Color");
            if (fadeShader == null) fadeShader = Shader.Find("UI/Default");

            if (fadeShader != null)
            {
                alwaysOnTopMat = new Material(fadeShader);
                alwaysOnTopMat.color = Color.black;
                if (alwaysOnTopMat.HasProperty("_BaseColor"))
                    alwaysOnTopMat.SetColor("_BaseColor", Color.black);
                if (alwaysOnTopMat.HasProperty("_ZTest"))
                    alwaysOnTopMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                if (alwaysOnTopMat.HasProperty("unity_GUIZTestMode"))
                    alwaysOnTopMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            // Czarna nakładka zakrywająca całe pole widzenia obu soczewek
            GameObject imgObj = new GameObject("BlackOverlay");
            imgObj.layer = 5;
            imgObj.transform.SetParent(canvasObj.transform, false);

            _blackImage = imgObj.AddComponent<Image>();
            _blackImage.color = Color.black;
            _blackImage.raycastTarget = false;
            if (alwaysOnTopMat != null) _blackImage.material = alwaysOnTopMat;

            RectTransform rt = _blackImage.rectTransform;
            rt.sizeDelta = new Vector2(8000f, 8000f); // Ogromna czarna płachta (ponad 6 metrów w przestrzeni VR)
            rt.anchoredPosition = Vector2.zero;

            // Tekst końcowy wyłaniający się z mroku
            GameObject textObj = new GameObject("CreditsText");
            textObj.layer = 5;
            textObj.transform.SetParent(canvasObj.transform, false);
            textObj.transform.localPosition = new Vector3(0f, 0f, -0.01f); // Lekko przed czernią

            _creditsText = textObj.AddComponent<TextMeshProUGUI>();
            _creditsText.alignment = TextAlignmentOptions.Center;
            _creditsText.fontSize = _fontSize;
            _creditsText.lineSpacing = _lineSpacing;
            _creditsText.textWrappingMode = TextWrappingModes.Normal;
            _creditsText.color = new Color(1f, 0.85f, 0.4f, 0f); // Bursztynowy, start z alpha 0
            _creditsText.raycastTarget = false;

            // ZTest Always dla tekstu napisów, aby żadna bryła 3D w pokoju nie przesłaniała napisów końcowych
            if (_creditsText.fontSharedMaterial != null)
            {
                Material textMat = new Material(_creditsText.fontSharedMaterial);
                if (textMat.HasProperty("unity_GUIZTestMode"))
                    textMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                if (textMat.HasProperty("_ZTest"))
                    textMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                _creditsText.fontMaterial = textMat;
            }

            RectTransform textRt = _creditsText.rectTransform;
            textRt.sizeDelta = _textBoxSize;
            textRt.anchoredPosition = Vector2.zero;

            canvasObj.SetActive(false);
        }

        /// <summary>
        /// Ściemnia ekran do czerni w czasie 'duration' sekund.
        /// </summary>
        public void FadeToBlack(float duration = 2.5f, string endMessage = "", Action onComplete = null)
        {
            if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = StartCoroutine(FadeRoutine(1f, duration, endMessage, onComplete));
        }

        /// <summary>
        /// Rozjaśnia ekran z czerni w czasie 'duration' sekund.
        /// </summary>
        public void FadeFromBlack(float duration = 2.5f, Action onComplete = null)
        {
            if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = StartCoroutine(FadeRoutine(0f, duration, "", onComplete));
        }

        private IEnumerator FadeRoutine(float targetAlpha, float duration, string message, Action onComplete)
        {
            if (_canvasGroup == null) SetupFadeCanvas();
            if (_canvasGroup == null) yield break;

            _canvasGroup.gameObject.SetActive(true);

            float startAlpha = _canvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            _canvasGroup.alpha = targetAlpha;

            if (targetAlpha <= 0.01f)
            {
                _canvasGroup.gameObject.SetActive(false);
            }

            // Płynne wyłonienie napisów po ściemnieniu
            if (!string.IsNullOrEmpty(message) && _creditsText != null)
            {
                _creditsText.text = message;
                float textElapsed = 0f;
                float textDuration = 1.5f;

                while (textElapsed < textDuration)
                {
                    textElapsed += Time.deltaTime;
                    float a = Mathf.Clamp01(textElapsed / textDuration);
                    _creditsText.color = new Color(1f, 0.85f, 0.4f, a);
                    yield return null;
                }
            }

            onComplete?.Invoke();
        }
    }
}
