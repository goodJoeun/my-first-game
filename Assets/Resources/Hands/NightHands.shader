// 1인칭 손과 소매의 재질 (FirstPersonHands.cs). 손님 재질(NightCharacter.shader)의 살갗을 눈앞에서 볼 만큼 세밀하게 한 것이다.
//   살: 빛이 살 속으로 번져 빛과 그늘의 경계가 붉고, 얇은 손가락은 뒤에서 오는 빛이 조금 비친다. 기름기는 두 겹(넓고 흐린 것 + 좁고 또렷한 것)
//   손톱: 매끈하게 비친다. 소매: 무광, 가장자리 보풀
// _MaskMap: R 살(1)/천(0)  G 옴폭한 곳의 그늘  B 매끈함. 그림은 Tools/hands/handmix.py·handsleeve.py 가 만든다.
Shader "Night/Hands"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [NoScaleOffset] _NormalMap("Normal (RGB, linear)", 2D) = "gray" {}
        [NoScaleOffset] _MaskMap("Mask", 2D) = "black" {}
        _Bump("Normal strength", Range(0, 2)) = 1
        _Cutoff("Cutoff", Float) = 0.5
        _Cull("Cull", Float) = 2
        _Smoothness("Smoothness", Float) = 0.2
        _Metallic("Metallic", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            float4 _BaseColor;
            float _Bump;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float3 cast : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fog : TEXCOORD4;
                float thin : TEXCOORD5;   // 1 = 손가락처럼 얇다 (빛이 많이 번진다), 0 = 팔
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.uv = i.uv;
                o.thin = i.cast.z;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            // 살: 번진 빛에서 원래 난반사를 뺀 것 + 뒤에서 비치는 빛 + 넓고 흐린 기름기. 천: 가장자리 보풀
            half3 Extra(Light light, half3 albedo, half3 n, half3 ns, half3 v, half skin, half nail, half ao, half thinness)
            {
                half nl = dot(n, light.direction), nls = dot(ns, light.direction);
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half3 w = lerp(half3(0.20, 0.15, 0.13), half3(0.36, 0.20, 0.13), thinness);   // 굵은 팔은 덜 붉다
                half3 wrap = saturate((nls + w) / ((1 + w) * (1 + w)));
                half3 sss = (wrap - saturate(nls) * 0.82) * half3(1.0, 0.88, 0.82);
                half back = pow(saturate(dot(v, -normalize(light.direction + ns * 0.35))), 4) * saturate(0.35 - nls);
                half3 thin = back * half3(0.55, 0.13, 0.06);
                half3 h = normalize(light.direction + v);
                half oil = pow(saturate(dot(ns, h)), 14) * saturate(nl) * 0.052 * (1 - nail);
                half rim = pow(1 - saturate(dot(n, v)), 3.5);
                half3 fuzz = saturate(nl * 0.6 + 0.4) * rim * 0.55 * (1 - skin);
                return light.color * atten * ao * (skin * (albedo * 0.8 * max(sss, -0.15) + thin * albedo + oil) + lerp(albedo, Luminance(albedo).xxx + 0.03, 0.4) * fuzz);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).rgb;
                half skin = m.r, ao = lerp(1, m.g, 0.85), nail = saturate((m.b - 0.5) * 4) * skin;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                albedo *= lerp(half3(1, 1, 1), half3(0.80, 0.775, 0.765), skin);   // 손님·점원의 살빛과 같은 밝기로 (NightCharacter)

                half3 nts = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).rgb * 2 - 1;
                nts.xy *= _Bump;
                nts.z = max(nts.z, 0.2);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 n = normalize(i.tangentWS.xyz * nts.x + bitangent * nts.y + i.normalWS * nts.z);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 ns = normalize(lerp(n, normalize(i.normalWS), 0.80));

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                // 먼 곳에서는 잔주름이 뭉개지니 그만큼 거칠게 (반짝이는 점이 튀지 않게)
                half rough = saturate(length(fwidth(nts.xy)) * 0.9);
                s.smoothness = saturate(m.b - rough * 0.25 * (1 - nail));
                s.normalTS = nts;
                s.occlusion = ao;
                s.alpha = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.fog);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                inputData.bakedGI = SampleSH(normalize(lerp(n, i.normalWS, 0.35)));

                half4 c = UniversalFragmentPBR(inputData, s);

                AmbientOcclusionFactor aof = CreateAmbientOcclusionFactor(inputData, s);
                half3 extra = Extra(GetMainLight(inputData, inputData.shadowMask, aof), albedo, n, ns, v, skin, nail, ao, i.thin);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, aof);
                    extra += Extra(light, albedo, n, ns, v, skin, nail, ao, i.thin);
                LIGHT_LOOP_END
                #endif
                extra += inputData.bakedGI * albedo * lerp(half3(0.26, 0.22, 0.20), half3(0.06, 0.035, 0.028), i.thin) * skin * ao;
                c.rgb = c.rgb * lerp(1, ao, 0.45) + extra;
                // 접힌 살의 그늘은 잿빛이 아니라 붉고 옅다 (화면 공간 그늘이 팔오금에 멍처럼 끼었다)
                #if defined(_SCREEN_SPACE_OCCLUSION)
                half gap = max(SampleAmbientOcclusion(inputData.normalizedScreenSpaceUV), 0.3);
                c.rgb *= pow(gap, -half3(0.50, 0.42, 0.38) * skin);
                #endif
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        // 그림자는 살짝 안으로 줄인 손·아래팔만 드리운다. 겉모양 그대로 드리우면 제 팔의 그늘 경계가 톱니처럼 나온다
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 cast : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float cast : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz) - normalWS * i.cast.x;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - positionWS);
                #else
                float3 dir = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, dir)));
                o.cast = i.cast.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(i.cast - 0.5);
                return 0;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
