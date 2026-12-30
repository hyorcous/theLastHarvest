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

        [Header(Optional Layer PBR Maps)]
        _DrySoilTex ("Dry Soil Albedo", 2D) = "white" {}
        [Normal] _DrySoilBumpMap ("Dry Soil Normal", 2D) = "bump" {}
        _DrySoilScale ("Dry Soil World Scale", Range(0.02, 2.0)) = 0.28
        _DrySoilBumpScale ("Dry Soil Normal Strength", Range(0.0, 2.0)) = 1.0
        _DrySoilSmoothness ("Dry Soil Smoothness", Range(0.0, 1.0)) = 0.12

        _LushGrassTex ("Lush Grass Albedo", 2D) = "white" {}
        [Normal] _LushGrassBumpMap ("Lush Grass Normal", 2D) = "bump" {}
        _LushGrassScale ("Lush Grass World Scale", Range(0.02, 2.0)) = 0.24
        _LushGrassBumpScale ("Lush Grass Normal Strength", Range(0.0, 2.0)) = 1.0
        _GrassSmoothness ("Lush Grass Smoothness", Range(0.0, 1.0)) = 0.18

        _PathTex ("Path Albedo", 2D) = "white" {}
        [Normal] _PathBumpMap ("Path Normal", 2D) = "bump" {}
        _PathScale ("Path World Scale", Range(0.02, 2.0)) = 0.30
        _PathBumpScale ("Path Normal Strength", Range(0.0, 2.0)) = 1.0
        _PathSmoothness ("Path Smoothness", Range(0.0, 1.0)) = 0.16

        [Header(Story Lush Transition)]
        _LushProgress ("Lush Progress (0=Dry, 1=Lush)", Range(0.0, 1.0)) = 0.0
        _GrowthEdgeSoftness ("Growth Edge Softness", Range(0.03, 0.40)) = 0.16

        [Header(Dual Scale Anti Tiling)]
        _FarTileRatio ("Far Tile Scale Ratio", Range(0.10, 0.65)) = 0.27
        _DualScaleBlend ("Dual Scale Blend", Range(0.0, 1.0)) = 0.42

        [Header(Height Blend and Macro Variation)]
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.05, 4.0)) = 0.55
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0.0, 1.0)) = 0.35
        _HeightBlendContrast ("Height Blend Contrast", Range(0.0, 1.0)) = 0.38
        _EdgeAOStrength ("Transition Edge AO", Range(0.0, 0.5)) = 0.16
        _MacroScale ("Macro Patch Scale (18-24m)", Range(0.015, 0.15)) = 0.048
        _MacroVariationStrength ("Macro Color Variation", Range(0.0, 0.75)) = 0.28
        _GrassWarmTint ("Grass Sunlit Warm Tint", Color) = (1.14, 1.12, 0.80, 1)
        _GrassCoolTint ("Grass Shaded Emerald Tint", Color) = (0.76, 0.90, 0.78, 1)
        _DirtOchreTint ("Dirt Warm Ochre Tint", Color) = (1.06, 0.92, 0.78, 1)

        [Header(Surface Detail and Lighting)]
        _ProceduralDetailStrength ("Procedural Surface Detail", Range(0.0, 0.5)) = 0.18
        _ProceduralNormalStrength ("Procedural Normal Relief", Range(0.0, 1.5)) = 0.55
        _ProceduralNormalScale ("Procedural Normal Scale", Range(0.5, 8.0)) = 3.2
        _DiffuseWrap ("Stylized Diffuse Softness", Range(0.0, 1.0)) = 0.50
        _SpecularStrength ("Surface Specular Strength", Range(0.0, 1.0)) = 0.32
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
            float4 _BoundsMinXZ;
            float4 _BoundsSizeXZ;

            float4 _DrySoilColor;
            float4 _DrySoilAccentColor;
            float4 _LushGrassColor;
            float4 _LushGrassAccentColor;
            float4 _PathColor;
            float  _PathWarmthByProgress;

            float  _DrySoilScale;
            float  _DrySoilBumpScale;
            float  _DrySoilSmoothness;

            float  _LushGrassScale;
            float  _LushGrassBumpScale;
            float  _GrassSmoothness;

            float  _PathScale;
            float  _PathBumpScale;
            float  _PathSmoothness;

            float  _LushProgress;
            float  _GrowthEdgeSoftness;

            float  _FarTileRatio;
            float  _DualScaleBlend;

            float  _EdgeNoiseScale;
            float  _EdgeNoiseStrength;
            float  _HeightBlendContrast;
            float  _EdgeAOStrength;
            float  _MacroScale;
            float  _MacroVariationStrength;
            float4 _GrassWarmTint;
            float4 _GrassCoolTint;
            float4 _DirtOchreTint;

            float  _ProceduralDetailStrength;
            float  _ProceduralNormalStrength;
            float  _ProceduralNormalScale;
            float  _DiffuseWrap;
            float  _SpecularStrength;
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

            TEXTURE2D(_FarmMask);         SAMPLER(sampler_FarmMask);
            TEXTURE2D(_DrySoilTex);       SAMPLER(sampler_DrySoilTex);
            TEXTURE2D(_DrySoilBumpMap);   SAMPLER(sampler_DrySoilBumpMap);
            TEXTURE2D(_LushGrassTex);     SAMPLER(sampler_LushGrassTex);
            TEXTURE2D(_LushGrassBumpMap); SAMPLER(sampler_LushGrassBumpMap);
            TEXTURE2D(_PathTex);          SAMPLER(sampler_PathTex);
            TEXTURE2D(_PathBumpMap);      SAMPLER(sampler_PathBumpMap);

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

                // 1. Exact Farm/Town world-space UV
                float2 safeSize = max(_BoundsSizeXZ.xy, float2(0.001, 0.001));
                float2 maskUV = saturate((posWS.xz - _BoundsMinXZ.xy) / safeSize);

                // R = Path, G = Grass Eligibility, B = Organic Growth Order
                float3 farmMask = SAMPLE_TEXTURE2D(_FarmMask, sampler_FarmMask, maskUV).rgb;
                float pathW = farmMask.r;
                float grassEligibility = farmMask.g;
                float growthOrder = farmMask.b;

                // 18-24m macro patch variation
                float macroPatch = SoftFbm2D(posWS.xz * _MacroScale);
                float macroSigned = (macroPatch - 0.5) * 2.0;

                // 2. Optional dual-scale layer textures (white/flat fallback if unassigned)
                float3 rawDry = SampleDualAlbedo(TEXTURE2D_ARGS(_DrySoilTex, sampler_DrySoilTex), posWS.xz, _DrySoilScale, macroPatch, float2(3.1, 7.7));
                float3 rawGrass = SampleDualAlbedo(TEXTURE2D_ARGS(_LushGrassTex, sampler_LushGrassTex), posWS.xz, _LushGrassScale, macroPatch, float2(11.4, 2.3));
                float3 rawPath = SampleDualAlbedo(TEXTURE2D_ARGS(_PathTex, sampler_PathTex), posWS.xz, _PathScale, macroPatch, float2(5.9, 14.2));

                // 3. Organic edge breakup along transitions + Height-Blend tuft masking
                float edgeNoiseA = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                float edgeNoiseB = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.37) + float2(19.4, 7.2)) - 0.5) * 2.0;
                float edgeNoiseC = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 0.65) + float2(37.2, 13.9)) - 0.5) * 2.0;

                float3 lumaVec = float3(0.299, 0.587, 0.114);
                float hDry = dot(rawDry, lumaVec) * 0.45 + SoftFbm2D(posWS.xz * 1.25 + float2(2.7, 8.1)) * 0.55;
                float hGrass = dot(rawGrass, lumaVec) * 0.45 + SoftFbm2D(posWS.xz * 1.50 + float2(15.3, 4.4)) * 0.55;
                float hPath = dot(rawPath, lumaVec) * 0.45 + SmoothNoise2D(posWS.xz * 1.15 + float2(9.1, 18.2)) * 0.55;

                if (_EdgeNoiseStrength > 0.001)
                {
                    float s = _EdgeNoiseStrength * 0.42;
                    pathW = saturate(pathW + edgeNoiseA * s * (4.0 * pathW * (1.0 - pathW)));
                    grassEligibility = saturate(grassEligibility + edgeNoiseB * s * (4.0 * grassEligibility * (1.0 - grassEligibility)));
                }

                // Height-blend path border so grass encroaches in natural tufts
                float pathTransition = 4.0 * pathW * (1.0 - pathW);
                if (_HeightBlendContrast > 0.001 && pathTransition > 0.01)
                {
                    float hDelta = (hPath - hGrass) * _HeightBlendContrast * 0.55;
                    pathW = saturate(pathW + hDelta * pathTransition);
                }

                // 4. Story Lush Spread (0.0 = 100% dry brown, 1.0 = full eligible meadow) with height breakup
                float progress = saturate(_LushProgress);
                float grassWeight = 0.0;
                if (progress > 0.001)
                {
                    float softness = max(_GrowthEdgeSoftness, 0.02);
                    float tuftOffset = (hGrass - hDry) * (_HeightBlendContrast * 0.22);
                    float perturbedOrder = clamp(growthOrder + edgeNoiseC * (_EdgeNoiseStrength * 0.16) - tuftOffset, 0.02, 0.98);
                    float threshold = lerp(-softness, 1.0 + softness, progress);
                    float organicSpread = 1.0 - smoothstep(threshold - softness, threshold + softness, perturbedOrder);
                    grassWeight = saturate(organicSpread) * grassEligibility;
                }

                // 5. Macro warm/cool colors + dirt ochre warmth + procedural micro detail
                float3 drySoilCol = lerp(_DrySoilAccentColor.rgb, _DrySoilColor.rgb, smoothstep(0.2, 0.8, macroPatch)) * rawDry;
                drySoilCol *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * (0.4 + 0.6 * macroPatch));

                float3 lushGrassCol = lerp(_LushGrassColor.rgb, _LushGrassAccentColor.rgb, smoothstep(0.22, 0.80, macroPatch)) * rawGrass;
                float3 grassMacroTint = lerp(_GrassCoolTint.rgb, _GrassWarmTint.rgb, smoothstep(0.22, 0.78, macroPatch));
                lushGrassCol *= lerp(float3(1.0, 1.0, 1.0), grassMacroTint, _MacroVariationStrength);

                float3 day1Path = _PathColor.rgb * float3(0.91, 0.90, 0.88);
                float3 lushPath = _PathColor.rgb * (1.0 + _PathWarmthByProgress * float3(1.0, 0.82, 0.48));
                float3 pathCol = lerp(day1Path, lushPath, progress) * rawPath;
                pathCol *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * 0.45);

                if (_ProceduralDetailStrength > 0.001)
                {
                    float microGrass = (SmoothNoise2D(posWS.xz * 1.75) - 0.5) * 2.0;
                    float microDirt = (SmoothNoise2D(posWS.xz * 2.45 + float2(7.1, 3.3)) - 0.5) * 2.0;
                    float microPath = (SmoothNoise2D(posWS.xz * 2.85 + float2(17.4, 9.2)) - 0.5) * 2.0;

                    float d = _ProceduralDetailStrength;
                    drySoilCol *= (1.0 + (macroSigned * 0.40 + microDirt * 0.60) * d);
                    lushGrassCol *= (1.0 + (macroSigned * 0.45 + microGrass * 0.55) * d);
                    pathCol *= (1.0 + (macroSigned * 0.30 + microPath * 0.55) * d);
                }

                float wDry = (1.0 - grassWeight) * (1.0 - pathW);
                float wGrass = grassWeight * (1.0 - pathW);
                float wPath = pathW;

                float3 groundCol = lerp(drySoilCol, lushGrassCol, grassWeight);
                float3 albedo = lerp(groundCol, pathCol, pathW);

                // Subtle AO along grass/soil and path borders
                float borderMask = saturate(pathTransition * 0.75 + 4.0 * grassWeight * (1.0 - grassWeight) * 0.55);
                float edgeAO = 1.0 - borderMask * _EdgeAOStrength * (0.4 + 0.6 * (1.0 - hGrass));
                albedo *= saturate(edgeAO);

                // 6. Normal maps + Procedural micro-normal relief
                float3 nDry = SampleDualNormalTS(TEXTURE2D_ARGS(_DrySoilBumpMap, sampler_DrySoilBumpMap), posWS.xz, _DrySoilScale, _DrySoilBumpScale, macroPatch, float2(3.1, 7.7));
                float3 nGrass = SampleDualNormalTS(TEXTURE2D_ARGS(_LushGrassBumpMap, sampler_LushGrassBumpMap), posWS.xz, _LushGrassScale, _LushGrassBumpScale, macroPatch, float2(11.4, 2.3));
                float3 nPath = SampleDualNormalTS(TEXTURE2D_ARGS(_PathBumpMap, sampler_PathBumpMap), posWS.xz, _PathScale, _PathBumpScale, macroPatch, float2(5.9, 14.2));
                float3 normalTS = normalize(nDry * wDry + nGrass * wGrass + nPath * wPath);

                if (_ProceduralNormalStrength > 0.001)
                {
                    float ridgeMix = saturate(wPath * 0.55 + wDry * 0.35);
                    float layerRelief = wDry * 0.95 + wGrass * 0.85 + wPath * 0.75;
                    float3 procTS = PerturbNormalProcedural(posWS.xz, _ProceduralNormalScale, _ProceduralNormalStrength * layerRelief, ridgeMix);
                    normalTS = normalize(float3(normalTS.xy + procTS.xy, normalTS.z * procTS.z));
                }

                float3 upRef = abs(geomNormalWS.y) > 0.95 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
                float3 tangentWS = normalize(cross(upRef, geomNormalWS));
                float3 bitangentWS = cross(geomNormalWS, tangentWS);
                float3 normalWS = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + geomNormalWS * normalTS.z);

                // 7. Per-layer Smoothness + URP Main Light + Shadow + View Specular + Ambient
                float smoothness = _DrySoilSmoothness * wDry + _GrassSmoothness * wGrass + _PathSmoothness * wPath;

                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));

                float ndl = dot(normalWS, mainLight.direction);
                float wrappedDiffuse = saturate(ndl * (1.0 - _DiffuseWrap * 0.5) + _DiffuseWrap * 0.5);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litTerm = wrappedDiffuse * shadowAtten;

                float3 shadeColor = lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), litTerm);
                float3 directLight = albedo * mainLight.color * shadeColor;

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
