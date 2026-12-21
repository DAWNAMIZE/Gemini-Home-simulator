Shader "Custom/PortalSwirl"
{
    Properties
    {
        [HDR] _ColorA ("Deep Color", Color) = (0.04, 0.01, 0.10, 1)
        [HDR] _ColorB ("Mid Color", Color) = (0.42, 0.05, 0.72, 1)
        [HDR] _ColorC ("Hot Color", Color) = (0.12, 0.95, 0.68, 1)
        _Speed ("Speed", Float) = 0.28
        _Twist ("Twist", Float) = 2.0
        _NoiseScale ("Noise Scale", Float) = 2.6
        _Intensity ("Intensity", Float) = 1.6
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "PortalSwirlForward"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float4 _ColorA;
            float4 _ColorB;
            float4 _ColorC;
            float _Speed;
            float _Twist;
            float _NoiseScale;
            float _Intensity;
            float _Alpha;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;

                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * valueNoise(p);
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }

                return value;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv - 0.5;
                float radius = length(centered) * 2.0;
                float angle = radius > 1e-4
                    ? atan2(centered.y, centered.x)
                    : 0.0;

                float time = _Time.y * _Speed;
                float spiral = angle + radius * _Twist * 6.2831853 + time * 2.0;

                float noise = fbm(float2(cos(spiral), sin(spiral)) * _NoiseScale +
                                  radius * 3.0 + time * 0.8);
                float arms = 0.5 + 0.5 * sin(spiral * 3.0 + noise * 7.0);
                float core = smoothstep(1.0, 0.05, radius);
                float edge = 1.0 - smoothstep(0.70, 1.0, radius);

                float alpha = edge * core * (0.32 + 0.68 * arms) * _Alpha;

                float3 color = lerp(_ColorA.rgb, _ColorB.rgb, arms);
                color = lerp(color, _ColorC.rgb,
                             pow(core, 4.0) * (0.25 + 0.75 * noise));
                color *= _Intensity;

                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
