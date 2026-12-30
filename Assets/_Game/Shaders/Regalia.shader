Shader "TowerTrials/Regalia"
{
    Properties { [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; half3 normalWS:TEXCOORD0; half4 paint:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.paint = v.color;
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(front, 1, -1);
                half3 v = -GetViewForwardDir();
                half3 light = normalize(half3(-0.55,0.81,-0.6));
                half k = saturate(dot(n,light));
                half edge = pow(1-saturate(dot(n,v)),3);
                half gloss = pow(saturate(dot(n,normalize(light+v))),24);
                half3 pigment = i.paint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    pigment = SRGBToLinear(pigment);
                #endif
                half3 shade = lerp(half3(0.42,0.49,0.66),half3(1.32,1.21,1.05),k);
                half3 rgb = pigment*shade + edge*half3(0.07,0.105,0.14) + gloss*0.28*i.paint.a;
                // Zero alpha encodes self-lit eyes, gemstones and windows.
                rgb = lerp(pigment*1.45, rgb, step(0.01,i.paint.a));
                return half4(rgb*_BaseColor.rgb + max(_BaseColor.rgb-1,0)*0.9,1);
            }
            ENDHLSL
        }
    }
}
