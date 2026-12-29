#ifndef PROJECT3D_GLADIATOR_FX_INCLUDED
#define PROJECT3D_GLADIATOR_FX_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// 검투사 이펙트 공용 : 붓 결 노이즈 (0 ~ 1) + 만화처럼 끊어지는 3단 색
float FxHash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

float FxNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(FxHash(i), FxHash(i + float2(1, 0)), f.x), lerp(FxHash(i + float2(0, 1)), FxHash(i + 1), f.x), f.y);
}

// 경계가 딱 끊어지는 선 (화면 1~2픽셀만 부드럽게)
float FxStep(float edge, float value)
{
    float w = max(fwidth(value), 0.002);
    return smoothstep(edge - w, edge + w, value);
}

// power 0 → 1 : 외곽색 → 중간색 → 흰 심
float3 FxTone(float power, float3 edge, float3 mid, float3 core)
{
    float3 color = lerp(edge, mid, FxStep(0.3, power));
    return lerp(color, core, FxStep(0.68, power));
}

#endif
