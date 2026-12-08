// Soft light of the security cameras (08/12): like a film projector lighting the floor. The mesh gives how far each point is from the border.
// It is drawn a little closer to the game camera (_Pull), so rugs and low stages do not hide it. It needs no depth texture (web build).
Shader "LastFrame/FX/Beam"
{
    Properties
    {
        [MainColor][HDR] _BaseColor ("Color (alpha = strength)", Color) = (1, 0.93, 0.78, 0.25)
        _Soft ("Soft border (meters)", Float) = 0.25
        _Pull ("Closer to the game camera (meters)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Soft;
                float _Pull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 border : TEXCOORD0; half4 color : COLOR; }; // border: meters to the side, meters to the end, meters from the camera
            struct Varyings { float4 positionCS : SV_POSITION; float3 border : TEXCOORD0; half alpha : TEXCOORD1; };

            Varyings Vert (Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                float4 closer = TransformWorldToHClip(world + normalize(GetCameraPositionWS() - world) * _Pull); // Same place on the screen, closer
                o.positionCS.z = closer.z / closer.w * o.positionCS.w;
                o.border = v.border;
                o.alpha = v.color.a;
                return o;
            }

            half4 Frag (Varyings i) : SV_Target
            {
                float edge = min(i.border.x, i.border.y); // Meters to the nearest border
                float body = smoothstep(0.0, _Soft, edge) * lerp(1.0, 0.45, saturate(i.border.z / 9.0)); // Soft border, weaker far away
                float start = smoothstep(0.0, 0.8, i.border.z); // No hard tip
                float film = 0.95 + 0.05 * sin(_Time.y * 21.0) * sin(_Time.y * 7.3); // Film flicker
                float bands = 1.0 + 0.08 * sin(i.border.z * 5.0 - _Time.y * 3.0); // Frames going by
                return half4(_BaseColor.rgb, saturate(body * start * film * bands * _BaseColor.a * i.alpha));
            }
            ENDHLSL
        }
    }
}
