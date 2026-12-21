Shader "Survival/LampBeam"
{
    Properties
    {
        _MainTex ("Noise", 2D) = "white" {}
        [HDR] _Color ("Beam Color", Color) = (1, 0.62, 0.28, 1)
        _Intensity ("Intensity", Float) = 0.5
        _NoiseScale ("Noise Scale", Float) = 1.3
        _ScrollSpeed ("Scroll Speed", Float) = 0.2
        _Pulse ("Pulse", Range(0, 1)) = 0.15
        _Contact ("Fog Contact", Range(0, 1)) = 0
        [HDR] _ContactColor ("Contact Flare Color", Color) = (1, 0.78, 0.38, 1)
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

        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Intensity;
            float _NoiseScale;
            float _ScrollSpeed;
            float _Pulse;
            float _Contact;
            float4 _ContactColor;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos.xyz - i.worldPos;
                float3 viewDir = toCam / max(length(toCam), 1e-4);
                float3 normalRaw = i.worldNormal;
                float3 normal = normalRaw / max(length(normalRaw), 1e-4);

                // Soften the silhouette of the cone and keep the inside bright.
                float facing = saturate(abs(dot(normal, viewDir)));
                float edge = 0.7 + 0.3 * pow(facing, 1.5);

                // Fade along the beam: brightest near the lantern, gone at the
                // far tip. The small near fade hides the cone's open base.
                float along = pow(saturate(1.0 - i.texcoord.y), 3.2);
                float nearFade = smoothstep(0.06, 0.30, i.texcoord.y);

                // The beam gets restless wherever it touches fog: its noise
                // warps, breaks into streaks and flares hot at the far tip.
                float contact = saturate(_Contact);
                float burnZone = contact * saturate(i.texcoord.y);

                float2 boil = float2(
                    sin(i.texcoord.y * 31.0 - _Time.y * 12.0 +
                        i.texcoord.x * 17.0),
                    cos(i.texcoord.y * 26.0 + _Time.y * 10.0 +
                        i.texcoord.x * 13.0));
                float2 uv = i.texcoord + boil * 0.045 * burnZone;

                float noiseA = tex2D(
                    _MainTex,
                    float2(uv.x * _NoiseScale,
                           uv.y * _NoiseScale * 0.5 -
                           _Time.y * _ScrollSpeed)).a;
                float noiseB = tex2D(
                    _MainTex,
                    float2(uv.x * _NoiseScale * 1.7 + 0.31,
                           uv.y * _NoiseScale * 0.8 -
                           _Time.y * _ScrollSpeed * 0.62)).a;
                float noise = lerp(0.8, 1.0,
                    saturate(noiseA * 0.5 + noiseB * 0.5));

                float stir = lerp(1.0,
                    saturate(noiseA * 1.45 + noiseB * 0.35), burnZone);
                float contactGlow = burnZone *
                    saturate(0.55 + 0.45 * sin(
                        _Time.y * 29.0 + i.texcoord.x * 23.0));

                // Crackling flare where the cone tip meets the fog.
                float tipBand = smoothstep(0.32, 0.74, i.texcoord.y) *
                    (1.0 - smoothstep(0.9, 1.0, i.texcoord.y));
                float crackle = pow(saturate(0.5 + 0.5 * sin(
                    _Time.y * 41.0 + i.texcoord.x * 37.0 +
                    i.texcoord.y * 19.0)), 3.0);
                float tipFlare = contact * tipBand *
                    (0.4 + 0.6 * crackle) * (0.55 + 0.45 * noiseA);

                float pulse = 1.0 - _Pulse *
                    (0.5 + 0.5 * sin(_Time.y * 9.0));
                pulse *= 1.0 + contact * 0.28 *
                    sin(_Time.y * 33.0 + i.texcoord.x * 11.0);

                float alpha = _Intensity * edge * along * nearFade * noise *
                              pulse * stir;
                alpha += contactGlow * 0.11 * noise * nearFade;
                alpha += tipFlare * 0.55;

                float3 tint = _Color.rgb *
                    (1.0 + contactGlow * 0.24 + contact * 0.08);
                tint = lerp(tint, _ContactColor.rgb,
                    saturate(tipFlare * 0.85 + contactGlow * 0.25));
                tint *= 1.0 + tipFlare * 1.1;
                return fixed4(tint * _Color.a, saturate(alpha));
            }
            ENDCG
        }
    }

    Fallback Off
}
