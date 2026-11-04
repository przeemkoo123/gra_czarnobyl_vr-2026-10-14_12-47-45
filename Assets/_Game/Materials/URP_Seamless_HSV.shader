Shader "Custom/URP_Seamless_HSV"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (Color)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color Tint", Color) = (1, 1, 1, 1)

        [Normal] _NormalMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0

        _RoughnessMap ("Roughness Map", 2D) = "white" {}
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0

        _OcclusionMap ("Occlusion Map (AO)", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0

        _Tiling ("Tiling (X, Y) / Offset (Z, W)", Vector) = (1.5, 1.5, 0, 0)
        _HueShift ("Hue Shift", Range(0.0, 360.0)) = 0.0
        _Saturation ("Saturation", Range(0.0, 2.0)) = 1.0

        [Header(Damage and Decay)]
        [Toggle] _EnableDamage ("Enable Damage (Peeling, Cracks, Dirt)", Float) = 0.0
        _DamageMask ("Damage Mask (R: Peel, G: Cracks, B: Dirt, A: Pits)", 2D) = "black" {}
        _DamageTiling ("Damage Tiling (X, Y) / Offset (Z, W)", Vector) = (6, 1, 0, 0)
        _PeelAmount ("Peeling Plaster Amount", Range(0.0, 1.0)) = 0.5
        _CrackAmount ("Crack Intensity", Range(0.0, 1.0)) = 0.6
        _DirtAmount ("Dirt & Leaks Intensity", Range(0.0, 1.0)) = 0.6
        _PeelEdgeBump ("Peel Edge Bevel Strength", Range(0.0, 3.0)) = 1.2
        _PlasterColor ("Exposed Plaster/Concrete Tint", Color) = (0.28, 0.25, 0.22, 1.0)
        _DirtColor ("Dirt/Grime Tint", Color) = (0.16, 0.13, 0.10, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
            "Queue" = "Geometry"
        }
        LOD 300

        // ------------------------------------------------------------------
        //  Forward Lit Pass
        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0

            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _Tiling;
                float4 _DamageTiling;
                float4 _PlasterColor;
                float4 _DirtColor;
                float _HueShift;
                float _Saturation;
                float _Metallic;
                float _BumpScale;
                float _OcclusionStrength;
                float _EnableDamage;
                float _PeelAmount;
                float _CrackAmount;
                float _DirtAmount;
                float _PeelEdgeBump;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_RoughnessMap);
            SAMPLER(sampler_RoughnessMap);
            TEXTURE2D(_OcclusionMap);
            SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_DamageMask);
            SAMPLER(sampler_DamageMask);

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 texcoord     : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS               : SV_POSITION;
                float2 uv                       : TEXCOORD0;
                float3 positionWS               : TEXCOORD1;
                half4 normalWS                  : TEXCOORD2;
                half4 tangentWS                 : TEXCOORD3;
                half4 bitangentWS               : TEXCOORD4;
                half  fogFactor                 : TEXCOORD5;
                float4 shadowCoord              : TEXCOORD6;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
                #ifdef DYNAMICLIGHTMAP_ON
                    float2 dynamicLightmapUV    : TEXCOORD8;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 ApplyHueShiftAndSaturation(half3 rgb, float hueShiftDegrees, float saturation)
            {
                half3 hsv = RgbToHsv(rgb);
                hsv.x = frac(frac(hsv.x + hueShiftDegrees / 360.0) + 1.0);
                hsv.y = saturate(hsv.y * saturation);
                return HsvToRgb(hsv);
            }

            Varyings LitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.uv = input.texcoord;
                output.positionWS = vertexInput.positionWS;
                output.positionCS = vertexInput.positionCS;

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(vertexInput.positionWS);
                output.normalWS = half4(normalInput.normalWS, viewDirWS.x);
                output.tangentWS = half4(normalInput.tangentWS, viewDirWS.y);
                output.bitangentWS = half4(normalInput.bitangentWS, viewDirWS.z);

                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                output.shadowCoord = GetShadowCoord(vertexInput);

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                #ifdef DYNAMICLIGHTMAP_ON
                    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
                #endif
                OUTPUT_SH(output.normalWS.xyz, output.vertexSH);

                return output;
            }

            half4 LitPassFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uv * _Tiling.xy + _Tiling.zw;

                // Color + HSV adjustment
                half4 rawAlbedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half3 albedo = ApplyHueShiftAndSaturation(rawAlbedo.rgb, _HueShift, _Saturation);

                // Normal map in Tangent Space
                half4 normalSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv);
                half3 normalTS = UnpackNormalScale(normalSample, _BumpScale);

                // Roughness map
                half roughness = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, uv).r;

                // Occlusion map
                half rawOcc = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).g;
                half occlusion = lerp(1.0, rawOcc, _OcclusionStrength);

                if (_EnableDamage > 0.5)
                {
                    float2 uvDam = input.uv * _DamageTiling.xy + _DamageTiling.zw;
                    half4 dam = SAMPLE_TEXTURE2D(_DamageMask, sampler_BaseMap, uvDam);

                    // 1. Peeling Plaster:
                    float peel = saturate(dam.r * _PeelAmount);
                    float peelEdge = saturate(dam.a * _PeelAmount * 1.5);

                    // 2. Cracks:
                    float cracks = saturate(dam.g * _CrackAmount);

                    // 3. Dirt & Moisture Leaks:
                    float dirt = saturate(dam.b * _DirtAmount);

                    // --- Albedo Blending ---
                    half3 concreteBase = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                    half baseLum = dot(concreteBase, half3(0.299, 0.587, 0.114));
                    half3 exposedPlaster = _PlasterColor.rgb * (baseLum * 1.4 + 0.3);

                    // Pale chipped edge around peeled paint / tile chip islands
                    albedo = lerp(albedo, albedo * 1.35, peelEdge);

                    // Peeling / chipping reveals raw plaster / concrete substrate
                    albedo = lerp(albedo, exposedPlaster, peel);

                    // Dark crevice for cracks - toned down contrast
                    albedo = lerp(albedo, albedo * 0.28, cracks * 0.75);

                    // Dirt / dust / grime stains
                    half3 grimeColor = lerp(albedo * _DirtColor.rgb * 1.5, _DirtColor.rgb, 0.35);
                    albedo = lerp(albedo, grimeColor, dirt * 0.85);

                    // --- Roughness ---
                    roughness = lerp(roughness, 0.95, peel);
                    roughness = lerp(roughness, 1.0, cracks);
                    roughness = lerp(roughness, 0.92, dirt * 0.75);

                    // --- Normal Map Perturbation ---
                    float2 texelDam = float2(1.0 / 2048.0, 1.0 / 2048.0) * _DamageTiling.xy;
                    float peelRx = SAMPLE_TEXTURE2D(_DamageMask, sampler_BaseMap, uvDam + float2(texelDam.x, 0)).r;
                    float peelRy = SAMPLE_TEXTURE2D(_DamageMask, sampler_BaseMap, uvDam + float2(0, texelDam.y)).r;
                    float dPeelX = (peelRx - dam.r) * _PeelEdgeBump * 0.4;
                    float dPeelY = (peelRy - dam.r) * _PeelEdgeBump * 0.4;

                    float crackRx = SAMPLE_TEXTURE2D(_DamageMask, sampler_BaseMap, uvDam + float2(texelDam.x, 0)).g;
                    float crackRy = SAMPLE_TEXTURE2D(_DamageMask, sampler_BaseMap, uvDam + float2(0, texelDam.y)).g;
                    dPeelX += (crackRx - dam.g) * _CrackAmount * 0.55;
                    dPeelY += (crackRy - dam.g) * _CrackAmount * 0.55;

                    normalTS.xy += float2(-dPeelX, -dPeelY);
                    normalTS = normalize(normalTS);

                    occlusion = min(occlusion, 1.0 - cracks * 0.35);
                    occlusion = min(occlusion, 1.0 - dirt * 0.25);
                }

                half smoothness = saturate(1.0 - roughness);

                // Surface Data
                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = _Metallic;
                surfaceData.specular = half3(0.0, 0.0, 0.0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = rawAlbedo.a;

                // Input Data
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;

                half3 viewDirWS = SafeNormalize(half3(input.normalWS.w, input.tangentWS.w, input.bitangentWS.w));
                inputData.viewDirectionWS = viewDirWS;

                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, input.bitangentWS.xyz, input.normalWS.xyz);
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));

                inputData.shadowCoord = input.shadowCoord;
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0, 0, 0);

                #if defined(DYNAMICLIGHTMAP_ON)
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                #else
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                #endif
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        //  Shadow Caster Pass
        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 GetShadowPositionHClip(Attributes input)
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = GetShadowPositionHClip(input);
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        //  Depth Only Pass
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthOnlyFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        //  Depth Normals Pass
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _Tiling;
                float4 _DamageTiling;
                float4 _PlasterColor;
                float4 _DirtColor;
                float _HueShift;
                float _Saturation;
                float _Metallic;
                float _BumpScale;
                float _OcclusionStrength;
                float _EnableDamage;
                float _PeelAmount;
                float _CrackAmount;
                float _DirtAmount;
                float _PeelEdgeBump;
            CBUFFER_END

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 texcoord     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                half3 normalWS      : TEXCOORD1;
                half3 tangentWS     : TEXCOORD2;
                half3 bitangentWS   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.texcoord;

                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = normalInput.normalWS;
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;

                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uv * _Tiling.xy + _Tiling.zw;
                half4 normalSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv);
                half3 normalTS = UnpackNormalScale(normalSample, _BumpScale);

                half3x3 tangentToWorld = half3x3(input.tangentWS, input.bitangentWS, input.normalWS);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));

                return half4(normalWS, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
