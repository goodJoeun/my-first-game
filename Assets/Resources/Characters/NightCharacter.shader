// 3D 손님의 재질 (CharacterModels). URP Lit 에 피부·머리카락·옷감의 차이를 더한다.
//   피부: 빛이 살 속으로 조금 번지고(빛과 그늘의 경계가 붉고 부드럽다) 기름기가 은은하게 비친다
//   옷:   무광. 비스듬히 보면 보풀이 빛을 받아 가장자리가 부드럽게 밝아진다
//   머리: 결을 따라 윤기
// _MaskMap: R 재질(0 옷, 0.5 머리·신발, 1 피부) G 옴폭한 곳의 그늘 B 눈꺼풀. 지도는 Tools/portraits/maps.py 가 만든다.
// 그림자·깊이 패스는 URP Lit 것을 쓴다 (그림자는 판별 단서라 다른 손님·물건과 똑같이 드리워야 한다).
Shader "Night/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [NoScaleOffset] _NormalMap("Normal (RGB, linear)", 2D) = "gray" {}
        [NoScaleOffset] _MaskMap("Mask", 2D) = "black" {}
        _Bump("Normal strength", Range(0, 2)) = 1
        _HasMaps("Has maps", Float) = 0
        _Blink("Blink", Range(0, 1)) = 0
        _LidColor("Eyelid", Color) = (0.7, 0.55, 0.47, 1)
        _Cutoff("Cutoff", Float) = 0.5
        _Cull("Cull", Float) = 2
        _Smoothness("Smoothness", Float) = 0.2
        _Metallic("Metallic", Float) = 0
        _Gloss("Gloss scale", Float) = 1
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
            float4 _BaseColor, _LidColor;
            float _Bump, _HasMaps, _Blink, _Gloss;   // _Gloss: 윤기 배율 (어두운 형체는 낮춰 마네킹처럼 번들거리지 않게, StoreWorld.Patrol.Figure)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.uv = i.uv;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            // 피부: 빛이 번진 몫에서 원래 난반사 몫을 뺀 것. 옷: 가장자리 보풀.
            half3 Extra(Light light, half3 albedo, half3 n, half3 ns, half3 v, half skin, half cloth, half ao)
            {
                half nl = dot(n, light.direction), nls = dot(ns, light.direction);
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half3 w = half3(0.34, 0.20, 0.14);   // 붉은 빛이 그늘 깊숙이 번지면 옆얼굴·목덜미가 벌겋게 뜬다
                // 번지는 빛은 살결(모공) 요철을 따르지 않는다: 요철대로 계산하면 그늘진 목·뒤통수에 붉은 점이 돋는다
                half3 wrap = saturate((nls + w) / ((1 + w) * (1 + w)));
                half3 sss = (wrap - saturate(nls) * 0.80) * half3(1.0, 0.90, 0.85) * skin;
                half rim = pow(1 - saturate(dot(n, v)), 3.5);
                half3 fuzz = saturate(nl * 0.6 + 0.4) * rim * 0.55 * cloth;
                return light.color * atten * ao * (albedo * 0.8 * max(sss, -0.15) + lerp(albedo, Luminance(albedo).xxx + 0.03, 0.4) * fuzz);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half4 m = lerp(half4(0, 1, 0, 0), SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv), _HasMaps);
                half skin = saturate(m.r * 2 - 1), cloth = saturate(1 - m.r * 2), hair = 1 - skin - cloth, ao = lerp(1, m.g, 0.85);

                // 눈 깜빡임: 위 눈꺼풀이 내려온다 (가장자리는 속눈썹처럼 어둡게)
                half edge = (m.b - 0.3) / 0.7, closing = 1 - _Blink;
                half lid = step(0.15, m.b) * step(0.01, _Blink) * smoothstep(closing - 0.10, closing + 0.06, edge) * 0.9;
                half lash = lid * (1 - smoothstep(closing + 0.06, closing + 0.30, edge));
                half3 albedo = lerp(base.rgb, _LidColor.rgb * (0.74 + 0.22 * edge) * (1 - 0.78 * lash), lid);

                skin = lerp(skin, 1, lid);
                cloth *= 1 - lid;
                hair *= 1 - lid;

                // 흰 옷은 사진에서 이미 하얗게 날아가 있다: 빛을 받으면 주름이 보이게 눌러 준다
                half white = cloth * smoothstep(0.35, 0.9, Luminance(albedo));
                albedo *= 1 - 0.36 * white;
                // 얼굴이 종이처럼 희게 뜨지 않게: 조금 어둡게, 핏기는 조금 더 (목과 밝기도 가까워진다)
                half3 flesh = max(0, lerp(Luminance(albedo).xxx, albedo, 1.14)) * half3(0.80, 0.775, 0.765);
                albedo = lerp(albedo, flesh, skin * _HasMaps);

                half3 nts = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).rgb * 2 - 1;
                nts.xy *= _Bump * _HasMaps * (1 + 0.5 * cloth);
                nts.z = max(nts.z, 0.2);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 n = normalize(i.tangentWS.xyz * nts.x + bitangent * nts.y + i.normalWS * nts.z);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 ns = normalize(lerp(n, normalize(i.normalWS), 0.85));

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.smoothness = lerp(0.12, cloth * 0.15 + hair * 0.14 + skin * 0.40, _HasMaps) * _Gloss;
                s.normalTS = nts;
                s.occlusion = ao;
                s.alpha = 1;
                s.clearCoatSmoothness = 1;

                InputData inputData = (InputData)0;   // LIGHT_LOOP_BEGIN 이 이 이름을 쓴다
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
                half3 extra = Extra(GetMainLight(inputData, inputData.shadowMask, aof), albedo, n, ns, v, skin, cloth, ao);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, aof);
                    extra += Extra(light, albedo, n, ns, v, skin, cloth, ao);
                LIGHT_LOOP_END
                #endif
                // 간접광도 살 속에서 조금 번진다
                extra += inputData.bakedGI * albedo * half3(0.06, 0.035, 0.028) * skin * ao;
                // 옴폭한 곳(겨드랑이·옷깃 안)은 직접광도 조금 줄인다
                c.rgb = c.rgb * lerp(1, ao, 0.45) + extra * _HasMaps;
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
