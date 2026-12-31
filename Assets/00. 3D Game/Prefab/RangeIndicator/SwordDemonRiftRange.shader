// 검귀 Q 범위표시 : 벤 공간(직사각형) 테두리 + 옅은 바탕 + 앞을 가로지르는 사선 하나
//  - 상자를 놓는 방법과 값 이름은 돌진 범위표시와 같다 → DashRangeIndicator 컴포넌트를 그대로 쓴다
Shader "PROJECT3D/SwordDemonRiftRange"
{
    Properties
    {
        _Color ("기본 색 (차오르기 전)", Color) = (1, 1, 1, 0.5)
        _FillColor ("차오르는 색", Color) = (1, 0, 0, 1)
        _BaseOpacity ("차오르기 전 바탕 불투명도", Range(0, 1)) = 0.08
        _FillOpacity ("차오른 곳 바탕 불투명도", Range(0, 1)) = 0.3
        _SideFade ("벽면 숨김 기준 (0 = 끔)", Range(0, 1)) = 0.35
        _Fill ("진행도", Range(0, 1)) = 0
        _Length ("길이 (스크립트가 넣음)", Float) = 5
        _Width ("폭 (스크립트가 넣음)", Float) = 1
        _LayerMask ("그릴 레이어 (스크립트가 넣음)", Integer) = 1024
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SwordDemonRiftRange"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            // 새로 추가 : 스텐실 비트 8이 켜진 픽셀(Player 레이어 몸)은 건너뛴다 (RangeIndicatorExclude.shader 참고)
            Stencil
            {
                Ref 0
                ReadMask 8
                Comp Equal
            }

            HLSLPROGRAM
            #pragma vertex RangeVert
            #pragma fragment Frag
            #pragma target 4.5

            #include "RangeIndicatorCommon.hlsl"


            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FillColor;
                float _BaseOpacity;
                float _FillOpacity;
                float _SideFade;
                float _Fill;
                float _Length;
                float _Width;
                int   _LayerMask;
            CBUFFER_END


            half4 Frag(RangeVaryings input) : SV_Target
            {
                RangeSurface surface = GetRangeSurface(input);
                float upFacing = GetRangeUpFacing(surface); // 화면 미분이라 분기 전에 계산

                // 상자 안의 표면만 + 그릴 레이어만
                float3 p = TransformWorldToObject(surface.positionWS);
                if (any(abs(p) > 0.5)) return 0;
                if (!IsRangeLayer(surface, _LayerMask)) return 0;

                float2 q = p.xz * float2(_Width, _Length); // 중심에서의 거리 (m)
                float2 toEdge = float2(_Width, _Length) * 0.5 - abs(q);
                float edge = min(toEdge.x, toEdge.y);
                float outline = 1 - smoothstep(0.07, 0.11, edge);
                float glow = 0.35 * (1 - smoothstep(0, 1.2, edge)); // 테두리 안쪽으로 번지는 빛

                // 사선 : 베는 방향. 양 끝이 뾰족하다
                float2 lineDir = normalize(float2(_Width, _Length * 0.55));
                float along = dot(q, lineDir) / (0.42 * _Width);
                float across = abs(dot(q, float2(-lineDir.y, lineDir.x)));
                float cut = 1 - smoothstep(0.6, 1, across / max(0.11 * (1 - along * along), 1e-4));
                cut *= step(abs(along), 1);

                half4 color = lerp(_Color, _FillColor, _Fill);
                float alpha = saturate(max(max(outline, cut), glow) + lerp(_BaseOpacity, _FillOpacity, _Fill)) * color.a;

                if (_SideFade > 0.0)
                    alpha *= smoothstep(_SideFade - 0.15, _SideFade + 0.05, upFacing);

                return half4(color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
