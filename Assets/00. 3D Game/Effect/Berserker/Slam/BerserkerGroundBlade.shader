// 광전사 도약 내려찍기 : 땅에 박힌 세로 검기
//  - 모양은 버텍스에서 만든다 : 양 끝이 뾰족한 초승달이고, 솟는 중에도 자라는 끝이 항상 뾰족하다
//    (완성된 모양을 가로로 잘라 보여주면 윗면이 평평하게 뭉툭해 보인다)
//  - uv.x 0 = 바깥 날, 1 = 안쪽 / uv.y 0 = 땅, 1 = 끝 / uv2.x 1 = 밑동의 불꽃 넝쿨, uv2.y = 좌우
//  - _Rise 0→1 자라남, _Fade 0→1 식으면서 안쪽부터 번져 사라지고 검은 윤곽이 마지막에 남는다
Shader "PROJECT3D/BerserkerGroundBlade"
{
    Properties
    {
        [HDR] _EdgeColor ("날", Color) = (7, 5.2, 5, 1)
        [HDR] _GlowColor ("붉은 빛", Color) = (5, 0.1, 0.22, 1)
        [HDR] _TendrilColor ("불꽃 넝쿨", Color) = (5, 0.75, 0.35, 1)
        _InkColor ("먹 (안쪽)", Color) = (0.025, 0, 0.006, 1)
        _Radius ("휘어진 반지름", Float) = 2
        _Width ("가장 넓은 폭", Float) = 1.15
        _Rise ("자라남", Range(0, 1)) = 1
        _Fade ("사라짐", Range(0, 1)) = 0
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/00. 3D Game/Effect/Berserker/BerserkerFxNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor;
                float4 _GlowColor;
                float4 _TendrilColor;
                float4 _InkColor;
                float _Radius;
                float _Width;
                float _Rise;
                float _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float viewDepth : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                float u = input.uv.x, v = input.uv.y;
                float3 position = input.positionOS.xyz;

                if (input.uv2.x < 0.5)
                {
                    // 바깥 날 = 원호. 땅에서 바깥으로 나갔다가 끝은 안쪽으로 말린다
                    const float startAngle = -0.87, endAngle = 1.4;
                    float angle = startAngle + (endAngle - startAngle) * _Rise * v;
                    float width = _Width * pow(saturate(sin(3.14159 * pow(v, 0.72))), 1.15) * lerp(0.45, 1, _Rise); // 양 끝 0
                    position.y = _Radius * (sin(angle) - sin(startAngle)) - sin(angle) * width * u;
                    position.z = _Radius * (cos(angle) - cos(startAngle)) - cos(angle) * width * u;
                    position.x = input.uv2.y * width * 0.28 * u * u; // 안쪽이 좌우로 벌어져 정면에서도 두께가 보인다
                }

                Varyings output;
                output.positionCS = TransformObjectToHClip(position);
                output.uv = float3(input.uv, input.uv2.x);
                output.viewDepth = output.positionCS.w;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float u = input.uv.x, v = input.uv.y;
                float near = smoothstep(1.5, 4.5, input.viewDepth); // 카메라 바로 앞은 화면을 덮지 않게 흐리게
                float heat = 1 - saturate(_Fade * 1.7); // 빛이 먼저 식고 먹이 나중에 사라진다

                if (input.uv.z > 0.5)
                {
                    float strand = smoothstep(0, 0.35, u) * smoothstep(1, 0.65, u);
                    float shown = smoothstep(_Rise, _Rise - 0.1, v * 0.9);
                    return float4(_TendrilColor.rgb * lerp(1.3, 0.35, v), strand * shown * heat * near);
                }

                float streak = FxNoise(float2(u * 10, v * 2)) * 0.55 + FxNoise(float2(u * 27, v * 4)) * 0.45; // 날을 따라 긴 붓 결
                float tip = smoothstep(0.9, 0.5, v); // 끝으로 갈수록 빛이 먹으로 바뀐다

                float core = smoothstep(0.085, 0.035, u) * tip;
                float glow = pow(saturate(1 - u * 2.6), 2) * tip;
                float3 color = _InkColor.rgb + _GlowColor.rgb * glow * lerp(0.03, 1, heat * heat);
                color = lerp(color, _EdgeColor.rgb, core * smoothstep(0.55, 1, heat));

                float ink = saturate((1 - u) * (0.7 + streak * 1.2)); // 안쪽으로 갈수록 결만 남는다
                float alpha = max(ink * ink * (3 - 2 * ink), core);
                float cut = lerp(1.7, -0.1, _Fade);
                alpha *= smoothstep(cut, cut - 0.5, u + streak * 0.35);
                return float4(color, saturate(alpha) * near);
            }
            ENDHLSL
        }
    }
}
