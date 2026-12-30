Shader "TowerTrials/PaintedBackdrop"
{
    Properties { [MainTexture] _BaseMap ("Painting", 2D) = "white" {}
        _Chapter ("Chapter", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Chapter;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half light = dot(paint, half3(0.299, 0.587, 0.114));
                half sky = smoothstep(0.32, 0.78, input.uv.y);
                if (_Chapter > 2.5)
                    paint = paint.bgr * half3(0.18, 0.38, 0.43) + light * half3(0.018, 0.21, 0.25);
                else if (_Chapter > 1.5)
                    paint = lerp(light * half3(0.59, 1.05, 1.5), paint.bgr, 0.22) + half3(0.04, 0.08, 0.14);
                else if (_Chapter > 0.5)
                    paint = paint * half3(1.15, 0.44, 0.31) + light * half3(0.13, 0.02, 0.06);
                else
                    paint = lerp(paint * half3(0.82, 1.09, 0.96), paint, sky);
                half2 edge = input.uv * 2 - 1;
                paint *= 1 - 0.26 * dot(edge, edge);
                return half4(paint, 1);
            }
            ENDHLSL
        }
    }
}
