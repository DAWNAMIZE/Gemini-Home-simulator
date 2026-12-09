Shader "Survival/FogParticles"
{
    Properties
    {
        _MainTex ("Smoke", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [HDR] _LampColor ("Lamp Tint", Color) = (1, 1, 1, 1)
        _LampBoost ("Lamp Brightness", Float) = 1.0
        _LampAlphaBoost ("Lamp Alpha Boost", Range(0, 1)) = 0.24
        _NoiseScale ("Beam Noise Scale", Float) = 0.18
        _NoiseSpeed ("Beam Noise Speed", Float) = 0.05

        [HDR] _BurnColor ("Burn Color", Color) = (1, 0.52, 0.14, 1)
        _BurnRadius ("Burn Radius", Float) = 2.4
        _BurnStrength ("Burn Strength", Range(0, 2)) = 0
        _BurnPoint ("Burn Point", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_particles
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            float4 _LampColor;
            float _LampBoost;
            float _LampAlphaBoost;
            float _NoiseScale;
            float _NoiseSpeed;

            float4 _BurnColor;
            float _BurnRadius;
            float _BurnStrength;
            float4 _BurnPoint;

            // Set globally by FireLamp while the lamp is lit.
            float4 _FogLampPosition;
            float4 _FogLampDirection;
            float4 _FogLampColor;
            float _FogLampRange;
            float _FogLampCosInner;
            float _FogLampCosOuter;
            float _FogLampActive;
            float _FogLampIntensity;

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;

                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                fixed3 color = tex.rgb * i.color.rgb * _Color.rgb;
                float alpha = tex.a * i.color.a * _Color.a;

                // ---- Lamp cone -------------------------------------------------
                float3 toLamp = _FogLampPosition.xyz - i.worldPos;
                float lampDistance = length(toLamp);
                float3 fromLamp = -toLamp / max(lampDistance, 0.0001);
                float coneDot = dot(fromLamp, normalize(_FogLampDirection.xyz));

                float cone = smoothstep(_FogLampCosOuter, _FogLampCosInner, coneDot);
                float attenuation = saturate(1.0 - lampDistance / max(_FogLampRange, 0.01));
                attenuation *= attenuation;
                float nearFade = smoothstep(0.2, 1.1, lampDistance);

                float noiseSample = tex2D(
                    _MainTex,
                    i.worldPos.xz * _NoiseScale +
                    float2(_Time.y * _NoiseSpeed, -_Time.y * _NoiseSpeed)).a;
                float beamNoise = lerp(0.55, 1.0, noiseSample);

                float lamp = cone * attenuation * nearFade * beamNoise *
                             _FogLampActive * _FogLampIntensity;

                color += _LampColor.rgb * _FogLampColor.rgb * lamp * _LampBoost;
                alpha = saturate(alpha + lamp * _LampAlphaBoost);

                // ---- Burn impact -----------------------------------------------
                float burnDistance = distance(i.worldPos, _BurnPoint.xyz);
                float burnMask = saturate(1.0 - burnDistance / max(_BurnRadius, 0.01));
                burnMask = burnMask * burnMask * (3.0 - 2.0 * burnMask);

                float core = saturate(1.0 - burnDistance /
                                      max(_BurnRadius * 0.32, 0.01));
                float flicker = 0.8 + 0.2 * sin(_Time.y * 28.0 + burnDistance * 24.0);

                color += _BurnColor.rgb *
                         (burnMask * 1.2 + core * 2.2) *
                         _BurnStrength * flicker;
                alpha = saturate(alpha +
                    (burnMask * 0.35 + core * 0.25) * _BurnStrength);

                return fixed4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
