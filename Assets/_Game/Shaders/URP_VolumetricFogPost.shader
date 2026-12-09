Shader "Custom/URP_VolumetricFogPost"
{
    Properties
    {
        _FogColor ("Fog Base Color", Color) = (0.14, 0.17, 0.16, 1.0)
        _ScatterColor ("Ceiling Scatter Color", Color) = (0.70, 0.90, 0.80, 1.0)
        _WarmScatterColor ("Desk Lamp Scatter Color", Color) = (1.0, 0.65, 0.25, 1.0)
        _Density ("Fog Density", Range(0.0, 0.15)) = 0.022
        _MaxDistance ("Max Ray Distance", Float) = 32.0
        _HeightFalloff ("Height Falloff", Range(0.0, 1.0)) = 0.12
        _BaseHeight ("Base Height", Float) = 0.0
        _NoiseScale ("Noise Scale", Float) = 0.18
        _NoiseStrength ("Noise Strength", Range(0.0, 0.6)) = 0.15
        _NoiseSpeed ("Noise Speed", Float) = 0.08
        _ScatterIntensity ("Light Scatter Intensity", Range(0.0, 2.0)) = 0.35
        _StepCount ("Raymarch Steps", Range(4, 24)) = 12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "VolumetricFogPostPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _ScatterColor;
                half4 _WarmScatterColor;
                float _Density;
                float _MaxDistance;
                float _HeightFalloff;
                float _BaseHeight;
                float _NoiseScale;
                float _NoiseStrength;
                float _NoiseSpeed;
                float _ScatterIntensity;
                float _StepCount;
            CBUFFER_END

            // Simple fast 3D hash noise for smooth uniform haze variation
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            // Control room ceiling & desk light positions for subtle volumetric scattering
            float3 ComputeLightScatter(float3 worldPos)
            {
                float coolGlow = 0.0;
                // 6 ceiling fluorescent lamps (y = 5.07)
                float3 ceilingPos[6] = {
                    float3(-5.5, 5.07, -6.55),
                    float3( 0.0, 5.07, -6.55),
                    float3( 5.5, 5.07, -6.55),
                    float3(-5.5, 5.07,  2.50),
                    float3( 0.0, 5.07,  6.42),
                    float3( 5.5, 5.07,  2.50)
                };
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float d2 = dot(worldPos - ceilingPos[i], worldPos - ceilingPos[i]);
                    coolGlow += 1.0 / (1.0 + d2 * 0.28);
                }

                float warmGlow = 0.0;
                // 2 warm desk lamps
                float3 deskPos[2] = {
                    float3( 1.40, 1.45, -0.49),
                    float3(-1.51, 1.44, -0.66)
                };
                [unroll]
                for (int j = 0; j < 2; j++)
                {
                    float d2 = dot(worldPos - deskPos[j], worldPos - deskPos[j]);
                    warmGlow += 1.0 / (1.0 + d2 * 0.85);
                }

                return _ScatterColor.rgb * coolGlow + _WarmScatterColor.rgb * warmGlow;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif

                float3 worldPos = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 rayOrigin = GetCameraPositionWS();
                float3 rayVec = worldPos - rayOrigin;
                float totalDist = length(rayVec);
                float3 rayDir = rayVec / max(totalDist, 1e-4);

                float marchDist = min(totalDist, _MaxDistance);
                int steps = (int)clamp(_StepCount, 4.0, 24.0);
                float stepLen = marchDist / (float)steps;

                // Subtle screen-space dither to eliminate banding
                float dither = InterleavedGradientNoise(uv * _ScreenParams.xy, 0);

                float transmittance = 1.0;
                float3 accumLight = float3(0.0, 0.0, 0.0);

                [loop]
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + dither) * stepLen;
                    float3 p = rayOrigin + rayDir * t;

                    // Height-attenuated uniform density
                    float h = max(0.0, p.y - _BaseHeight);
                    float heightFactor = exp(-h * _HeightFalloff);

                    // Subtle drifting noise (dust/smoke uniformity)
                    float3 np = p * _NoiseScale + float3(_Time.y * _NoiseSpeed, _Time.y * _NoiseSpeed * 0.35, -_Time.y * _NoiseSpeed * 0.6);
                    float n = Noise3D(np);
                    float densityMod = lerp(1.0 - _NoiseStrength, 1.0 + _NoiseStrength, n);

                    float localDensity = _Density * heightFactor * densityMod;
                    float stepOpticalDepth = localDensity * stepLen;
                    float stepTrans = exp(-stepOpticalDepth);

                    float3 scatter = ComputeLightScatter(p) * _ScatterIntensity;
                    float3 stepColor = _FogColor.rgb + scatter;

                    accumLight += transmittance * stepColor * (1.0 - stepTrans);
                    transmittance *= stepTrans;
                }

                half3 finalCol = sceneCol.rgb * transmittance + accumLight;
                return half4(finalCol, sceneCol.a);
            }
            ENDHLSL
        }
    }
}
