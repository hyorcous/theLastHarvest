Shader "Custom/StylizedCozySea"
{
    Properties
    {
        [Header(Water Palette)]
        _ShallowColor ("Shallow Color", Color) = (0.220, 0.851, 0.753, 1.0)
        _DeepColor ("Deep Color", Color) = (0.282, 0.792, 0.894, 1.0)
        _DepthDistance ("Depth Distance", Float) = 2.0
        _WaterAlpha ("Deep Water Alpha", Range(0.5, 1.0)) = 0.92

        [Header(World Space Waves)]
        _WaveSpeed ("Wave Speed", Float) = 0.05
        _WaveScale ("Wave World Scale", Float) = 0.14
        _WaveStrength ("Wave Normal Strength", Range(0.0, 1.0)) = 0.25

        [Header(Shore Foam)]
        _FoamColor ("Shore Foam Color", Color) = (0.92, 0.98, 1.0, 0.85)
        _FoamDistance ("Shore Foam Distance", Float) = 0.65

        [Header(Horizon Fog Dissolution)]
        _HorizonFadeStart ("Horizon Fog Fade Start (m)", Float) = 110.0
        _HorizonFadeEnd ("Horizon Fog Fade End (m)", Float) = 420.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardCozySea"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float _DepthDistance;
                float _WaterAlpha;
                float _WaveSpeed;
                float _WaveScale;
                float _WaveStrength;
                float4 _FoamColor;
                float _FoamDistance;
                float _HorizonFadeStart;
                float _HorizonFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float SmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float WaveHeight(float2 worldXZ, float t)
            {
                float2 uv1 = worldXZ * _WaveScale + float2(t, t * 0.55);
                float2 uv2 = worldXZ * (_WaveScale * 1.72) + float2(-t * 0.65, t * 0.85);
                return SmoothNoise(uv1) * 0.62 + SmoothNoise(uv2) * 0.38;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.screenPos = ComputeScreenPos(posInputs.positionCS);
                output.eyeDepth = -posInputs.positionVS.z;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 worldXZ = input.positionWS.xz;
                float t = _Time.y * (_WaveSpeed * 6.0);

                // Dual-layer world-space wave height & soft perturbed normal
                float hC = WaveHeight(worldXZ, t);
                float eps = 0.65;
                float hX = WaveHeight(worldXZ + float2(eps, 0.0), t);
                float hZ = WaveHeight(worldXZ + float2(0.0, eps), t);

                float3 normalWS = normalize(float3(
                    (hC - hX) * _WaveStrength * 2.4,
                    1.0,
                    (hC - hZ) * _WaveStrength * 2.4
                ));

                // Scene depth difference (gracefully handles missing/far depth buffer)
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthDiff = max(0.0, sceneEyeDepth - input.eyeDepth);

                float depthT = saturate(depthDiff / max(_DepthDistance, 0.05));
                float3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);

                // Subtle crest brightness modulation
                waterCol *= lerp(0.94, 1.07, smoothstep(0.25, 0.85, hC));

                // Lighting (main light diffuse tint + soft sky fresnel + gentle sun sparkle)
                Light mainLight = GetMainLight();
                float3 viewDirWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                float NdotL = saturate(dot(normalWS, mainLight.direction) * 0.45 + 0.55);
                float3 ambient = SampleSH(normalWS);
                float3 litCol = waterCol * (mainLight.color * NdotL * 0.72 + ambient * 0.55);

                // Soft horizon sky reflection fresnel
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0);
                float3 reflectTint = lerp(_DeepColor.rgb * 1.15, unity_FogColor.rgb, 0.55);
                litCol = lerp(litCol, reflectTint, fresnel * 0.45);

                // Soft sun glint (fades out cleanly toward the horizon)
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(normalWS, halfDir)), 48.0);
                float camDist = length(_WorldSpaceCameraPos - input.positionWS);
                float specHorizonFade = 1.0 - smoothstep(_HorizonFadeStart * 0.6, _HorizonFadeEnd, camDist);
                litCol += mainLight.color * spec * 0.35 * specHorizonFade;

                // Soft shore foam
                float foamEdge = 1.0 - smoothstep(0.0, max(_FoamDistance, 0.05), depthDiff);
                float foamBreakup = smoothstep(0.32, 0.72, hC + foamEdge * 0.38);
                float foamMask = saturate(foamEdge * foamBreakup * _FoamColor.a);
                litCol = lerp(litCol, _FoamColor.rgb * (mainLight.color * 0.5 + ambient * 0.5 + 0.15), foamMask);

                // Smooth shoreline transparency
                float shoreAlpha = smoothstep(0.0, 0.25, depthDiff);
                float alpha = lerp(_WaterAlpha * shoreAlpha, 1.0, foamMask * 0.5);
                alpha = max(alpha, 0.08 * shoreAlpha);

                // Per-pixel exact URP fog (prevents vertex-interpolation artifacts across large sea plane triangles)
                float viewZ = -TransformWorldToView(input.positionWS).z;
                float pixelFogFactor = 1.0;
                #if defined(FOG_LINEAR)
                    pixelFogFactor = saturate(viewZ * unity_FogParams.z + unity_FogParams.w);
                #elif defined(FOG_EXP)
                    pixelFogFactor = saturate(exp2(-unity_FogParams.y * viewZ));
                #elif defined(FOG_EXP2)
                    float fogE = unity_FogParams.x * viewZ;
                    pixelFogFactor = saturate(exp2(-fogE * fogE));
                #endif

                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    litCol = lerp(unity_FogColor.rgb, litCol, pixelFogFactor);
                    float horizonFade = smoothstep(_HorizonFadeStart, max(_HorizonFadeStart + 1.0, _HorizonFadeEnd), camDist);
                    litCol = lerp(litCol, unity_FogColor.rgb, horizonFade);
                    alpha = lerp(alpha, 1.0, saturate(max(horizonFade * 1.2, 1.0 - pixelFogFactor)));
                #endif

                return half4(litCol, saturate(alpha));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
