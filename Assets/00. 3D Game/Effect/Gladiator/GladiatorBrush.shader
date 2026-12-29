// 검투사 붓질 이펙트 (베기 / 가시 / 먼지). 파티클 전용
//  - 파티클 색의 알파 = 남은 수명 (1 → 0). 투명해지는 대신 붓 결을 따라 갈라지며 사라진다
//  - uv.x = 획 방향, uv.y = 획 폭
Shader "PROJECT3D/GladiatorBrush"
{
    Properties
    {
        [HDR] _CoreColor ("심", Color) = (2.6, 2.4, 1.9, 1)
        [HDR] _MidColor ("중간", Color) = (2.2, 1.2, 0.25, 1)
        [HDR] _EdgeColor ("외곽", Color) = (0.4, 0.13, 0.03, 1)
        [Enum(Slash, 0, Spike, 1, Puff, 2)] _Shape ("모양", Float) = 0
        _Sweep ("획이 그어지는 빠르기 (0 = 한 번에 보임)", Float) = 3
        _Streak ("붓 결 (획 방향, 폭 방향)", Vector) = (3, 14, 0, 0)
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
                float4 _Streak;
                float _Shape;
                float _Sweep;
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

            float4 frag(Varyings input) : SV_Target
            {
                float u = input.uv.x, v = input.uv.y;
                float age = 1 - input.color.a;
                float noise = FxNoise(input.uv * _Streak.xy) * 0.6 + FxNoise(input.uv * _Streak.xy * 2.3 + 7) * 0.4;
                float power, cut;

                if (_Shape < 0.5) // 베기 : 바깥 날(v = 1)이 밝고 안쪽은 결만 남는다
                {
                    float head = _Sweep > 0 ? saturate(age * _Sweep) * 1.1 : 1.1;
                    float ends = smoothstep(0, 0.3, u) * smoothstep(0, 0.12, head - u) * smoothstep(1, 0.86, u);
                    power = pow(saturate(v), 1.3) * (0.45 + 0.55 * ends) - (1 - noise) * (1 - v) * 1.1;
                    power -= saturate(age * 1.7 - 0.7) * (1.3 - v * 0.4 + noise * 0.4);
                    power *= step(0.01, ends) * step(v, 0.995);
                    cut = 0.1 + (1 - ends) * 0.55;
                }
                else if (_Shape < 1.5) // 가시 : 가운데가 밝고 끝이 뾰족
                {
                    float side = 1 - abs(v * 2 - 1);
                    power = side * 1.15 - (1 - noise) * 0.3 - saturate(age * 1.5 - 0.5) * (0.5 + u * 0.8);
                    cut = 0.12;
                }
                else // 먼지 : 뭉게뭉게 둥근 덩어리. 가운데부터 뚫리며 사라진다
                {
                    float2 p = input.uv * 2 - 1;
                    float angle = atan2(p.y, p.x);
                    float bump = 0.8 + 0.14 * abs(sin(angle * 2.5 + input.color.r * 9)) + 0.06 * noise;
                    float r = length(p) / bump;
                    float hole = length(p + float2(0.75, -0.75)) - age * age * 2.1; // 한쪽 옆부터 파먹힌다
                    power = saturate((1 - r) * 1.4 + (p.y - p.x) * 0.25);
                    cut = 0;
                    clip(min(1 - r, hole));
                }

                float alpha = FxStep(cut, power);
                clip(alpha - 0.01);
                return float4(FxTone(power, _EdgeColor.rgb, _MidColor.rgb, _CoreColor.rgb), alpha);
            }
            ENDHLSL
        }
    }
}
