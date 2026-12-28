// 광전사 난도질 : 바닥의 베기 영역
//  - 박스 투영으로 실제 바닥에 그린다 (경사에도 붙는다)
//  - 어둡게 가라앉은 원 + 바람개비처럼 도는 붉은 결 + 마지막 타에 테두리에서 터지는 고리
//  - _Open 0→1 펼쳐짐, _Spin 회전(라디안), _Burst 0→1 고리, _Fade 0→1 사라짐 (BerserkerFlurryEffect가 넣는다)
Shader "PROJECT3D/BerserkerFlurryZone"
{
    Properties
    {
        _DarkTint ("가라앉은 바닥 (바닥 색에 곱함)", Color) = (0.3, 0.24, 0.24, 1)
        [HDR] _GlowColor ("붉은 결", Color) = (3.5, 0.08, 0.14, 1)
        [HDR] _HotColor ("고리", Color) = (8, 6, 5.6, 1)
        _LayerMask ("그릴 레이어 (Ground + Obstacle)", Integer) = 3072
        _SideFade ("벽면 숨김 기준", Range(0, 1)) = 0.35
        _Open ("펼쳐짐", Range(0, 1)) = 1
        _Spin ("회전", Float) = 0
        _Burst ("고리", Range(0, 1)) = 0
        _Fade ("사라짐", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            // Player 몸 위에는 안 그린다 (범위표시와 같은 규칙)
            Stencil
            {
                Ref 0
                ReadMask 8
                Comp Equal
            }

            HLSLPROGRAM
            #pragma vertex RangeVert
            #pragma fragment frag
            #pragma target 4.5

            #include "Assets/00. 3D Game/Prefab/RangeIndicator/RangeIndicatorCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #include "Assets/00. 3D Game/Effect/Berserker/BerserkerFxNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DarkTint;
                float4 _GlowColor;
                float4 _HotColor;
                float _SideFade;
                float _Open;
                float _Spin;
                float _Burst;
                float _Fade;
                int _LayerMask;
            CBUFFER_END

            float4 frag(RangeVaryings input) : SV_Target
            {
                RangeSurface surface = GetRangeSurface(input);
                float upFacing = GetRangeUpFacing(surface);
                float3 local = TransformWorldToObject(surface.positionWS);
                if (any(abs(local) > 0.5) || !IsRangeLayer(surface, _LayerMask)) return 0;

                float side = smoothstep(_SideFade - 0.15, _SideFade + 0.05, upFacing);
                float2 p = local.xz * 2; // 중심 0, 판정 가장자리 1
                float r = length(p);
                float inside = smoothstep(_Open, _Open - 0.03, r);

                // 바람개비 결 : 바깥으로 갈수록 휘어 감기는 초승달 5개
                float turn = frac((atan2(p.y, p.x) + r * 2.4 + _Spin) / 6.2831853 * 5);
                float grain = FxNoise(float2(r * 26, turn * 3));
                float petal = smoothstep(0, 0.08, turn) * smoothstep(0.62, 0.1, turn + grain * 0.25) * smoothstep(0.12, 0.4, r) * smoothstep(0.98, 0.7, r);

                float3 ground = SampleSceneColor(surface.uv);
                float3 color = ground * _DarkTint.rgb;
                color = lerp(color, _GlowColor.rgb, petal * 0.09);
                float rim = smoothstep(0.93, 0.975, r) * smoothstep(1, 0.985, r);
                color = lerp(color, _GlowColor.rgb, rim * 0.35);
                float alpha = saturate(0.72 + petal * 0.2 + rim) * inside * (1 - smoothstep(0, 1, _Fade));

                // 마지막 타 고리 : 굵게 터졌다가 바깥 선으로 가늘어진다
                float power = _Burst > 0 ? 1 - _Burst : 0;
                float width = 0.1 * power * power + 0.012;
                float fire = r + (FxNoise(float2(atan2(p.y, p.x) * 9, r * 6 - _Burst * 4)) - 0.5) * 0.12 * power;
                float ring = smoothstep(0.98 - width, 0.97, fire) * smoothstep(1, 0.985, r) * saturate(power * 2);
                float hot = smoothstep(0.98 - width * 0.32, 0.975, fire) * smoothstep(1, 0.985, r) * saturate(power * 1.6 - 0.3) * 0.35;
                color = lerp(color, _GlowColor.rgb, ring);
                color = lerp(color, _HotColor.rgb, hot);
                alpha = max(alpha, ring);
                return float4(color, alpha * side);
            }
            ENDHLSL
        }
    }
}
