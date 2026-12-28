// 광전사 도약 내려찍기 : 땅이 갈라진 자국
//  - 보스 탄 자국(BossBurnScar)과 같은 박스 투영 : 상자 안 실제 바닥 표면에 그려서 경사 / 울퉁불퉁한 땅에도 붙는다
//  - 검게 꺼진 땅 + 갈라진 틈(붉은 빛, 가장 뜨거운 곳은 흰색) + 착지 순간 퍼지는 충격파 고리
//  - _Open 0→1 가운데에서 바깥으로 갈라짐, _Heat 1→0 틈 불빛이 식음, _Fade 0→1 사라짐 (BerserkerGroundCrack이 넣는다)
Shader "PROJECT3D/BerserkerGroundCrack"
{
    Properties
    {
        [NoScaleOffset] _MaskTex ("균열 (R 방사 균열 · G 조각 틈)", 2D) = "black" {}
        _CellScale ("조각 틈 반복 수", Range(0.5, 4)) = 1.6
        _DarkTint ("꺼진 땅 (바닥 색에 곱함)", Color) = (0.16, 0.12, 0.12, 1)
        [HDR] _GlowColor ("틈 불빛", Color) = (5, 0.12, 0.2, 1)
        [HDR] _HotColor ("가장 뜨거운 곳", Color) = (6, 5, 4.6, 1)
        _LayerMask ("그릴 레이어 (Ground + Obstacle)", Integer) = 3072
        _SideFade ("벽면 숨김 기준", Range(0, 1)) = 0.35
        _Open ("갈라짐", Range(0, 1)) = 1
        _Heat ("불빛", Range(0, 1)) = 1
        _Ring ("충격파", Range(0, 1)) = 1
        _Fade ("사라짐", Range(0, 1)) = 0
        _Angle ("회전 (라디안)", Float) = 0
        _RayLength ("검기 빛줄기 길이", Range(0, 1)) = 0
        _SmallRate ("작은 검기 거리 비율", Range(0, 1)) = 0.78
        _RayCount ("빛줄기 수 (검기 수)", Integer) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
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

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DarkTint;
                float4 _GlowColor;
                float4 _HotColor;
                float _CellScale;
                float _SideFade;
                float _Open;
                float _Heat;
                float _Ring;
                float _Fade;
                float _Angle;
                float _RayLength;
                int _RayCount;
                float _SmallRate;
                int _LayerMask;
            CBUFFER_END

            float4 frag(RangeVaryings input) : SV_Target
            {
                RangeSurface surface = GetRangeSurface(input);
                float upFacing = GetRangeUpFacing(surface);
                float3 local = TransformWorldToObject(surface.positionWS);
                if (any(abs(local) > 0.5) || !IsRangeLayer(surface, _LayerMask)) return 0;

                float side = smoothstep(_SideFade - 0.15, _SideFade + 0.05, upFacing);
                float heightFade = smoothstep(0.5, 0.4, abs(local.y));

                float2 p = local.xz * 2; // 중심 0, 판정 가장자리 1
                float s = sin(_Angle), c = cos(_Angle);
                float2 q = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                float r = length(p);

                float big  = SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, q * 0.5 + 0.5, 0).r;
                float cell = SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, q * 0.5 * _CellScale, 0).g;

                // 갈라진 영역 : 가장자리가 조각 모양으로 들쭉날쭉하게
                float rough = r + (cell - 0.35) * 0.22;
                float area = smoothstep(0.86, 0.62, rough);
                float opened = smoothstep(_Open * 1.15, _Open * 1.15 - 0.2, r);

                float crack = saturate(max(big * 1.3, cell * area)) * opened;
                float3 ground = SampleSceneColor(surface.uv);
                float3 color = ground * lerp(1, _DarkTint.rgb, saturate(area * 0.85 + crack));

                // 틈 : 식으면 검은 틈으로 남는다. 가운데가 가장 늦게 식는다
                float heat = saturate(_Heat * 1.5 - r * 0.5);
                float hot = smoothstep(0.75, 1, crack) * smoothstep(0.55, 0.05, r) * heat;
                color = lerp(color, 0, crack * 0.8);
                color += (_GlowColor.rgb * crack * crack + _HotColor.rgb * hot) * heat;
                float alpha = saturate(area * 0.9 + crack) * opened;

                // 충격파 고리 : 흰 앞쪽 + 붉은 꼬리
                float front = _Ring;
                float ring = smoothstep(front - 0.22, front, r) * step(r, front) * (1 - _Ring);
                float edge = smoothstep(front - 0.045, front, r) * step(r, front) * (1 - _Ring);
                color = lerp(color, 0, saturate(ring * 1.5) * 0.9); // 바닥의 초록이 비쳐 주황으로 보이지 않게
                color += _GlowColor.rgb * ring * ring * 0.8 + _HotColor.rgb * edge * 0.5;
                alpha = max(alpha, smoothstep(0, 0.25, ring));

                // 중심에서 검기 발밑까지 이어지는 빛줄기 (검기는 상자 forward에서 반 칸 돌아간 방향부터 고르게)
                float stepAngle = 6.2831853 / _RayCount;
                float rayAngle = (frac(atan2(p.x, p.y) / stepAngle) - 0.5) * stepAngle;
                float rayId = floor(atan2(p.x, p.y) / stepAngle);
                float rayLength = _RayLength * (frac(rayId * 0.5) < 0.25 ? 1 : _SmallRate);            // 큰 검기 / 작은 검기 번갈아
                float bend = sin(r * 19 + rayId * 5) * 0.007 + sin(r * 47 + rayId * 11) * 0.004;       // 갈라지며 뻗은 듯 삐뚤하게
                float raySide = abs(sin(rayAngle) * r + bend * smoothstep(0, 0.2, r));
                float thin = lerp(1, 0.3, saturate(r / max(rayLength, 0.01)));                         // 끝으로 갈수록 가늘게
                float rayMask = smoothstep(rayLength, rayLength - 0.04, r) * saturate(_Heat * 1.6);
                float rayGlow = smoothstep(0.034 * thin, 0.0, raySide) * rayMask;
                float rayCore = smoothstep(0.012 * thin, 0.003, raySide) * rayMask;
                color = lerp(color, _GlowColor.rgb, rayGlow);
                color = lerp(color, _HotColor.rgb, rayCore);
                alpha = saturate(alpha + rayGlow);

                float keep = 1 - smoothstep(0, 1, _Fade);
                return float4(color, alpha * keep * side * heightFade * smoothstep(1, 0.96, r));
            }
            ENDHLSL
        }
    }
}
