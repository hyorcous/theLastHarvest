// Kukla görüntüsünün çevresine kâğıttan kesilmiş gibi krem bir kenar çizer
Shader "UI/CurtainSticker"
{
    Properties
    {
        [PerRendererData] _MainTex ("Görüntü", 2D) = "black" {}
        _PaperColor ("Kâğıt", Color) = (0.97,0.93,0.84,1)
        _Outline ("Kenar (piksel)", Float) = 7
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; fixed4 _PaperColor; float _Outline;
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; fixed4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; fixed4 c:COLOR; };
            V vert(A i){ V o; o.p=UnityObjectToClipPos(i.p); o.uv=i.uv; o.c=i.c; return o; }
            fixed4 frag(V i):SV_Target
            {
                fixed4 src=tex2D(_MainTex,i.uv);
                float o=src.a;
                for(int k=0;k<16;k++)
                {
                    float a=k*0.3926991; float2 d=float2(cos(a),sin(a))*_MainTex_TexelSize.xy*_Outline;
                    o=max(o,max(tex2D(_MainTex,i.uv+d).a,tex2D(_MainTex,i.uv+d*0.5).a));
                }
                fixed3 rgb=src.rgb+_PaperColor.rgb*(o-src.a);
                return fixed4(rgb*i.c.rgb,o)*i.c.a;
            }
            ENDCG
        }
    }
}
