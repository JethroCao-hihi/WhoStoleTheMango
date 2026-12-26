Shader "Custom/SearchlightGroundPool"
{
    Properties
    {
        _BaseColor ("Pool Color", Color) = (1.0, 0.90, 0.58, 0.45)
        _RingColor ("Ring Color", Color) = (1.0, 0.95, 0.72, 0.70)
        _RingWidth ("Ring Width", Range(0.01, 0.25)) = 0.06
        _Softness ("Edge Softness", Range(0.02, 0.5)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Offset -2, -2

        Pass
        {
            Name "SearchlightGroundPool"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RingColor;
                half _RingWidth;
                half _Softness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv * 2.0 - 1.0;
                float r = length(centered);
                if (r > 1.0) discard;

                // Soft glowing interior pool
                float fillMask = 1.0 - smoothstep(1.0 - _Softness, 1.0, r);
                float centerBoost = lerp(0.55, 1.0, saturate(1.0 - r));

                // Crisp outer boundary ring so the danger zone edge is unmistakably readable
                float ringOuter = 1.0 - smoothstep(1.0 - _RingWidth * 0.5, 1.0, r);
                float ringInner = smoothstep(1.0 - _RingWidth * 1.8, 1.0 - _RingWidth * 0.8, r);
                float ringMask = ringOuter * ringInner;

                half3 col = _BaseColor.rgb * fillMask * centerBoost + _RingColor.rgb * ringMask;
                half alpha = saturate(_BaseColor.a * fillMask * centerBoost + _RingColor.a * ringMask);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
