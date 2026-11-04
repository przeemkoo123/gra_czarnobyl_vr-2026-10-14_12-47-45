#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class RoofMaterialSetup
{
    private const string SessionKey = "RoofMaterialSetup_AutoExecuted";

    public const string ColorTexPath = "Assets/Models/textures/Tiles133C_2K-JPG_Color.jpg";
    public const string NormalTexPath = "Assets/Models/textures/Tiles133C_2K-JPG_NormalGL.jpg";
    public const string RoughnessTexPath = "Assets/Models/textures/Tiles133C_2K-JPG_Roughness.jpg";

    public const string ModelPath = "Assets/_Game/Models/dach.fbx";
    public const string MaterialFolder = "Assets/_Game/Materials";
    public const string MaterialPath = "Assets/_Game/Materials/M_Dach.mat";
    public const string ShaderName = "Custom/URP_Seamless_HSV";

    static RoofMaterialSetup()
    {
        EditorApplication.delayCall += () =>
        {
            RunSetup(false);
        };
    }

    [MenuItem("Tools/Setup Roof Material")]
    public static void MenuSetup()
    {
        RunSetup(true);
    }

    public static void RunSetup(bool force)
    {
        if (!force && SessionState.GetBool(SessionKey, false))
        {
            return;
        }

        SessionState.SetBool(SessionKey, true);
        ExecuteSetup(force);
    }

    public static void ExecuteSetup(bool forceReimport)
    {
        Debug.Log("[RoofMaterialSetup] Starting roof material setup...");

        // -------------------------------------------------------------
        // KROK 2.1: Konfiguracja TextureImporter dla 3 tekstur
        // -------------------------------------------------------------
        SetupColorTexture(ColorTexPath, forceReimport);
        SetupNormalTexture(NormalTexPath, forceReimport);
        SetupRoughnessTexture(RoughnessTexPath, forceReimport);

        // -------------------------------------------------------------
        // KROK 2.2: Utworzenie i konfiguracja materiału M_Dach.mat
        // -------------------------------------------------------------
        Material roofMaterial = SetupRoofMaterial();
        if (roofMaterial == null)
        {
            Debug.LogError("[RoofMaterialSetup] Failed to create or load roof material!");
            return;
        }

        // -------------------------------------------------------------
        // KROK 2.3: Przypisanie materiału do modelu dach oraz sceny
        // -------------------------------------------------------------
        RemapModelMaterial(ModelPath, roofMaterial, forceReimport);
        AssignMaterialToSceneRoofObjects(roofMaterial);

        // -------------------------------------------------------------
        // KROK 2.4: Zapis zmian w bazie danych assetów
        // -------------------------------------------------------------
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[RoofMaterialSetup] Roof material setup completed successfully!");
    }

    private static void SetupColorTexture(string path, bool force)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not found at: {path}");
            return;
        }

        bool changed = false;
        if (!importer.sRGBTexture)
        {
            importer.sRGBTexture = true;
            changed = true;
        }
        if (importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            changed = true;
        }

        if (changed || force)
        {
            importer.SaveAndReimport();
            Debug.Log($"[RoofMaterialSetup] Configured Color texture at {path} (sRGB=true, wrapMode=Repeat)");
        }
    }

    private static void SetupNormalTexture(string path, bool force)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not found at: {path}");
            return;
        }

        bool changed = false;
        if (importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            changed = true;
        }
        if (importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            changed = true;
        }

        if (changed || force)
        {
            importer.SaveAndReimport();
            Debug.Log($"[RoofMaterialSetup] Configured Normal texture at {path} (textureType=NormalMap, wrapMode=Repeat)");
        }
    }

    private static void SetupRoughnessTexture(string path, bool force)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not found at: {path}");
            return;
        }

        bool changed = false;
        if (importer.textureType != TextureImporterType.Default)
        {
            importer.textureType = TextureImporterType.Default;
            changed = true;
        }
        if (importer.sRGBTexture)
        {
            importer.sRGBTexture = false;
            changed = true;
        }
        if (importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            changed = true;
        }

        if (changed || force)
        {
            importer.SaveAndReimport();
            Debug.Log($"[RoofMaterialSetup] Configured Roughness texture at {path} (textureType=Default, sRGB=false, wrapMode=Repeat)");
        }
    }

    private static Material SetupRoofMaterial()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            shader = Shader.Find("URP_Seamless_HSV");
        }

        if (shader == null)
        {
            Debug.LogError($"[RoofMaterialSetup] Could not find shader '{ShaderName}'!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = false;
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            isNew = true;
            Debug.Log($"[RoofMaterialSetup] Created new material asset at {MaterialPath}");
        }
        else
        {
            if (mat.shader != shader)
            {
                mat.shader = shader;
            }
        }

        Texture2D colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ColorTexPath);
        Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTexPath);
        Texture2D roughnessTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RoughnessTexPath);

        if (colorTex != null)
        {
            mat.SetTexture("_BaseMap", colorTex);
        }
        else
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not loaded: {ColorTexPath}");
        }

        if (normalTex != null)
        {
            mat.SetTexture("_NormalMap", normalTex);
        }
        else
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not loaded: {NormalTexPath}");
        }

        if (roughnessTex != null)
        {
            mat.SetTexture("_RoughnessMap", roughnessTex);
        }
        else
        {
            Debug.LogWarning($"[RoofMaterialSetup] Texture not loaded: {RoughnessTexPath}");
        }

        // Model dach.fbx has 18x18 physical ceiling panels, while Tiles133C has a 12x12 tile layout.
        // Tiling 1.5 (18/12) aligns the texture tile grout lines perfectly with the physical 3D beams,
        // preventing misaligned grout stripes from cutting through the center of the panels.
        mat.SetVector("_Tiling", new Vector4(1.5f, 1.5f, 0f, 0f));
        mat.SetFloat("_Saturation", 1f);

        if (isNew || !mat.HasProperty("_HueShift"))
        {
            mat.SetFloat("_HueShift", 0f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void RemapModelMaterial(string modelPath, Material targetMaterial, bool force)
    {
        ModelImporter modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (modelImporter == null)
        {
            Debug.LogWarning($"[RoofMaterialSetup] Model not found at: {modelPath}");
            return;
        }

        bool needReimport = false;

        // Check and remap all material sub-assets in the model
        var subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
        foreach (var subAsset in subAssets)
        {
            if (subAsset is Material sourceMaterial)
            {
                var identifier = new AssetImporter.SourceAssetIdentifier(sourceMaterial);
                modelImporter.AddRemap(identifier, targetMaterial);
                needReimport = true;
                Debug.Log($"[RoofMaterialSetup] Remapped sub-asset '{sourceMaterial.name}' to '{targetMaterial.name}'");
            }
        }

        // Explicit remap by identifier name "Dach"
        var namedId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Dach");
        modelImporter.AddRemap(namedId, targetMaterial);
        needReimport = true;

        if (needReimport || force)
        {
            modelImporter.SaveAndReimport();
            Debug.Log($"[RoofMaterialSetup] Saved and reimported model at {modelPath}");
        }
    }

    private static void AssignMaterialToSceneRoofObjects(Material targetMaterial)
    {
        int count = 0;
        var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
        foreach (var mr in renderers)
        {
            if (mr != null && mr.gameObject != null && mr.gameObject.name.Equals("dach", StringComparison.OrdinalIgnoreCase))
            {
                Undo.RecordObject(mr, "Assign Roof Material");
                var materials = mr.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    mr.sharedMaterial = targetMaterial;
                }
                else
                {
                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = targetMaterial;
                    }
                    mr.sharedMaterials = materials;
                }

                EditorUtility.SetDirty(mr);
                EditorSceneManager.MarkSceneDirty(mr.gameObject.scene);
                count++;
                Debug.Log($"[RoofMaterialSetup] Assigned material to scene GameObject '{mr.gameObject.name}' in scene '{mr.gameObject.scene.name}'");
            }
        }

        if (count == 0)
        {
            Debug.Log("[RoofMaterialSetup] No GameObject named 'dach' found in active scene.");
        }
    }
}
#endif
