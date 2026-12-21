// 3D 손님의 머리카락 (CharacterModels). 두 가지에 쓴다.
//   잔머리 층: 머리 면을 조금씩 부풀린 여러 겹을 점점이 잘라 내어, 매끈한 덩어리 대신 가는 털끝이 보이게 한다 (uv2.x = 층 높이 0~1)
//   가닥 카드: 긴 머리의 어깨로 내려오는 가닥. 결을 따라 가늘게 갈라진다 (uv2.y = 1, uv.x 정수부 = 가닥 번호)
// 빛: 결을 따라 흐르는 윤기(Kajiya-Kay). 그림자 패스는 URP Lit 것 (가위질 없음).
Shader "Night/Hair"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _HairColor("Hair", Color) = (0.06,0.05,0.05,1)
        _Wet("Wet", Range(0, 1)) = 0
        _Length("Shell length", Float) = 0.008
        _Cutoff("Cutoff", Float) = 0.5
        _Cull("Cull", Float) = 0
        _Smoothness("Smoothness", Float) = 0.2
        _Metallic("Metallic", Float) = 0
        _Fade("Fade", Range(0, 1)) = 0
        _LockY("Lock root heights", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        float4 _BaseColor, _HairColor;
        float4 _LockY;         // 긴 머리 가닥 뿌리 높이 (모델 좌표 y 의 아래·위, CharacterModels.AddHair). 0 이면 가닥 없음
        float _Length, _Wet;   // _Wet: 젖은 머리 (어둡고 윤기가 세다, StoreWorld.Dress)
        float _Fade;           // 서서히 사라진다 (화면 점 무늬로 솎아 낸다, NightCharacter.shader 와 같다): 신고한 사람 형체 (StoreWorld.FigureFade.cs)
        float FadeKeep(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))) - _Fade * 1.001; }

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 layer : TEXCOORD1; float3 rest : TEXCOORD2; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            float3 rest : TEXCOORD3;
            float3 layer : TEXCOORD4;   // x 층 높이, y 헤어라인 거리(가닥 카드는 1), z 타래 길이 배수 (CharacterModels.AddHair)
            float fog : TEXCOORD5;
        };

        float H31(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.x + p.y) * p.z); }
        float Noise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(H31(i), H31(i + float3(1, 0, 0)), f.x), lerp(H31(i + float3(0, 1, 0)), H31(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(H31(i + float3(0, 0, 1)), H31(i + float3(1, 0, 1)), f.x), lerp(H31(i + float3(0, 1, 1)), H31(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }

        // 잘라 낼지: 양수면 남는다. strand 는 결의 밝기.
        float KeepStrand(Varyings i, out float strand)
        {
            strand = 0;
            if (i.layer.y > 0.5)
            {
                float id = floor(i.uv.x), u = frac(i.uv.x), v = i.uv.y;
                float fine = Noise(float3(u * 34 + id * 7.3, v * 2.2, id)), mid = Noise(float3(u * 9 + id * 3.1, v * 1.6, id + 11));
                strand = fine * 0.6 + mid * 0.4;
                float e = 1 - abs(u * 2 - 1);                                   // 가장자리 0
                float edge = e - (0.10 + 0.34 * smoothstep(0.1, 1, v)) * (0.35 + fine);
                float tip = (0.45 + 0.75 * mid * (0.4 + 0.6 * fine) + 0.35 * e) - smoothstep(0.35, 1.02, v) * 1.15;
                float gap = fine - 0.30 * smoothstep(0.15, 0.9, v);
                return min(min(edge, tip), min(gap, v * 60 + 0.4));
            }
            float h = i.layer.x;
            // 가닥은 가늘고 아래로 길다: 가로는 촘촘히, 세로는 길게 (둥근 덩이로 끊기면 곱슬머리처럼 보인다)
            float a = Noise(i.rest * float3(1150, 150, 1150)), b = Noise(i.rest * float3(430, 62, 430) + 7), c = Noise(i.rest * 60 + 3);
            strand = a * 0.6 + b * 0.4;
            // 위층일수록 타래(c, 1.7cm)로 뭉쳐 남는다: 고르게 성기면 윤곽이 매끈한 솜털 띠가 되어 헬멧처럼 보였다 (12-21)
            float k = a * 0.62 + b * 0.38 - (0.26 + 0.48 * h) + (c - 0.5) * (0.18 + 0.45 * h);
            // 긴 머리: 가닥이 시작되는 높이 아래로는 위쪽 잔머리 층을 솎아 가닥이 겉으로 나오게 한다 (층이 가닥을 덮어 단발 밑단처럼 턱이 졌다, 12-19).
            // 맨 아래 층은 남긴다: 다 솎으면 가닥 사이로 뒷목 살이 보인다
            if (_LockY.y > 0) k -= (1 - smoothstep(_LockY.x - 0.05, _LockY.y + 0.01, i.rest.y + (c - 0.5) * 0.03)) * smoothstep(0.12, 0.5, h) * 1.8;
            // 헤어라인 (layer.y = 0.25 + 거리 8배, CharacterModels.HairEdge): 안쪽 4mm 부터 바깥 1.6cm 까지 차츰 성기게, 위층일수록 먼저 빠진다.
            // 경계는 타래 잡음으로 들쭉날쭉하게
            float e = (i.layer.y - 0.25) / 8 + (c - 0.5) * 0.010 + (b - 0.5) * 0.006;
            k -= (1 - smoothstep(-0.016, 0.004, e)) * (0.10 + 1.1 * h);
            return k;
        }
        float Keep(Varyings i, out float strand)
        {
            float k = KeepStrand(i, strand);
            return _Fade > 0.001 ? min(k, FadeKeep(i.positionCS.xy)) : k;
        }

        Varyings Vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
            o.positionCS = v.positionCS;
            o.positionWS = v.positionWS;
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv;
            o.rest = i.rest;
            o.layer = i.layer;
            o.fog = ComputeFogFactor(v.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half3 Shade(Light light, half3 albedo, half3 lift, half3 n, half3 t, half3 v, half strand, inout half dimMin)
            {
                half nl = dot(n, light.direction);
                half atten = light.distanceAttenuation * lerp(0.15, 1, light.shadowAttenuation);
                half3 h = normalize(light.direction + v);
                half th1 = dot(normalize(t + n * (0.10 + strand * 0.10)), h), th2 = dot(normalize(t - n * (0.06 - strand * 0.18)), h);
                half s1 = pow(saturate(sqrt(1 - th1 * th1)), 48) * 0.30, s2 = pow(saturate(sqrt(1 - th2 * th2)), 14) * 0.55;
                half side = saturate(nl * 0.7 + 0.3);
                // 검은 머리는 바탕색이 거의 0 이라 윤기가 바탕색에 묻히면 옆·뒤에서 새까만 덩어리(가발)로만 보였다 (12-11):
                // 윤기 띠는 바탕색과 상관없이 조금 밝게. 젖은 머리의 곱은 그만큼 줄였다 (흰 점이 반짝이처럼 튀었다)
                // 바탕색과 상관없는 윤기는 계산대처럼 센 빛 바로 밑에서 머리 앞면 전체로 번져, 검은 머리가 회색 비니처럼 보였다 (12-14·12-15):
                // 닿는 빛이 셀수록 줄인다. 제곱이라 어두운 매장 안의 옆·뒤는 거의 그대로다. 바탕색을 따르는 윤기는 그대로라 흰머리·갈색 머리 색은 남는다
                half lit = Luminance(light.color) * light.distanceAttenuation / 0.9, dim = 1 / (1 + lit * lit);
                dimMin = min(dimMin, dim);
                half3 sheen = s1 * dim * half3(0.125, 0.130, 0.140) + s2 * (albedo * 0.8 + dim * half3(0.058, 0.058, 0.062));
                return light.color * atten * ((albedo + lift * dim) * saturate(nl * 0.62 + 0.38) + sheen * (1 + 0.5 * _Wet) * side * (0.6 + 0.8 * strand));
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float strand;
                clip(Keep(i, strand));
                bool card = i.layer.y > 0.5;
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // 잔머리 층은 머리카락 위에만: 살·귀·옷 색이면 잘라 낸다 (사진의 색으로 가른다)
                if (!card)
                {
                    half3 cs = LinearToSRGB(tex), hs = LinearToSRGB(_HairColor.rgb);
                    half d = dot(abs(cs / (dot(cs, 1) + 0.03) - hs / (dot(hs, 1) + 0.03)), 1), l = Luminance(cs), hl = Luminance(hs);
                    // 헤어라인 바깥의 살 위로는 머리 색 잔머리가 성기게 덮는다 (사진의 머리 경계가 칼같아서)
                    if (min(0.16 - d, hl * 1.9 + 0.20 - l) < 0) { clip(0.249 - i.layer.y); tex = _HairColor.rgb * 1.05 + 0.004; }
                }
                half3 albedo = card ? _HairColor.rgb * 1.05 + 0.004 : tex;
                // 머리 타래 (너비 6mm, 길이 6cm 남짓): 가는 결은 1m 밖에서 뭉개져 검은 머리가 옆·뒤에서 결 없는 헬멧으로 보였다 (12-19).
                // 타래마다 밝기를 달리하고, 0 에 가까운 검은 머리 바탕색을 타래 따라 조금 든다 (lift). 센 빛 밑에서는 Shade 가 줄인다 (계산대에서 회색으로 뜨지 않게)
                float lock = card ? Noise(float3(floor(i.uv.x) * 1.7 + frac(i.uv.x) * 2.5, i.uv.y * 2.4, 5)) : Noise(i.rest * float3(170, 16, 170) + 13);
                albedo *= 0.5 + lock;
                // 둘레 타래보다 얼마나 솟았나 (0 골 ~ 1 등성이): 층 높이 × 타래 길이 배수
                half top = card ? 1 : smoothstep(0.0, 1.0, saturate(i.layer.x * i.layer.z / 1.5));
                half3 lift = max(0, half3(0.020, 0.019, 0.019) * (0.5 + lock) - albedo) * (0.25 + 1.5 * top);
                albedo *= _BaseColor.rgb * (1 - 0.42 * _Wet);
                albedo *= 0.62 + 0.66 * strand;
                // 뿌리는 어둡다. 잔머리 층은 둘레 타래보다 낮은 자리(짧은 타래, 긴 타래의 밑동)가 그늘진다:
                // 어디나 같은 밝기면 타래가 있어도 안쪽이 한 덩어리로 보였다 (12-22)
                half pit = lerp(0.36, 1.2, top);
                albedo *= card ? lerp(0.62, 1.05, saturate(i.uv.y * 3)) : pit;
                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (_LockY.y > 0) n = normalize(half3(n.x, max(n.y, 0.30), n.z));   // 긴 머리: 단발 밑단처럼 아래를 보는 면이 검은 띠가 되지 않게
                if (dot(n, v) < 0) n = normalize(n - v * dot(n, v) * 1.6);
                half3 t = normalize(half3(0, -1, 0) + n * n.y * 0.95 + half3(strand - 0.5, 0, 0.5 - strand) * 0.25);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                AmbientOcclusionFactor ao = (AmbientOcclusionFactor)0;
                ao.directAmbientOcclusion = 1;
                ao.indirectAmbientOcclusion = 1;
                half dimMin = 1;
                half3 c = 0;
                // 천장 빛이 결을 따라 맺히는 띠 (정수리 둘레): 타래마다 자리가 어긋난다
                half3 hu = normalize(half3(0, 1, 0) + v);
                half tu = dot(normalize(t + n * (lock * 0.30 - 0.12)), hu);
half3 band = 1.5 * Luminance(SampleSH(half3(0, 1, 0))) * pow(saturate(sqrt(1 - tu * tu)), 22) * (0.25 + 1.5 * strand * lock) * (0.3 + 0.9 * top) * (albedo * 2 + half3(0.050, 0.050, 0.054));
                half gloss = strand * (0.35 + 1.0 * top);   // 윤기도 타래 등성이에만: 골까지 고르게 빛나면 다시 한 덩어리로 보인다
                c += Shade(GetMainLight(inputData, inputData.shadowMask, ao), albedo, lift, n, t, v, gloss, dimMin);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, ao);
                    c += Shade(light, albedo, lift, n, t, v, gloss, dimMin);
                LIGHT_LOOP_END
                #endif
                c += band * (0.4 + 0.6 * dimMin) + SampleSH(n) * (albedo + lift * dimMin) * 0.9;   // 든 바탕색은 가장 센 빛만큼 줄인다 (계산대 스포트 밑에서 회색으로 뜨지 않게)
                c = MixFog(c, InitializeInputDataFog(float4(i.positionWS, 1), i.fog));
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragDepth
            half4 FragDepth(Varyings i) : SV_Target { float s; clip(Keep(i, s)); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragNormals
            half4 FragNormals(Varyings i) : SV_Target { float s; clip(Keep(i, s)); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
