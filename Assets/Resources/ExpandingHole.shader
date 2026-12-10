Shader "Link/Expanding Hole"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.12, 0.08, 0.85)
        _Progress ("Hole Progress", Range(0, 1)) = 0
        [Enum(Rectangle, 0, Circle, 1)] _Shape ("Shape", Float) = 0
        [Toggle] _UseParticleProgress ("Read Custom1.x (UV.z)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Progress;
                float _Shape;
                float _UseParticleProgress;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvAndProgress : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uvAndProgress = input.uv.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = abs(input.uvAndProgress.xy * 2.0 - 1.0);
                float distanceToCenter = _Shape > 0.5
                    ? length(centered)
                    : max(centered.x, centered.y);
                float progress = saturate(_UseParticleProgress > 0.5 ? input.uvAndProgress.z : _Progress);
                float edge = max(fwidth(distanceToCenter), 0.0001);
                float outer = 1.0 - smoothstep(1.0 - edge, 1.0, distanceToCenter);
                float inner = progress <= 0.0
                    ? 1.0
                    : smoothstep(progress, progress + edge, distanceToCenter);

                return half4(_Color.rgb, _Color.a * outer * inner);
            }
            ENDHLSL
        }
    }
}
