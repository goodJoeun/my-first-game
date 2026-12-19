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
        _ClothFold("Cloth folds", Range(0, 2)) = 0.35
        _ClothWeave("Cloth weave", Range(0, 2)) = 0.7
        _ClothAO("Cloth crease shade", Range(0, 1)) = 0.6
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
        _Grin("Grin", Range(0, 1)) = 0
        _Fade("Fade", Range(0, 1)) = 0
        [NoScaleOffset] _MouthMap("Mouth (front view)", 2D) = "black" {}
        [HideInInspector] _Mouth("Mouth (rest pose) and k", Vector) = (0, 0, 0, 1)
        [HideInInspector] _MouthRect("Mouth map rect (k)", Vector) = (0.085, 0.06, 0.09, 0)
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
            TEXTURE2D(_MouthMap); SAMPLER(sampler_MouthMap);
            float4 _Mouth, _MouthRect;
            float _Grin;
            float _Fade;   // 서서히 사라진다: 화면 점 무늬(interleaved gradient noise)로 솎아 낸다. 신고한 사람 형체 (StoreWorld.FigureFade.cs)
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
            float _ClothFold, _ClothWeave, _ClothAO;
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

            // ---- 웃음 (12-12, 비상벨에 정체를 드러내는 손님 grin: StoreWorld.AlarmReveal.cs, 입 둘레 그림 Tools/portraits/mouthtex.py)
            // 입꼬리를 귀 쪽으로 당겨 올리고, 아랫입술과 턱을 내린다. 텍스처 지도가 조각나 있어 UV 를 밀 수 없으므로
            // 처음 자세의 자리(rest)로 입 둘레 정면 그림(_MouthMap)을 거꾸로 따라가 읽는다. 벌어진 틈에는 입속과 이를 그린다.
            // 모든 길이는 k 단위(키 1.7m 기준 미터), 자리는 입 가운데(입술 사이 선) 기준.
            #define GRIN_W 0.024    // 다문 입의 반 너비
            #define GRIN_XE 0.074   // 입꼬리를 당겨도 움직이지 않는 볼 끝
            struct GrinP { float S, L, G, U; };
            GrinP GrinParams(float g)
            {
                GrinP p;
                p.S = 1.05 * g;                              // 입 너비가 늘어나는 몫 (다 웃으면 두 배 남짓)
                p.L = 0.018 * pow(max(g, 0), 1.3);                   // 입꼬리가 올라가는 높이
                p.G = 0.011 * smoothstep(0.22, 1.0, g);      // 턱이 내려가며 벌어지는 높이 (처음엔 다문 채 웃는다)
                p.U = 0.0035 * smoothstep(0.3, 1.0, g);      // 윗입술이 들려 이가 보인다
                return p;
            }
            float GrinA(float y) { return y >= 0 ? exp(-y * y / (0.011 * 0.011)) : exp(-y * y / (0.020 * 0.020)); }   // 가로로 당기는 몫 (입술 줄에서 멀어지면 준다)
            float GrinIX(float qx, float S, float a)   // 당겨진 x → 원래 x
            {
                float ax = abs(qx), e = GRIN_W * (1 + S * a), sx = ax;
                if (ax <= e) sx = ax / (1 + S * a);
                else if (ax < GRIN_XE) sx = GRIN_W + (ax - e) * (GRIN_XE - GRIN_W) / max(GRIN_XE - e, 1e-4);
                return qx < 0 ? -sx : sx;
            }
            float GrinC(float ax) { return ax <= GRIN_W ? (ax / GRIN_W) * (ax / GRIN_W) : pow(saturate(1 - (ax - GRIN_W) / (GRIN_XE - GRIN_W)), 1.5); }
            float GrinOpen(float ax) { return pow(saturate(1 - (ax / GRIN_W) * (ax / GRIN_W)), 0.6); }
            float GrinDy(float2 s, GrinP p, bool upper)   // 원래 자리 s 가 위아래로 옮겨 가는 만큼
            {
                float ax = abs(s.x);
                float ly = s.y >= 0 ? exp(-s.y * s.y / (0.028 * 0.028)) : exp(-s.y * s.y / (0.022 * 0.022));
                float dy = p.L * GrinC(ax) * ly;   // 입꼬리와 볼이 올라간다
                if (upper) dy += p.U * saturate(1 - (ax / GRIN_W) * (ax / GRIN_W)) * exp(-s.y * s.y / (0.012 * 0.012));
                else
                {
                    float t = smoothstep(0, -0.02, s.y);                // 아랫입술(입 모양) → 턱(넓게)
                    float wide = smoothstep(GRIN_XE, 0.03, ax);
                    float fall = 1 - smoothstep(-0.035, -0.085, s.y);   // 턱 끝 아래(목)는 그대로
                    dy -= p.G * lerp(GrinOpen(ax), wide, t) * fall;
                }
                return dy;
            }
            float2 GrinInv(float2 q, GrinP p, bool upper)   // 보이는 자리 q 로 옮겨 온 원래 자리
            {
                float2 s = float2(q.x, upper ? max(q.y, 0) : min(q.y, 0));
                [unroll] for (int it = 0; it < 5; it++)
                {
                    s.x = GrinIX(q.x, p.S, GrinA(s.y));
                    s.y = q.y - GrinDy(s, p, upper);
                }
                // 입술 사이의 어두운 줄은 벌어진 틈 속으로 들어간다 (입술 가장자리에 검은 테가 남지 않게)
                float cr = 0.0016 * smoothstep(0, 0.004, p.G + p.U) * exp(-s.y * s.y / (0.004 * 0.004)) * saturate(1 - (s.x / GRIN_W) * (s.x / GRIN_W));
                s.y += upper ? cr : -cr;
                return s;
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
                UNITY_BRANCH
                if (_Fade > 0.001) clip(frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - _Fade * 1.001);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half4 m = lerp(half4(0, 1, 0, 0), SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv), _HasMaps);
                half skin = saturate(m.r * 2 - 1), cloth = saturate(1 - m.r * 2), hair = 1 - skin - cloth, ao = lerp(1, m.g, lerp(0.85, _ClothAO, cloth));
                // 덧칠: 밑의 밝기를 따라 물든다 (흰 셔츠의 얼룩은 밝고, 어두운 바지의 피는 검붉다)
                half4 over = SAMPLE_TEXTURE2D(_OverMap, sampler_OverMap, i.uv);
                base.rgb = lerp(base.rgb, over.rgb * (0.35 + 0.9 * Luminance(base.rgb)), over.a * _Over);

                // 웃음: 입술·볼·턱을 옮긴 그림, 벌어진 틈의 입속과 이
                half grinW = 0, mouthIn = 0, teethK = 0;
                half3 mouthCol = 0;
                UNITY_BRANCH
                if (_Grin > 0.001)
                {
                    float3 r3 = (i.rest - _Mouth.xyz) / _Mouth.w;
                    float2 q = r3.xy;
                    half zw = smoothstep(-0.045, -0.028, r3.z);   // 얼굴 앞면만 (턱 밑의 목·귀 뒤는 아니다)
                    if (zw > 0 && abs(q.x) < _MouthRect.x && q.y < _MouthRect.y && q.y > -_MouthRect.z)
                    {
                        GrinP p = GrinParams(_Grin);
                        // 입술 사이 선(원래 y 0)이 옮겨 간 두 줄: 윗입술 아래끝 yU, 아랫입술 위끝 yL
                        float sx0 = GrinIX(q.x, p.S, 1), a0 = abs(sx0);
                        float yU = p.L * GrinC(a0) + p.U * saturate(1 - (a0 / GRIN_W) * (a0 / GRIN_W));
                        float yL = p.L * GrinC(a0) - p.G * GrinOpen(a0);
                        float gap = yU - yL;
                        mouthIn = smoothstep(0, 0.0006, min(yU - q.y, q.y - yL)) * zw * step(1e-5, gap);
                        // 입술·볼: 거꾸로 따라가 원래 자리의 그림을 읽는다
                        float2 sg = GrinInv(q, p, q.y > (yU + yL) * 0.5);
                        float2 muv = float2((sg.x + _MouthRect.x) / (2 * _MouthRect.x), (sg.y + _MouthRect.z) / (_MouthRect.y + _MouthRect.z));
                        half3 warped = SAMPLE_TEXTURE2D(_MouthMap, sampler_MouthMap, muv).rgb * _BaseColor.rgb;
                        grinW = saturate(length(q - sg) / 0.0012) * zw;
                        base.rgb = lerp(base.rgb, warped, grinW);
                        if (mouthIn > 0)
                        {
                            float u = saturate(a0 / GRIN_W);                     // 0 가운데 ~ 1 입꼬리
                            // 윗니: 윗입술 바로 밑에서 내려온다. 가운데 앞니가 크고 옆으로 갈수록 좁고 어둡다 (잇몸 활)
                            float ax = abs(q.x);
                            float tau = 0.030 * asin(min(ax / 0.030, 0.999)) / 0.0088;   // 잇몸 활을 따라 잰 자리 (이 하나 8.8mm)
                            float ft = frac(tau);
                            float th = min(0.0056, gap * 0.62) * (1 - u * u * u) * (0.86 + 0.14 * sin(3.14159 * ft));
                            float tl = min(0.0030, gap * 0.28) * (1 - u * u);
                            half seam = 1 - smoothstep(0.015, 0.07, min(ft, 1 - ft));   // 이 사이 (가운데 앞니 사이가 x 0)
                            half upperT = smoothstep(-0.0003, 0.0003, q.y - (yU - th));
                            half lowerT = smoothstep(-0.0003, 0.0003, (yL + tl) - q.y);
                            half side = lerp(1, 0.18, smoothstep(0.25, 0.95, u));      // 입꼬리 쪽은 그늘
                            half under = lerp(0.62, 1, saturate((yU - q.y) / max(th, 1e-4)));   // 윗입술 그늘 바로 밑은 조금 어둡다
                            half3 tooth = half3(0.88, 0.85, 0.76) * side * (1 - 0.38 * seam);
                            half3 toothUp = tooth * lerp(1, 0.8, saturate((yU - q.y) / max(th, 1e-4))) * under;
                            half3 toothLo = tooth * 0.55;
                            // 입속: 검붉고, 아래 가운데에 혀가 어렴풋하다
                            half tongue = saturate(1 - u * 1.4) * saturate(1 - abs((q.y - yL) / max(gap, 1e-4) - 0.28) * 3.5);
                            half3 cave = lerp(half3(0.045, 0.012, 0.014), half3(0.16, 0.045, 0.045), tongue * 0.8);
                            mouthCol = lerp(cave, toothUp, upperT);
                            mouthCol = lerp(mouthCol, toothLo, lowerT * (1 - upperT));
                            teethK = max(upperT, lowerT * 0.6) * side;
                        }
                    }
                }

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
                // 입속과 이는 살결 효과를 받지 않는다 (붉게 번지지 않고, 그늘이 깊다)
                albedo = lerp(albedo, mouthCol, mouthIn);
                skin *= 1 - mouthIn;
                cloth *= 1 - mouthIn;
                hair *= 1 - mouthIn;
                ao = lerp(ao, lerp(0.22, 0.85, teethK), mouthIn);

                // 젖음: 머리카락과 위를 보는 옷(어깨)이 물을 먹어 어둡고, 살과 머리에 물기가 번들거린다
                half wetCloth = cloth * saturate(normalize(i.normalWS).y * 1.7 - 0.15) * _Wet;
                albedo *= 1 - 0.45 * hair * _Wet - 0.38 * wetCloth;

                half3 nts = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).rgb * 2 - 1;
                // 옷: 큰 주름은 줄이고 천의 잔결은 남긴다. 12-15 전에는 옷만 1.5배로 키워 젖은 찰흙처럼 구겨져 보였다
                half2 fold = SAMPLE_TEXTURE2D_BIAS(_NormalMap, sampler_NormalMap, i.uv, 3).rg * 2 - 1;
                nts.xy = lerp(nts.xy, fold * _ClothFold + (nts.xy - fold) * _ClothWeave, cloth);
                nts.xy *= _Bump * _HasMaps * (1 - 0.8 * lid) * (1 - 0.85 * max(grinW, mouthIn));   // 옮긴 그림 밑의 요철은 원래 자리 것이라 지운다
                nts.z = max(nts.z, 0.2);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 n = normalize(i.tangentWS.xyz * nts.x + bitangent * nts.y + i.normalWS * nts.z);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 ns = normalize(lerp(n, normalize(i.normalWS), 0.85));

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.smoothness = lerp(0.12, cloth * 0.15 + hair * 0.14 + skin * 0.40, _HasMaps) * _Gloss;
                s.smoothness = saturate(s.smoothness + _Wet * (hair * 0.15 + skin * 0.28) + wetCloth * 0.35);   // 머리는 조금만: 번들거리는 바탕이 잔머리 층 틈으로 흰 점처럼 비쳤다 (12-19). 젖은 윤기는 NightHair 가 낸다
                s.smoothness = lerp(s.smoothness, lerp(0.3, 0.55, teethK), mouthIn);   // 젖은 이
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
