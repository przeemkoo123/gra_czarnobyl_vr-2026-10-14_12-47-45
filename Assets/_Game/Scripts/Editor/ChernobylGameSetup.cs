#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using TMPro;
using HurricaneVR.Framework.Components;
using HurricaneVR.Framework.Core.UI;
using HurricaneVR.Framework.Shared;
using ChernobylVR.Audio;
using ChernobylVR.Core;
using ChernobylVR.Interactions;
using ChernobylVR.UI;

namespace ChernobylVR.EditorTools
{
    /// <summary>
    /// Kompleksowe narzędzie edytorowe konfigurujące całą mechanikę gry w SampleScene:
    /// - Polska czcionka dynamiczna TMP (obsługa ą ć ę ł ń ó ś ź ż)
    /// - Ujednolicenie GAME_LOGIC (ReactorCore, GameFlowManager, ReactorProcedureManager, Audio, EndGameBoardUI, Guide)
    /// - Rozsunięcie kontrolek na pulpicie i wygenerowanie czytelnych tabliczek znamionowych
    /// - Monitory CRT w sterowni (Monitor_Instrukcji, Monitor_Parametrow) i przeniesienie Licznik_Czasu
    /// - EventSystem + HVRInputModule dla interakcji VR z planszą końca gry
    /// </summary>
    public static class ChernobylGameSetup
    {
        private const string PolishFontAssetPath = "Assets/_Game/Fonts/LiberationSans_Polish_SDF.asset";
        private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string DefaultParamsPath = "Assets/_Game/DefaultReactorParams.asset";
        private const string WhitePixelTexPath = "Assets/_Game/Textures/UI_WhitePixel.png";
        private const string CrtScanlinesTexPath = "Assets/_Game/Textures/CRT_Scanlines.png";
        private const string NameplateMatPath = "Assets/_Game/Materials/M_NameplateBg.mat";
        private const string MonitorHousingMatPath = "Assets/_Game/Materials/M_MonitorHousing.mat";
        private const string MonitorBezelMatPath = "Assets/_Game/Materials/M_MonitorBezel.mat";
        private const string MonitorAccentMatPath = "Assets/_Game/Materials/M_MonitorAccent.mat";
        private const string LedGreenMatPath = "Assets/_Game/Materials/M_MonitorLedGreen.mat";

        [MenuItem("Tools/ChernobylVR/Build Complete Reactor Game Mechanics")]
        public static void BuildCompleteGame()
        {
            TMP_FontAsset polishFont = EnsurePolishFontAndSettings();

            ConfigureGameLogic();
            ConfigureControlDesk(polishFont);
            ConfigureTimersAndMonitors(polishFont);
            EnsureVREventSystem();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[ChernobylGameSetup] Kompletna mechanika gry skonfigurowana i scena zapisana!");
        }

        public static void BuildAndCapturePreview()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            BuildCompleteGame();

            if (!Directory.Exists("Assets/Screenshots"))
                Directory.CreateDirectory("Assets/Screenshots");

            CapturePreviewCamera(new Vector3(-0.27f, 1.65f, -4.40f), new Vector3(0f, 1.25f, -8.35f), "Assets/Screenshots/verify_spawn.png", 1280, 720);
            CapturePreviewCamera(new Vector3(0f, 1.48f, -6.95f), new Vector3(0f, 0.85f, -8.30f), "Assets/Screenshots/verify_desk.png", 1280, 720);
            AssetDatabase.Refresh();
            Debug.Log("[ChernobylGameSetup] Zapisano zrzuty weryfikacyjne verify_spawn.png i verify_desk.png.");
        }

        private static void CapturePreviewCamera(Vector3 pos, Vector3 target, string outputPath, int width, int height)
        {
            GameObject camGo = new GameObject("TempPreviewCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            camGo.transform.position = pos;
            camGo.transform.LookAt(target);

            RenderTexture rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            cam.Render();

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());

            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
        }

        private static TMP_FontAsset EnsurePolishFontAndSettings()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Fonts"))
            {
                AssetDatabase.CreateFolder("Assets/_Game", "Fonts");
            }

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PolishFontAssetPath);
            if (existing == null)
            {
                Font ttf = AssetDatabase.LoadAssetAtPath<Font>(SourceTtfPath);
                if (ttf != null)
                {
                    existing = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                    existing.name = "LiberationSans_Polish_SDF";
                    existing.atlasPopulationMode = AtlasPopulationMode.Dynamic;

                    AssetDatabase.CreateAsset(existing, PolishFontAssetPath);
                    if (existing.material != null)
                    {
                        existing.material.name = "LiberationSans_Polish_SDF Material";
                        AssetDatabase.AddObjectToAsset(existing.material, existing);
                    }
                    if (existing.atlasTextures != null)
                    {
                        for (int i = 0; i < existing.atlasTextures.Length; i++)
                        {
                            if (existing.atlasTextures[i] != null)
                            {
                                existing.atlasTextures[i].name = $"LiberationSans_Polish_SDF Atlas {i}";
                                AssetDatabase.AddObjectToAsset(existing.atlasTextures[i], existing);
                            }
                        }
                    }
                    AssetDatabase.SaveAssets();
                }
            }

            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null && existing != null)
            {
                SerializedObject so = new SerializedObject(settings);
                SerializedProperty fallbacks = so.FindProperty("m_fallbackFontAssets");
                if (fallbacks != null && fallbacks.isArray)
                {
                    bool alreadyPresent = false;
                    for (int i = 0; i < fallbacks.arraySize; i++)
                    {
                        if (fallbacks.GetArrayElementAtIndex(i).objectReferenceValue == existing)
                        {
                            alreadyPresent = true;
                            break;
                        }
                    }

                    if (!alreadyPresent)
                    {
                        fallbacks.InsertArrayElementAtIndex(0);
                        fallbacks.GetArrayElementAtIndex(0).objectReferenceValue = existing;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(settings);
                        AssetDatabase.SaveAssets();
                    }
                }
            }

            return existing;
        }

        private static void ConfigureGameLogic()
        {
            GameObject gameLogic = GameObject.Find("GAME_LOGIC");
            if (gameLogic == null)
            {
                gameLogic = new GameObject("GAME_LOGIC");
            }

            // Usuń stary konfliktujący skrypt symulacji debugowej
            var oldSim = gameLogic.GetComponent<ReactorCoreSimulation>();
            if (oldSim != null)
            {
                Object.DestroyImmediate(oldSim);
            }

            // 1. ReactorCore
            ReactorCore core = gameLogic.GetComponent<ReactorCore>();
            if (core == null) core = gameLogic.AddComponent<ReactorCore>();
            ReactorParameters paramAsset = AssetDatabase.LoadAssetAtPath<ReactorParameters>(DefaultParamsPath);
            if (paramAsset != null)
            {
                SerializedObject coreSo = new SerializedObject(core);
                coreSo.FindProperty("_params").objectReferenceValue = paramAsset;
                coreSo.FindProperty("_autoStartOnAwake").boolValue = true;
                coreSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 2. GameFlowManager
            GameFlowManager flow = gameLogic.GetComponent<GameFlowManager>();
            if (flow == null) flow = gameLogic.AddComponent<GameFlowManager>();
            SerializedObject flowSo = new SerializedObject(flow);
            flowSo.FindProperty("_survivalTimeRequired").floatValue = 150f;
            flowSo.FindProperty("_disableTimer").boolValue = false;
            flowSo.FindProperty("_introDelay").floatValue = 0.5f;
            flowSo.FindProperty("_victoryBoardDelay").floatValue = 0.8f;
            flowSo.FindProperty("_meltdownBoardDelay").floatValue = 1.8f;
            flowSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. ReactorProcedureManager
            if (gameLogic.GetComponent<ReactorProcedureManager>() == null)
                gameLogic.AddComponent<ReactorProcedureManager>();

            // 4. ReactorAudioFeedback
            if (gameLogic.GetComponent<ReactorAudioFeedback>() == null)
                gameLogic.AddComponent<ReactorAudioFeedback>();

            // 5. EndGameBoardUI
            if (gameLogic.GetComponent<EndGameBoardUI>() == null)
                gameLogic.AddComponent<EndGameBoardUI>();

            // 6. ControlHighlightGuide
            if (gameLogic.GetComponent<ControlHighlightGuide>() == null)
                gameLogic.AddComponent<ControlHighlightGuide>();
        }

        private static void ConfigureControlDesk(TMP_FontAsset polishFont)
        {
            GameObject centralPanel = GameObject.Find("Panel_bez_Centralny");
            if (centralPanel == null) centralPanel = GameObject.Find("Panel_centralny");
            Collider panelCollider = centralPanel != null ? centralPanel.GetComponentInChildren<Collider>() : null;

            GameObject container = GameObject.Find("Pulpit_Interakcje");
            if (container == null)
            {
                Debug.LogError("[ChernobylGameSetup] Brak obiektu Pulpit_Interakcje w scenie!");
                return;
            }

            // Usuń wszystkie stare rozjechane etykiety Label_* oraz poprzednie tabliczki
            var toDelete = new List<GameObject>();
            foreach (Transform child in container.transform)
            {
                if (child.name.StartsWith("Label_") || child.name.StartsWith("Plate_") || child.name == "AZ5StatusLight")
                {
                    toDelete.Add(child.gameObject);
                }
            }
            foreach (var go in toDelete)
            {
                Object.DestroyImmediate(go);
            }

            // Uporządkuj pozycje Pompy 1, Pompy 2 i Zaworu Chłodziwa (bez kolizji z PullLever1!)
            Transform pump1Root = container.transform.Find("Przelacznik_Pompa_1");
            Transform pump1Light = container.transform.Find("PumpIndicatorLight_1");
            PositionSwitchOnPanel(pump1Root, pump1Light, panelCollider, -0.38f, -7.98f);
            ConfigurePumpSwitch(pump1Root, pump1Light, pumpIndex: 0, startsOn: true);

            Transform pump2Root = container.transform.Find("Przelacznik_Pompa_2");
            Transform pump2Light = container.transform.Find("PumpIndicatorLight_2");
            PositionSwitchOnPanel(pump2Root, pump2Light, panelCollider, -0.58f, -7.98f);
            ConfigurePumpSwitch(pump2Root, pump2Light, pumpIndex: 1, startsOn: false);

            Transform valveRoot = container.transform.Find("Zawor_Chlodziwa");
            if (valveRoot != null)
            {
                SamplePanelSurface(panelCollider, -0.86f, -8.00f, 0.706f, new Vector3(0f, 0.996f, 0.085f), out Vector3 pt, out Vector3 normal);
                Vector3 fwd = Vector3.ProjectOnPlane(Vector3.back, normal).normalized;
                valveRoot.rotation = Quaternion.LookRotation(fwd, normal);
                valveRoot.position = pt + normal * (0.1287f * valveRoot.localScale.y - 0.003f);

                var valve = valveRoot.GetComponentInChildren<CoolantValve>(true);
                if (valve != null)
                {
                    AudioClip tickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/HurricaneVR/Framework/SFX/DialTick.wav");
                    AudioSource src = EnsureAudioSource(valve.gameObject, tickClip, 0.4f);
                    SerializedObject so = new SerializedObject(valve);
                    so.FindProperty("_turnSound").objectReferenceValue = src;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Przycisk Upustu Pary — podpięcie dźwięku pary
            Transform reliefRoot = container.transform.Find("Przycisk_Upust_Pary");
            if (reliefRoot != null)
            {
                var relief = reliefRoot.GetComponent<PressureReliefButton>();
                if (relief != null)
                {
                    AudioClip steamClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/przyciskupustpary.wav");
                    AudioSource src = EnsureAudioSource(reliefRoot.gameObject, steamClip, 0.85f);
                    SerializedObject so = new SerializedObject(relief);
                    so.FindProperty("_pressureDrop").floatValue = 4.5f;
                    so.FindProperty("_cooldownSeconds").floatValue = 6f;
                    so.FindProperty("_steamSound").objectReferenceValue = src;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Przycisk AZ-5 ("Button") — dodaj AZ5ButtonController i usuń duplikat listenera z inspektora
            GameObject az5Button = GameObject.Find("Button");
            if (az5Button != null)
            {
                Light az5Light = CreateOrReplaceStatusLight(container.transform, "AZ5StatusLight",
                    az5Button.transform.position + Vector3.up * 0.09f + Vector3.back * 0.11f,
                    new Color(1f, 0.55f, 0.15f), 0.35f);

                AZ5ButtonController az5Ctrl = az5Button.GetComponent<AZ5ButtonController>();
                if (az5Ctrl == null) az5Ctrl = az5Button.AddComponent<AZ5ButtonController>();

                AudioClip az5Clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/czerwonyprzycisk.wav");
                AudioSource src = EnsureAudioSource(az5Button, az5Clip, 0.8f);

                SerializedObject az5So = new SerializedObject(az5Ctrl);
                az5So.FindProperty("_statusLight").objectReferenceValue = az5Light;
                az5So.FindProperty("_pressedAudio").objectReferenceValue = src;
                az5So.ApplyModifiedPropertiesWithoutUndo();

                HVRPhysicsButton hvrBtn = az5Button.GetComponentInChildren<HVRPhysicsButton>(true);
                if (hvrBtn != null)
                {
                    // Wyczyść persistent listener OnAZ5ButtonPressed żeby nie wywoływać dwa razy
                    SerializedObject btnSo = new SerializedObject(hvrBtn);
                    SerializedProperty callsProp = btnSo.FindProperty("ButtonDown.m_PersistentCalls.m_Calls");
                    if (callsProp != null && callsProp.isArray)
                    {
                        callsProp.ClearArray();
                        btnSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // Podepnij targety do ControlHighlightGuide na GAME_LOGIC
            GameObject gameLogic = GameObject.Find("GAME_LOGIC");
            GameObject leverObj = GameObject.Find("PullLever1");
            if (gameLogic != null)
            {
                var guide = gameLogic.GetComponent<ControlHighlightGuide>();
                if (guide != null)
                {
                    SerializedObject gSo = new SerializedObject(guide);
                    gSo.FindProperty("_pump1Target").objectReferenceValue = pump1Root;
                    gSo.FindProperty("_pump2Target").objectReferenceValue = pump2Root;
                    gSo.FindProperty("_valveTarget").objectReferenceValue = valveRoot;
                    gSo.FindProperty("_leverTarget").objectReferenceValue = leverObj != null ? leverObj.transform : null;
                    gSo.FindProperty("_pressureReliefTarget").objectReferenceValue = reliefRoot;
                    gSo.FindProperty("_az5Target").objectReferenceValue = az5Button != null ? az5Button.transform : null;
                    gSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Nowe, estetyczne tabliczki znamionowe pod 3 zegarami i 6 kontrolkami
            CreateSlopeGaugePlate(container.transform, panelCollider, "Plate_Zegar_Temp", "TEMP. RDZENIA [°C]", -0.33f, -8.58f, polishFont);
            CreateSlopeGaugePlate(container.transform, panelCollider, "Plate_Zegar_Moc", "MOC [MW]", 0.03f, -8.58f, polishFont);
            CreateSlopeGaugePlate(container.transform, panelCollider, "Plate_Zegar_Cisnienie", "CIŚNIENIE [MPa]", 0.39f, -8.58f, polishFont);

            CreateDeskPlate(container.transform, panelCollider, "Plate_Upust_Pary", "UPUST PARY", 0.79f, -7.82f, polishFont);
            CreateDeskPlate(container.transform, panelCollider, "Plate_AZ5", "AZ-5 (STOP)", 0.35f, -7.79f, polishFont);
            CreateDeskPlate(container.transform, panelCollider, "Plate_Dzwignia_Mocy", "DŹWIGNIA MOCY", -0.05f, -7.65f, polishFont);
            CreateDeskPlate(container.transform, panelCollider, "Plate_Pompa_1", "POMPA 1", -0.38f, -7.82f, polishFont);
            CreateDeskPlate(container.transform, panelCollider, "Plate_Pompa_2", "POMPA 2", -0.58f, -7.82f, polishFont);
            CreateDeskPlate(container.transform, panelCollider, "Plate_Zawor", "ZAWÓR CHŁODZIWA", -0.86f, -7.82f, polishFont);
        }

        private static void PositionSwitchOnPanel(Transform switchRoot, Transform lightTrans, Collider panelCollider, float x, float z)
        {
            if (switchRoot == null) return;
            SamplePanelSurface(panelCollider, x, z, 0.700f, new Vector3(0f, 0.996f, 0.085f), out Vector3 pt, out Vector3 normal);

            Vector3 lx = normal;
            Vector3 lz = Vector3.ProjectOnPlane(Vector3.right, lx).normalized;
            Vector3 ly = Vector3.Cross(lz, lx).normalized;
            Matrix4x4 m = Matrix4x4.identity;
            m.SetColumn(0, lx);
            m.SetColumn(1, ly);
            m.SetColumn(2, lz);
            switchRoot.rotation = m.rotation;
            switchRoot.position = pt - normal * 0.002f;

            if (lightTrans != null)
            {
                lightTrans.position = pt + normal * 0.075f + Vector3.back * 0.085f;
            }
        }

        private static void ConfigurePumpSwitch(Transform switchRoot, Transform lightTrans, int pumpIndex, bool startsOn)
        {
            if (switchRoot == null) return;
            CoolantPumpSwitch ps = switchRoot.GetComponentInChildren<CoolantPumpSwitch>(true);
            if (ps == null) return;

            AudioClip clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/HurricaneVR/Framework/SFX/Click.wav");
            AudioSource src = EnsureAudioSource(ps.gameObject, clickClip, 0.65f);

            SerializedObject so = new SerializedObject(ps);
            so.FindProperty("_pumpIndex").intValue = pumpIndex;
            so.FindProperty("_startsOn").boolValue = startsOn;
            so.FindProperty("_upIsOn").boolValue = true;
            so.FindProperty("_switchSound").objectReferenceValue = src;
            if (lightTrans != null)
            {
                so.FindProperty("_indicatorLight").objectReferenceValue = lightTrans.GetComponent<Light>();
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioSource EnsureAudioSource(GameObject go, AudioClip clip, float volume)
        {
            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.playOnAwake = false;
            src.spatialBlend = 1.0f;
            return src;
        }

        private static Light CreateOrReplaceStatusLight(Transform parent, string name, Vector3 pos, Color col, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = 0.35f;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void CreateSlopeGaugePlate(Transform parent, Collider panelCollider, string name, string text, float x, float z, TMP_FontAsset font)
        {
            SamplePanelSurface(panelCollider, x, z, 0.86f, new Vector3(0f, 0.774f, 0.633f), out Vector3 pt, out Vector3 normal);
            Vector3 upSlope = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            if (upSlope.sqrMagnitude < 0.001f) upSlope = Vector3.up;

            Vector3 platePos = pt - upSlope * 0.148f + normal * 0.011f;
            Quaternion plateRot = Quaternion.LookRotation(-normal, upSlope);
            CreateMetalNameplate(parent, name, text, platePos, plateRot, new Vector2(0.25f, 0.048f), font);
        }

        private static void CreateDeskPlate(Transform parent, Collider panelCollider, string name, string text, float x, float z, TMP_FontAsset font)
        {
            SamplePanelSurface(panelCollider, x, z, 0.688f, new Vector3(0f, 0.996f, 0.085f), out Vector3 pt, out Vector3 normal);
            Vector3 upOnDesk = Vector3.ProjectOnPlane(Vector3.back, normal).normalized;
            if (upOnDesk.sqrMagnitude < 0.001f) upOnDesk = Vector3.back;

            Vector3 platePos = pt + normal * 0.014f;
            Quaternion plateRot = Quaternion.LookRotation(-normal, upOnDesk);
            CreateMetalNameplate(parent, name, text, platePos, plateRot, new Vector2(0.21f, 0.046f), font);
        }

        private static void CreateMetalNameplate(Transform parent, string name, string text, Vector3 pos, Quaternion rot, Vector2 size, TMP_FontAsset font)
        {
            GameObject plate = new GameObject(name);
            plate.transform.SetParent(parent, false);
            plate.transform.SetPositionAndRotation(pos, rot);

            // Ciemne tło tabliczki (bez kolizji, żeby nie blokowało dłoni/raycasta)
            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "PlateBg";
            Object.DestroyImmediate(bg.GetComponent<Collider>());
            bg.transform.SetParent(plate.transform, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            bg.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            bg.transform.localScale = new Vector3(size.x, size.y, 1f);

            var mr = bg.GetComponent<MeshRenderer>();
            Material plateMat = GetOrCreateSolidMaterial(NameplateMatPath, "Universal Render Pipeline/Unlit", new Color(0.08f, 0.10f, 0.09f, 1f));
            if (plateMat != null && mr != null)
            {
                mr.sharedMaterial = plateMat;
            }

            // Tekst TMP zwrócony przodem do -forward (czyli w górę / w stronę gracza)
            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(plate.transform, false);
            txtObj.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            txtObj.transform.localRotation = Quaternion.identity;

            TextMeshPro tmp = txtObj.AddComponent<TextMeshPro>();
            if (font != null)
            {
                tmp.font = font;
                font.TryAddCharacters(text, out _);
            }
            tmp.text = text;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.09f;
            tmp.fontSizeMax = 0.28f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.96f, 0.95f, 0.86f, 1f);

            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(size.x * 0.94f, size.y * 0.88f);
        }

        private static void ConfigureTimersAndMonitors(TMP_FontAsset polishFont)
        {
            Vector3 playerLookOrigin = new Vector3(0f, 1.55f, -6.5f);

            // 1. Przenieś istniejący Licznik_Czasu nad okno główne przed graczem + obudowa przemysłowa z lat 80.
            GameObject oldTimerHousing = GameObject.Find("Licznik_Czasu_Obudowa");
            if (oldTimerHousing != null) Object.DestroyImmediate(oldTimerHousing);

            GameObject timerObj = GameObject.Find("Licznik_Czasu");
            if (timerObj != null)
            {
                Vector3 timerPos = new Vector3(0f, 2.22f, -8.55f);
                Quaternion timerRot = Quaternion.LookRotation(timerPos - playerLookOrigin, Vector3.up);
                timerObj.transform.position = timerPos;
                timerObj.transform.rotation = timerRot;
                timerObj.transform.localScale = Vector3.one * 0.18f;

                GameObject timerHousing = new GameObject("Licznik_Czasu_Obudowa");
                timerHousing.transform.SetPositionAndRotation(timerPos, timerRot);

                Material bezelMat = GetOrCreateSolidMaterial(MonitorBezelMatPath, "Universal Render Pipeline/Lit", new Color(0.08f, 0.09f, 0.08f, 1f));
                Material bodyMat = GetOrCreateSolidMaterial(MonitorHousingMatPath, "Universal Render Pipeline/Lit", new Color(0.18f, 0.22f, 0.18f, 1f));

                CreateBoxPart(timerHousing.transform, "BackBox", new Vector3(0f, 0f, 0.08f), new Vector3(2.45f, 0.56f, 0.12f), bodyMat);
                CreateBoxPart(timerHousing.transform, "FrameTop", new Vector3(0f, 0.25f, 0.01f), new Vector3(2.50f, 0.06f, 0.06f), bezelMat);
                CreateBoxPart(timerHousing.transform, "FrameBot", new Vector3(0f, -0.25f, 0.01f), new Vector3(2.50f, 0.06f, 0.06f), bezelMat);
                CreateBoxPart(timerHousing.transform, "FrameLeft", new Vector3(-1.22f, 0f, 0.01f), new Vector3(0.06f, 0.50f, 0.06f), bezelMat);
                CreateBoxPart(timerHousing.transform, "FrameRight", new Vector3(1.22f, 0f, 0.01f), new Vector3(0.06f, 0.50f, 0.06f), bezelMat);

                TMP_Text tmp = timerObj.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    if (polishFont != null) tmp.font = polishFont;
                    tmp.margin = Vector4.zero;
                    tmp.text = "SAMOUCZEK: POZNAJ PULPIT";
                    tmp.color = new Color(1.0f, 0.75f, 0.18f, 1f);
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 3.0f;
                    tmp.fontSizeMax = 7.5f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    tmp.rectTransform.sizeDelta = new Vector2(12.2f, 2.2f);
                }

                SurvivalTimerUI timerUi = timerObj.GetComponent<SurvivalTimerUI>();
                if (timerUi != null)
                {
                    SerializedObject tSo = new SerializedObject(timerUi);
                    tSo.FindProperty("_facePlayer").boolValue = false;
                    tSo.FindProperty("_flip180").boolValue = false;
                    tSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 2. Usuń stare monitory jeśli były wcześniej wygenerowane
            GameObject oldMonitors = GameObject.Find("Sterownia_Monitory");
            if (oldMonitors != null) Object.DestroyImmediate(oldMonitors);

            GameObject monitorsRoot = new GameObject("Sterownia_Monitory");
            ControlRoomMonitorUI monitorUi = monitorsRoot.AddComponent<ControlRoomMonitorUI>();

            // Lewy monitor (+X jest po lewej gdy patrzymy w -Z!)
            Vector3 leftPos = new Vector3(1.66f, 1.56f, -8.38f);
            Quaternion leftRot = Quaternion.LookRotation(leftPos - playerLookOrigin, Vector3.up);
            BuildInstructionMonitor(monitorsRoot.transform, leftPos, leftRot, monitorUi, polishFont);

            // Prawy monitor (-X jest po prawej)
            Vector3 rightPos = new Vector3(-1.66f, 1.56f, -8.38f);
            Quaternion rightRot = Quaternion.LookRotation(rightPos - playerLookOrigin, Vector3.up);
            BuildTelemetryMonitor(monitorsRoot.transform, rightPos, rightRot, monitorUi, polishFont);
        }

        private static GameObject CreateMonitorShell(Transform parent, string name, string modelLabel, Vector3 pos, Quaternion rot, Vector2 screenMeters, TMP_FontAsset font, out RectTransform canvasRt)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, rot);

            // Materiały radzieckiego terminala z lat 80.
            Material housingMat = GetOrCreateSolidMaterial(MonitorHousingMatPath, "Universal Render Pipeline/Lit", new Color(0.20f, 0.24f, 0.20f, 1f));
            Material bezelMat = GetOrCreateSolidMaterial(MonitorBezelMatPath, "Universal Render Pipeline/Lit", new Color(0.08f, 0.09f, 0.08f, 1f));
            Material accentMat = GetOrCreateSolidMaterial(MonitorAccentMatPath, "Universal Render Pipeline/Lit", new Color(0.14f, 0.15f, 0.14f, 1f));
            Material ledMat = GetOrCreateSolidMaterial(LedGreenMatPath, "Universal Render Pipeline/Unlit", new Color(0.25f, 1.0f, 0.42f, 1f));

            float w = screenMeters.x;
            float h = screenMeters.y;

            // 1. Głęboka dwustopniowa skrzynia CRT z tyłu
            CreateBoxPart(root.transform, "CrtMainBody", new Vector3(0f, -0.02f, 0.17f), new Vector3(w + 0.14f, h + 0.18f, 0.24f), housingMat);
            CreateBoxPart(root.transform, "CrtRearNeck", new Vector3(0f, 0.00f, 0.35f), new Vector3(w * 0.62f, h * 0.66f, 0.18f), housingMat);

            // Żeberka wentylacyjne po bokach obudowy
            for (int v = -1; v <= 1; v++)
            {
                float vy = v * 0.12f;
                CreateBoxPart(root.transform, $"VentLeft_{v}", new Vector3(-(w * 0.5f + 0.075f), vy, 0.18f), new Vector3(0.015f, 0.04f, 0.16f), accentMat);
                CreateBoxPart(root.transform, $"VentRight_{v}", new Vector3(w * 0.5f + 0.075f, vy, 0.18f), new Vector3(0.015f, 0.04f, 0.16f), accentMat);
            }

            // 2. Gruba ramka przednia tworząca głęboką wnękę ekranu (~6 cm głębokości)
            float frameThick = 0.06f;
            float bezelDepth = 0.09f;
            float bezelZ = 0.015f;
            CreateBoxPart(root.transform, "BezelTop", new Vector3(0f, h * 0.5f + frameThick * 0.5f, bezelZ), new Vector3(w + frameThick * 2f + 0.02f, frameThick, bezelDepth), bezelMat);
            CreateBoxPart(root.transform, "BezelBottom", new Vector3(0f, -(h * 0.5f + 0.065f), bezelZ), new Vector3(w + frameThick * 2f + 0.02f, 0.13f, bezelDepth + 0.02f), bezelMat);
            CreateBoxPart(root.transform, "BezelLeft", new Vector3(-(w * 0.5f + frameThick * 0.5f), -0.02f, bezelZ), new Vector3(frameThick, h + 0.12f, bezelDepth), bezelMat);
            CreateBoxPart(root.transform, "BezelRight", new Vector3(w * 0.5f + frameThick * 0.5f, -0.02f, bezelZ), new Vector3(frameThick, h + 0.12f, bezelDepth), bezelMat);

            // 3. Dolny panel sterowania z fizycznymi pokrętłami, diodą LED i tabliczką ZSRR
            float panelY = -(h * 0.5f + 0.065f);
            float knobZ = -0.038f;
            for (int k = 0; k < 4; k++)
            {
                float kx = -0.34f + k * 0.075f;
                GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                knob.name = $"ControlKnob_{k}";
                Object.DestroyImmediate(knob.GetComponent<Collider>());
                knob.transform.SetParent(root.transform, false);
                knob.transform.localPosition = new Vector3(kx, panelY, knobZ);
                knob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                knob.transform.localScale = new Vector3(0.032f, 0.018f, 0.032f);
                knob.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
            }

            // Dioda zasilania LED
            GameObject led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            led.name = "PowerLED";
            Object.DestroyImmediate(led.GetComponent<Collider>());
            led.transform.SetParent(root.transform, false);
            led.transform.localPosition = new Vector3(-0.43f, panelY, -0.036f);
            led.transform.localScale = Vector3.one * 0.018f;
            led.GetComponent<MeshRenderer>().sharedMaterial = ledMat;

            // Radziecka tabliczka modelowa na dolnej listwie
            GameObject badgeObj = new GameObject("BadgeText");
            badgeObj.transform.SetParent(root.transform, false);
            badgeObj.transform.localPosition = new Vector3(0.20f, panelY, -0.042f);
            badgeObj.transform.localRotation = Quaternion.identity;
            TextMeshPro badgeTmp = badgeObj.AddComponent<TextMeshPro>();
            if (font != null) badgeTmp.font = font;
            badgeTmp.text = modelLabel;
            badgeTmp.fontSize = 0.24f;
            badgeTmp.fontStyle = FontStyles.Bold;
            badgeTmp.alignment = TextAlignmentOptions.Right;
            badgeTmp.color = new Color(0.75f, 0.80f, 0.72f, 1f);
            badgeTmp.rectTransform.sizeDelta = new Vector2(0.55f, 0.06f);

            // 4. Noga / podstawa łącząca monitor z pulpitem
            CreateBoxPart(root.transform, "StandPillar", new Vector3(0f, -(h * 0.5f + 0.34f), 0.14f), new Vector3(0.24f, 0.44f, 0.14f), accentMat);
            CreateBoxPart(root.transform, "StandBase", new Vector3(0f, -(h * 0.5f + 0.55f), 0.14f), new Vector3(0.46f, 0.04f, 0.36f), bezelMat);

            // 5. Subtelna poświata fosforowa CRT na ramkę
            GameObject crtLightObj = new GameObject("PhosphorGlow");
            crtLightObj.transform.SetParent(root.transform, false);
            crtLightObj.transform.localPosition = new Vector3(0f, 0f, -0.14f);
            Light crtLight = crtLightObj.AddComponent<Light>();
            crtLight.type = LightType.Point;
            crtLight.color = new Color(0.35f, 1f, 0.55f);
            crtLight.range = 1.0f;
            crtLight.intensity = 0.42f;
            crtLight.shadows = LightShadows.None;

            // 6. World-Space Canvas osadzony wewnątrz wnęki ekranu
            GameObject canvasGo = new GameObject("ScreenCanvas");
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(root.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, 0.025f);
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = Vector3.one * 0.001f;

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = Camera.main;

            canvasRt = canvasGo.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(w * 1000f, h * 1000f);

            // Tło ekranu CRT (ciemny zielony fosfor P31) + ramka wewnętrzna
            CreateUIImage(canvasGo.transform, "ScreenBg", canvasRt.sizeDelta, Vector2.zero, new Color(0.02f, 0.065f, 0.035f, 1f));

            // Nakładka scanlines + winieta CRT
            Texture2D scanTex = GetOrCreateScanlineTexture();
            if (scanTex != null)
            {
                GameObject scanGo = new GameObject("ScanlinesOverlay");
                scanGo.layer = 5;
                scanGo.transform.SetParent(canvasGo.transform, false);
                scanGo.transform.localPosition = new Vector3(0f, 0f, -0.5f);
                RawImage raw = scanGo.AddComponent<RawImage>();
                raw.texture = scanTex;
                raw.color = new Color(1f, 1f, 1f, 0.42f);
                raw.raycastTarget = false;
                raw.rectTransform.sizeDelta = canvasRt.sizeDelta;
                raw.rectTransform.anchoredPosition = Vector2.zero;
            }

            return root;
        }

        private static void CreateBoxPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = Quaternion.identity;
            box.transform.localScale = localScale;
            if (mat != null) box.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Texture2D GetOrCreateScanlineTexture()
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(CrtScanlinesTexPath);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder("Assets/_Game/Textures"))
                AssetDatabase.CreateFolder("Assets/_Game", "Textures");

            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                bool isScanline = (y % 4) == 0;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float vignette = Mathf.SmoothStep(0.76f, 1.02f, edge) * 0.78f;
                    float scanAlpha = isScanline ? 0.24f : 0.0f;
                    float alpha = Mathf.Clamp01(Mathf.Max(vignette, scanAlpha));
                    tex.SetPixel(x, y, new Color(0f, 0.03f, 0.01f, alpha));
                }
            }
            tex.Apply();

            File.WriteAllBytes(CrtScanlinesTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CrtScanlinesTexPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CrtScanlinesTexPath);
        }

        private static void BuildInstructionMonitor(Transform parent, Vector3 pos, Quaternion rot, ControlRoomMonitorUI ui, TMP_FontAsset font)
        {
            CreateMonitorShell(parent, "Monitor_Instrukcji", "ЭВМ-86 // INSTRUKCJE", pos, rot, new Vector2(0.98f, 0.74f), font, out RectTransform crt);

            Image headerBg = CreateUIImage(crt, "HeaderBg", new Vector2(930f, 64f), new Vector2(0f, 320f), new Color(0.08f, 0.22f, 0.12f, 1f));
            TMP_Text headerTxt = CreateUIText(headerBg.transform, "StepHeader", new Vector2(900f, 54f), Vector2.zero, 28f, FontStyles.Bold, new Color(0.45f, 1f, 0.55f), TextAlignmentOptions.Center, font);
            headerTxt.text = "SAMOUCZEK 1/4 — POMPY CHŁODZĄCE";

            TMP_Text narrativeTxt = CreateUIText(crt, "Narrative", new Vector2(900f, 102f), new Vector2(0f, 224f), 21f, FontStyles.Italic, new Color(0.86f, 0.95f, 0.86f), TextAlignmentOptions.TopLeft, font);
            narrativeTxt.text = "Witaj na Bloku nr 4! Zanim ruszy test, poznaj pulpit. Przełączniki POMPA 1 i POMPA 2 napędzają wodę chłodzącą.";

            Image taskBox = CreateUIImage(crt, "TaskBox", new Vector2(920f, 100f), new Vector2(0f, 114f), new Color(0.10f, 0.18f, 0.08f, 1f));
            TMP_Text taskTxt = CreateUIText(taskBox.transform, "ActionTask", new Vector2(885f, 88f), Vector2.zero, 22f, FontStyles.Bold, new Color(1f, 0.88f, 0.35f), TextAlignmentOptions.Left, font);
            taskTxt.text = "Przełącz podświetloną POMPĘ 2, aby ją włączyć.";

            TMP_Text checklistTxt = CreateUIText(crt, "Checklist", new Vector2(900f, 232f), new Vector2(0f, -66f), 20f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft, font);
            checklistTxt.text = "[>>] 1. [SAMOUCZEK] Pompy chłodzące\n[  ] 2. [SAMOUCZEK] Zawór chłodziwa\n[  ] 3. [SAMOUCZEK] Dźwignia mocy\n[  ] 4. [SAMOUCZEK] Upust pary i AZ-5";

            Image alertBg = CreateUIImage(crt, "AlertBanner", new Vector2(930f, 82f), new Vector2(0f, -304f), new Color(0.14f, 0.22f, 0.08f, 0.92f));
            TMP_Text alertTxt = CreateUIText(alertBg.transform, "AlertText", new Vector2(900f, 72f), Vector2.zero, 21f, FontStyles.Bold, new Color(1f, 0.74f, 0.18f), TextAlignmentOptions.Center, font);
            alertTxt.text = "TRYB SZKOLENIOWY: REAKTOR ZABEZPIECZONY PRZED WYBUCHEM";

            SerializedObject so = new SerializedObject(ui);
            so.FindProperty("_stepHeaderText").objectReferenceValue = headerTxt;
            so.FindProperty("_narrativeText").objectReferenceValue = narrativeTxt;
            so.FindProperty("_actionTaskText").objectReferenceValue = taskTxt;
            so.FindProperty("_checklistText").objectReferenceValue = checklistTxt;
            so.FindProperty("_alertBannerBg").objectReferenceValue = alertBg;
            so.FindProperty("_alertBannerText").objectReferenceValue = alertTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildTelemetryMonitor(Transform parent, Vector3 pos, Quaternion rot, ControlRoomMonitorUI ui, TMP_FontAsset font)
        {
            CreateMonitorShell(parent, "Monitor_Parametrow", "ЭВМ-86 // TELEMETRIA", pos, rot, new Vector2(0.98f, 0.74f), font, out RectTransform crt);

            Image timerBg = CreateUIImage(crt, "TimerBg", new Vector2(920f, 64f), new Vector2(0f, 312f), new Color(0.06f, 0.18f, 0.10f, 1f));
            TMP_Text timerTxt = CreateUIText(timerBg.transform, "TimerHeader", new Vector2(890f, 54f), Vector2.zero, 30f, FontStyles.Bold, new Color(0.35f, 1f, 0.5f), TextAlignmentOptions.Center, font);
            timerTxt.text = "POZOSTAŁY CZAS TESTU: 02:30";

            TMP_Text tempTxt = CreateUIText(crt, "TempText", new Vector2(890f, 36f), new Vector2(0f, 232f), 23f, FontStyles.Bold, Color.green, TextAlignmentOptions.Left, font);
            tempTxt.text = "TEMPERATURA: 280°C   (norma 200–550°C)";
            Image tempBar = CreateProgressBar(crt, "TempBar", new Vector2(890f, 26f), new Vector2(0f, 198f));

            TMP_Text powerTxt = CreateUIText(crt, "PowerText", new Vector2(890f, 36f), new Vector2(0f, 134f), 23f, FontStyles.Bold, Color.green, TextAlignmentOptions.Left, font);
            powerTxt.text = "MOC: 1200 MW   (norma 1000–2200 MW)";
            Image powerBar = CreateProgressBar(crt, "PowerBar", new Vector2(890f, 26f), new Vector2(0f, 100f));

            TMP_Text pressTxt = CreateUIText(crt, "PressText", new Vector2(890f, 36f), new Vector2(0f, 36f), 23f, FontStyles.Bold, Color.cyan, TextAlignmentOptions.Left, font);
            pressTxt.text = "CIŚNIENIE: 14.5 MPa   (norma 10–18.5 MPa)";
            Image pressBar = CreateProgressBar(crt, "PressBar", new Vector2(890f, 26f), new Vector2(0f, 2f));

            TMP_Text instabTxt = CreateUIText(crt, "InstabText", new Vector2(890f, 36f), new Vector2(0f, -68f), 25f, FontStyles.Bold, Color.yellow, TextAlignmentOptions.Left, font);
            instabTxt.text = "ZAGROŻENIE WYBUCHEM: 0%";
            Image instabBar = CreateProgressBar(crt, "InstabBar", new Vector2(890f, 32f), new Vector2(0f, -104f));

            Image devBg = CreateUIImage(crt, "DevicesBg", new Vector2(910f, 142f), new Vector2(0f, -242f), new Color(0.05f, 0.11f, 0.07f, 1f));
            TMP_Text devTxt = CreateUIText(devBg.transform, "DevicesStatus", new Vector2(880f, 126f), Vector2.zero, 21f, FontStyles.Normal, new Color(0.85f, 0.95f, 0.85f), TextAlignmentOptions.Center, font);
            devTxt.text = "POMPA 1: WŁ.   |   POMPA 2: WYŁ.   |   ZAWÓR: 0%";

            SerializedObject so = new SerializedObject(ui);
            so.FindProperty("_timerHeaderText").objectReferenceValue = timerTxt;
            so.FindProperty("_tempValueText").objectReferenceValue = tempTxt;
            so.FindProperty("_tempFillBar").objectReferenceValue = tempBar;
            so.FindProperty("_powerValueText").objectReferenceValue = powerTxt;
            so.FindProperty("_powerFillBar").objectReferenceValue = powerBar;
            so.FindProperty("_pressureValueText").objectReferenceValue = pressTxt;
            so.FindProperty("_pressureFillBar").objectReferenceValue = pressBar;
            so.FindProperty("_instabilityText").objectReferenceValue = instabTxt;
            so.FindProperty("_instabilityFillBar").objectReferenceValue = instabBar;
            so.FindProperty("_devicesStatusText").objectReferenceValue = devTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image CreateProgressBar(Transform parent, string name, Vector2 size, Vector2 pos)
        {
            Image bg = CreateUIImage(parent, name + "_Bg", size, pos, new Color(0.12f, 0.16f, 0.13f, 1f));

            GameObject fillGo = new GameObject(name + "_Fill");
            fillGo.layer = 5;
            fillGo.transform.SetParent(bg.transform, false);
            Image fill = fillGo.AddComponent<Image>();
            fill.sprite = CreateWhiteSprite();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.5f;
            fill.color = Color.green;

            RectTransform rt = fill.rectTransform;
            rt.sizeDelta = size - new Vector2(6f, 6f);
            rt.anchoredPosition = Vector2.zero;
            return fill;
        }

        private static Sprite _cachedWhiteSprite;
        private static Sprite CreateWhiteSprite()
        {
            if (_cachedWhiteSprite != null) return _cachedWhiteSprite;

            _cachedWhiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePixelTexPath);
            if (_cachedWhiteSprite != null) return _cachedWhiteSprite;

            if (!AssetDatabase.IsValidFolder("Assets/_Game/Textures"))
                AssetDatabase.CreateFolder("Assets/_Game", "Textures");

            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(WhitePixelTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(WhitePixelTexPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(WhitePixelTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 4f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            _cachedWhiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhitePixelTexPath);
            return _cachedWhiteSprite;
        }

        private static Material GetOrCreateSolidMaterial(string matPath, string preferredShader, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            if (!AssetDatabase.IsValidFolder("Assets/_Game/Materials"))
                AssetDatabase.CreateFolder("Assets/_Game", "Materials");

            Shader sh = Shader.Find(preferredShader);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) return null;

            mat = new Material(sh);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Image CreateUIImage(Transform parent, string name, Vector2 size, Vector2 pos, Color color)
        {
            GameObject go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return img;
        }

        private static TMP_Text CreateUIText(Transform parent, string name, Vector2 size, Vector2 pos,
            float fontSize, FontStyles style, Color color, TextAlignmentOptions align, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return tmp;
        }

        private static void EnsureVREventSystem()
        {
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            GameObject esObj = es != null ? es.gameObject : new GameObject("EventSystem");
            if (es == null) es = esObj.AddComponent<EventSystem>();

            HVRInputModule hvrMod = esObj.GetComponent<HVRInputModule>();
            if (hvrMod == null) hvrMod = esObj.AddComponent<HVRInputModule>();
            hvrMod.PressButton = HVRButtons.Trigger;
            hvrMod.MaxDistance = 5f;
        }

        private static void SamplePanelSurface(Collider panelCollider, float x, float z, float fallbackY, Vector3 fallbackNormal, out Vector3 point, out Vector3 normal)
        {
            if (panelCollider != null)
            {
                Ray ray = new Ray(new Vector3(x, 2.5f, z), Vector3.down);
                if (panelCollider.Raycast(ray, out RaycastHit hit, 3.0f))
                {
                    point = hit.point;
                    normal = hit.normal.normalized;
                    return;
                }
            }

            point = new Vector3(x, fallbackY, z);
            normal = fallbackNormal.normalized;
        }
    }
}
#endif
