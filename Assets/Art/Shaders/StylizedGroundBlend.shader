Shader "Custom/StylizedGroundBlend"
{
    Properties
    {
        [Header(World Space Splatmap)]
        _SplatMap ("Splat Map (R:Dirt G:Stone B:Sand Base:Grass)", 2D) = "black" {}
        _MapOriginXZ ("Map Origin XZ (World Min)", Vector) = (-50, -50, 0, 0)
        _MapSizeXZ ("Map Size XZ (World Span)", Vector) = (120, 120, 0, 0)

        [Header(Story Lush Transition)]
        _LushProgress ("Lush Progress (0=Dry, 0.30=First Moss, 1=Lush)", Range(0.0, 1.0)) = 1.0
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

        [Header(Layer 0 Dry Cracked Soil)]
        _DrySoilTex ("Dry Soil Albedo", 2D) = "white" {}
        [Normal] _DrySoilBumpMap ("Dry Soil Normal", 2D) = "bump" {}
        _DrySoilRoughMap ("Dry Soil Roughness", 2D) = "white" {}
        _DrySoilColor ("Dry Soil Light Color", Color) = (0.56, 0.42, 0.30, 1)
        _DrySoilAccentColor ("Dry Soil Dark Color", Color) = (0.36, 0.25, 0.17, 1)
        _DrySoilScale ("Dry Soil World Scale", Range(0.02, 2.0)) = 0.32
        _DrySoilBumpScale ("Dry Soil Normal Strength", Range(0.0, 2.5)) = 1.00
        _DrySoilRoughness ("Dry Soil Roughness", Range(0.05, 1.0)) = 0.94

        [Header(Layer 0B Moss and First Sprouts)]
        _MossTex ("Moss Albedo", 2D) = "white" {}
        [Normal] _MossBumpMap ("Moss Normal", 2D) = "bump" {}
        _MossRoughMap ("Moss Roughness", 2D) = "white" {}
        _MossColor ("Moss Dark Color (Damp Olive)", Color) = (0.28, 0.37, 0.16, 1)
        _MossAccentColor ("Moss Light Color (Sprout)", Color) = (0.45, 0.54, 0.24, 1)
        _MossScale ("Moss World Scale", Range(0.02, 2.0)) = 0.34
        _MossBumpScale ("Moss Normal Strength", Range(0.0, 2.5)) = 1.00
        _MossRoughness ("Moss Roughness", Range(0.05, 1.0)) = 0.86

        [Header(Layer 1 Base Grass)]
        _Layer1Tex ("Layer 1 Texture (Grass)", 2D) = "white" {}
        [Normal] _Layer1BumpMap ("Layer 1 Normal (Grass)", 2D) = "bump" {}
        _Layer1RoughMap ("Layer 1 Roughness (Grass)", 2D) = "white" {}
        _Layer1BumpScale ("Layer 1 Normal Strength", Range(0.0, 2.5)) = 1.00
        _Layer1Color ("Layer 1 Light Color (Grass)", Color) = (0.43, 0.68, 0.25, 1)
        _Layer1DarkColor ("Layer 1 Dark Color (Grass)", Color) = (0.24, 0.49, 0.17, 1)
        _Layer1Scale ("Layer 1 World Scale", Range(0.02, 2.0)) = 0.30
        _Layer1Roughness ("Layer 1 Roughness (Grass)", Range(0.05, 1.0)) = 0.88

        [Header(Layer 2 R Dirt Path)]
        _Layer2Tex ("Layer 2 Texture (Dirt)", 2D) = "white" {}
        [Normal] _Layer2BumpMap ("Layer 2 Normal (Dirt)", 2D) = "bump" {}
        _Layer2RoughMap ("Layer 2 Roughness (Dirt)", 2D) = "white" {}
        _Layer2BumpScale ("Layer 2 Normal Strength", Range(0.0, 2.5)) = 1.00
        _Layer2Color ("Layer 2 Light Color (Dirt)", Color) = (0.80, 0.69, 0.52, 1)
        _Layer2DarkColor ("Layer 2 Dark Color (Dirt)", Color) = (0.56, 0.47, 0.35, 1)
        _Layer2Scale ("Layer 2 World Scale", Range(0.02, 2.0)) = 0.36
        _Layer2Roughness ("Layer 2 Roughness (Dirt)", Range(0.05, 1.0)) = 0.90

        [Header(Layer 3 G Stone Town)]
        _Layer3Tex ("Layer 3 Texture (Stone)", 2D) = "white" {}
        [Normal] _Layer3BumpMap ("Layer 3 Normal (Stone)", 2D) = "bump" {}
        _Layer3RoughMap ("Layer 3 Roughness (Stone)", 2D) = "white" {}
        _Layer3BumpScale ("Layer 3 Normal Strength", Range(0.0, 2.5)) = 1.10
        _Layer3Color ("Layer 3 Light Color (Stone)", Color) = (0.68, 0.65, 0.58, 1)
        _Layer3DarkColor ("Layer 3 Dark Color (Stone)", Color) = (0.42, 0.40, 0.38, 1)
        _Layer3Scale ("Layer 3 World Scale", Range(0.02, 2.0)) = 0.38
        _Layer3Roughness ("Layer 3 Roughness (Stone)", Range(0.05, 1.0)) = 0.78

        [Header(Layer 4 B Beach Sand)]
        _Layer4Tex ("Layer 4 Texture (Sand)", 2D) = "white" {}
        [Normal] _Layer4BumpMap ("Layer 4 Normal (Sand)", 2D) = "bump" {}
        _Layer4RoughMap ("Layer 4 Roughness (Sand)", 2D) = "white" {}
        _Layer4BumpScale ("Layer 4 Normal Strength", Range(0.0, 2.5)) = 0.95
        _Layer4Color ("Layer 4 Light Color (Sand)", Color) = (0.91, 0.82, 0.64, 1)
        _Layer4DarkColor ("Layer 4 Dark Color (Sand)", Color) = (0.68, 0.59, 0.44, 1)
        _Layer4Scale ("Layer 4 World Scale", Range(0.02, 2.0)) = 0.34
        _Layer4Roughness ("Layer 4 Roughness (Sand)", Range(0.05, 1.0)) = 0.86

        [Header(Dual Scale Anti Tiling)]
        _FarTileRatio ("Far Tile Scale Ratio", Range(0.10, 0.65)) = 0.29
        _DualScaleBlend ("Dual Scale Blend", Range(0.0, 1.0)) = 0.44

        [Header(Height Blend Crevice AO and Macro Variation)]
        _MaskEdgeWarpStrength ("Mask UV Domain Warp Strength", Range(0.0, 0.08)) = 0.022
        _MaskEdgeWarpScale ("Mask UV Domain Warp Scale", Range(0.05, 2.0)) = 0.38
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.10, 4.0)) = 0.80
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0.0, 1.0)) = 0.48
        _HeightBlendContrast ("Height Blend Contrast", Range(0.0, 1.0)) = 0.26
        _EdgeAOStrength ("Transition Edge Crevice AO", Range(0.0, 0.75)) = 0.34
        _CreviceAOStrength ("Micro Crevice AO", Range(0.0, 0.75)) = 0.36
        _MacroScale ("Macro Patch Scale (18-24m)", Range(0.015, 0.15)) = 0.052
        _MacroVariationStrength ("Macro Color Variation", Range(0.0, 0.75)) = 0.32
        _GrassWarmTint ("Grass Sunlit Warm Tint", Color) = (1.14, 1.12, 0.82, 1)
        _GrassCoolTint ("Grass Shaded Emerald Tint", Color) = (0.72, 0.88, 0.74, 1)
        _DirtOchreTint ("Dirt Warm Ochre Tint", Color) = (1.07, 0.91, 0.76, 1)

        [Header(Procedural PBR Micro Relief)]
        _ProceduralDetailStrength ("Procedural Grain Contrast", Range(0.0, 0.75)) = 0.32
        _ProceduralNormalStrength ("Procedural Normal Relief", Range(0.0, 2.0)) = 0.95
        _ProceduralNormalScale ("Procedural Normal Scale", Range(1.0, 10.0)) = 4.5
        _CrackStrength ("Dry Soil Crack Strength", Range(0.0, 1.0)) = 0.60
        _GravelStrength ("Path Gravel Strength", Range(0.0, 1.0)) = 0.56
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

            float  _LushProgress;
            float  _MossLeadAmount;

            float  _TextureStylizeBlur;
            float  _ToonDetailPosterize;
            float  _ToonPosterizeSteps;
            float  _PaletteRemapStrength;
            float  _NormalStrength;
            float  _StylizedLightingSoftness;
            float4 _ShadowTint;
            float  _SpecularStrength;

            float4 _DrySoilColor;
            float4 _DrySoilAccentColor;
            float  _DrySoilScale;
            float  _DrySoilBumpScale;
            float  _DrySoilRoughness;

            float4 _MossColor;
            float4 _MossAccentColor;
            float  _MossScale;
            float  _MossBumpScale;
            float  _MossRoughness;

            float4 _Layer1Color;
            float4 _Layer1DarkColor;
            float  _Layer1Scale;
            float  _Layer1BumpScale;
            float  _Layer1Roughness;

            float4 _Layer2Color;
            float4 _Layer2DarkColor;
            float  _Layer2Scale;
            float  _Layer2BumpScale;
            float  _Layer2Roughness;

            float4 _Layer3Color;
            float4 _Layer3DarkColor;
            float  _Layer3Scale;
            float  _Layer3BumpScale;
            float  _Layer3Roughness;

            float4 _Layer4Color;
            float4 _Layer4DarkColor;
            float  _Layer4Scale;
            float  _Layer4BumpScale;
            float  _Layer4Roughness;

            float  _FarTileRatio;
            float  _DualScaleBlend;

            float  _MaskEdgeWarpStrength;
            float  _MaskEdgeWarpScale;
            float  _EdgeNoiseScale;
            float  _EdgeNoiseStrength;
            float  _HeightBlendContrast;
            float  _EdgeAOStrength;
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
            TEXTURE2D(_SplatMap);       SAMPLER(sampler_SplatMap);
            TEXTURE2D(_Layer1Tex);      SAMPLER(sampler_Layer1Tex); // shared linear-repeat sampler

            TEXTURE2D(_Layer1BumpMap);
            TEXTURE2D(_Layer1RoughMap);

            TEXTURE2D(_Layer2Tex);
            TEXTURE2D(_Layer2BumpMap);
            TEXTURE2D(_Layer2RoughMap);

            TEXTURE2D(_Layer3Tex);
            TEXTURE2D(_Layer3BumpMap);
            TEXTURE2D(_Layer3RoughMap);

            TEXTURE2D(_Layer4Tex);
            TEXTURE2D(_Layer4BumpMap);
            TEXTURE2D(_Layer4RoughMap);

            TEXTURE2D(_DrySoilTex);
            TEXTURE2D(_DrySoilBumpMap);
            TEXTURE2D(_DrySoilRoughMap);

            TEXTURE2D(_MossTex);
            TEXTURE2D(_MossBumpMap);
            TEXTURE2D(_MossRoughMap);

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
                        if (d < md1) { md2 = md1; md1 = d; }
                        else if (d < md2) { md2 = d; }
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

            float LayerMicroHeight(float2 p, float wDry, float wMoss, float wGrass, float wDirt, float wStone, float wSand)
            {
                float freq = _ProceduralNormalScale;
                float h = 0.0;

                if (wDry > 0.01)
                {
                    float2 dryWarp = float2(SmoothNoise2D(p * 1.4), SmoothNoise2D(p * 1.4 + float2(9.1, 4.3))) - 0.5;
                    float crack = smoothstep(0.01, 0.11, VoronoiEdge(p * (freq * 0.48) + dryWarp * 0.75));
                    float grit = SmoothNoise2D(p * (freq * 2.2));
                    h += wDry * lerp(grit, grit * (0.62 + 0.38 * crack), _CrackStrength);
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
                if (wDirt > 0.01)
                {
                    float peb = 1.0 - smoothstep(0.03, 0.28, VoronoiEdge(p * (freq * 0.85) + float2(11.4, 3.7)));
                    float dust = SmoothNoise2D(p * (freq * 2.4) + float2(2.1, 14.3));
                    h += wDirt * lerp(dust, (0.45 * peb + 0.55 * dust), _GravelStrength);
                }
                if (wStone > 0.01)
                {
                    float facet = smoothstep(0.04, 0.32, VoronoiEdge(p * (freq * 0.50) + float2(23.5, 6.4)));
                    float grain = SmoothNoise2D(p * (freq * 2.1) + float2(9.9, 2.7));
                    h += wStone * (facet * 0.72 + grain * 0.28);
                }
                if (wSand > 0.01)
                {
                    float ripple = 0.5 + 0.5 * sin(p.x * (freq * 0.65) + p.y * (freq * 0.40) + SmoothNoise2D(p * 0.8) * 3.0);
                    h += wSand * (ripple * 0.6 + SmoothNoise2D(p * (freq * 2.2)) * 0.4);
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

                // 1. World-space Splatmap UV (R=Dirt, G=Stone, B=Sand, Base=Grass) with multi-scale FBM Domain Warp
                float2 safeSize = max(_MapSizeXZ.xy, float2(0.001, 0.001));
                float2 rawSplatUV = saturate((posWS.xz - _MapOriginXZ.xy) / safeSize);
                float2 warpNoise = float2(
                    SoftFbm2D(posWS.xz * _MaskEdgeWarpScale + float2(3.7, 11.2)) - 0.5,
                    SoftFbm2D(posWS.xz * _MaskEdgeWarpScale + float2(29.4, 5.8)) - 0.5
                ) * 2.0;
                float uvEdgeFade = smoothstep(0.0, 0.04, min(min(rawSplatUV.x, 1.0 - rawSplatUV.x), min(rawSplatUV.y, 1.0 - rawSplatUV.y)));
                float2 splatUV = saturate(rawSplatUV + warpNoise * (_MaskEdgeWarpStrength * uvEdgeFade));

                float3 splatRGB = SAMPLE_TEXTURE2D(_SplatMap, sampler_SplatMap, splatUV).rgb;
                float sumRGB = splatRGB.r + splatRGB.g + splatRGB.b;
                if (sumRGB > 1.0)
                {
                    splatRGB /= sumRGB;
                    sumRGB = 1.0;
                }

                float wBase  = max(0.0, 1.0 - sumRGB);
                float wDirt  = splatRGB.r;
                float wStone = splatRGB.g;
                float wSand  = splatRGB.b;

                float macroPatch = SoftFbm2D(posWS.xz * _MacroScale);
                float macroSigned = (macroPatch - 0.5) * 2.0;
                float gritNoise = SmoothNoise2D(posWS.xz * 4.8 + float2(5.1, 13.7));
                float microNoise = SmoothNoise2D(posWS.xz * 8.6 + float2(21.3, 4.9));

                // 2. Dual-scale Albedo + Roughness sampling
                float3 rawGrass = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer1Tex, sampler_Layer1Tex), posWS.xz, _Layer1Scale, macroPatch, float2(3.1, 7.7));
                float3 rawDirt  = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer2Tex, sampler_Layer1Tex), posWS.xz, _Layer2Scale, macroPatch, float2(11.4, 2.3));
                float3 rawStone = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer3Tex, sampler_Layer1Tex), posWS.xz, _Layer3Scale, macroPatch, float2(5.9, 14.2));
                float3 rawSand  = SampleDualAlbedo(TEXTURE2D_ARGS(_Layer4Tex, sampler_Layer1Tex), posWS.xz, _Layer4Scale, macroPatch, float2(17.2, 9.6));
                float3 rawDry   = SampleDualAlbedo(TEXTURE2D_ARGS(_DrySoilTex, sampler_Layer1Tex), posWS.xz, _DrySoilScale, macroPatch, float2(2.4, 15.1));
                float3 rawMoss  = SampleDualAlbedo(TEXTURE2D_ARGS(_MossTex, sampler_Layer1Tex), posWS.xz, _MossScale, macroPatch, float2(14.7, 6.3));

                float roughGrass = SampleDualRough(TEXTURE2D_ARGS(_Layer1RoughMap, sampler_Layer1Tex), posWS.xz, _Layer1Scale, _Layer1Roughness, macroPatch, float2(3.1, 7.7));
                float roughDirt  = SampleDualRough(TEXTURE2D_ARGS(_Layer2RoughMap, sampler_Layer1Tex), posWS.xz, _Layer2Scale, _Layer2Roughness, macroPatch, float2(11.4, 2.3));
                float roughStone = SampleDualRough(TEXTURE2D_ARGS(_Layer3RoughMap, sampler_Layer1Tex), posWS.xz, _Layer3Scale, _Layer3Roughness, macroPatch, float2(5.9, 14.2));
                float roughSand  = SampleDualRough(TEXTURE2D_ARGS(_Layer4RoughMap, sampler_Layer1Tex), posWS.xz, _Layer4Scale, _Layer4Roughness, macroPatch, float2(17.2, 9.6));
                float roughDry   = SampleDualRough(TEXTURE2D_ARGS(_DrySoilRoughMap, sampler_Layer1Tex), posWS.xz, _DrySoilScale, _DrySoilRoughness, macroPatch, float2(2.4, 15.1));
                float roughMoss  = SampleDualRough(TEXTURE2D_ARGS(_MossRoughMap, sampler_Layer1Tex), posWS.xz, _MossScale, _MossRoughness, macroPatch, float2(14.7, 6.3));

                // 3. Organic edge noise
                float edgeN1 = (SoftFbm2D(posWS.xz * _EdgeNoiseScale) - 0.5) * 2.0;
                float edgeN2 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.43) + float2(19.4, 7.2)) - 0.5) * 2.0;
                float edgeN3 = (SoftFbm2D(posWS.xz * (_EdgeNoiseScale * 1.13) + float2(41.1, 29.8)) - 0.5) * 2.0;

                float transMask = saturate(4.0 * (wBase * (1.0 - wBase) + wDirt * (1.0 - wDirt) + wStone * (1.0 - wStone) + wSand * (1.0 - wSand)) * 0.48);

                if (_EdgeNoiseStrength > 0.001)
                {
                    float s = _EdgeNoiseStrength * 0.54;
                    wDirt  = saturate(wDirt  + (edgeN1 * 0.72 + (gritNoise - 0.5) * 0.55) * s * (4.0 * wDirt  * (1.0 - wDirt)));
                    wStone = saturate(wStone + edgeN2 * s * (4.0 * wStone * (1.0 - wStone)));
                    wSand  = saturate(wSand  + edgeN3 * s * (4.0 * wSand  * (1.0 - wSand)));
                    wBase  = saturate(1.0 - (wDirt + wStone + wSand));
                }

                // Split base meadow into DrySoil / MossTransition / LushGrass via _LushProgress
                float progress = saturate(_LushProgress);
                float growthNoise = clamp(SoftFbm2D(posWS.xz * 0.22 + float2(4.1, 8.7)) + (gritNoise - 0.5) * 0.18, 0.02, 0.98);
                float mossCoverage = (progress > 0.002)
                    ? (1.0 - smoothstep(lerp(-0.14, 1.14, saturate(progress * 1.18 + 0.03)) - 0.14, lerp(-0.14, 1.14, saturate(progress * 1.18 + 0.03)) + 0.14, growthNoise))
                    : 0.0;
                float gProg = saturate((progress - _MossLeadAmount) / max(0.05, 1.0 - _MossLeadAmount));
                float lushCoverage = (gProg > 0.001)
                    ? (1.0 - smoothstep(lerp(-0.14, 1.14, gProg) - 0.14, lerp(-0.14, 1.14, gProg) + 0.14, growthNoise))
                    : 0.0;

                float wGrass = wBase * lushCoverage;
                float wMoss  = wBase * saturate(mossCoverage - lushCoverage * 0.85);
                float wDry   = wBase * saturate(1.0 - mossCoverage);

                // Procedural heights for crisp Height-Blend
                float2 warp = float2(SoftFbm2D(posWS.xz * 1.9 + float2(3.4, 9.2)), SoftFbm2D(posWS.xz * 1.9 + float2(14.7, 2.1))) - 0.5;
                float crackMask = 1.0 - smoothstep(0.008, 0.065, VoronoiEdge(posWS.xz * 2.15 + warp * 0.85));
                crackMask *= smoothstep(0.28, 0.72, SoftFbm2D(posWS.xz * 0.95 + float2(5.1, 1.3)));
                float gravelSpeck = smoothstep(0.18, 0.42, VoronoiEdge(posWS.xz * 3.8 + float2(8.2, 4.1)));
                float3 lumaVec = float3(0.299, 0.587, 0.114);

                float hDry   = dot(rawDry, lumaVec) * 0.35 + (1.0 - crackMask * _CrackStrength) * 0.45 + SoftFbm2D(posWS.xz * 1.8) * 0.20;
                float hMoss  = dot(rawMoss, lumaVec) * 0.35 + SoftFbm2D(posWS.xz * 2.3 + float2(7.1, 15.9)) * 0.45 + microNoise * 0.20;
                float hGrass = dot(rawGrass, lumaVec) * 0.35 + SoftFbm2D(posWS.xz * 1.9 + float2(15.3, 4.4)) * 0.45 + microNoise * 0.20;
                float hDirt  = dot(rawDirt, lumaVec) * 0.35 + lerp(0.5, gravelSpeck, _GravelStrength) * 0.40 + gritNoise * 0.25;
                float hStone = dot(rawStone, lumaVec) * 0.45 + SmoothNoise2D(posWS.xz * 1.2 + float2(27.1, 6.2)) * 0.55;
                float hSand  = dot(rawSand, lumaVec) * 0.40 + SmoothNoise2D(posWS.xz * 0.9 + float2(22.4, 3.5)) * 0.60;

                if (_HeightBlendContrast > 0.001)
                {
                    float depth = lerp(0.50, 0.16, _HeightBlendContrast);
                    float hwDry   = (wDry   > 0.001) ? (wDry   + hDry   * 0.26) : -1.0;
                    float hwMoss  = (wMoss  > 0.001) ? (wMoss  + hMoss  * 0.27) : -1.0;
                    float hwGrass = (wGrass > 0.001) ? (wGrass + hGrass * 0.26) : -1.0;
                    float hwDirt  = (wDirt  > 0.001) ? (wDirt  + hDirt  * 0.28) : -1.0;
                    float hwStone = (wStone > 0.001) ? (wStone + hStone * 0.30) : -1.0;
                    float hwSand  = (wSand  > 0.001) ? (wSand  + hSand  * 0.24) : -1.0;

                    float maxH = max(max(max(hwDry, hwMoss), max(hwGrass, hwDirt)), max(hwStone, hwSand)) - depth;
                    wDry   = max(hwDry   - maxH, 0.0);
                    wMoss  = max(hwMoss  - maxH, 0.0);
                    wGrass = max(hwGrass - maxH, 0.0);
                    wDirt  = max(hwDirt  - maxH, 0.0);
                    wStone = max(hwStone - maxH, 0.0);
                    wSand  = max(hwSand  - maxH, 0.0);

                    float bSum = max(wDry + wMoss + wGrass + wDirt + wStone + wSand, 0.0001);
                    float invB = 1.0 / bSum;
                    wDry *= invB; wMoss *= invB; wGrass *= invB; wDirt *= invB; wStone *= invB; wSand *= invB;
                }

                // 4. Cozy Painterly Palette-Remapped Albedos
                float d = _ProceduralDetailStrength;

                float3 dryCol = StylizeLayerColor(rawDry, _DrySoilAccentColor.rgb, _DrySoilColor.rgb);
                dryCol = lerp(dryCol, _DrySoilAccentColor.rgb, saturate(crackMask * _CrackStrength * 0.55));
                dryCol *= (1.0 + (gritNoise - 0.5) * 0.40 * d);

                float3 mossCol = StylizeLayerColor(rawMoss, _MossColor.rgb, _MossAccentColor.rgb);
                float mossMottle = SoftFbm2D(posWS.xz * 2.2 + float2(13.1, 4.7));
                mossCol = lerp(mossCol * 0.92, mossCol * 1.08, smoothstep(0.32, 0.76, mossMottle));
                mossCol *= (1.0 + (microNoise - 0.5) * 0.32 * d);

                float3 grassCol = StylizeLayerColor(rawGrass, _Layer1DarkColor.rgb, _Layer1Color.rgb);
                float3 grassMacroTint = lerp(_GrassCoolTint.rgb, _GrassWarmTint.rgb, smoothstep(0.22, 0.78, macroPatch));
                grassCol *= lerp(float3(1.0, 1.0, 1.0), grassMacroTint, _MacroVariationStrength);
                grassCol *= (1.0 + ((microNoise - 0.5) * 0.32 + macroSigned * 0.36) * d);

                float3 dirtCol = StylizeLayerColor(rawDirt, _Layer2DarkColor.rgb, _Layer2Color.rgb);
                dirtCol = lerp(dirtCol, _Layer2DarkColor.rgb, saturate(gravelSpeck * _GravelStrength * 0.30));
                dirtCol *= lerp(float3(1.0, 1.0, 1.0), _DirtOchreTint.rgb, _MacroVariationStrength * 0.35);
                dirtCol *= (1.0 + (gritNoise - 0.5) * 0.35 * d);

                float3 stoneCol = StylizeLayerColor(rawStone, _Layer3DarkColor.rgb, _Layer3Color.rgb);
                stoneCol *= (0.93 + 0.14 * SmoothNoise2D(posWS.xz * 2.6 + float2(23.5, 11.7)));

                float3 sandCol = StylizeLayerColor(rawSand, _Layer4DarkColor.rgb, _Layer4Color.rgb);
                sandCol *= (0.95 + 0.10 * sin(posWS.x * 2.2 + posWS.z * 1.4 + macroSigned * 2.4));

                float3 albedo = dryCol * wDry + mossCol * wMoss + grassCol * wGrass + dirtCol * wDirt + stoneCol * wStone + sandCol * wSand;

                float crackAO = 1.0 - crackMask * _CrackStrength * wDry * _CreviceAOStrength * 1.15;
                float edgeAO = 1.0 - transMask * _EdgeAOStrength;
                float microAO = lerp(1.0, saturate(0.72 + 0.38 * (wDry * hDry + wMoss * hMoss + wGrass * hGrass + wDirt * hDirt + wStone * hStone + wSand * hSand)), _CreviceAOStrength);
                float occlusion = saturate(crackAO * edgeAO * microAO);
                albedo *= lerp(1.0, occlusion, 0.58);

                // 5. Dual-scale Normal Maps + Procedural Micro-Normal
                float3 nDry   = SampleDualNormalTS(TEXTURE2D_ARGS(_DrySoilBumpMap, sampler_Layer1Tex), posWS.xz, _DrySoilScale, _DrySoilBumpScale, macroPatch, float2(2.4, 15.1));
                float3 nMoss  = SampleDualNormalTS(TEXTURE2D_ARGS(_MossBumpMap, sampler_Layer1Tex), posWS.xz, _MossScale, _MossBumpScale, macroPatch, float2(14.7, 6.3));
                float3 nGrass = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer1BumpMap, sampler_Layer1Tex), posWS.xz, _Layer1Scale, _Layer1BumpScale, macroPatch, float2(3.1, 7.7));
                float3 nDirt  = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer2BumpMap, sampler_Layer1Tex), posWS.xz, _Layer2Scale, _Layer2BumpScale, macroPatch, float2(11.4, 2.3));
                float3 nStone = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer3BumpMap, sampler_Layer1Tex), posWS.xz, _Layer3Scale, _Layer3BumpScale, macroPatch, float2(5.9, 14.2));
                float3 nSand  = SampleDualNormalTS(TEXTURE2D_ARGS(_Layer4BumpMap, sampler_Layer1Tex), posWS.xz, _Layer4Scale, _Layer4BumpScale, macroPatch, float2(17.2, 9.6));
                float3 normalTS = normalize(nDry * wDry + nMoss * wMoss + nGrass * wGrass + nDirt * wDirt + nStone * wStone + nSand * wSand);

                if (_ProceduralNormalStrength > 0.001)
                {
                    float eps = 0.065;
                    float hC = LayerMicroHeight(posWS.xz, wDry, wMoss, wGrass, wDirt, wStone, wSand);
                    float hX = LayerMicroHeight(posWS.xz + float2(eps, 0.0), wDry, wMoss, wGrass, wDirt, wStone, wSand);
                    float hZ = LayerMicroHeight(posWS.xz + float2(0.0, eps), wDry, wMoss, wGrass, wDirt, wStone, wSand);
                    float3 procTS = normalize(float3((hC - hX) * _ProceduralNormalStrength * 2.2, (hC - hZ) * _ProceduralNormalStrength * 2.2, 1.0));
                    normalTS = normalize(float3(normalTS.xy + procTS.xy, normalTS.z * procTS.z));
                }

                float3 upRef = abs(geomNormalWS.y) > 0.95 ? float3(0.0, 0.0, 1.0) : float3(0.0, 1.0, 0.0);
                float3 tangentWS = normalize(cross(upRef, geomNormalWS));
                float3 bitangentWS = cross(geomNormalWS, tangentWS);
                float3 normalWS = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + geomNormalWS * normalTS.z);

                // 6. Matte Roughness -> Clamped Low-Glint Smoothness
                float roughness = roughDry * wDry + roughMoss * wMoss + roughGrass * wGrass + roughDirt * wDirt + roughStone * wStone + roughSand * wSand;
                roughness = saturate(roughness - wSand * 0.04 * smoothstep(0.6, 1.0, wSand) - transMask * 0.03);
                float smoothness = saturate(1.0 - roughness) * 0.45;

                // 7. Soft Stylized Cozy Lighting (soft wrapped sun + colored shadows + matte sheen)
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
