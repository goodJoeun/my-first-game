using UnityEngine;

// 설정 (PLAN_STEAM 6-3, 12-08). PlayerPrefs 에 둔다. 제목 화면과 일시정지에서 같은 화면을 연다 (UI/GameController.PauseScreen.cs).
//  - 언어는 Lang(PlayerPrefs "lang"), 해상도·전체 화면은 Unity 가 스스로 기억한다 (Screen).
//  - 명령줄 -look 이 있으면(봇·시안 비교) 화면 질감 설정은 그것을 덮지 않는다.
public static class GameSettings
{
    public static float Master = 1f, Music = 1f, Sfx = 1f, Amb = 1f;   // 처음엔 모두 1 (예전 소리 그대로)
    public static float LookSens = 1f;          // 마우스 감도 배율 (계산대·순찰·출근길 모두)
    public static int TextSpeed = 1;            // 0 느리게, 1 보통, 2 빠르게, 3 바로
    public static bool ReduceFlash;             // 번쩍임 줄이기: 조명이 한 번에 바뀌지 않고 따라간다 (StoreWorld.SetLights)
    public static bool ScreenLook = true;       // 화면 질감 (NightLook B). 끄면 A

    public const float LookSensMin = 0.3f, LookSensMax = 2.5f;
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
        PlayerPrefs.Save();
    }

    // 지금 값을 게임에 넣는다 (소리·화면 질감). 감도·글자 속도·번쩍임은 쓰는 곳에서 바로 읽는다.
    public static void Apply()
    {
        if (!loaded) Load();
        Mix.Apply();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") < 0)
            NightLook.Apply(ScreenLook ? NightLook.Default : 'a');
    }

    public static void Defaults()
    {
        Master = 1f; Music = 1f; Sfx = 1f; Amb = 1f;
        LookSens = 1f; TextSpeed = 1; ReduceFlash = false; ScreenLook = true;
    }
}
