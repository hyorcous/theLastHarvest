// Selamlama sahnesinin kuklaları: sahne ışığından bağımsız, iki tonlu düz boyama (2D görünüm)
Shader "Custom/CurtainPuppet"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Renk", Color) = (1,1,1,1)
        _Lift ("Koyu renkleri aç", Range(0,0.3)) = 0
        _ShadeColor ("Gölge tonu", Color) = (0.66,0.60,0.72,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; float4 _BaseColor; float4 _ShadeColor; float _Lift;
            CBUFFER_END
            struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 n:TEXCOORD1; float2 uv:TEXCOORD0; };
            V vert(A i){ V o; o.p=TransformObjectToHClip(i.p.xyz); o.n=TransformObjectToWorldNormal(i.n); o.uv=TRANSFORM_TEX(i.uv,_BaseMap); return o; }
            half4 frag(V i):SV_Target
            {
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb+_Lift;
                half l=dot(normalize(i.n),normalize(float3(-0.45,0.65,-0.62)));
                half lit=smoothstep(-0.02,0.06,l);
                return half4(c*lerp(_ShadeColor.rgb,1,lit),1);
            }
            ENDHLSL
        }
    }
}
