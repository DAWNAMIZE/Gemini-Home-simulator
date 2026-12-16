Shader "Hidden/GeminiHome/AlbedoLift"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Gamma ("Gamma Lift", Range(0.1, 2)) = 0.6
        _Lift ("Lift", Range(0, 0.5)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Gamma;
            float _Lift;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 texcoord : TEXCOORD0;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                return o;
            }

            float3 LinearToSRGB(float3 c)
            {
                c = saturate(c);
                float3 lower = c * 12.92;
                float3 higher = 1.055 * pow(max(c, 1e-5), 1.0 / 2.4) - 0.055;
                return lerp(lower, higher, step(0.0031308, c));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.texcoord);
                float3 color = src.rgb;

            #if !defined(UNITY_COLORSPACE_GAMMA)
                // This shader writes into a linear target with raw values, so
                // convert the sampled sRGB albedo to perceptual space first.
                color = LinearToSRGB(color);
            #endif

                color = saturate(pow(saturate(color), _Gamma) + _Lift);
                return fixed4(color, src.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
