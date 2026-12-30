Shader "Custom/StylizedCozySkybox"
{
    Properties
    {
        [Header(Dreamy Pastel Sky Gradient)]
        _ZenithColor ("Zenith Color", Color) = (0.35, 0.64, 0.90, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.64, 0.89, 0.87, 1)
        _HorizonColor ("Horizon Color", Color) = (0.99, 0.91, 0.83, 1)
        _GroundColor ("Ground Color", Color) = (0.58, 0.56, 0.54, 1)
        _MidSkyHeight ("Mid Sky Height", Range(0.05, 0.65)) = 0.28
        _SunsetGlowColor ("Sunset Glow Color", Color) = (1.0, 0.64, 0.48, 1)
        _SunsetGlowIntensity ("Sunset Glow Intensity", Range(0.0, 2.0)) = 0.85
        _SkyDesaturation ("Sky Desaturation (Stage)", Range(0.0, 1.0)) = 0.0

        [Header(Warm Cozy Sun)]
        _SunDirection ("Sun Direction (To Sun)", Vector) = (0.0, 0.65, 0.76, 0.0)
        [HDR] _SunColor ("Sun Color", Color) = (1.55, 1.32, 0.82, 1)
        _SunSize ("Sun Size", Range(0.01, 0.25)) = 0.058
        _SunGlow ("Sun Glow", Range(0.0, 2.5)) = 0.62

        [Header(Crescent Moon and Twinkling Stars)]
        [HDR] _MoonColor ("Moon Color", Color) = (1.08, 1.04, 0.96, 1)
        _MoonSize ("Moon Size", Range(0.01, 0.20)) = 0.044
        _MoonGlow ("Moon Glow", Range(0.0, 2.0)) = 0.38
        _CrescentCurvature ("Crescent Curvature", Range(0.0, 1.15)) = 0.52
        _StarSpeed ("Star Twinkle Speed", Range(0.0, 6.0)) = 1.6
        _StarDensity ("Star Density", Range(30.0, 260.0)) = 130.0
        _StarGlow ("Star Glow", Range(0.0, 2.5)) = 1.0

        [Header(Soft Fluffy Ghibli Clouds)]
        _CloudSpeed ("Cloud Speed", Range(0.0, 0.12)) = 0.012
        _CloudScale ("Cloud Scale", Range(0.5, 6.0)) = 1.95
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.50
        _CloudSoftness ("Cloud Softness (Fluffiness)", Range(0.04, 0.55)) = 0.24
        _CloudColorDay ("Cloud Color Day", Color) = (0.99, 0.97, 0.92, 1)
        _CloudColorSunset ("Cloud Color Sunset", Color) = (1.0, 0.72, 0.62, 1)
        _CloudColorNight ("Cloud Color Night", Color) = (0.20, 0.19, 0.34, 1)
        _CloudRimIntensity ("Cloud Sun Rim Light", Range(0.0, 2.0)) = 0.65
        _CloudStageTint ("Cloud Stage Tint", Color) = (1.0, 1.0, 1.0, 1)

        [Header(Time Blend Factors Driven By Controller)]
        _DayFactor ("Day Factor", Range(0.0, 1.0)) = 1.0
        _SunsetFactor ("Sunset Factor", Range(0.0, 1.0)) = 0.0
        _StarVisibility ("Star Visibility", Range(0.0, 1.0)) = 0.0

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
            Name "StylizedCozySkybox"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float _MidSkyHeight;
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
                float _CrescentCurvature;
                float _StarSpeed;
                float _StarDensity;
                float _StarGlow;

                float _CloudSpeed;
                float _CloudScale;
                float _CloudCoverage;
                float _CloudSoftness;
                float4 _CloudColorDay;
                float4 _CloudColorSunset;
                float4 _CloudColorNight;
                float _CloudRimIntensity;
                float4 _CloudStageTint;

                float _DayFactor;
                float _SunsetFactor;
                float _StarVisibility;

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

            float SmoothNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                // Quintic smoothstep for ultra-soft watercolor/painterly transitions
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FluffyFbm(float2 p)
            {
                float value = 0.0;
                float amp = 0.54;
                float2x2 rot = float2x2(0.82, -0.57, 0.57, 0.82);

                for (int i = 0; i < 4; i++)
                {
                    value += amp * SmoothNoise2D(p);
                    p = mul(rot, p) * 1.92 + float2(11.4, 27.3);
                    amp *= 0.48;
                }
                return value;
            }

            float ComputeCozyStars(float3 dir, float horizonMask, float visibility)
            {
                if (visibility <= 0.001 || _StarGlow <= 0.001 || horizonMask <= 0.001)
                    return 0.0;

                float3 scaled = dir * _StarDensity;
                float3 cell = floor(scaled);
                float3 local = frac(scaled) - 0.5;

                float rnd = Hash31(cell);
                float exists = step(0.966, rnd);
                if (exists <= 0.0)
                    return 0.0;

                float3 jitter = float3(
                    Hash31(cell + 17.3) - 0.5,
                    Hash31(cell + 31.1) - 0.5,
                    Hash31(cell + 53.7) - 0.5
                ) * 0.58;

                float dist = length(local - jitter);
                float radius = lerp(0.07, 0.16, frac(rnd * 23.7));
                // Soft blurred star point (no harsh pixel aliasing)
                float softDot = smoothstep(radius, radius * 0.08, dist);
                float halo = exp(-dist * 7.5) * 0.35;

                float phase = rnd * 62.83185;
                float twinkle = 0.58 + 0.42 * sin(_Time.y * _StarSpeed + phase);

                return (softDot + halo) * twinkle * horizonMask * visibility * _StarGlow;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDir);
                float3 sunDir = normalize(_SunDirection.xyz + float3(0.0, 0.0001, 0.0));
                float3 moonDir = -sunDir;

                float up = dir.y;
                float skyMask = smoothstep(-0.05, 0.05, up);

                // 1. Dreamy 3-Band Pastel Sky Gradient (Horizon -> Mid Sky -> Zenith)
                float upClamped = saturate(up);
                float midT = smoothstep(0.0, max(0.05, _MidSkyHeight), upClamped);
                float zenithT = smoothstep(max(0.05, _MidSkyHeight * 0.65), 0.96, upClamped);

                float3 lowerSky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midT);
                float3 skyColor = lerp(lowerSky, _ZenithColor.rgb, zenithT);

                float groundT = pow(saturate(-up), 0.7);
                float3 groundColor = lerp(_HorizonColor.rgb * 0.78, _GroundColor.rgb, groundT);
                float3 col = lerp(groundColor, skyColor, skyMask);

                // Warm painterly sunset/sunrise atmospheric wash
                float sunDot = dot(dir, sunDir);
                float horizonBand = exp(-abs(up) * 5.2);
                float sunSideBias = pow(saturate(sunDot * 0.5 + 0.5), 2.0);
                float sunsetWash = saturate(_SunsetFactor) * horizonBand * (0.42 + 0.78 * sunSideBias);
                col = lerp(col, _SunsetGlowColor.rgb, saturate(sunsetWash * _SunsetGlowIntensity * 0.52));
                col += _SunsetGlowColor.rgb * sunsetWash * _SunsetGlowIntensity * 0.28;

                // 2. Warm Dreamy Sun (Soft Honey/Gold Blurred Core + Wide Cozy Halo)
                float sunAngleDist = length(dir - sunDir);
                float sunVis = smoothstep(-0.10, 0.06, sunDir.y) * smoothstep(-0.03, 0.05, up);
                float sunSoftCore = smoothstep(_SunSize, _SunSize * 0.35, sunAngleDist);
                float sunInnerBloom = smoothstep(_SunSize * 2.1, _SunSize * 0.2, sunAngleDist) * 0.55;
                float sunWideHalo = (pow(saturate(sunDot), 22.0) * 0.50 + pow(saturate(sunDot), 5.0) * 0.25) * _SunGlow;
                col += _SunColor.rgb * (sunSoftCore * 0.95 + sunInnerBloom * 0.45 + sunWideHalo) * sunVis;

                // 3. Graceful Glowing Crescent Moon & Warm Twinkling Stars
                float moonDot = dot(dir, moonDir);
                float moonVis = smoothstep(-0.10, 0.08, moonDir.y) * smoothstep(-0.03, 0.06, up);

                float3 refUp = abs(moonDir.y) > 0.96 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                float3 moonRight = normalize(cross(refUp, moonDir));
                float3 moonUp = normalize(cross(moonDir, moonRight));
                float2 moonPlane = float2(dot(dir, moonRight), dot(dir, moonUp));
                float moonDist = length(moonPlane);

                float moonOuter = smoothstep(_MoonSize, _MoonSize * 0.62, moonDist);
                float crescentCut = 0.0;
                if (_CrescentCurvature > 0.001)
                {
                    float2 cutOffset = float2(_MoonSize * _CrescentCurvature * 0.92, _MoonSize * _CrescentCurvature * 0.34);
                    float cutDist = length(moonPlane - cutOffset);
                    crescentCut = smoothstep(_MoonSize * 0.96, _MoonSize * 0.58, cutDist);
                }

                float crescentDisc = saturate(moonOuter - crescentCut) * moonVis;
                float moonSoftHalo = (pow(saturate(moonDot), 16.0) * 0.72 + pow(saturate(moonDot), 4.0) * 0.14) * _MoonGlow * moonVis;

                float starHorizonFade = smoothstep(0.04, 0.28, up);
                float stars = ComputeCozyStars(dir, starHorizonFade, _StarVisibility);
                stars *= (1.0 - moonOuter * moonVis);
                float3 starWarmCream = lerp(float3(1.0, 0.95, 0.85), float3(0.92, 0.95, 1.0), Hash31(floor(dir * _StarDensity) + 9.2));
                col += starWarmCream * stars;
                col += _MoonColor.rgb * (crescentDisc * 1.15 + moonSoftHalo);

                // 4. Soft Fluffy Painterly Ghibli Clouds (Layered Domain-Warped Smooth Noise)
                if (_CloudCoverage > 0.001 && up > 0.005)
                {
                    float2 skyUV = dir.xz / (up + 0.24);
                    float2 driftMain = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.32);
                    float2 driftPuff = float2(-_Time.y * _CloudSpeed * 0.42, _Time.y * _CloudSpeed * 0.24);

                    // Subtle painterly warp for organic watercolor brush edges
                    float2 warp = float2(
                        SmoothNoise2D(skyUV * (_CloudScale * 0.75) + driftPuff) - 0.5,
                        SmoothNoise2D(skyUV * (_CloudScale * 0.75) + driftPuff + float2(9.2, 4.7)) - 0.5
                    ) * 0.38;

                    float baseLayer = FluffyFbm(skyUV * _CloudScale + driftMain + warp);
                    float puffLayer = FluffyFbm(skyUV * (_CloudScale * 1.65) + driftPuff - warp * 0.5);
                    float density = baseLayer * 0.68 + puffLayer * 0.32;

                    float threshold = lerp(0.84, 0.24, saturate(_CloudCoverage));
                    float fluff = max(0.04, _CloudSoftness);
                    float cloudAlpha = smoothstep(threshold - fluff, threshold + fluff, density);
                    float horizonSoftFade = smoothstep(0.005, 0.24, up);
                    cloudAlpha *= horizonSoftFade;

                    // Soft sunlit crown vs warm pastel underside (Ghibli cumulus depth)
                    float2 sunStepUV = sunDir.xz * 0.14;
                    float lightSample = FluffyFbm((skyUV + sunStepUV) * _CloudScale + driftMain + warp);
                    float crownLit = smoothstep(-0.18, 0.22, (density - lightSample) + 0.14);

                    float3 baseCloudColor = lerp(_CloudColorNight.rgb, _CloudColorDay.rgb, saturate(_DayFactor));
                    baseCloudColor = lerp(baseCloudColor, _CloudColorSunset.rgb, saturate(_SunsetFactor) * 0.88);
                    baseCloudColor *= _CloudStageTint.rgb;

                    // Soft tinted shadow belly (warm lavender/peach shadow instead of muddy gray)
                    float3 bellyTint = lerp(
                        float3(0.68, 0.66, 0.84),
                        lerp(float3(0.84, 0.88, 0.94), float3(0.92, 0.66, 0.72), saturate(_SunsetFactor)),
                        saturate(_DayFactor)
                    );
                    float3 cloudLitColor = lerp(baseCloudColor * bellyTint, baseCloudColor * 1.07, crownLit);

                    // Soft silver/gold sunlit cloud edge glow
                    float rimFactor = pow(saturate(sunDot), 4.0) * (1.0 - cloudAlpha * 0.52) * sunVis;
                    float3 rimColor = lerp(_SunColor.rgb * 0.75, _SunsetGlowColor.rgb, saturate(_SunsetFactor));
                    cloudLitColor += rimColor * rimFactor * _CloudRimIntensity * 0.55;

                    // Soft blending into horizon mist
                    float3 finalCloud = lerp(_HorizonColor.rgb, cloudLitColor, smoothstep(0.02, 0.30, up));
                    col = lerp(col, finalCloud, saturate(cloudAlpha * 0.90));
                }

                // Stage atmosphere modulation (Stage 1 pale/misty -> Stage 3-4 crisp pastel)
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
