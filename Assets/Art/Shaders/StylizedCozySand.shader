Shader "Custom/StylizedCozySand"
{
    Properties
    {
        [Header(Stylized Dry Sand)]
        _DrySandColorA ("Dry Sand Color A (Cream)", Color) = (0.95, 0.88, 0.74, 1)
        _DrySandColorB ("Dry Sand Color B (Honey)", Color) = (0.89, 0.76, 0.57, 1)
        _ColorNoiseScale ("Color Variation Scale", Range(0.01, 0.5)) = 0.075
        _DrySmoothness ("Dry Smoothness", Range(0.0, 0.5)) = 0.12

        [Header(Wind Sand Ripples and Stylized Lighting)]
        _RippleScale ("Ripple Scale", Range(0.2, 12.0)) = 2.6
        _RippleStrength ("Ripple Normal Strength", Range(0.0, 1.0)) = 0.24
        _RippleAngle ("Ripple Angle (Deg)", Range(0.0, 360.0)) = 28.0
        _DiffuseWrap ("Stylized Diffuse Softness", Range(0.0, 1.0)) = 0.55
        _ShadowTint ("Shadow Tint Color", Color) = (0.58, 0.55, 0.68, 1)

        [Header(Dynamic Wet Shoreline)]
        _WaterLevel ("Water Level (World Y)", Float) = -2.0
        _WetBandHeight ("Wet Band Height", Range(0.05, 4.0)) = 0.85
        _WetSoftness ("Wet Transition Softness", Range(0.05, 2.0)) = 0.45
        _WetSandColor ("Wet Sand Color", Color) = (0.57, 0.44, 0.30, 1)
        _WetSmoothness ("Wet Smoothness", Range(0.1, 0.98)) = 0.78
        _WaveSpeed ("Wave Breath Speed", Range(0.0, 4.0)) = 0.85
        _WaveReach ("Wave Breath Reach", Range(0.0, 1.0)) = 0.22
        _ShorelineFoamColor ("Shoreline Foam Color", Color) = (0.96, 0.98, 0.99, 1)
        _ShorelineFoamWidth ("Shoreline Foam Width", Range(0.0, 0.8)) = 0.14

        [Header(Cozy Sand Sparkle)]
        _SparkleIntensity ("Sparkle Intensity", Range(0.0, 2.0)) = 0.45
        _SparkleDensity ("Sparkle Density", Range(8.0, 120.0)) = 42.0
        [HDR] _SparkleColor ("Sparkle Color", Color) = (1.15, 1.08, 0.90, 1)

        [Header(Optional Grass and Soil Edge Blend)]
        [Toggle] _UseVertexGrassBlend ("Use Vertex Color (R) Grass Blend", Float) = 0
        [Toggle] _UseHeightGrassBlend ("Use Height Grass Blend", Float) = 0
        _GrassHeight ("Grass Blend Start Height (World Y)", Float) = -0.25
        _GrassBlendSoftness ("Grass Blend Softness", Range(0.05, 3.0)) = 0.65
        _GrassColor ("Grass / Soil Blend Color", Color) = (0.55, 0.72, 0.40, 1)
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
            float4 _DrySandColorA;
            float4 _DrySandColorB;
            float _ColorNoiseScale;
            float _DrySmoothness;

            float _RippleScale;
            float _RippleStrength;
            float _RippleAngle;
            float _DiffuseWrap;
            float4 _ShadowTint;

            float _WaterLevel;
            float _WetBandHeight;
            float _WetSoftness;
            float4 _WetSandColor;
            float _WetSmoothness;
            float _WaveSpeed;
            float _WaveReach;
            float4 _ShorelineFoamColor;
            float _ShorelineFoamWidth;

            float _SparkleIntensity;
            float _SparkleDensity;
            float4 _SparkleColor;

            float _UseVertexGrassBlend;
            float _UseHeightGrassBlend;
            float _GrassHeight;
            float _GrassBlendSoftness;
            float4 _GrassColor;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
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
                float n = Hash21(p);
                return float2(n, Hash21(p + n * 17.3 + 9.1));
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
                float a = 0.55;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 3; i++)
                {
                    v += a * SmoothNoise2D(p);
                    p = mul(rot, p) * 2.03 + float2(13.7, 29.1);
                    a *= 0.48;
                }
                return v;
            }

            // Procedural stylized sand ripple height field in world XZ
            float SampleSandRippleHeight(float2 worldXZ, float2x2 rippleRot)
            {
                float2 uv = mul(rippleRot, worldXZ) * _RippleScale;
                float warp = SmoothNoise2D(worldXZ * (_RippleScale * 0.22) + float2(4.1, 8.3));
                float primaryWave = sin(uv.x * 3.14159 + warp * 2.6);
                float secondaryWave = sin(uv.x * 6.28318 + warp * 3.8 + uv.y * 0.45) * 0.25;
                return (primaryWave + secondaryWave) * 0.5;
            }

            float3 PerturbSandNormal(float3 baseNormalWS, float2 worldXZ, float rippleStrength)
            {
                if (rippleStrength <= 0.001)
                    return baseNormalWS;

                float rad = radians(_RippleAngle);
                float s = sin(rad);
                float c = cos(rad);
                float2x2 rippleRot = float2x2(c, -s, s, c);

                float eps = 0.06;
                float hC = SampleSandRippleHeight(worldXZ, rippleRot);
                float hX = SampleSandRippleHeight(worldXZ + float2(eps, 0.0), rippleRot);
                float hZ = SampleSandRippleHeight(worldXZ + float2(0.0, eps), rippleRot);

                float dX = (hX - hC) / eps;
                float dZ = (hZ - hC) / eps;

                // Blend gentle world-space slope perturbation onto surface normal
                float upMask = saturate(baseNormalWS.y);
                float3 perturbed = baseNormalWS + float3(-dX, 0.0, -dZ) * (rippleStrength * 0.22 * upMask);
                return normalize(perturbed);
            }

            float ComputeSandSparkle(float2 worldXZ, float3 normalWS, float3 lightDir, float3 viewDir)
            {
                if (_SparkleIntensity <= 0.001)
                    return 0.0;

                float2 cell = floor(worldXZ * _SparkleDensity);
                float2 rnd = Hash22(cell);

                // Only a delicate sparse percentage of sand grains catch direct sunlight
                float grainMask = step(0.84, rnd.x);
                if (grainMask <= 0.0)
                    return 0.0;

                float2 tilt = (Hash22(cell + float2(37.2, 19.8)) - 0.5) * 0.85;
                float3 microNormal = normalize(normalWS + float3(tilt.x, 0.0, tilt.y));
                float3 halfVec = normalize(lightDir + viewDir);

                float spec = pow(saturate(dot(microNormal, halfVec)), 96.0);
                float viewFade = saturate(dot(normalWS, viewDir) * 1.4);
                return spec * grainMask * viewFade * _SparkleIntensity;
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
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 posWS = input.positionWS;
                float3 baseNormalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));

                // 1. Stylized Dry Sand Albedo (Low-frequency world-space XZ variation)
                float colorNoise = SoftFbm2D(posWS.xz * _ColorNoiseScale);
                float grainSubtle = (SmoothNoise2D(posWS.xz * 2.4) - 0.5) * 0.06;
                float3 drySand = lerp(_DrySandColorA.rgb, _DrySandColorB.rgb, saturate(colorNoise + grainSubtle));

                // 2. Optional Grass / Soil Edge Blend (Vertex R and/or Height threshold)
                float grassMask = 0.0;
                if (_UseVertexGrassBlend > 0.5)
                {
                    grassMask = max(grassMask, saturate(input.color.r));
                }
                if (_UseHeightGrassBlend > 0.5)
                {
                    float hNoise = (SmoothNoise2D(posWS.xz * 0.25) - 0.5) * _GrassBlendSoftness * 0.5;
                    float hBlend = smoothstep(_GrassHeight, _GrassHeight + max(0.05, _GrassBlendSoftness), posWS.y + hNoise);
                    grassMask = max(grassMask, hBlend);
                }

                // 3. Dynamic Wet Shoreline & Gentle Wave Breathing
                float shoreNoise = SmoothNoise2D(posWS.xz * 0.35 + float2(_Time.y * _WaveSpeed * 0.12, -_Time.y * _WaveSpeed * 0.08));
                float waveBreath = sin(_Time.y * _WaveSpeed + shoreNoise * 3.14159) * _WaveReach;
                float dynamicWaterY = _WaterLevel + waveBreath;
                float heightAboveWater = posWS.y - dynamicWaterY;

                float wetReach = max(0.05, _WetBandHeight);
                float wetSoft = max(0.05, _WetSoftness);
                float wetEdgeNoise = (shoreNoise - 0.5) * wetSoft * 0.45;
                float wetMask = 1.0 - smoothstep(0.0, wetReach + wetSoft, heightAboveWater + wetEdgeNoise);

                // Shoreline foam lace right along the water's edge
                float foamMask = 0.0;
                if (_ShorelineFoamWidth > 0.001)
                {
                    float foamDist = abs(heightAboveWater + (shoreNoise - 0.5) * _ShorelineFoamWidth * 0.7);
                    float foamNoise = SmoothNoise2D(posWS.xz * 1.45 - float2(_Time.y * _WaveSpeed * 0.2, _Time.y * _WaveSpeed * 0.14));
                    foamMask = (1.0 - smoothstep(0.0, _ShorelineFoamWidth, foamDist)) * smoothstep(0.28, 0.75, foamNoise);
                    foamMask *= (1.0 - grassMask);
                }

                // 4. Perturbed Ripple Normal (softened on grass and deepest wet sand)
                float effectiveRippleStrength = _RippleStrength * (1.0 - grassMask * 0.85) * lerp(1.0, 0.55, wetMask);
                float3 normalWS = PerturbSandNormal(baseNormalWS, posWS.xz, effectiveRippleStrength);

                // Combine Albedo & Smoothness
                float3 sandAlbedo = lerp(drySand, _WetSandColor.rgb, wetMask);
                sandAlbedo = lerp(sandAlbedo, _GrassColor.rgb, grassMask);
                sandAlbedo = lerp(sandAlbedo, _ShorelineFoamColor.rgb, saturate(foamMask * 0.78));

                float smoothness = lerp(_DrySmoothness, _WetSmoothness, wetMask);
                smoothness = lerp(smoothness, 0.08, grassMask);

                // 5. Stylized URP Main Light + Shadow Attenuation + Cozy Specular & Sparkle
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);

                float ndl = dot(normalWS, mainLight.direction);
                float wrappedDiffuse = saturate(ndl * (1.0 - _DiffuseWrap * 0.5) + _DiffuseWrap * 0.5);
                float shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litTerm = wrappedDiffuse * shadowAtten;

                float3 lightShade = lerp(_ShadowTint.rgb, float3(1.0, 1.0, 1.0), litTerm);
                float3 directDiffuse = sandAlbedo * mainLight.color * lightShade;

                // Soft wet-shore & dry-sand specular highlight
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float specPower = lerp(16.0, 110.0, smoothness);
                float specStrength = lerp(0.06, 0.48, wetMask) * (1.0 - grassMask);
                float specTerm = pow(saturate(dot(normalWS, halfDir)), specPower) * specStrength * shadowAtten * saturate(ndl * 2.0);
                float3 specular = mainLight.color * specTerm;

                // Delicate cozy sand sparkles on sunlit sand
                float sparkle = ComputeSandSparkle(posWS.xz, normalWS, mainLight.direction, viewDirWS);
                sparkle *= shadowAtten * saturate(ndl * 2.0) * (1.0 - grassMask) * (1.0 - foamMask) * lerp(1.0, 0.45, wetMask);
                float3 sparkleCol = _SparkleColor.rgb * mainLight.color * sparkle;

                // Ambient lighting from Skybox / Spherical Harmonics
                float3 ambient = SampleSH(normalWS) * sandAlbedo * 0.52;

                float3 finalColor = directDiffuse + ambient + specular + sparkleCol;

                // Additional URP Lights (lanterns, carnival lights, etc.)
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, posWS);
                    float addNdl = saturate(dot(normalWS, addLight.direction) * 0.65 + 0.35);
                    float addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    finalColor += sandAlbedo * addLight.color * (addNdl * addAtten);
                }
                #endif

                // URP Fog Integration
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
