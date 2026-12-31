// 검귀 공간 깨짐 : 벤 선 둘레의 공간이 판으로 쪼개져 바깥으로 벌어지고, 그 사이로 안쪽의 다른 공간이 보인다
//  - 판은 자기가 있던 자리의 풍경을 그대로 들고 움직인다 → 배경과 몹이 판마다 어긋나 보인다
//  - 벤 선에 가까울수록 크게 벌어지고, 가장 바깥 꼭짓점은 안 움직인다 → 금이 바깥에서 뾰족하게 끝난다
//  - 금이 뻗는 것과 벌어지는 것은 한 동작이다. 첫 폭발 시각(_BreakTimes.y)에 가장 크게 벌어진다 = 데미지가 들어가는 순간
//  - 끝맺음(_Close) : 0 = 벌어진 채 투명해진다, 1 = 다시 닫힌다
//  - 메시는 시트 좌표(x 벤 선 방향, y 옆). 시트는 벤 선을 축으로 카메라 쪽을 본다 → 어느 방향에서도 벌어져 보인다
//  - uv0.z = 종류 : 8 안쪽 공간 / 9 판 / 10 판의 깨진 단면 / 11 튀어나가는 조각 (plate = 중심 xy, 다른 값, - / weight = 날아가는 속도 xy / uv.y = 카메라 쪽 속도)
Shader "PROJECT3D/SwordDemonSpaceShatter"
{
    Properties
    {
        [HDR] _CoreColor ("심 (흰색)", Color) = (3, 3, 3.6, 1)
        [HDR] _GlowColor ("안쪽 빛 (남보라)", Color) = (0.62, 0.3, 2.6, 1)
        _DeepColor ("안쪽 깊은 곳 (짙은 남색)", Color) = (0.03, 0.012, 0.14, 1)
        _LineStart ("벤 선의 시작 (로컬 m)", Vector) = (-1, -1, 0, 0)
        _LineEnd ("벤 선의 끝 (로컬 m)", Vector) = (1, 1, 0, 0)
        _Hole ("가운데가 벌어지는 반폭 (m)", Float) = 0.5
        _Close ("끝맺음 (0 투명해짐, 1 다시 닫힘)", Range(0, 1)) = 0
        _Gap ("판 사이가 벌어지는 정도", Range(0, 0.6)) = 0.34
        _HalfWidth ("시트 반폭 (m). 메시와 같게", Float) = 1.25
        _Pull ("깊이만 카메라 쪽으로 당기는 거리 (m). 땅에 묻히지 않게", Float) = 1.2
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

            // 깊이를 당기므로 앞에 선 Player까지 덮지 않게 뺀다 (범위표시와 같은 규칙)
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
            #include "Assets/00. 3D Game/Effect/SwordDemon/SwordDemonCutCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _GlowColor;
                float4 _DeepColor;
                float4 _LineStart;
                float4 _LineEnd;
                float _Close;
                float _Hole;
                float _Gap;
                float _HalfWidth;
                float _Pull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;  // 시트 좌표 (m)
                float4 uv     : TEXCOORD0;     // x 판 가운데 0 → 가장자리 1, y 단면의 안쪽 1, z 종류
                float4 plate  : TEXCOORD1;     // xy 판의 중심, z 판마다 다른 값, w 벤 선에서 떨어진 정도 0 ~ 1
                float4 weight : TEXCOORD2;     // x 움직이는 꼭짓점 1 / 고정 0, y 판마다 다른 값
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv     : TEXCOORD0; // xy 메시 uv, z 종류, w 벤 선에서 떨어진 정도
                float4 sheet  : TEXCOORD1; // xy 시트 좌표, z 카메라의 선 방향 위치, w 카메라까지 거리
                float4 source : TEXCOORD2; // xy 원래 있던 자리의 화면 위치, z 벌어진 정도, w 판마다 다른 값
                float3 origin : TEXCOORD3; // xy 벌어지기 전의 시트 좌표, z 꼭짓점이 벌어지는 정도
                float nearFade : TEXCOORD4; // 카메라 쪽이라 흐리게 할 정도
            };

            // 금이 가며 벌어지는 진행 0 → 1. 1이 되는 순간이 데미지 시각
            float GetProgress() { return CutRate(_BreakTimes.y - _BreakTimes.x, _BreakTimes.x); }

            float Hash(float value) { return frac(sin(value * 12.9898 + 4.1414) * 43758.5453); }

            // 벌어진 정도 : 금이 닿은 곳부터 벌어지기 시작해 모두 같은 순간(데미지)에 가장 커진다. 점점 빨라진다
            //  - random : 판마다 다른 값 0 ~ 1. 늦게 떨어지는 판일수록 한 번에 확 벌어진다
            float GetOpen(float far, float random)
            {
                float start = far * 0.35 + random * 0.4;
                float open = pow(saturate((GetProgress() - start) / (1 - start)), 1.5);
                float broken = GetBreak(0);
                float faded = 1 + 0.15 * smoothstep(0, 1, broken);                                             // 투명해지는 동안 조금 더 밀려난다
                float closed = 1 - pow(smoothstep(0.05 + random * 0.25, 0.65 + random * 0.25, broken), 1.5);   // 잠깐 버티다가 판마다 따로 닫힌다
                return open * lerp(faded, closed, _Close);
            }

            // 벤 선이 벌어진 반폭 (m) : 가운데가 가장 크고 양 끝은 바늘처럼 모인다
            float GetSpread(float x, float open)
            {
                float middle = saturate(1 - x * x / 5.76); // 2.4m에서 0
                return _Hole * middle * middle * open;
            }

            // 벌어진 폭에 곱하는 값 : 자리마다 · 위아래마다 달라서 가장자리가 매끈한 곡선이 되지 않는다
            static const float MinRough = 0.5;
            float GetRough(float x, float side)
            {
                float seed = side * 7.3 + floor((unity_ObjectToWorld._m03 + unity_ObjectToWorld._m23) * 5); // 베는 자리마다 다른 모양
                return lerp(MinRough, 1.3, Hash(floor(x * 5) + seed));
            }

            // 이 자리의 시트 반폭 (m)
            float GetSheetWidth(float x) { return _HalfWidth * max(1 - 0.0477 * x * x, 0.3); }

            // 시트 가장자리까지의 정도 0 ~ 1. 안쪽 공간과 판이 같은 값을 써서 가장자리에 틈이 새지 않는다
            float GetEdge(float2 q)
            {
                float x = q.x / 2.4;
                return max(1.15 * abs(q.y) / GetSheetWidth(q.x), x * x * x * x);
            }

            float2 GetScreenUV(float4 positionCS)
            {
                float4 screen = ComputeScreenPos(positionCS);
                return screen.xy / screen.w;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float type = input.uv.z;
                float far = input.plate.w;
                float2 q = input.positionOS.xy;
                output.origin = float3(q, input.weight.x);

                // 시트의 세 축 (로컬) : 벤 선 방향, 옆, 카메라 쪽
                float3 middle = (_LineStart.xyz + _LineEnd.xyz) * 0.5;
                float3 axis = normalize(_LineEnd.xyz - _LineStart.xyz);
                float3 toCamera = TransformWorldToObject(GetCameraPositionWS()) - middle;
                float3 across = normalize(cross(axis, toCamera));
                float3 facing = cross(across, axis);
                if (dot(facing, toCamera) < 0) facing = -facing;

                // 벤 선이 카메라를 향해 누우면 옆 금만 길게 보이므로 폭을 줄인다
                float narrow = lerp(0.35, 1, smoothstep(0.25, 0.85, length(cross(axis, normalize(toCamera)))));
                q.y *= narrow;

                output.source.xy = GetScreenUV(TransformObjectToHClip(middle + axis * q.x + across * q.y));

                float open = GetOpen(far, input.plate.z);
                if (type < 8.5) open = max(open, GetOpen(far, 1)); // 안쪽 공간은 마지막 판이 닫힐 때까지 열려 있다
                float height = 0;
                if (type > 10.5) // 튀어나가는 조각 : 가장 크게 벌어지기 직전에 떨어져 돌며 날아가다 작아진다
                {
                    float age = max(_CutTimes.x - _BreakTimes.y + 0.06, 0);
                    float life = saturate(age / (0.3 + input.plate.z * 0.2));
                    float angle = age * lerp(-14, 14, input.plate.z);
                    float2 local = (q - input.plate.xy * float2(1, narrow)) * (1 - life * life) * step(0.001, age);
                    local.x *= cos(angle * 0.8);
                    local = float2(local.x * cos(angle) - local.y * sin(angle), local.x * sin(angle) + local.y * cos(angle));
                    float fly = (1 - exp(-age * 7)) / 7 * 8;
                    q = input.plate.xy * float2(1, narrow) + local + input.weight.xy * fly;
                    height = input.uv.y * fly;
                }
                else if (type > 8.5) // 판 : 자기 중심으로 줄어들고, 벤 선에서 바깥으로 밀려나고, 조금 기운다
                {
                    float2 center = input.plate.xy * float2(1, narrow);
                    float near = 1 - far;
                    float moving = open * input.weight.x;
                    float2 local = q - center;
                    float middle = saturate(1 - q.x * q.x / 5.76);
                    float shrink = _Gap * lerp(0.3, 1, near * near) * lerp(0.35, 1.3, middle) * moving; // 옆 금도 가운데가 굵다
                    float2 random = float2(input.plate.z, input.weight.y) - 0.5;
                    float angle = random.y * 0.8 * near * moving; // 판마다 조금씩 틀어진다
                    height = (dot(local, random) * 1.4 + random.x * 0.5) * near * moving;
                    q = center + float2(local.x - local.y * angle, local.y + local.x * angle) * (1 - shrink);
                    // 벤 선 쪽은 벌어진 만큼, 바깥쪽 끝은 그대로 → 판이 겹치지 않고 풍경이 옆으로 밀린다
                    float side = center.y > 0 ? 1 : -1;
                    float spread = GetSpread(q.x, open) * GetRough(input.positionOS.x, side);
                    q.y += side * spread * narrow * (1 - saturate(abs(q.y) / narrow / GetSheetWidth(q.x)));
                    q.y += side * random.y * 0.9 * spread * near * input.weight.x * narrow; // 가장자리가 들쭉날쭉하게
                    q.x += center.x * 0.08 * near * moving;
                    // 단면 : 판 가장자리에서 틈 안쪽으로 비스듬히 내려간다
                    if (type > 9.5) q += local * shrink * 0.75 * input.uv.y + sign(center.y) * float2(0, -0.12) * near * moving * input.uv.y;
                }

                float3 p = middle + axis * q.x + across * q.y + facing * height;
                float3 positionWS = TransformObjectToWorld(p);
                float3 viewWS = GetCameraPositionWS() - positionWS;
                float viewDistance = length(viewWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                float4 pulledCS = TransformWorldToHClip(positionWS + viewWS / viewDistance * min(_Pull, viewDistance * 0.6));
                output.positionCS.z = pulledCS.z / pulledCS.w * output.positionCS.w;

                output.nearFade = GetNearFade(positionWS);
                output.uv = float4(input.uv.xy, type, far);
                output.sheet = float4(q, dot(toCamera, axis), length(toCamera));
                output.source.zw = float2(open, input.plate.z);
                return output;
            }

            // 안쪽 : 끝이 없는 검은 허무. 선이나 무늬가 있으면 벽처럼 이어진 면으로 보이므로 넣지 않는다
            //  - 찢어진 가장자리에서만 빛이 조금 스며들고, 깊은 곳에 아주 작은 부스러기만 드문드문 떠 있다
            //  - 부스러기는 깊이가 달라서 카메라가 움직이면 따로 밀린다 → 뚫려 있는 깊이가 느껴진다
            float3 GetVoid(float2 q, float edge, float cameraAlong, float cameraDistance)
            {
                float3 color = _DeepColor.rgb * 0.7 * edge * edge * edge;
                float2 fromCamera = q - float2(cameraAlong, 0);
                for (int i = 0; i < 2; i++)
                {
                    float depth = 2 + i * 3;
                    float2 r = (q + fromCamera * depth / max(cameraDistance, 1)) * (2.2 + i);
                    float2 cell = floor(r);
                    float random = Hash(cell.x * 1.7 + cell.y * 31.3 + i * 5.1);
                    float2 spot = 0.25 + 0.5 * float2(Hash(random * 17.1), Hash(random * 41.7));
                    float size = 0.03 + 0.05 * Hash(random * 7.7);
                    float2 offset = abs(frac(r) - spot);
                    float mote = step(offset.x + offset.y, size) * step(0.6, random); // 마름모 부스러기
                    color += _GlowColor.rgb * mote * (0.45 - i * 0.2);
                }
                return color;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float type = input.uv.z;
                float far = input.uv.w;
                float broken = GetBreak(0);
                float open = input.source.z;
                float grow = GetProgress() * 2; // 금은 벌어지는 것보다 앞서 뻗는다
                if (grow <= 0 || broken >= 1) discard;
                DitherClip(input.positionCS, input.nearFade);

                if (type < 8.5) // 안쪽 공간 : 금이 닿은 곳까지만
                {
                    // 다 닫혔으면 그리지 않는다 (덮고 있던 판이 투명해질 때 안쪽 전체가 비쳐 보이지 않게)
                    if (_Close > 0.5 && broken > 0 && open < 0.03) discard;

                    // 벌어져 밀려난 판까지만 (판이 가리는 곳의 끝을 같은 식으로 옮긴 자리)
                    float width = GetSheetWidth(input.origin.x);
                    float limit = lerp(GetSpread(input.origin.x, GetOpen(0, 1)) * MinRough, width, 0.62);
                    clip(min(grow - far - 0.02, min(limit - abs(input.origin.y), 0.72 - pow(input.origin.x / 2.4, 4))));
                    float edge = saturate(abs(input.origin.y) / max(GetSpread(input.origin.x, open), 0.05));
                    float3 color = GetVoid(input.sheet.xy, edge, input.sheet.z, input.sheet.w);
                    float narrow = 1 - smoothstep(0.06, 0.3, open);
                    color = lerp(color, _GlowColor.rgb, narrow * 0.8); // 실틈일 때는 선으로 보이게 밝게
                    float a = 1 - smoothstep(0.32, 0.62, broken) * (1 - _Close); // 면적이 넓어 가장 먼저 사라진다
                    return float4(color * a, a);
                }

                if (type < 9.5) // 판 : 원래 자리의 풍경을 들고 있다
                {
                    clip(grow - far + 0.5);
                    float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                    float2 source = saturate(input.source.xy);
                    // 시트보다 앞에 있는 것(플레이어 등)은 끌어오지 않는다
                    if (LinearEyeDepth(SampleSceneDepth(source), _ZBufferParams) < input.positionCS.w) source = screenUV;
                    float near = (1 - far) * saturate(open * 2) * saturate(input.origin.z * 1.5);
                    float3 color = SampleSceneColor(source);
                    color *= 1 + (input.source.w - 0.55) * 0.7 * near;                // 판마다 밝기가 다르다 (기운 면)
                    color += _GlowColor.rgb * 0.08 * near * smoothstep(0.7, 1, input.uv.x); // 안쪽 빛이 판 가장자리에 번진다
                    float a = 1 - smoothstep(0.76, 0.95, GetEdge(input.origin.xy)); // 안 움직이는 바깥은 원래 화면 그대로
                    a *= 1 - smoothstep(lerp(0.45, 0.9, _Close), lerp(0.85, 1, _Close), broken);
                    return float4(color * a, a);
                }

                if (type > 10.5) // 튀어나가는 조각 : 풍경 조각과 허무 조각이 섞여 있다. 가장자리만 빛난다
                {
                    float2 source = saturate(input.source.xy);
                    if (LinearEyeDepth(SampleSceneDepth(source), _ZBufferParams) < input.positionCS.w) source = input.positionCS.xy / _ScaledScreenParams.xy;
                    float3 color = lerp(SampleSceneColor(source) * 1.25, _DeepColor.rgb, step(input.source.w, 0.5));
                    color = lerp(color, _GlowColor.rgb, smoothstep(0.8, 0.94, input.uv.x));
                    return float4(color, 1);
                }

                // 단면 : 판 쪽이 희게 빛나고 안쪽으로 갈수록 남보라로 옅어진다
                {
                    clip(grow - far);
                    float depth = input.uv.y;
                    float hot = 1 - smoothstep(0.05, 0.4, broken);
                    float3 color = lerp(_GlowColor.rgb * 1.25, _GlowColor.rgb * 0.5, depth);
                    color = lerp(color, _CoreColor.rgb, (1 - smoothstep(0, 0.45, depth)) * lerp(0.35, 1, hot) * (1 - far * 0.6));
                    float late = smoothstep(0.3, 0.85, broken) * (1 - _Close); // 사라질 때 : 두께가 얇아지며 옅어진다
                    float a = (1 - smoothstep(0.15 * (1 - late), lerp(0.8, 0.12, late), depth)) * smoothstep(0.04, 0.2, input.origin.z); // 아주 가는 끝은 점선이 되기 전에 지운다
                    a *= 1 - smoothstep(lerp(0.5, 0.85, _Close), lerp(0.9, 1, _Close), broken); // 가장자리 빛이 마지막까지 남는다
                    return float4(color * a, a);
                }
            }
            ENDHLSL
        }
    }
}
