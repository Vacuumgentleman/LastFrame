// Darkness of the boss fight (08/12): covers the screen with the dark and leaves two soft holes, around Ollie and around the boss (BossDarkness).
Shader "LastFrame/UI/Darkness"
{
    Properties
    {
        _Color ("Dark (alpha = strength)", Color) = (0.01, 0.01, 0.03, 0.9)
        _HoleA ("Hole A (x, y, full radius, end radius)", Vector) = (0.5, 0.5, 0.2, 0.5)
        _HoleB ("Hole B (x, y, full radius, end radius)", Vector) = (0.5, 0.5, 0.2, 0.5)
        _Aspect ("Screen width / height", Float) = 1.78
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _HoleA, _HoleB;
            float _Aspect;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy; // 0..1 over the screen
                return o;
            }

            // 0 inside the hole, 1 far from it
            float hole (float2 uv, float4 h)
            {
                float2 d = (uv - h.xy) * float2(_Aspect, 1.0); // In screen heights
                return smoothstep(h.z, h.w, length(d));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return fixed4(_Color.rgb, _Color.a * hole(i.uv, _HoleA) * hole(i.uv, _HoleB));
            }
            ENDCG
        }
    }
}
