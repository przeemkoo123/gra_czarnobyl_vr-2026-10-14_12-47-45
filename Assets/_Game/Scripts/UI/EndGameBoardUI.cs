using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using HurricaneVR.Framework.Core.UI;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Analogiczna plansza końca gry (Wygrana / Wybuch Reaktora) wyświetlana przed graczem w 3D (VR + PC).
    /// Zawiera humorystyczny raport z testu, statystyki oraz dwa interaktywne przyciski:
    /// ZAGRAJ PONOWNIE i WYJDŹ Z GRY (obsługiwane laserem VR HurricaneVR, myszką PC i klawiaturą).
    /// </summary>
    public class EndGameBoardUI : MonoBehaviour
    {
        public static EndGameBoardUI Instance { get; private set; }

        private Canvas _canvas;
        private GameObject _boardRoot;
        private Image _backdrop;
        private Image _panelBorder;
        private Image _panelBg;
        private Image _headerBar;

        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _bodyText;
        private TextMeshProUGUI _statsText;
        private TextMeshProUGUI _hintText;

        private Button _restartButton;
        private Button _quitButton;
        private Image _restartBg;
        private Image _quitBg;
        private RectTransform _restartRt;
        private RectTransform _quitRt;

        private bool _isShowing = false;
        private Color _restartNormalColor = new Color(0.14f, 0.52f, 0.25f, 1f);
        private Color _restartHoverColor = new Color(0.22f, 0.72f, 0.36f, 1f);
        private Color _quitNormalColor = new Color(0.55f, 0.18f, 0.18f, 1f);
        private Color _quitHoverColor = new Color(0.78f, 0.25f, 0.25f, 1f);
        private Material _alwaysOnTopUiMat;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            if (!_isShowing || _boardRoot == null || !_boardRoot.activeSelf) return;

            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            HandleDesktopPointerAndKeys();
        }

        public void ShowVictory(bool byAZ5)
        {
            EnsureBoardCreated();
            PositionBoardInFrontOfPlayer();

            Color accent = new Color(0.2f, 0.85f, 0.42f, 1f);
            _panelBorder.color = accent;
            _headerBar.color = new Color(0.08f, 0.28f, 0.14f, 1f);
            _titleText.color = new Color(0.55f, 1f, 0.65f, 1f);
            _titleText.text = "TEST ZAKOŃCZONY SUKCESEM!";
            _subtitleText.color = new Color(1f, 0.88f, 0.45f, 1f);
            _subtitleText.text = byAZ5
                ? "AWARYJNE WYGASZENIE AZ-5 WYKONANE WZOROWO"
                : "AUTOMATYCZNE WYGASZENIE BEZPIECZEŃSTWA ZAKOŃCZONE";

            _bodyText.text =
                "PILNY TELEGRAM Z MOSKWY:\n" +
                "Partia dziękuje za wzorową służbę na Bloku nr 4!\n" +
                "Promieniowanie wynosi dokładnie 3.6 R/h — ani dobrze, ani źle.\n" +
                "Towarzysz otrzymuje Order Przodownika Pracy oraz dodatkowy przydział mleka!\n" +
                "Do zobaczenia jutro o 6:00 rano.";

            _statsText.text = BuildStatsSummary(isVictory: true);
            ActivateBoard();
        }

        public void ShowMeltdown(string cause)
        {
            EnsureBoardCreated();
            PositionBoardInFrontOfPlayer();

            Color accent = new Color(0.95f, 0.22f, 0.18f, 1f);
            _panelBorder.color = accent;
            _headerBar.color = new Color(0.36f, 0.08f, 0.08f, 1f);
            _titleText.color = new Color(1f, 0.35f, 0.30f, 1f);
            _titleText.text = "KATASTROFA! REAKTOR WYBUCHŁ!";
            _subtitleText.color = new Color(1f, 0.78f, 0.35f, 1f);
            _subtitleText.text = "TEST ZAKOŃCZONY NIEPOWODZENIEM — EKSPLOZJA RDZENIA";

            string safeCause = string.IsNullOrEmpty(cause)
                ? "Parametry reaktora przekroczyły normy bezpieczeństwa."
                : cause;

            _bodyText.text =
                $"PRZYCZYNA AWARII:\n{safeCause}\n\n" +
                "RAPORT DYREKTORA DIATŁOWA:\n" +
                "\"Na dachu nie ma żadnego grafitu, bo to tylko efekt optyczny!\"\n" +
                "Dozymetr wskazuje 15 000 R/h. Zmiana została zakończona przedwcześnie.";

            _statsText.text = BuildStatsSummary(isVictory: false);
            ActivateBoard();
        }

        private string BuildStatsSummary(bool isVictory)
        {
            var flow = GameFlowManager.Instance;
            var core = ReactorCore.Instance;
            var proc = ReactorProcedureManager.Instance;

            float elapsed = flow != null ? flow.ElapsedTime : 0f;
            int min = Mathf.FloorToInt(elapsed / 60f);
            int sec = Mathf.FloorToInt(elapsed % 60f);

            float peakTemp = core != null ? core.PeakTemp : 0f;
            float peakPress = core != null ? core.PeakPressure : 0f;
            int vents = core != null ? core.SteamVentsUsed : 0;
            int restarts = core != null ? core.PumpRestartsCount : 0;
            int disturbances = proc != null ? proc.DisturbancesResolved : 0;
            string rad = isVictory ? "3.6 R/h" : "15 000 R/h";

            return $"Czas testu: {min:D2}:{sec:D2}   |   Maks. temp.: {peakTemp:F0}°C   |   Maks. ciśnienie: {peakPress:F1} MPa\n" +
                   $"Upusty pary: {vents}   |   Restarty pomp: {restarts}   |   Opanowane zdarzenia: {disturbances}   |   Dawka: {rad}";
        }

        private void ActivateBoard()
        {
            _isShowing = true;
            _boardRoot.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (HVRInputModule.Instance != null && _canvas != null)
            {
                HVRInputModule.Instance.AddCanvas(_canvas);
            }
        }

        private void PositionBoardInFrontOfPlayer()
        {
            Camera cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null || _boardRoot == null) return;

            Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.back;

            Vector3 pos = cam.transform.position + flatForward * 0.90f;
            pos.y = Mathf.Clamp(cam.transform.position.y - 0.04f, 1.05f, 1.85f);

            // Canvas renderuje przód na -forward, więc forward wskazuje od gracza w stronę planszy
            _boardRoot.transform.position = pos;
            _boardRoot.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }

        private void HandleDesktopPointerAndKeys()
        {
            Camera cam = Camera.main;
            Vector2 mousePos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

            bool hoverRestart = cam != null && _restartRt != null &&
                                RectTransformUtility.RectangleContainsScreenPoint(_restartRt, mousePos, cam);
            bool hoverQuit = cam != null && _quitRt != null &&
                             RectTransformUtility.RectangleContainsScreenPoint(_quitRt, mousePos, cam);

            if (_restartBg != null) _restartBg.color = hoverRestart ? _restartHoverColor : _restartNormalColor;
            if (_quitBg != null) _quitBg.color = hoverQuit ? _quitHoverColor : _quitNormalColor;

            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (clicked)
            {
                if (hoverRestart)
                {
                    OnRestartClicked();
                    return;
                }
                if (hoverQuit)
                {
                    OnQuitClicked();
                    return;
                }
            }

            if (Keyboard.current != null)
            {
                if (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
                {
                    OnRestartClicked();
                }
                else if (Keyboard.current.qKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    OnQuitClicked();
                }
            }
        }

        private void OnRestartClicked()
        {
            if (HVRInputModule.Instance != null && _canvas != null)
            {
                HVRInputModule.Instance.RemoveCanvas(_canvas);
            }
            GameFlowManager.Instance?.RestartGame();
        }

        private void OnQuitClicked()
        {
            GameFlowManager.Instance?.QuitGame();
        }

        private void EnsureBoardCreated()
        {
            if (_boardRoot != null) return;

            _boardRoot = new GameObject("EndGame_Board_Canvas");
            _boardRoot.layer = 5; // UI
            _boardRoot.transform.localScale = Vector3.one * 0.00105f;

            _alwaysOnTopUiMat = CreateAlwaysOnTopUiMaterial();

            _canvas = _boardRoot.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = Camera.main;
            _canvas.sortingOrder = 32700;

            _boardRoot.AddComponent<GraphicRaycaster>();
            RectTransform canvasRt = _boardRoot.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(1050f, 680f);

            // Ciemne tło za planszą
            _backdrop = CreatePanel(_boardRoot.transform, "Backdrop", new Vector2(4000f, 4000f),
                new Color(0.02f, 0.02f, 0.025f, 0.78f), Vector2.zero, _alwaysOnTopUiMat);

            // Ramka i główne tło
            _panelBorder = CreatePanel(_boardRoot.transform, "Border", new Vector2(960f, 620f),
                new Color(0.25f, 0.85f, 0.4f, 1f), Vector2.zero, _alwaysOnTopUiMat);
            _panelBg = CreatePanel(_panelBorder.transform, "Background", new Vector2(944f, 604f),
                new Color(0.07f, 0.09f, 0.08f, 0.96f), Vector2.zero, _alwaysOnTopUiMat);

            // Pasek nagłówka
            _headerBar = CreatePanel(_panelBg.transform, "HeaderBar", new Vector2(944f, 118f),
                new Color(0.08f, 0.25f, 0.14f, 1f), new Vector2(0f, 243f), _alwaysOnTopUiMat);

            _titleText = CreateTMP(_headerBar.transform, "Title", new Vector2(900f, 62f),
                new Vector2(0f, 18f), 42f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);

            _subtitleText = CreateTMP(_headerBar.transform, "Subtitle", new Vector2(900f, 36f),
                new Vector2(0f, -32f), 20f, FontStyles.Bold, Color.yellow, TextAlignmentOptions.Center);

            // Treść raportu
            _bodyText = CreateTMP(_panelBg.transform, "Body", new Vector2(880f, 235f),
                new Vector2(0f, 60f), 26f, FontStyles.Normal, new Color(0.92f, 0.95f, 0.90f, 1f), TextAlignmentOptions.Center);

            // Pasek statystyk
            Image statsBox = CreatePanel(_panelBg.transform, "StatsBox", new Vector2(890f, 82f),
                new Color(0.04f, 0.05f, 0.045f, 0.95f), new Vector2(0f, -94f), _alwaysOnTopUiMat);
            _statsText = CreateTMP(statsBox.transform, "StatsText", new Vector2(860f, 70f),
                new Vector2(0f, 0f), 21f, FontStyles.Normal, new Color(0.75f, 0.92f, 0.80f, 1f), TextAlignmentOptions.Center);

            // Przyciski
            (_restartButton, _restartBg, _restartRt) = CreateActionButton(
                _panelBg.transform, "RestartButton", "ZAGRAJ PONOWNIE",
                new Vector2(-210f, -205f), new Vector2(360f, 78f), _restartNormalColor, OnRestartClicked, _alwaysOnTopUiMat);

            (_quitButton, _quitBg, _quitRt) = CreateActionButton(
                _panelBg.transform, "QuitButton", "WYJDŹ Z GRY",
                new Vector2(210f, -205f), new Vector2(360f, 78f), _quitNormalColor, OnQuitClicked, _alwaysOnTopUiMat);

            _hintText = CreateTMP(_panelBg.transform, "Hint", new Vector2(900f, 36f),
                new Vector2(0f, -272f), 18f, FontStyles.Normal, new Color(0.68f, 0.74f, 0.70f, 1f), TextAlignmentOptions.Center);
            _hintText.text = "VR: wskaż przycisk kontrolerem i wciśnij Spust  |  PC: kliknij myszką lub wciśnij [R] / [Q]";

            _boardRoot.SetActive(false);
        }

        private static Material CreateAlwaysOnTopUiMaterial()
        {
            Shader uiShader = Shader.Find("UI/Default");
            if (uiShader == null) return null;
            Material mat = new Material(uiShader);
            if (mat.HasProperty("unity_GUIZTestMode"))
                mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            if (mat.HasProperty("_ZTest"))
                mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            return mat;
        }

        private static Image CreatePanel(Transform parent, string name, Vector2 size, Color color, Vector2 pos, Material alwaysOnTopMat)
        {
            GameObject go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (alwaysOnTopMat != null) img.material = alwaysOnTopMat;
            RectTransform rt = img.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return img;
        }

        private static TextMeshProUGUI CreateTMP(Transform parent, string name, Vector2 size, Vector2 pos,
            float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            if (tmp.fontSharedMaterial != null)
            {
                Material textMat = new Material(tmp.fontSharedMaterial);
                if (textMat.HasProperty("unity_GUIZTestMode"))
                    textMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                if (textMat.HasProperty("_ZTest"))
                    textMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                tmp.fontMaterial = textMat;
            }
            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return tmp;
        }

        private static (Button, Image, RectTransform) CreateActionButton(Transform parent, string name, string label,
            Vector2 pos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick, Material alwaysOnTopMat)
        {
            GameObject go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);

            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;
            if (alwaysOnTopMat != null) img.material = alwaysOnTopMat;

            RectTransform rt = img.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TextMeshProUGUI txt = CreateTMP(go.transform, "Label", size - new Vector2(16f, 10f),
                Vector2.zero, 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            txt.text = label;

            return (btn, img, rt);
        }
    }
}
