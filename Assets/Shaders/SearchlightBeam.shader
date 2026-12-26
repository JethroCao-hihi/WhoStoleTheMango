Shader "Custom/SearchlightBeam"
{
    Properties
    {
        _BaseColor ("Beam Color", Color) = (1.0, 0.92, 0.65, 0.28)
        _FresnelPower ("Edge Softness", Range(0.5, 6.0)) = 2.2
        _DistanceFade ("Distance Fade", Range(0.5, 4.0)) = 1.6
        _NearFade ("Near Fade", Range(0.01, 0.35)) = 0.08
        _CoreBoost ("Core Brightness", Range(0.5, 3.0)) = 1.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SearchlightBeam"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float2 uv          : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _FresnelPower;
                half _DistanceFade;
                half _NearFade;
                half _CoreBoost;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.y = 0 at lamp apex, 1 at far cone end
                float t = saturate(IN.uv.y);

                // Smooth fade-in right at the lamp lens and smooth fade-out toward far tip
                float nearAlpha = smoothstep(0.0, _NearFade, t);
                float farAlpha = pow(saturate(1.0 - t), _DistanceFade);

                // Soft silhouette edges using abs(N dot V)
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = abs(dot(n, v));
                float edgeAlpha = pow(saturate(ndotv), _FresnelPower);

                float alpha = saturate(nearAlpha * farAlpha * edgeAlpha * _BaseColor.a);
                half3 col = _BaseColor.rgb * _CoreBoost;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
