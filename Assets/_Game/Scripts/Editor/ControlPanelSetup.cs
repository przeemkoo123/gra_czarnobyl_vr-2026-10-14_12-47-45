#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using HurricaneVR.Framework.Components;
using ChernobylVR.UI;
using ChernobylVR.Interactions;

namespace ChernobylVR.EditorTools
{
    /// <summary>
    /// Narzędzie edytorowe do szybkiego ustawienia interaktywnych elementów pulpitu sterowni:
    /// 3x AnalogGauge (Temperatura, Moc, Ciśnienie), 1x CoolantValve, 6x CoolantPumpSwitch.
    /// Automatycznie normalizuje rozmiary modeli (na bazie Renderer.bounds), żeby nic na siebie nie nachodziło.
    /// Uruchamiane z menu: Tools -> ChernobylVR -> Setup Control Panel
    /// </summary>
    public static class ControlPanelSetup
    {
        private const string GaugeModelPath = "Assets/_Game/Models/Gauge/Gauge_Soviet_Pressure_Interactive.fbx";
        private const string GaugeMatPath   = "Assets/_Game/Models/Gauge/M_SovietGauge.mat";
        private const string BaseTexPath    = "Assets/_Game/Models/Gauge/Textures/Gauge_PBR_BaseColor.png";
        private const string NormalTexPath  = "Assets/_Game/Models/Gauge/Textures/Gauge_PBR_Normal.png";
        private const string MetalTexPath   = "Assets/_Game/Models/Gauge/Textures/Gauge_PBR_MetallicSmoothness.png";

        private const string ValvePrefabPath  = "Assets/HurricaneVR/TechDemo/Assets/Environment/Pipes/pipe_valve.prefab";
        private const string LeverPrefabPath  = "Assets/HurricaneVR/TechDemo/Assets/Interactables/PullLevers/PullLever1.prefab";
        private const string ButtonPrefabPath = "Assets/HurricaneVR/TechDemo/Assets/Interactables/Buttons/Button.prefab";

        private const string ContainerName = "Pulpit_Interakcje";

        [MenuItem("Tools/ChernobylVR/Clear Control Panel (Usuń Pulpit_Interakcje)")]
        public static void ClearControlPanel()
        {
            GameObject existing = GameObject.Find(ContainerName);
            if (existing == null)
            {
                Debug.Log($"[ControlPanelSetup] Nie znaleziono '{ContainerName}' w scenie.");
                return;
            }

            Undo.DestroyObjectImmediate(existing);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[ControlPanelSetup] Usunięto '{ContainerName}'.");
        }

        [MenuItem("Tools/ChernobylVR/Setup Control Panel (Gauges + Valve + Pumps)")]
        public static void SetupControlPanel()
        {
            GameObject existing = GameObject.Find(ContainerName);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog(
                    "ChernobylVR — Control Panel Setup",
                    $"Obiekt '{ContainerName}' już istnieje w scenie.\nCzy chcesz go zastąpić nową konfiguracją?",
                    "Tak, zastąp",
                    "Anuluj"))
                {
                    return;
                }

                Undo.DestroyObjectImmediate(existing);
            }

            Vector3 basePos = new Vector3(0.4f, 1.15f, -7.8f);
            GameObject centralPanel = GameObject.Find("Panel_centralny");
            if (centralPanel != null)
            {
                basePos = centralPanel.transform.position + new Vector3(0f, 0.45f, 0.2f);
            }

            GameObject container = new GameObject(ContainerName);
            Undo.RegisterCreatedObjectUndo(container, "Create Pulpit_Interakcje");
            container.transform.SetPositionAndRotation(basePos, Quaternion.identity);

            Material gaugeMat = GetOrCreateGaugeMaterial();

            // 1. Trzy zegary analogowe (górny rząd, szeroki rozstaw co 0.38 m)
            CreateGauge(container.transform, "Zegar_Temperatura", "TEMP. RDZENIA",
                AnalogGauge.GaugeType.CoreTemp, new Vector3(-0.38f, 0.55f, -0.15f), gaugeMat);

            CreateGauge(container.transform, "Zegar_Moc", "MOC [MW]",
                AnalogGauge.GaugeType.Power, new Vector3(0.0f, 0.55f, -0.15f), gaugeMat);

            CreateGauge(container.transform, "Zegar_Cisnienie", "CISNIENIE [MPa]",
                AnalogGauge.GaugeType.CoolantPressure, new Vector3(0.38f, 0.55f, -0.15f), gaugeMat);

            // 2. Zawór chłodziwa (po lewej stronie pulpitu)
            CreateCoolantValve(container.transform, new Vector3(-0.65f, 0.22f, 0.20f));

            // 3. Dwa przełączniki pomp (środek dolnego rzędu)
            CreatePumpSwitch(container.transform, 0, new Vector3(-0.18f, 0.15f, 0.28f));
            CreatePumpSwitch(container.transform, 1, new Vector3(0.08f, 0.15f, 0.28f));

            // 4. Przycisk awaryjnego upustu pary (po prawej stronie dolnego rzędu)
            CreatePressureReliefButton(container.transform, new Vector3(0.45f, 0.16f, 0.26f));

            // 5. Etykieta dla istniejącej w scenie dźwigni mocy reaktora (PullLever1)
            CreateControlRodLeverLabel(container.transform);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = container;

            Debug.Log("[ControlPanelSetup] Utworzono Pulpit_Interakcje (3x AnalogGauge, 1x CoolantValve, 2x CoolantPumpSwitch, 1x PressureReliefButton + etykieta MOC REAKTORA).");
        }

        private static void CreateGauge(
            Transform parent,
            string objName,
            string labelText,
            AnalogGauge.GaugeType gaugeType,
            Vector3 localPos,
            Material gaugeMat)
        {
            GameObject gaugePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GaugeModelPath);
            GameObject gaugeObj;

            if (gaugePrefab != null)
            {
                gaugeObj = (GameObject)PrefabUtility.InstantiatePrefab(gaugePrefab, parent);
            }
            else
            {
                Debug.LogWarning($"[ControlPanelSetup] Nie znaleziono modelu zegara pod '{GaugeModelPath}'. Tworzę zastępczy obiekt.");
                gaugeObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                gaugeObj.transform.SetParent(parent, false);
            }

            gaugeObj.name = objName;
            gaugeObj.transform.localPosition = localPos;
            gaugeObj.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            NormalizeMaxDimension(gaugeObj, 0.22f);

            if (gaugeMat != null)
            {
                foreach (var renderer in gaugeObj.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.gameObject.name.Contains("Glass"))
                    {
                        renderer.sharedMaterial = gaugeMat;
                    }
                }
            }

            Transform needle = FindChildRecursive(gaugeObj.transform, "Gauge_Needle");

            GameObject lightObj = new GameObject("AlarmLight");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.localPosition = localPos + new Vector3(0f, 0.14f, 0.02f);
            Light alarmLight = lightObj.AddComponent<Light>();
            alarmLight.type = LightType.Point;
            alarmLight.color = Color.red;
            alarmLight.range = 0.5f;
            alarmLight.intensity = 2.0f;
            alarmLight.enabled = false;

            AnalogGauge gauge = gaugeObj.AddComponent<AnalogGauge>();
            SerializedObject so = new SerializedObject(gauge);
            so.FindProperty("_needle").objectReferenceValue = needle != null ? needle : gaugeObj.transform;
            so.FindProperty("_axis").enumValueIndex = (int)AnalogGauge.GaugeAxis.Z_OśWskazówkiPionowej;
            so.FindProperty("_minAngle").floatValue = -120f;
            so.FindProperty("_maxAngle").floatValue = 120f;
            so.FindProperty("_type").enumValueIndex = (int)gaugeType;
            so.FindProperty("_warningLight").objectReferenceValue = alarmLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel(parent, $"Label_{objName}", labelText, localPos + new Vector3(0f, -0.15f, 0.04f), 0.16f);
        }

        private static void CreateCoolantValve(Transform parent, Vector3 localPos)
        {
            GameObject valvePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValvePrefabPath);
            if (valvePrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu zaworu: {ValvePrefabPath}");
                return;
            }

            GameObject valveRoot = (GameObject)PrefabUtility.InstantiatePrefab(valvePrefab, parent);
            valveRoot.name = "Zawor_Chlodziwa";
            valveRoot.transform.localPosition = localPos;
            valveRoot.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            NormalizeMaxDimension(valveRoot, 0.24f);

            HVRRotationTracker tracker = valveRoot.GetComponentInChildren<HVRRotationTracker>(true);
            GameObject targetObj = tracker != null ? tracker.gameObject : valveRoot;

            if (targetObj.GetComponent<CoolantValve>() == null)
            {
                CoolantValve valve = targetObj.AddComponent<CoolantValve>();
                SerializedObject so = new SerializedObject(valve);
                so.FindProperty("_valveType").enumValueIndex = (int)CoolantValve.ValveType.CoolantFlow;
                so.FindProperty("_invertDirection").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            CreateWorldLabel(parent, "Label_Zawor_Chlodziwa", "CHLODZIWO", localPos + new Vector3(0f, -0.15f, 0.06f), 0.15f);
        }

        private static void CreatePumpSwitch(Transform parent, int pumpIndex, Vector3 localPos)
        {
            GameObject leverPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeverPrefabPath);
            if (leverPrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu przełącznika: {LeverPrefabPath}");
                return;
            }

            GameObject switchRoot = (GameObject)PrefabUtility.InstantiatePrefab(leverPrefab, parent);
            switchRoot.name = $"Przelacznik_Pompa_{pumpIndex + 1}";
            switchRoot.transform.localPosition = localPos;
            switchRoot.transform.localRotation = Quaternion.Euler(-75f, 0f, 0f);
            NormalizeMaxDimension(switchRoot, 0.16f);

            GameObject lightObj = new GameObject($"PumpIndicatorLight_{pumpIndex + 1}");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.localPosition = localPos + new Vector3(0f, 0.11f, -0.02f);
            Light indicatorLight = lightObj.AddComponent<Light>();
            indicatorLight.type = LightType.Point;
            indicatorLight.color = new Color(0.2f, 1f, 0.35f);
            indicatorLight.range = 0.3f;
            indicatorLight.intensity = 1.5f;
            indicatorLight.enabled = true;

            HVRRotationTracker tracker = switchRoot.GetComponentInChildren<HVRRotationTracker>(true);
            GameObject targetObj = tracker != null ? tracker.gameObject : switchRoot;

            if (targetObj.GetComponent<CoolantPumpSwitch>() == null)
            {
                CoolantPumpSwitch pumpSwitch = targetObj.AddComponent<CoolantPumpSwitch>();
                SerializedObject so = new SerializedObject(pumpSwitch);
                so.FindProperty("_pumpIndex").intValue = pumpIndex;
                so.FindProperty("_upIsOn").boolValue = true;
                so.FindProperty("_indicatorLight").objectReferenceValue = indicatorLight;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            CreateWorldLabel(parent, $"Label_Pompa_{pumpIndex + 1}", $"POMPA {pumpIndex + 1}", localPos + new Vector3(0f, -0.11f, 0.04f), 0.14f);
        }

        private static void CreatePressureReliefButton(Transform parent, Vector3 localPos)
        {
            GameObject buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
            if (buttonPrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu przycisku: {ButtonPrefabPath}");
                return;
            }

            GameObject btnRoot = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent);
            btnRoot.name = "Przycisk_Upust_Pary";
            btnRoot.transform.localPosition = localPos;
            btnRoot.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            NormalizeMaxDimension(btnRoot, 0.18f);

            GameObject lightObj = new GameObject("SteamReliefReadyLight");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.localPosition = localPos + new Vector3(0f, 0.12f, -0.02f);
            Light readyLight = lightObj.AddComponent<Light>();
            readyLight.type = LightType.Point;
            readyLight.color = new Color(0.2f, 0.9f, 1f);
            readyLight.range = 0.35f;
            readyLight.intensity = 1.6f;
            readyLight.enabled = true;

            PressureReliefButton relief = btnRoot.AddComponent<PressureReliefButton>();
            SerializedObject so = new SerializedObject(relief);
            so.FindProperty("_pressureDrop").floatValue = 3.5f;
            so.FindProperty("_cooldownSeconds").floatValue = 8f;
            so.FindProperty("_readyLight").objectReferenceValue = readyLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel(parent, "Label_Upust_Pary", "UPUST PARY", localPos + new Vector3(0f, -0.11f, 0.04f), 0.14f);
        }

        private static void CreateControlRodLeverLabel(Transform parent)
        {
            ControlRodLever lever = Object.FindFirstObjectByType<ControlRodLever>();
            if (lever == null)
            {
                Debug.LogWarning("[ControlPanelSetup] Nie znaleziono ControlRodLever (PullLever1) w scenie — pomijam etykietę MOC REAKTORA.");
                return;
            }

            Transform leverRoot = lever.transform.root != null ? lever.transform.root : lever.transform;
            Vector3 worldPos = leverRoot.position + new Vector3(0f, -0.05f, 0.12f);
            Vector3 localPos = parent.InverseTransformPoint(worldPos);
            CreateWorldLabel(parent, "Label_Moc_Reaktora", "MOC REAKTORA", localPos, 0.15f);
        }

        private static void NormalizeMaxDimension(GameObject obj, float targetMaxMeters)
        {
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            float maxDim = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDim > 0.0001f)
            {
                float scaleFactor = targetMaxMeters / maxDim;
                obj.transform.localScale *= scaleFactor;
            }
        }

        private static void CreateWorldLabel(Transform parent, string name, string text, Vector3 localPos, float fontSize)
        {
            GameObject labelObj = new GameObject(name);
            labelObj.transform.SetParent(parent, false);
            labelObj.transform.localPosition = localPos;
            labelObj.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);

            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize * 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.85f, 0.92f, 0.85f, 1f);

            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(0.4f, 0.1f);
        }

        private static Material GetOrCreateGaugeMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(GaugeMatPath);
            if (existing != null) return existing;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return null;

            Material mat = new Material(urpLit);

            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseTexPath);
            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);

            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTexPath);
            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
            }

            Texture2D metalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MetalTexPath);
            if (metalTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            AssetDatabase.CreateAsset(mat, GaugeMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            foreach (Transform child in root)
            {
                if (child.name == targetName) return child;
                Transform found = FindChildRecursive(child, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
