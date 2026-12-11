Shader "LastFrame/ShallowRiver"
{
    Properties
    {
        _ShallowColor ("Shallow Water Color", Color) = (0.18, 0.48, 0.50, 0.62)
        _DeepTint ("Current Band Tint", Color) = (0.10, 0.30, 0.36, 0.72)
        _StreakColor ("Flow Streak / Foam Color", Color) = (0.82, 0.94, 0.92, 0.85)
        _CausticColor ("Shallow Shimmer Color", Color) = (0.45, 0.76, 0.75, 0.45)
        _FlowDir ("Flow Direction (XZ)", Vector) = (1, 0, 0, 0)
        _FlowSpeed ("Flow Speed", Range(0, 5)) = 0.55
        _Scale ("Pattern Scale", Range(0.1, 3)) = 0.55
        _StreakStrength ("Streak Visibility", Range(0, 1)) = 0.75
        _CausticStrength ("Shallow Shimmer Strength", Range(0, 1)) = 0.45
        _RippleWobble ("Wavy Wobble", Range(0, 1)) = 0.35
        _Alpha ("Overall Opacity", Range(0.1, 1)) = 0.64
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ShallowRiverForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepTint;
                half4 _StreakColor;
                half4 _CausticColor;
                float4 _FlowDir;
                float _FlowSpeed;
                float _Scale;
                half _StreakStrength;
                half _CausticStrength;
                float _RippleWobble;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            // Fast 2D hash for procedural noise (WebGL safe).
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Smooth 2D value noise.
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Vertex shader: passes world position and normal for seamless world-space flow.
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            // Fragment shader: cel-shaded shallow water with directional flow streaks and shimmer.
            half4 frag(Varyings IN) : SV_Target
            {
                float2 dir = _FlowDir.xy;
                float lenSq = dot(dir, dir);
                dir = lenSq > 0.0001 ? normalize(dir) : float2(1.0, 0.0);
                float2 perp = float2(-dir.y, dir.x);

                // Project world XZ onto (along-flow, across-flow) coordinates so all 5 river meshes flow seamlessly.
                float2 xz = IN.positionWS.xz * _Scale;
                float along = dot(xz, dir);
                float across = dot(xz, perp);
                float t = _Time.y * _FlowSpeed;

                // Gentle sinuous wave perpendicular to flow.
                float wobble = sin(along * 1.4 - t * 1.8 + across * 0.9) * _RippleWobble;
                float2 flowUV = float2(along - t, across + wobble);

                // Slow drifting depth/current bands (stylized 2-tone cel band).
                float bandNoise = ValueNoise(float2((along - t * 0.55) * 0.45, across * 1.15));
                half bandMask = (half)smoothstep(0.42, 0.62, bandNoise);
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepTint.rgb, bandMask * 0.65h);

                // Shallow caustic shimmer (two drifting noise layers intersecting, crisp stylized cutoff).
                float c1 = ValueNoise(float2((along - t * 0.50) * 1.1, (across + wobble * 0.5) * 1.4));
                float c2 = ValueNoise(float2((along - t * 0.85) * 1.6 + 11.3, (across - wobble * 0.4) * 1.9 + 4.7));
                half caustic = (half)smoothstep(0.58, 0.72, c1 * c2 * 1.65) * _CausticStrength;
                waterCol = lerp(waterCol, _CausticColor.rgb, caustic);

                // Hand-drawn elongated flow streaks (two speeds for lively directional read).
                float s1 = ValueNoise(float2((flowUV.x) * 0.55, flowUV.y * 3.4));
                float s1Mask = smoothstep(0.68, 0.78, s1) * smoothstep(0.95, 0.82, s1); // Crisp thin ribbon

                float s2 = ValueNoise(float2((along - t * 1.45) * 0.42 + 7.1, (across - wobble * 0.6) * 4.6 + 19.4));
                float s2Mask = smoothstep(0.72, 0.80, s2);

                // Extra bright moving highlight dashes along the flow.
                float dash = ValueNoise(float2((along - t * 1.8) * 0.35 + 31.2, (across + wobble * 0.3) * 5.2 + 8.3));
                float dashMask = smoothstep(0.80, 0.87, dash);

                half streaks = saturate((half)(s1Mask * 0.75 + s2Mask * 0.55 + dashMask * 0.9)) * _StreakStrength;
                waterCol = lerp(waterCol, _StreakColor.rgb, streaks);

                // Subtle scene lighting integration so it fits Set 5's evening/studio lights without glowing neon.
                Light mainLight = GetMainLight();
                half3 ambient = SampleSH(normalize(IN.normalWS));
                half3 sceneTint = clamp(ambient + mainLight.color * 0.45h, half3(0.45h, 0.48h, 0.55h), half3(1.25h, 1.25h, 1.25h));
                waterCol *= sceneTint;

                // Keep top surface readable and slightly more opaque on bright streaks.
                half alpha = saturate(_Alpha + streaks * 0.25h + caustic * 0.08h);
                waterCol = MixFog(waterCol, IN.fogFactor);

                return half4(waterCol, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
