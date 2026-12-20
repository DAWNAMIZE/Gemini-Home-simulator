Shader "Survival/FogParticles"
{
    Properties
    {
        _MainTex ("Smoke", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Base Mist)]
        [HDR] _WispColor ("Wisp Tint", Color) = (0.55, 0.9, 1.0, 1)
        _WispStrength ("Wisp Strength", Range(0, 2)) = 0.22
        _WispScale ("Wisp Scale", Float) = 0.13
        _WispSpeed ("Wisp Speed", Float) = 0.045

        [Header(Lamp)]
        [HDR] _LampColor ("Lamp Tint", Color) = (1, 0.78, 0.5, 1)
        _LampBoost ("Lamp Brightness", Float) = 0.95
        _LampAlphaBoost ("Lamp Alpha Boost", Range(0, 1)) = 0.28
        _NoiseScale ("Beam Noise Scale", Float) = 0.18
        _NoiseSpeed ("Beam Noise Speed", Float) = 0.05

        [Header(Burn)]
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

            float4 _WispColor;
            float _WispStrength;
            float _WispScale;
            float _WispSpeed;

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

                // ---- Cool drifting wisps --------------------------------------
                // Gives the pale dissolvable mist its own luminous, ghostly
                // character that separates it from the dark inky fog zones.
                float2 wispUV = i.worldPos.xz * _WispScale +
                    float2(_Time.y * _WispSpeed, -_Time.y * _WispSpeed * 0.8);
                float wispA = tex2D(_MainTex, wispUV).a;
                float wispB = tex2D(_MainTex,
                    wispUV * 1.9 + float2(0.37, 0.21 + _Time.y * _WispSpeed * 0.6)).a;
                float wisp = smoothstep(0.22, 0.92, wispA * 0.62 + wispB * 0.58);
                float wispBody = 0.35 + alpha * 0.9;
                color += _WispColor.rgb * (wisp * _WispStrength * wispBody);
                alpha = saturate(alpha * (0.94 + wisp * 0.16));

                // ---- Lamp cone ------------------------------------------------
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
                float boil = 1.0 + agitation * 0.24 *
                    sin(_Time.y * 23.0 + lampDistance * 6.0 +
                        noiseSample * 9.0);

                float lit = cone * attenuation * nearFade *
                            _FogLampActive * _FogLampIntensity;
                float lamp = lit * beamNoise * boil;

                color += _LampColor.rgb * _FogLampColor.rgb * lamp * _LampBoost;
                alpha = saturate(alpha + lamp * _LampAlphaBoost);

                // When the light is actively burning the fog, the contact
                // area flares hot gold/amber so the player can see the beam
                // biting into the mist.
                float contactHot = lit * agitation * beamNoise;
                float contactFlicker = 0.78 + 0.22 *
                    sin(_Time.y * 37.0 + noiseSample * 14.0 + lampDistance * 4.0);
                color += _BurnColor.rgb * contactHot * 0.85 * contactFlicker;
                alpha = saturate(alpha - contactHot * 0.24);

                // ---- Burn impact ----------------------------------------------
                float burnRadius = max(_BurnRadius, 0.01);
                float burnDistance = distance(i.worldPos, _BurnPoint.xyz);
                float burnT = saturate(burnDistance / burnRadius);

                // Break up the circular hole edge with drifting noise so it
                // reads as boiling / dissolving fog instead of a clean decal.
                float2 edgeUV = i.worldPos.xz * 0.31 +
                    float2(i.worldPos.y * 0.17, _Time.y * 0.12);
                float edgeNoise = tex2D(_MainTex, edgeUV).a;
                float angle = atan2(i.worldPos.z - _BurnPoint.z,
                                    i.worldPos.x - _BurnPoint.x);
                float ragged = (edgeNoise - 0.45) * 0.24 +
                    sin(angle * 4.0 + _Time.y * 5.0) * 0.045;
                float bt = saturate(burnT + ragged * _BurnStrength);

                // Clear the fog at the focus point and leave a hot, flickering
                // rim of embers around the hole.
                float coreHole = 1.0 - smoothstep(0.02, 0.40, bt);
                float hotRim = smoothstep(0.10, 0.34, bt) *
                               (1.0 - smoothstep(0.46, 0.80, bt));
                float outerScorch = smoothstep(0.42, 0.66, bt) *
                                    (1.0 - smoothstep(0.74, 1.0, bt));
                float flicker = 0.72 + 0.28 *
                    sin(_Time.y * 28.0 + burnDistance * 24.0);
                flicker *= 1.0 + agitation * 0.45 *
                    sin(_Time.y * 43.0 + burnDistance * 17.0);

                float burnAmt = _BurnStrength * flicker;
                fixed3 emberCol = lerp(_BurnColor.rgb,
                    fixed3(1.0, 0.93, 0.68), saturate(hotRim * 1.35));
                color += emberCol * hotRim * 3.4 * burnAmt;
                color += _BurnColor.rgb *
                         (coreHole * 1.1 + outerScorch * 0.55) * burnAmt;
                alpha = saturate(alpha - coreHole * 0.92 * _BurnStrength);
                alpha = saturate(alpha + hotRim * 0.34 * _BurnStrength +
                                 outerScorch * 0.09 * _BurnStrength);

                return fixed4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
