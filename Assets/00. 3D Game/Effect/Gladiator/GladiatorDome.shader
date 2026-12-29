// 검투사 보호막 구체 (몸 보호막 / Q 범위)
//  - 가장자리만 또렷하고 가운데는 비어 있어 캐릭터와 적이 보인다
//  - 붓으로 훑은 듯한 하이라이트가 천천히 돈다
//  - _GroundLine : 지형과 만나는 곳에 선을 그어 범위를 알려 준다 (경사에서도 맞는다)
Shader "PROJECT3D/GladiatorDome"
{
    Properties
    {
        [HDR] _CoreColor ("심", Color) = (2.6, 2.4, 1.9, 1)
        [HDR] _MidColor ("중간", Color) = (2.2, 1.2, 0.25, 1)
        _FillAlpha ("속 진하기", Range(0, 1)) = 0.05
        _RimWidth ("가장자리 두께", Range(0, 1)) = 0.25
        _BrushAmount ("붓 하이라이트 양", Range(0, 1)) = 0.5
        _GroundLine ("지형과 만나는 선 두께 (m)", Float) = 0
        _Opacity ("전체 진하기", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/00. 3D Game/Effect/Gladiator/GladiatorFxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float _FillAlpha;
                float _RimWidth;
                float _BrushAmount;
                float _GroundLine;
                float _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 local : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.local = input.normalOS;
                return output;
            }

            float4 frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float rim = 1 - abs(dot(normalize(input.normalWS), view));

                float angle = atan2(input.local.z, input.local.x);
                float height = input.local.y;
                float flow = _Time.y * 0.5;
                float brush = FxNoise(float2(sin(angle + flow) * 2 + height * 1.5, height * 9 + cos(angle + flow) * 2));
                float stroke = FxStep(1 - _BrushAmount * 0.5, brush * 0.75 + rim * 0.35);

                float line1 = FxStep(1 - _RimWidth * 0.4, rim);
                float soft = smoothstep(1 - _RimWidth * 2, 1, rim);
                float alpha = _FillAlpha + soft * 0.16 + stroke * 0.4 * smoothstep(0.1, 0.6, rim);
                float3 color = lerp(_MidColor.rgb, _CoreColor.rgb, max(line1, stroke * 0.6));
                alpha = max(alpha, line1 * 0.8);
                if (isFront == false) alpha *= 0.4; // 뒤쪽 면은 옅게

                if (_GroundLine > 0)
                {
                    float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                    float3 scene = ComputeWorldSpacePosition(screen, SampleSceneDepth(screen), UNITY_MATRIX_I_VP);
                    float gap = distance(scene, input.positionWS);
                    float ground = 1 - smoothstep(_GroundLine * 0.8, _GroundLine, gap + brush * _GroundLine * 0.5);
                    float groundCore = 1 - smoothstep(_GroundLine * 0.3, _GroundLine * 0.4, gap);
                    color = lerp(color, lerp(_MidColor.rgb, _CoreColor.rgb, groundCore), ground);
                    alpha = max(alpha, ground * 0.9);
                }
                return float4(color, saturate(alpha) * _Opacity);
            }
            ENDHLSL
        }
    }
}
