#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WallMaterialSetup
{
    private const string SessionKey = "WallMaterialSetup_AutoExecuted";

    public const string DiffTexPath = "Assets/Models/textures/ściana/brushed_concrete_04_diff_2k.jpg";
    public const string NormalTexPath = "Assets/Models/textures/ściana/brushed_concrete_04_nor_gl_2k.exr";
    public const string RoughnessTexPath = "Assets/Models/textures/ściana/brushed_concrete_04_rough_2k.exr";
    public const string DispTexPath = "Assets/Models/textures/ściana/brushed_concrete_04_disp_2k.png";
    public const string DamageMaskPath = "Assets/Models/textures/ściana/sciana_damage_mask.png";

    public const string MaterialFolder = "Assets/_Game/Materials";
    public const string MaterialPath = "Assets/_Game/Materials/M_Sciana.mat";
    public const string MeshAssetPath = "Assets/_Game/Models/Sciana_Mesh.asset";
    public const string ShaderName = "Custom/URP_Seamless_HSV";

    static WallMaterialSetup()
    {
        EditorApplication.delayCall += () =>
        {
            RunSetup(false);
        };
    }

    [MenuItem("Tools/Setup Wall Material")]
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
        Debug.Log("[WallMaterialSetup] Starting wall material setup...");

        // 1. TextureImporter configuration
        SetupTexture(DiffTexPath, isNormal: false, sRGB: true, forceReimport);
        SetupTexture(NormalTexPath, isNormal: true, sRGB: false, forceReimport);
        SetupTexture(RoughnessTexPath, isNormal: false, sRGB: false, forceReimport);
        SetupTexture(DispTexPath, isNormal: false, sRGB: false, forceReimport);

        // 2. Create and configure M_Sciana.mat
        Material wallMaterial = SetupWallMaterial();
        if (wallMaterial == null)
        {
            Debug.LogError("[WallMaterialSetup] Failed to create or load wall material!");
            return;
        }

        // 3. Ensure unwrapped mesh exists
        Mesh wallMesh = EnsureWallMesh();

        // 4. Find 'Circle' in 'Control_room_v5', rename to 'ściana', and assign mesh & material
        ConfigureSceneWall(wallMaterial, wallMesh);

        // 5. Save assets
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[WallMaterialSetup] Wall material setup completed successfully!");
    }

    private static void SetupTexture(string path, bool isNormal, bool sRGB, bool force)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[WallMaterialSetup] Texture not found at: {path}");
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
            Debug.Log($"[WallMaterialSetup] Configured texture at {path} (normal={isNormal}, sRGB={sRGB}, wrapMode=Repeat)");
        }
    }

    private static Material SetupWallMaterial()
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
            Debug.LogError($"[WallMaterialSetup] Could not find shader '{ShaderName}'!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = false;
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            isNew = true;
            Debug.Log($"[WallMaterialSetup] Created new material asset at {MaterialPath}");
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

        if (diffTex != null) mat.SetTexture("_BaseMap", diffTex);
        if (norTex != null) mat.SetTexture("_NormalMap", norTex);
        if (roughTex != null) mat.SetTexture("_RoughnessMap", roughTex);

        if (isNew || mat.GetVector("_Tiling") == Vector4.zero)
        {
            // Perimeter ~111m, Height ~5.4m. 25x2 gives nicely detailed concrete blocks
            mat.SetVector("_Tiling", new Vector4(25f, 2f, 0f, 0f));
        }

        // Muted, desaturated cool grey-green (institutional Soviet / Chernobyl hospital vibe)
        Color sovietGreen;
        ColorUtility.TryParseHtmlString("#92ADA1", out sovietGreen);
        sovietGreen.a = 1.0f;
        float mult = 1.85f; // Compensate for concrete texture luminance (~0.4)
        sovietGreen.r *= mult;
        sovietGreen.g *= mult;
        sovietGreen.b *= mult;
        mat.SetColor("_BaseColor", sovietGreen);

        mat.SetFloat("_Saturation", 0.78f);
        mat.SetFloat("_HueShift", 0f);

        mat.SetFloat("_BumpScale", 1.0f);
        mat.SetFloat("_Metallic", 0.0f);
        mat.SetFloat("_OcclusionStrength", 1.0f);

        // Damage & Decay settings (Balanced plaster decay, medium-fine cracks, moisture leaks)
        Texture2D damMask = AssetDatabase.LoadAssetAtPath<Texture2D>(DamageMaskPath);
        if (damMask != null)
        {
            mat.SetFloat("_EnableDamage", 1.0f);
            mat.SetTexture("_DamageMask", damMask);
            mat.SetVector("_DamageTiling", new Vector4(9.0f, 1.0f, 0.0f, 0.0f));
            mat.SetFloat("_PeelAmount", 0.80f);
            mat.SetFloat("_CrackAmount", 0.60f);
            mat.SetFloat("_DirtAmount", 0.65f);
            mat.SetFloat("_PeelEdgeBump", 1.0f);

            Color plasterCol;
            ColorUtility.TryParseHtmlString("#C4BCB0", out plasterCol);
            plasterCol.a = 1.0f;
            mat.SetColor("_PlasterColor", plasterCol);

            Color dirtCol;
            ColorUtility.TryParseHtmlString("#524332", out dirtCol);
            dirtCol.a = 1.0f;
            mat.SetColor("_DirtColor", dirtCol);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh EnsureWallMesh()
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
        if (existing != null)
        {
            return existing;
        }

        // Load original Circle mesh from Control_room_v5.fbx
        string fbxPath = "Assets/Models/Control_room_v5.fbx";
        Mesh origMesh = null;
        var subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        foreach (var sub in subAssets)
        {
            if (sub is Mesh m && m.name.Equals("Circle", StringComparison.OrdinalIgnoreCase))
            {
                origMesh = m;
                break;
            }
        }

        if (origMesh == null)
        {
            Debug.LogError($"[WallMaterialSetup] Original 'Circle' mesh not found in {fbxPath}!");
            return null;
        }

        var verts = origMesh.vertices;
        var tris = origMesh.triangles;
        var norms = origMesh.normals;

        // Gather unique bottom perimeter points (z < 0.01 in local space)
        var points = new List<Vector2>();
        var seen = new HashSet<Vector2>();
        for (int i = 0; i < verts.Length; i++)
        {
            if (verts[i].z < 0.01f)
            {
                var pt = new Vector2((float)Math.Round(verts[i].x, 4), (float)Math.Round(verts[i].y, 4));
                if (seen.Add(pt)) points.Add(pt);
            }
        }

        Vector2 center = Vector2.zero;
        foreach (var pt in points) center += pt;
        center /= points.Count;

        points.Sort((a, b) =>
        {
            float angA = Mathf.Atan2(a.y - center.y, a.x - center.x);
            float angB = Mathf.Atan2(b.y - center.y, b.x - center.x);
            return angA.CompareTo(angB);
        });

        float[] dists = new float[points.Count];
        float totalLen = 0f;
        for (int i = 0; i < points.Count; i++)
        {
            dists[i] = totalLen;
            var p1 = points[i];
            var p2 = points[(i + 1) % points.Count];
            totalLen += Vector2.Distance(p1, p2);
        }

        var newVerts = new List<Vector3>(verts);
        var newNorms = new List<Vector3>(norms);
        var newUVs = new List<Vector2>();

        float maxZ = 0.0538f;
        for (int i = 0; i < verts.Length; i++)
        {
            var v = verts[i];
            var pt = new Vector2((float)Math.Round(v.x, 4), (float)Math.Round(v.y, 4));
            int bestIdx = 0;
            float bestDist = float.MaxValue;
            for (int j = 0; j < points.Count; j++)
            {
                float d = (points[j] - pt).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = j;
                }
            }
            newUVs.Add(new Vector2(dists[bestIdx] / totalLen, Mathf.Clamp01(v.z / maxZ)));
        }

        var newTris = (int[])tris.Clone();
        for (int i = 0; i < newTris.Length; i += 3)
        {
            int i0 = newTris[i], i1 = newTris[i + 1], i2 = newTris[i + 2];
            float u0 = newUVs[i0].x, u1 = newUVs[i + 1].x, u2 = newUVs[i + 2].x;
            float maxU = Mathf.Max(u0, Mathf.Max(u1, u2));
            float minU = Mathf.Min(u0, Mathf.Min(u1, u2));
            if (maxU - minU > 0.5f)
            {
                int FixVert(int idx)
                {
                    if (newUVs[idx].x < 0.5f)
                    {
                        int newIdx = newVerts.Count;
                        newVerts.Add(newVerts[idx]);
                        newNorms.Add(newNorms[idx]);
                        newUVs.Add(new Vector2(newUVs[idx].x + 1.0f, newUVs[idx].y));
                        return newIdx;
                    }
                    return idx;
                }
                newTris[i] = FixVert(i0);
                newTris[i + 1] = FixVert(i1);
                newTris[i + 2] = FixVert(i2);
            }
        }

        Mesh unrolledMesh = new Mesh();
        unrolledMesh.name = "Sciana_Mesh";
        unrolledMesh.vertices = newVerts.ToArray();
        unrolledMesh.normals = newNorms.ToArray();
        unrolledMesh.uv = newUVs.ToArray();
        unrolledMesh.triangles = newTris;
        unrolledMesh.RecalculateTangents();
        unrolledMesh.RecalculateBounds();

        AssetDatabase.CreateAsset(unrolledMesh, MeshAssetPath);
        Debug.Log($"[WallMaterialSetup] Created unwrapped wall mesh at {MeshAssetPath}");
        return unrolledMesh;
    }

    private static void ConfigureSceneWall(Material wallMat, Mesh wallMesh)
    {
        GameObject cr = GameObject.Find("Control_room_v5");
        if (cr == null)
        {
            Debug.LogWarning("[WallMaterialSetup] GameObject 'Control_room_v5' not found in active scene.");
            return;
        }

        Transform targetTr = cr.transform.Find("Circle") ?? cr.transform.Find("ściana") ?? cr.transform.Find("sciana");
        if (targetTr == null)
        {
            // Search all descendants
            foreach (Transform child in cr.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Equals("Circle", StringComparison.OrdinalIgnoreCase) ||
                    child.name.Equals("ściana", StringComparison.OrdinalIgnoreCase) ||
                    child.name.Equals("sciana", StringComparison.OrdinalIgnoreCase))
                {
                    targetTr = child;
                    break;
                }
            }
        }

        if (targetTr == null)
        {
            Debug.LogWarning("[WallMaterialSetup] Could not find child 'Circle' or 'ściana' under 'Control_room_v5'.");
            return;
        }

        // Rename to 'ściana'
        if (targetTr.gameObject.name != "ściana")
        {
            Undo.RecordObject(targetTr.gameObject, "Rename Circle to ściana");
            targetTr.gameObject.name = "ściana";
            Debug.Log("[WallMaterialSetup] Renamed GameObject to 'ściana'");
        }

        // Assign mesh
        if (wallMesh != null)
        {
            MeshFilter mf = targetTr.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != wallMesh)
            {
                Undo.RecordObject(mf, "Assign Wall Mesh");
                mf.sharedMesh = wallMesh;
                EditorUtility.SetDirty(mf);
                Debug.Log($"[WallMaterialSetup] Assigned unwrapped mesh to '{targetTr.name}'");
            }
        }

        // Assign material
        MeshRenderer mr = targetTr.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            Undo.RecordObject(mr, "Assign Wall Material");
            var mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
            {
                mr.sharedMaterial = wallMat;
            }
            else
            {
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = wallMat;
                }
                mr.sharedMaterials = mats;
            }
            EditorUtility.SetDirty(mr);
            Debug.Log($"[WallMaterialSetup] Assigned material 'M_Sciana' to '{targetTr.name}'");
        }

        EditorSceneManager.MarkSceneDirty(targetTr.gameObject.scene);
    }
}
#endif
