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
        [Normal] _Layer1BumpMap ("Layer 1 Normal (Grass)", 2D) = "bump" {}
        _Layer1BumpScale ("Layer 1 Normal Strength", Range(0.0, 2.0)) = 1.0
        _Layer1Color ("Layer 1 Color (Grass)", Color) = (0.50, 0.72, 0.38, 1)
        _Layer1Scale ("Layer 1 World Scale", Range(0.02, 2.0)) = 0.25
        _Layer1Smoothness ("Layer 1 Smoothness (Grass)", Range(0.0, 1.0)) = 0.18

        [Header(Layer 2 R Dirt Path)]
        _Layer2Tex ("Layer 2 Texture (Dirt)", 2D) = "white" {}
        [Normal] _Layer2BumpMap ("Layer 2 Normal (Dirt)", 2D) = "bump" {}
        _Layer2BumpScale ("Layer 2 Normal Strength", Range(0.0, 2.0)) = 1.0
        _Layer2Color ("Layer 2 Color (Dirt)", Color) = (0.66, 0.49, 0.34, 1)
        _Layer2Scale ("Layer 2 World Scale", Range(0.02, 2.0)) = 0.30
        _Layer2Smoothness ("Layer 2 Smoothness (Dirt)", Range(0.0, 1.0)) = 0.12

        [Header(Layer 3 G Stone Town)]
        _Layer3Tex ("Layer 3 Texture (Stone)", 2D) = "white" {}
        [Normal] _Layer3BumpMap ("Layer 3 Normal (Stone)", 2D) = "bump" {}
        _Layer3BumpScale ("Layer 3 Normal Strength", Range(0.0, 2.0)) = 1.0
        _Layer3Color ("Layer 3 Color (Stone)", Color) = (0.77, 0.74, 0.68, 1)
        _Layer3Scale ("Layer 3 World Scale", Range(0.02, 2.0)) = 0.28
        _Layer3Smoothness ("Layer 3 Smoothness (Stone)", Range(0.0, 1.0)) = 0.38

        [Header(Layer 4 B Beach Sand)]
        _Layer4Tex ("Layer 4 Texture (Sand)", 2D) = "white" {}
        [Normal] _Layer4BumpMap ("Layer 4 Normal (Sand)", 2D) = "bump" {}
        _Layer4BumpScale ("Layer 4 Normal Strength", Range(0.0, 2.0)) = 1.0
        _Layer4Color ("Layer 4 Color (Sand)", Color) = (0.94, 0.86, 0.71, 1)
        _Layer4Scale ("Layer 4 World Scale", Range(0.02, 2.0)) = 0.25
        _Layer4Smoothness ("Layer 4 Smoothness (Sand)", Range(0.0, 1.0)) = 0.46

        [Header(Dual Scale Anti Tiling)]
        _FarTileRatio ("Far Tile Scale Ratio", Range(0.10, 0.65)) = 0.27
        _DualScaleBlend ("Dual Scale Blend", Range(0.0, 1.0)) = 0.42

        [Header(Height Blend and Macro Variation)]
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.05, 4.0)) = 0.55
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0.0, 1.0)) = 0.35
        _HeightBlendContrast ("Height Blend Contrast", Range(0.0, 1.0)) = 0.35
        _EdgeAOStrength ("Transition Edge AO", Range(0.0, 0.5)) = 0.16
        _MacroScale ("Macro Patch Scale (18-24m)", Range(0.015, 0.15)) = 0.048
        _MacroVariationStrength ("Macro Color Variation", Range(0.0, 0.75)) = 0.28
        _GrassWarmTint ("Grass Sunlit Warm Tint", Color) = (1.14, 1.12, 0.80, 1)
        _GrassCoolTint ("Grass Shaded Emerald Tint", Color) = (0.76, 0.90, 0.78, 1)
        _DirtOchreTint ("Dirt Warm Ochre Tint", Color) = (1.08, 0.92, 0.76, 1)

        [Header(Surface Detail and Lighting)]
        _ProceduralDetailStrength ("Procedural Surface Detail", Range(0.0, 0.5)) = 0.18
        _ProceduralNormalStrength ("Procedural Normal Relief", Range(0.0, 1.5)) = 0.55
        _ProceduralNormalScale ("Procedural Normal Scale", Range(0.5, 8.0)) = 3.2
        _DiffuseWrap ("Stylized Diffuse Softness", Range(0.0, 1.0)) = 0.50
        _SpecularStrength ("Surface Specular Strength", Range(0.0, 1.0)) = 0.35
        _SpecularColor ("Surface Specular Tint", Color) = (1.0, 0.96, 0.88, 1)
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
            float _Layer1BumpScale;
            float _Layer1Smoothness;

            float4 _Layer2Color;
            float _Layer2Scale;
            float _Layer2BumpScale;
            float _Layer2Smoothness;

            float4 _Layer3Color;
            float _Layer3Scale;
            float _Layer3BumpScale;
            float _Layer3Smoothness;

            float4 _Layer4Color;
            float _Layer4Scale;
            float _Layer4BumpScale;
            float _Layer4Smoothness;

            float _FarTileRatio;
            float _DualScaleBlend;

            float _EdgeNoiseScale;
            float _EdgeNoiseStrength;
            float _HeightBlendContrast;
            float _EdgeAOStrength;
            float _MacroScale;
            float _MacroVariationStrength;
            float4 _GrassWarmTint;
            float4 _GrassCoolTint;
            float4 _DirtOchreTint;

            float _ProceduralDetailStrength;
            float _ProceduralNormalStrength;
            float _ProceduralNormalScale;
            float _DiffuseWrap;
            float _SpecularStrength;
            float4 _SpecularColor;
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

            TEXTURE2D(_SplatMap);       SAMPLER(sampler_SplatMap);
            TEXTURE2D(_Layer1Tex);      SAMPLER(sampler_Layer1Tex);
            TEXTURE2D(_Layer1BumpMap);  SAMPLER(sampler_Layer1BumpMap);
            TEXTURE2D(_Layer2Tex);      SAMPLER(sampler_Layer2Tex);
            TEXTURE2D(_Layer2BumpMap);  SAMPLER(sampler_Layer2BumpMap);
            TEXTURE2D(_Layer3Tex);      SAMPLER(sampler_Layer3Tex);
            TEXTURE2D(_Layer3BumpMap);  SAMPLER(sampler_Layer3BumpMap);
            TEXTURE2D(_Layer4Tex);      SAMPLER(sampler_Layer4Tex);
            TEXTURE2D(_Layer4BumpMap);  SAMPLER(sampler_Layer4BumpMap);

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

            float2 RotateUV(float2 uv, float c, float s)
            {
                return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
            }

            float3 SampleDualAlbedo(TEXTURE2D_PARAM(tex, samp), float2 posXZ, float scale, float macroMask, float2 rotOffset)
            {
                float2 uvNear = posXZ * scale;
                float2 uvFar = RotateUV(posXZ * (scale * _FarTileRatio), 0.80, 0.60) + rotOffset;
                float3 nearCol = SAMPLE_TEXTURE2D(tex, samp, uvNear).rgb;
                float3 farCol = SAMPLE_TEXTURE2D(tex, samp, uvFar).rgb;
                float blendAmt = saturate(_DualScaleBlend * lerp(0.65, 1.15, macroMask));
                return lerp(nearCol, farCol, blendAmt);
            }

            float3 SampleDualNormalTS(TEXTURE2D_PARAM(tex, samp), float2 posXZ, float scale, float bumpScale, float macroMask, float2 rotOffset)
            {
                float2 uvNear = posXZ * scale;
                float2 uvFar = RotateUV(posXZ * (scale * _FarTileRatio), 0.80, 0.60) + rotOffset;
                float3 nNear = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, uvNear), bumpScale);
                float3 nFar = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, uvFar), bumpScale * 0.75);
                float blendAmt = saturate(_DualScaleBlend * lerp(0.60, 1.05, macroMask));
                return normalize(lerp(nNear, nFar, blendAmt));
            }

            float SampleSurfaceHeight(float2 p, float freq, float ridgeMix)
            {
                float n1 = SmoothNoise2D(p * freq);
                float n2 = SmoothNoise2D(p * (freq * 2.17) + float2(13.7, 7.1));
                float ridge = 1.0 - abs(n2 * 2.0 - 1.0);
                return lerp(n1 * 0.65 + n2 * 0.35, n1 * 0.50 + ridge * 0.50, ridgeMix);
            }

            float3 PerturbNormalProcedural(float2 posXZ, float freq, float strength, float ridgeMix)
            {
                float eps = 0.08;
                float hC = SampleSurfaceHeight(posXZ, freq, ridgeMix);
                float hX = SampleSurfaceHeight(posXZ + float2(eps, 0.0), freq, ridgeMix);
                float hZ = SampleSurfaceHeight(posXZ + float2(0.0, eps), freq, ridgeMix);
                float dx = (hC - hX) * strength;
                float dz = (hC - hZ) * strength;
                return normalize(float3(dx, dz, 1.0));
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
                float3 geomNormalWS = normalize(input.normalWS);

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

                // Macro 18-24m variation mask
                float macroPatch = SoftFbm2D(posWS.xz * _MacroScale);
                float macroSigned = (macroPatch - 0.5) * 2.0;

                // 2. Dual-scale world-space Albedo sampling (anti-tiling)
                float3 raw1 = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer1Tex, sampler_Layer1Tex), posWS.xz, _Layer1Scale, macroPatch, float2(3.1, 7.7));
                float3 raw2 = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer2Tex, sampler_Layer2Tex), posWS.xz, _Layer2Scale, macroPatch, float2(11.4, 2.3));
                float3 raw3 = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer3Tex, sampler_Layer3Tex), posWS.xz, _Layer3Scale, macroPatch, float2(5.9, 14.2));
                float3 raw4 = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer4Tex, sampler_Layer4Tex), posWS.xz, _Layer4Scale, macroPatch, float2(17.2, 9.6));

                float3 col1 = raw1 * _Layer1Color.rgb;
                float3 col2 = raw2 * _Layer2Color.rgb;
                float3 col3 = raw3 * _Layer3Color.rgb;
                float3 col4 = raw4 * _Layer4Color.rgb;

                // 3. Organic edge noise + Height-Blend masking
                float edgeN1 = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                float edgeN2 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.37) + float2(19.4, 7.2)) - 0.5) * 2.0;
                float edgeN3 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.13) + float2(41.1, 29.8)) - 0.5) * 2.0;

                float transMask = saturate(4.0 * (w1 * (1.0 - w1) + w2 * (1.0 - w2) + w3 * (1.0 - w3) + w4 * (1.0 - w4)) * 0.45);

                if (_EdgeNoiseStrength > 0.001)
                {
                    float s = _EdgeNoiseStrength * 0.45;
                    w2 = saturate(w2 + edgeN1 * s * (4.0 * w2 * (1.0 - w2)));
                    w3 = saturate(w3 + edgeN2 * s * (4.0 * w3 * (1.0 - w3)));
                    w4 = saturate(w4 + edgeN3 * s * (4.0 * w4 * (1.0 - w4)));
                    w1 = saturate(w1 - (edgeN1 + edgeN2 + edgeN3) * (s * 0.33) * (4.0 * w1 * (1.0 - w1)));
                }

                // Height-blend weighting from luminance + FBM tufts
                float3 lumaVec = float3(0.299, 0.587, 0.114);
                float h1 = dot(raw1, lumaVec) * 0.45 + SoftFbm2D(posWS.xz * 1.35) * 0.55;
                float h2 = dot(raw2, lumaVec) * 0.45 + SoftFbm2D(posWS.xz * 1.10 + float2(6.3, 1.9)) * 0.55;
                float h3 = dot(raw3, lumaVec) * 0.55 + SmoothNoise2D(posWS.xz * 0.90 + float2(14.1, 8.7)) * 0.45;
                float h4 = dot(raw4, lumaVec) * 0.40 + SmoothNoise2D(posWS.xz * 0.85 + float2(22.4, 3.5)) * 0.60;

                if (_HeightBlendContrast > 0.001)
                {
                    float depth = lerp(0.55, 0.08, _HeightBlendContrast);
                    float4 hw = float4(w1 + h1 * 0.38, w2 + h2 * 0.34, w3 + h3 * 0.42, w4 + h4 * 0.32);
                    hw *= step(0.001, float4(w1, w2, w3, w4));
                    float maxH = max(max(hw.x, hw.y), max(hw.z, hw.w)) - depth;
                    float4 b = max(hw - maxH, 0.0);
                    float bSum = max(b.x + b.y + b.z + b.w, 0.0001);
                    w1 = b.x / bSum;
                    w2 = b.y / bSum;
                    w3 = b.z / bSum;
                    w4 = b.w / bSum;
                }
                else
                {
                    float totalW = max(w1 + w2 + w3 + w4, 0.0001);
                    float invTotal = 1.0 / totalW;
                    w1 *= invTotal; w2 *= invTotal; w3 *= invTotal; w4 *= invTotal;
                }

                // 4. Macro color variation (warm sunlit yellow-green vs cool emerald) + dirt ochre warmth + micro detail
                float3 grassMacroTint = lerp(_GrassCoolTint.rgb, _GrassWarmTint.rgb, smoothstep(0.22, 0.78, macroPatch));
                col1 *= lerp(float3(1.0, 1.0, 1.0), grassMacroTint, _MacroVariationStrength);
                col2 *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * (0.45 + 0.55 * macroPatch));

                if (_ProceduralDetailStrength > 0.001)
                {
                    float microGrass = (SmoothNoise2D(posWS.xz * 1.8) - 0.5) * 2.0;
                    float microDirt = (SmoothNoise2D(posWS.xz * 2.6 + float2(7.1, 3.3)) - 0.5) * 2.0;
                    float microStone = (SmoothNoise2D(posWS.xz * 1.3 + float2(23.5, 11.7)) - 0.5) * 2.0;
                    float microSand = sin(posWS.x * 2.2 + posWS.z * 1.4 + macroSigned * 2.4) * 0.6;

                    float d = _ProceduralDetailStrength;
                    col1 *= (1.0 + (macroSigned * 0.42 + microGrass * 0.58) * d);
                    col2 *= (1.0 + (macroSigned * 0.35 + microDirt * 0.65) * d);
                    col3 *= (1.0 + (macroSigned * 0.28 + microStone * 0.72) * d);
                    col4 *= (1.0 + (macroSigned * 0.30 + microSand * 0.55) * d);
                }

                float3 albedo = col1 * w1 + col2 * w2 + col3 * w3 + col4 * w4;

                // Subtle ambient occlusion along layer transition borders
                float edgeAO = 1.0 - transMask * _EdgeAOStrength * (0.4 + 0.6 * (1.0 - h1));
                albedo *= saturate(edgeAO);

                // 5. Normal maps + Procedural micro-normal relief
                float3 n1 = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer1BumpMap, sampler_Layer1BumpMap), posWS.xz, _Layer1Scale, _Layer1BumpScale, macroPatch, float2(3.1, 7.7));
                float3 n2 = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer2BumpMap, sampler_Layer2BumpMap), posWS.xz, _Layer2Scale, _Layer2BumpScale, macroPatch, float2(11.4, 2.3));
                float3 n3 = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer3BumpMap, sampler_Layer3BumpMap), posWS.xz, _Layer3Scale, _Layer3BumpScale, macroPatch, float2(5.9, 14.2));
                float3 n4 = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer4BumpMap, sampler_Layer4BumpMap), posWS.xz, _Layer4Scale, _Layer4BumpScale, macroPatch, float2(17.2, 9.6));
                float3 normalTS = normalize(n1 * w1 + n2 * w2 + n3 * w3 + n4 * w4);

                if (_ProceduralNormalStrength > 0.001)
                {
                    float ridgeMix = saturate(w3 * 0.8 + w2 * 0.35);
                    float layerRelief = w1 * 0.85 + w2 * 0.95 + w3 * 1.15 + w4 * 0.55;
                    float3 procTS = PerturbNormalProcedural(posWS.xz, _ProceduralNormalScale, _ProceduralNormalStrength * layerRelief, ridgeMix);
                    normalTS = normalize(float3(normalTS.xy + procTS.xy, normalTS.z * procTS.z));
                }

                // Orthonormal world-space tangent frame for ground/slope normal mapping
                float3 upRef = abs(geomNormalWS.y) > 0.95 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
                float3 tangentWS = normalize(cross(upRef, geomNormalWS));
                float3 bitangentWS = cross(geomNormalWS, tangentWS);
                float3 normalWS = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + geomNormalWS * normalTS.z);

                // 6. Per-layer Smoothness + URP Main Light + Shadow + View Specular + Ambient
                float smoothness = _Layer1Smoothness * w1 + _Layer2Smoothness * w2 + _Layer3Smoothness * w3 + _Layer4Smoothness * w4;
                // Slightly shinier damp sand near shoreline edges
                smoothness = saturate(smoothness + w4 * 0.08 * smoothstep(0.6, 1.0, w4));

                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));

                float ndl = dot(normalWS, mainLight.direction);
                float wrappedDiffuse = saturate(ndl * (1.0 - _DiffuseWrap * 0.5) + _DiffuseWrap * 0.5);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litTerm = wrappedDiffuse * shadowAtten;

                float3 shadeColor = lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), litTerm);
                float3 directLight = albedo * mainLight.color * shadeColor;

                // Soft Blinn-Phong specular scaled by per-layer smoothness
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                float specPower = lerp(6.0, 96.0, smoothness * smoothness);
                float ndh = saturate(dot(normalWS, halfVec));
                float specTerm = pow(ndh, specPower) * smoothness * _SpecularStrength * shadowAtten * saturate(ndl + 0.15);
                float3 specular = mainLight.color * _SpecularColor.rgb * specTerm;

                float3 ambient = SampleSH(normalWS) * albedo * 0.52;
                float3 finalColor = directLight + specular + ambient;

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
