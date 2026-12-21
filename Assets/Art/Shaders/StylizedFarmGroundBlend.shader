Shader "Custom/StylizedFarmGroundBlend"
{
    Properties
    {
        [Header(Farm World Space Mask)]
        _FarmMask ("Farm Mask (R:Path G:GrassEligibility B:GrowthOrder)", 2D) = "black" {}
        _BoundsMinXZ ("Farm Bounds Min XZ", Vector) = (-19.37, -13.95, 0, 0)
        _BoundsSizeXZ ("Farm Bounds Size XZ", Vector) = (41.80, 33.73, 0, 0)

        [Header(Story Ground Colors)]
        _DrySoilColor ("Dry Soil Color (Day 1)", Color) = (0.59, 0.44, 0.31, 1)
        _DrySoilAccentColor ("Dry Soil Subtle Accent", Color) = (0.51, 0.37, 0.26, 1)
        _LushGrassColor ("Lush Grass Color (Day 4)", Color) = (0.28, 0.64, 0.21, 1)
        _LushGrassAccentColor ("Lush Grass Sunlit Accent", Color) = (0.43, 0.76, 0.26, 1)
        _PathColor ("Path Color (Packed Sandy Earth)", Color) = (0.87, 0.76, 0.59, 1)
        _PathWarmthByProgress ("Path Warmth Lift by Progress", Range(0.0, 0.35)) = 0.12

        [Header(Story Lush Transition)]
        _LushProgress ("Lush Progress (0=Dry, 1=Lush)", Range(0.0, 1.0)) = 0.0
        _GrowthEdgeSoftness ("Growth Edge Softness", Range(0.03, 0.40)) = 0.16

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
            float4 _BoundsMinXZ;
            float4 _BoundsSizeXZ;

            float4 _DrySoilColor;
            float4 _DrySoilAccentColor;
            float4 _LushGrassColor;
            float4 _LushGrassAccentColor;
            float4 _PathColor;
            float  _PathWarmthByProgress;

            float  _LushProgress;
            float  _GrowthEdgeSoftness;

            float  _EdgeNoiseScale;
            float  _EdgeNoiseStrength;
            float  _ProceduralDetailStrength;
            float  _DiffuseWrap;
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

            TEXTURE2D(_FarmMask); SAMPLER(sampler_FarmMask);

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

                // 1. Exact Farm world-space UV
                float2 safeSize = max(_BoundsSizeXZ.xy, float2(0.001, 0.001));
                float2 maskUV = saturate((posWS.xz - _BoundsMinXZ.xy) / safeSize);

                // R = Path, G = Grass Eligibility, B = Organic Growth Order
                float3 farmMask = SAMPLE_TEXTURE2D(_FarmMask, sampler_FarmMask, maskUV).rgb;
                float pathW = farmMask.r;
                float grassEligibility = farmMask.g;
                float growthOrder = farmMask.b;

                // 2. Organic edge breakup along transitions (hand-painted cozy border)
                float edgeNoiseA = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                float edgeNoiseB = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.37) + float2(19.4, 7.2)) - 0.5) * 2.0;
                float edgeNoiseC = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 0.65) + float2(37.2, 13.9)) - 0.5) * 2.0;

                if (_EdgeNoiseStrength > 0.001)
                {
                    float s = _EdgeNoiseStrength * 0.42;
                    pathW = saturate(pathW + edgeNoiseA * s * (4.0 * pathW * (1.0 - pathW)));
                    grassEligibility = saturate(grassEligibility + edgeNoiseB * s * (4.0 * grassEligibility * (1.0 - grassEligibility)));
                }

                // 3. Story Lush Spread (0.0 = 100% dry brown, 1.0 = full eligible meadow)
                float progress = saturate(_LushProgress);
                float grassWeight = 0.0;
                if (progress > 0.001)
                {
                    float softness = max(_GrowthEdgeSoftness, 0.02);
                    float perturbedOrder = clamp(growthOrder + edgeNoiseC * (_EdgeNoiseStrength * 0.16), 0.02, 0.98);
                    float threshold = lerp(-softness, 1.0 + softness, progress);
                    float organicSpread = 1.0 - smoothstep(threshold - softness, threshold + softness, perturbedOrder);
                    grassWeight = saturate(organicSpread) * grassEligibility;
                }

                // 4. Stylized procedural macro/micro surface colors (consistent with StylizedGroundBlend)
                float macroVar = SoftFbm2D(posWS.xz * 0.09);
                float macroSigned = (macroVar - 0.5) * 2.0;
                float microGrass = (SmoothNoise2D(posWS.xz * 1.65) - 0.5) * 2.0;
                float microDirt = (SmoothNoise2D(posWS.xz * 2.35 + float2(7.1, 3.3)) - 0.5) * 2.0;
                float microPath = (SmoothNoise2D(posWS.xz * 2.80 + float2(17.4, 9.2)) - 0.5) * 2.0;

                float3 drySoilCol = lerp(_DrySoilAccentColor.rgb, _DrySoilColor.rgb, smoothstep(0.2, 0.8, macroVar));
                float3 lushGrassCol = lerp(_LushGrassColor.rgb, _LushGrassAccentColor.rgb, smoothstep(0.25, 0.82, macroVar));

                // Day 1 path slightly muted; warms gently as island heals
                float3 day1Path = _PathColor.rgb * float3(0.91, 0.90, 0.88);
                float3 lushPath = _PathColor.rgb * (1.0 + _PathWarmthByProgress * float3(1.0, 0.82, 0.48));
                float3 pathCol = lerp(day1Path, lushPath, progress);

                if (_ProceduralDetailStrength > 0.001)
                {
                    float d = _ProceduralDetailStrength;
                    drySoilCol *= (1.0 + (macroSigned * 0.45 + microDirt * 0.55) * d);
                    lushGrassCol *= (1.0 + (macroSigned * 0.55 + microGrass * 0.45) * d);
                    pathCol *= (1.0 + (macroSigned * 0.35 + microPath * 0.50) * d);
                }

                // Combine dry soil -> lush grass (eligible areas) -> warm paths on top
                float3 groundCol = lerp(drySoilCol, lushGrassCol, grassWeight);
                float3 albedo = lerp(groundCol, pathCol, pathW);

                // 5. Stylized URP Main Light + Real-Time Shadow Receiving + Skybox Ambient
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
