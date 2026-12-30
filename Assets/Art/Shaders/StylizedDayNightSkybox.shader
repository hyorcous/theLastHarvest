Shader "Custom/StylizedDayNightSkybox"
{
    Properties
    {
        [Header(Sky Gradient)]
        _ZenithColor ("Zenith Color", Color) = (0.16, 0.44, 0.82, 1)
        _HorizonColor ("Horizon Color", Color) = (0.68, 0.84, 0.96, 1)
        _GroundColor ("Ground Color", Color) = (0.28, 0.30, 0.32, 1)
        _HorizonExponent ("Horizon Exponent", Range(0.2, 4.0)) = 1.35
        _SunsetGlowColor ("Sunset Glow Color", Color) = (1.0, 0.56, 0.28, 1)
        _SunsetGlowIntensity ("Sunset Glow Intensity", Range(0.0, 2.0)) = 0.75
        _SkyDesaturation ("Sky Desaturation", Range(0.0, 1.0)) = 0.0

        [Header(Sun)]
        _SunDirection ("Sun Direction (To Sun)", Vector) = (0.0, 0.7, 0.7, 0.0)
        [HDR] _SunColor ("Sun Color", Color) = (1.5, 1.32, 0.95, 1)
        _SunSize ("Sun Size", Range(0.005, 0.2)) = 0.045
        _SunGlow ("Sun Glow", Range(0.0, 2.0)) = 0.42

        [Header(Moon and Stars)]
        [HDR] _MoonColor ("Moon Color", Color) = (0.85, 0.92, 1.25, 1)
        _MoonSize ("Moon Size", Range(0.005, 0.18)) = 0.036
        _MoonGlow ("Moon Glow", Range(0.0, 1.5)) = 0.26
        _MoonCrescentOffset ("Moon Crescent Offset", Range(0.0, 1.2)) = 0.38
        _StarIntensity ("Star Intensity", Range(0.0, 2.0)) = 0.85
        _StarDensity ("Star Density", Range(30.0, 260.0)) = 135.0
        _StarTwinkleSpeed ("Star Twinkle Speed", Range(0.0, 6.0)) = 1.8

        [Header(Stylized Clouds)]
        _CloudSpeed ("Cloud Speed", Range(0.0, 0.2)) = 0.018
        _CloudScale ("Cloud Scale", Range(0.5, 8.0)) = 2.4
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.46
        _CloudSoftness ("Cloud Softness", Range(0.02, 0.5)) = 0.16
        _CloudDayColor ("Cloud Day Color", Color) = (0.98, 0.97, 0.94, 1)
        _CloudSunsetColor ("Cloud Sunset Color", Color) = (1.0, 0.68, 0.46, 1)
        _CloudNightColor ("Cloud Night Color", Color) = (0.14, 0.18, 0.28, 1)
        _CloudSunRimIntensity ("Cloud Sun Rim Intensity", Range(0.0, 2.0)) = 0.55

        [Header(Time Blend Factors Driven By Controller)]
        _DayFactor ("Day Factor", Range(0.0, 1.0)) = 1.0
        _SunsetFactor ("Sunset Factor", Range(0.0, 1.0)) = 0.0

        [Header(Horizon Fog Seam Blending)]
        _HorizonFogColor ("Horizon Fog Color", Color) = (0.76, 0.78, 0.80, 1)
        _HorizonFogHeight ("Horizon Fog Height", Range(0.02, 0.35)) = 0.18
        _HorizonFogStrength ("Horizon Fog Strength", Range(0.0, 1.0)) = 1.0
        _BelowHorizonFog ("Below Horizon Fog Match", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "StylizedDayNightSkybox"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float _HorizonExponent;
                float4 _SunsetGlowColor;
                float _SunsetGlowIntensity;
                float _SkyDesaturation;

                float4 _SunDirection;
                float4 _SunColor;
                float _SunSize;
                float _SunGlow;

                float4 _MoonColor;
                float _MoonSize;
                float _MoonGlow;
                float _MoonCrescentOffset;
                float _StarIntensity;
                float _StarDensity;
                float _StarTwinkleSpeed;

                float _CloudSpeed;
                float _CloudScale;
                float _CloudCoverage;
                float _CloudSoftness;
                float4 _CloudDayColor;
                float4 _CloudSunsetColor;
                float4 _CloudNightColor;
                float _CloudSunRimIntensity;

                float _DayFactor;
                float _SunsetFactor;

                float4 _HorizonFogColor;
                float _HorizonFogHeight;
                float _HorizonFogStrength;
                float _BelowHorizonFog;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDir = input.positionOS.xyz;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise2D(float2 p)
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

            float FbmClouds(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);

                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * ValueNoise2D(p);
                    p = mul(rot, p) * 2.04 + float2(17.1, 31.7);
                    amplitude *= 0.5;
                }
                return value;
            }

            float ComputeStars(float3 dir, float horizonMask)
            {
                if (_StarIntensity <= 0.001 || horizonMask <= 0.001)
                    return 0.0;

                float3 scaled = dir * _StarDensity;
                float3 cell = floor(scaled);
                float3 local = frac(scaled) - 0.5;

                float rnd = Hash31(cell);
                float exists = step(0.968, rnd);
                if (exists <= 0.0)
                    return 0.0;

                float3 jitter = float3(
                    Hash31(cell + 13.1) - 0.5,
                    Hash31(cell + 29.7) - 0.5,
                    Hash31(cell + 47.3) - 0.5
                ) * 0.62;

                float dist = length(local - jitter);
                float starSize = lerp(0.06, 0.14, frac(rnd * 19.3));
                float core = smoothstep(starSize, starSize * 0.15, dist);

                float phase = rnd * 62.83185;
                float twinkle = 0.65 + 0.35 * sin(_Time.y * _StarTwinkleSpeed + phase);

                return core * twinkle * horizonMask * _StarIntensity;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDir);
                float3 sunDir = normalize(_SunDirection.xyz + float3(0.0, 0.0001, 0.0));
                float3 moonDir = -sunDir;

                float up = dir.y;
                float skyMask = smoothstep(-0.04, 0.05, up);

                // 1. Sky Gradient (Zenith / Horizon / Ground)
                float zenithT = pow(saturate(up), _HorizonExponent);
                float3 skyColor = lerp(_HorizonColor.rgb, _ZenithColor.rgb, zenithT);

                float groundT = pow(saturate(-up), 0.75);
                float3 groundColor = lerp(_HorizonColor.rgb * 0.72, _GroundColor.rgb, groundT);
                float3 col = lerp(groundColor, skyColor, skyMask);

                // Warm horizon scattering during sunrise / sunset
                float sunDot = dot(dir, sunDir);
                float horizonBand = exp(-abs(up) * 6.5);
                float sunAzimuthFocus = pow(saturate(sunDot * 0.5 + 0.5), 2.5);
                float sunsetMask = saturate(_SunsetFactor) * horizonBand * (0.45 + 0.75 * sunAzimuthFocus);
                col = lerp(col, _SunsetGlowColor.rgb, saturate(sunsetMask * _SunsetGlowIntensity * 0.55));
                col += _SunsetGlowColor.rgb * sunsetMask * _SunsetGlowIntensity * 0.35;

                // 2. Stylized Sun Disc & Atmospheric Halo
                float sunAngleDist = length(dir - sunDir);
                float sunVis = smoothstep(-0.10, 0.06, sunDir.y) * smoothstep(-0.03, 0.04, up);
                float sunDisc = smoothstep(_SunSize, _SunSize * 0.72, sunAngleDist) * sunVis;
                float sunHaloInner = pow(saturate(sunDot), 36.0) * 0.65;
                float sunHaloOuter = pow(saturate(sunDot), 6.0) * 0.35;
                float3 sunContribution = _SunColor.rgb * (sunDisc + (sunHaloInner + sunHaloOuter) * _SunGlow * sunVis);
                col += sunContribution;

                // 3. Stylized Moon (Crescent or Full) & Procedural Stars
                float moonDot = dot(dir, moonDir);
                float moonVis = smoothstep(-0.10, 0.08, moonDir.y) * smoothstep(-0.03, 0.05, up);

                // Stable tangent basis around moonDir for distortion-free crescent shadow
                float3 refUp = abs(moonDir.y) > 0.96 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                float3 moonRight = normalize(cross(refUp, moonDir));
                float3 moonUp = normalize(cross(moonDir, moonRight));
                float2 moonPlane = float2(dot(dir, moonRight), dot(dir, moonUp));
                float moonDist = length(moonPlane);
                float moonOuterDisc = smoothstep(_MoonSize, _MoonSize * 0.76, moonDist);

                float crescentCut = 0.0;
                if (_MoonCrescentOffset > 0.001)
                {
                    float2 shadowOffset = float2(_MoonSize * _MoonCrescentOffset, _MoonSize * _MoonCrescentOffset * 0.35);
                    float shadowDist = length(moonPlane - shadowOffset);
                    crescentCut = smoothstep(_MoonSize * 0.92, _MoonSize * 0.68, shadowDist);
                }

                float moonDisc = saturate(moonOuterDisc - crescentCut) * moonVis;
                float moonHalo = pow(saturate(moonDot), 18.0) * _MoonGlow * moonVis;

                // Stars fade cleanly near moon disc & horizon
                float stars = ComputeStars(dir, smoothstep(0.03, 0.25, up));
                stars *= (1.0 - moonOuterDisc * moonVis);
                float3 starTint = lerp(float3(0.84, 0.90, 1.0), float3(1.0, 0.95, 0.84), Hash31(floor(dir * _StarDensity) + 5.7));
                col += starTint * stars;
                col += _MoonColor.rgb * (moonDisc + moonHalo);

                // 4. Moving Stylized Clouds (Projected FBM)
                if (_CloudCoverage > 0.001 && up > 0.01)
                {
                    float2 projectedUV = dir.xz / (up + 0.22);
                    float2 drift1 = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);
                    float2 drift2 = float2(-_Time.y * _CloudSpeed * 0.45, _Time.y * _CloudSpeed * 0.22);

                    float baseNoise = FbmClouds(projectedUV * _CloudScale + drift1);
                    float detailNoise = FbmClouds(projectedUV * (_CloudScale * 1.9) + drift2);
                    float combined = baseNoise * 0.74 + detailNoise * 0.26;

                    float threshold = lerp(0.86, 0.26, saturate(_CloudCoverage));
                    float cloudMask = smoothstep(threshold - _CloudSoftness, threshold + _CloudSoftness, combined);
                    cloudMask *= smoothstep(0.01, 0.22, up);

                    // Cloud coloration by time of day
                    float3 dayNightCloud = lerp(_CloudNightColor.rgb, _CloudDayColor.rgb, saturate(_DayFactor));
                    float3 cloudCol = lerp(dayNightCloud, _CloudSunsetColor.rgb, saturate(_SunsetFactor) * 0.85);

                    // Subtle cloud base shading + sunlit rim glow near sun
                    float thicknessShade = lerp(0.82, 1.04, saturate((combined - threshold) * 2.5 + 0.4));
                    cloudCol *= thicknessShade;

                    float sunRim = pow(saturate(sunDot), 5.0) * (1.0 - cloudMask * 0.45) * sunVis;
                    float3 rimTint = lerp(_SunColor.rgb, _SunsetGlowColor.rgb, saturate(_SunsetFactor));
                    cloudCol += rimTint * sunRim * _CloudSunRimIntensity * 0.65;

                    // Soft blend over sky/stars/sun
                    col = lerp(col, cloudCol, saturate(cloudMask * 0.92));
                }

                // Subtle stage desaturation (e.g. Stage 1 pale/overcast vs Stage 3-4 vivid)
                if (_SkyDesaturation > 0.001)
                {
                    float luma = dot(col, float3(0.2126, 0.7152, 0.0722));
                    col = lerp(col, luma.xxx, saturate(_SkyDesaturation));
                }

                // Seamless horizon fog band (applied LAST so clouds, sunset wash, and desaturation never break parity with unity_FogColor)
                if (_HorizonFogStrength > 0.001)
                {
                    float upperT = smoothstep(0.0, max(_HorizonFogHeight, 0.02), saturate(up));
                    float upperFogMask = (1.0 - upperT) * (1.0 - upperT);
                    float belowFogMask = lerp(1.0, saturate(_BelowHorizonFog), smoothstep(0.0, -0.03, up));
                    float horizonFogMask = (up >= 0.0 ? upperFogMask : belowFogMask) * saturate(_HorizonFogStrength);
                    col = lerp(col, _HorizonFogColor.rgb, horizonFogMask);
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
