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
        [NoScaleOffset] _LidMap("Closed eyes", 2D) = "white" {}
        [HideInInspector] _HasLid("Has closed eyes", Float) = 0
        [HideInInspector] _EyeL("Left eye (rest pose)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _EyeR("Right eye (rest pose)", Vector) = (0, 0, 0, 0)
        _Cutoff("Cutoff", Float) = 0.5
        _Cull("Cull", Float) = 2
        _Smoothness("Smoothness", Float) = 0.2
        _Metallic("Metallic", Float) = 0
        _Gloss("Gloss scale", Float) = 1
        [NoScaleOffset] _OverMap("Overlay (RGB, A strength)", 2D) = "black" {}
        _Over("Overlay on", Range(0, 1)) = 0
        _Wet("Wet", Range(0, 1)) = 0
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
            TEXTURE2D(_OverMap); SAMPLER(sampler_OverMap);
            TEXTURE2D(_LidMap); SAMPLER(sampler_LidMap);
            float4 _BaseColor, _EyeL, _EyeR;
            float _HasLid;
            // 감은 눈 그림의 칸과 타원 (미터, Tools/portraits/lidtex.py 의 HW·HH, AV·BV, AC·BC 와 같아야 한다)
            #define LID_HW 0.024
            #define LID_HH 0.012
            #define LID_AV 0.0170
            #define LID_BV 0.0066
            #define LID_AC 0.0200
            #define LID_BC 0.0082
            float _Over, _Wet;   // 덧칠(얼룩·피·분장, Tools/portraits/dress.py)과 젖은 정도. 손님마다 StoreWorld.Dress 가 켠다
            float _Bump, _HasMaps, _Blink, _Gloss;   // _Gloss: 윤기 배율 (어두운 형체는 낮춰 마네킹처럼 번들거리지 않게, StoreWorld.Patrol.Figure)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float3 rest : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fog : TEXCOORD4;
                float3 rest : TEXCOORD5;   // 처음 자세의 자리 (CharacterModels): 눈꺼풀을 눈에서 잰 자리로 그린다
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.uv = i.uv;
                o.rest = i.rest;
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
                // 덧칠: 밑의 밝기를 따라 물든다 (흰 셔츠의 얼룩은 밝고, 어두운 바지의 피는 검붉다)
                half4 over = SAMPLE_TEXTURE2D(_OverMap, sampler_OverMap, i.uv);
                base.rgb = lerp(base.rgb, over.rgb * (0.35 + 0.9 * Luminance(base.rgb)), over.a * _Over);

                // 눈 깜빡임: 위 눈꺼풀이 내려오며 감은 눈 그림(_LidMap: 둘레 살을 이어 칠하고 속눈썹 선을 그린 것)이 드러난다.
                // 예전에는 텍스처 지도(B)가 덮는 타원을 한 가지 살색으로 칠해 감은 눈이 스티커처럼 보였다. 이제 자리는 눈에서 잰
                // 자리(e)로 계산해 가장자리가 살로 스며들고, 지도의 계단도 없다. 속눈썹 선 아래는 사진의 아래 눈꺼풀 그대로.
                float3 eL = i.rest - _EyeL.xyz, eR = i.rest - _EyeR.xyz;
                half right = step(dot(eR, eR), dot(eL, eL));
                float3 e = lerp(eL, eR, right);   // 가까운 눈에서 잰 자리 (미터)
                float2 qv = e.xy / float2(LID_AV, LID_BV), qc = e.xy / float2(LID_AC, LID_BC);
                half edge = 1 - saturate((qv.y - 0.6 * qv.x * qv.x + 1) * 0.5);   // 0 눈 위쪽 가장자리 ~ 1 아래 눈꺼풀
                half front = _Blink * 0.95;
                half inEye = (1 - smoothstep(0.5, 1.0, dot(qc, qc))) * step(abs(e.z), 0.035) * _HasLid * step(0.01, _Blink);
                half lid = inEye * (1 - smoothstep(front - 0.03, front + 0.02, edge));
                float2 luv = float2((right + 0.5 + e.x / (2 * LID_HW)) * 0.5, 0.5 + e.y / (2 * LID_HH));
                half3 shut = SAMPLE_TEXTURE2D(_LidMap, sampler_LidMap, luv).rgb * _BaseColor.rgb;
                shut = lerp(shut, over.rgb * (0.35 + 0.9 * Luminance(shut)), over.a * _Over);   // 분장·피는 감은 눈에도
                // 내려오는 동안은 눈꺼풀 끝에 속눈썹이 따라 내려온다 (다 감기면 그림의 속눈썹 선이 대신한다)
                half lash = smoothstep(front - 0.14, front - 0.03, edge) * (1 - smoothstep(0.75, 1.0, _Blink));
                half3 albedo = lerp(base.rgb, shut * (1 - 0.8 * lash), lid);

                skin = lerp(skin, 1, lid);
                ao = lerp(ao, max(ao, 0.9), lid);   // 뜬 눈의 눈구멍 그늘·속눈썹 요철이 감은 눈꺼풀에 얼룩으로 남지 않게
                cloth *= 1 - lid;
                hair *= 1 - lid;

                // 흰 옷은 사진에서 이미 하얗게 날아가 있다: 빛을 받으면 주름이 보이게 눌러 준다
                half white = cloth * smoothstep(0.35, 0.9, Luminance(albedo));
                albedo *= 1 - 0.36 * white;
                // 얼굴이 종이처럼 희게 뜨지 않게: 조금 어둡게, 핏기는 조금 더 (목과 밝기도 가까워진다)
                half3 flesh = max(0, lerp(Luminance(albedo).xxx, albedo, 1.14)) * half3(0.80, 0.775, 0.765);
                albedo = lerp(albedo, flesh, skin * _HasMaps);

                // 젖음: 머리카락과 위를 보는 옷(어깨)이 물을 먹어 어둡고, 살과 머리에 물기가 번들거린다
                half wetCloth = cloth * saturate(normalize(i.normalWS).y * 1.7 - 0.15) * _Wet;
                albedo *= 1 - 0.45 * hair * _Wet - 0.38 * wetCloth;

                half3 nts = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).rgb * 2 - 1;
                nts.xy *= _Bump * _HasMaps * (1 + 0.5 * cloth) * (1 - 0.8 * lid);
                nts.z = max(nts.z, 0.2);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 n = normalize(i.tangentWS.xyz * nts.x + bitangent * nts.y + i.normalWS * nts.z);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 ns = normalize(lerp(n, normalize(i.normalWS), 0.85));

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.smoothness = lerp(0.12, cloth * 0.15 + hair * 0.14 + skin * 0.40, _HasMaps) * _Gloss;
                s.smoothness = saturate(s.smoothness + _Wet * (hair * 0.55 + skin * 0.28) + wetCloth * 0.35);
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
