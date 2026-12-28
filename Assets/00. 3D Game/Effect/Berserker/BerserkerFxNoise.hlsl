#ifndef PROJECT3D_BERSERKER_FX_NOISE_INCLUDED
#define PROJECT3D_BERSERKER_FX_NOISE_INCLUDED

// 광전사 이펙트 공용 : 붓 결 / 먹 번짐용 노이즈 (0 ~ 1)
float FxHash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

float FxNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(FxHash(i), FxHash(i + float2(1, 0)), f.x), lerp(FxHash(i + float2(0, 1)), FxHash(i + 1), f.x), f.y);
}

#endif
