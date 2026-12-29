// 검투사 바닥 고리 : 구 안에 들어온 바닥에 퍼져 나가는 고리를 그린다 (경사에서도 묻히지 않는다)
//  - Q의 0.5초 간격 충격파(_Loop = 0.5)와 착지 강타(_Loop = 0, 파티클 수명 사용)가 같이 쓴다
//  - 파티클로 쓸 때는 정점 스트림 Center가 필요하다 (구의 중심)
Shader "PROJECT3D/GladiatorGroundWave"
{
    Properties
    {
        [HDR] _CoreColor ("심", Color) = (2.6, 2.4, 1.9, 1)
        [HDR] _MidColor ("중간", Color) = (2.2, 1.2, 0.25, 1)
        [HDR] _EdgeColor ("외곽", Color) = (0.4, 0.13, 0.03, 1)
        _Loop ("반복 간격 (초, 0 = 파티클 수명)", Float) = 0
        _Radius ("파티클일 때 반경 (m)", Float) = 5
        _Opacity ("전체 진하기", Range(0, 1)) = 1
        [Toggle] _Crack ("갈라진 금", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/00. 3D Game/Effect/Gladiator/GladiatorFxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float _Loop;
                float _Radius;
                float _Opacity;
                float _Crack;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float4 uv2 : TEXCOORD1; };
            struct Varyings   { float4 positionCS : SV_POSITION; float age : TEXCOORD0; float4 sphere : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                if (_Loop > 0) // 메시로 쓸 때 : 오브젝트 위치와 크기(지름)가 곧 범위
                {
                    output.sphere = float4(TransformObjectToWorld(float3(0, 0, 0)), length(TransformObjectToWorldDir(float3(1, 0, 0), false)) * 0.5);
                    output.age = frac(_Time.y / _Loop);
                }
                else
                {
                    output.sphere = float4(input.uv.zw, input.uv2.xy); // Center.xyz, 크기
                    output.sphere.w *= 0.5;
                    output.age = 1 - input.color.a;
                }
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 scene = ComputeWorldSpacePosition(screen, SampleSceneDepth(screen), UNITY_MATRIX_I_VP);
                float3 normal = normalize(cross(ddy(scene), ddx(scene)));
                float3 offset = scene - input.sphere.xyz;
                float r = length(offset) / max(input.sphere.w, 0.01);
                clip(min(1 - r, abs(normal.y) - 0.55)); // 구 밖 / 세워진 면(캐릭터, 적)은 그리지 않는다

                if (length(offset.xz) < 1.2 && offset.y > -0.4) discard; // 가운데 서 있는 캐릭터 머리·어깨

                float angle = atan2(offset.z, offset.x);
                float noise = FxNoise(float2(sin(angle) * 5 + 9, cos(angle) * 5 + r * 5));
                float age = input.age;

                // 앞쪽이 밝고 뒤로 붓 결이 끌린다
                float head = 1 - pow(saturate(1 - age), 2.2);
                float back = head - r;
                float width = lerp(0.3, 0.1, age);
                float power = back < 0 ? 0 : saturate(1 - back / width) - (1 - noise) * 0.35 - saturate(age * 2 - 1.1);
                float alpha = FxStep(0.08, power) * smoothstep(1, 0.97, r);

                if (_Crack > 0.5)
                {
                    // 가운데에서 바깥으로 뻗는 금 (꺾이는 선 9개)
                    float sector = (angle / 6.2832 + 0.5) * 9 + (FxNoise(float2(r * 9, 3)) - 0.5) * 0.55;
                    float gap = abs(frac(sector) - 0.5) * r;
                    float length1 = 0.55 + 0.4 * FxHash(float2(floor(sector), 5));
                    float crack = 0.035 * saturate(1 - r / length1) + 0.004 - gap;
                    if (r > min(length1, head)) crack = -1; // 아직 안 퍼진 곳
                    float shown = FxStep(0.0001, crack) * saturate((1 - age) * 3);
                    if (alpha < 0.01) power = 0.15 + saturate(0.7 - age * 1.4);
                    alpha = max(alpha, shown);
                }
                clip(alpha - 0.01);
                return float4(FxTone(power, _EdgeColor.rgb, _MidColor.rgb, _CoreColor.rgb), alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
