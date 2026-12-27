Shader "Custom/CartBeaconBeam"
{
    Properties
    {
        _BaseColor ("Beam Color", Color) = (1.0, 0.86, 0.28, 0.55)
        _FresnelPower ("Edge Softness", Range(0.4, 5.0)) = 1.6
        _HeightFade ("Top Fade Power", Range(0.4, 4.0)) = 1.15
        _BaseFade ("Base Blend Height", Range(0.005, 0.15)) = 0.025
        _CoreBoost ("Core Brightness", Range(0.5, 4.0)) = 1.65
        _PulseSpeed ("Rising Wave Speed", Range(0.0, 6.0)) = 1.4
        _WaveScale ("Rising Wave Density", Range(1.0, 24.0)) = 8.0
        _WaveStrength ("Rising Wave Strength", Range(0.0, 0.8)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CartBeaconBeam"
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
                half _HeightFade;
                half _BaseFade;
                half _CoreBoost;
                half _PulseSpeed;
                half _WaveScale;
                half _WaveStrength;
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
                // uv.y = 0 at cart ground level, 1 at sky top
                float h = saturate(IN.uv.y);

                // Smooth fade-in at ground and smooth fade-out toward sky
                float bottomAlpha = smoothstep(0.0, _BaseFade, h);
                float topAlpha = pow(saturate(1.0 - h), _HeightFade);

                // Soft cylindrical silhouette edges using abs(N dot V)
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = abs(dot(n, v));
                float edgeAlpha = pow(saturate(ndotv), _FresnelPower);

                // Subtle rising shimmer bands moving upward along the beam
                float wavePhase = h * _WaveScale - _Time.y * _PulseSpeed;
                float risingWave = 0.5 + 0.5 * sin(wavePhase * 6.2831853);
                float shimmer = lerp(1.0 - _WaveStrength, 1.0 + _WaveStrength, risingWave);

                // Extra glow near the cart base to anchor the drop-off point visually
                float baseGlow = 1.0 + 0.55 * pow(saturate(1.0 - h * 4.0), 2.0);

                float alpha = saturate(bottomAlpha * topAlpha * edgeAlpha * shimmer * _BaseColor.a);
                half3 col = _BaseColor.rgb * _CoreBoost * baseGlow * shimmer;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
