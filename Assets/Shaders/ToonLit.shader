Shader "Survival/ToonLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Toon Shading)]
        _ShadeColor("Shade Tint", Color) = (0.42, 0.46, 0.64, 1)
        _ShadowThreshold("Light Threshold", Range(0, 1)) = 0.42
        _ShadowSoftness("Band Softness", Range(0.001, 0.35)) = 0.06
        _ShadowEdge("Cast Shadow Edge", Range(0.05, 0.9)) = 0.42
        _AmbientStrength("Ambient Strength", Range(0, 2)) = 0.85

        [Header(Rim Light)]
        [HDR] _RimColor("Rim Color", Color) = (0.55, 0.68, 0.95, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3.2
        _RimStrength("Rim Strength", Range(0, 3)) = 0.55

        [Header(Render State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "SimpleLit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend Off
            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0

            #pragma vertex ToonVert
            #pragma fragment ToonFrag

            // Universal pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            // Unity keywords
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            // GPU instancing
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _RimColor;
                half _ShadowThreshold;
                half _ShadowSoftness;
                half _ShadowEdge;
                half _AmbientStrength;
                half _RimPower;
                half _RimStrength;
                half _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ToonVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = SafeNormalize(normalInputs.normalWS);
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half BandStep(half threshold, half softness, half value)
            {
                return smoothstep(threshold - softness, threshold + softness, value);
            }

            half4 ToonFrag(Varyings input) : SV_Target0
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 normalWS = SafeNormalize(input.normalWS);
                half3 viewDirWS = SafeNormalize((half3)GetWorldSpaceViewDir(input.positionWS));

                // Main realtime light. No lightmaps or baked GI are required:
                // the stepped ramp works in fully procedural / unbaked rooms.
                half4 shadowMask = half4(1, 1, 1, 1);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                half4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);
            #else
                Light mainLight = GetMainLight();
            #endif

                half rawNdl = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
                half lightBand = BandStep(_ShadowThreshold, _ShadowSoftness, rawNdl);

                half shadowAtten = mainLight.shadowAttenuation;
                half shadowBand = smoothstep(_ShadowEdge - 0.12h, _ShadowEdge + 0.12h, shadowAtten);
                half litMask = lightBand * shadowBand;

                half3 ambient = SampleSH(normalWS) * _AmbientStrength;
                half3 shadeTint = _ShadeColor.rgb;
                half3 litColor = albedo * (mainLight.color + ambient);
                half3 shadeColor = albedo * (shadeTint * (mainLight.color * 0.08h + ambient) + shadeTint * 0.12h);
                half3 color = lerp(shadeColor, litColor, litMask);

                // Additional realtime lights (lamps, muzzle flashes, hazards)
                // keep their distance falloff but use the same hard band.
            #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                {
                    Light addLight = GetAdditionalLight(dirIndex, input.positionWS, shadowMask);
                    half addRaw = dot(normalWS, addLight.direction) * 0.5h + 0.5h;
                    half addBand = BandStep(_ShadowThreshold, _ShadowSoftness, addRaw);
                    half addAtten = addLight.distanceAttenuation * smoothstep(0.25h, 0.7h, addLight.shadowAttenuation);
                    color += albedo * addLight.color * (addBand * addAtten);
                }
                #endif

                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    half addRaw = dot(normalWS, addLight.direction) * 0.5h + 0.5h;
                    half addBand = BandStep(_ShadowThreshold, _ShadowSoftness, addRaw);
                    half addAtten = addLight.distanceAttenuation * smoothstep(0.25h, 0.7h, addLight.shadowAttenuation);
                    color += albedo * addLight.color * (addBand * addAtten);
                LIGHT_LOOP_END
            #endif

                // Stylised rim highlight, strongest on the lit side but still
                // faintly visible in shade so silhouettes read in dark rooms.
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half rimMask = lerp(0.3h, 1.0h, litMask);
                color += _RimColor.rgb * (fresnel * _RimStrength * rimMask);

                half fogFactor = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                color = MixFog(color, fogFactor);

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    Fallback Off
}
