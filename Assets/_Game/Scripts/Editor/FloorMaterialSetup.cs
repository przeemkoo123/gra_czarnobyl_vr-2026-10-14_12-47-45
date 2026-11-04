#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class FloorMaterialSetup
{
    private const string SessionKey = "FloorMaterialSetup_AutoExecuted";

    public const string DiffTexPath = "Assets/Models/textures/podłoga/grey_cartago_03_diff_2k.jpg";
    public const string NormalTexPath = "Assets/Models/textures/podłoga/grey_cartago_03_nor_gl_2k.exr";
    public const string RoughnessTexPath = "Assets/Models/textures/podłoga/grey_cartago_03_rough_2k.exr";
    public const string AoTexPath = "Assets/Models/textures/podłoga/grey_cartago_03_ao_2k.jpg";
    public const string DamageMaskPath = "Assets/Models/textures/podłoga/podloga_damage_mask.png";

    public const string ModelPath = "Assets/_Game/Models/podłoga.fbx";
    public const string MaterialFolder = "Assets/_Game/Materials";
    public const string MaterialPath = "Assets/_Game/Materials/M_Podloga.mat";
    public const string ShaderName = "Custom/URP_Seamless_HSV";

    static FloorMaterialSetup()
    {
        EditorApplication.delayCall += () =>
        {
            RunSetup(false);
        };
    }

    [MenuItem("Tools/Setup Floor Material")]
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
        Debug.Log("[FloorMaterialSetup] Starting floor material setup...");

        // 1. TextureImporter configuration
        SetupTexture(DiffTexPath, isNormal: false, sRGB: true, forceReimport);
        SetupTexture(NormalTexPath, isNormal: true, sRGB: false, forceReimport);
        SetupTexture(RoughnessTexPath, isNormal: false, sRGB: false, forceReimport);
        SetupTexture(AoTexPath, isNormal: false, sRGB: false, forceReimport);
        SetupTexture(DamageMaskPath, isNormal: false, sRGB: false, forceReimport);

        // 2. Create and configure M_Podloga.mat
        Material floorMaterial = SetupFloorMaterial();
        if (floorMaterial == null)
        {
            Debug.LogError("[FloorMaterialSetup] Failed to create or load floor material!");
            return;
        }

        // 3. Remap model & assign to active scene objects
        RemapModelMaterial(ModelPath, floorMaterial, forceReimport);
        AssignMaterialToSceneFloorObjects(floorMaterial);

        // 4. Save assets
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[FloorMaterialSetup] Floor material setup completed successfully!");
    }

    private static void SetupTexture(string path, bool isNormal, bool sRGB, bool force)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[FloorMaterialSetup] Texture not found at: {path}");
            return;
        }

        bool changed = false;
        if (isNormal)
        {
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
        }
        else
        {
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }
            if (importer.sRGBTexture != sRGB)
            {
                importer.sRGBTexture = sRGB;
                changed = true;
            }
        }

        if (importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            changed = true;
        }

        if (changed || force)
        {
            importer.SaveAndReimport();
            Debug.Log($"[FloorMaterialSetup] Configured texture at {path} (normal={isNormal}, sRGB={sRGB}, wrapMode=Repeat)");
        }
    }

    private static Material SetupFloorMaterial()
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
            Debug.LogError($"[FloorMaterialSetup] Could not find shader '{ShaderName}'!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = false;
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            isNew = true;
            Debug.Log($"[FloorMaterialSetup] Created new material asset at {MaterialPath}");
        }
        else
        {
            if (mat.shader != shader)
            {
                mat.shader = shader;
            }
        }

        Texture2D diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DiffTexPath);
        Texture2D norTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTexPath);
        Texture2D roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RoughnessTexPath);
        Texture2D aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AoTexPath);

        if (diffTex != null)
        {
            mat.SetTexture("_BaseMap", diffTex);
        }
        else
        {
            Debug.LogWarning($"[FloorMaterialSetup] Diffuse texture not loaded: {DiffTexPath}");
        }

        if (norTex != null)
        {
            mat.SetTexture("_NormalMap", norTex);
        }
        else
        {
            Debug.LogWarning($"[FloorMaterialSetup] Normal texture not loaded: {NormalTexPath}");
        }

        if (roughTex != null)
        {
            mat.SetTexture("_RoughnessMap", roughTex);
        }
        else
        {
            Debug.LogWarning($"[FloorMaterialSetup] Roughness texture not loaded: {RoughnessTexPath}");
        }

        if (aoTex != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", aoTex);
            mat.SetFloat("_OcclusionStrength", 1.0f);
        }

        if (isNew || mat.GetVector("_Tiling") == Vector4.zero)
        {
            // Room is ~30m x 25m, texture represents ~2.5m x 2.5m slabs
            mat.SetVector("_Tiling", new Vector4(12f, 10f, 0f, 0f));
        }

        if (isNew || !mat.HasProperty("_Saturation"))
        {
            mat.SetFloat("_Saturation", 1f);
        }

        if (isNew || !mat.HasProperty("_HueShift"))
        {
            mat.SetFloat("_HueShift", 0f);
        }

        // Damage & Wear settings (Chipped tile edges, fine cracks, dirt/stains)
        Texture2D damMask = AssetDatabase.LoadAssetAtPath<Texture2D>(DamageMaskPath);
        if (damMask != null)
        {
            mat.SetFloat("_EnableDamage", 1.0f);
            mat.SetTexture("_DamageMask", damMask);
            mat.SetVector("_DamageTiling", new Vector4(4.0f, 3.0f, 0.0f, 0.0f));
            mat.SetFloat("_PeelAmount", 0.45f);
            mat.SetFloat("_CrackAmount", 0.35f);
            mat.SetFloat("_DirtAmount", 0.45f);
            mat.SetFloat("_PeelEdgeBump", 0.70f);

            Color chipCol;
            ColorUtility.TryParseHtmlString("#6E6B65", out chipCol);
            chipCol.a = 1.0f;
            mat.SetColor("_PlasterColor", chipCol);

            Color dirtCol;
            ColorUtility.TryParseHtmlString("#4A3F33", out dirtCol);
            dirtCol.a = 1.0f;
            mat.SetColor("_DirtColor", dirtCol);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void RemapModelMaterial(string modelPath, Material targetMaterial, bool force)
    {
        ModelImporter modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (modelImporter == null)
        {
            Debug.LogWarning($"[FloorMaterialSetup] Model not found at: {modelPath}");
            return;
        }

        bool needReimport = false;

        var subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
        foreach (var subAsset in subAssets)
        {
            if (subAsset is Material sourceMaterial)
            {
                var identifier = new AssetImporter.SourceAssetIdentifier(sourceMaterial);
                modelImporter.AddRemap(identifier, targetMaterial);
                needReimport = true;
                Debug.Log($"[FloorMaterialSetup] Remapped sub-asset '{sourceMaterial.name}' to '{targetMaterial.name}'");
            }
        }

        var namedId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Podłoga");
        modelImporter.AddRemap(namedId, targetMaterial);
        needReimport = true;

        if (needReimport || force)
        {
            modelImporter.SaveAndReimport();
            Debug.Log($"[FloorMaterialSetup] Saved and reimported model at {modelPath}");
        }
    }

    private static void AssignMaterialToSceneFloorObjects(Material targetMaterial)
    {
        int count = 0;
        var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
        foreach (var mr in renderers)
        {
            if (mr != null && mr.gameObject != null)
            {
                string name = mr.gameObject.name;
                if (name.Equals("podłoga", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("podloga", StringComparison.OrdinalIgnoreCase))
                {
                    Undo.RecordObject(mr, "Assign Floor Material");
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
                    Debug.Log($"[FloorMaterialSetup] Assigned material to scene GameObject '{mr.gameObject.name}' in scene '{mr.gameObject.scene.name}'");
                }
            }
        }

        if (count == 0)
        {
            Debug.Log("[FloorMaterialSetup] No GameObject named 'podłoga' found in active scene.");
        }
    }
}
#endif
