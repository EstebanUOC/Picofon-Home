Shader "Custom/CircleRevealTransition"
{
    Properties
    {
        _Color ("Color", Color) = (0,0,0,1)
        _Radius ("Radius", Range(0, 1.20)) = 0
        _Center ("Center", Vector) = (0.5, 0.5, 0, 0)
    }

    SubShader
    {
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Radius;
                half _Feather;
                half4 _Center;
            CBUFFER_END

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Una capa de estrellas alargadas que pasan hacia la izquierda.
            float Streaks(float2 p, float time, float rows, float speed, float size, float thickness)
            {
                float gridY = p.y * rows;
                float row = floor(gridY);
                float offset = Hash(float2(row, rows));
                float gridX = p.x * 1.4 + time * speed * (0.7 + 0.6 * offset) + offset * 17.0;
                float cell = floor(gridX);

                float visible = step(0.45, Hash(float2(cell, row + rows)));
                float y = abs(frac(gridY) - 0.3 - 0.4 * Hash(float2(cell + 3.0, row)));
                float x = frac(gridX) - 0.08 - 0.35 * Hash(float2(cell + 7.0, row));

                return visible * saturate(x / 0.02) * saturate(1.0 - x / size) * saturate(1.0 - y / thickness);
            }

            // Cielo por el que viaja el cohete: índigo y azul, nebulosas y estrellas.
            float3 Space(float2 uv, float aspect)
            {
                float time = _Time.y;
                float2 p = float2(uv.x * aspect, uv.y);

                float3 color = lerp(float3(0.184, 0.435, 0.659), float3(0.165, 0.110, 0.369), smoothstep(0.0, 1.0, uv.y));

                float cloudA = 0.5 + 0.5 * sin(p.x * 2.1 + time * 0.5 + sin(p.y * 5.0 + time * 0.3) * 1.2);
                float cloudB = 0.5 + 0.5 * sin(p.x * 1.3 - p.y * 4.0 + time * 0.35 + 2.0);
                float band = smoothstep(0.0, 0.5, uv.y) * (1.0 - smoothstep(0.5, 1.0, uv.y));

                color += float3(0.306, 0.659, 0.686) * cloudA * cloudA * 0.28 * band;
                color += float3(1.0, 0.478, 0.541) * cloudB * cloudB * cloudB * 0.20;

                color += float3(0.741, 0.922, 0.980) * Streaks(p, time, 26.0, 0.35, 0.05, 0.10) * 0.55;
                color += Streaks(p, time, 15.0, 0.9, 0.16, 0.075) * 0.8;
                color += float3(1.0, 0.914, 0.659) * Streaks(p, time, 8.0, 2.0, 0.42, 0.05);

                return saturate(color);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - _Center.xy;
                p.x *= _ScreenParams.x / _ScreenParams.y;

                float dist2 = dot(p, p);
                float radius2 = _Radius * _Radius;

                half alpha = step(radius2, dist2);

                return half4(Space(i.uv, _ScreenParams.x / _ScreenParams.y), alpha);
            }
            ENDHLSL
        }
    }
}
