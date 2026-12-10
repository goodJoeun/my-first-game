using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 위험도를 숫자 대신 매장 안팎에서 느끼게 한다 (12-10 사용자: "플레이 화면 위쪽에 위험도를 직접 표시하는 건 별로,
// 각 위험도에 해당하는 효과를 편의점 안밖으로"). 위쪽 위험도 칸은 뺐다(정산 화면의 숫자는 그대로).
// 창밖에 선 사람·냉장고 소리(StoreWorld.Watchers.cs)에 더해, 3·5·7·9 단계마다 안팎에 하나씩 늘어난다.
//  3~ 밖: 창밖 사람 하나            안: 냉장고 소리가 무거워진다 · 앞 유리 안쪽 아래에 김이 서리기 시작
//  5~ 밖: 둘                        안: 김이 유리 가장자리를 타고 번진다 (위험도 1마다 조금씩 더)
//  7~ 밖: 셋, 유리에 바짝 선 사람 앞 유리에 입김이 번졌다 줄었다 한다
//                                   안: 냉장고 소리가 가끔 끊기고 그때 냉장고 불도 꺼졌다 켜진다 · 화면 가장자리가 어두워진다
//  9  밖: 넷, 거의 다 유리에 바짝   안: 김이 유리 아래쪽을 덮는다 · 낮은 심장 소리 · 화면 색이 빠진다
//  10 배드 엔딩 (정전, 형광등이 모두 꺼진다)
// 창밖 사람과 같이 계산대 일을 하는 동안만(브리핑·손님·반응·부탁·깨어남) 있고 순찰·출근길·아침에는 천천히 걷힌다.
// 손님 판별 단서와 겹치지 않게 형광등(그림자)·CCTV·시계·차임·발소리는 건드리지 않는다. 출입문 유리에는 김을 두지 않는다(열린다).
public partial class StoreWorld
{
    bool riskCounter;   // 계산대 일을 하는 중 (SetRiskAmbience)
    bool humCut;        // 냉장고 소리가 지금 끊겨 있다 (UpdateFridgeHum)

    // ---------------------------------------------------------------- 앞 유리 안쪽의 김

    const int FogPaneW = 256, FogH = 112;
    const float FogAlpha = 0.42f;
    static readonly Color FogTint = new Color(0.6f, 0.63f, 0.67f);   // 밝으면 연기처럼 보였다 (12-10 첫 시안)
    Texture2D fogTex;
    Color32[] fogPixels;
    float[] fogArrive, fogGrain;
    Material fogMat;
    readonly List<Renderer> fogRenderers = new List<Renderer>();
    float fogLevel, fogDrawn = -1f, fogNextDraw;
    bool fogTried;

    // 위험도 → 김이 유리 아래에서 차오른 높이(m 쯤). 옆 가장자리는 그 0.4배, 위는 0.25배쯤
    static float FogTarget(int risk) { return risk < 3 ? 0f : 0.12f + 0.1f * (Mathf.Min(risk, 10) - 3); }

    void SetupFog()
    {
        fogTried = true;
        if (storeRoot == null) return;
        var panes = new List<Renderer>();
        foreach (var n in new[] { "Glass_Left", "Glass_Right" })
        {
            var t = storeRoot.Find(n);
            var r = t != null ? t.GetComponent<Renderer>() : null;
            if (r != null) panes.Add(r);
        }
        if (panes.Count == 0) return;
        int w = FogPaneW * panes.Count;
        fogTex = new Texture2D(w, FogH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RiskFog" };
        fogPixels = new Color32[w * FogH];
        fogArrive = new float[w * FogH];
        fogGrain = new float[w * FogH];
        fogMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = fogTex, name = "RiskFog" };
        fogMat.color = new Color(FogTint.r, FogTint.g, FogTint.b, FogAlpha);
        for (int p = 0; p < panes.Count; p++)
        {
            var b = panes[p].bounds;
            float pw = b.size.x, ph = b.size.y, seed = 17.3f * (p + 1);
            var rnd = new System.Random(31 + p);
            for (int y = 0; y < FogH; y++)
                for (int x = 0; x < FogPaneW; x++)
                {
                    float mx = (x + 0.5f) / FogPaneW * pw, my = (y + 0.5f) / FogH * ph;
                    // 찬 유리 아래에서 차오르고, 옆 가장자리는 늦게, 위는 더 늦게 (12-10 첫 시안은 옆·위가 빨라 연기 테두리 같았다)
                    float d = Mathf.Min(my, Mathf.Min(Mathf.Min(mx, pw - mx) * 2.4f, (ph - my) * 4f));
                    int i = y * w + p * FogPaneW + x;
                    fogArrive[i] = d + (Fbm(mx * 1.4f + seed, my * 1.4f + seed * 0.5f) - 0.5f) * 0.22f;
                    // 결: 세로로 긴 물기 얼룩 + 드문드문 맺힌 물방울(조금 더 짙다)
                    float g = 0.62f + 0.38f * Mathf.PerlinNoise(mx * 7f + seed, my * 2.2f + 3.1f);
                    if (rnd.NextDouble() < 0.035) g = 1.35f;
                    fogGrain[i] = g * (1f - 0.3f * my / ph);   // 아래가 짙다
                }
            // 흘러내린 물방울 자국: 김이 지워진 가는 세로줄 (위 어딘가에서 아래 끝까지)
            for (int k = 0; k < 16; k++)
            {
                int x0 = rnd.Next(4, FogPaneW - 4), top = (int)(FogH * (0.12 + rnd.NextDouble() * 0.5));
                int wiggle = 0;
                for (int y = top; y >= 0; y--)
                {
                    if (rnd.NextDouble() < 0.08) wiggle += rnd.Next(-1, 2);
                    int x = Mathf.Clamp(x0 + wiggle, 0, FogPaneW - 1);
                    int i = y * w + p * FogPaneW + x;
                    fogGrain[i] *= y == top ? 1.5f : 0.22f;   // 맨 위는 맺힌 방울
                }
            }
            var go = new GameObject("RiskFog_" + panes[p].name);
            go.transform.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, b.min.z - 0.008f), Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = FogMesh(pw, ph, p / (float)panes.Count, (p + 1) / (float)panes.Count);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fogMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            fogRenderers.Add(mr);
        }
    }

    // 계산대 쪽(−z)을 보는 사각형. u0~u1: 두 장이 한 그림을 나눠 쓴다
    static Mesh FogMesh(float w, float h, float u0, float u1)
    {
        var m = new Mesh { name = "RiskFog" };
        m.vertices = new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
        m.uv = new[] { new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u0, 1), new Vector2(u1, 1) };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static float Fbm(float x, float y)
    {
        return Mathf.PerlinNoise(x, y) * 0.6f + Mathf.PerlinNoise(x * 2.3f + 5.1f, y * 2.3f + 1.7f) * 0.28f + Mathf.PerlinNoise(x * 5.1f + 9.3f, y * 5.1f + 3.3f) * 0.12f;
    }

    // 번진 정도 level 만큼 그린다: 가장자리에서 온 앞쪽은 옅고 깊을수록 짙다
    void DrawFog(float level)
    {
        for (int i = 0; i < fogPixels.Length; i++)
        {
            float over = level - fogArrive[i];
            if (over <= 0f) { fogPixels[i] = new Color32(255, 255, 255, 0); continue; }
            float a = Mathf.Clamp01(Mathf.Clamp01(over / 0.25f) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(over / 0.5f)) * fogGrain[i]);
            fogPixels[i] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        fogTex.SetPixels32(fogPixels);
        fogTex.Apply(false);
    }

    void UpdateFog(float light)
    {
        if (!fogTried) SetupFog();
        if (fogMat == null) return;
        float target = riskCounter && dawnAt < 0f ? FogTarget(ambienceRisk) : 0f;
        // 천천히 서리고(돌아오면 눈앞에서 번진다), 걷힐 때는 빨리
        fogLevel = Mathf.MoveTowards(fogLevel, target, Time.deltaTime * (target > fogLevel ? 0.035f : 0.3f));
        if (Mathf.Abs(fogLevel - fogDrawn) > 0.003f && Time.time >= fogNextDraw)
        {
            DrawFog(fogLevel);
            fogDrawn = fogLevel;
            fogNextDraw = Time.time + 0.06f;
        }
        bool show = fogDrawn > 0.002f;
        foreach (var r in fogRenderers) if (r != null) r.enabled = show;
        // 매장 불빛을 받아 보인다: 불이 꺼지면 같이 어두워진다
        fogMat.color = new Color(FogTint.r * light, FogTint.g * light, FogTint.b * light, FogAlpha);
    }

    // ---------------------------------------------------------------- 유리 밖 입김 (창밖 사람)

    static Texture2D breathTex;
    const float BreathMouth = 1.5f;      // 입 높이
    const float BreathReach = 0.65f;     // 유리에서 이보다 가까이 선 사람만

    static Texture2D BreathTex()
    {
        if (breathTex != null) return breathTex;
        const int s = 64;
        breathTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RiskBreath" };
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(u * u * 0.8f + v * v * 1.25f);   // 옆으로 조금 넓다
                float edge = 0.78f + 0.22f * Mathf.PerlinNoise(x * 0.11f + 3f, y * 0.11f + 7f);
                float a = Mathf.Clamp01((edge - r) / 0.45f);
                a *= a * (0.7f + 0.3f * Mathf.PerlinNoise(x * 0.4f, y * 0.4f + 11f));
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        breathTex.SetPixels32(px);
        breathTex.Apply(false);
        return breathTex;
    }

    void UpdateBreaths(float light)
    {
        bool want = riskCounter && ambienceRisk >= 7 && dawnAt < 0f;
        foreach (var w in watchers)
        {
            if (w.go == null) continue;
            if (w.breath == null)
            {
                if (!want || w.leaving || w.body == null || w.breathOff) continue;
                // 계산대 쪽을 보고 내쉰 숨이 닿는 유리 바깥면
                var mouth = WatcherPos(w) + Vector3.up * BreathMouth;
                float glassZ = StoreLayout.FrontZ + 0.078f;
                if (mouth.z - glassZ > BreathReach || mouth.z <= glassZ) { w.breathOff = true; continue; }
                var dir = new Vector3(0f, BreathMouth, -0.9f) - mouth;
                dir.y = 0f;
                dir.Normalize();
                var at = mouth + dir * ((glassZ - mouth.z) / dir.z);
                if (Mathf.Abs(at.x) < 0.88f) { w.breathOff = true; continue; }   // 출입문 유리·문틀
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "RiskBreath";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(w.go.transform, true);
                q.transform.SetPositionAndRotation(new Vector3(at.x, BreathMouth - 0.06f, glassZ), Quaternion.identity);
                q.transform.localScale = new Vector3(0.5f, 0.38f, 1f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = BreathTex(), name = "RiskBreath" };
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                w.breath = r;
                w.breathPeriod = Random.Range(3.4f, 4.6f);
                w.breathT0 = Time.time - Random.Range(0f, w.breathPeriod);
                w.breathFade = 0f;
            }
            if (w.breath == null) continue;
            // 짧게 내쉬어 번지고, 천천히 걷힌다
            float t = Mathf.Repeat((Time.time - w.breathT0) / w.breathPeriod, 1f);
            float a = t < 0.18f ? Mathf.SmoothStep(0f, 1f, t / 0.18f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.7f);
            w.breathFade = Mathf.MoveTowards(w.breathFade, want && !w.leaving ? 1f : 0f, Time.deltaTime * (w.leaving ? 3f : 0.8f));
            var m = w.breath.sharedMaterial;
            m.color = new Color(0.8f * light, 0.83f * light, 0.86f * light, 0.6f * a * w.breathFade);
            w.breath.transform.localScale = new Vector3(0.5f, 0.38f, 1f) * (0.75f + 0.35f * a);
            w.breath.enabled = w.breathFade > 0.001f;
        }
    }

    // ---------------------------------------------------------------- 냉장고 불 (소리가 끊길 때 같이)

    readonly List<Light> fridgeLights = new List<Light>();
    readonly List<float> fridgeLightBase = new List<float>();
    readonly List<Renderer> fridgeLeds = new List<Renderer>();
    readonly List<Renderer> fridgeShades = new List<Renderer>();
    Material fridgeShadeMat;
    MaterialPropertyBlock fridgeLedOff;
    bool fridgeTried, fridgeWasCut;
    float fridgeK = 1f, fridgeBackAt = -10f;

    void UpdateFridgeLights()
    {
        if (!fridgeTried)
        {
            fridgeTried = true;
            if (storeRoot != null)
            {
                foreach (var l in storeRoot.GetComponentsInChildren<Light>(true))
                    if (l.name == "FridgeLight") { fridgeLights.Add(l); fridgeLightBase.Add(l.intensity); }
                foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Fridge_Led") fridgeLeds.Add(r);
                // 냉장고 안 밝기는 거의 구운 빛이라 조명만 끄면 티가 안 났다: 유리문 바로 안쪽에 검은 판을 두어 안을 덮는다
                bool any = false;
                var fb = new Bounds();
                foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Fridge_Front") { if (!any) fb = r.bounds; else fb.Encapsulate(r.bounds); any = true; }
                if (any)
                {
                    fridgeShadeMat = new Material(Shader.Find("Sprites/Default")) { name = "RiskFridgeShade" };
                    fridgeShadeMat.color = new Color(0f, 0f, 0f, 0f);
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    q.name = "RiskFridgeShade";
                    Destroy(q.GetComponent<Collider>());
                    q.transform.SetPositionAndRotation(new Vector3(fb.max.x + 0.025f, fb.center.y, fb.center.z), Quaternion.Euler(0f, 90f, 0f));
                    q.transform.localScale = new Vector3(fb.size.z, fb.size.y, 1f);
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = fridgeShadeMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.enabled = false;
                    fridgeShades.Add(r);
                }
            }
            fridgeLedOff = new MaterialPropertyBlock();
            fridgeLedOff.SetColor("_BaseColor", new Color(0.08f, 0.09f, 0.1f));
            fridgeLedOff.SetColor("_EmissionColor", Color.black);
        }
        // 매장 불을 다른 장면이 쥐고 있을 때(깜빡임·정전)는 건드리지 않는다
        bool cut = riskCounter && humCut && darkScare == 0 && !flicker && !blackout;
        float k;
        if (cut) { k = 0.04f; fridgeWasCut = true; }
        else
        {
            if (fridgeWasCut) { fridgeWasCut = false; fridgeBackAt = Time.time; }
            float t = Time.time - fridgeBackAt;   // 다시 켜질 때 두어 번 깜빡인다
            k = t < 0.07f ? 0.9f : t < 0.17f ? 0.06f : t < 0.24f ? 1f : t < 0.31f ? 0.25f : 1f;
        }
        if (Mathf.Approximately(k, fridgeK)) return;
        fridgeK = k;
        for (int i = 0; i < fridgeLights.Count; i++) if (fridgeLights[i] != null) fridgeLights[i].intensity = fridgeLightBase[i] * k;
        foreach (var r in fridgeLeds) if (r != null) r.SetPropertyBlock(k < 0.5f ? fridgeLedOff : null);
        if (fridgeShadeMat != null) fridgeShadeMat.color = new Color(0f, 0f, 0f, 0.92f * (1f - k));
        foreach (var r in fridgeShades) if (r != null) r.enabled = k < 0.99f;
    }

    // 봇·검사용: 냉장고 소리를 지금 끊는다 (위험도 7 이상에서만 듣는다)
    public void CutFridgeHumNow() { humNextCut = Time.time; }

    // ---------------------------------------------------------------- 화면 가장자리·색 (7~ 비네트, 9~ 채도)

    Volume riskVignette, riskGrey;

    Volume RiskVolume(string name, System.Action<VolumeProfile> fill)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 40f;   // 기본 볼륨(0)·화면 질감 위에 섞는다
        v.weight = 0f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        p.name = name;
        fill(p);
        v.sharedProfile = p;
        return v;
    }

    void UpdateRiskScreen()
    {
        if (riskVignette == null)
        {
            riskVignette = RiskVolume("RiskVignette", p =>
            {
                var v = p.Add<Vignette>(true);
                v.intensity.Override(0.56f);
                v.smoothness.Override(0.5f);
                v.color.Override(Color.black);
            });
            riskGrey = RiskVolume("RiskGrey", p => p.Add<ColorAdjustments>(true).saturation.Override(-65f));   // 옷 색 단서가 남게 (기본 −30 에서 −45 쯤까지)
        }
        bool on = riskCounter && dawnAt < 0f;
        int r = ambienceRisk;
        float vig = on && r >= 7 ? Mathf.Clamp01(0.45f + 0.3f * (r - 7)) : 0f;
        float grey = on && r >= 9 ? (r >= 10 ? 0.6f : 0.45f) : 0f;
        riskVignette.weight = Mathf.MoveTowards(riskVignette.weight, vig, Time.deltaTime * (vig > riskVignette.weight ? 0.2f : 0.8f));
        riskGrey.weight = Mathf.MoveTowards(riskGrey.weight, grey, Time.deltaTime * (grey > riskGrey.weight ? 0.15f : 0.8f));
    }

    // ---------------------------------------------------------------- 심장 소리 (9~)

    AudioSource heart;
    static AudioClip heartClip;

    void UpdateHeart()
    {
        float target = riskCounter && dawnAt < 0f && ambienceRisk >= 9 ? 0.34f : 0f;
        if (heart == null)
        {
            if (target <= 0f) return;
            heart = Mix.Route(gameObject.AddComponent<AudioSource>(), Mix.Kind.Amb);
            heart.clip = HeartClip();
            heart.loop = true;
            heart.playOnAwake = false;
            heart.spatialBlend = 0f;
            heart.volume = 0f;
        }
        heart.volume = Mathf.MoveTowards(heart.volume, target, Time.deltaTime * (target > heart.volume ? 0.06f : 0.4f));
        if (heart.volume > 0.001f && !heart.isPlaying) heart.Play();
        else if (heart.volume <= 0.001f && heart.isPlaying) heart.Stop();
    }

    // 낮은 '쿵-쿵' 한 번(1.05초, 되풀이). 작은 스피커에서도 들리게 두 배 음을 조금 섞는다
    static AudioClip HeartClip()
    {
        if (heartClip != null) return heartClip;
        const int rate = 44100;
        int n = (int)(rate * 1.05f);
        var d = new float[n];
        var rnd = new System.Random(11);
        foreach (var beat in new[] { new Vector2(0f, 1f), new Vector2(0.27f, 0.62f) })
        {
            int s0 = (int)(beat.x * rate);
            float ph = 0f, lp = 0f;
            for (int i = 0; i < (int)(0.24f * rate) && s0 + i < n; i++)
            {
                float t = i / (float)rate;
                ph += 2f * Mathf.PI * Mathf.Lerp(64f, 40f, Mathf.Clamp01(t / 0.12f)) / rate;
                float env = (1f - Mathf.Exp(-t * 380f)) * Mathf.Exp(-t * 21f);
                lp += ((float)(rnd.NextDouble() * 2.0 - 1.0) - lp) * 0.02f;
                d[s0 + i] += beat.y * env * (Mathf.Sin(ph) * 0.8f + Mathf.Sin(ph * 2f) * 0.25f + lp * 1.4f);
            }
        }
        float peak = 0.0001f;
        foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < n; i++) d[i] *= 0.9f / peak;
        heartClip = AudioClip.Create("heartbeat", n, 1, rate, false);
        heartClip.SetData(d, 0);
        return heartClip;
    }

    // ---------------------------------------------------------------- 모으기

    // UpdateRiskAmbience 끝에서 (냉장고 소리를 정한 다음)
    void UpdateRiskSigns()
    {
        float light = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(lightK));
        UpdateFog(light);
        UpdateBreaths(light);
        UpdateFridgeLights();
        UpdateRiskScreen();
        UpdateHeart();
    }

    // 밤이 새로 시작할 때·정전: 바로 걷는다
    void ResetRiskSigns()
    {
        riskCounter = false;
        humCut = false;
        fogLevel = 0f;
        if (fogMat != null && fogDrawn != 0f) { DrawFog(0f); fogDrawn = 0f; }
        foreach (var r in fogRenderers) if (r != null) r.enabled = false;
        if (riskVignette != null) riskVignette.weight = 0f;
        if (riskGrey != null) riskGrey.weight = 0f;
        if (heart != null) { heart.volume = 0f; heart.Stop(); }
        fridgeWasCut = false;
        fridgeBackAt = -10f;
        UpdateFridgeLights();
    }

    // 봇·검사용
    public string RiskSignsDebug()
    {
        int breaths = 0;
        foreach (var w in watchers) if (w.go != null && w.breath != null && w.breath.enabled) breaths++;
        return " fog=" + fogLevel.ToString("F2") + " vig=" + (riskVignette != null ? riskVignette.weight : 0f).ToString("F2")
            + " grey=" + (riskGrey != null ? riskGrey.weight : 0f).ToString("F2") + " heart=" + (heart != null && heart.isPlaying ? heart.volume : 0f).ToString("F2")
            + " fridgeK=" + fridgeK.ToString("F2") + " humCut=" + humCut + " breaths=" + breaths;
    }
}
