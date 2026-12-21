Shader "Survival/DarkFogParticles"
{
    Properties
    {
        _MainTex ("Smoke", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (0.9, 0.62, 1.15, 1.2)

        [Header(Inky Violet Body)]
        [HDR] _MistColor ("Mist Lift Color", Color) = (0.34, 0.2, 0.62, 1)
        _MistLift ("Mist Lift", Range(0, 2)) = 0.5
        _Opacity ("Opacity Boost", Range(0, 2)) = 1.25

        [Header(Drifting Veins)]
        [HDR] _VeinColor ("Vein Color", Color) = (0.42, 0.22, 0.78, 1)
        _VeinStrength ("Vein Strength", Range(0, 2)) = 0.42
        _VeinScale ("Vein Scale", Float) = 0.15
        _VeinSpeed ("Vein Speed", Float) = 0.03
        _VeinThreshold ("Vein Threshold", Range(0, 1)) = 0.45

        [Header(Lamp Scatter)]
        [HDR] _LampScatterColor ("Lamp Scatter Color", Color) = (0.65, 0.42, 0.95, 1)
        _LampBoost ("Lamp Brightness", Float) = 0.4
        _LampAlphaBoost ("Lamp Alpha Boost", Range(0, 1)) = 0.1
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
            float4 _MistColor;
            float _MistLift;
            float _Opacity;
            float4 _VeinColor;
            float _VeinStrength;
            float _VeinScale;
            float _VeinSpeed;
            float _VeinThreshold;
            float4 _LampScatterColor;
            float _LampBoost;
            float _LampAlphaBoost;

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
                float2 drift = float2(_Time.y * 0.013, -_Time.y * 0.009);
                fixed4 texB = tex2D(_MainTex, i.texcoord * 1.65 +
                    float2(0.37, 0.19) + drift);

                float density = saturate(tex.a * 0.78 + texB.a * 0.34);
                float body = 0.3 + i.color.a * 3.0;

                // Base dark indigo smoke, tinted toward violet.
                fixed3 color = tex.rgb * i.color.rgb * _Color.rgb;

                // Lift only the brighter smoke details into saturated violet
                // so the zone reads as heavy, layered ink rather than a flat
                // dark smudge.
                float texLum = dot(tex.rgb, float3(0.333, 0.333, 0.333));
                color += _MistColor.rgb *
                    (texLum * (0.55 + texB.rgb.g * 0.45)) * _MistLift * body;
                color *= lerp(1.0, 0.64, saturate(tex.a * density));

                // Slow, curling violet veins drifting through the fog body.
                float2 veinUV = i.worldPos.xz * _VeinScale + i.worldPos.y * 0.045;
                float v1 = tex2D(_MainTex, veinUV +
                    float2(_Time.y * _VeinSpeed, _Time.y * _VeinSpeed * 0.7)).a;
                float v2 = tex2D(_MainTex, veinUV * 1.83 +
                    float2(0.41 - _Time.y * _VeinSpeed * 0.6, 0.13)).a;
                float veinField = v1 * 0.62 + v2 * 0.58;
                float veins = smoothstep(_VeinThreshold, _VeinThreshold + 0.42, veinField);
                float veinPulse = 0.72 + 0.28 *
                    sin(_Time.y * 0.9 + i.worldPos.x * 0.25 + i.worldPos.z * 0.21);
                color += _VeinColor.rgb * (veins * _VeinStrength * veinPulse *
                    body * (0.45 + density * 0.55));

                float alpha = saturate(tex.a * i.color.a * _Color.a * _Opacity) *
                    lerp(0.86, 1.0, density);
                alpha = saturate(alpha + veins * 0.075 * _VeinStrength *
                    (density + 0.2));

                // Lamp light scatters through the dark fog as a cool violet
                // glow: readable, but it never boils or burns like the pale
                // dissolvable chunks.
                // FireLamp globals are zero until the lamp is first lit. Keep
                // every operation finite: normalize(0) and a zero-width
                // smoothstep both produce NaN on mobile GPUs, which shows up
                // as black fog billboards on device.
                float3 toLamp = _FogLampPosition.xyz - i.worldPos;
                float lampDistance = length(toLamp);
                float3 fromLamp = -toLamp / max(lampDistance, 0.0001);
                float3 lampDir = _FogLampDirection.xyz;
                float3 safeLampDir = lampDir * rsqrt(max(dot(lampDir, lampDir), 1e-6));
                float coneDot = dot(fromLamp, safeLampDir);
                float lampCosInner = _FogLampCosInner;
                float lampCosOuter = min(_FogLampCosOuter, lampCosInner - 0.0005);
                float lampOn = saturate(_FogLampActive) * max(_FogLampIntensity, 0.0);
                float cone = smoothstep(lampCosOuter, lampCosInner, coneDot);
                float attenuation = saturate(1.0 - lampDistance / max(_FogLampRange, 0.01));
                attenuation *= attenuation;
                float nearFade = smoothstep(0.2, 1.1, lampDistance);
                float lamp = cone * attenuation * nearFade * lampOn;

                color += _LampScatterColor.rgb * _FogLampColor.rgb * lamp *
                    _LampBoost * (0.4 + density);
                alpha = saturate(alpha + lamp * _LampAlphaBoost);

                return fixed4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
