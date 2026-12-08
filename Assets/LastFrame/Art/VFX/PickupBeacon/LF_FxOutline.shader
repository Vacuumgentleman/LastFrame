// Soft colored outline around a drawing (08/12): it spreads the alpha of the texture outward. The quad is bigger than the drawing (_Expand).
Shader "LastFrame/FX/Outline"
{
    Properties
    {
        [MainTexture] _BaseMap ("Drawing (alpha)", 2D) = "white" {}
        [MainColor][HDR] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Expand ("Quad size / drawing size", Float) = 1.4
        _Width ("Width (fraction of the drawing)", Range(0.01, 0.2)) = 0.07
        _Aspect ("Drawing width / height", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Expand;
                float _Width;
                float _Aspect;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = (v.uv - 0.5) * _Expand + 0.5; // The drawing stays in the middle of the bigger quad
                return o;
            }

            // Alpha of the drawing, nothing outside of it.
            half DrawingAlpha (float2 uv)
            {
                half inside = all(uv >= 0.0) && all(uv <= 1.0) ? 1.0 : 0.0;
                return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 2).a * inside;
            }

            half4 Frag (Varyings i) : SV_Target
            {
                half glow = DrawingAlpha(i.uv); // On the drawing itself
                for (int d = 0; d < 12; d++) // Around it
                {
                    float angle = d * 0.5235988;
                    float2 dir = float2(cos(angle), sin(angle) * _Aspect) * _Width;
                    glow = max(glow, DrawingAlpha(i.uv + dir * 0.4));
                    glow = max(glow, DrawingAlpha(i.uv + dir * 0.7) * 0.6);
                    glow = max(glow, DrawingAlpha(i.uv + dir) * 0.25);
                }
                return half4(_BaseColor.rgb, glow * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
