// 검투사 방패 문양 : 돌진 중 앞에 세우는 벽(방패 3장) / 강타 순간 번쩍이는 방패(1장)
//  - 적이 가려지지 않게 속은 옅고 테두리와 문장만 진하다
//  - 정점 색 알파 = 남은 수명 (벽은 메시 색이 1이라 항상 보인다)
Shader "PROJECT3D/GladiatorShield"
{
    Properties
    {
        [HDR] _CoreColor ("심", Color) = (2.6, 2.4, 1.9, 1)
        [HDR] _MidColor ("중간", Color) = (2.2, 1.2, 0.25, 1)
        [HDR] _EdgeColor ("외곽", Color) = (0.4, 0.13, 0.03, 1)
        _FillAlpha ("속 진하기", Range(0, 1)) = 0.22
        [Toggle] _IsWall ("방패 3장 (벽)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/00. 3D Game/Effect/Gladiator/GladiatorFxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float _FillAlpha;
                float _IsWall;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            // 방패 하나. p : 가로 세로 -1 ~ 1. 바깥이면 알파 0
            float4 DrawShield(float2 p)
            {
                // 위는 넓고 아래는 뾰족한 연 모양, 윗변은 가운데와 양 끝이 솟는다
                float halfWidth = p.y > 0 ? 0.92 : 0.92 * sqrt(saturate(1 - pow(abs(p.y), 1.7)));
                float top = 0.84 + 0.12 * abs(cos(p.x * 3.4));
                float inside = min(halfWidth - abs(p.x), top - p.y);

                float rim = FxStep(0, inside) * (1 - FxStep(0.13, inside));
                float rimCore = FxStep(0.035, inside) * (1 - FxStep(0.085, inside));
                float line2 = FxStep(0.2, inside) * (1 - FxStep(0.23, inside));

                // 문장 : 세로 날 + 펼친 날개
                float blade = 0.075 * saturate(1 - abs(p.y + 0.1) / 0.62) - abs(p.x);
                float wingY = 0.22 + abs(p.x) * 0.55;
                float feather = 0.1 * saturate(1 - abs(p.x) / 0.6) + 0.04 * abs(sin(abs(p.x) * 16)) * step(abs(p.x), 0.6);
                float wing = feather - abs(p.y - wingY);
                float emblem = max(FxStep(0, blade), FxStep(0, wing));

                // 비스듬히 훑고 지나가는 빛
                float sweep = frac((p.x * 0.35 + p.y) * 0.3 - _Time.y * 0.9);
                float shine = FxStep(0.86, sweep) * FxStep(0, inside);

                float3 color = lerp(_MidColor.rgb * 0.8, _CoreColor.rgb, saturate(p.y * 0.5 + 0.2));
                float alpha = FxStep(0, inside) * (_FillAlpha * (0.6 + 0.4 * p.y) + shine * 0.18);
                color = lerp(color, _MidColor.rgb, max(line2, emblem));
                alpha = max(alpha, max(line2 * 0.7, emblem * 0.75));
                color = lerp(color, _EdgeColor.rgb, rim);
                color = lerp(color, _CoreColor.rgb, rimCore);
                alpha = max(alpha, rim * 0.95);
                return float4(color, alpha);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                float4 result;

                if (_IsWall > 0.5)
                {
                    // 양옆 방패를 먼저 그리고 가운데 큰 방패로 덮는다
                    float side = p.x < 0 ? -1 : 1;
                    float4 back = DrawShield(float2((p.x - side * 0.66) / 0.36, (p.y + 0.06) / 0.86));
                    float4 front = DrawShield(float2(p.x / 0.42, p.y / 0.98));
                    result = front.a > 0.01 ? front : back;
                }
                else result = DrawShield(p);

                // 수명이 줄면 아래에서 위로 붓 결을 따라 지워진다
                float noise = FxNoise(input.uv * float2(9, 5));
                float remain = input.color.a * 1.5 - (1 - input.uv.y) * 0.3 - noise * 0.2;
                result.a *= FxStep(0.001, remain);
                return result;
            }
            ENDHLSL
        }
    }
}
