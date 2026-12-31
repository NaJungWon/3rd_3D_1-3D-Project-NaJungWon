#ifndef PROJECT3D_SWORD_DEMON_CUT_INCLUDED
#define PROJECT3D_SWORD_DEMON_CUT_INCLUDED

// 검귀 공간 베기 공용 : 공중(SwordDemonSpaceCut) / 지형·몸(SwordDemonSurfaceCut)이 같은 시각으로 움직이게 한다
//  - 시각은 모두 초. SwordDemonSpaceCut.cs가 넣는다
float4 _CutTimes;   // x = 지난 시간, y = 참격 사이 간격, z = 한 줄 긋는 시간, w = 정적이 끝나는 시각 (흰 선이 식는다)
#include "Assets/00. 3D Game/Shader/Env/EnvDither.hlsl"

float4 _BreakTimes; // x = 금이 가는 시간 (자기 폭발 직전까지), y = 첫 폭발, z = 폭발 사이 간격, w = 조각이 사라지는 시간

float4 _NearFade;   // xyz = 플레이어 위치, w = 가장 흐릴 때 값 (0이면 안 씀)

// 플레이어보다 카메라에 가까운 부분은 벽처럼 도트로 흐리게 한다 (플레이어와 몹이 가려지지 않게)
float GetNearFade(float3 positionWS)
{
    float3 cameraWS = GetCameraPositionWS();
    float closer = distance(cameraWS, _NearFade.xyz) - distance(cameraWS, positionWS); // 플레이어보다 몇 m 가까운지
    return smoothstep(0, 1.5, closer) * _NearFade.w;
}

float CutRate(float start, float time) { return saturate((_CutTimes.x - start) / max(time, 0.001)); }

// 긋기 0 → 1
float GetSlash(float index) { return CutRate(index * _CutTimes.y, _CutTimes.z); }

// 금이 간 정도 0 → 1. 참격마다 자기가 폭발하기 직전에 간다 (다 가고 0.05초 멈췄다가 터진다)
float GetCrackRate(float index) { return CutRate(_BreakTimes.y + index * _BreakTimes.z - 0.05 - _BreakTimes.x, _BreakTimes.x); }

// 금 0 → 1 : 세 번에 끊어서 확, 확 뻗는다
float GetCrackGrow(float index)
{
    float rate = GetCrackRate(index) * 3;
    return saturate((floor(rate) + saturate(frac(rate) * 2.5)) / 3);
}

// 이 참격이 깨진 정도 0 → 1
float GetBreak(float index) { return CutRate(_BreakTimes.y + index * _BreakTimes.z, _BreakTimes.w); }

#endif
