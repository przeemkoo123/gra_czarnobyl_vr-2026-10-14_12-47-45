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
    /// Narzędzie edytorowe do ustawienia interaktywnych elementów pulpitu sterowni (Pulpit_Interakcje)
    /// bezpośrednio na powierzchni stołu kontrolnego Panel_centralny:
    /// 3x AnalogGauge na skośnym panelu górnym, 1x CoolantValve, 2x CoolantPumpSwitch, 1x PressureReliefButton.
    /// Wykorzystuje raycast na MeshCollider stołu, aby dopasować pozycję i nachylenie bez żadnych szczelin.
    /// </summary>
    public static class ControlPanelSetup
    {
        private const string GaugeModelPath = "Assets/_Game/Models/Gauge/Gauge_Soviet_Pressure_Interactive.fbx";
        private const string GaugeMatPath   = "Assets/_Game/Models/Gauge/M_SovietGauge.mat";
        private const string GaugeGlassMatPath = "Assets/_Game/Materials/Panele/M_Wskaznik1_Szklo.mat";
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

            GameObject centralPanel = GameObject.Find("Panel_bez_Centralny");
            if (centralPanel == null) centralPanel = GameObject.Find("Panel_centralny");
            Collider panelCollider = centralPanel != null ? centralPanel.GetComponentInChildren<Collider>() : null;
            if (centralPanel != null && panelCollider == null)
            {
                MeshFilter mf = centralPanel.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    panelCollider = mc;
                }
            }

            GameObject container = new GameObject(ContainerName);
            Undo.RegisterCreatedObjectUndo(container, "Create Pulpit_Interakcje");
            container.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Material gaugeMat = GetOrCreateGaugeMaterial();

            // 1. Trzy zegary analogowe na górnym skośnym panelu (Z = -8.58)
            CreateGauge(container.transform, panelCollider, "Zegar_Temperatura", "TEMP. RDZENIA",
                AnalogGauge.GaugeType.CoreTemp, -0.33f, -8.58f, gaugeMat);

            CreateGauge(container.transform, panelCollider, "Zegar_Moc", "MOC [MW]",
                AnalogGauge.GaugeType.Power, 0.03f, -8.58f, gaugeMat);

            CreateGauge(container.transform, panelCollider, "Zegar_Cisnienie", "CISNIENIE [MPa]",
                AnalogGauge.GaugeType.CoolantPressure, 0.39f, -8.58f, gaugeMat);

            // 2. Zawór chłodziwa (po lewej stronie dolnego pulpitu)
            CreateCoolantValve(container.transform, panelCollider, -0.765f, -8.02f);

            // 3. Dwa przełączniki pomp (lewa-środek dolnego pulpitu)
            CreatePumpSwitch(container.transform, panelCollider, 0, -0.27f, -8.15f);
            CreatePumpSwitch(container.transform, panelCollider, 1, -0.05f, -8.15f);

            // 4. Przycisk awaryjnego upustu pary (po prawej stronie dolnego pulpitu)
            CreatePressureReliefButton(container.transform, panelCollider, 0.79f, -7.97f);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = container;

            Debug.Log("[ControlPanelSetup] Utworzono Pulpit_Interakcje dopasowany do kształtu Panel_centralny (bez szczelin, z kolizjami).");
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

        private static void CreateGauge(
            Transform parent,
            Collider panelCollider,
            string objName,
            string labelText,
            AnalogGauge.GaugeType gaugeType,
            float worldX,
            float worldZ,
            Material gaugeMat)
        {
            GameObject gaugePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GaugeModelPath);
            GameObject gaugeObj = gaugePrefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(gaugePrefab, parent)
                : GameObject.CreatePrimitive(PrimitiveType.Cylinder);

            if (gaugePrefab == null) gaugeObj.transform.SetParent(parent, false);

            gaugeObj.name = objName;
            float scale = 1.15f;
            gaugeObj.transform.localScale = Vector3.one * scale;

            SamplePanelSurface(panelCollider, worldX, worldZ, 0.86f, new Vector3(0f, 0.774f, 0.633f), out Vector3 surfPoint, out Vector3 normal);

            Vector3 upSlope = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            if (upSlope.sqrMagnitude < 0.001f) upSlope = Vector3.up;

            // Tarcza zegara patrzy w +Z; tył obudowy znajduje się na local Z = 0
            gaugeObj.transform.rotation = Quaternion.LookRotation(normal, upSlope);
            gaugeObj.transform.position = surfPoint - normal * 0.002f;

            if (gaugeObj.GetComponent<BoxCollider>() == null)
            {
                BoxCollider col = gaugeObj.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, -0.015f, 0.0325f);
                col.size = new Vector3(0.216f, 0.246f, 0.065f);
            }

            Material glassMat = AssetDatabase.LoadAssetAtPath<Material>(GaugeGlassMatPath);
            foreach (var renderer in gaugeObj.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.gameObject.name.Contains("Glass"))
                {
                    if (glassMat != null) renderer.sharedMaterial = glassMat;
                }
                else if (gaugeMat != null)
                {
                    renderer.sharedMaterial = gaugeMat;
                }
            }

            Transform needle = FindChildRecursive(gaugeObj.transform, "Gauge_Needle");

            // Subtelne podświetlenie tarczy wewnątrz zegara (ciepła żarówka pod górną krawędzią ramki)
            GameObject backlightObj = new GameObject($"GaugeBacklight_{objName}");
            backlightObj.transform.SetParent(parent, false);
            backlightObj.transform.position = surfPoint + normal * (0.072f * scale) + upSlope * (0.026f * scale);
            Light backlight = backlightObj.AddComponent<Light>();
            backlight.type = LightType.Point;
            backlight.color = new Color(1.0f, 0.88f, 0.68f, 1.0f);
            backlight.range = 0.20f;
            backlight.intensity = 0.12f;
            backlight.shadows = LightShadows.None;
            backlight.enabled = true;

            GameObject lightObj = new GameObject("AlarmLight");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.position = surfPoint + upSlope * 0.155f + normal * 0.045f;
            Light alarmLight = lightObj.AddComponent<Light>();
            alarmLight.type = LightType.Point;
            alarmLight.color = Color.red;
            alarmLight.range = 0.45f;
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

            CreateWorldLabel(parent, $"Label_{objName}", labelText,
                surfPoint - upSlope * 0.165f + normal * 0.005f,
                Quaternion.LookRotation(-normal, upSlope), 0.14f);
        }

        private static void CreateCoolantValve(Transform parent, Collider panelCollider, float worldX, float worldZ)
        {
            GameObject valvePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValvePrefabPath);
            if (valvePrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu zaworu: {ValvePrefabPath}");
                return;
            }

            GameObject valveRoot = (GameObject)PrefabUtility.InstantiatePrefab(valvePrefab, parent);
            valveRoot.name = "Zawor_Chlodziwa";
            float scale = 0.55f;
            valveRoot.transform.localScale = Vector3.one * scale;

            SamplePanelSurface(panelCollider, worldX, worldZ, 0.706f, new Vector3(0f, 0.996f, 0.085f), out Vector3 surfPoint, out Vector3 normal);
            Vector3 fwd = Vector3.ProjectOnPlane(Vector3.back, normal).normalized;
            valveRoot.transform.rotation = Quaternion.LookRotation(fwd, normal);
            // Spód korpusu zaworu znajduje się na local Y = -0.1287
            valveRoot.transform.position = surfPoint + normal * (0.1287f * scale - 0.003f);

            HVRRotationTracker tracker = valveRoot.GetComponentInChildren<HVRRotationTracker>(true);
            GameObject targetObj = tracker != null ? tracker.gameObject : valveRoot;

            var grabbable = valveRoot.GetComponentInChildren<HurricaneVR.Framework.Core.HVRGrabbable>(true);
            if (grabbable != null) grabbable.ParentHandModel = false;

            if (targetObj.GetComponent<CoolantValve>() == null)
            {
                CoolantValve valve = targetObj.AddComponent<CoolantValve>();
                SerializedObject so = new SerializedObject(valve);
                so.FindProperty("_valveType").enumValueIndex = (int)CoolantValve.ValveType.CoolantFlow;
                so.FindProperty("_invertDirection").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            SamplePanelSurface(panelCollider, worldX, worldZ + 0.12f, 0.695f, normal, out Vector3 lblPt, out Vector3 lblN);
            Vector3 lblFwd = Vector3.ProjectOnPlane(Vector3.back, lblN).normalized;
            CreateWorldLabel(parent, "Label_Zawor_Chlodziwa", "CHLODZIWO",
                lblPt + lblN * 0.004f, Quaternion.LookRotation(-lblN, lblFwd), 0.12f);
        }

        private static void CreatePumpSwitch(Transform parent, Collider panelCollider, int pumpIndex, float worldX, float worldZ)
        {
            GameObject leverPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeverPrefabPath);
            if (leverPrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu przełącznika: {LeverPrefabPath}");
                return;
            }

            GameObject switchRoot = (GameObject)PrefabUtility.InstantiatePrefab(leverPrefab, parent);
            switchRoot.name = $"Przelacznik_Pompa_{pumpIndex + 1}";
            float scale = 0.32f;
            switchRoot.transform.localScale = Vector3.one * scale;

            SamplePanelSurface(panelCollider, worldX, worldZ, 0.700f, new Vector3(0f, 0.996f, 0.085f), out Vector3 surfPoint, out Vector3 normal);

            // W PullLever1 płyta montażowa leży na local X = 0 i wchodzi w głąb -X; local +X kierujemy w normalną stołu
            Vector3 lx = normal;
            Vector3 lz = Vector3.ProjectOnPlane(Vector3.right, lx).normalized;
            Vector3 ly = Vector3.Cross(lz, lx).normalized;
            Matrix4x4 m = Matrix4x4.identity;
            m.SetColumn(0, lx);
            m.SetColumn(1, ly);
            m.SetColumn(2, lz);
            switchRoot.transform.rotation = m.rotation;
            switchRoot.transform.position = surfPoint - normal * 0.002f;

            GameObject lightObj = new GameObject($"PumpIndicatorLight_{pumpIndex + 1}");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.position = surfPoint + normal * 0.08f + Vector3.back * 0.06f;
            Light indicatorLight = lightObj.AddComponent<Light>();
            indicatorLight.type = LightType.Point;
            indicatorLight.color = new Color(0.2f, 1f, 0.35f);
            indicatorLight.range = 0.25f;
            indicatorLight.intensity = 1.4f;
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

            SamplePanelSurface(panelCollider, worldX, worldZ + 0.11f, 0.691f, normal, out Vector3 lblPt, out Vector3 lblN);
            Vector3 lblFwd = Vector3.ProjectOnPlane(Vector3.back, lblN).normalized;
            CreateWorldLabel(parent, $"Label_Pompa_{pumpIndex + 1}", $"POMPA {pumpIndex + 1}",
                lblPt + lblN * 0.004f, Quaternion.LookRotation(-lblN, lblFwd), 0.11f);
        }

        private static void CreatePressureReliefButton(Transform parent, Collider panelCollider, float worldX, float worldZ)
        {
            GameObject buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
            if (buttonPrefab == null)
            {
                Debug.LogError($"[ControlPanelSetup] Nie znaleziono prefabu przycisku: {ButtonPrefabPath}");
                return;
            }

            GameObject btnRoot = (GameObject)PrefabUtility.InstantiatePrefab(buttonPrefab, parent);
            btnRoot.name = "Przycisk_Upust_Pary";
            float scale = 0.90f;
            btnRoot.transform.localScale = Vector3.one * scale;

            SamplePanelSurface(panelCollider, worldX, worldZ, 0.688f, new Vector3(0f, 0.996f, 0.085f), out Vector3 surfPoint, out Vector3 normal);
            Vector3 fwd = Vector3.ProjectOnPlane(Vector3.back, normal).normalized;
            btnRoot.transform.rotation = Quaternion.LookRotation(fwd, normal);
            btnRoot.transform.position = surfPoint - normal * 0.002f;

            GameObject lightObj = new GameObject("SteamReliefReadyLight");
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.position = surfPoint + normal * 0.09f + Vector3.back * 0.08f;
            Light readyLight = lightObj.AddComponent<Light>();
            readyLight.type = LightType.Point;
            readyLight.color = new Color(0.2f, 0.9f, 1f);
            readyLight.range = 0.3f;
            readyLight.intensity = 1.5f;
            readyLight.enabled = true;

            PressureReliefButton relief = btnRoot.AddComponent<PressureReliefButton>();
            SerializedObject so = new SerializedObject(relief);
            so.FindProperty("_pressureDrop").floatValue = 3.5f;
            so.FindProperty("_cooldownSeconds").floatValue = 8f;
            so.FindProperty("_readyLight").objectReferenceValue = readyLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (btnRoot.GetComponent<VRButtonInteractable>() == null)
            {
                btnRoot.AddComponent<VRButtonInteractable>();
            }

            SamplePanelSurface(panelCollider, worldX, worldZ + 0.11f, 0.678f, normal, out Vector3 lblPt, out Vector3 lblN);
            Vector3 lblFwd = Vector3.ProjectOnPlane(Vector3.back, lblN).normalized;
            CreateWorldLabel(parent, "Label_Upust_Pary", "UPUST PARY",
                lblPt + lblN * 0.004f, Quaternion.LookRotation(-lblN, lblFwd), 0.11f);
        }

        private static void CreateWorldLabel(Transform parent, string name, string text, Vector3 worldPos, Quaternion worldRot, float fontSize)
        {
            GameObject labelObj = new GameObject(name);
            labelObj.transform.SetParent(parent, false);
            labelObj.transform.SetPositionAndRotation(worldPos, worldRot);

            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize * 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.85f, 0.92f, 0.85f, 1f);

            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(0.36f, 0.08f);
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
