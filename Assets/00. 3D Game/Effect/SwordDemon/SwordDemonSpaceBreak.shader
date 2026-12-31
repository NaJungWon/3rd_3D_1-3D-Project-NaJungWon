// 검귀 E 2차 / Q 공용 : 빗금이 그어지고 → 주변으로 금이 번지고 → 공간이 조각으로 깨져 튀어나가고 → 빈자리에 허무 공간이 드러났다가 → 조각이 하나씩 되돌아와 닫힌다
//  - 조각과 금의 자리는 메시에 미리 정해 두었다 (E와 Q는 메시가 다르다). 여기서는 언제 어떻게 움직일지만 정한다
//  - 조각은 자기가 있던 자리의 풍경을 들고 움직인다 → 배경과 몹이 깨져 보인다
//  - 판은 가운데가 카메라 쪽으로 볼록하게 휘어 있다 → 연출 중에 옆에서 봐도 얇은 종이처럼 보이지 않는다
//  - n번째로 깨지는 조각이 다 떨어져 나간 순간 = n번째 폭발 데미지
//  - uv0 = (조각 중심 xy, 떨어지는 순서 0 ~ 1 (2는 안 떨어짐), 종류 0 안쪽 공간 / 1 판 / 2 금 / 3 벽 / 4 튀어나가는 조각 / 5 빗금 / 6 깊은 곳에 떠 있는 조각)
//  - uv1 = (밀리는 양 xy (4는 날아가는 속도), 조각마다 다른 값, 중심에서 떨어진 정도 0 ~ 1)
//  - uv2 = (가운데 0 ~ 가장자리 1 또는 폭 -1 ~ 1, 길이 0 ~ 1, 금이 번지는 순서, 흔들리는 정도)
//  - 벽은 구멍 테두리에서 안쪽으로 파고드는 깨진 단면이다. 벽과 떠 있는 조각은 실제로 뒤쪽에 있다 → 카메라가 움직이면 깊이가 느껴진다
//  - uv3 = 금 (폭 방향 xy, 먼저 떨어지는 쪽의 순서, -) / 벽 (안쪽 방향 xy, 먼저 떨어지는 쪽의 순서, 다른 값) / 떠 있는 조각 (회전축 xy, 깊이, 회전 속도) / 튀어나가는 조각 (회전축 xy, 카메라 쪽 속도, 회전 속도)
Shader "PROJECT3D/SwordDemonSpaceBreak"
{
    Properties
    {
        [HDR] _CoreColor ("심 (흰색)", Color) = (3, 3, 3.6, 1)
        [HDR] _GlowColor ("빛 (남보라)", Color) = (0.62, 0.3, 2.6, 1)
        _DeepColor ("안쪽 깊은 곳 (짙은 남색)", Color) = (0.03, 0.012, 0.14, 1)
        _Tint ("터지기 전 공간이 가라앉는 색 (풍경에 곱함)", Color) = (0.62, 0.6, 0.85, 1)
        _Pull ("깊이만 카메라 쪽으로 당기는 거리 (m)", Float) = 1.2
        _WallDepth ("벽이 파고드는 깊이 (m)", Float) = 2.6
        _Bend ("판이 휘어진 정도", Float) = 0.07
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            // Player 몸 위에는 안 그린다 (범위표시와 같은 규칙)
            Stencil
            {
                Ref 0
                ReadMask 8
                Comp Equal
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/00. 3D Game/Shader/Env/EnvDither.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _GlowColor;
                float4 _DeepColor;
                float4 _Tint;
                float _Pull;
                float _Bend;
                float _WallDepth;
            CBUFFER_END

            // SwordDemonSpaceBreak.cs / SwordDemonSpaceRift.cs가 넣는다 (초)
            float4 _Times;        // x 지난 시간, y 첫 폭발, z 폭발 사이 간격, w 닫히기 시작하는 시각
            float4 _StepTimes;    // x 빗금을 다 긋는 시각, y 한 번 깨지는 데 걸리는 시간, z 닫히는 시간, w 깨지는 횟수
            float4 _CrackTimes;   // x 금이 번지기 시작하는 시각, y 다 번진 시각
            float _GroundHeight;  // 중심 아래 바닥 높이

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 uv3 : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv     : TEXCOORD0; // xy uv2의 xy, z 조각마다 다른 값, w 중심에서 떨어진 정도
                float4 source : TEXCOORD1; // xy 닫혔을 때의 화면 위치, z 종류마다 다른 진행 정도, w 종류
                float4 sheet  : TEXCOORD2; // xy 시트 좌표 (m), zw 카메라가 비껴 있는 정도 (부스러기 시차)
                float3 other  : TEXCOORD3; // x 카메라까지 거리, y 뜨거운 정도 (깨지는 순간 1), z 조각이 기운 정도
            };

            float Hash(float value) { return frac(sin(value * 12.9898 + 4.1414) * 43758.5453); }
            float EaseOut(float rate) { rate = 1 - saturate(rate); return 1 - rate * rate * rate; }

            float GetLast() { return _Times.y + _Times.z * (_StepTimes.w - 1); }

            // 이 순서의 조각이 떨어지기 시작하는 시각
            float GetFall(float order) { return _Times.y + _Times.z * order * (_StepTimes.w - 1) - _StepTimes.y; }

            // 닫힌 정도 0 → 1 (조각마다 조금씩 다르게)
            float GetClose(float random)
            {
                float rate = saturate((_Times.x - _Times.w - random * 0.08) / _StepTimes.z);
                return rate * rate * (3 - 2 * rate);
            }

            // 지금 진행 중인 폭발 번호
            float GetStep() { return clamp(floor((_Times.x - GetFall(0)) / max(_Times.z, 0.001)), 0, _StepTimes.w - 1); }

            // 빗금 양옆이 밀린 정도 : 폭발할 때마다 덜컥덜컥 벌어지고, 마지막에 가장 크게 벌어진다
            float GetPush()
            {
                if (_Times.x < GetFall(0)) return 0;
                float step = GetStep();
                float rate = EaseOut((_Times.x - GetFall(0) - step * _Times.z) / _StepTimes.y);
                float before = 0.5 * step / _StepTimes.w;
                float after = step > _StepTimes.w - 1.5 ? 1 : 0.5 * (step + 1) / _StepTimes.w;
                return lerp(before, after, rate);
            }

            // 폭발할 때마다 판이 튀었다가 가라앉는다
            float GetJolt()
            {
                if (_Times.x < GetFall(0)) return 0;
                return exp(-(_Times.x - GetFall(0) - GetStep() * _Times.z) * 16);
            }

            // 금이 이 자리까지 번지는 시각 : 빗금 가까이부터 바깥으로
            float GetCrackTime(float order)
            {
                return lerp(_CrackTimes.x, _CrackTimes.y, order);
            }

            float2 GetScreenUV(float3 positionWS)
            {
                float4 screen = ComputeScreenPos(TransformWorldToHClip(positionWS));
                return screen.xy / screen.w;
            }

            // 시트 좌표 → 휘어진 판 위의 자리
            float3 Bend(float2 q) { return float3(q, dot(q, q) * _Bend); }

            // 판이 움직인 자리 : 빗금 양옆으로 밀림 + 금이 간 뒤 살짝 어긋남 + 폭발할 때마다 튐
            float2 MovePlate(float2 q, float2 center, float2 push, float random, float crackOrder, float shake)
            {
                float cracked = smoothstep(0, 0.1, _Times.x - GetCrackTime(crackOrder));
                float2 side = float2(Hash(random), Hash(random + 3.7)) - 0.5;
                float turn = (Hash(random + 7.1) - 0.5) * (0.1 + 0.25 * GetJolt()) * cracked * shake;
                float2 local = q - center;
                float2 move = push * GetPush() + side * (0.07 + 0.16 * GetJolt()) * cracked * shake;
                move += float2(-local.y, local.x) * turn;
                return q + move * (1 - GetClose(random));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float type = input.uv0.w;
                float2 q = input.positionOS.xy;
                float2 center = input.uv0.xy;
                float order = input.uv0.z;
                float random = input.uv1.z;
                float time = _Times.x;
                float fall = GetFall(order);
                float hot = 1 - smoothstep(0, 0.22, time - fall - _StepTimes.y * 0.5);
                float rate = 1;
                float tilt = 0;
                float depth = 0; // 판보다 뒤로 들어간 거리
                float3 p = Bend(q);

                if (type > 0.5 && type < 1.5) // 판 : 자기 차례에 떨어져 사라지고, 닫힐 때 바깥쪽부터 제자리에서 다시 채워진다
                {
                    float2 moved = MovePlate(q, center, input.uv1.xy, random, input.uv2.z, input.uv2.w);
                    if (order < 1.5 && time > fall)
                    {
                        float back = _Times.w + (1 - order) * _StepTimes.z * 0.25 + random * _StepTimes.z * 0.3;
                        rate = EaseOut((time - back) / (_StepTimes.z * 0.45));
                        moved = lerp(center, moved, rate);
                    }
                    p = Bend(moved);
                }
                else if (type > 1.5 && type < 2.5) // 금 : 한쪽 조각이 떨어지면 그 자리는 깨진 단면이 되어 굵게 빛난다
                {
                    float opened = input.uv3.z < 1.5 ? step(GetFall(input.uv3.z), time) : 0;
                    float gone = order < 1.5 ? step(fall, time) : 0;
                    float broken = GetFall(min(input.uv3.z, 1));
                    float grow = saturate((time - min(GetCrackTime(input.uv2.z), broken - 0.05)) / 0.05);
                    hot = max(1 - smoothstep(0.03, 0.2, time - broken), 0) * opened;
                    float fresh = 1 - smoothstep(0.02, 0.16, time - GetCrackTime(input.uv2.z)); // 금은 희게 번쩍 가고 남보라로 식는다
                    hot = max(hot, fresh * (1 - opened));
                    float width = lerp(0.8, 1.35, opened) * (1 + hot * 0.8) * (1 - gone) * (1 - GetClose(random));
                    p = Bend(MovePlate(q, center, input.uv1.xy, random, input.uv3.w, input.uv2.w) + input.uv3.xy * input.uv2.x * width);
                    rate = grow;
                }
                else if (type > 2.5 && type < 3.5) // 벽 : 테두리는 판을 따라 움직이고, 반대쪽은 안쪽 깊은 곳에 있다
                {
                    float opened = step(GetFall(input.uv3.z), time) * (order < 1.5 ? 1 - step(fall, time) : 1);
                    float dig = EaseOut((time - GetFall(input.uv3.z)) / 0.14) * (1 - GetClose(random)); // 깨지는 순간 안쪽으로 쑥 파인다
                    float2 moved = MovePlate(q, center, input.uv1.xy, random, input.uv2.z, input.uv2.w);
                    depth = input.uv2.x * _WallDepth * dig * lerp(0.7, 1.3, input.uv3.w);
                    p = Bend(moved + input.uv3.xy * input.uv2.x * dig) + float3(0, 0, depth);
                    rate = opened * dig;
                    hot = 1 - smoothstep(0.03, 0.3, time - GetFall(input.uv3.z));
                    tilt = dot(normalize(input.uv3.xy + 0.0001), normalize(float2(0.45, 0.9))); // 안쪽을 보는 방향 : 위를 보는 면이 밝다
                }
                else if (type > 5.5) // 깊은 곳에 떠 있는 조각 : 천천히 돌며 떠다닌다
                {
                    float angle = input.uv3.w * time + random * 6;
                    float3 axis = float3(input.uv3.xy, 0);
                    float3 local = float3(q - center, 0);
                    local = local * cos(angle) + cross(axis, local) * sin(angle) + axis * dot(axis, local) * (1 - cos(angle));
                    float dig = EaseOut((time - GetFall(0)) / 0.3);
                    depth = input.uv3.z * lerp(0.2, 1, dig);
                    p = Bend(center) + local + float3(0, 0, depth);
                    rate = 1 - GetClose(0);
                    tilt = sin(angle);
                }
                else if (type > 3.5 && type < 4.5) // 튀어나가는 조각 : 빙글 돌며 날아가다 작아져 사라진다
                {
                    float age = time - fall;
                    float life = 0.32 + random * 0.3;
                    rate = saturate(age / life);
                    float size = (1 - rate * rate) * step(0, age);
                    float angle = input.uv3.w * age;
                    float3 axis = float3(input.uv3.xy, 0);
                    float3 local = float3(q - center, 0) * size;
                    local = local * cos(angle) + cross(axis, local) * sin(angle) + axis * dot(axis, local) * (1 - cos(angle)); // 축을 중심으로 돌리기
                    float fly = (1 - exp(-age * 5)) / 5 * 6;
                    p = Bend(center) + local + float3(input.uv1.xy, -input.uv3.z) * fly;
                    p.y -= 2.5 * age * age;
                    tilt = sin(angle);
                }

                float3 positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.source = float4(GetScreenUV(TransformObjectToWorld(Bend(q))), rate, type);
                output.uv = float4(input.uv2.xy, type > 4.5 && type < 5.5 ? order : random, input.uv1.w);
                if (type > 2.5 && type < 3.5) output.uv.y = input.uv3.w;
                if (type > 5.5) output.uv.y = input.uv3.z;
                output.sheet = float4(p.xy, TransformWorldToObject(GetCameraPositionWS()).xy);
                output.other.yz = float2(hot, type > 4.5 && type < 5.5 ? input.uv2.z : tilt);

                // 깊이 : 화면에 보이는 자리는 그대로 두고 카메라 쪽으로 당긴다 → 땅에 묻힌 아래쪽도 땅 위에 있는 것처럼 보인다
                float3 viewWS = GetCameraPositionWS() - positionWS;
                float viewDistance = length(viewWS);
                float rise = saturate((_GroundHeight + 0.15 - positionWS.y) / max(viewWS.y, 0.01));
                float pull = min(rise * viewDistance + _Pull + depth, viewDistance * 0.8);
                float4 pulledCS = TransformWorldToHClip(positionWS + viewWS / viewDistance * pull);
                output.positionCS.z = pulledCS.z / pulledCS.w * output.positionCS.w;
                output.other.x = viewDistance;
                return output;
            }

            // 안쪽 : 끝이 없는 검은 허무. 아주 작은 부스러기만 깊이마다 따로 밀리며 떠 있다
            float3 GetVoid(float2 q, float2 cameraOffset, float viewDistance)
            {
                float3 color = _DeepColor.rgb * 0.25;
                for (int i = 0; i < 3; i++)
                {
                    float depth = 2 + i * 4;
                    float2 r = (q + (q - cameraOffset) * depth / max(viewDistance, 1)) * (1.5 + i * 0.4);
                    float2 cell = floor(r);
                    float random = Hash(cell.x * 1.7 + cell.y * 31.3 + i * 5.1);
                    float2 spot = 0.2 + 0.6 * float2(Hash(random * 17.1), Hash(random * 41.7));
                    float size = 0.02 + 0.05 * Hash(random * 7.7);
                    float2 offset = abs(frac(r) - spot);
                    color += _GlowColor.rgb * step(offset.x + offset.y * 0.6, size) * step(0.55, random) * (0.5 - i * 0.14);
                }
                return color;
            }

            // 닫혔을 때 이 자리에 보이던 풍경
            float3 GetScenery(Varyings input)
            {
                float2 source = saturate(input.source.xy);
                // 시트보다 앞에 있는 것(플레이어 등)은 끌어오지 않는다
                if (LinearEyeDepth(SampleSceneDepth(source), _ZBufferParams) < input.positionCS.w) source = input.positionCS.xy / _ScaledScreenParams.xy;
                return SampleSceneColor(source);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float type = input.source.w;
                float rate = input.source.z;
                float random = input.uv.z;
                float far = input.uv.w;
                float time = _Times.x;
                float hot = input.other.y;
                float end = _Times.w + _StepTimes.z;
                DitherClip(input.positionCS, smoothstep(4, 2, input.other.x) * 0.7); // 카메라 코앞은 벽처럼 도트로 흐리게

                if (type < 0.5) // 안쪽 공간 (판이 덮고 있다가 조각이 떨어진 자리로만 보인다)
                {
                    if (time < GetFall(0) || time > end) discard;
                    return float4(GetVoid(input.sheet.xy, input.sheet.zw, input.other.x), 1);
                }

                if (type < 1.5) // 판
                {
                    if (rate < 0.01) discard;
                    float inside = 1 - smoothstep(0.4, 0.95, far);
                    float calm = smoothstep(0, GetLast(), time) * (1 - smoothstep(_Times.w, end, time));
                    float3 color = GetScenery(input);
                    color *= lerp(1, _Tint.rgb, inside * calm);
                    color *= 1 + (random - 0.45) * 0.9 * calm * inside;                               // 조각마다 밝기가 다르다 (기운 면)
                    color += _GlowColor.rgb * smoothstep(0.75, 1, input.uv.x) * (1 - rate) * 1.5;     // 되돌아오는 조각의 가장자리
                    float a = (1 - smoothstep(0.88, 0.99, far)) * (1 - smoothstep(end, end + 0.12, time));
                    return float4(color * a, a);
                }

                if (type > 2.5 && type < 3.5) // 벽 : 테두리 쪽은 남보라 빛을 받고, 깊어질수록 어두워져 허무 속으로 사라진다
                {
                    if (rate < 0.01) discard;
                    float light = saturate(0.5 + 0.5 * input.other.z);
                    float shade = lerp(0.05, 0.4, light * light) * lerp(0.82, 1.18, input.uv.y); // 면마다 밝기가 다르다 → 모서리가 보인다
                    float3 color = _GlowColor.rgb * shade * (1 + hot * 1.2) * pow(saturate(1 - input.uv.x), 2.4) + _DeepColor.rgb * 0.25;
                    float a = 1 - smoothstep(0.55, 1, input.uv.x);
                    return float4(color * a, a);
                }

                if (type > 5.5) // 깊은 곳에 떠 있는 조각 : 멀수록 어둡다
                {
                    if (time < GetFall(0) || rate < 0.01) discard;
                    float near = saturate(1 - input.uv.y / 6.5);
                    float3 color = _DeepColor.rgb * 0.3 + _GlowColor.rgb * near * (0.05 + 0.2 * abs(input.other.z) + 0.35 * smoothstep(0.82, 0.95, input.uv.x));
                    return float4(color * rate, rate);
                }

                if (type < 2.5) // 금 / 깨진 단면
                {
                    clip(rate - input.uv.y - 0.001);
                    float across = abs(input.uv.x);
                    float core = 1 - smoothstep(0.25, 0.6, across);
                    float3 color = lerp(_GlowColor.rgb * lerp(0.75, 1.2, hot), _CoreColor.rgb * lerp(0.3, 1, hot), core * lerp(0.35, 1, hot));
                    float a = (1 - smoothstep(0.5, 1, across)) * (1 - smoothstep(end - 0.05, end, time));
                    return float4(color * a, a);
                }

                if (type < 4.5) // 튀어나가는 조각 : 풍경 조각과 허무 조각이 섞여 있다. 가장자리만 빛난다
                {
                    if (time < GetFall(0) || rate <= 0 || rate >= 1) discard;
                    float isDark = step(random, 0.45);
                    float3 color = lerp(GetScenery(input) * (0.75 + 0.9 * abs(input.other.z)), _DeepColor.rgb, isDark);
                    float edge = smoothstep(0.86, 0.96, input.uv.x);
                    color = lerp(color, lerp(_GlowColor.rgb, _CoreColor.rgb, hot * 0.6), edge);
                    return float4(color, 1);
                }

                // 빗금 : 희게 그어짐 → 남보라로 빛나며 남음 → 깨지는 순간 다시 희게 번쩍이고 사라진다
                {
                    float isMain = input.other.z;
                    float speed = lerp(0.035, 0.05, isMain);
                    float start = random * max(_StepTimes.x - speed, 0);
                    float fall = GetFall(0);
                    if (time < start || time > fall + _StepTimes.y) discard;
                    clip(saturate((time - start) / speed) - input.uv.y);
                    float flare = smoothstep(fall - 0.06, fall, time);
                    float cool = smoothstep(0.06, 0.22, time - start - input.uv.y * speed) * (1 - flare);
                    float across = abs(input.uv.x) / max(1 - smoothstep(fall, fall + _StepTimes.y, time), 0.01); // 가늘어지며 사라진다
                    float core = 1 - smoothstep(0.3, 0.42, across);
                    float halo = pow(saturate(1 - across), 2.2);
                    float3 color = lerp(_GlowColor.rgb * lerp(1.6, 1.1, cool), lerp(_CoreColor.rgb, _GlowColor.rgb * 1.5 + 0.12, cool), core);
                    float a = max(core, halo * 0.9);
                    return float4(color * a, a);
                }
            }
            ENDHLSL
        }
    }
}
