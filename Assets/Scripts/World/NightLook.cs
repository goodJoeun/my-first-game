using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 화면 질감 시안 (PLAN_STEAM 4-1, 12-07). 기본 볼륨(NightShift_Volume)은 그대로 두고, B·C 는 그 복사본을 고쳐 건다.
//  a 지금 그대로
//  b 낮은 채도: 채도 −30, 대비 12, 그림자에 푸른 초록, 그레인 0.25, 비네트 0.3, 색 번짐 0.1
//  c VHS: b + 화면 전체 셰이더(Night/Vhs: 가로 흐림·색 번짐·가끔 떨리는 줄·옅은 주사선), 그레인 0.3
// 기본은 B (12-07 사용자가 골랐다). 명령줄 -look a|b|c 로 바꿀 수 있다 (시안 비교·봇). 설정 화면(PLAN_STEAM 6-3)도 Apply 를 부른다.
// 신분증·수칙 노트·휴대폰 같은 IMGUI 화면은 필터를 받지 않는다 (화면 위에 그린다).
// 밝기 (12-08, PLAN_RELEASE 3-5): 설정의 밝기(−1~1)를 감마(2^(−0.8×밝기), 0.57~1.74)로 바꿔 Night/Vhs 패스가 화면 값(sRGB)에 건다.
//  검정(0)과 흰색(1)은 그대로 두고 어두운 쪽만 들어 올리거나 내린다 (선형 값에 더하면 검정이 떠서 뿌옇다: PLAN_STEAM 4-1 함정).
//  0 이면 패스를 건너뛴다(A·B 는 예전 그대로).
public static class NightLook
{
    public const char Default = 'b';
    public static char Current = Default;
    public static float VhsAmount;   // NightVhsFeature 가 읽는다 (0 이면 꺼짐)
    public static float Gamma = 1f;  // 밝기 감마 (1 이면 그대로). NightVhsFeature 가 읽는다
    static VolumeProfile baseProfile, lookProfile;
    static Volume volume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FromCommandLine()
    {
        GameSettings.Load();
        SetBrightness(GameSettings.Brightness);
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-look");
        if (i >= 0 && i + 1 < args.Length && args[i + 1].Length > 0) { Apply(char.ToLowerInvariant(args[i + 1][0])); return; }
        Apply(GameSettings.ScreenLook ? Default : 'a');   // 설정의 '화면 질감' (끄면 A)
    }

    public static void SetBrightness(float b)
    {
        Gamma = Mathf.Abs(b) < 0.005f ? 1f : Mathf.Pow(2f, -0.8f * Mathf.Clamp(b, -1f, 1f));
        Shader.SetGlobalFloat("_NightGamma", Gamma);
    }

    // 화면 값(sRGB, 0~1) v 가 지금 밝기에서 어떻게 보이는가 (밝기 맞추기 화면의 견본: IMGUI 는 패스를 받지 않아 손으로 건다)
    public static float Shade(float v) { return Mathf.Pow(Mathf.Clamp01(v), Gamma); }

    public static void Apply(char look)
    {
        if (volume == null)
        {
            volume = Object.FindAnyObjectByType<Volume>();
            if (volume == null) return;
            baseProfile = volume.sharedProfile;
        }
        if (lookProfile != null) { foreach (var c in lookProfile.components) Kill(c); Kill(lookProfile); lookProfile = null; }
        Current = look == 'b' || look == 'c' ? look : 'a';
        VhsAmount = Current == 'c' ? 1f : 0f;
        Shader.SetGlobalFloat("_VhsAmount", VhsAmount);
        if (Current == 'a') { volume.sharedProfile = baseProfile; return; }

        lookProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        lookProfile.name = "NightShift_" + Current;
        foreach (var c in baseProfile.components)
        {
            var copy = Object.Instantiate(c);
            copy.name = c.name;
            lookProfile.components.Add(copy);
        }
        ColorAdjustments color;
        if (lookProfile.TryGet(out color)) { color.saturation.Override(-30f); color.contrast.Override(12f); }
        var smh = lookProfile.Add<ShadowsMidtonesHighlights>(true);
        smh.shadows.Override(new Vector4(0.9f, 1.0f, 1.06f, -0.015f));   // 그림자에 푸른 초록
        FilmGrain grain;
        if (lookProfile.TryGet(out grain)) { grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(Current == 'c' ? 0.3f : 0.25f); }
        Vignette vig;
        if (lookProfile.TryGet(out vig)) vig.intensity.Override(0.3f);
        var ca = lookProfile.Add<ChromaticAberration>(true);
        ca.intensity.Override(0.1f);
        volume.sharedProfile = lookProfile;
    }

    static void Kill(Object o)
    {
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }
}
