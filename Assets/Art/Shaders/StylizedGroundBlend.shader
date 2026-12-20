Shader "Custom/StylizedGroundBlend"
{
    Properties
    {
        [Header(World Space Splatmap)]
        _SplatMap ("Splat Map (R:Dirt G:Stone B:Sand Base:Grass)", 2D) = "black" {}
        _MapOriginXZ ("Map Origin XZ (World Min)", Vector) = (-50, -50, 0, 0)
        _MapSizeXZ ("Map Size XZ (World Span)", Vector) = (120, 120, 0, 0)

        [Header(Layer 1 Base Grass)]
        _Layer1Tex ("Layer 1 Texture (Grass)", 2D) = "white" {}
        _Layer1Color ("Layer 1 Color (Grass)", Color) = (0.50, 0.72, 0.38, 1)
        _Layer1Scale ("Layer 1 World Scale", Range(0.02, 2.0)) = 0.25

        [Header(Layer 2 R Dirt Path)]
        _Layer2Tex ("Layer 2 Texture (Dirt)", 2D) = "white" {}
        _Layer2Color ("Layer 2 Color (Dirt)", Color) = (0.66, 0.49, 0.34, 1)
        _Layer2Scale ("Layer 2 World Scale", Range(0.02, 2.0)) = 0.30

        [Header(Layer 3 G Stone Town)]
        _Layer3Tex ("Layer 3 Texture (Stone)", 2D) = "white" {}
        _Layer3Color ("Layer 3 Color (Stone)", Color) = (0.77, 0.74, 0.68, 1)
        _Layer3Scale ("Layer 3 World Scale", Range(0.02, 2.0)) = 0.28

        [Header(Layer 4 B Beach Sand)]
        _Layer4Tex ("Layer 4 Texture (Sand)", 2D) = "white" {}
        _Layer4Color ("Layer 4 Color (Sand)", Color) = (0.94, 0.86, 0.71, 1)
        _Layer4Scale ("Layer 4 World Scale", Range(0.02, 2.0)) = 0.25

        [Header(Organic Transition and Cozy Surface)]
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.05, 4.0)) = 0.55
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0.0, 1.0)) = 0.35
        _ProceduralDetailStrength ("Procedural Surface Detail", Range(0.0, 0.5)) = 0.14
        _DiffuseWrap ("Stylized Diffuse Softness", Range(0.0, 1.0)) = 0.55
        _ShadowTint ("Shadow Tint Color", Color) = (0.56, 0.54, 0.67, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MapOriginXZ;
            float4 _MapSizeXZ;

            float4 _Layer1Color;
            float _Layer1Scale;

            float4 _Layer2Color;
            float _Layer2Scale;

            float4 _Layer3Color;
            float _Layer3Scale;

            float4 _Layer4Color;
            float _Layer4Scale;

            float _EdgeNoiseScale;
            float _EdgeNoiseStrength;
            float _ProceduralDetailStrength;
            float _DiffuseWrap;
            float4 _ShadowTint;
        CBUFFER_END
        ENDHLSL

        // =====================================================================
        // PASS 1: UNIVERSAL FORWARD
        // =====================================================================
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SplatMap);  SAMPLER(sampler_SplatMap);
            TEXTURE2D(_Layer1Tex); SAMPLER(sampler_Layer1Tex);
            TEXTURE2D(_Layer2Tex); SAMPLER(sampler_Layer2Tex);
            TEXTURE2D(_Layer3Tex); SAMPLER(sampler_Layer3Tex);
            TEXTURE2D(_Layer4Tex); SAMPLER(sampler_Layer4Tex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float SmoothNoise2D(float2 p)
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

            float SoftFbm2D(float2 p)
            {
                float v = 0.0;
                float a = 0.54;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 3; i++)
                {
                    v += a * SmoothNoise2D(p);
                    p = mul(rot, p) * 2.03 + float2(11.3, 23.7);
                    a *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 posWS = input.positionWS;
                float3 normalWS = normalize(input.normalWS);

                // 1. World-space Splatmap UV
                float2 safeSize = max(_MapSizeXZ.xy, float2(0.001, 0.001));
                float2 splatUV = saturate((posWS.xz - _MapOriginXZ.xy) / safeSize);

                // Alpha-safe splat weights: R=Dirt, G=Stone, B=Sand, Base=max(0, 1-(R+G+B))
                float3 splatRGB = SAMPLE_TEXTURE2D(_SplatMap, sampler_SplatMap, splatUV).rgb;
                float sumRGB = splatRGB.r + splatRGB.g + splatRGB.b;
                if (sumRGB > 1.0)
                {
                    splatRGB /= sumRGB;
                    sumRGB = 1.0;
                }

                float w1 = max(0.0, 1.0 - sumRGB); // Base Grass
                float w2 = splatRGB.r;             // Dirt Path
                float w3 = splatRGB.g;             // Stone Town
                float w4 = splatRGB.b;             // Beach Sand

                // 2. Organic hand-painted edge noise along transition zones (0 < w < 1)
                if (_EdgeNoiseStrength > 0.001)
                {
                    float edgeN1 = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                    float edgeN2 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.37) + float2(19.4, 7.2)) - 0.5) * 2.0;
                    float edgeN3 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.13) + float2(41.1, 29.8)) - 0.5) * 2.0;

                    float s = _EdgeNoiseStrength * 0.45;
                    w2 = saturate(w2 + edgeN1 * s * (4.0 * w2 * (1.0 - w2)));
                    w3 = saturate(w3 + edgeN2 * s * (4.0 * w3 * (1.0 - w3)));
                    w4 = saturate(w4 + edgeN3 * s * (4.0 * w4 * (1.0 - w4)));
                    w1 = saturate(w1 - (edgeN1 + edgeN2 + edgeN3) * (s * 0.33) * (4.0 * w1 * (1.0 - w1)));

                    float totalW = w1 + w2 + w3 + w4;
                    if (totalW > 0.0001)
                    {
                        float invTotal = 1.0 / totalW;
                        w1 *= invTotal;
                        w2 *= invTotal;
                        w3 *= invTotal;
                        w4 *= invTotal;
                    }
                    else
                    {
                        w1 = 1.0; w2 = 0.0; w3 = 0.0; w4 = 0.0;
                    }
                }

                // 3. World-space 4-layer sampling + cozy procedural micro-detail
                float3 col1 = SAMPLE_TEXTURE2D(_Layer1Tex, sampler_Layer1Tex, posWS.xz * _Layer1Scale).rgb * _Layer1Color.rgb;
                float3 col2 = SAMPLE_TEXTURE2D(_Layer2Tex, sampler_Layer2Tex, posWS.xz * _Layer2Scale).rgb * _Layer2Color.rgb;
                float3 col3 = SAMPLE_TEXTURE2D(_Layer3Tex, sampler_Layer3Tex, posWS.xz * _Layer3Scale).rgb * _Layer3Color.rgb;
                float3 col4 = SAMPLE_TEXTURE2D(_Layer4Tex, sampler_Layer4Tex, posWS.xz * _Layer4Scale).rgb * _Layer4Color.rgb;

                if (_ProceduralDetailStrength > 0.001)
                {
                    float macroVar = (SoftFbm2D(posWS.xz * 0.09) - 0.5) * 2.0;
                    float microGrass = (SmoothNoise2D(posWS.xz * 1.6) - 0.5) * 2.0;
                    float microDirt = (SmoothNoise2D(posWS.xz * 2.4 + float2(7.1, 3.3)) - 0.5) * 2.0;
                    float microStone = (SmoothNoise2D(posWS.xz * 1.2 + float2(23.5, 11.7)) - 0.5) * 2.0;
                    float microSand = sin(posWS.x * 2.2 + posWS.z * 1.4 + macroVar * 2.4) * 0.6;

                    float d = _ProceduralDetailStrength;
                    col1 *= (1.0 + (macroVar * 0.55 + microGrass * 0.45) * d);
                    col2 *= (1.0 + (macroVar * 0.45 + microDirt * 0.55) * d);
                    col3 *= (1.0 + (macroVar * 0.35 + microStone * 0.65) * d);
                    col4 *= (1.0 + (macroVar * 0.40 + microSand * 0.45) * d);
                }

                float3 albedo = col1 * w1 + col2 * w2 + col3 * w3 + col4 * w4;

                // 4. Stylized URP Main Light + Real-Time Shadow Receiving + Skybox Ambient
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndl = dot(normalWS, mainLight.direction);
                float wrappedDiffuse = saturate(ndl * (1.0 - _DiffuseWrap * 0.5) + _DiffuseWrap * 0.5);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litTerm = wrappedDiffuse * shadowAtten;

                float3 shadeColor = lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), litTerm);
                float3 directLight = albedo * mainLight.color * shadeColor;
                float3 ambient = SampleSH(normalWS) * albedo * 0.52;

                float3 finalColor = directLight + ambient;

                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, posWS);
                    float addNdl = saturate(dot(normalWS, addLight.direction) * 0.65 + 0.35);
                    float addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    finalColor += albedo * addLight.color * (addNdl * addAtten);
                }
                #endif

                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: SHADOW CASTER
        // =====================================================================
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 3: DEPTH ONLY
        // =====================================================================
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthOnlyFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 4: DEPTH NORMALS
        // =====================================================================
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
