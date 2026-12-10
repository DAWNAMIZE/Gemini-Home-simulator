Shader "Survival/FogParticles"
{
    Properties
    {
        _MainTex ("Smoke", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [HDR] _LampColor ("Lamp Tint", Color) = (1, 1, 1, 1)
        _LampBoost ("Lamp Brightness", Float) = 0.6
        _LampAlphaBoost ("Lamp Alpha Boost", Range(0, 1)) = 0.18
        _NoiseScale ("Beam Noise Scale", Float) = 0.18
        _NoiseSpeed ("Beam Noise Speed", Float) = 0.05

        [HDR] _BurnColor ("Burn Color", Color) = (1, 0.38, 0.07, 1)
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
            float _FogLampAgitation;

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

                float agitation = saturate(_FogLampAgitation);
                float2 noiseUV = i.worldPos.xz * _NoiseScale +
                    float2(_Time.y * (_NoiseSpeed + agitation * 0.45),
                           -_Time.y * (_NoiseSpeed + agitation * 0.36));
                noiseUV += float2(
                    sin(i.worldPos.y * 3.6 + _Time.y * 17.0),
                    cos(i.worldPos.y * 3.1 - _Time.y * 15.0)) *
                    0.08 * agitation;

                float noiseSample = tex2D(_MainTex, noiseUV).a;
                float beamNoise = lerp(0.55, 1.0, noiseSample);
                beamNoise *= lerp(1.0, 0.68 + 0.85 * noiseSample, agitation);

                // The lit fog boils while the beam is burning it.
                float boil = 1.0 + agitation * 0.22 *
                    sin(_Time.y * 23.0 + lampDistance * 6.0 +
                        noiseSample * 9.0);

                float lamp = cone * attenuation * nearFade * beamNoise * boil *
                             _FogLampActive * _FogLampIntensity;

                color += _LampColor.rgb * _FogLampColor.rgb * lamp * _LampBoost;
                alpha = saturate(alpha + lamp * _LampAlphaBoost);

                // ---- Burn impact -----------------------------------------------
                float burnRadius = max(_BurnRadius, 0.01);
                float burnDistance = distance(i.worldPos, _BurnPoint.xyz);
                float burnT = saturate(burnDistance / burnRadius);

                float burnMask = 1.0 - burnT;
                burnMask = burnMask * burnMask * (3.0 - 2.0 * burnMask);

                // Clear the fog at the focus point and leave a hot, flickering
                // rim of embers around the hole.
                float coreHole = 1.0 - smoothstep(0.0, 0.42, burnT);
                float hotRim = smoothstep(0.05, 0.38, burnT) *
                               (1.0 - smoothstep(0.55, 1.0, burnT));
                float flicker = 0.75 + 0.25 *
                    sin(_Time.y * 28.0 + burnDistance * 24.0);
                flicker *= 1.0 + agitation * 0.4 *
                    sin(_Time.y * 43.0 + burnDistance * 17.0);

                color += _BurnColor.rgb *
                         (hotRim * 2.4 + burnMask * 0.8) *
                         _BurnStrength * flicker;
                alpha = saturate(alpha - coreHole * 0.65 * _BurnStrength);
                alpha = saturate(alpha + hotRim * 0.18 * _BurnStrength);

                return fixed4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
