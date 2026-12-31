// 검귀 공간 베기 (공중) : 곧은 참격 8줄 → 정적 → 교차점에서 금이 감 → 차례로 깨짐
//  - 메시 하나에 다 들어 있다. uv0.z = 종류, uv0.w = 몇 번째 참격인지
//    0 깨진 뒤의 틈 / 1 금 / 2 두께 있는 공간 조각 / 3 가는 침 / 4 긋는 순간의 흰 획 / 5 남는 참격선 / 6 폭발 줄기 / 7 잔조각
//  - 선(1, 3, 4, 5, 6)은 3D 좌표의 꺾인 선이다. 폭만 카메라 쪽으로 펴서 어느 각도에서도 굵기가 보인다
Shader "PROJECT3D/SwordDemonSpaceCut"
{
    Properties
    {
        [NoScaleOffset] _BrushTex ("붓 획 텍스처", 2D) = "black" {}
        [HDR] _CoreColor ("심 (흰색)", Color) = (3, 3, 3.6, 1)
        [HDR] _RimColor ("테두리 (남보라)", Color) = (0.5, 0.26, 2.3, 1)
        _DeepColor ("외곽 (짙은 남색)", Color) = (0.035, 0.02, 0.16, 1)
        _VoidColor ("틈 안쪽 (검정)", Color) = (0.004, 0.003, 0.012, 1)
        _LineWidth ("참격선 굵기 배율", Range(0.2, 3)) = 1
        _CrackWidth ("금 굵기 배율", Range(0.2, 3)) = 1
        _HairAmount ("실금 양", Range(0, 1)) = 1
        _HairDistance ("실금이 보이는 거리 (m)", Float) = 16
        _Shift ("금이 갔을 때 풍경이 어긋나는 정도", Range(0, 0.08)) = 0.03
        _Shatter ("공간 깨짐(SwordDemonSpaceShatter)과 같이 쓰면 1 : 벤 선을 일찍 지운다", Range(0, 1)) = 0
        _Push ("깨질 때 조각이 밀려나는 거리 (m)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha // 색에 알파를 미리 곱한다
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/00. 3D Game/Effect/SwordDemon/SwordDemonCutCommon.hlsl"

            TEXTURE2D(_BrushTex); SAMPLER(sampler_BrushTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _RimColor;
                float4 _DeepColor;
                float4 _VoidColor;
                float _LineWidth;
                float _CrackWidth;
                float _HairAmount;
                float _HairDistance;
                float _Shift;
                float _Push;
                float _Shatter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 uv   : TEXCOORD0; // 선 : x 길이 방향, y 폭(-1 ~ 1) / 조각 : x 가운데 0 → 가장자리 1, y 옆면 1
                float4 axis : TEXCOORD1; // 선 : xyz 방향, w 반폭(m) / 조각 : xyz 중심, w 조각마다 다른 값
                float4 data : TEXCOORD2; // 선 : x 순서, y 조각 테두리 1, z 실금마다 다른 값, w 실금 1 / 조각 : xyz 밀려나는 방향, w 다른 값
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv    : TEXCOORD0;
                float4 state : TEXCOORD1; // x 깨진 정도, y 금의 나이 / 조각 다른 값, z 조각 다른 값, w 흐림 / 면 밝기
                float nearFade : TEXCOORD2; // 카메라 쪽이라 흐리게 할 정도
            };

            float3 Turn(float3 p, float3 axis, float angle) // axis 둘레로 돌리기
            {
                float s, c;
                sincos(angle, s, c);
                return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1 - c);
            }

            // 선의 폭을 카메라 쪽으로 편다. 멀어도 1픽셀보다 가늘어지지 않고, 대신 옅어진다
            float3 Widen(float3 p, float3 dir, float side, float width, inout float fade)
            {
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 toCamera = cameraOS - p;
                float pixel = length(toCamera) / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y); // 화면 반 픽셀의 크기(m)
                float wide = max(width, pixel);
                fade *= saturate(width / pixel);
                float3 across = cross(dir, toCamera);
                return p + across / max(length(across), 1e-4) * side * wide;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float type = input.uv.z, index = input.uv.w;
                float broken = GetBreak(index);
                float push = 1 - pow(1 - broken, 5); // 확 튀어 나갔다가 느려진다
                float3 p = input.positionOS.xyz;
                float4 state = float4(broken, 0, 0, 1);

                if (type < 0.5) // 틈
                {
                    state.yz = float2(input.axis.w, input.data.w);
                }
                else if (type < 1.5) // 금
                {
                    float age = GetCrackGrow(index) * 1.05 - input.data.x;
                    float hair = input.data.w;
                    float width = input.axis.w * _CrackWidth * saturate(age / 0.12);
                    width *= 1 + 0.5 * smoothstep(0.8, 1, GetCrackRate(index)); // 깨지기 직전 굵어진다
                    if (hair > 0.5)
                    {
                        float distanceWS = distance(TransformObjectToWorld(p), GetCameraPositionWS());
                        width *= step(input.data.z, _HairAmount) * (1 - smoothstep(_HairDistance * 0.6, _HairDistance, distanceWS));
                    }
                    width *= 1 - smoothstep(0.1, input.data.y > 0.5 ? 0.3 : 0.75, broken);
                    p = Widen(p, input.axis.xyz, input.uv.y, width, state.w);
                    state.y = age;
                    state.z = input.data.x;
                }
                else if (type < 2.5) // 두께 있는 조각
                {
                    float visible = smoothstep(0.5, 0.75, GetCrackRate(index));
                    float size = visible * (1 - smoothstep(0.45, 0.95, broken + (input.axis.w - 0.5) * 0.2)); // 조각마다 조금씩 다르게 사라진다
                    float3 axis = normalize(input.data.yzx + 0.01);
                    float3 slip = input.data.xyz * (input.data.w - 0.5) * 0.12 * visible; // 깨지기 전 : 어긋난다
                    p = Turn(p - input.axis.xyz, axis, push * (input.axis.w - 0.5) * 3) * size + input.axis.xyz + input.data.xyz * push * _Push * lerp(0.7, 1.5, input.data.w) + slip;
                    state.yz = float2(input.axis.w, input.data.w);
                    float3 normal = Turn(input.normalOS, axis, push * (input.axis.w - 0.5) * 3);
                    state.w = 0.5 + 0.5 * dot(normal, normalize(float3(0.3, 0.8, -0.5)));
                }
                else if (type < 3.5) // 가는 침
                {
                    float grow = 1 - pow(1 - saturate(broken * 2.4), 4);
                    float tail = smoothstep(0.12, 0.55, broken);
                    state.y = grow;
                    state.z = tail;
                    p = Widen(p, input.axis.xyz, input.uv.y, input.axis.w * (1 - tail) * step(0.001, broken), state.w);
                }
                else if (type < 4.5) // 긋는 순간의 흰 획
                {
                    float slash = GetSlash(index);
                    float thin = CutRate(index * _CutTimes.y + _CutTimes.z, 0.10);
                    state.y = slash;
                    state.z = thin;
                    p = Widen(p, input.axis.xyz, input.uv.y, input.axis.w * _LineWidth * (1 - thin) * step(0.001, slash), state.w);
                }
                else if (type > 6.5) // 잔조각 : 깨지는 순간에만 나와서 멀리 튄다
                {
                    float size = step(0.001, broken) * (1 - smoothstep(0.3, 0.9, broken + (input.axis.w - 0.5) * 0.3));
                    size *= lerp(1, smoothstep(0.03, 0.2, broken), _Shatter); // 벌어진 안쪽 한가운데에는 보이지 않게, 튀어 나간 뒤에 나타난다
                    float3 axis = normalize(input.data.zxy + 0.01);
                    float angle = push * (input.axis.w - 0.5) * 12;
                    p = Turn(p - input.axis.xyz, axis, angle) * size + input.axis.xyz + input.data.xyz * push * _Push;
                    state.y = input.axis.w;
                    state.w = 0.5 + 0.5 * dot(Turn(input.normalOS, axis, angle), normalize(float3(0.3, 0.8, -0.5)));
                }
                else if (type > 5.5) // 폭발 줄기 : 참격선에서 바깥으로 뿜고, 뿌리부터 찢어지며 사라진다
                {
                    float grow = 1 - pow(1 - saturate(broken * 5), 3);
                    state.y = smoothstep(0.12, 0.6, broken);
                    state.z = input.data.x;
                    p = input.data.yzw + (p - input.data.yzw) * grow * _Push;
                    p = Widen(p, input.axis.xyz, input.uv.y, input.axis.w * grow * step(0.001, broken) * (1 - state.y * 0.4), state.w);
                }
                else // 남는 참격선
                {
                    float width = input.axis.w * _LineWidth * (1 + 0.8 * GetCrackGrow(index)) * (1 - smoothstep(0.35, 1, broken));
                    width *= 1 - _Shatter * smoothstep(0, 0.35, GetCrackRate(index)); // 선이 그대로 벌어지는 틈으로 바뀐다
                    state.y = GetSlash(index);
                    p = Widen(p, input.axis.xyz, input.uv.y, width, state.w);
                }

                output.positionCS = TransformObjectToHClip(p);
                output.nearFade = GetNearFade(TransformObjectToWorld(p));
                output.uv = input.uv;
                output.state = state;
                return output;
            }

            // 선 색 : 안쪽 검정 + 얇은 남보라 테두리. hot 1이면 흰색
            float3 GetLineColor(float side, float hot)
            {
                float rim = smoothstep(0.5, 0.66, abs(side));
                float3 color = lerp(_VoidColor.rgb, _RimColor.rgb, rim);
                color = lerp(color, _RimColor.rgb, saturate(hot * 2)); // 검정 → 남보라 → 흰색 (바로 섞으면 회색이 된다)
                return lerp(color, _CoreColor.rgb, saturate(hot * 2 - 1));
            }

            float4 frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float type = input.uv.z;
                DitherClip(input.positionCS, input.nearFade);
                float broken = input.state.x;
                float edge = 1 - smoothstep(0.85, 1, abs(input.uv.y)); // 선 가장자리

                if (type < 0.5) // 틈 : 열렸다가 가운데로 닫힌다
                {
                    float close = smoothstep(0.45, 1, broken);
                    float size = saturate(broken * 8) * (1 - close);
                    float a = step(0.001, broken) * smoothstep(size, size - 0.02, input.uv.x);
                    float rim = smoothstep(size - 0.10, size - 0.05, input.uv.x);
                    float3 color = lerp(_VoidColor.rgb, _DeepColor.rgb, input.state.y * 0.5);
                    color = lerp(color, lerp(_CoreColor.rgb, _RimColor.rgb, smoothstep(0.1, 0.3, broken)), rim);
                    return float4(color * a, a);
                }

                if (type < 1.5) // 금
                {
                    float fresh = 1 - saturate(input.state.y / 0.3);
                    float wave = broken - input.state.z * 0.2;
                    float flash = smoothstep(0, 0.02, wave) * (1 - smoothstep(0.06, 0.18, wave)); // 폭발 빛이 금을 타고 번진다
                    float a = edge * step(0.001, input.state.y) * input.state.w;
                    return float4(GetLineColor(input.uv.y, max(fresh, flash)) * a, a);
                }

                if (type < 2.5) // 조각 : 어긋난 뒤쪽 풍경, 면마다 밝기가 다르다
                {
                    clip(isFront ? 1 : -1); // 앞을 보는 면만 (뒤쪽 면이 비쳐 겹치지 않게)
                    float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                    float2 shift = (input.state.yz - 0.5) * 2 * (_Shift + 0.04 * broken);
                    float3 color = SampleSceneColor(saturate(screenUV + shift)) * (0.62 + 0.55 * input.state.w);
                    float side = input.uv.y;
                    color = lerp(color, color * 0.45 + _DeepColor.rgb, side); // 옆면은 어둡게
                    color = lerp(color, _DeepColor.rgb * 1.5, smoothstep(0.08, 0.6, broken) * 0.75); // 날아가며 어두워진다
                    float rim = smoothstep(0.88, 0.93, input.uv.x) * (1 - side) * saturate(broken * 10);
                    color = lerp(color, lerp(_CoreColor.rgb, _RimColor.rgb, smoothstep(0.06, 0.22, broken)), rim); // 테두리 : 터질 때 희고 곧 남보라
                    return float4(color, 1);
                }

                if (type < 3.5) // 가는 침
                {
                    float a = edge * step(input.state.z, input.uv.x) * step(input.uv.x, input.state.y) * input.state.w;
                    return float4(lerp(_CoreColor.rgb, _RimColor.rgb, input.uv.x) * a, a);
                }

                if (type < 4.5) // 흰 획
                {
                    float ink = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(input.uv.x, input.uv.y * 0.5 + 0.5)).r;
                    float a = smoothstep(0.1, 0.25, ink) * step(input.uv.x, input.state.y) * input.state.w;
                    float3 color = lerp(_RimColor.rgb, _CoreColor.rgb, smoothstep(0.55, 0.75, ink));
                    return float4(color * a, a);
                }

                if (type > 6.5) // 잔조각 : 남보라 → 검정, 면마다 밝기가 다르다
                {
                    clip(isFront ? 1 : -1);
                    float3 color = lerp(_DeepColor.rgb, _RimColor.rgb, input.state.w * input.state.w * 0.9);
                    color = lerp(_CoreColor.rgb, color, smoothstep(0.03, 0.16, broken));
                    return float4(color, 1);
                }

                if (type > 5.5) // 폭발 줄기 : 붓 획 모양. 안은 검고 가장자리만 남보라, 터지는 순간은 흰색
                {
                    float along = input.uv.x;
                    float taper = (1 - along * along) * smoothstep(0, 0.08, along); // 뿌리와 끝이 뾰족하다
                    float ink = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(along * 0.6 + input.state.z * 0.4, input.uv.y * 0.5 + 0.5)).r;
                    float body = taper - abs(input.uv.y) * 0.75 + (ink - 0.5) * 0.35; // 0보다 크면 줄기 안쪽
                    float torn = input.state.y * 1.3 - along * 0.35;                  // 뿌리 쪽부터 찢어진다
                    float inside = body - max(torn, 0);
                    float a = smoothstep(0, 0.04, inside) * input.state.w;
                    float3 color = lerp(_RimColor.rgb, _VoidColor.rgb, smoothstep(0.05, 0.14, inside));
                    // 터지는 순간의 흰 심 : 검정과 섞으면 회색이 되므로, 폭이 좁아지며 사라지게 한다
                    float cool = smoothstep(0.03, 0.2, broken + along * 0.04);
                    color = lerp(color, _CoreColor.rgb, smoothstep(0, 0.05, inside - lerp(0.08, 1.1, cool)));
                    return float4(color * a, a);
                }

                // 남는 참격선 : 정적 동안 하얗게 남았다가, 금이 가기 시작하면 검게 벌어진다
                {
                    float cool = CutRate(_CutTimes.w - 0.05, 0.08);
                    float flash = smoothstep(0, 0.02, broken) * (1 - smoothstep(0.06, 0.16, broken));
                    float a = edge * step(input.uv.x, input.state.y) * step(0.001, input.state.y) * input.state.w;
                    return float4(GetLineColor(input.uv.y, max(1 - cool, flash)) * a, a);
                }
            }
            ENDHLSL
        }
    }
}
