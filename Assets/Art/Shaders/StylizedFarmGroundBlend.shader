Shader "Custom/StylizedFarmGroundBlend"
{
    Properties
    {
        [Header(Farm World Space Mask)]
        _FarmMask ("Farm Mask (R:Path G:GrassEligibility B:GrowthOrder)", 2D) = "black" {}
        _BoundsMinXZ ("Farm Bounds Min XZ", Vector) = (-19.37, -13.95, 0, 0)
        _BoundsSizeXZ ("Farm Bounds Size XZ", Vector) = (41.80, 33.73, 0, 0)

        [Header(Story Lush Transition)]
        _LushProgress ("Lush Progress (0=Dry, 0.30=First Moss, 1=Lush)", Range(0.0, 1.0)) = 0.0
        _GrowthEdgeSoftness ("Growth Edge Softness", Range(0.03, 0.35)) = 0.13
        _MossLeadAmount ("Moss Transition Lead", Range(0.05, 0.45)) = 0.24

        [Header(Cozy Painterly Stylization)]
        _TextureStylizeBlur ("Texture Blur Mip Bias", Range(0.0, 2.5)) = 0.45
        _ToonDetailPosterize ("Soft Toon Posterize", Range(0.0, 1.0)) = 0.15
        _ToonPosterizeSteps ("Toon Tone Bands", Range(2.0, 8.0)) = 4.5
        _PaletteRemapStrength ("Cozy Palette Remap Strength", Range(0.0, 1.0)) = 0.25
        _NormalStrength ("Global Normal Strength", Range(0.0, 2.0)) = 0.62
        _StylizedLightingSoftness ("Stylized Light Softness", Range(0.0, 1.0)) = 0.45
        _ShadowTint ("Cozy Shadow Tint", Color) = (0.58, 0.57, 0.70, 1)
        _SpecularStrength ("Matte Sun Sheen", Range(0.0, 0.5)) = 0.08
        _PathAsTownStone ("Town Stone on Path/Plaza", Range(0.0, 1.0)) = 0.0

        [Header(Layer 1 Dry Cracked Soil)]
        _DrySoilTex ("Dry Soil Albedo", 2D) = "white" {}
        [Normal] _DrySoilBumpMap ("Dry Soil Normal", 2D) = "bump" {}
        _DrySoilRoughMap ("Dry Soil Roughness", 2D) = "white" {}
        _DrySoilColor ("Dry Soil Light Color (Day 1)", Color) = (0.56, 0.42, 0.30, 1)
        _DrySoilAccentColor ("Dry Soil Dark Color (Day 1)", Color) = (0.36, 0.25, 0.17, 1)
        _DrySoilScale ("Dry Soil World Scale", Range(0.02, 2.0)) = 0.32
        _DrySoilBumpScale ("Dry Soil Normal Strength", Range(0.0, 2.5)) = 1.00
        _DrySoilRoughness ("Dry Soil Roughness", Range(0.05, 1.0)) = 0.94

        [Header(Layer 2 Packed Dirt and Gravel Path)]
        _PathTex ("Path Albedo", 2D) = "white" {}
        [Normal] _PathBumpMap ("Path Normal", 2D) = "bump" {}
        _PathRoughMap ("Path Roughness", 2D) = "white" {}
        _PathColor ("Path Light Color", Color) = (0.80, 0.69, 0.52, 1)
        _PathGravelColor ("Path Dark Color", Color) = (0.56, 0.47, 0.35, 1)
        _PathScale ("Path World Scale", Range(0.02, 2.0)) = 0.36
        _PathBumpScale ("Path Normal Strength", Range(0.0, 2.5)) = 1.00
        _PathRoughness ("Path Roughness", Range(0.05, 1.0)) = 0.90
        _PathWarmthByProgress ("Path Warmth Lift by Progress", Range(0.0, 0.30)) = 0.10

        [Header(Layer 3 Moss and First Sprouts Transition)]
        _MossTex ("Moss Albedo", 2D) = "white" {}
        [Normal] _MossBumpMap ("Moss Normal", 2D) = "bump" {}
        _MossRoughMap ("Moss Roughness", 2D) = "white" {}
        _MossColor ("Moss Dark Color (Damp Olive)", Color) = (0.28, 0.37, 0.16, 1)
        _MossAccentColor ("Moss Light Color (Sprout)", Color) = (0.45, 0.54, 0.24, 1)
        _MossScale ("Moss World Scale", Range(0.02, 2.0)) = 0.34
        _MossBumpScale ("Moss Normal Strength", Range(0.0, 2.5)) = 1.00
        _MossRoughness ("Moss Roughness", Range(0.05, 1.0)) = 0.86

        [Header(Layer 4 Lush Layered Grass)]
        _LushGrassTex ("Lush Grass Albedo", 2D) = "white" {}
        [Normal] _LushGrassBumpMap ("Lush Grass Normal", 2D) = "bump" {}
        _LushGrassRoughMap ("Lush Grass Roughness", 2D) = "white" {}
        _LushGrassColor ("Lush Grass Dark Color", Color) = (0.24, 0.49, 0.17, 1)
        _LushGrassAccentColor ("Lush Grass Light Color", Color) = (0.43, 0.68, 0.25, 1)
        _LushGrassScale ("Lush Grass World Scale", Range(0.02, 2.0)) = 0.30
        _LushGrassBumpScale ("Lush Grass Normal Strength", Range(0.0, 2.5)) = 1.00
        _LushGrassRoughness ("Lush Grass Roughness", Range(0.05, 1.0)) = 0.88

        [Header(Layer 5 Stone and Shore Edges)]
        _StoneTex ("Stone Albedo", 2D) = "white" {}
        [Normal] _StoneBumpMap ("Stone Normal", 2D) = "bump" {}
        _StoneRoughMap ("Stone Roughness", 2D) = "white" {}
        _StoneColor ("Stone Light Color", Color) = (0.64, 0.61, 0.55, 1)
        _StoneDarkColor ("Stone Dark Color", Color) = (0.39, 0.37, 0.35, 1)
        _StoneScale ("Stone World Scale", Range(0.02, 2.0)) = 0.38
        _StoneBumpScale ("Stone Normal Strength", Range(0.0, 2.5)) = 1.10
        _StoneRoughness ("Stone Roughness", Range(0.05, 1.0)) = 0.78
        _StoneEdgeAmount ("Stone Shoreline/Slope Amount", Range(0.0, 1.0)) = 0.32

        [Header(Dual Scale Anti Tiling)]
        _FarTileRatio ("Far Tile Scale Ratio", Range(0.10, 0.65)) = 0.29
        _DualScaleBlend ("Dual Scale Blend", Range(0.0, 1.0)) = 0.44

        [Header(Height Blend Crevice AO and Macro Variation)]
        _MaskEdgeWarpStrength ("Mask UV Domain Warp Strength", Range(0.0, 0.08)) = 0.022
        _MaskEdgeWarpScale ("Mask UV Domain Warp Scale", Range(0.05, 2.0)) = 0.38
        _TownStoneTransitionX ("Town Stone World-X Ramp (Start,End,Noise,Enable)", Vector) = (19.2, 26.2, 2.0, 1.0)
        _TownStoneMaxBlend ("Town Stone Max Blend", Range(0.0, 1.0)) = 0.88
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.10, 4.0)) = 0.82
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0.0, 1.0)) = 0.48
        _HeightBlendContrast ("Height Blend Contrast", Range(0.0, 1.0)) = 0.26
        _PathEdgeAOStrength ("Path Edge Crevice AO", Range(0.0, 0.75)) = 0.34
        _CreviceAOStrength ("Micro Crevice AO", Range(0.0, 0.75)) = 0.38
        _MacroScale ("Macro Patch Scale (18-24m)", Range(0.015, 0.15)) = 0.052
        _MacroVariationStrength ("Macro Color Variation", Range(0.0, 0.75)) = 0.34
        _GrassWarmTint ("Grass Sunlit Warm Tint", Color) = (1.14, 1.12, 0.82, 1)
        _GrassCoolTint ("Grass Shaded Emerald Tint", Color) = (0.72, 0.88, 0.74, 1)
        _DirtOchreTint ("Dirt Warm Ochre Tint", Color) = (1.07, 0.91, 0.76, 1)

        [Header(Procedural PBR Micro Relief)]
        _ProceduralDetailStrength ("Procedural Grain Contrast", Range(0.0, 0.75)) = 0.34
        _ProceduralNormalStrength ("Procedural Normal Relief", Range(0.0, 2.0)) = 0.95
        _ProceduralNormalScale ("Procedural Normal Scale", Range(1.0, 10.0)) = 4.6
        _CrackStrength ("Dry Soil Crack Strength", Range(0.0, 1.0)) = 0.62
        _GravelStrength ("Path Gravel Strength", Range(0.0, 1.0)) = 0.58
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

            float  _LushProgress;
            float  _GrowthEdgeSoftness;
            float  _MossLeadAmount;

            float  _TextureStylizeBlur;
            float  _ToonDetailPosterize;
            float  _ToonPosterizeSteps;
            float  _PaletteRemapStrength;
            float  _NormalStrength;
            float  _StylizedLightingSoftness;
            float4 _ShadowTint;
            float  _SpecularStrength;
            float  _PathAsTownStone;

            float4 _DrySoilColor;
            float4 _DrySoilAccentColor;
            float  _DrySoilScale;
            float  _DrySoilBumpScale;
            float  _DrySoilRoughness;

            float4 _PathColor;
            float4 _PathGravelColor;
            float  _PathScale;
            float  _PathBumpScale;
            float  _PathRoughness;
            float  _PathWarmthByProgress;

            float4 _MossColor;
            float4 _MossAccentColor;
            float  _MossScale;
            float  _MossBumpScale;
            float  _MossRoughness;

            float4 _LushGrassColor;
            float4 _LushGrassAccentColor;
            float  _LushGrassScale;
            float  _LushGrassBumpScale;
            float  _LushGrassRoughness;

            float4 _StoneColor;
            float4 _StoneDarkColor;
            float  _StoneScale;
            float  _StoneBumpScale;
            float  _StoneRoughness;
            float  _StoneEdgeAmount;

            float  _FarTileRatio;
            float  _DualScaleBlend;

            float  _MaskEdgeWarpStrength;
            float  _MaskEdgeWarpScale;
            float4 _TownStoneTransitionX;
            float  _TownStoneMaxBlend;
            float  _EdgeNoiseScale;
            float  _EdgeNoiseStrength;
            float  _HeightBlendContrast;
            float  _PathEdgeAOStrength;
            float  _CreviceAOStrength;
            float  _MacroScale;
            float  _MacroVariationStrength;
            float4 _GrassWarmTint;
            float4 _GrassCoolTint;
            float4 _DirtOchreTint;

            float  _ProceduralDetailStrength;
            float  _ProceduralNormalStrength;
            float  _ProceduralNormalScale;
            float  _CrackStrength;
            float  _GravelStrength;
        CBUFFER_END
        ENDHLSL

        // =====================================================================
        // PASS 1: UNIVERSAL FORWARD (True URP PBR)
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // 2-sampler architecture (safe under DX11 16-sampler limit)
            TEXTURE2D(_FarmMask);        SAMPLER(sampler_FarmMask);
            TEXTURE2D(_DrySoilTex);      SAMPLER(sampler_DrySoilTex); // shared linear-repeat sampler

            TEXTURE2D(_DrySoilBumpMap);
            TEXTURE2D(_DrySoilRoughMap);

            TEXTURE2D(_PathTex);
            TEXTURE2D(_PathBumpMap);
            TEXTURE2D(_PathRoughMap);

            TEXTURE2D(_MossTex);
            TEXTURE2D(_MossBumpMap);
            TEXTURE2D(_MossRoughMap);

            TEXTURE2D(_LushGrassTex);
            TEXTURE2D(_LushGrassBumpMap);
            TEXTURE2D(_LushGrassRoughMap);

            TEXTURE2D(_StoneTex);
            TEXTURE2D(_StoneBumpMap);
            TEXTURE2D(_StoneRoughMap);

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

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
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
                    p = mul(rot, p) * 2.05 + float2(11.3, 23.7);
                    a *= 0.48;
                }
                return v;
            }

            // Cellular distance-to-edge for dry soil cracks and gravel cobbles
            float VoronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);

                float md1 = 8.0;
                float md2 = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1)
                        {
                            md2 = md1;
                            md1 = d;
                        }
                        else if (d < md2)
                        {
                            md2 = d;
                        }
                    }
                }
                return sqrt(md2) - sqrt(md1);
            }

            float2 RotateUV(float2 uv, float c, float s)
            {
                return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
            }

            float3 SampleDualAlbedo(TEXTURE2D_PARAM(tex, samp), float2 posXZ, float scale, float macroMask, float2 rotOffset)
            {
                float2 uvNear = posXZ * scale;
                float2 uvFar = RotateUV(posXZ * (scale * _FarTileRatio), 0.80, 0.60) + rotOffset;
                float3 nearCol = SAMPLE_TEXTURE2D_BIAS(tex, samp, uvNear, _TextureStylizeBlur).rgb;
                float3 farCol = SAMPLE_TEXTURE2D_BIAS(tex, samp, uvFar, _TextureStylizeBlur).rgb;
                float blendAmt = saturate(_DualScaleBlend * lerp(0.60, 1.10, macroMask));
                return lerp(nearCol, farCol, blendAmt);
            }

            float SampleDualRough(TEXTURE2D_PARAM(tex, samp), float2 posXZ, float scale, float scalarRough, float macroMask, float2 rotOffset)
            {
                float2 uvNear = posXZ * scale;
                float2 uvFar = RotateUV(posXZ * (scale * _FarTileRatio), 0.80, 0.60) + rotOffset;
                float rNear = SAMPLE_TEXTURE2D_BIAS(tex, samp, uvNear, _TextureStylizeBlur * 0.75).r;
                float rFar = SAMPLE_TEXTURE2D_BIAS(tex, samp, uvFar, _TextureStylizeBlur * 0.75).r;
                float blendAmt = saturate(_DualScaleBlend * lerp(0.60, 1.10, macroMask));
                return saturate(lerp(rNear, rFar, blendAmt) * scalarRough);
            }

            float3 SampleDualNormalTS(TEXTURE2D_PARAM(tex, samp), float2 posXZ, float scale, float bumpScale, float macroMask, float2 rotOffset)
            {
                float2 uvNear = posXZ * scale;
                float2 uvFar = RotateUV(posXZ * (scale * _FarTileRatio), 0.80, 0.60) + rotOffset;
                float effBump = bumpScale * _NormalStrength;
                float3 nNear = UnpackNormalScale(SAMPLE_TEXTURE2D_BIAS(tex, samp, uvNear, _TextureStylizeBlur * 0.75), effBump);
                float3 nFar = UnpackNormalScale(SAMPLE_TEXTURE2D_BIAS(tex, samp, uvFar, _TextureStylizeBlur * 0.75), effBump * 0.70);
                float blendAmt = saturate(_DualScaleBlend * lerp(0.55, 1.0, macroMask));
                return normalize(lerp(nNear, nFar, blendAmt));
            }

            float SoftPosterize(float v, float strength, float steps)
            {
                if (strength <= 0.001) return v;
                float s = max(2.0, steps);
                float scaled = saturate(v) * s;
                float band = floor(scaled);
                float f = frac(scaled);
                float smoothF = smoothstep(0.18, 0.82, f);
                return lerp(v, (band + smoothF) / s, strength);
            }

            float3 StylizeLayerColor(float3 rawTex, float3 darkCol, float3 lightCol)
            {
                float isUnassignedWhite = step(0.996, min(rawTex.r, min(rawTex.g, rawTex.b)));
                float luma = dot(rawTex, float3(0.299, 0.587, 0.114));
                float normTone = lerp(saturate((luma - 0.08) / 0.80), 0.58, isUnassignedWhite);
                float toonTone = SoftPosterize(normTone, _ToonDetailPosterize, _ToonPosterizeSteps);
                float3 paletteCol = lerp(darkCol, lightCol, toonTone);

                float toneRatio = (luma > 0.001) ? lerp(1.0, saturate(toonTone * 0.80 + 0.08) / luma, _ToonDetailPosterize * 0.65) : 1.0;
                float3 midPalette = lerp(darkCol, lightCol, 0.65);
                float midLuma = max(dot(midPalette, float3(0.299, 0.587, 0.114)), 0.05);
                float3 normalizedWarmTint = clamp(midPalette / midLuma, 0.72, 1.35);
                float3 photoNatural = lerp(rawTex * toneRatio * lerp(float3(1.0, 1.0, 1.0), normalizedWarmTint, 0.25), paletteCol, isUnassignedWhite);

                return lerp(photoNatural, paletteCol, _PaletteRemapStrength);
            }

            float LayerMicroHeight(float2 p, float wDry, float wPath, float wMoss, float wGrass, float wStone)
            {
                float freq = _ProceduralNormalScale;
                float h = 0.0;

                if (wDry > 0.01)
                {
                    float2 dryWarp = float2(SmoothNoise2D(p * 1.4), SmoothNoise2D(p * 1.4 + float2(9.1, 4.3))) - 0.5;
                    float crack = smoothstep(0.01, 0.11, VoronoiEdge(p * (freq * 0.48) + dryWarp * 0.75));
                    float grit = SmoothNoise2D(p * (freq * 2.2));
                    float clump = SmoothNoise2D(p * (freq * 0.85) + float2(4.2, 9.1));
                    h += wDry * (lerp(clump * 0.55 + grit * 0.45, (clump * 0.48 + grit * 0.32) * (0.62 + 0.38 * crack), _CrackStrength));
                }
                if (wPath > 0.01)
                {
                    float peb = 1.0 - smoothstep(0.03, 0.28, VoronoiEdge(p * (freq * 0.85) + float2(11.4, 3.7)));
                    float dust = SmoothNoise2D(p * (freq * 2.4) + float2(2.1, 14.3));
                    h += wPath * lerp(dust, (0.45 * peb + 0.55 * dust), _GravelStrength);
                }
                if (wMoss > 0.01)
                {
                    float tuft = SmoothNoise2D(p * (freq * 1.65) + float2(7.7, 5.2));
                    float fine = SmoothNoise2D(p * (freq * 3.2) + float2(19.1, 12.6));
                    h += wMoss * (tuft * 0.62 + fine * 0.38);
                }
                if (wGrass > 0.01)
                {
                    float blade = SmoothNoise2D(p * (freq * 2.65) + float2(13.3, 8.8));
                    float clump = SmoothNoise2D(p * (freq * 0.95) + float2(1.9, 17.4));
                    h += wGrass * (clump * 0.45 + blade * 0.55);
                }
                if (wStone > 0.01)
                {
                    float facet = smoothstep(0.04, 0.32, VoronoiEdge(p * (freq * 0.50) + float2(23.5, 6.4)));
                    float grain = SmoothNoise2D(p * (freq * 2.1) + float2(9.9, 2.7));
                    h += wStone * (facet * 0.72 + grain * 0.28);
                }
                return h;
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

                // 1. World-space Farm/Town mask with multi-scale FBM Domain Warp
                float2 safeSize = max(_BoundsSizeXZ.xy, float2(0.001, 0.001));
                float2 rawMaskUV = saturate((posWS.xz - _BoundsMinXZ.xy) / safeSize);
                float2 warpNoise = float2(
                    SoftFbm2D(posWS.xz * _MaskEdgeWarpScale + float2(3.7, 11.2)) - 0.5,
                    SoftFbm2D(posWS.xz * _MaskEdgeWarpScale + float2(29.4, 5.8)) - 0.5
                ) * 2.0;
                float uvEdgeFade = smoothstep(0.0, 0.04, min(min(rawMaskUV.x, 1.0 - rawMaskUV.x), min(rawMaskUV.y, 1.0 - rawMaskUV.y)));
                float2 maskUV = saturate(rawMaskUV + warpNoise * (_MaskEdgeWarpStrength * uvEdgeFade));
                float3 farmMask = SAMPLE_TEXTURE2D(_FarmMask, sampler_FarmMask, maskUV).rgb;
                float pathRaw = farmMask.r;
                float grassEligibility = farmMask.g;
                float growthOrder = farmMask.b;

                // Macro 18-24m variation
                float macroPatch = SoftFbm2D(posWS.xz * _MacroScale);
                float macroSigned = (macroPatch - 0.5) * 2.0;

                // Edge & detail noises
                float edgeNoiseA = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                float edgeNoiseB = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.43) + float2(19.4, 7.2)) - 0.5) * 2.0;
                float edgeNoiseC = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 0.85) + float2(37.2, 13.9)) - 0.5) * 2.0;
                float gritNoise = SmoothNoise2D(posWS.xz * 4.8 + float2(5.1, 13.7));
                float microNoise = SmoothNoise2D(posWS.xz * 8.6 + float2(21.3, 4.9));

                // 2. Dual-scale Albedo + Roughness sampling across 5 layers
                float3 rawDry   = SampleDualAlbedo(TEXTURE2D_ARGS(_DrySoilTex, sampler_DrySoilTex), posWS.xz, _DrySoilScale, macroPatch, float2(3.1, 7.7));
                float3 rawPath  = SampleDualAlbedo(TEXTURE2D_ARGS(_PathTex, sampler_DrySoilTex), posWS.xz, _PathScale, macroPatch, float2(5.9, 14.2));
                float3 rawMoss  = SampleDualAlbedo(TEXTURE2D_ARGS(_MossTex, sampler_DrySoilTex), posWS.xz, _MossScale, macroPatch, float2(14.7, 6.3));
                float3 rawGrass = SampleDualAlbedo(TEXTURE2D_ARGS(_LushGrassTex, sampler_DrySoilTex), posWS.xz, _LushGrassScale, macroPatch, float2(11.4, 2.3));
                float3 rawStone = SampleDualAlbedo(TEXTURE2D_ARGS(_StoneTex, sampler_DrySoilTex), posWS.xz, _StoneScale, macroPatch, float2(22.5, 9.8));

                float roughDry   = SampleDualRough(TEXTURE2D_ARGS(_DrySoilRoughMap, sampler_DrySoilTex), posWS.xz, _DrySoilScale, _DrySoilRoughness, macroPatch, float2(3.1, 7.7));
                float roughPath  = SampleDualRough(TEXTURE2D_ARGS(_PathRoughMap, sampler_DrySoilTex), posWS.xz, _PathScale, _PathRoughness, macroPatch, float2(5.9, 14.2));
                float roughMoss  = SampleDualRough(TEXTURE2D_ARGS(_MossRoughMap, sampler_DrySoilTex), posWS.xz, _MossScale, _MossRoughness, macroPatch, float2(14.7, 6.3));
                float roughGrass = SampleDualRough(TEXTURE2D_ARGS(_LushGrassRoughMap, sampler_DrySoilTex), posWS.xz, _LushGrassScale, _LushGrassRoughness, macroPatch, float2(11.4, 2.3));
                float roughStone = SampleDualRough(TEXTURE2D_ARGS(_StoneRoughMap, sampler_DrySoilTex), posWS.xz, _StoneScale, _StoneRoughness, macroPatch, float2(22.5, 9.8));

                // Procedural height signals per layer (drives crisp organic Height-Blend)
                float2 warp = float2(SoftFbm2D(posWS.xz * 1.9 + float2(3.4, 9.2)), SoftFbm2D(posWS.xz * 1.9 + float2(14.7, 2.1))) - 0.5;
                float crackEdge = VoronoiEdge(posWS.xz * 2.15 + warp * 0.85);
                float crackMask = 1.0 - smoothstep(0.008, 0.065, crackEdge);
                crackMask *= smoothstep(0.28, 0.72, SoftFbm2D(posWS.xz * 0.95 + float2(5.1, 1.3)));
                float gravelCell = VoronoiEdge(posWS.xz * 3.8 + float2(8.2, 4.1));
                float gravelSpeck = smoothstep(0.18, 0.42, gravelCell);

                float3 lumaVec = float3(0.299, 0.587, 0.114);
                float hDry   = dot(rawDry, lumaVec) * 0.35 + (1.0 - crackMask * _CrackStrength) * 0.45 + SoftFbm2D(posWS.xz * 1.8) * 0.20;
                float hPath  = dot(rawPath, lumaVec) * 0.35 + lerp(0.5, gravelSpeck, _GravelStrength) * 0.40 + gritNoise * 0.25;
                float hMoss  = dot(rawMoss, lumaVec) * 0.35 + SoftFbm2D(posWS.xz * 2.3 + float2(7.1, 15.9)) * 0.45 + microNoise * 0.20;
                float hGrass = dot(rawGrass, lumaVec) * 0.35 + SoftFbm2D(posWS.xz * 1.9 + float2(15.3, 4.4)) * 0.45 + microNoise * 0.20;
                float hStone = dot(rawStone, lumaVec) * 0.45 + SmoothNoise2D(posWS.xz * 1.2 + float2(27.1, 6.2)) * 0.55;

                // 3. Organic, high-contrast Dirt Path border breakup (no blurry airbrush fade)
                float pathW = pathRaw;
                if (_EdgeNoiseStrength > 0.001)
                {
                    float s = _EdgeNoiseStrength * 0.58;
                    pathW = saturate(pathW + (edgeNoiseA * 0.72 + (gritNoise - 0.5) * 0.55) * s * (4.0 * pathW * (1.0 - pathW)));
                    grassEligibility = saturate(grassEligibility + edgeNoiseB * (s * 0.65) * (4.0 * grassEligibility * (1.0 - grassEligibility)));
                }

                // Shared world-space organic ramp between DirtPath (Farm) and TownStone (Bridge/Town)
                float effPathAsStone = _PathAsTownStone;
                if (_TownStoneTransitionX.w > 0.5)
                {
                    float rampWarp = (SoftFbm2D(posWS.xz * 0.48 + float2(7.3, 19.1)) - 0.5) * 2.0 * _TownStoneTransitionX.z;
                    float stoneJointBias = (hStone - hPath) * 1.45;
                    float worldRamp = smoothstep(_TownStoneTransitionX.x, _TownStoneTransitionX.y, posWS.x + rampWarp + stoneJointBias);
                    effPathAsStone = worldRamp * _TownStoneMaxBlend;
                }

                float pathEdgeZone = saturate(4.0 * pathW * (1.0 - pathW));
                if (_HeightBlendContrast > 0.001 && pathEdgeZone > 0.01)
                {
                    float sharpen = lerp(1.0, 1.55, _HeightBlendContrast);
                    float effPathH = lerp(hPath, hStone, effPathAsStone);
                    float hBias = (effPathH - lerp(hDry, hGrass, saturate(_LushProgress))) * _HeightBlendContrast * 0.65;
                    pathW = smoothstep(0.10, 0.90, saturate((pathW - 0.5 + hBias) * sharpen + 0.5));
                }

                // 4. Two-stage organic greening: Moss/First Sprouts leads, Lush Grass follows
                //    - Day 1 (0.00): 100% Dry cracked soil
                //    - Day 2 Pre-Cinematic (0.04): tiny damp hints only
                //    - Day 2 Post-Cinematic (0.30): distinct patchy damp MossTransition + subtle sprout cores
                //    - Day 3 (0.68): expanding LushGrass meadows rimmed by moss
                //    - Day 4 (1.00): full vibrant LushGrass
                float progress = saturate(_LushProgress);
                float mossCoverage = 0.0;
                float lushCoverage = 0.0;
                if (progress > 0.002)
                {
                    float softness = max(_GrowthEdgeSoftness, 0.03);
                    float speckBreakup = (edgeNoiseC * 0.16 + (SoftFbm2D(posWS.xz * 2.15 + float2(3.7, 11.2)) - 0.5) * 0.24) * _EdgeNoiseStrength;
                    float perturbedOrder = clamp(growthOrder + speckBreakup - (hMoss - hDry) * (_HeightBlendContrast * 0.18), 0.02, 0.98);

                    // Stage A: MossTransition pushes ahead strongly around progress 0.15 - 0.45
                    float mossProgress = saturate(progress * 1.18 + 0.03);
                    float mossThreshold = lerp(-softness, 1.0 + softness, mossProgress);
                    mossCoverage = (1.0 - smoothstep(mossThreshold - softness, mossThreshold + softness, perturbedOrder)) * grassEligibility;

                    // Stage B: LushGrass trails behind moss by _MossLeadAmount
                    float grassProgress = saturate((progress - _MossLeadAmount) / max(0.05, 1.0 - _MossLeadAmount));
                    if (grassProgress > 0.001)
                    {
                        float grassSoft = softness * 1.10;
                        float grassOrder = clamp(perturbedOrder - (hGrass - hMoss) * (_HeightBlendContrast * 0.16), 0.02, 0.98);
                        float grassThreshold = lerp(-grassSoft, 1.0 + grassSoft, grassProgress);
                        lushCoverage = (1.0 - smoothstep(grassThreshold - grassSoft, grassThreshold + grassSoft, grassOrder)) * grassEligibility;
                    }
                }

                // 5. Stone along steep slopes & outer island shoreline edges (+ Town roads/plaza when _PathAsTownStone > 0)
                float slopeMask = smoothstep(0.08, 0.28, 1.0 - saturate(geomNormalWS.y));
                float borderDist = min(min(maskUV.x, 1.0 - maskUV.x), min(maskUV.y, 1.0 - maskUV.y));
                float shoreMask = (1.0 - smoothstep(0.01, 0.075, borderDist)) * (1.0 - grassEligibility * 0.7);
                float stoneEdgeW = saturate((slopeMask * 1.1 + shoreMask * 0.65) * _StoneEdgeAmount + (hStone - 0.5) * 0.22 * step(0.02, slopeMask + shoreMask));

                float pathStoneW = pathW * effPathAsStone;
                float pathDirtW = pathW * (1.0 - effPathAsStone);

                // Normalize 5 layer weights cleanly
                float greenArea = 1.0 - pathW;
                float wGrass = lushCoverage * greenArea;
                float wMoss  = saturate(mossCoverage - lushCoverage * 0.85) * greenArea;
                float wDry   = saturate(1.0 - mossCoverage) * greenArea;
                float wPath  = pathDirtW;
                float wStone = saturate(stoneEdgeW + pathStoneW);

                float nonStoneSum = max(wDry + wPath + wMoss + wGrass, 0.0001);
                float invNonStone = (1.0 - wStone) / nonStoneSum;
                wDry *= invNonStone;
                wPath *= invNonStone;
                wMoss *= invNonStone;
                wGrass *= invNonStone;

                // Soft balanced height-blend so soil grains infiltrate stone joints naturally
                if (_HeightBlendContrast > 0.001)
                {
                    float depth = lerp(0.50, 0.16, _HeightBlendContrast);
                    float hwDry   = (wDry   > 0.001) ? (wDry   + hDry   * 0.26) : -1.0;
                    float hwPath  = (wPath  > 0.001) ? (wPath  + hPath  * 0.28) : -1.0;
                    float hwMoss  = (wMoss  > 0.001) ? (wMoss  + hMoss  * 0.27) : -1.0;
                    float hwGrass = (wGrass > 0.001) ? (wGrass + hGrass * 0.26) : -1.0;
                    float hwStone = (wStone > 0.001) ? (wStone + hStone * 0.30) : -1.0;

                    float maxH = max(max(max(hwDry, hwPath), max(hwMoss, hwGrass)), hwStone) - depth;
                    wDry   = max(hwDry   - maxH, 0.0);
                    wPath  = max(hwPath  - maxH, 0.0);
                    wMoss  = max(hwMoss  - maxH, 0.0);
                    wGrass = max(hwGrass - maxH, 0.0);
                    wStone = max(hwStone - maxH, 0.0);

                    float wSum = max(wDry + wPath + wMoss + wGrass + wStone, 0.0001);
                    float invW = 1.0 / wSum;
                    wDry *= invW; wPath *= invW; wMoss *= invW; wGrass *= invW; wStone *= invW;
                }

                // 6. Cozy Painterly Palette-Remapped Albedos
                float d = _ProceduralDetailStrength;

                // Dry Soil: remap photo luminance between DarkColor (_DrySoilAccentColor) and LightColor (_DrySoilColor)
                float3 dryCol = StylizeLayerColor(rawDry, _DrySoilAccentColor.rgb, _DrySoilColor.rgb);
                dryCol = lerp(dryCol, _DrySoilAccentColor.rgb, saturate(crackMask * _CrackStrength * 0.55));
                dryCol *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * (0.35 + 0.65 * macroPatch));
                dryCol *= (1.0 + ((gritNoise - 0.5) * 0.45 + macroSigned * 0.30) * d);

                // Packed Dirt / Gravel Path
                float3 pathCol = StylizeLayerColor(rawPath, _PathGravelColor.rgb, _PathColor.rgb);
                pathCol *= (1.0 + progress * _PathWarmthByProgress * float3(1.0, 0.85, 0.52));
                pathCol = lerp(pathCol, _PathGravelColor.rgb, saturate(gravelSpeck * _GravelStrength * 0.30));
                pathCol *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * 0.35);
                pathCol *= (1.0 + (gritNoise - 0.5) * 0.35 * d);

                // Moss / First Sprouts Transition
                float3 mossCol = StylizeLayerColor(rawMoss, _MossColor.rgb, _MossAccentColor.rgb);
                float mossMottle = SoftFbm2D(posWS.xz * 2.2 + float2(13.1, 4.7));
                mossCol = lerp(mossCol * 0.92, mossCol * 1.08, smoothstep(0.32, 0.76, mossMottle));
                mossCol *= (1.0 + (microNoise - 0.5) * 0.32 * d);

                // Lush Layered Grass
                float3 grassCol = StylizeLayerColor(rawGrass, _LushGrassColor.rgb, _LushGrassAccentColor.rgb);
                float3 grassMacroTint = lerp(_GrassCoolTint.rgb, _GrassWarmTint.rgb, smoothstep(0.22, 0.78, macroPatch));
                grassCol *= lerp(float3(1.0, 1.0, 1.0), grassMacroTint, _MacroVariationStrength);
                grassCol *= (1.0 + ((microNoise - 0.5) * 0.32 + macroSigned * 0.36) * d);

                // Stone / Shore Rock
                float3 stoneCol = StylizeLayerColor(rawStone, _StoneDarkColor.rgb, _StoneColor.rgb);
                float stoneSpeck = SmoothNoise2D(posWS.xz * 2.6 + float2(17.4, 21.8));
                stoneCol *= (0.93 + 0.14 * stoneSpeck);

                float3 albedo = dryCol * wDry + pathCol * wPath + mossCol * wMoss + grassCol * wGrass + stoneCol * wStone;

                // Crevice & moist path-edge AO
                float crackAO = 1.0 - crackMask * _CrackStrength * wDry * _CreviceAOStrength * 1.15;
                float mossRimAO = 1.0 - saturate(4.0 * wMoss * (1.0 - wMoss)) * 0.14;
                float pathRimAO = 1.0 - pathEdgeZone * _PathEdgeAOStrength;
                float microAO = lerp(1.0, saturate(0.72 + 0.38 * (wDry * hDry + wPath * hPath + wMoss * hMoss + wGrass * hGrass + wStone * hStone)), _CreviceAOStrength);
                float occlusion = saturate(crackAO * mossRimAO * pathRimAO * microAO);
                albedo *= lerp(1.0, occlusion, 0.58);

                // 7. Dual-scale Normal Maps + strong procedural micro-normal relief
                float3 nDry   = SampleDualNormalTS(TEXTURE2D_ARGS(_DrySoilBumpMap, sampler_DrySoilTex), posWS.xz, _DrySoilScale, _DrySoilBumpScale, macroPatch, float2(3.1, 7.7));
                float3 nPath  = SampleDualNormalTS(TEXTURE2D_ARGS(_PathBumpMap, sampler_DrySoilTex), posWS.xz, _PathScale, _PathBumpScale, macroPatch, float2(5.9, 14.2));
                float3 nMoss  = SampleDualNormalTS(TEXTURE2D_ARGS(_MossBumpMap, sampler_DrySoilTex), posWS.xz, _MossScale, _MossBumpScale, macroPatch, float2(14.7, 6.3));
                float3 nGrass = SampleDualNormalTS(TEXTURE2D_ARGS(_LushGrassBumpMap, sampler_DrySoilTex), posWS.xz, _LushGrassScale, _LushGrassBumpScale, macroPatch, float2(11.4, 2.3));
                float3 nStone = SampleDualNormalTS(TEXTURE2D_ARGS(_StoneBumpMap, sampler_DrySoilTex), posWS.xz, _StoneScale, _StoneBumpScale, macroPatch, float2(22.5, 9.8));
                float3 normalTS = normalize(nDry * wDry + nPath * wPath + nMoss * wMoss + nGrass * wGrass + nStone * wStone);

                if (_ProceduralNormalStrength > 0.001)
                {
                    float eps = 0.065;
                    float hC = LayerMicroHeight(posWS.xz, wDry, wPath, wMoss, wGrass, wStone);
                    float hX = LayerMicroHeight(posWS.xz + float2(eps, 0.0), wDry, wPath, wMoss, wGrass, wStone);
                    float hZ = LayerMicroHeight(posWS.xz + float2(0.0, eps), wDry, wPath, wMoss, wGrass, wStone);
                    float3 procTS = normalize(float3((hC - hX) * _ProceduralNormalStrength * 2.2, (hC - hZ) * _ProceduralNormalStrength * 2.2, 1.0));
                    normalTS = normalize(float3(normalTS.xy + procTS.xy, normalTS.z * procTS.z));
                }

                float3 upRef = abs(geomNormalWS.y) > 0.95 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
                float3 tangentWS = normalize(cross(upRef, geomNormalWS));
                float3 bitangentWS = cross(geomNormalWS, tangentWS);
                float3 normalWS = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + geomNormalWS * normalTS.z);

                // 8. Matte Roughness -> Clamped Low-Glint Smoothness
                float roughness = roughDry * wDry + roughPath * wPath + roughMoss * wMoss + roughGrass * wGrass + roughStone * wStone;
                roughness = saturate(roughness - pathEdgeZone * 0.04 - wMoss * 0.02);
                float smoothness = saturate(1.0 - roughness) * 0.45;

                // 9. Soft Stylized Cozy Lighting (soft wrapped sun + colored shadows + matte sheen)
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);

                float ndl = dot(normalWS, mainLight.direction);
                float wrap = _StylizedLightingSoftness * 0.55;
                float softNdl = saturate((ndl + wrap) / (1.0 + wrap));
                softNdl = lerp(softNdl, smoothstep(0.05, 0.85, softNdl), _StylizedLightingSoftness * 0.45);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litTerm = softNdl * shadowAtten;

                float3 lightShade = lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), litTerm);
                float3 directLight = albedo * mainLight.color * lightShade;

                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                float ndh = saturate(dot(normalWS, halfVec));
                float specPow = lerp(8.0, 32.0, smoothness);
                float specTerm = pow(ndh, specPow) * smoothness * _SpecularStrength * shadowAtten * saturate(ndl + 0.1);
                float3 specular = mainLight.color * specTerm;

                float3 ambient = SampleSH(normalWS) * albedo * occlusion * 0.62;
                float3 finalRgb = directLight + specular + ambient;

                #ifdef _ADDITIONAL_LIGHTS
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, posWS);
                    float addNdl = saturate((dot(normalWS, addLight.direction) + wrap) / (1.0 + wrap));
                    float addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    finalRgb += albedo * addLight.color * (addNdl * addAtten * 0.85);
                LIGHT_LOOP_END
                #endif

                float fogCoord = InitializeInputDataFog(float4(posWS, 1.0), input.fogFactor);
                finalRgb = MixFog(finalRgb, fogCoord);
                return half4(finalRgb, 1.0);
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
