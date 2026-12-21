Shader "Custom/GrappleCore"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.22, 0.95, 1, 1)
        _Intensity ("Intensity", Float) = 2.6
        _RimPower ("Rim Power", Float) = 1.6
        _RimBoost ("Rim Boost", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GrappleCoreForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _Intensity;
                float _RimPower;
                float _RimBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(input.positionOS.xyz);

                output.positionHCS = positionInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = SafeNormalize(input.normalWS);
                float3 viewDir = SafeNormalize(input.viewDirWS);
                float rim = pow(saturate(1.0 - abs(dot(normal, viewDir))), _RimPower);
                float3 color = _GlowColor.rgb * _Intensity * (0.85 + rim * _RimBoost);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
