using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using ChernobylVR.Instruments;
using ChernobylVR.Core;

namespace ChernobylVR.EditorTools
{
    [InitializeOnLoad]
    public static class SovietGaugeSetup
    {
        private const string RootFolder = "Assets/Unity_Soviet_Gauge";
        private const string TexturesFolder = RootFolder + "/Textures";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string ModelsFolder = RootFolder + "/Models";
        private const string PrefabsFolder = RootFolder + "/Prefabs";

        static SovietGaugeSetup()
        {
            EditorApplication.delayCall += ExecuteSetupOnce;
        }

        [MenuItem("ChernobylVR/Setup Soviet Gauge Now")]
        public static void ExecuteSetup()
        {
            ExecuteSetupInternal(true);
        }

        private static void ExecuteSetupOnce()
        {
            // Only auto-run if the prefab doesn't exist yet
            string prefabPath = $"{PrefabsFolder}/Gauge_Soviet_Pressure_Interactive.prefab";
            if (!File.Exists(prefabPath))
            {
                ExecuteSetupInternal(false);
            }
        }

        private static void ExecuteSetupInternal(bool force)
        {
            Debug.Log("[SovietGaugeSetup] Rozpoczynam konfigurację manometru radzieckiego...");

            EnsureDirectories();
            ConfigureTextureImporters();
            Material[] mats = SetupMaterials();
            SetupModelImporters(mats);
            GameObject interactivePrefab = CreateInteractivePrefab();
            CreateLODGroupPrefab();
            PlaceGaugeInActiveScene(interactivePrefab);

            AssetDatabase.SaveAssets();
            Debug.Log("<color=green>[SovietGaugeSetup] Manometr radziecki został pomyślnie skonfigurowany i dodany na scenę!</color>");
        }

        private static void EnsureDirectories()
        {
            if (!AssetDatabase.IsValidFolder(RootFolder)) AssetDatabase.CreateFolder("Assets", "Unity_Soviet_Gauge");
            if (!AssetDatabase.IsValidFolder(TexturesFolder)) AssetDatabase.CreateFolder(RootFolder, "Textures");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(RootFolder, "Materials");
            if (!AssetDatabase.IsValidFolder(ModelsFolder)) AssetDatabase.CreateFolder(RootFolder, "Models");
            if (!AssetDatabase.IsValidFolder(PrefabsFolder)) AssetDatabase.CreateFolder(RootFolder, "Prefabs");
        }

        private static void ConfigureTextureImporters()
        {
            SetTextureConfig($"{TexturesFolder}/Gauge_AI_BaseColor.png", false, true);
            SetTextureConfig($"{TexturesFolder}/Gauge_AI_MetallicSmoothness.png", false, false);
            SetTextureConfig($"{TexturesFolder}/Gauge_PBR_Normal.png", true, false);
            SetTextureConfig($"{TexturesFolder}/Gauge_PBR_MetallicSmoothness.png", false, false);
            SetTextureConfig($"{TexturesFolder}/Gauge_PBR_BaseColor.png", false, true);
            SetTextureConfig($"{TexturesFolder}/Gauge_PBR_Metallic.png", false, false);
            SetTextureConfig($"{TexturesFolder}/Gauge_PBR_Roughness.png", false, false);
        }

        private static void SetTextureConfig(string path, bool isNormal, bool sRGB)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (isNormal)
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }
                }
                else
                {
                    if (importer.textureType != TextureImporterType.Default)
                    {
                        importer.textureType = TextureImporterType.Default;
                        dirty = true;
                    }
                    if (importer.sRGBTexture != sRGB)
                    {
                        importer.sRGBTexture = sRGB;
                        dirty = true;
                    }
                    if (!sRGB)
                    {
                        importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    Debug.Log($"[SovietGaugeSetup] Zaktualizowano importer tekstury: {path}");
                }
            }
        }

        private static Material[] SetupMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            Texture2D aiBase = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Gauge_AI_BaseColor.png");
            Texture2D aiMetalSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Gauge_AI_MetallicSmoothness.png");
            Texture2D pbrNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Gauge_PBR_Normal.png");

            // 1. Dial Face
            Material matDial = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Dial_Face.mat", litShader);
            matDial.SetColor("_BaseColor", Color.white);
            if (aiBase != null) matDial.SetTexture("_BaseMap", aiBase);
            if (pbrNormal != null) { matDial.SetTexture("_BumpMap", pbrNormal); matDial.EnableKeyword("_NORMALMAP"); }
            if (aiMetalSmooth != null) { matDial.SetTexture("_MetallicGlossMap", aiMetalSmooth); matDial.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            matDial.SetFloat("_Metallic", 1f);
            matDial.SetFloat("_Smoothness", 1f);
            matDial.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
            EditorUtility.SetDirty(matDial);

            // 2. Brass Bezel
            Material matBrass = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Brass_Bezel.mat", litShader);
            matBrass.SetColor("_BaseColor", new Color(0.85f, 0.68f, 0.32f, 1f));
            matBrass.SetFloat("_Metallic", 0.90f);
            matBrass.SetFloat("_Smoothness", 0.75f);
            if (pbrNormal != null) { matBrass.SetTexture("_BumpMap", pbrNormal); matBrass.SetFloat("_BumpScale", 0.5f); matBrass.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(matBrass);

            // 3. Housing Chipped
            Material matHousing = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Housing_Chipped.mat", litShader);
            matHousing.SetColor("_BaseColor", new Color(0.18f, 0.26f, 0.22f, 1f));
            matHousing.SetFloat("_Metallic", 0.35f);
            matHousing.SetFloat("_Smoothness", 0.45f);
            if (pbrNormal != null) { matHousing.SetTexture("_BumpMap", pbrNormal); matHousing.SetFloat("_BumpScale", 1.0f); matHousing.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(matHousing);

            // 4. Needle
            Material matNeedle = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Needle.mat", litShader);
            matNeedle.SetColor("_BaseColor", new Color(0.88f, 0.12f, 0.08f, 1f));
            matNeedle.SetFloat("_Metallic", 0.10f);
            matNeedle.SetFloat("_Smoothness", 0.65f);
            EditorUtility.SetDirty(matNeedle);

            // 5. Glass
            Material matGlass = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Glass.mat", litShader);
            matGlass.SetFloat("_Surface", 1f); // Transparent
            matGlass.SetFloat("_Blend", 0f);   // Alpha
            matGlass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            matGlass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            matGlass.SetFloat("_ZWrite", 0f);
            matGlass.SetColor("_BaseColor", new Color(0.88f, 0.94f, 1.0f, 0.15f));
            matGlass.SetFloat("_Metallic", 0f);
            matGlass.SetFloat("_Smoothness", 0.95f);
            matGlass.SetOverrideTag("RenderType", "Transparent");
            matGlass.renderQueue = 3000;
            matGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(matGlass);

            // 6. LOD / AI Material
            Material matAI = GetOrCreateMaterial($"{MaterialsFolder}/Mat_Soviet_Gauge_AI.mat", litShader);
            matAI.SetColor("_BaseColor", Color.white);
            if (aiBase != null) matAI.SetTexture("_BaseMap", aiBase);
            if (pbrNormal != null) { matAI.SetTexture("_BumpMap", pbrNormal); matAI.EnableKeyword("_NORMALMAP"); }
            if (aiMetalSmooth != null) { matAI.SetTexture("_MetallicGlossMap", aiMetalSmooth); matAI.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            matAI.SetFloat("_Metallic", 1f);
            matAI.SetFloat("_Smoothness", 1f);
            matAI.SetFloat("_SmoothnessTextureChannel", 0f);
            EditorUtility.SetDirty(matAI);

            return new Material[] { matDial, matBrass, matHousing, matNeedle, matGlass, matAI };
        }

        private static Material GetOrCreateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        private static void SetupModelImporters(Material[] mats)
        {
            // Remap materials on FBX
            string fbxPath = $"{ModelsFolder}/Gauge_Soviet_Pressure_Interactive.fbx";
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
                importer.SaveAndReimport();
            }
        }

        private static GameObject CreateInteractivePrefab()
        {
            string fbxPath = $"{ModelsFolder}/Gauge_Soviet_Pressure_Interactive.fbx";
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[SovietGaugeSetup] Nie znaleziono {fbxPath}!");
                return null;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (instance == null) instance = UnityEngine.Object.Instantiate(fbxAsset);
            instance.name = "Gauge_Soviet_Pressure_Interactive";

            // Materials
            Material matDial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Dial_Face.mat");
            Material matBrass = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Brass_Bezel.mat");
            Material matHousing = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Housing_Chipped.mat");
            Material matNeedle = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Needle.mat");
            Material matGlass = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Glass.mat");

            AssignMaterialToChild(instance, "Gauge_Dial", matDial);
            AssignMaterialToChild(instance, "Gauge_Brass_Bezel", matBrass);
            AssignMaterialToChild(instance, "Gauge_Housing", matHousing);
            AssignMaterialToChild(instance, "Gauge_Needle", matNeedle);
            AssignMaterialToChild(instance, "Gauge_Screws", matBrass);
            AssignMaterialToChild(instance, "Gauge_Glass", matGlass);

            // Add AnalogGaugeController
            AnalogGaugeController controller = instance.GetComponent<AnalogGaugeController>();
            if (controller == null) controller = instance.AddComponent<AnalogGaugeController>();

            Transform needleChild = instance.transform.Find("Gauge_Needle");
            SerializedObject soCtrl = new SerializedObject(controller);
            if (needleChild != null)
            {
                soCtrl.FindProperty("needleTransform").objectReferenceValue = needleChild;
            }
            soCtrl.FindProperty("rotationAxis").vector3Value = Vector3.forward;
            soCtrl.FindProperty("minValue").floatValue = 0f;
            soCtrl.FindProperty("maxValue").floatValue = 160f;
            soCtrl.FindProperty("minAngle").floatValue = -135f;
            soCtrl.FindProperty("maxAngle").floatValue = 135f;
            soCtrl.FindProperty("enableJitter").boolValue = true;
            soCtrl.FindProperty("warningThreshold").floatValue = 100f;
            soCtrl.FindProperty("canGetStuck").boolValue = true;
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            // Configure Gauge_Glass for VR Tap
            Transform glassChild = instance.transform.Find("Gauge_Glass");
            if (glassChild != null)
            {
                Collider col = glassChild.GetComponent<Collider>();
                if (col == null)
                {
                    MeshCollider mc = glassChild.gameObject.AddComponent<MeshCollider>();
                    mc.convex = true;
                    mc.isTrigger = true;
                }
                VRGaugeTapReceiver tapReceiver = glassChild.GetComponent<VRGaugeTapReceiver>();
                if (tapReceiver == null) tapReceiver = glassChild.gameObject.AddComponent<VRGaugeTapReceiver>();

                SerializedObject soTap = new SerializedObject(tapReceiver);
                soTap.FindProperty("gaugeController").objectReferenceValue = controller;
                soTap.ApplyModifiedPropertiesWithoutUndo();
            }

            // Save Prefab
            string prefabPath = $"{PrefabsFolder}/Gauge_Soviet_Pressure_Interactive.prefab";
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(instance, prefabPath, InteractionMode.AutomatedAction);
            UnityEngine.Object.DestroyImmediate(instance);

            Debug.Log($"[SovietGaugeSetup] Utworzono prefab interaktywny: {prefabPath}");
            return savedPrefab;
        }

        private static void CreateLODGroupPrefab()
        {
            string lod0Path = $"{ModelsFolder}/Gauge_Soviet_Pressure_LOD0.fbx";
            string lod1Path = $"{ModelsFolder}/Gauge_Soviet_Pressure_LOD1.fbx";
            string lod2Path = $"{ModelsFolder}/Gauge_Soviet_Pressure_LOD2.fbx";

            GameObject lod0Asset = AssetDatabase.LoadAssetAtPath<GameObject>(lod0Path);
            GameObject lod1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(lod1Path);
            GameObject lod2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(lod2Path);

            if (lod0Asset == null || lod1Asset == null || lod2Asset == null)
            {
                Debug.LogWarning("[SovietGaugeSetup] Brak modeli LOD0/1/2, pomijam LODGroup.");
                return;
            }

            GameObject root = new GameObject("Gauge_Soviet_LODGroup");
            LODGroup lodGroup = root.AddComponent<LODGroup>();

            Material matAI = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Mat_Soviet_Gauge_AI.mat");

            GameObject inst0 = UnityEngine.Object.Instantiate(lod0Asset, root.transform);
            inst0.name = "LOD0";
            AssignMaterialRecursively(inst0, matAI);

            GameObject inst1 = UnityEngine.Object.Instantiate(lod1Asset, root.transform);
            inst1.name = "LOD1";
            AssignMaterialRecursively(inst1, matAI);

            GameObject inst2 = UnityEngine.Object.Instantiate(lod2Asset, root.transform);
            inst2.name = "LOD2";
            AssignMaterialRecursively(inst2, matAI);

            Renderer[] r0 = inst0.GetComponentsInChildren<Renderer>();
            Renderer[] r1 = inst1.GetComponentsInChildren<Renderer>();
            Renderer[] r2 = inst2.GetComponentsInChildren<Renderer>();

            LOD[] lods = new LOD[3];
            lods[0] = new LOD(0.6f, r0);
            lods[1] = new LOD(0.3f, r1);
            lods[2] = new LOD(0.05f, r2);

            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();

            string prefabPath = $"{PrefabsFolder}/Gauge_Soviet_LODGroup.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            Debug.Log($"[SovietGaugeSetup] Utworzono prefab LOD Group: {prefabPath}");
        }

        private static void AssignMaterialToChild(GameObject root, string childName, Material mat)
        {
            if (mat == null) return;
            Transform child = root.transform.Find(childName);
            if (child != null)
            {
                Renderer rend = child.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = mat;
                }
            }
        }

        private static void AssignMaterialRecursively(GameObject go, Material mat)
        {
            if (mat == null) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
            }
        }

        private static void PlaceGaugeInActiveScene(GameObject prefab)
        {
            if (prefab == null) return;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded)
            {
                Debug.LogWarning("[SovietGaugeSetup] Brak aktywnej załadowanej sceny.");
                return;
            }

            Vector3 targetPosition = new Vector3(-1.235f, 1.015f, -0.776f);
            Quaternion targetRotation = Quaternion.identity;

            // Check if placeholder Zegar_Rdzen exists
            GameObject placeholder = GameObject.Find("Zegar_Rdzen");
            if (placeholder != null)
            {
                targetPosition = placeholder.transform.position;
                targetRotation = placeholder.transform.rotation;
                Debug.Log($"[SovietGaugeSetup] Zastępuję obiekt zastępczy {placeholder.name} na pozycji {targetPosition}.");
                UnityEngine.Object.DestroyImmediate(placeholder);
            }

            // Check if Gauge_Soviet_Pressure_Interactive is already on scene
            GameObject existing = GameObject.Find("Gauge_Soviet_Pressure_Interactive");
            if (existing != null)
            {
                Debug.Log("[SovietGaugeSetup] Manometr już istnieje na scenie. Aktualizuję jego pozycję i komponenty.");
                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject gaugeObj = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (gaugeObj == null) gaugeObj = UnityEngine.Object.Instantiate(prefab);

            gaugeObj.name = "Gauge_Soviet_Pressure_Interactive";
            gaugeObj.transform.position = targetPosition;
            gaugeObj.transform.rotation = targetRotation;
            gaugeObj.transform.localScale = Vector3.one;

            AnalogGaugeController gaugeCtrl = gaugeObj.GetComponent<AnalogGaugeController>();

            // Wire to ReactorCoreSimulation event on GAME_LOGIC
            ReactorCoreSimulation sim = UnityEngine.Object.FindAnyObjectByType<ReactorCoreSimulation>();
            if (sim != null && gaugeCtrl != null)
            {
                // Remove any existing calls to avoid duplicates
                int callCount = sim.OnPressureChanged.GetPersistentEventCount();
                bool alreadyConnected = false;
                for (int i = 0; i < callCount; i++)
                {
                    if (sim.OnPressureChanged.GetPersistentTarget(i) == (UnityEngine.Object)gaugeCtrl)
                    {
                        alreadyConnected = true;
                        break;
                    }
                }

                if (!alreadyConnected)
                {
                    UnityEventTools.AddPersistentListener(sim.OnPressureChanged, gaugeCtrl.SetValue);
                    EditorUtility.SetDirty(sim);
                    Debug.Log("[SovietGaugeSetup] Pomyślnie podpięto UnityEvent ReactorCoreSimulation.OnPressureChanged -> AnalogGaugeController.SetValue!");
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SovietGaugeSetup] Zapisano scenę {scene.name} ze skonfigurowanym manometrem radzieckim.");
        }
    }
}
