Shader "Hidden/Survival/Sharpen"
{
    Properties
    {
        _Sharpness ("Sharpness", Range(0, 2)) = 0.85
        _Threshold ("Detail Threshold", Range(0, 0.2)) = 0.015
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        Cull Off
        ZTest Always
        Blend Off

        Pass
        {
            Name "Sharpen"

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            float _Sharpness;
            float _Threshold;

            half3 SampleScene(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, _BlitMipLevel).rgb;
            }

            half4 Frag(Varyings input) : SV_Target0
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord.xy;
                // _ScreenParams.zw is (1 + 1/width, 1 + 1/height).
                float2 texel = max(_ScreenParams.zw - 1.0, float2(1e-6, 1e-6));

                half3 center = SampleScene(uv);
                half3 north = SampleScene(uv + float2(0.0, texel.y));
                half3 south = SampleScene(uv - float2(0.0, texel.y));
                half3 east = SampleScene(uv + float2(texel.x, 0.0));
                half3 west = SampleScene(uv - float2(texel.x, 0.0));

                // Cross-shaped blur is cheap and works well on mobile. The
                // detail term restores edges that SMAA / linear filtering
                // softened without amplifying flat-area noise.
                half3 blur = (north + south + east + west) * 0.25h;
                half3 detail = center - blur;

                half detailLuma = abs(dot(detail, half3(0.299h, 0.587h, 0.114h)));
                half threshold = max(_Threshold, 1e-4h);
                half edgeMask = smoothstep(threshold, threshold * 3.0h, detailLuma);
                half amount = _Sharpness * lerp(0.55h, 1.0h, edgeMask);

                half3 sharpened = center + detail * amount;

                // Clamp to the local neighborhood so strong edges get crisper
                // without bright/dark halos.
                half3 neighbourMin = min(min(north, south), min(east, west));
                half3 neighbourMax = max(max(north, south), max(east, west));
                half3 minColor = min(center, neighbourMin);
                half3 maxColor = max(center, neighbourMax);
                sharpened = clamp(sharpened, minColor, maxColor);

                // Never blow out HDR highlights (bloom, muzzle flashes, lamp).
                half peak = max(center.r, max(center.g, center.b));
                half limit = max(peak * 1.25h, peak + 0.02h);
                half outPeak = max(sharpened.r, max(sharpened.g, sharpened.b));
                sharpened *= min(1.0h, limit / max(outPeak, 1e-4h));

                return half4(sharpened, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
