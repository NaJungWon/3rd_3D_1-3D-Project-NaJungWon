// 검귀 태도 3차 비교 버전 : 벤 선 하나가 남고, 선 주변만 금이 가며 깨진다
//  - 공간을 벌리거나 풍경을 비틀지 않는다. 깨진 조각만 검은 공간 색으로 칠한다
//  - 순서 : 선이 그어짐 → 선에서 바깥으로 금이 감 → 데미지 순간 한 번에 깨짐 → 조각이 작아지며 사라짐
//  - 메시는 시트 좌표(x 벤 선 방향, y 옆). 시트는 벤 선을 축으로 카메라 쪽을 본다
//  - uv0.w = 종류 : 0 조각 (세 변까지 거리 m. x · z 벤 선에서 뻗는 변, y 바깥 변) / 1 벤 선 (x 폭 -1 ~ 1, y 길이 0 ~ 1)
//  - uv1 = 조각의 중심 xy, 조각마다 다른 값, 벤 선에서 떨어진 정도 0 ~ 1
Shader "PROJECT3D/SwordDemonSpaceCrack"
{
    Properties
    {
        [HDR] _CoreColor ("심 (흰색)", Color) = (3, 3, 3.6, 1)
        [HDR] _GlowColor ("빛 (남보라)", Color) = (0.62, 0.3, 2.6, 1)
        _VoidColor ("깨진 공간 (검정에 가까운 남색)", Color) = (0.008, 0.003, 0.035, 1)
        _LineStart ("벤 선의 시작 (로컬 m)", Vector) = (-1.8, -0.95, -1, 0)
        _LineEnd ("벤 선의 끝 (로컬 m)", Vector) = (1.8, 1.9, 1, 0)
        _LineWidth ("벤 선의 반폭 (m)", Float) = 0.045
        _EdgeWidth ("금의 굵기 (m)", Float) = 0.016
        _Scatter ("깨진 뒤 바깥으로 흩어지는 거리 (m)", Float) = 0.1
        _Pull ("깊이만 카메라 쪽으로 당기는 거리 (m). 땅에 묻히지 않게", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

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
            #include "Assets/00. 3D Game/Effect/SwordDemon/SwordDemonCutCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _GlowColor;
                float4 _VoidColor;
                float4 _LineStart;
                float4 _LineEnd;
                float _LineWidth;
                float _EdgeWidth;
                float _Scatter;
                float _Pull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv   : TEXCOORD0; // uv0 그대로
                float4 data : TEXCOORD1; // x 조각마다 다른 값, y 벤 선까지의 거리 (m), z 조각 크기, w 가까우면 흐리게
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float isLine = input.uv0.w;
                float2 center = input.uv1.xy;
                float random = input.uv1.z;
                float broken = GetBreak(0);

                // 깨진 조각 : 바깥으로 조금 흩어지며 저마다 다른 때에 작아진다
                float size = 1 - smoothstep(0.3 + random * 0.25, 0.65 + random * 0.35, broken);
                float2 q = input.positionOS.xy;
                if (isLine < 0.5)
                {
                    float move = smoothstep(0.3, 1, broken); // 작아지기 시작한 뒤에 흩어진다 (가운데가 갈라져 보이지 않게)
                    q = center + (q - center) * size;
                    q += float2(center.x * 0.12, sign(center.y) * (0.4 + random)) * _Scatter * move;
                }

                float3 middle = (_LineStart.xyz + _LineEnd.xyz) * 0.5;
                float3 axis = normalize(_LineEnd.xyz - _LineStart.xyz);
                float3 toCamera = TransformWorldToObject(GetCameraPositionWS()) - middle;
                float3 across = normalize(cross(axis, toCamera));
                if (isLine > 0.5)
                {
                    float along = input.uv0.y * 2 - 1;
                    q.y = input.uv0.x * _LineWidth * 2.5 * (1 - along * along) * (1 - smoothstep(0, 0.25, broken)); // 깨질 때 가늘어지며 사라진다
                }

                float3 positionWS = TransformObjectToWorld(middle + axis * q.x + across * q.y);
                float3 viewWS = GetCameraPositionWS() - positionWS;
                float viewDistance = length(viewWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                float4 pulledCS = TransformWorldToHClip(positionWS + viewWS / viewDistance * min(_Pull, viewDistance * 0.6));
                output.positionCS.z = pulledCS.z / pulledCS.w * output.positionCS.w;
                output.uv = input.uv0;
                output.data = float4(random, abs(input.positionOS.y), size, GetNearFade(positionWS));
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                DitherClip(input.positionCS, input.data.w);
                float broken = GetBreak(0);
                float isBroken = step(0.0001, broken);

                if (input.uv.w > 0.5) // 벤 선 : 희게 그어짐 → 남보라로 남음 → 깨질 때 사라진다
                {
                    clip(GetSlash(0) - input.uv.y);
                    float cool = smoothstep(_CutTimes.z, _CutTimes.w, _CutTimes.x);
                    float side = abs(input.uv.x);
                    float core = 1 - smoothstep(0.3, 0.45, side);
                    float3 color = lerp(_GlowColor.rgb, lerp(_CoreColor.rgb, _GlowColor.rgb * 1.6 + 0.15, cool), core);
                    float a = max(core, pow(saturate(1 - side), 2) * 0.8);
                    return float4(color * a, a);
                }

                // 조각 : 금(테두리)이 선에서 바깥으로 번지다가, 깨지는 순간 안이 검은 공간으로 채워진다
                // 금이 갈 때는 조각마다 한 변만 → 선에서 하나씩 뻗어 나간다. 깨진 뒤에는 바깥 테두리만 빛난다
                float edge = lerp(input.uv.x, input.uv.y, isBroken) * input.data.z;
                float inner = min(input.uv.x, input.uv.z) * input.data.z;
                clip(isBroken > 0.5 ? 1 : GetCrackRate(0) * 0.85 - input.data.y - input.data.x * 0.1 - 0.001); // 선에서 바깥으로 번진다

                float width = max(_EdgeWidth, fwidth(edge));
                float outline = 1 - smoothstep(width * 0.6, width, edge);
                float seam = isBroken * 0.22 * (1 - smoothstep(width * 0.5, width, inner)); // 조각 사이의 은은한 금
                float hot = 0.35 * isBroken * (1 - smoothstep(0, 0.25, broken));
                float3 color = lerp(_VoidColor.rgb * (0.6 + input.data.x * 1.6) + _GlowColor.rgb * seam, lerp(_GlowColor.rgb, _CoreColor.rgb, hot), outline);
                float a = max(outline, isBroken) * smoothstep(0, 0.15, input.data.z);
                return float4(color * a, a);
            }
            ENDHLSL
        }
    }
}
