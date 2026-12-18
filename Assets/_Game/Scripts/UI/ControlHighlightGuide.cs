using System.Collections.Generic;
using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Podświetla kontrolki wymagane w bieżącym kroku lub podczas alarmu za pomocą:
    /// 1) pulsującej aureoli/poświaty wokół podstawy kontrolki,
    /// 2) wyraźnego światła punktowego nad kontrolką,
    /// 3) delikatnego pulsu emisji na samym modelu kontrolki (MaterialPropertyBlock).
    /// Obsługuje wiele jednoczesnych podświetleń.
    /// </summary>
    public class ControlHighlightGuide : MonoBehaviour
    {
        [SerializeField] private Transform _pump1Target;
        [SerializeField] private Transform _pump2Target;
        [SerializeField] private Transform _valveTarget;
        [SerializeField] private Transform _leverTarget;
        [SerializeField] private Transform _pressureReliefTarget;
        [SerializeField] private Transform _az5Target;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private class GuideVisual
        {
            public ReactorProcedureManager.ControlHighlightTarget TargetEnum;
            public Transform TargetTransform;
            public Light SpotLight;
            public Renderer HaloRenderer;
            public Material HaloMaterial;
            public Renderer[] TargetRenderers;
        }

        private readonly List<GuideVisual> _guides = new List<GuideVisual>();
        private MaterialPropertyBlock _propBlock;
        private Texture2D _haloTex;

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
            _haloTex = CreateSoftRingTexture(128);

            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.Pump1, _pump1Target, 0.24f);
            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.Pump2, _pump2Target, 0.24f);
            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.CoolantValve, _valveTarget, 0.34f);
            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.ControlRodLever, _leverTarget, 0.42f);
            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.PressureRelief, _pressureReliefTarget, 0.28f);
            RegisterGuide(ReactorProcedureManager.ControlHighlightTarget.AZ5, _az5Target, 0.28f);
        }

        private void RegisterGuide(ReactorProcedureManager.ControlHighlightTarget targetEnum, Transform targetTransform, float haloSize)
        {
            if (targetTransform == null) return;

            GameObject root = new GameObject($"GuideGlow_{targetEnum}");
            root.transform.SetParent(transform, false);
            root.transform.position = targetTransform.position;

            // 1. Światło prowadzące nad kontrolką
            GameObject lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.16f;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 0.55f;
            l.intensity = 2.6f;
            l.shadows = LightShadows.None;
            l.enabled = false;

            // 2. Miękka świetlista aureola wokół kontrolki na pulpicie
            GameObject haloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haloGo.name = "HaloRing";
            Destroy(haloGo.GetComponent<Collider>());
            haloGo.transform.SetParent(root.transform, false);
            haloGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            haloGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            haloGo.transform.localScale = new Vector3(haloSize, haloSize, 1f);

            Renderer haloMr = haloGo.GetComponent<Renderer>();
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader == null) spriteShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            Material haloMat = new Material(spriteShader);
            haloMat.mainTexture = _haloTex;
            haloMat.renderQueue = 3050;
            haloMr.sharedMaterial = haloMat;
            haloMr.enabled = false;

            // 3. Włącz emisję na materiałach kontrolki (bez niszczenia współdzielonych kolorów bazowych)
            Renderer[] renderers = targetTransform.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].material != null)
                {
                    renderers[i].material.EnableKeyword("_EMISSION");
                }
            }

            _guides.Add(new GuideVisual
            {
                TargetEnum = targetEnum,
                TargetTransform = targetTransform,
                SpotLight = l,
                HaloRenderer = haloMr,
                HaloMaterial = haloMat,
                TargetRenderers = renderers
            });
        }

        private void Update()
        {
            var proc = ReactorProcedureManager.Instance;
            bool ended = GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameEnded;

            float pulse01 = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
            Color baseColor = proc != null ? proc.HighlightColor : new Color(1f, 0.85f, 0.2f);

            for (int i = 0; i < _guides.Count; i++)
            {
                GuideVisual g = _guides[i];
                bool active = !ended && proc != null && proc.IsControlHighlighted(g.TargetEnum);

                if (g.SpotLight != null)
                {
                    g.SpotLight.enabled = active;
                    if (active)
                    {
                        g.SpotLight.color = baseColor;
                        g.SpotLight.intensity = Mathf.Lerp(1.0f, 3.8f, pulse01);
                    }
                }

                if (g.HaloRenderer != null)
                {
                    g.HaloRenderer.enabled = active;
                    if (active && g.HaloMaterial != null)
                    {
                        Color haloCol = baseColor;
                        haloCol.a = Mathf.Lerp(0.32f, 0.92f, pulse01);
                        g.HaloMaterial.color = haloCol;
                        if (g.HaloMaterial.HasProperty("_BaseColor"))
                            g.HaloMaterial.SetColor("_BaseColor", haloCol);

                        float s = Mathf.Lerp(0.92f, 1.15f, pulse01);
                        g.HaloRenderer.transform.localScale = Vector3.one * (s * GetBaseSize(g.TargetEnum));
                    }
                }

                if (g.TargetRenderers != null)
                {
                    Color emissive = active ? baseColor * Mathf.Lerp(0.25f, 1.35f, pulse01) : Color.black;
                    for (int r = 0; r < g.TargetRenderers.Length; r++)
                    {
                        Renderer rend = g.TargetRenderers[r];
                        if (rend == null) continue;
                        rend.GetPropertyBlock(_propBlock);
                        _propBlock.SetColor(EmissionColorId, emissive);
                        rend.SetPropertyBlock(_propBlock);
                    }
                }
            }
        }

        private static float GetBaseSize(ReactorProcedureManager.ControlHighlightTarget t)
        {
            switch (t)
            {
                case ReactorProcedureManager.ControlHighlightTarget.ControlRodLever: return 0.42f;
                case ReactorProcedureManager.ControlHighlightTarget.CoolantValve: return 0.34f;
                case ReactorProcedureManager.ControlHighlightTarget.PressureRelief:
                case ReactorProcedureManager.ControlHighlightTarget.AZ5: return 0.28f;
                default: return 0.24f;
            }
        }

        private static Texture2D CreateSoftRingTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Pierścień z miękką poświatą w środku i na zewnątrz
                    float ring = Mathf.Exp(-Mathf.Pow((dist - 0.68f) / 0.16f, 2f));
                    float innerGlow = Mathf.Clamp01(1f - dist) * 0.35f;
                    float alpha = dist > 1f ? 0f : Mathf.Clamp01(ring + innerGlow);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
