using UnityEngine;

// 설정 (PLAN_STEAM 6-3, 12-08). PlayerPrefs 에 둔다. 제목 화면과 일시정지에서 같은 화면을 연다 (UI/GameController.PauseScreen.cs).
//  - 언어는 Lang(PlayerPrefs "lang"), 해상도·전체 화면은 Unity 가 스스로 기억한다 (Screen).
//  - 명령줄 -look 이 있으면(봇·시안 비교) 화면 질감 설정은 그것을 덮지 않는다.
//  - 밝기·그래픽 품질·수직 동기 (12-08, PLAN_RELEASE 3-5). 명령줄 -bright <-1~1>·-quality <0~2> 는 그 실행만 덮는다 (봇 전후 비교, 저장하지 않는다).
public static class GameSettings
{
    public static float Master = 1f, Music = 1f, Sfx = 1f, Amb = 1f;   // 처음엔 모두 1 (예전 소리 그대로)
    public static float LookSens = 1f;          // 마우스 감도 배율 (계산대·순찰·출근길 모두)
    public static int TextSpeed = 1;            // 0 느리게, 1 보통, 2 빠르게, 3 바로
    public static bool ReduceFlash;             // 번쩍임 줄이기: 조명이 한 번에 바뀌지 않고 따라간다 (StoreWorld.SetLights)
    public static bool ScreenLook = true;       // 화면 질감 (NightLook B). 끄면 A
    public static float Brightness;             // 밝기 −1~1 (0 은 예전 그대로). 화면 값(sRGB)에 감마로 건다: 검정은 검정 그대로 (NightLook.SetBrightness)
    public static bool BrightnessSet;           // 처음 켤 때 밝기 맞추기를 마쳤는가 (안 했으면 제목 화면에 밝기 맞추기를 먼저 띄운다)
    public static int Quality = 2;              // 그래픽 품질 0 낮음, 1 보통, 2 높음 (RenderQuality)
    public static bool VSync = true;            // 수직 동기

    public const float LookSensMin = 0.3f, LookSensMax = 2.5f;
    public const float BrightnessMin = -1f, BrightnessMax = 1f;
    static readonly float[] TypeCps = { 22f, 38f, 75f, 2000f };   // 글자 속도 (초당 글자 수). 보통 38 은 예전 그대로
    public static float TypeSpeed { get { return TypeCps[Mathf.Clamp(TextSpeed, 0, TypeCps.Length - 1)]; } }

    static bool loaded;

    public static void Load()
    {
        loaded = true;
        Master = PlayerPrefs.GetFloat("vol_master", Master);
        Music = PlayerPrefs.GetFloat("vol_music", Music);
        Sfx = PlayerPrefs.GetFloat("vol_sfx", Sfx);
        Amb = PlayerPrefs.GetFloat("vol_amb", Amb);
        LookSens = Mathf.Clamp(PlayerPrefs.GetFloat("look_sens", LookSens), LookSensMin, LookSensMax);
        TextSpeed = Mathf.Clamp(PlayerPrefs.GetInt("text_speed", TextSpeed), 0, TypeCps.Length - 1);
        ReduceFlash = PlayerPrefs.GetInt("reduce_flash", ReduceFlash ? 1 : 0) == 1;
        ScreenLook = PlayerPrefs.GetInt("screen_look", ScreenLook ? 1 : 0) == 1;
        Brightness = Mathf.Clamp(PlayerPrefs.GetFloat("brightness", Brightness), BrightnessMin, BrightnessMax);
        BrightnessSet = PlayerPrefs.GetInt("brightness_set", 0) == 1;
        Quality = Mathf.Clamp(PlayerPrefs.GetInt("quality", Quality), 0, 2);
        VSync = PlayerPrefs.GetInt("vsync", VSync ? 1 : 0) == 1;
        float f;
        string a = Arg("-bright");
        if (a != null && float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) Brightness = Mathf.Clamp(f, BrightnessMin, BrightnessMax);
        a = Arg("-quality");
        if (a != null && float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) Quality = Mathf.Clamp(Mathf.RoundToInt(f), 0, 2);
    }

    static string Arg(string name)
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("vol_master", Master);
        PlayerPrefs.SetFloat("vol_music", Music);
        PlayerPrefs.SetFloat("vol_sfx", Sfx);
        PlayerPrefs.SetFloat("vol_amb", Amb);
        PlayerPrefs.SetFloat("look_sens", LookSens);
        PlayerPrefs.SetInt("text_speed", TextSpeed);
        PlayerPrefs.SetInt("reduce_flash", ReduceFlash ? 1 : 0);
        PlayerPrefs.SetInt("screen_look", ScreenLook ? 1 : 0);
        PlayerPrefs.SetFloat("brightness", Brightness);
        PlayerPrefs.SetInt("brightness_set", BrightnessSet ? 1 : 0);
        PlayerPrefs.SetInt("quality", Quality);
        PlayerPrefs.SetInt("vsync", VSync ? 1 : 0);
        PlayerPrefs.Save();
    }

    // 지금 값을 게임에 넣는다 (소리·화면 질감·밝기·품질). 감도·글자 속도·번쩍임은 쓰는 곳에서 바로 읽는다.
    public static void Apply()
    {
        if (!loaded) Load();
        Mix.Apply();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") < 0)
            NightLook.Apply(ScreenLook ? NightLook.Default : 'a');
        NightLook.SetBrightness(Brightness);
        RenderQuality.Apply(Quality, VSync);
    }

    public static void Defaults()
    {
        Master = 1f; Music = 1f; Sfx = 1f; Amb = 1f;
        LookSens = 1f; TextSpeed = 1; ReduceFlash = false; ScreenLook = true;
        Brightness = 0f; Quality = 2; VSync = true;   // 밝기 맞추기를 마쳤다는 표시(BrightnessSet)는 그대로
    }
}
