// 검귀 상흔 : 몹의 중심에 꽂힌 듯 남는 베인 선. 상흔 1개 = 선 1줄
//  - 메시 꼭짓점 = (상흔 번호, 길이 방향 0~1, 폭 -1 / 1). 위치는 여기서 정하고, 폭은 카메라 쪽으로 편다
//  - 위치는 몹 중심 그대로 두고 깊이만 몸 크기만큼 앞으로 당긴다 → 자기 몸에는 안 가려지고, 더 앞에 있는 지형 / 몹에는 가려진다
//  - SwordDemonScarView가 상흔 있는 몹을 모아 인스턴싱으로 그린다
Shader "PROJECT3D/SwordDemonScar"
{
    Properties
    {
        [HDR] _CoreColor ("새로 생길 때 (흰색)", Color) = (3, 3, 3.6, 1)
        [HDR] _RimColor ("테두리 (남보라)", Color) = (0.5, 0.26, 2.3, 1)
        _VoidColor ("안쪽 (검정)", Color) = (0.004, 0.003, 0.012, 1)
        _Width ("선의 반폭 (m, 2m 크기 몹 기준)", Range(0.005, 0.1)) = 0.034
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 상흔 10개의 모양 (몹 크기 1 기준). 상흔 수만큼 앞에서부터 그린다
            #define SCAR_COUNT 10 // StatusHandler.MaxScar와 같게
            static const float3 ScarDirs[SCAR_COUNT] = { float3(-0.573, -0.629, 0.525), float3(0.066, 0.649, -0.758), float3(0.525, -0.506, 0.684), float3(-0.801, 0.582, -0.141), float3(0.406, -0.876, -0.259), float3(-0.219, 0.530, 0.819), float3(-0.299, -0.763, -0.573), float3(0.770, 0.574, 0.280), float3(-0.671, -0.687, 0.278), float3(0.285, 0.738, -0.612) };   // 방향 (비스듬한 사선)
            static const float3 ScarPoints[SCAR_COUNT] = { float3(-0.119, 0.051, -0.145), float3(-0.150, 0.003, -0.157), float3(-0.139, -0.026, 0.111), float3(0.043, 0.152, 0.026), float3(-0.154, 0.122, -0.072), float3(-0.065, 0.107, -0.109), float3(-0.043, 0.016, -0.149), float3(0.061, -0.025, -0.063), float3(-0.068, 0.100, 0.068), float3(0.009, 0.128, 0.078) }; // 가운데 위치
            static const float ScarLengths[SCAR_COUNT] = { 0.54, 0.52, 0.46, 0.51, 0.47, 0.54, 0.45, 0.55, 0.48, 0.49 };  // 반 길이

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _RimColor;
                float4 _VoidColor;
                float _Width;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(ScarProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Scar) // x 상흔 수, y 새 상흔 나이(초), z 새 상흔 번호 (-1 = 터지는 중, 이때 y는 0 ~ 1), w 남은 시간(초)
            UNITY_INSTANCING_BUFFER_END(ScarProps)

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 data : TEXCOORD0;  // x 폭 방향, y 길이 방향, z 흰 빛, w 흐림
                float reach : TEXCOORD1;  // 그어진 정도
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float4 scar = UNITY_ACCESS_INSTANCED_PROP(ScarProps, _Scar);
                int index = (int)(input.positionOS.x + 0.5);
                float along = input.positionOS.y;

                // 새로 생긴 상흔만 하얗게 그어진다. 끝날 때는 가늘어진다
                float age = index >= scar.z ? scar.y : 100;
                float reach = saturate(age / 0.05);
                float hot = 1 - smoothstep(0.08, 0.25, age);
                float thin = saturate(scar.w / 0.4);
                float stretch = 1;

                // 터질 때 : 남보라로 달아오르며 뻗고, 가늘어지며 사라진다 (공간이 찢어지는 연출을 덮지 않게 약하게)
                if (scar.z < -0.5)
                {
                    float rate = 1 - pow(1 - scar.y, 3);
                    reach = 1;
                    hot = 0.5 * (1 - smoothstep(0.05, 0.3, scar.y));
                    thin = 0.55 * (1 - scar.y * scar.y);
                    stretch = 1 + 0.6 * rate;
                }

                float3 positionWS = TransformObjectToWorld(ScarPoints[index] + ScarDirs[index] * (along * 2 - 1) * ScarLengths[index] * stretch);
                float3 dirWS = TransformObjectToWorldDir(ScarDirs[index]);
                float bodySize = length(GetObjectToWorldMatrix()._m00_m10_m20);

                // 폭 : 양 끝이 뾰족하다. 멀어도 1픽셀보다 가늘어지지 않고 대신 옅어진다
                float3 toCamera = GetCameraPositionWS() - positionWS;
                float distance = length(toCamera);
                float pixel = distance / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y);
                float taper = 1 - pow(along * 2 - 1, 2);
                float width = _Width * sqrt(bodySize * 0.5) * thin * taper * (1 + hot);
                float3 across = cross(dirWS, toCamera);
                positionWS += across / max(length(across), 1e-4) * input.positionOS.z * max(width, pixel);

                // 깊이만 카메라 쪽으로 당기기
                float pull = min(bodySize * 1.2, distance * 0.8);
                float4 pulledCS = TransformWorldToHClip(positionWS + toCamera / distance * pull);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionCS.z = pulledCS.z / pulledCS.w * output.positionCS.w;
                if (index >= scar.x) output.positionCS = float4(2, 2, 2, 1); // 아직 없는 상흔은 화면 밖으로

                output.data = float4(input.positionOS.z, along, hot, saturate(width / pixel));
                output.reach = reach;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float side = abs(input.data.x);
                float a = (1 - smoothstep(0.85, 1, side)) * step(input.data.y, input.reach) * input.data.w;
                float3 color = lerp(_VoidColor.rgb, _RimColor.rgb, smoothstep(0.45, 0.6, side));
                color = lerp(color, _RimColor.rgb, saturate(input.data.z * 2)); // 검정 → 남보라 → 흰색 (바로 섞으면 회색이 된다)
                color = lerp(color, _CoreColor.rgb, saturate(input.data.z * 2 - 1));
                return float4(color * a, a);
            }
            ENDHLSL
        }
    }
}
