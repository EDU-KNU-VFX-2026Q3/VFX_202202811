Shader "Final/Green Entrance Laser"
{
    Properties
    {
        _Visibility ("Visibility", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+45" "RenderType"="Transparent" }
        Pass
        {
            Name "GreenEntranceLaser"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Visibility;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distanceFromCenter = abs(input.uv.x * 2.0 - 1.0);
                float core = 1.0 - smoothstep(0.14, 0.32, distanceFromCenter);
                float glow = 1.0 - smoothstep(0.12, 1.0, distanceFromCenter);
                float tip = smoothstep(0.0, 0.043, min(input.uv.y, 1.0 - input.uv.y));
                half3 color = lerp(half3(0.025, 1.85, 0.12), half3(0.30, 4.30, 0.54), core);
                return half4(color, saturate(core + glow * 0.52) * tip * _Visibility);
            }
            ENDHLSL
        }
    }
}
