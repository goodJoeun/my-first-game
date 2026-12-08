using System.Collections.Generic;
using UnityEngine;

// 일시정지·설정 (PLAN_STEAM 6-3, 12-08).
//  - Esc: 열린 창(노트·폰·신분증 등)이 있으면 그것을 먼저 닫고, 없으면 일시정지 메뉴. 메뉴에서 Esc 는 한 단계 뒤로.
//    출근길·퇴근길은 Esc 가 지금처럼 건너뛰기라 멈추지 않는다. 붙잡힌 장면·정신을 차리는 동안도 멈추지 않는다.
//  - 멈추면 GameTime.Pause (timeScale 0, 소리 멈춤, GameTime.Now 정지). 순찰 남은 시간·호출벨·형체·줄 인내심도 그대로 선다.
//  - 메뉴: 계속 / 설정 / 수칙 노트 / 처음으로 (확인을 거친다. 그날 밤 처음 출근할 때 저장한 곳에서 다시 시작한다).
//  - 설정은 제목 화면과 같은 화면이다. 언어는 제목 화면에서만 바꾼다 (진행 중인 밤의 글이 섞이지 않게).
//  - 창이 포커스를 잃으면(Alt+Tab) 저절로 멈춘다. 봇(-botmode)은 빼고.
public partial class GameController
{
    enum Menu { None, Pause, Settings, ConfirmTitle, Endings, Credits }   // Endings·Credits: GameController.EndingsScreen.cs
    Menu menu = Menu.None;
    float menuAt;
    Vector2 settingsScroll;
    static readonly bool BotRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-botmode") >= 0;

    public bool MenuOpen { get { return menu != Menu.None; } }

    bool CanPause
    {
        get
        {
            if (Caught || WakeDark || phase == Phase.Wake) return false;
            return phase == Phase.Briefing || phase == Phase.Event || phase == Phase.Reaction || phase == Phase.Patrol ||
                   phase == Phase.Errand || phase == Phase.Settlement || phase == Phase.DayEnd;
        }
    }

    void Start()
    {
        GameSettings.Apply();   // 믹서는 Awake 뒤에야 값을 받는다
    }

    void OpenPause()
    {
        if (menu != Menu.None || !CanPause) return;
        menu = Menu.Pause;
        menuAt = Time.unscaledTime;
        GameTime.Pause(true);
        Ui.PaperSound();
    }

    void CloseMenu()
    {
        menu = Menu.None;
        GameTime.Pause(false);
    }

    void OpenSettings()
    {
        menu = Menu.Settings;
        menuAt = Time.unscaledTime;
        settingsScroll = Vector2.zero;
    }

    // Esc·닫기: 한 단계 뒤로
    void MenuBack()
    {
        switch (menu)
        {
            case Menu.Settings:
            case Menu.ConfirmTitle:
                if (GameTime.Paused) { menu = Menu.Pause; menuAt = Time.unscaledTime; } else menu = Menu.None;
                break;
            default: CloseMenu(); break;
        }
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus && !BotRun && menu == Menu.None && CanPause) OpenPause();
    }

    // 처음 화면으로: 그날 밤은 출근할 때 저장한 곳에서 다시 시작한다 (나쁜 엔딩의 '처음으로'와 같은 길)
    void LeaveToTitle()
    {
        CloseMenu();
        if (!string.IsNullOrEmpty(startSnapshot)) state = JsonUtility.FromJson<GameState>(startSnapshot);
        notesOpen = phoneOpen = eatOpen = false;
        rackOpen = cardOpen = billsOpen = talkOpen = reqOpen = transitOpen = false;
        if (world != null) { world.ResetDay(); world.SetMood(null); }
        phase = Phase.Title;
    }

    // ---------------------------------------------------------------- 그리기 (OnGUI 맨 위)

    void DrawMenu(float W, float H)
    {
        if (menu == Menu.None) return;
        float a = Ui.Appear(Time.unscaledTime - menuAt, 0.18f);
        Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.62f * a));
        Ui.Vignette(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.8f * a));
        GUI.color = new Color(1f, 1f, 1f, a);
        switch (menu)
        {
            case Menu.Pause: DrawPauseMenu(W, H); break;
            case Menu.Settings: DrawSettings(W, H); break;
            case Menu.ConfirmTitle: DrawConfirmTitle(W, H); break;
            case Menu.Endings: DrawEndings(W, H); break;
            case Menu.Credits: DrawCredits(W, H); break;
        }
        GUI.color = Color.white;
    }

    void DrawPauseMenu(float W, float H)
    {
        const float pw = 360f;
        var r = new Rect(W / 2 - pw / 2, H / 2 - 170, pw, 340);
        Ui.Panel(r, 10f);
        Ui.Label(new Rect(r.x, r.y + 22, r.width, 34), Lang.T("일시정지"), Ui.St(26, true, TextAnchor.MiddleCenter, true, false), Ui.Text);
        Ui.HLine(r.center.x - 40, r.y + 66, 80, Ui.A(Ui.Accent, 0.6f));
        float x = r.x + 30, w = r.width - 60, y = r.y + 86;
        if (Ui.Button(new Rect(x, y, w, 46), Lang.T("계속"), Ui.Look.Primary, "Esc")) { CloseMenu(); return; }
        y += 56;
        if (Ui.Button(new Rect(x, y, w, 46), Lang.T("설정"))) { OpenSettings(); return; }
        y += 56;
        bool notesOk = phase != Phase.DayEnd && phase != Phase.Settlement;
        GUI.enabled = notesOk;
        if (Ui.Button(new Rect(x, y, w, 46), Lang.T("수칙 노트")))
        {
            GUI.enabled = true;
            CloseMenu();
            if (!notesOpen) ToggleNotes();
            return;
        }
        GUI.enabled = true;
        y += 56;
        if (Ui.Button(new Rect(x, y, w, 46), Lang.T("처음으로"))) { menu = Menu.ConfirmTitle; menuAt = Time.unscaledTime; }
    }

    void DrawConfirmTitle(float W, float H)
    {
        const float pw = 520f;
        var r = new Rect(W / 2 - pw / 2, H / 2 - 120, pw, 240);
        Ui.Panel(r, 10f);
        Ui.Label(new Rect(r.x + 30, r.y + 26, r.width - 60, 30), Lang.T("처음 화면으로 갈까요?"), Ui.St(22, true, TextAnchor.MiddleCenter, true, false), Ui.Text);
        Ui.Label(new Rect(r.x + 34, r.y + 70, r.width - 68, 70),
            Lang.F("오늘 밤({0}일차)은 출근할 때 저장한 곳부터 다시 하게 됩니다.", state.day), Ui.St(16, false, TextAnchor.UpperCenter), Ui.Dim);
        float bw = (r.width - 60 - 14) / 2f, y = r.yMax - 70;
        if (Ui.Button(new Rect(r.x + 30, y, bw, 46), Lang.T("처음으로"), Ui.Look.Danger)) { LeaveToTitle(); return; }
        if (Ui.Button(new Rect(r.x + 30 + bw + 14, y, bw, 46), Lang.T("취소"), Ui.Look.Secondary, "Esc")) MenuBack();
    }

    // ---------------------------------------------------------------- 설정

    List<Vector2Int> resolutions;

    List<Vector2Int> Resolutions()
    {
        if (resolutions != null) return resolutions;
        resolutions = new List<Vector2Int>();
        foreach (var r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (v.x >= 960 && v.y >= 540 && !resolutions.Contains(v)) resolutions.Add(v);
        }
        var now = new Vector2Int(Screen.width, Screen.height);
        if (!Screen.fullScreen && !resolutions.Contains(now)) resolutions.Add(now);
        resolutions.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.y.CompareTo(q.y));
        return resolutions;
    }

    void DrawSettings(float W, float H)
    {
        const float pw = 760f, rowH = 44f;
        float ph = Mathf.Min(H - 60f, 620f);
        var r = new Rect(W / 2 - pw / 2, H / 2 - ph / 2, pw, ph);
        Ui.Panel(r, 10f);
        Ui.Label(new Rect(r.x + 32, r.y + 18, 400, 34), Lang.T("설정"), Ui.St(26, true, TextAnchor.MiddleLeft, true, false), Ui.Text);
        if (Ui.Button(new Rect(r.xMax - 152, r.y + 18, 124, 36), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) { MenuBack(); return; }
        Ui.HLine(r.x + 24, r.y + 66, r.width - 48, new Color(1f, 1f, 1f, 0.1f));

        var labelSt = Ui.St(16, true, TextAnchor.MiddleLeft, false, false);
        var noteSt = Ui.St(13, false, TextAnchor.MiddleLeft, false, false);
        float lx = r.x + 36, cx = r.x + 250, cw = r.xMax - 36 - cx;
        float y = r.y + 80;
        bool changed = false;

        // 언어 (제목 화면에서만)
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("언어"), labelSt, Ui.Text);
        bool langOk = phase == Phase.Title;
        GUI.enabled = langOk;
        int cur = System.Array.IndexOf(Lang.Codes, Lang.Current);
        int pick = Segments(new Rect(cx, y + 5, 260, rowH - 10), Lang.Names, cur);
        GUI.enabled = true;
        if (pick != cur && pick >= 0) SetLanguage(Lang.Codes[pick]);
        if (!langOk) Ui.Label(new Rect(cx + 276, y, cw - 276, rowH), Lang.T("처음 화면에서 바꿀 수 있습니다"), noteSt, Ui.Mute);
        y += rowH + 6;

        // 소리
        changed |= VolumeRow(ref y, lx, cx, cw, rowH, labelSt, Lang.T("전체 소리"), ref GameSettings.Master);
        changed |= VolumeRow(ref y, lx, cx, cw, rowH, labelSt, Lang.T("음악"), ref GameSettings.Music);
        changed |= VolumeRow(ref y, lx, cx, cw, rowH, labelSt, Lang.T("효과음"), ref GameSettings.Sfx);
        changed |= VolumeRow(ref y, lx, cx, cw, rowH, labelSt, Lang.T("환경음"), ref GameSettings.Amb);
        if (changed) Mix.Apply();

        // 마우스 감도
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("마우스 감도"), labelSt, Ui.Text);
        float s = Ui.Slider(new Rect(cx + 8, y, cw - 80, rowH), GameSettings.LookSens, GameSettings.LookSensMin, GameSettings.LookSensMax);
        s = Mathf.Round(s * 10f) / 10f;
        if (!Mathf.Approximately(s, GameSettings.LookSens)) { GameSettings.LookSens = s; changed = true; }
        Ui.Label(new Rect(cx + cw - 60, y, 60, rowH), GameSettings.LookSens.ToString("0.0") + "×", Ui.St(15, false, TextAnchor.MiddleRight, false, false), Ui.Dim);
        y += rowH;

        // 글자 속도
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("글자 속도"), labelSt, Ui.Text);
        int ts = Segments(new Rect(cx, y + 5, cw, rowH - 10), new[] { Lang.T("느리게"), Lang.T("보통"), Lang.T("빠르게"), Lang.T("바로") }, GameSettings.TextSpeed);
        if (ts != GameSettings.TextSpeed) { GameSettings.TextSpeed = ts; changed = true; }
        y += rowH + 6;

        // 화면: 창 모드 / 전체 화면, 해상도
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("화면"), labelSt, Ui.Text);
        int fs = Segments(new Rect(cx, y + 5, 240, rowH - 10), new[] { Lang.T("창 모드"), Lang.T("전체 화면") }, Screen.fullScreen ? 1 : 0);
        if (fs != (Screen.fullScreen ? 1 : 0))
            Screen.fullScreenMode = fs == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        var res = Resolutions();
        var now = new Vector2Int(Screen.width, Screen.height);
        int ri = res.IndexOf(now);
        float rx = cx + 256;
        if (Ui.Button(new Rect(rx, y + 5, 40, rowH - 10), "<") && res.Count > 0) SetResolution(res[ri <= 0 ? res.Count - 1 : ri - 1]);
        Ui.Label(new Rect(rx + 44, y, cw - 256 - 88, rowH), now.x + " × " + now.y, Ui.St(15, false, TextAnchor.MiddleCenter, false, false), Ui.Text);
        if (Ui.Button(new Rect(cx + cw - 40, y + 5, 40, rowH - 10), ">") && res.Count > 0) SetResolution(res[ri < 0 || ri >= res.Count - 1 ? 0 : ri + 1]);
        y += rowH + 6;

        // 번쩍임 줄이기
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("번쩍임 줄이기"), labelSt, Ui.Text);
        int rf = Segments(new Rect(cx, y + 5, 200, rowH - 10), new[] { Lang.T("끔"), Lang.T("켬") }, GameSettings.ReduceFlash ? 1 : 0);
        if ((rf == 1) != GameSettings.ReduceFlash) { GameSettings.ReduceFlash = rf == 1; changed = true; }
        Ui.Label(new Rect(cx + 216, y, cw - 216, rowH), Lang.T("형광등 깜빡임·정전을 부드럽게"), noteSt, Ui.Mute);
        y += rowH + 6;

        // 화면 질감
        Ui.Label(new Rect(lx, y, 200, rowH), Lang.T("화면 질감"), labelSt, Ui.Text);
        int sl = Segments(new Rect(cx, y + 5, 200, rowH - 10), new[] { Lang.T("끔"), Lang.T("켬") }, GameSettings.ScreenLook ? 1 : 0);
        if ((sl == 1) != GameSettings.ScreenLook)
        {
            GameSettings.ScreenLook = sl == 1;
            changed = true;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") < 0) NightLook.Apply(GameSettings.ScreenLook ? NightLook.Default : 'a');
        }
        Ui.Label(new Rect(cx + 216, y, cw - 216, rowH), Lang.T("낮은 채도·필름 입자"), noteSt, Ui.Mute);

        if (Ui.Button(new Rect(r.x + 32, r.yMax - 58, 180, 40), Lang.T("기본값으로")))
        {
            GameSettings.Defaults();
            Mix.Apply();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-look") < 0) NightLook.Apply(NightLook.Default);
            changed = true;
        }
        if (changed) GameSettings.Save();
    }

    bool VolumeRow(ref float y, float lx, float cx, float cw, float rowH, GUIStyle labelSt, string label, ref float v)
    {
        Ui.Label(new Rect(lx, y, 200, rowH), label, labelSt, Ui.Text);
        float n = Ui.Slider(new Rect(cx + 8, y, cw - 80, rowH), v, 0f, 1f);
        n = Mathf.Round(n * 100f) / 100f;
        Ui.Label(new Rect(cx + cw - 60, y, 60, rowH), Mathf.RoundToInt(n * 100f) + "%", Ui.St(15, false, TextAnchor.MiddleRight, false, false), Ui.Dim);
        y += rowH;
        if (Mathf.Approximately(n, v)) return false;
        v = n;
        return true;
    }

    // 나란히 붙은 단추 중 하나 (지금 것은 밝게). 고른 번호를 돌려준다.
    static int Segments(Rect r, string[] labels, int cur)
    {
        float w = r.width / labels.Length;
        int pick = cur;
        for (int i = 0; i < labels.Length; i++)
        {
            var b = new Rect(r.x + w * i + (i > 0 ? 2f : 0f), r.y, w - (i > 0 ? 2f : 0f), r.height);
            if (Ui.Button(b, labels[i], i == cur ? Ui.Look.Primary : Ui.Look.Secondary) && i != cur) pick = i;
        }
        return pick;
    }

    void SetResolution(Vector2Int v)
    {
        Screen.SetResolution(v.x, v.y, Screen.fullScreenMode);
    }

    // 언어를 바꾸면 데이터를 다시 불러 번역을 거친다 (제목 화면에서만). 게임 세계에 이미 그린 글 일부는 다시 시작해야 바뀐다.
    void SetLanguage(string code)
    {
        if (code == Lang.Current) return;
        Lang.Set(code);
        Lang.Save(code);
        repo = new DataRepository();
        repo.Load();
    }
}
