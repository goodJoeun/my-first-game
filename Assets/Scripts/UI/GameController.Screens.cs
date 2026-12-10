using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// 화면 그리기 (IMGUI). 좌표는 가상 해상도(높이 720) 단위이고, 그리기 도구는 Ui (NightUi.cs) 에 있다.
// 3D 매장이 보이도록 화면 대부분은 비워 두고 패널만 반투명으로 얹는다.
public partial class GameController
{
    const float ChoiceW = 290f;                      // 오른쪽 최종 판단 버튼 너비
    const float DialogY = 446f, DialogH = 168f;      // 대화창
    const float ToolY = 630f, HintY = 688f;          // 도구 버튼 줄, 맨 아래 조작 안내 줄
    // 손님 응대 화면의 가운데 세로 띠(손님 몸·계산대 위 물건·발치 그림자)는 비워 둔다 (PLAN_POLISH 3-2).
    // 포스기·대화창은 왼쪽, 관찰·판단 버튼은 오른쪽 가장자리에 붙인다.
    const float CenterHalf = 180f;
    static float SideW(float W) { return Mathf.Clamp(W / 2f - CenterHalf - 40f, 380f, 560f); }
    // 넓은 대화창: 왼쪽 끝에서 판단 단추 앞까지 (판단 뒤 반응 창·심부름 창과 같다). 아주 넓은 화면에서는 읽기 좋게 960 까지
    static float WideDialogW(float W) { return Mathf.Min(W - 80f - ChoiceW - 16f, 960f); }
    Rect dialogRect, choiceRect;     // 이번 프레임에 그린 대화창·판단 버튼 (그 위를 누르면 물건을 찍지 않는다)
    float dialogBoxW;                // 지난 프레임의 대화창 너비. 계산대 보기로 좁아지면 줄이 늘어나니 맨 아래로 다시 내린다 (12-09, 16:10 에서 새 줄이 잘렸다)

    Phase shownPhase = (Phase)(-1);
    float phaseAt;            // 지금 화면이 뜬 시각 (나타나기 효과)
    bool notesShown;
    float notesAt;
    int typedCount;           // 대화창이 본 줄 수
    float typedAt;            // 마지막 줄이 나오기 시작한 시각 (타자 효과)
    float arrivedAt;          // 손님이 계산대 앞에 선 시각
    float reactionAt;
    string shownPatrolMessage;
    float patrolMessageAt;
    bool notesDuty;           // 노트의 '업무' 쪽 (순찰·잡무·물류·교대, PLAN_STEAM 5-2)
    bool notesWork;           // 업무 쪽 가운데 '업무'(잡무·워크인·물류·교대) 쪽. false 면 '순찰'(평소 매장·바깥 점검표) 쪽 (12-08)
    bool notesFull;           // 자세히 보기: 모든 수칙을 원래 문장(points)으로. 기본은 간단히 (cues, 수칙 하나를 한 덩어리로)
    Vector2 obsScroll, reactionScroll;
    readonly List<string> reactionLines = new List<string>();

    static readonly Regex tags = new Regex("<[^>]+>");
    static string Strip(string s) { return tags.Replace(s ?? "", ""); }

    void OnGUI()
    {
        Ui.Begin(gameObject);
        float W = Ui.W, H = Ui.H, now = GameTime.Now;
        if (phase != shownPhase)
        {
            shownPhase = phase;
            phaseAt = now;
            NoteEnding();   // 엔딩 모음 기록 (GameController.EndingsScreen.cs)
            if (phase == Phase.Ending) StartEndingScene();   // 엔딩 장면 (같은 파일)
            if (phase == Phase.Reaction) { reactionAt = now; reactionScroll = Vector2.zero; }
        }
        if (notesOpen != notesShown) { notesShown = notesOpen; notesAt = now; Ui.PaperSound(); }
        if (log.Count != typedCount) { typedAt = now; typedCount = log.Count; }

        bool notesPhase = phase != Phase.Title && phase != Phase.DayEnd && phase != Phase.BadEnding && phase != Phase.Ending && phase != Phase.Commute && phase != Phase.Home;   // 출근길·퇴근길엔 노트가 없다
        if (Caught || WakeDark) notesPhase = false;   // 붙잡혀 정신을 잃은 동안은 노트·폰·위쪽 HUD 도 없다 (GameController.Threat.cs)
        HandleKeys(notesPhase);

        if (world == null) Ui.Box(new Rect(0, 0, W, H), new Color(0.03f, 0.03f, 0.04f));

        // 수칙 노트가 열려 있으면 그 밑의 화면은 그리기만 하고 클릭·스크롤은 받지 않는다.
        // (IMGUI 는 먼저 그린 버튼이 입력을 먼저 가져가서, 노트 위를 눌러도 밑의 버튼이 눌린다.)
        var evType = Event.current.type;
        bool inputEvent = evType != EventType.Repaint && evType != EventType.Layout;
        bool covered = (notesPhase && notesOpen) || WakeDark || menu != Menu.None;   // 붙잡힌 뒤 아직 검은 동안·일시정지·설정 메뉴 밑의 화면은 누를 수 없다
        if (!(covered && inputEvent))
        {
            Ui.Interactive = !covered;
            if (notesPhase)
            {
                bool quiet = QuietPatrolHud;
                if (quiet) GUI.color = new Color(1f, 1f, 1f, PatrolHudAlpha);   // 순찰 중 위쪽 HUD 는 흐리게
                DrawHud(W);
                GUI.color = Color.white;
                // 맨 아래 조작 안내가 밝은 계산대 위에서도 읽히게 (손님 쪽 단서는 가리지 않도록 낮게). 순찰은 안내가 보일 때만
                if (phase != Phase.Patrol || PatrolHintsShown) Ui.FadeUp(new Rect(0, H - 110, W, 110), new Color(0f, 0f, 0f, 0.8f));
            }
            GUI.color = new Color(1f, 1f, 1f, Ui.Appear(now - phaseAt, 0.35f));
            // 넓은 대화창 밑의 계산대 물건은 대화창보다 먼저 클릭을 받는다 (12-08: 대화창을 넓혀 물건을 덮게 됐다. 테두리는 아래 CounterPicking 이 대화창 위에 그린다)
            if (evType == EventType.MouseDown && phase == Phase.Event && dialogWide && !talkOpen && !reqOpen && !transitOpen) CounterPicking();
            switch (phase)
            {
                case Phase.Title: DrawTitle(W, H); break;
                case Phase.Briefing: DrawBriefing(W, H); break;
                case Phase.Event: DrawEvent(W, H); break;
                case Phase.Reaction: DrawReaction(W, H); break;
                case Phase.Patrol: DrawPatrol(W, H); break;
                case Phase.Errand: DrawErrand(W, H); break;
                case Phase.Commute: DrawCommute(W, H); break;
                case Phase.Home: DrawHome(W, H); break;
                case Phase.Settlement: DrawSettlement(W, H); break;
                case Phase.DayEnd: DrawDayEnd(W, H); break;
                case Phase.BadEnding: DrawBadEnding(W, H); break;
                case Phase.Ending: DrawEnding(W, H); break;
            }
            CounterPicking();   // 계산대 위 물건 찍기 (버튼이 먼저 클릭을 가져간 뒤에)
            GUI.color = Color.white;
            Ui.Interactive = true;
        }

        GUI.enabled = true;
        if (notesPhase && !(menu != Menu.None && inputEvent))
        {
            Ui.Interactive = menu == Menu.None;
            if (notesOpen) DrawNotes(W, H);
            else
            {
                if (QuietPatrolHud) GUI.color = new Color(1f, 1f, 1f, PatrolHudAlpha);
                DrawNotesButton(W);
                if (toastText != null && GameTime.Now - toastAt < ToastSec) GUI.color = Color.white;   // 점장 메신저 알림은 또렷하게
                DrawPhoneButton(W);
                GUI.color = Color.white;
            }
            Ui.Interactive = true;
        }
        if (menu == Menu.None) HandleTalkClick();
        DrawCaught(W, H);   // 붙잡힌 뒤 검은 화면 → 계산대에서 정신을 차린다 (GameController.Threat.cs). 맨 위에
        DrawMenu(W, H);     // 일시정지·설정 (GameController.PauseScreen.cs). 그보다 위에
        Ui.End();
    }

    // 대화는 화면을 눌러도 넘어간다 (Enter 와 같다). 버튼·스크롤바가 먼저 가져간 클릭은 여기까지 오지 않는다.
    void HandleTalkClick()
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0 || notesOpen) return;
        if (phoneOpen)   // 폰 바깥을 누르면 닫힌다 (Esc·P 와 같다)
        {
            var v = new Vector2(e.mousePosition.x / Ui.S, e.mousePosition.y / Ui.S);
            if (phoneRect.width > 0 && !phoneRect.Contains(v)) { phoneOpen = false; Ui.Click(); e.Use(); }
            return;
        }
        switch (phase)
        {
            case Phase.Briefing:
                if (!SeniorTalking) return;
                SeniorEnter(); break;
            case Phase.Commute:
                if (CommuteLineNow() == null && world.Commute != StoreWorld.CommuteStage.Arrived) return;
                CommuteEnter(); break;
            case Phase.Home: HomeEnter(); break;
            case Phase.Reaction:
                if (!Ui.TypedDone(reaction, GameTime.Now - reactionAt)) reactionAt = -999f;
                else { Ui.Click(); AfterReaction(); }
                break;
            default: return;
        }
        e.Use();
    }

    // ---------------------------------------------------------------- 키보드

    void HandleKeys(bool notesPhase)
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None) return;
        if (Caught || phase == Phase.Wake) return;   // 붙잡힌 동안·정신을 차리는 동안 (GameController.Threat.cs)
        var k = e.keyCode;
        if (menu != Menu.None) { if (k == KeyCode.Escape) { Ui.Click(); MenuBack(); } e.Use(); return; }   // 일시정지·설정 (GameController.PauseScreen.cs): Esc 만 받는다
        if (phase == Phase.Ending && EndingScenePlaying && (k == KeyCode.Escape || k == KeyCode.Return || k == KeyCode.KeypadEnter || k == KeyCode.Space))
        { Ui.Click(); SkipEndingScene(); e.Use(); return; }   // 엔딩 장면 넘기기 (GameController.EndingsScreen.cs)
        if (notesPhase && k == KeyCode.Tab) { Ui.Click(); ToggleNotes(); e.Use(); return; }
        if (k == KeyCode.Escape)
        {
            if (notesPhase && notesOpen) { ToggleNotes(); e.Use(); }
            else if (phoneOpen) { phoneOpen = false; Ui.Click(); e.Use(); }
            else if (phase == Phase.Commute) { Ui.Click(); EndCommute(); e.Use(); }
            else if (phase == Phase.Home) { Ui.Click(); EndHome(); e.Use(); }
            else if (SeniorTalking) { Ui.Click(); SeniorFinish(); e.Use(); }
            else if (phase == Phase.Event && (rackOpen || cardOpen || billsOpen || talkOpen || reqOpen || transitOpen)) { rackOpen = cardOpen = billsOpen = talkOpen = reqOpen = transitOpen = false; Ui.Click(); e.Use(); }
            else if (CanPause) { OpenPause(); e.Use(); }   // 닫을 창이 없으면 일시정지
            return;
        }
        if (notesPhase && notesOpen) { NotesKey(k, e); return; }
        if (k == KeyCode.P && (phoneOpen || PhoneAllowed)) { Ui.Click(); TogglePhone(); e.Use(); return; }

        bool enter = k == KeyCode.Return || k == KeyCode.KeypadEnter;
        switch (phase)
        {
            case Phase.Briefing:
                if (SeniorTalking) { if (enter) { e.Use(); SeniorEnter(); } break; }   // 하은의 인수인계 말 (GameController.Senior.cs)
                if (enter && notesRead && !HandoverPending) { Ui.Click(); e.Use(); StartWork(); }
                break;
            case Phase.Commute:
                if (enter) { e.Use(); CommuteEnter(); }
                break;
            case Phase.Home:
                if (enter) { e.Use(); HomeEnter(); }
                break;
            case Phase.Reaction:
                if (k == KeyCode.C && world != null && !phoneOpen) { Ui.Click(); e.Use(); ToggleCctvView(); break; }   // 손님을 보낸 뒤에도 CCTV 를 본다 (계산대 연출)
                if (!enter) break;
                e.Use();
                if (!Ui.TypedDone(reaction, GameTime.Now - reactionAt)) reactionAt = -999f;
                else { Ui.Click(); AfterReaction(); }
                break;
            case Phase.Settlement:
                if (enter) { Ui.Click(); e.Use(); FinishDay(); }
                break;
            case Phase.DayEnd:
                if (enter && !DemoLocked && repo.HasDay(state.day) && !state.Has("D" + state.day + "_cleared")) { Ui.Click(); e.Use(); StartDay(); }
                break;
            case Phase.Event:
                // 교통카드 충전 금액을 넣는 동안 숫자 키는 금액이다
                if (transitOpen)
                {
                    char c = k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9 ? (char)('0' + (k - KeyCode.Alpha0))
                           : k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9 ? (char)('0' + (k - KeyCode.Keypad0))
                           : k == KeyCode.Backspace ? '<' : '\0';
                    if (c != '\0') { TransitKey(c); e.Use(); break; }
                    if (enter) { ConfirmTransit(); e.Use(); break; }
                }
                int i = -1;
                if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) i = k - KeyCode.Alpha1;
                else if (k >= KeyCode.Keypad1 && k <= KeyCode.Keypad9) i = k - KeyCode.Keypad1;
                if (k == KeyCode.Q && arrived && world != null) { Ui.Click(); e.Use(); ToggleCounterView(); break; }
                if (k == KeyCode.C && world != null && !notesOpen && !phoneOpen) { Ui.Click(); e.Use(); ToggleCctvView(); break; }
                if (i >= 0 && PoliceAsking) { Ui.Click(); e.Use(); PoliceAnswer(i); break; }   // 경찰의 물음에 대답 (GameController.Police.cs)
                if (i >= 0 && arrived && current.choices != null && i < current.choices.Length && !NeedCigarette(current.choices[i]) && !NeedScan(current.choices[i]) && !PoliceBusy)
                {
                    Ui.Click();
                    e.Use();
                    Choose(current.choices[i]);
                }
                else if (enter) { PoliceHurry(); typedAt = -999f; e.Use(); }   // 다 찍힌 줄이면 경찰의 다음 말로
                break;
        }
    }

    bool NeedCigarette(string choice) { return choice == "sell" && cigWant >= 0 && !cigFetched; }   // 담배를 먼저 건네야 한다

    void ToggleNotes()
    {
        notesOpen = !notesOpen;
        if (notesOpen) { notesDuty = phase == Phase.Patrol; notesWork = false; notesScroll = Vector2.zero; }
        else notesRead = true;
    }

    // ---------------------------------------------------------------- 위쪽 정보 (날짜·시각·급여·위험도)

    void DrawHud(float W)
    {
        Ui.FadeDown(new Rect(0, 0, W, 130), new Color(0f, 0f, 0f, 0.72f));
        const float y = 16f;
        var cap = Ui.St(13, true, TextAnchor.UpperLeft, false, false);

        Ui.LabelShadow(new Rect(30, y, 120, 18), Lang.F("{0}일차", day.day), cap, Ui.Accent);
        Ui.LabelShadow(new Rect(28, y + 13, 140, 40), currentTime, Ui.St(32, true, TextAnchor.UpperLeft, false, false), Ui.Text);
        Ui.VLine(142, y + 4, 44, new Color(1f, 1f, 1f, 0.16f));

        // 급여 칸은 12-09 에 뺐다
        if (FirstDayStep != 0) return;   // 1일차 출근 화면: 위험도는 첫 손님을 받을 때부터 (아직 쓸 데가 없다)
        Ui.LabelShadow(new Rect(162, y, 160, 18), Lang.T("위험도"), cap, Ui.Mute);
        RiskMeter(162, y + 27, state.risk);
    }

    void RiskMeter(float x, float y, int risk)
    {
        const float cw = 16f, ch = 12f, gap = 3f;
        bool high = risk >= RiskLimit * 0.7f;
        float pulse = high ? 0.6f + 0.4f * Ui.Pulse(6f) : 1f;
        for (int i = 0; i < RiskLimit; i++)
        {
            var c = new Rect(x + i * (cw + gap), y, cw, ch);
            if (i < risk)
            {
                var col = Color.Lerp(Ui.Accent, Ui.Danger, i / (float)(RiskLimit - 1));
                Ui.Shadow(c, 5f, Ui.A(col, 0.35f * pulse));
                Ui.Box(c, Ui.A(col, pulse), 2f);
            }
            else
            {
                Ui.Box(c, new Color(0f, 0f, 0f, 0.45f), 2f);
                Ui.Outline(c, new Color(1f, 1f, 1f, 0.14f), 1f, 2f);
            }
        }
        Ui.LabelShadow(new Rect(x + RiskLimit * (cw + gap) + 6f, y - 5f, 80f, 22f), risk + " / " + RiskLimit,
            Ui.St(15, true, TextAnchor.MiddleLeft, false, false), high ? Ui.Danger : Ui.Dim);
    }

    void DrawNotesButton(float W)
    {
        var r = new Rect(W - 214, 16, 190, 42);
        bool nudge = phase == Phase.Briefing && !notesRead && !SeniorTalking && FirstDayStep != 1;   // 1일차는 시재를 센 뒤에 노트를 권한다
        if (nudge) Ui.Shadow(r, 16f, Ui.A(Ui.Accent, 0.2f + 0.35f * Ui.Pulse(4f)));
        if (Ui.Button(r, Lang.T("수칙 노트"), nudge ? Ui.Look.Primary : Ui.Look.Secondary, "Tab")) ToggleNotes();
        if (nudge)
            Ui.LabelShadow(new Rect(r.x - 520, r.y, 500, r.height), Lang.T("근무를 시작하기 전에 수칙부터 읽으세요  ▶"),
                Ui.St(15, true, TextAnchor.MiddleRight, false, false), Ui.A(Ui.Accent, 0.6f + 0.4f * Ui.Pulse(4f)));
    }

    // ---------------------------------------------------------------- 제목·하루 끝·엔딩

    void DrawTitle(float W, float H)
    {
        var full = new Rect(0, 0, W, H);
        Ui.Box(full, new Color(0f, 0f, 0f, world == null ? 1f : 0.4f));
        Ui.FadeRight(new Rect(0, 0, W * 0.72f, H), new Color(0f, 0f, 0f, 0.88f));
        Ui.Vignette(full, new Color(0f, 0f, 0f, 0.95f));

        const float x = 96f;
        float t = GameTime.Now;
        // 형광등처럼 가끔 떨리는 제목
        float flick = 1f;
        if (!GameSettings.ReduceFlash && Mathf.PerlinNoise(t * 1.7f, 0.3f) > 0.74f) flick = Mathf.PerlinNoise(t * 37f, 0.9f) > 0.5f ? 0.45f : 0.9f;
        var titleSt = Ui.St(70, true, TextAnchor.MiddleLeft, true, false);
        string name = Lang.T("새벽 3시 편의점");
        Ui.Shadow(new Rect(x, 236, Ui.Width(name, titleSt), 36), 50f, Ui.A(Ui.Accent, 0.11f * flick));
        Ui.LabelShadow(new Rect(x + 2, 180, 600, 22), RunRules.Demo ? Lang.F("체험판  ·  {0}일차까지", RunRules.DemoLastDay) : Lang.T("야간 아르바이트  ·  7일"),
            Ui.St(15, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
        Ui.LabelShadow(new Rect(x - 2, 206, 1000, 96), name, titleSt, Ui.A(Ui.Text, flick));
        Ui.LabelShadow(new Rect(x + 2, 304, 700, 26), Lang.T("사람이 아닌 것을 가려내세요."), Ui.St(18, false, TextAnchor.UpperLeft, false, false), Ui.Dim);
        Ui.HLine(x + 2, 346, 240, Ui.A(Ui.Accent, 0.5f));

        float y = 374;
        const float step = 48f, bh = 46f;
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("새로 시작"), Ui.Look.Menu)) { NewGame(); return; }
        y += step;
        GUI.enabled = SaveFile.Exists();
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("이어하기"), Ui.Look.Menu)) { GUI.enabled = true; Continue(); return; }
        GUI.enabled = true;
        y += step;
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("엔딩 모음"), Ui.Look.Menu)) { OpenEndings(); return; }   // GameController.EndingsScreen.cs
        y += step;
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("설정"), Ui.Look.Menu)) { OpenSettings(); return; }   // GameController.PauseScreen.cs
        y += step;
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("크레딧"), Ui.Look.Menu)) { OpenCredits(); return; }
        y += step;
        if (Ui.Button(new Rect(x - 16, y, 340, bh), Lang.T("종료"), Ui.Look.Menu)) Quit();

        string ver = Debug.isDebugBuild ? Lang.F("v{0}  ·  개발 중 빌드", Application.version) : "v" + Application.version;   // 출시 빌드(BuildGame)는 버전만
        Ui.Label(new Rect(40, H - 38, 400, 20), ver,Ui.St(13, false, TextAnchor.UpperLeft, false, false), Ui.Mute);
        Ui.Label(new Rect(W - 440, H - 38, 400, 20), Lang.T("헤드폰을 쓰고 플레이하길 권합니다"), Ui.St(13, false, TextAnchor.UpperRight, false, false), Ui.Mute);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Backdrop(float W, float H, Color edge)
    {
        var full = new Rect(0, 0, W, H);
        Ui.Box(full, new Color(0f, 0f, 0f, world == null ? 1f : 0.8f));
        Ui.Vignette(full, edge);
    }

    void StatCard(Rect r, string head, string value, Color c)
    {
        Ui.Panel(r);
        Ui.Label(new Rect(r.x, r.y + 14, r.width, 18), head, Ui.St(13, true, TextAnchor.MiddleCenter, false, false), Ui.Mute);
        Ui.Label(new Rect(r.x, r.y + 34, r.width, 32), value, Ui.St(24, true, TextAnchor.MiddleCenter, false, false), c);
    }

    void DrawDayEnd(float W, float H)
    {
        if (DemoLocked) { DrawDemoEnd(W, H); return; }   // 데모 (GameController.DemoScreen.cs)
        bool hasNext = repo.HasDay(state.day) && !state.Has("D" + state.day + "_cleared");
        Backdrop(W, H, new Color(0f, 0f, 0f, 0.9f));
        Ui.Label(new Rect(0, 150, W, 22), hasNext ? Lang.F("{0}일차 근무 종료", (state.day - 1)) : Lang.T("근무 종료"), Ui.St(15, true, TextAnchor.MiddleCenter, false, false), Ui.Accent);
        Ui.LabelShadow(new Rect(0, 176, W, 64), hasNext ? Lang.T("하루가 끝났습니다") : Lang.T("여기까지 플레이 가능합니다"), Ui.St(44, true, TextAnchor.MiddleCenter, true, false), Ui.Text);

        const float cw = 220f;
        StatCard(new Rect(W / 2 - cw / 2, 268, cw, 80), Lang.T("위험도"), state.risk + " / " + RiskLimit, state.risk >= RiskLimit * 0.7f ? Ui.Danger : Ui.Text);

        float y = 384;
        if (!hasNext)
        {
            Ui.Label(new Rect(0, 366, W, 22), Lang.T("다음 날은 아직 준비 중입니다."), Ui.St(16, false, TextAnchor.MiddleCenter, false, false), Ui.Dim);
            y = 404;
        }
        if (hasNext && Ui.Button(new Rect(W / 2 - 160, y, 320, 54), Lang.T("다음 날 출근"), Ui.Look.Primary, "Enter")) { StartDay(); return; }
        if (Ui.Button(new Rect(W / 2 - 160, hasNext ? y + 66 : y, 320, 48), Lang.T("처음으로"), Ui.Look.Secondary)) phase = Phase.Title;
    }

    const float BadSceneSeconds = 3.6f;   // 정전 뒤 매장에서 벌어지는 일을 먼저 보여 준다 (StoreWorld.BadEndScene)

    void DrawBadEnding(float W, float H)
    {
        if (world != null && GameTime.Now - phaseAt < BadSceneSeconds) return;
        Backdrop(W, H, new Color(0.35f, 0.02f, 0.02f, 0.55f + 0.3f * Ui.Pulse(1.3f)));
        float t = GameTime.Now;
        var ts = Ui.St(60, true, TextAnchor.MiddleCenter, true, false);
        var tr = new Rect(0, 150, W, 80);
        if (!GameSettings.ReduceFlash && Mathf.PerlinNoise(t * 2.1f, 0.2f) > 0.7f)   // 가끔 화면이 어긋난다 (번쩍임 줄이기면 없다)
        {
            Ui.Label(new Rect(tr.x - 4, tr.y, tr.width, tr.height), Lang.T("배드 엔딩"), ts, new Color(0.2f, 0.9f, 1f, 0.35f));
            Ui.Label(new Rect(tr.x + 4, tr.y + 1, tr.width, tr.height), Lang.T("배드 엔딩"), ts, new Color(1f, 0.1f, 0.1f, 0.5f));
        }
        Ui.LabelShadow(tr, Lang.T("배드 엔딩"), ts, Ui.Danger);
        Ui.Label(new Rect(W / 2 - 380, 256, 760, 120), Lang.T("위험도가 한계에 닿았다. 형광등이 모두 꺼지고, 카운터 앞에 서 있는 것이 누구인지 이제야 알 것 같다."),
            Ui.St(19, false, TextAnchor.UpperCenter), Ui.Text);
        if (Ui.Button(new Rect(W / 2 - 160, 400, 320, 54), Lang.T("이 날 다시 시작"), Ui.Look.Primary)) { RetryDay(); return; }
        if (Ui.Button(new Rect(W / 2 - 160, 466, 320, 48), Lang.T("처음으로"), Ui.Look.Secondary)) phase = Phase.Title;
    }

    void DrawEnding(float W, float H)
    {
        EndingData e;
        repo.Endings.TryGetValue(state.ending ?? "", out e);
        int n = System.Array.IndexOf(RunRules.EndingOrder, state.ending) + 1;
        // 엔딩 장면 (GameController.EndingsScreen.cs): 처음 몇 초는 장면만, 그다음 글이 옅은 어둠 위로
        bool scene = world != null && world.EndingSceneOn;
        float t = GameTime.Now - phaseAt;
        if (scene && t < StoreWorld.EndingSceneSec)
        {
            DrawEndingScene(W, H, t);
            if (Event.current.type == EventType.MouseDown && menu == Menu.None) { Ui.Click(); SkipEndingScene(); Event.current.Use(); }
            return;
        }
        float a = scene ? Ui.Appear(t - StoreWorld.EndingSceneSec, 1.1f) : 1f;
        var full = new Rect(0, 0, W, H);
        if (scene)
        {
            Ui.Box(new Rect(0, 0, W, 78), Color.black);
            Ui.Box(new Rect(0, H - 78, W, 78), Color.black);
            Ui.Box(full, new Color(0f, 0f, 0f, 0.38f * a));
            Ui.FadeUp(new Rect(0, 36, W, 70), new Color(0f, 0f, 0f, 0.42f * a));   // 글 뒤만 조금 더 어둡게
            Ui.Box(new Rect(0, 106, W, 400), new Color(0f, 0f, 0f, 0.42f * a));
            Ui.FadeDown(new Rect(0, 506, W, 90), new Color(0f, 0f, 0f, 0.42f * a));
            Ui.Vignette(full, new Color(0f, 0f, 0f, 0.8f * a));
        }
        else Backdrop(W, H, new Color(0f, 0f, 0f, 0.9f));
        GUI.color = new Color(1f, 1f, 1f, a);
        Ui.Label(new Rect(0, 112, W, 22), Lang.F("엔딩 {0} / {1}", n, RunRules.EndingOrder.Length), Ui.St(15, true, TextAnchor.MiddleCenter, false, false), Ui.Accent);
        Ui.LabelShadow(new Rect(0, 138, W, 70), e != null ? e.title : state.ending, Ui.St(48, true, TextAnchor.MiddleCenter, true, false), Ui.Text);
        Ui.HLine(W / 2 - 60, 222, 120, Ui.A(Ui.Accent, 0.6f));
        Ui.LabelShadow(new Rect(W / 2 - 400, 246, 800, 210), e != null ? e.text : "", Ui.St(19, false, TextAnchor.UpperCenter), Ui.Text);
        if (Ui.Button(new Rect(W / 2 - 206, 528, 200, 50), Lang.T("크레딧"), Ui.Look.Secondary)) { GUI.color = Color.white; OpenCredits(); return; }
        if (Ui.Button(new Rect(W / 2 + 6, 528, 200, 50), Lang.T("처음으로"), Ui.Look.Secondary)) { GUI.color = Color.white; EndingToTitle(); return; }
        GUI.color = Color.white;
    }

    // ---------------------------------------------------------------- 출근 (브리핑)

    // 화면 위쪽의 상황 설명. 다음에 그릴 y 를 돌려준다.
    float Narration(float y, string text, float W)
    {
        if (string.IsNullOrEmpty(text)) return y;
        var st = Ui.St(19);
        float w = W - 80, th = Ui.Height(text, st, w - 54);
        var r = new Rect(40, y, w, th + 30);
        Ui.Panel(r);
        Ui.Box(new Rect(r.x + 16, r.y + 15, 3, r.height - 30), Ui.Accent, 1.5f);
        Ui.Label(new Rect(r.x + 34, r.y + 15, w - 54, th), text, st, Ui.Text);
        return r.yMax + 14;
    }

    void DrawBriefing(float W, float H)
    {
        if (briefing == null) return;
        if (SeniorTalking) { DrawSeniorTalk(W, H); return; }   // 하은이 계산대 건너편에서 인수인계를 한다 (UI/GameController.HandoverScreen.cs)
        int step = FirstDayStep;
        float y = Narration(86, briefing.narration + dayNote, W), top = y;
        if (step != 1) y = Memo(new Rect(54, y + 16, 500, 0), briefing.memo);
        if (step == 0 || step == 3) Radio(new Rect(54, y + 22, 500, 0), briefing.radio);
        DrawHandover(W, H, top);   // 시재 점검·교대 (UI/GameController.HandoverScreen.cs)

        var st = Ui.St(16, false, TextAnchor.MiddleLeft, false, false);
        if (notesRead && !HandoverPending)
        {
            Ui.Circle(new Vector2(46, H - 56), 4f, Ui.Calm);
            Ui.LabelShadow(new Rect(58, H - 68, 500, 24), handoverToday != null ? Lang.T("수칙을 확인했고 인수인계를 받았다.") : Lang.T("수칙을 확인했다."), st, Ui.Calm);
        }
        else if (step == 1) Ui.LabelShadow(new Rect(40, H - 68, 640, 24), Lang.T("하은이 알려 준 대로 금고 시재를 세고 인수인계에 서명한다."), st, Ui.Text);
        else if (!notesRead) Ui.LabelShadow(new Rect(40, H - 68, 600, 24), Lang.T("수칙 노트를 먼저 읽어야 근무를 시작할 수 있다."), st, Ui.Text);
        else Ui.LabelShadow(new Rect(40, H - 68, 640, 24), Lang.T("금고 시재를 세고 인수인계에 서명해야 근무를 시작할 수 있다."), st, Ui.Text);
        if (step == 1 || step == 2) return;   // 1일차: 근무 시작 단추는 수칙까지 읽은 뒤에 나온다
        GUI.enabled = notesRead && !notesOpen && !HandoverPending;
        if (Ui.Button(new Rect(W - 40 - 260, H - 40 - 56, 260, 56), Lang.T("근무 시작"), Ui.Look.Primary, "Enter")) StartWork();
        GUI.enabled = true;
    }

    // 1일차 출근은 한꺼번에 띄우지 않고 차례로 연다 (PLAN_POLISH 3-1): 하은의 말 → 금고 시재 → 수칙 노트 → 근무 시작.
    // 0 = 차례 없음(2일차부터·출근 화면 밖), 1 = 시재를 세는 중, 2 = 수칙을 읽을 차례, 3 = 근무를 시작할 수 있다.
    // 수칙이 공개되는 날은 그대로다. 보여 주는 차례만 바꾼다.
    int FirstDayStep
    {
        get
        {
            if (state == null || state.day != 1 || phase != Phase.Briefing) return 0;
            if (HandoverPending) return 1;
            return notesRead ? 3 : 2;
        }
    }

    // 계산대에 붙은 노란 메모지. 아래 끝 y 를 돌려준다.
    float Memo(Rect r, string text)
    {
        var st = Ui.St(18, false, TextAnchor.UpperLeft, true);
        float th = Ui.Height(text, st, r.width - 48);
        r.height = th + 74;
        Ui.Shadow(r, 14f, new Color(0f, 0f, 0f, 0.55f), 7f);
        Ui.Box(r, new Color(0.97f, 0.88f, 0.52f));
        Ui.Grain(r, new Color(0.55f, 0.42f, 0.10f, 0.18f));
        Ui.FadeUp(new Rect(r.x, r.yMax - 40, r.width, 40), new Color(0.55f, 0.42f, 0.10f, 0.16f));
        Ui.Tape(new Rect(r.center.x - 55, r.y - 13, 110, 26), -3f);
        Ui.Label(new Rect(r.x + 24, r.y + 22, 300, 20), Lang.T("점장 메모"), Ui.St(14, true, TextAnchor.UpperLeft, false, false), Ui.A(Ui.Ink, 0.65f));
        Ui.HLine(r.x + 24, r.y + 46, r.width - 48, Ui.A(Ui.Ink, 0.22f));
        Ui.Label(new Rect(r.x + 24, r.y + 56, r.width - 48, th), text, st, Ui.Ink);
        return r.yMax;
    }

    // 계산대 밑의 작은 라디오
    void Radio(Rect r, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var st = Ui.St(17);
        float th = Ui.Height(text, st, r.width - 48);
        r.height = th + 66;
        var lcd = new Color(0.55f, 0.92f, 0.62f);
        Ui.Shadow(r, 14f, new Color(0f, 0f, 0f, 0.5f), 6f);
        Ui.Box(r, new Color(0.085f, 0.09f, 0.10f, 0.95f), 10f);
        Ui.FadeDown(new Rect(r.x, r.y, r.width, 40), new Color(1f, 1f, 1f, 0.04f));
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.09f), 1f, 10f);
        float y = r.y + 16;
        Ui.Circle(new Vector2(r.x + 27, y + 9), 4f, Ui.A(Ui.Danger, 0.5f + 0.5f * Ui.Pulse(3f)));
        Ui.Label(new Rect(r.x + 40, y, 100, 18), Lang.T("라디오"), Ui.St(14, true, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        Ui.Label(new Rect(r.x + 96, y, 120, 18), "FM 89.1", Ui.St(14, true, TextAnchor.MiddleLeft, false, false), lcd);
        for (int i = 0; i < 7; i++)
        {
            float lv = Mathf.PerlinNoise(GameTime.Now * 6f + i * 1.7f, i * 0.37f);
            float bh = 3f + lv * 14f;
            Ui.Box(new Rect(r.xMax - 70 + i * 6, y + 17 - bh, 4, bh), Ui.A(lcd, 0.8f), 1f);
        }
        Ui.HLine(r.x + 24, r.y + 46, r.width - 48, new Color(1f, 1f, 1f, 0.07f));
        Ui.Label(new Rect(r.x + 24, r.y + 54, r.width - 48, th), text, st, Ui.Text);
    }

    // ---------------------------------------------------------------- 손님 응대

    void DrawEvent(float W, float H)
    {
        bool customer = current.truth == "human" || current.truth == "mimic";
        var baseColor = GUI.color;
        dialogRect = choiceRect = new Rect();
        dialogWide = false;
        float show = arrived ? Ui.Appear(GameTime.Now - arrivedAt, 0.4f) : 0f;

        // 손님 정보(관찰)는 손님이 들어와 계산대 앞에 선 뒤에 보여 준다.
        if (customer && arrived)
        {
            GUI.color = new Color(1f, 1f, 1f, baseColor.a * show);
            DrawObservation(W);
            GUI.color = baseColor;
        }
        else if (customer) Arriving(W);
        else Narration(86, current.narration, W);

        phoneRect = new Rect();
        if (phoneOpen) DrawPhone();   // 휴대폰 (UI/GameController.PhoneScreen.cs)
        else if (rackOpen) DrawRack();
        else if (cardOpen && card != null) DrawIdCard();
        else if (billsOpen && bills != null) DrawBills();
        else if (customer && arrived)
        {
            GUI.color = new Color(1f, 1f, 1f, baseColor.a * show);
            if (Policing) DrawPolicePhoto();   // 경찰이 계산대에 내려놓은 사진 (GameController.Police.cs)
            else if (Delivering) DrawInvoice(W);   // 물류 입고 송장 (UI/GameController.InvoiceScreen.cs)
            else DrawRegister(W);   // 포스기 (UI/GameController.RegisterScreen.cs)
            GUI.color = baseColor;
        }

        // 조작 안내
        var choices = current.choices;
        if (world != null)
        {
            float hx = 40;
            hx = Ui.Hint(hx, HintY, Lang.T("마우스를 화면 끝으로"), Lang.T("둘러보기"));
            hx = Ui.Hint(hx, HintY, "Space", Lang.T("정면"));
            if (world.CctvScreenCenter(out _) && !FirstDayLean) hx = Ui.Hint(hx, HintY, "C", Lang.T("CCTV 보기"));
            if (arrived && customer && (HasGoods || Delivering)) hx = Ui.Hint(hx, HintY, "Q", Lang.T("계산대 보기"));
            if (Policing && PoliceChoices != null) hx = Ui.Hint(hx, HintY, "1~" + PoliceChoices.Length, Lang.T("대답"));
            else if (arrived && choices != null && choices.Length > 0 && !PoliceBusy) hx = Ui.Hint(hx, HintY, choices.Length > 1 ? "1~" + choices.Length : "1", Lang.T("판단"));
            if (transitOpen) hx = Ui.Hint(hx, HintY, "0~9", Lang.T("충전 금액"));
            if (rackOpen || cardOpen || billsOpen || talkOpen || reqOpen || transitOpen) Ui.Hint(hx, HintY, "Esc", Lang.T("닫기"));
        }
        if (!arrived) return;

        // 대화창: 이 손님이 한 말을 모두 남기고 스크롤한다. 새 줄이 오면 맨 아래로 내린다.
        // 손님 이름(박 대리 등)이 미리 드러나지 않게, 손님이 계산대 앞에 선 뒤에 뜬다.
        // 너비 (12-08): 정면을 볼 때는 판단 단추 앞까지 넓게 (판단 뒤 반응 창과 같은 너비, 줄이 덜 꺾인다).
        // 계산대 보기(Q)로 고개를 숙이면 계산대 위 물건을 가리지 않게 왼쪽 칸 너비로 줄인다.
        GUI.color = new Color(1f, 1f, 1f, baseColor.a * show);
        float slide = (1f - show) * 14f;
        var ccam = world != null ? CounterCam : null;
        bool lookingDown = ccam != null && ccam.LookingDown;
        float dw = lookingDown ? SideW(W) : Mathf.Max(SideW(W), WideDialogW(W));
        dialogWide = dw > SideW(W) + 1f;
        var dbox = new Rect(40, DialogY + slide, dw, DialogH);
        dialogRect = new Rect(dbox.x, DialogY - 20f, dbox.width, DialogH + 20f);
        bool toBottom = log.Count != dialogLines || Mathf.Abs(dw - dialogBoxW) > 0.5f;
        dialogLines = log.Count;
        dialogBoxW = dw;
        string speaker = customer || current.type == "event" ? current.label : null;
        if (DialogueBox(dbox, speaker, log, typedAt, ref dialogScroll, toBottom, false)) { PoliceHurry(); typedAt = -999f; }   // 눌러도 Enter 와 같다

        // 도구: 확인하기(신분증·담배·지폐)와 말 걸기(단골 질문·친절)
        if (customer && reqOpen && Request != null)
        {
            // 부탁: 들어주거나 거절한다 (최종 판단이 아니다)
            float x = 40;
            if (Tool(ref x, RequestAction(Request))) DoRequest();
            if (Tool(ref x, Lang.T("거절하기"))) RefuseRequest();
            if (Tool(ref x, Lang.T("그만두기"))) reqOpen = false;
        }
        else if (customer && talkOpen)
        {
            // 말 걸기: 세 질문 가운데 하나만
            float x = 40;
            for (int q = 0; q < AskQuestions.Length; q++)
                if (Tool(ref x, Lang.T(AskQuestions[q]))) AskQuestion(q);
            if (Tool(ref x, Lang.T("그만두기"))) talkOpen = false;
        }
        else if (customer && !Policing)   // 경찰에게는 확인할 것도 말 걸 것도 없다: 묻는 말에 대답만 한다
        {
            float x = 40;
            if ((HasGoods || Delivering) && world != null)
            {
                var cam = CounterCam;
                if (Tool(ref x, cam != null && cam.LookingDown ? Lang.T("정면 보기") : Lang.T("계산대 보기"))) ToggleCounterView();
            }
            // 신분증은 카드 화면으로 직접 확인한다. 처음 누르면 손님이 건네고, 그 뒤로는 열고 닫는다.
            GUI.enabled = !askedId || card != null;
            if (!Delivering && ShowIdTool && Tool(ref x, !askedId ? Lang.T("신분증 요청") : (cardOpen ? Lang.T("신분증 닫기") : Lang.T("신분증 보기"))))   // 물류 기사는 신분증을 보이지 않는다
            {
                if (!askedId)
                {
                    askedId = true;
                    string line = current.dialogue != null ? current.dialogue.ask_id : null;
                    log.Add(string.IsNullOrEmpty(line) ? Lang.T("(신분증을 보여준다.)") : line);
                    cardOpen = card != null;
                    rackOpen = billsOpen = false;
                }
                else { cardOpen = !cardOpen; if (cardOpen) rackOpen = billsOpen = false; }
            }
            if (cigWant >= 0)
            {
                GUI.enabled = !cigFetched;
                if (Tool(ref x, cigFetched ? Lang.T("담배 건넴") : rackOpen ? Lang.T("진열장 닫기") : Lang.T("담배 꺼내기")))
                {
                    rackOpen = !rackOpen;
                    if (rackOpen) cardOpen = billsOpen = false;
                }
            }
            if (bills != null)
            {
                // 지폐는 손님이 돈을 내민 뒤에 받아서 펼쳐 볼 수 있다.
                GUI.enabled = paid || current.dialogue == null;
                if (Tool(ref x, billsOpen ? Lang.T("지폐 닫기") : Lang.T("지폐 확인")))
                {
                    billsOpen = !billsOpen;
                    if (billsOpen) cardOpen = rackOpen = false;
                }
            }
            if (Request != null)
            {
                GUI.enabled = req == Req.Pending && !transitOpen;
                string cap = req == Req.Pending ? (transitOpen ? Lang.T("충전 중") : Lang.T("부탁 들어주기")) : req == Req.Refused ? Lang.T("부탁 거절함") : Lang.T("부탁 들어줌");
                if (Tool(ref x, cap)) { reqOpen = true; talkOpen = false; }
            }
            GUI.enabled = !talked;
            if (!FirstDayLean && Tool(ref x, talked ? Lang.T("말 걸었음") : Lang.T("말 걸기"))) { talkOpen = true; reqOpen = false; }
            GUI.enabled = true;
            bool ask = CanAskLast(), kind = current.kindness != null && !string.IsNullOrEmpty(current.kindness.label);
            if (ask || kind)
            {
                GUI.enabled = true;
                Ui.VLine(x + 4, ToolY + 8, 26, new Color(1f, 1f, 1f, 0.16f));
                x += 18;
            }
            // 단골 확인 질문과 친절 행동은 최종 판단이 아니다.
            if (ask)
            {
                GUI.enabled = !askedLast;
                if (Tool(ref x, Lang.T("지난번에 뭐 사셨죠?"))) { askedLast = true; log.Add(AskLastLine()); }
            }
            if (kind)
            {
                GUI.enabled = !kindDone;
                if (Tool(ref x, current.kindness.label))
                {
                    kindDone = true;
                    RunTracker.Kindness(state, current);
                    log.Add(string.IsNullOrEmpty(current.kindness.text) ? "…" : current.kindness.text);
                }
            }
            GUI.enabled = true;
        }

        // 경찰이 묻는 동안에는 판단 자리에 대답 단추만 (GameController.Police.cs)
        if (PoliceBusy)
        {
            DrawPoliceOptions(W, DialogY + slide);
            GUI.color = baseColor;
            return;
        }

        // 최종 판단: 대화창 오른쪽에 세로로 (숫자 키로도 고른다)
        if (choices != null && choices.Length > 0)
        {
            int n = choices.Length;
            const float gap = 8f;
            float bh = Mathf.Min(52f, (DialogH - gap * (n - 1)) / n);
            float cx = W - 40 - ChoiceW, cy = DialogY + slide + (DialogH - (bh * n + gap * (n - 1))) / 2f;
            choiceRect = new Rect(cx, DialogY, ChoiceW, DialogH);
            for (int i = 0; i < n; i++)
            {
                bool needCig = NeedCigarette(choices[i]), needScan = !needCig && NeedScan(choices[i]), needCount = NeedCount(choices[i]);
                GUI.enabled = !needCig && !needScan && !needCount;
                string caption = needCig ? Lang.T("계산 (담배 먼저)") : needScan ? Lang.T("계산 (물건 먼저 찍기)") : needCount ? Lang.T("서명 (상자 먼저 세기)") : Label(current, choices[i]);
                var look = choices[i] == "alarm" ? Ui.Look.ChoiceDanger : Ui.Look.Choice;
                if (Ui.Button(new Rect(cx, cy + (bh + gap) * i, ChoiceW, bh), caption, look, (i + 1).ToString()))
                {
                    GUI.enabled = true;
                    GUI.color = baseColor;
                    Choose(choices[i]);
                    return;
                }
            }
            GUI.enabled = true;
        }
        GUI.color = baseColor;
    }

    bool Tool(ref float x, string text)
    {
        float w = Ui.Width(text, Ui.St(17, true, TextAnchor.MiddleCenter, false, false)) + 44f;
        bool hit = Ui.Button(new Rect(x, ToolY, w, 42), text, Ui.Look.Secondary);
        x += w + 10f;
        return hit;
    }

    // 이름표가 붙은 대화창. 마지막 줄은 타자 치듯 나온다. 눌러서 남은 글을 바로 보면 true.
    bool DialogueBox(Rect box, string speaker, List<string> lines, float typeFrom, ref Vector2 scrollPx, bool toBottom, bool nextMark)
    {
        Ui.Panel(box, 10f);
        Ui.Box(box, new Color(0f, 0f, 0f, 0.22f), 10f);   // 3D 매장 위에서도 글이 잘 읽히게 조금 더 어둡게 (12-08)
        if (!string.IsNullOrEmpty(speaker))
        {
            var ns = Ui.St(16, true, TextAnchor.MiddleLeft, false, false);
            var tag = new Rect(box.x + 22, box.y - 16, Ui.Width(speaker, ns) + 38, 32);
            Ui.Shadow(tag, 8f, new Color(0f, 0f, 0f, 0.5f), 3f);
            Ui.Box(tag, new Color(0.07f, 0.075f, 0.09f, 0.98f), 5f);
            Ui.Outline(tag, Ui.A(Ui.Accent, 0.55f), 1f, 5f);
            Ui.Circle(new Vector2(tag.x + 13, tag.center.y), 3f, Ui.Accent);
            Ui.Label(new Rect(tag.x + 23, tag.y, tag.width - 23, tag.height), speaker, ns, Ui.Accent);
        }

        var st = Ui.St(20);
        var view = new Rect(box.x + 26, box.y + 26, box.width - 40, box.height - 38);
        float tw = view.width - 18f, total = 0f;
        var hs = new float[lines.Count];
        for (int i = 0; i < lines.Count; i++) { hs[i] = Ui.Height(lines[i], st, tw); total += hs[i] + (i > 0 ? 8f : 0f); }
        if (toBottom) scrollPx.y = Ui.ScrollBottom(view, total);
        scrollPx = Ui.BeginScroll(view, scrollPx, new Rect(0, 0, tw, total));
        float y = 0f, since = GameTime.Now - typeFrom;
        for (int i = 0; i < lines.Count; i++)
        {
            bool last = i == lines.Count - 1;
            string s = lines[i];
            bool aside = s.StartsWith("(");   // (행동 묘사)
            var c = last ? (aside ? Ui.Dim : Ui.Text) : (aside ? new Color(0.62f, 0.63f, 0.67f) : Ui.Dim);   // 지난 줄도 읽히게 (12-08: 0.9 → 1)
            Ui.Label(new Rect(0, y, tw, hs[i]), last ? Ui.Typed(s, since) : s, st, c);
            y += hs[i] + 8f;
        }
        Ui.EndScroll();

        bool done = lines.Count == 0 || Ui.TypedDone(lines[lines.Count - 1], since);
        if (done && nextMark)
            Ui.Label(new Rect(box.xMax - 30, box.yMax - 26, 16, 16), "▼", Ui.St(11, false, TextAnchor.MiddleCenter, false, false), Ui.A(Ui.Accent, 0.3f + 0.7f * Ui.Pulse(5f)));
        // 스크롤바보다 나중에 둬서 스크롤바를 먼저 잡게 한다
        return !done && Ui.Interactive && GUI.Button(Ui.P(box), GUIContent.none, GUIStyle.none);
    }

    void Arriving(float W)
    {
        var st = Ui.St(16, false, TextAnchor.MiddleLeft, false, false);
        string t = Lang.T("손님이 오고 있다…");
        float w = Ui.Width(t, st) + 56;
        var r = new Rect(W - 40 - w, 86, w, 42);
        Ui.Panel(r, 21f);
        Ui.Circle(new Vector2(r.x + 22, r.center.y), 4.5f, Ui.A(Ui.Accent, 0.3f + 0.7f * Ui.Pulse(5f)));
        Ui.Label(new Rect(r.x + 38, r.y, w - 40, r.height), t, st, Ui.Dim);
    }

    void DrawObservation(float W)
    {
        float pw = Mathf.Min(440f, SideW(W)), px = W - pw - 40, py = 86, maxH = DialogY - 34 - py;
        if (world == null) { px = 40; pw = W - 80; }

        var looks = new List<string>();
        if (current.look != null) looks.AddRange(current.look);
        var face = current.appearance != null ? IdCards.MarksText(current.appearance.marks) : null;
        if (face != null) looks.Add(Lang.F("얼굴: {0}.", face));
        var facts = new List<KeyValuePair<string, string>>();
        if (current.items != null)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < current.items.Length; i++)
                sb.Append(i > 0 ? ", " : "").Append(current.items[i].name).Append(" x").Append(current.items[i].qty);
            facts.Add(new KeyValuePair<string, string>(Lang.T("구매"), sb.ToString()));
        }
        if (!string.IsNullOrEmpty(current.payment)) facts.Add(new KeyValuePair<string, string>(Lang.T("결제"), PaymentText(current.payment)));
        if (!string.IsNullOrEmpty(current.cctv)) facts.Add(new KeyValuePair<string, string>("CCTV", current.cctv));
        var seen = new List<string>();
        // 그 날의 clue_visibility 가 단서가 드러나는 정도의 상한이다. 1 이면 3초 응시해야 보인다.
        int cap = day.difficulty != null && day.difficulty.clue_visibility > 0 ? day.difficulty.clue_visibility : 3;
        if (current.clues != null)
            foreach (var c in current.clues)
            {
                if (string.IsNullOrEmpty(c.text)) continue;
                if (c.kind == "id") continue;                            // 신분증은 카드 화면에서 직접 확인
                if (c.target == "payment" && bills != null) continue;    // 지폐는 지폐 확인 화면에서 직접 확인
                if (c.target == "pos") continue;                         // 포스기 화면에서 직접 확인 (수칙 R04B)
                if (world != null && world.Renders(c.target)) continue; // 3D 로 직접 확인
                if (Mathf.Min(c.visibility, cap) >= 2 || stareShown) seen.Add(c.text);
            }

        float iw = pw - 52;
        var body = Ui.St(16);
        var key = Ui.St(13, true, TextAnchor.UpperLeft, false, false);
        var rule = new Color(1f, 1f, 1f, 0.08f);
        float Bullets(List<string> list, float y, bool draw)
        {
            foreach (var l in list)
            {
                float lh = Ui.Height(l, body, iw - 16);
                if (draw)
                {
                    Ui.Box(new Rect(2, y + 8, 5, 5), Ui.Dim, 1f);
                    Ui.Label(new Rect(16, y, iw - 16, lh), l, body, Ui.Text);
                }
                y += lh + 6;
            }
            return y;
        }
        float Content(bool draw)
        {
            float y = Bullets(looks, 0f, draw);
            if (facts.Count > 0)
            {
                y += 4; if (draw) Ui.HLine(0, y, iw, rule); y += 12;
                foreach (var f in facts)
                {
                    float lh = Ui.Height(f.Value, body, iw - 58);
                    if (draw)
                    {
                        Ui.Label(new Rect(0, y + 2, 56, 18), f.Key, key, Ui.Mute);
                        Ui.Label(new Rect(58, y, iw - 58, lh), f.Value, body, Ui.Text);
                    }
                    y += lh + 6;
                }
            }
            if (seen.Count > 0)
            {
                y += 4; if (draw) Ui.HLine(0, y, iw, rule); y += 12;
                y = Bullets(seen, y, draw);
            }
            return y;
        }

        float ch = Content(false);
        float ph = Mathf.Min(maxH, ch + 66);
        var r = new Rect(px, py, pw, ph);
        obsRect = r;
        Ui.Panel(r);
        Ui.Label(new Rect(px + 24, py + 16, 200, 18), Lang.T("관찰"), Ui.St(14, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
        Ui.HLine(px + 24, py + 42, pw - 48, rule);
        var view = new Rect(px + 24, py + 52, pw - 34, ph - 62);
        obsScroll = Ui.BeginScroll(view, obsScroll, new Rect(0, 0, iw, ch));
        Content(true);
        Ui.EndScroll();
    }

    // ---------------------------------------------------------------- 담배 진열장

    void DrawRack()
    {
        const int Cols = 8;
        var r = new Rect(40, 86, 740, 340);
        Ui.Shadow(r, 20f, new Color(0f, 0f, 0f, 0.6f), 8f);
        Ui.Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(0.10f, 0.08f, 0.06f), 9f);
        Ui.Box(r, new Color(0.30f, 0.24f, 0.18f), 6f);
        Ui.Grain(r, new Color(0.08f, 0.05f, 0.02f, 0.3f), 0.7f);
        Ui.FadeDown(new Rect(r.x, r.y, r.width, 44), new Color(0f, 0f, 0f, 0.25f));
        Ui.Label(new Rect(r.x + 18, r.y + 8, 560, 28), Lang.T("<b>담배 진열장</b>   손님이 찾는 담배를 눌러 꺼내세요"), Ui.St(17, false, TextAnchor.MiddleLeft, false, false), Ui.Text);
        if (Ui.Button(new Rect(r.xMax - 136, r.y + 6, 124, 32), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) rackOpen = false;

        var numStyle = Ui.St(15, true, TextAnchor.UpperLeft, false, false);
        var nameStyle = Ui.St(12, false, TextAnchor.LowerLeft);
        const float cw = 88, ch = 56;
        float ox = r.x + 16, oy = r.y + 46;
        for (int slot = 0; slot < rackOrder.Length; slot++)
        {
            var b = repo.Cigarettes[rackOrder[slot]];
            var cell = new Rect(ox + (slot % Cols) * (cw + 2), oy + (slot / Cols) * (ch + 2), cw, ch);
            var c = new Color(b.r, b.g, b.b);
            bool over = Ui.Over(cell);
            Ui.Box(cell, c, 2f);
            Ui.FadeDown(new Rect(cell.x, cell.y, cell.width, cell.height * 0.5f), new Color(1f, 1f, 1f, 0.12f));   // 갑 윗면 광택
            // 밝은 갑에는 검은 글씨, 어두운 갑에는 흰 글씨
            var ink = c.grayscale > 0.55f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
            Ui.Label(new Rect(cell.x + 5, cell.y + 3, cw - 10, 20), (slot + 1).ToString(), numStyle, ink);
            Ui.Label(new Rect(cell.x + 5, cell.y + 18, cw - 10, ch - 21), BrandName(b), nameStyle, ink);
            if (over)
            {
                Ui.Box(cell, new Color(1f, 1f, 1f, 0.14f), 2f);
                Ui.Outline(cell, Ui.Accent, 2f, 2f);
            }
            if (Ui.Interactive && GUI.Button(Ui.P(cell), GUIContent.none, GUIStyle.none)) { Ui.Click(); PickCigarette(slot); }
        }
    }

    // ---------------------------------------------------------------- 신분증·지폐

    // 신분증 카드. 정답을 글로 알려 주지 않는다: 생년월일·사진은 플레이어가 직접 읽고 손님과 비교한다.
    // 그림이 아니라 실제 플라스틱 카드처럼: 코드로 만든 바탕 무늬, 카드에 인쇄된 사진, 홀로그램, 직인, 코팅 광택 (UI/IdCardArt.cs)
    void DrawIdCard()
    {
        string sex = current.appearance != null ? current.appearance.sex : null;
        if (cardPhoto == null) cardPhoto = IdCardArt.Print(IdPhoto.Draw(card, IdCards.Glasses(current), sex));
        bool student = Lang.Ko(card.type) == "학생증";
        var r = new Rect(40, 82, 474, 299);   // 신분증 비율 (85.6 × 54mm). 아래에 스티커가 대화창 이름표에 닿지 않게
        float k = r.width / 500f;               // 안쪽 배치는 너비 500 기준으로 적고 줄인다
        System.Func<float, float, float, float, Rect> At = (x, y, w, h) => new Rect(r.x + x * k, r.y + y * k, w * k, h * k);
        System.Func<int, int> Px = n => Mathf.RoundToInt(n * k);
        IdCardArt.Card(r, student);

        var ink = new Color(0.09f, 0.10f, 0.13f, 0.94f);
        var soft = new Color(0.20f, 0.23f, 0.30f, 0.9f);
        var paper = new Color(0.93f, 0.95f, 0.97f);
        Ui.Label(At(26, 20, 300, 34), card.type, Ui.St(Px(26), true, TextAnchor.UpperLeft, true, false), ink);
        string hanja = IdCards.Hanja(card.name);
        Ui.Label(At(26, 66, 320, 32), card.name + (hanja != null ? "(" + hanja + ")" : ""), Ui.St(Px(23), false, TextAnchor.UpperLeft, true, false), ink);
        var photo = At(352, 40, 122, 154);
        if (student)
        {
            Ui.Label(At(26, 106, 320, 26), Lang.F("생년월일  {0}", card.birth), Ui.St(Px(18), false, TextAnchor.UpperLeft, false, false), ink);
            Ui.Label(At(26, 140, 310, 52), card.school, Ui.St(Px(17)), ink);
            // 학교장: 한국어는 학교 이름의 첫 낱말 + '장' (지폐 장수의 '{0}장'과 열쇠를 나눈다). 번역은 학교 이름 전체를 넣는다
            string head = Lang.F("school|{0}장", Lang.Korean ? (card.school ?? "").Split(' ')[0] : card.school ?? "");
            var hs = Ui.St(Px(17), true, TextAnchor.UpperCenter, true, false);
            var hr = At(70, 256, 240, 24);
            Ui.Label(hr, head, hs, ink);
            float tw = Ui.Width(head, Ui.Shrink(hr, head, hs));   // 영어로 줄었으면 준 폭
            IdCardArt.Seal(new Rect(hr.center.x + tw / 2 - 6 * k, hr.y - 9 * k, 38 * k, 38 * k), Lang.T("학교"), Lang.T("장인"), paper);
        }
        else
        {
            Ui.Label(At(26, 104, 320, 30), IdCards.Number(card, sex), Ui.St(Px(22), false, TextAnchor.UpperLeft, false, false), ink);
            Ui.Label(At(26, 144, 306, 48), card.address, Ui.St(Px(16)), soft);
            Ui.Label(At(70, 228, 240, 22), IdCards.IssuedText(card.issued), Ui.St(Px(16), false, TextAnchor.UpperCenter, true, false), ink);
            string s1, s2;
            string issuer = IdCards.Issuer(card, out s1, out s2);
            var hs = Ui.St(Px(17), true, TextAnchor.UpperCenter, true, false);
            var hr = At(50, 256, 280, 24);
            Ui.Label(hr, issuer, hs, ink);
            float tw = Ui.Width(issuer, Ui.Shrink(hr, issuer, hs));
            IdCardArt.Seal(new Rect(hr.center.x + tw / 2 - 8 * k, hr.y - 9 * k, 40 * k, 40 * k), s1, s2, paper);   // 직인이 '청장' 글자 끝에 걸친다
        }
        IdCardArt.Photo(photo, cardPhoto);
        IdCardArt.Finish(r, new Vector2(photo.x + 4 * k, photo.yMax - 8 * k), 44f * k);

        // 계산대에 붙은 판매 기준 스티커
        var sticker = new Rect(r.x, r.yMax + 7, r.width, 28);
        Ui.Shadow(sticker, 6f, new Color(0f, 0f, 0f, 0.4f), 2f);
        Ui.Box(sticker, new Color(0.98f, 0.84f, 0.22f), 3f);
        Ui.Label(new Rect(sticker.x + 12, sticker.y, sticker.width - 24, sticker.height),
            Lang.F("술·담배 판매: {0}년 12월 31일 이전 출생자만 ({1}년 기준)", IdCards.AdultBornBy, IdCards.Year), Ui.St(15, false, TextAnchor.MiddleLeft, false, false), ink);

        if (Ui.Button(new Rect(r.xMax + 12, r.y, 124, 36), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) cardOpen = false;
    }

    // 지폐 확인: 받은 지폐를 겹쳐 펼친다. 장마다 왼쪽 위에 일련번호가 있어 서로 대조할 수 있다 (수칙 R04).
    // 이상한지 아닌지는 알려 주지 않는다.
    void DrawBills()
    {
        int n = bills.Count;
        const float bw = 500, bh = 120, step = 46;
        var area = new Rect(40, 86, bw, bh + step * (n - 1));
        var ink = new Color(0.1f, 0.1f, 0.12f);
        var serialInk = new Color(0.55f, 0.08f, 0.06f);
        var serialSt = Ui.St(20, true, TextAnchor.UpperLeft, false, false);
        var bigSt = Ui.St(30, true, TextAnchor.MiddleRight, false, false);
        var t17 = Ui.St(17, false, TextAnchor.UpperLeft, false, false);
        for (int i = 0; i < n; i++)
        {
            var b = bills[i];
            var r = new Rect(area.x, area.y + step * i, bw, bh);
            Color baseColor = b.old ? new Color(0.72f, 0.62f, 0.5f)
                : b.value == 50000 ? new Color(0.93f, 0.82f, 0.55f)
                : b.value == 10000 ? new Color(0.7f, 0.82f, 0.66f)
                : b.value == 5000 ? new Color(0.92f, 0.72f, 0.55f)
                : new Color(0.66f, 0.76f, 0.9f);
            if (b.crumpled) baseColor = new Color(baseColor.r * 0.9f, baseColor.g * 0.9f, baseColor.b * 0.9f);   // 알파는 그대로 (비쳐 보이지 않게)
            Ui.Shadow(r, 10f, new Color(0f, 0f, 0f, 0.45f), 4f);
            Ui.Box(r, baseColor, 3f);
            Ui.Box(new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16), new Color(1f, 1f, 1f, 0.12f), 2f);
            Ui.Outline(new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16), new Color(1f, 1f, 1f, 0.3f), 1f, 2f);
            Ui.Box(new Rect(r.x + r.width * 0.56f, r.y + 14, 90, r.height - 28), new Color(1f, 1f, 1f, 0.22f), 45f);   // 초상 자리
            if (b.crumpled)
                for (int k = 0; k < 4; k++) Ui.Box(new Rect(r.x + 60 + k * 110, r.y, 2, r.height), new Color(0f, 0f, 0f, 0.12f));
            Ui.Outline(r, new Color(0f, 0f, 0f, 0.25f), 1f, 3f);
            Ui.Label(new Rect(r.x + 16, r.y + 10, 300, 30), b.serial, serialSt, serialInk);
            Ui.Label(new Rect(r.x + 16, r.y + 42, 300, 26), b.old ? Lang.T("한국은행권") : Lang.T("한국은행"), t17, ink);
            Ui.Label(new Rect(r.x + r.width - 220, r.y + 36, 200, 44), Banknotes.ValueText(b.value), bigSt, ink);
            if (i == n - 1) Ui.Label(new Rect(r.x + r.width - 220, r.y + r.height - 34, 200, 28), b.serial, Ui.St(20, true, TextAnchor.MiddleRight, false, false), serialInk);
        }
        Ui.LabelShadow(new Rect(area.x, area.yMax + 10, bw, 22), Lang.F("받은 지폐 {0}장", n), Ui.St(15, false, TextAnchor.UpperLeft, false, false), Ui.Dim);
        if (Ui.Button(new Rect(area.xMax + 12, area.y, 124, 36), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) billsOpen = false;
    }

    // ---------------------------------------------------------------- 순찰·반응

    // 순찰 화면은 조용하게 (12-06 평가: 문구·버튼·조작 안내가 늘 화면 아래쪽을 가려 둘러볼 곳이 좁았다).
    //  - 문구는 새로 뜨면 다 찍히고 PatrolMsgHoldSec 동안, 그리고 남은 시간 경고·호출벨·차임이 울리는 동안만. 나머지는 작은 남은 시간만.
    //  - 버튼은 커서를 꺼냈을 때(Alt)만, 조작 안내는 순찰을 시작하고 잠깐(첫 순찰 날은 길게)과 커서를 꺼냈을 때만.
    //  - 위쪽 HUD·노트·폰 단추는 흐리게 (PatrolHudAlpha). 키는 그대로 다 된다.
    const float PatrolMsgHoldSec = 4f, PatrolHintSec = 10f, PatrolHintFirstSec = 22f, PatrolHudAlpha = 0.45f;

    bool PatrolCursor { get { return world != null && !world.MouseLook; } }   // Alt 로 커서를 꺼냈다 (노트를 보는 중도)
    bool PatrolUrgent { get { return PatrolLeft <= RunRules.PatrolWarnSec || (bellRung && !bellLate) || (chimeRung && !chimeLate); } }
    bool PatrolHintsShown
    {
        get { return phase == Phase.Patrol && (PatrolCursor || GameTime.Now - patrolStartedAt < (PatrolFirstDay ? PatrolHintFirstSec : PatrolHintSec)); }
    }
    // 그 순찰을 처음 하는 날 (매장 2일차, 바깥 RunRules.OutsideFromDay): 도움말을 오래 띄운다
    bool PatrolFirstDay { get { return state.day <= (patrolOutside ? RunRules.OutsideFromDay : 2); } }
    bool QuietPatrolHud { get { return phase == Phase.Patrol && !PatrolCursor; } }

    void DrawPatrol(float W, float H)
    {
        if (Caught) return;   // 붙잡혀 얼굴을 보는 동안은 아무것도 띄우지 않는다 (DrawCaught 가 검게 덮는다)
        DrawCrosshair(W, H, world != null ? world.AimLabel : null);
        DrawChoreAim(W, H);    // 잡무 (UI/GameController.ChoreScreen.cs)
        DrawChoreList();
        DrawChoreWork(W);

        // 신고 결과가 바뀌면 잠깐 테두리가 빛난다
        float now = GameTime.Now;
        if (patrolMessage != shownPatrolMessage) { shownPatrolMessage = patrolMessage; patrolMessageAt = now; }
        bool cursor = PatrolCursor, hints = PatrolHintsShown;
        float age = now - patrolMessageAt;
        float typed = string.IsNullOrEmpty(patrolMessage) ? 0f : patrolMessage.Length / Ui.TypeSpeed;
        float msgAlpha = cursor || PatrolUrgent || eatOpen ? 1f : Mathf.Clamp01(1f - (age - typed - PatrolMsgHoldSec) / 0.8f);
        float bottom = cursor ? 600f : hints ? 672f : 704f;
        float pw = Mathf.Min(W - 80f, 860f);
        if (msgAlpha > 0.01f && !string.IsNullOrEmpty(patrolMessage))
        {
            var ms = Ui.St(18);
            float th = Ui.Height(patrolMessage, ms, pw - 44);
            var panel = new Rect(W / 2 - pw / 2, bottom - th - 54, pw, th + 54);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * msgAlpha);
            Ui.Panel(panel);
            Ui.Outline(panel, Ui.A(Ui.Accent, Mathf.Clamp01(1.2f - age) * 0.8f), 1.5f, 8f);
            string call = PatrolCallTitle;   // 호출벨·차임이 울리는 동안은 머리에 할 일을 (문구는 잡무·신고 결과로 바뀔 수 있다)
            Ui.Label(new Rect(panel.x + 22, panel.y + 15, 420, 18), call ?? (patrolOutside ? Lang.T("바깥 순찰") : Lang.T("새벽 순찰")), Ui.St(14, true, TextAnchor.UpperLeft, false, false),
                call != null ? Ui.A(Ui.Danger, 0.7f + 0.3f * Ui.Pulse(4f)) : Ui.Accent);
            DrawPatrolTimer(panel);   // 남은 시간 (GameController.Threat.cs)
            Ui.Label(new Rect(panel.x + 22, panel.y + 38, pw - 44, th), Ui.Typed(patrolMessage, age), ms, Ui.Text);
            GUI.color = old;
        }
        if (msgAlpha < 0.99f) DrawPatrolClock(W, bottom, 1f - msgAlpha);   // 문구가 없을 때는 작은 남은 시간만

        if (cursor)
        {
            GUI.enabled = !ChoreBusy && !eatOpen;
            if (Ui.Button(new Rect(40, 614, 250, 50), Lang.T("이상 신고"), Ui.Look.Danger, "E")) ReportAnomaly();
            if (Ui.Button(new Rect(W - 40 - 300, 614, 300, 50), ReturnLabel, Ui.Look.Secondary, "R")) { GUI.enabled = true; EndPatrol(); return; }
            GUI.enabled = true;
        }
        DrawEatWaste(W, H);

        if (hints)
        {
            float hx = 40;
            hx = Ui.Hint(hx, HintY, new[] { "W", "A", "S", "D" }, Lang.T("걷기"));
            hx = Ui.Hint(hx, HintY, "Shift", Lang.T("빨리 걷기"));
            hx = Ui.Hint(hx, HintY, Lang.T("마우스"), Lang.T("둘러보기"));
            hx = Ui.Hint(hx, HintY, "Alt", Lang.T("커서"));
            hx = Ui.Hint(hx, HintY, "E", Lang.T("바라보는 곳 신고"));
            hx = Ui.Hint(hx, HintY, "R", NothingReported ? Lang.T("이상 없음 보고") : Lang.T("돌아가기"));
            if (!patrolOutside && choresToday.Count > 0) hx = Ui.Hint(hx, HintY, "F", Lang.T("잡무"));
            if (patrolOutside) Ui.Hint(hx, HintY, "F", Lang.T("손전등"));
        }
        DrawSetPiecePhoto(W, H);   // 모르는 번호가 보낸 내 뒷모습 (GameController.SetPiece.cs)
        DrawSetPieceCall(W, H);    // 매장 번호로 걸려 온 전화 (같은 파일)
    }

    // 호출벨·워크인 차임이 울리는 동안 패널 머리: "호출벨 — 계산대 앞으로 14초"
    string PatrolCallTitle
    {
        get
        {
            if (bellRung && !bellLate) return Lang.F("호출벨 — 계산대 앞으로  {0}초", Mathf.CeilToInt(Mathf.Max(0f, bellDeadline - patrolElapsed)));
            if (chimeRung && !chimeLate) return Lang.F("출입문 차임 — 계산대 앞으로  {0}초", Mathf.CeilToInt(Mathf.Max(0f, chimeDeadline - Time.time)));
            return null;
        }
    }

    // R: 아직 아무것도 신고하지 않았으면 돌아가는 것이 곧 '이상 없음' 보고다 (GameController.PatrolJudge.cs)
    string ReturnLabel
    {
        get
        {
            if (NothingReported) return Lang.F("이상 없음 — {0}", (patrolOutside ? Lang.T("매장으로") : Lang.T("계산대로")));
            return patrolOutside ? Lang.T("매장으로 돌아가기") : Lang.T("계산대로 돌아가기");
        }
    }

    // 조준점 + 조준 보조: 겨눈 물체 이름을 보여 준다 (이상한지 아닌지는 알려 주지 않는다)
    void DrawCrosshair(float W, float H, string aimed)
    {
        var cc = aimed != null ? Ui.Accent : new Color(1f, 1f, 1f, 0.8f);
        var c = new Vector2(W / 2, H / 2);
        float g = aimed != null ? 5f : 7f;
        const float len = 7f;
        void Tick(Rect t)
        {
            Ui.Box(new Rect(t.x - 1, t.y - 1, t.width + 2, t.height + 2), new Color(0f, 0f, 0f, 0.45f), 1f);
            Ui.Box(t, cc);
        }
        Tick(new Rect(c.x - 1, c.y - g - len, 2, len));
        Tick(new Rect(c.x - 1, c.y + g, 2, len));
        Tick(new Rect(c.x - g - len, c.y - 1, len, 2));
        Tick(new Rect(c.x + g, c.y - 1, len, 2));
        Ui.Circle(c, 1.5f, cc);
        if (aimed != null)
        {
            var st = Ui.St(15, true, TextAnchor.MiddleCenter, false, false);
            float w = Ui.Width(aimed, st) + 30;
            var tag = new Rect(c.x - w / 2, c.y + 22, w, 26);
            Ui.Box(tag, new Color(0f, 0f, 0f, 0.6f), 13f);
            Ui.Outline(tag, Ui.A(Ui.Accent, 0.5f), 1f, 13f);
            Ui.Label(tag, aimed, st, Ui.Accent);
        }
    }

    // ---------------------------------------------------------------- 부탁을 들어주는 중 (GameController.Request.cs)

    void DrawErrand(float W, float H)
    {
        var r = Request;
        if (r == null) return;
        float now = Time.time;
        if (errandWalk && world != null)
        {
            DrawCrosshair(W, H, world.AimLabel);
            string msg = world.ErrandFetched ? Lang.T("꺼냈다. 계산대로 돌아가자. 손님이 기다린다.")
                       : world.Fetching ? Lang.T("창고 안을 뒤지는 중…")
                       : world.NearStorage ? Lang.T("E 를 눌러 창고에서 꺼내기")
                       : Lang.T("왼쪽 안쪽 창고 문까지 다녀오기");
            ErrandPanel(W, Lang.T("창고 다녀오기"), msg, -1f);
            float hx = 40;
            hx = Ui.Hint(hx, HintY, new[] { "W", "A", "S", "D" }, Lang.T("걷기"));
            hx = Ui.Hint(hx, HintY, "Shift", Lang.T("빨리 걷기"));
            hx = Ui.Hint(hx, HintY, Lang.T("마우스"), Lang.T("둘러보기"));
            Ui.Hint(hx, HintY, "E", Lang.T("창고에서 꺼내기"));
            return;
        }

        // 전자레인지·서랍: 대화창은 그대로 (손님 말은 등 뒤에서 들린다)
        var dbox = new Rect(40, DialogY, WideDialogW(W), DialogH);
        bool toBottom = log.Count != dialogLines;
        dialogLines = log.Count;
        if (DialogueBox(dbox, current.label, log, typedAt, ref dialogScroll, toBottom, false)) typedAt = -999f;
        if (errandPeek) return;
        if (r.kind == "microwave")
        {
            float left = Mathf.Max(0f, errandEnd - now);
            int shown = Mathf.CeilToInt(left / MicrowaveSec * 30f);
            ErrandPanel(W, Lang.F("전자레인지  0:{0}", shown.ToString("00")), Lang.T("데우는 중… 손님은 등 뒤에 있다."), 1f - left / MicrowaveSec);
        }
        else
        {
            float left = Mathf.Max(0f, errandEnd - now);
            ErrandPanel(W, r.kind == "key" ? Lang.T("화장실 열쇠") : Lang.T("충전기"), Lang.T("계산대 밑 서랍을 뒤지는 중…"), 1f - left / DrawerSec);
        }
    }

    // 화면 위쪽 가운데 작은 패널 (계산대 앞 바닥·CCTV 모니터를 가리지 않게)
    void ErrandPanel(float W, string title, string msg, float progress)
    {
        var r = new Rect((W - 520f) / 2f, 92f, 520f, progress >= 0f ? 86f : 70f);
        Ui.Panel(r);
        Ui.Label(new Rect(r.x + 20, r.y + 12, r.width - 40, 20), title, Ui.St(15, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
        Ui.Label(new Rect(r.x + 20, r.y + 36, r.width - 40, 24), msg, Ui.St(17, false, TextAnchor.UpperLeft, false, false), Ui.Text);
        if (progress >= 0f)
        {
            var bar = new Rect(r.x + 20, r.yMax - 16, r.width - 40, 5);
            Ui.Box(bar, new Color(1f, 1f, 1f, 0.12f), 2.5f);
            Ui.Box(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(progress), bar.height), Ui.Accent, 2.5f);
        }
    }

    void DrawReaction(float W, float H)
    {
        if (reactionLines.Count != 1 || reactionLines[0] != reaction) { reactionLines.Clear(); reactionLines.Add(reaction ?? "…"); }
        phoneRect = new Rect();
        if (phoneOpen) DrawPhone();
        if (counterPieceStage == 1)   // 계산대 연출 중: 대화창을 내린다 (GameController.CounterPiece.cs)
        {
            if ((counterPiece == "cctv_behind" || counterPiece == "cctv_aisle" || counterPiece == "door_steps" && counterPieceLevel >= 2) && world.CctvScreenCenter(out _)) Ui.Hint(40, HintY, "C", Lang.T("CCTV 보기"));
            return;
        }
        var dbox = new Rect(40, DialogY, WideDialogW(W), DialogH);
        bool lead = patrolLeadOn;   // 순찰 알림 (GameController.PatrolLead.cs): 말하는 사람 없이, 단추는 '순찰 시작'
        if (DialogueBox(dbox, counterPieceStage == 2 || lead ? null : current.label, reactionLines, reactionAt, ref reactionScroll, false, true)) reactionAt = -999f;
        string go = lead ? Lang.T("순찰 시작") : Lang.T("다음");
        if (Ui.Button(new Rect(W - 40 - ChoiceW, dbox.yMax - 54, ChoiceW, 54), go, Ui.Look.Primary, "Enter")) AfterReaction();
        Ui.Hint(40, HintY, Lang.T("Enter · 클릭"), go);
    }

    // ---------------------------------------------------------------- 정산 (영수증)

    void DrawSettlement(float W, float H)
    {
        float top = Narration(86, settle != null ? settle.narration : null, W);
        const float rw = 520f, bw = 280f;
        float rx = Mathf.Max(40f, Mathf.Min((W - rw) / 2f, W - 40 - bw - 28 - rw));
        Receipt(new Rect(rx, top + 4, rw, H - 40 - top));
        var go = new Rect(W - 40 - bw, H - 40 - 64, bw, 56);
        Ui.LabelShadow(new Rect(go.x, go.yMax + 10, bw, 20), Lang.T("퇴근하면 자동으로 저장됩니다"), Ui.St(13, false, TextAnchor.UpperRight, false, false), Ui.Dim);
        if (Ui.Button(go, Lang.T("퇴근하기"), Ui.Look.Primary, "Enter")) FinishDay();
    }

    void Receipt(Rect r)
    {
        var paper = new Color(0.975f, 0.97f, 0.95f);
        Ui.Shadow(r, 16f, new Color(0f, 0f, 0f, 0.6f), 8f);
        Ui.Box(r, paper);
        Ui.Grain(r, new Color(0.4f, 0.35f, 0.3f, 0.07f));
        // 아래쪽 찢은 톱니
        const float tooth = 12f;
        for (float x = r.x; x < r.xMax - 1f; x += tooth)
        {
            var c = new Vector2(x + tooth / 2f, r.yMax);
            Ui.Rotated(c, 45f, () => Ui.Box(new Rect(c.x - tooth * 0.36f, c.y - tooth * 0.36f, tooth * 0.72f, tooth * 0.72f), paper));
        }
        var view = new Rect(r.x + 30, r.y + 22, r.width - 46, r.height - 30);
        float iw = view.width - 18f;
        float total = ReceiptBody(iw, false);
        GUI.backgroundColor = Ui.Ink;
        scroll = Ui.BeginScroll(view, scroll, new Rect(0, 0, iw, total));
        GUI.backgroundColor = Color.white;
        ReceiptBody(iw, true);
        Ui.EndScroll();
    }

    // 정산 글(BuildSettlement)을 영수증 줄로 그린다: 굵은 한 줄은 구역 제목, "이름  금액" 은 양쪽 정렬
    float ReceiptBody(float w, bool draw)
    {
        float y = 0f;
        var center = Ui.St(14, false, TextAnchor.MiddleCenter, false, false);
        if (draw)
        {
            Ui.Label(new Rect(0, y, w, 26), StoreName, Ui.St(20, true, TextAnchor.MiddleCenter, false, false), Ui.Ink);   // 게임 제목이 아니라 매장 이름 (PLAN_POLISH 4-5)
            Ui.Label(new Rect(0, y + 28, w, 18), Lang.T("야간 근무 정산서"), center, Ui.InkSoft);
            Ui.Label(new Rect(0, y + 47, w, 18), Lang.F("{0}일차  ·  {1}", day.day, currentTime), center, Ui.InkSoft);
        }
        y += 76;
        if (draw) Ui.Dashed(0, y, w, Ui.A(Ui.Ink, 0.45f));
        y += 14;

        var text = Ui.St(15);
        var right = Ui.St(15, false, TextAnchor.UpperRight, false, false);
        bool firstHead = true;
        foreach (var raw in (settlementText ?? "").Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            string t = line.Trim();
            if (t.Length == 0) { y += 8; continue; }
            float x = line.StartsWith("  ") ? 14f : 0f, lw = w - x;
            if (t.StartsWith("<b>") && t.EndsWith("</b>") && t.IndexOf("<b>", 3) < 0)
            {
                if (!firstHead) { if (draw) Ui.Dashed(0, y, w, Ui.A(Ui.Ink, 0.3f)); y += 12; }
                firstHead = false;
                if (draw) Ui.Label(new Rect(x, y, lw, 22), t, Ui.St(16, true), Ui.Ink);
                y += 27;
                continue;
            }
            int cut = t.LastIndexOf("  ");
            string l = cut > 0 ? t.Substring(0, cut).Trim() : null;
            string rr = cut > 0 ? t.Substring(cut + 2).Trim() : null;
            if (l != null && l.Length > 0 && rr.Length > 0 && Strip(rr).Length <= 18)
            {
                bool sum = l == Lang.T("합계");
                var ls = sum ? Ui.St(17, true) : text;
                var rs = sum ? Ui.St(17, true, TextAnchor.UpperRight, false, false) : right;
                float rw = Ui.Width(rr, rs);
                float lh = Ui.Height(l, ls, lw - rw - 14f);
                if (sum) { y += 2; if (draw) Ui.HLine(x, y, lw, Ui.A(Ui.Ink, 0.6f)); y += 8; }
                if (draw)
                {
                    Ui.Label(new Rect(x, y, lw - rw - 14f, lh), l, ls, Ui.Ink);
                    Ui.Label(new Rect(x, y, lw, 22), rr, rs, Strip(rr).StartsWith("-") ? new Color(0.62f, 0.12f, 0.08f) : Ui.Ink);
                }
                y += Mathf.Max(lh, 20f) + 4f;
                continue;
            }
            float th = Ui.Height(t, text, lw);
            if (draw) Ui.Label(new Rect(x, y, lw, th), t, text, Ui.InkSoft);
            y += th + 4f;
        }
        y += 8;
        if (draw) Ui.Dashed(0, y, w, Ui.A(Ui.Ink, 0.45f));
        y += 18;
        if (draw)
        {
            // 바코드 (그 날마다 같은 무늬)
            var rng = new System.Random(state.day * 7919 + 13);
            float bx = w / 2 - 110;
            while (bx < w / 2 + 108)
            {
                float bw = rng.Next(1, 4);
                if (rng.Next(3) > 0) Ui.Box(new Rect(bx, y, bw, 44), Ui.Ink);
                bx += bw + rng.Next(1, 3);
            }
        }
        return y + 60f;
    }

    // ---------------------------------------------------------------- 수칙 노트
    // 벽에 테이프로 붙인 인쇄물. 할 일(비상벨·거절·판매 금지·순찰)로 묶어 짧은 항목으로 보여 준다.
    // 오늘 처음 생긴 수칙에는 형광펜과 '새로' 도장.
    // 세 쪽 (12-08, 수칙이 많아 읽기 어렵다는 말에): '수칙'은 살아남는 규칙(kind rule: 판별·전화·마지막 밤),
    // '순찰'은 평소 매장·바깥 점검표(R10·R11), '업무'는 하는 일(교대·물류·잡무·워크인). 쪽마다 한 화면에 들어가게 한다.
    // 기본은 간단히 보기: 수칙 하나를 제목 옆 한 덩어리(cues)로. 오늘 새로 생긴 것만 원래 문장으로 펼친다. 자세히 보기(Space)는 모두 원래 문장.
    // 고르지 않은 쪽에 오늘 새로 생긴 것이 있으면 그 탭에 빨간 점. 쪽은 탭이나 1·2·3 키로 고른다.

    const string PatrolSheets = "R10,R11";   // '순찰' 쪽의 점검표

    // 0 수칙, 1 순찰, 2 업무
    int NotesPage { get { return !notesDuty ? 0 : notesWork ? 2 : 1; } }

    void SetNotesPage(int page)
    {
        notesDuty = page != 0;
        notesWork = page == 2;
        notesScroll = Vector2.zero;
    }

    static bool InList(string list, string id) { return ("," + list + ",").IndexOf("," + id + ",") >= 0; }

    static int PageOf(RuleData rule) { return rule.kind != "duty" ? 0 : InList(PatrolSheets, rule.id) ? 1 : 2; }

    // 오늘까지 보이는 수칙이 있는 쪽, 오늘 새로 생긴 것이 있는 쪽
    void NotesPages(bool[] has, bool[] fresh)
    {
        for (int i = 0; i < 3; i++) has[i] = fresh[i] = false;
        foreach (var rule in repo.Rules)
        {
            if (rule.hidden || rule.day > state.day) continue;
            int p = PageOf(rule);
            has[p] = true;
            if (NoteFresh(rule)) fresh[p] = true;
        }
        has[0] = true;
    }

    readonly bool[] pageHas = new bool[3], pageFresh = new bool[3];

    // 노트를 펼친 동안의 키: 1·2·3 쪽, Space 자세히·간단히
    void NotesKey(KeyCode k, Event e)
    {
        int page = k == KeyCode.Alpha1 || k == KeyCode.Keypad1 ? 0 : k == KeyCode.Alpha2 || k == KeyCode.Keypad2 ? 1 : k == KeyCode.Alpha3 || k == KeyCode.Keypad3 ? 2 : -1;
        if (page >= 0)
        {
            NotesPages(pageHas, pageFresh);
            if (pageHas[page] && page != NotesPage) { Ui.Click(); SetNotesPage(page); }
            e.Use();
            return;
        }
        if (k == KeyCode.Space) { Ui.Click(); notesFull = !notesFull; notesScroll = Vector2.zero; e.Use(); }
    }

    void DrawNotes(float W, float H)
    {
        float a = Ui.Appear(GameTime.Now - notesAt, 0.25f);
        GUI.color = new Color(1f, 1f, 1f, a);
        Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.72f));
        Ui.Vignette(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.8f));

        float pw = Mathf.Min(1100f, W - 80f);
        var r = new Rect((W - pw) / 2, 72 + (1f - a) * 18f, pw, H - 72 - 18);

        // 쪽: 수칙 / 순찰 / 업무 (순찰 중에 열면 순찰 쪽이 먼저). 없는 쪽을 골랐으면 있는 쪽으로
        NotesPages(pageHas, pageFresh);
        if (!pageHas[NotesPage]) SetNotesPage(NotesPage == 1 && pageHas[2] ? 2 : NotesPage == 2 && pageHas[1] ? 1 : 0);
        int cur = NotesPage;
        string[] tabNames = { Lang.T("수칙"), Lang.T("순찰"), Lang.T("업무") };
        var tabs = new Rect[3];
        float tx0 = r.x + 30;
        for (int i = 0; i < 3; i++)
        {
            if (!pageHas[i]) continue;
            tabs[i] = new Rect(tx0, r.y - 38, 152, 42);
            tx0 += 158;
        }
        // 고르지 않은 탭은 종이 뒤에, 고른 탭은 종이와 이어지게 앞에 그린다
        for (int i = 0; i < 3; i++)
        {
            if (!pageHas[i] || i == cur) continue;
            if (Ui.Tab(tabs[i], tabNames[i], false)) SetNotesPage(i);
            if (pageFresh[i]) Ui.Circle(new Vector2(tabs[i].xMax - 18, tabs[i].y + 13), 5f, new Color(0.80f, 0.16f, 0.12f, 0.6f + 0.4f * Ui.Pulse(3f)));
        }
        // 자세히·간단히 (탭 줄 오른쪽)
        if (Ui.Button(new Rect(r.xMax - 330, r.y - 40, 210, 34), notesFull ? Lang.T("간단히 보기") : Lang.T("자세히 보기"), Ui.Look.Paper, "Space"))
        { notesFull = !notesFull; notesScroll = Vector2.zero; }

        Ui.Shadow(r, 26f, new Color(0f, 0f, 0f, 0.7f), 10f);
        Ui.Box(r, Ui.Paper);
        Ui.Grain(r, new Color(0.45f, 0.36f, 0.22f, 0.16f));
        Ui.Vignette(r, new Color(0.45f, 0.33f, 0.16f, 0.32f));   // 바랜 가장자리
        Ui.Tape(new Rect(r.xMax - 70, r.y - 6, 110, 28), 36f);
        Ui.Tape(new Rect(r.x - 40, r.yMax - 22, 110, 28), 36f);
        Ui.Tab(tabs[cur], tabNames[cur], true);

        // 머리글
        float x = r.x + 36, y = r.y + 16;
        var head = Ui.St(32, true, TextAnchor.MiddleLeft, true, false);
        bool onlyHandover = cur == 2 && !HasWorkBesides("R15");
        string title = cur == 0 ? Lang.T("근무 수칙") : cur == 1 ? Lang.T("순찰 점검표") : Lang.T("야간 업무");
        string sub = cur == 0 ? Lang.T("야간 근무자 필독  ·  반드시 지킬 것") : cur == 1 ? Lang.T("순찰 때 평소와 같은지 하나씩 확인할 것")
            : onlyHandover ? Lang.T("교대할 때 순서대로 할 것") : Lang.T("맡은 일 — 하는 법과 평소 모습");
        Ui.Label(new Rect(x, y, 400, 44), title, head, Ui.Ink);
        float hw = Ui.Width(title, head);
        Ui.Label(new Rect(x + hw + 18, y + 13, 420, 22), sub, Ui.St(15, false, TextAnchor.MiddleLeft, false, false), Ui.InkSoft);
        var close = new Rect(r.xMax - 36 - 130, y + 3, 130, 38);
        Ui.Stamp(new Vector2(close.x - 58, y + 24), 64f, Lang.T("점장\n확인"), new Color(0.75f, 0.14f, 0.12f, 0.8f), -14f);
        Ui.Label(new Rect(close.x - 300, y + 13, 200, 22), Lang.F("{0}일차 기준", state.day), Ui.St(15, true, TextAnchor.MiddleRight, false, false), Ui.InkSoft);
        if (Ui.Button(close, Lang.T("닫기"), Ui.Look.Paper, "Esc")) ToggleNotes();
        Ui.HLine(r.x + 28, r.y + 72, r.width - 56, Ui.A(Ui.Ink, 0.75f), 2f);
        Ui.HLine(r.x + 28, r.y + 77, r.width - 56, Ui.A(Ui.Ink, 0.45f));

        // 본문 (두 단)
        var view = new Rect(r.x + 28, r.y + 90, r.width - 44, r.height - 90 - 40);
        const float gap = 30f;
        float col = (view.width - 18f - gap) / 2;
        // 높이를 먼저 잰 뒤 그린다
        notesViewH = view.height;
        int shown = 0;
        foreach (var rule in repo.Rules) if (!rule.hidden && rule.day <= state.day) shown++;
        string fit = state.day + "|" + shown + "|" + cur + "|" + notesFull + "|" + notesDuty + "|" + handoverDone + "|" + Lang.Current + "|" + col + "|" + view.height;
        if (fit != notesFitKey) { notesFitKey = fit; FitNotes(col, view.height); }
        float h = Mathf.Max(NoteColumn(0, 0, col, true, false), NoteColumn(0, 0, col, false, false)) - NotesTail;
        GUI.backgroundColor = Ui.Ink;
        notesScroll = Ui.BeginScroll(view, notesScroll, new Rect(0, 0, view.width - 18f, h));
        GUI.backgroundColor = Color.white;
        NoteColumn(0, 0, col, true, true);
        NoteColumn(col + gap, 0, col, false, true);
        Ui.EndScroll();

        Ui.HLine(r.x + 28, r.yMax - 34, r.width - 56, Ui.A(Ui.Ink, 0.25f));
        var foot = Ui.St(13, false, TextAnchor.UpperLeft, false, false);
        Ui.Label(new Rect(r.x + 28, r.yMax - 27, 520, 18), StoreName + (cur != 0 ? Lang.T("  ·  야간 업무 안내  ·  무단 반출 금지") : Lang.T("  ·  야간 근무 수칙  ·  무단 반출 금지")), foot, Ui.A(Ui.InkSoft, 0.8f));
        if (h > view.height)
            Ui.Label(new Rect(r.xMax - 328, r.yMax - 27, 300, 18), Lang.T("마우스 휠로 넘겨 보기"), Ui.St(13, false, TextAnchor.UpperRight, false, false), Ui.A(Ui.InkSoft, 0.8f));
        GUI.color = Color.white;
    }

    // 업무 쪽에 이것 말고 다른 수칙이 있는지 (1일차에는 교대만 있다)
    bool HasWorkBesides(string id)
    {
        foreach (var rule in repo.Rules)
            if (!rule.hidden && rule.day <= state.day && PageOf(rule) == 2 && rule.id != id) return true;
        return false;
    }

    // 한 단을 그리고 높이를 돌려준다 (draw 가 false 면 재기만 한다)
    float NoteColumn(float x, float y, float w, bool left, bool draw)
    {
        var green = new Color(0.16f, 0.40f, 0.30f);
        switch (NotesPage)
        {
            case 1:   // 순찰: 왼쪽 매장, 오른쪽 바깥
                return left ? NoteGroup(x, y, w, "patrol", "R10", Lang.T("평소 매장 — 다르면 신고"), green, "◎", draw)
                            : NoteGroup(x, y, w, "patrol", "R11", Lang.T("평소 바깥 — 다르면 신고"), green, "◎", draw);
            case 2:   // 업무: 왼쪽 교대 → 물류, 오른쪽 잡무·워크인
                if (left)
                {
                    y = NoteGroup(x, y, w, "note", "R15", Lang.T("교대 — 근무 시작 전에"), new Color(0.30f, 0.22f, 0.36f), "⇔", draw);
                    return NoteGroup(x, y, w, "refuse", "R14", Lang.T("물류 입고 — 송장과 맞춰 서명"), new Color(0.28f, 0.34f, 0.40f), "□", draw);
                }
                return NoteGroup(x, y, w, "patrol", "R12,R13", Lang.T("잡무 — 요령과 평소 모습"), new Color(0.36f, 0.30f, 0.18f), "F", draw);   // 잡무 (PLAN_NEXT 4단계), 워크인 냉장고
        }
        // 수칙: 왼쪽 비상벨, 오른쪽 거절·판매 금지·무시·기억할 것. 비상벨이 길어 넘치면 남는 것을 오른쪽 위에 이어 쓴다
        var red = new Color(0.68f, 0.15f, 0.12f);
        int split = AlarmSplit(w);
        if (left) return NoteGroup(x, y, w, "alarm", null, Lang.T("비상벨 — 팔지 말고 벨을 누른다"), red, "!", draw, 0, split);
        y = NoteGroup(x, y, w, "alarm", null, Lang.T("비상벨 — 이어서"), red, "!", draw, split);
        return NoteRest(x, y, w, draw);
    }

    float NoteRest(float x, float y, float w, bool draw)
    {
        y = NoteGroup(x, y, w, "refuse", null, Lang.T("조용히 거절 — 벨은 누르지 않는다"), new Color(0.20f, 0.30f, 0.52f), "×", draw);
        y = NoteGroup(x, y, w, "nosale", null, Lang.T("판매 금지 — 거절하고 내보낸다"), new Color(0.62f, 0.38f, 0.08f), null, draw);
        y = NoteGroup(x, y, w, "ignore", null, Lang.T("무시"), new Color(0.34f, 0.34f, 0.37f), "—", draw);
        return NoteGroup(x, y, w, "note", null, Lang.T("기억할 것"), new Color(0.30f, 0.22f, 0.36f), "※", draw);
    }

    float notesViewH = 9999f;   // 본문 칸 높이 (DrawNotes 가 잰다)
    const float GroupGap = 13f;     // 무리 사이 간격
    const float NotesTail = GroupGap + 4f;   // 단 맨 끝 무리 뒤의 여백·밑줄은 한 화면에 들어가는지 볼 때 빼고 본다 (글 아래 3 만 남는다)
    int notesFont = 17;             // 본문 글자 크기. 한 화면에 안 들어가면 16 (FitNotes)
    bool notesExpandFresh = true;   // 오늘 새로 생긴 수칙을 원래 문장으로 펼칠지 (넘치면 짧게. 새로 표시와 형광펜은 그대로)
    string notesFitKey;

    // 넘겨 보지 않아도 한 화면에 들어가는 가장 큰 보기를 고른다: 17 펼침 → 16 펼침 → 17 짧게 → 16 짧게.
    // 어느 것도 안 들어가면 16 펼침 (넘겨 보기는 하되 덜 넘기게, 새 수칙은 문장 그대로)
    void FitNotes(float col, float viewH)
    {
        int[] fonts = { 17, 16, 17, 16 };
        bool[] expand = { true, true, false, false };
        int pick = 1;
        for (int i = 0; i < fonts.Length; i++)
        {
            if (i >= 2 && (notesFull || !pageFresh[NotesPage])) break;
            notesFont = fonts[i]; notesExpandFresh = expand[i]; splitFrame = -1;
            if (Mathf.Max(NoteColumn(0, 0, col, true, false), NoteColumn(0, 0, col, false, false)) - NotesTail <= viewH) { pick = i; break; }
        }
        notesFont = fonts[pick]; notesExpandFresh = expand[pick]; splitFrame = -1;
    }

    // 노트의 한 무리에 드는 수칙인지
    bool InGroup(RuleData rule, string act, string only)
    {
        return !rule.hidden && rule.day <= state.day && rule.act == act && (rule.kind == "duty") == notesDuty && rule.points != null && (only == null || InList(only, rule.id));
    }

    // 짧은 항목(cues)으로 보일지: 자세히 보기가 아니고, 오늘 새로 생겨 원래 문장으로 펼친 것이 아니면
    bool Brief(RuleData rule) { return !notesFull && !(NoteFresh(rule) && notesExpandFresh); }

    // 점검표("<b>항목</b>  평소 모습")의 항목 칸 너비. 한 무리(R12·R13 처럼 수칙이 여럿이어도)는 같은 칸을 쓴다.
    // 낱말이 글자 중간에서 잘리지 않을 만큼은 넓게 ('천 / 장' 막기), 그 안에서 줄 수가 가장 적게. 같으면 0.44 에 가까운 쪽
    readonly Dictionary<string, float> keyColCache = new Dictionary<string, float>();
    float GroupKeyCol(string act, string only, GUIStyle st, GUIStyle bold, float tw)
    {
        string gk = act + "|" + only + "|" + notesDuty + "|" + notesFull + "|" + notesExpandFresh + "|" + state.day + "|" + handoverDone + "|" + Lang.Current + "|" + tw + "|" + st.fontSize;
        float kw;
        if (keyColCache.TryGetValue(gk, out kw)) return kw;
        var pts = new List<string>();
        foreach (var rule in repo.Rules)
            if (InGroup(rule, act, only))
                pts.AddRange(Brief(rule) && rule.cues != null && rule.cues.Length > 0 ? rule.cues : rule.points);
        kw = pts.Count > 0 ? KeyCol(pts, st, bold, tw) : tw * 0.44f;
        keyColCache[gk] = kw;
        return kw;
    }

    static float KeyCol(List<string> pts, GUIStyle st, GUIStyle bold, float tw)
    {
        float need = 0f;
        foreach (var pt in pts)
        {
            int cut = pt.IndexOf("  ");
            if (cut <= 0) continue;
            foreach (var word in Strip(pt.Substring(0, cut)).Trim().Split(' '))
                need = Mathf.Max(need, Ui.Width(word, bold));
        }
        float best = -1f, bestH = float.MaxValue;
        for (int i = 0; i <= 14; i++)
        {
            float f = 0.34f + 0.02f * i, c = tw * f;
            if (c - 30f < need + 2f) continue;
            float sum = 0f;
            foreach (var pt in pts)
            {
                int cut = pt.IndexOf("  ");
                if (cut <= 0) continue;
                string k = pt.Substring(0, cut).Trim(), v = pt.Substring(cut + 2).Trim();
                sum += Mathf.Max(Ui.Height(k, st, c - 30), Ui.Height(v, st, tw - c - 6));
            }
            if (sum < bestH - 0.5f || (sum <= bestH + 0.5f && Mathf.Abs(f - 0.44f) < Mathf.Abs(best / tw - 0.44f))) { bestH = sum; best = c; }
        }
        if (best < 0f) best = Mathf.Min(tw * 0.62f, need + 32f);
        return best;
    }

    int splitFrame = -1, splitAt;
    float splitW;

    // 비상벨 수칙 가운데 왼쪽 단에 둘 개수. 한 화면에 다 들어가면 모두 왼쪽. 넘치면 두 단 높이가 가장 고르게 나눈다
    int AlarmSplit(float w)
    {
        if (splitFrame == Time.frameCount && Mathf.Approximately(splitW, w)) return splitAt;
        int n = 0;
        foreach (var rule in repo.Rules)
            if (!rule.hidden && rule.day <= state.day && rule.act == "alarm" && rule.kind != "duty" && rule.points != null) n++;
        float rest = NoteRest(0, 0, w, false);
        int best = n;
        float bestH = Mathf.Max(NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, 0, n), rest);
        if (bestH - NotesTail > notesViewH)
            for (int k = n - 1; k >= 1; k--)
            {
                float hl = NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, 0, k);
                float hr = NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, k) + rest;
                float m = Mathf.Max(hl, hr);
                if (m < bestH - 1f) { bestH = m; best = k; }
            }
        splitFrame = Time.frameCount; splitW = w; splitAt = best;
        return best;
    }

    // 오늘 새로 생긴 것 (형광펜·탭의 빨간 점). 1일차 교대·시재(R15)는 하은과 함께 이미 끝냈으니 빼낸다 (PLAN_POLISH 3-1)
    bool NoteFresh(RuleData rule)
    {
        return rule.day == state.day && !(state.day == 1 && rule.act == "note" && handoverToday != null && handoverDone);
    }

    // 간단히 보기의 한 덩어리: 항목마다 무리 색 점을 앞에 붙여 이어 쓴다. 점은 바로 뒤 낱말과 붙어 다니고,
    // 한 줄에 들어가는 항목은 그 안에서 줄을 바꾸지 않는다 ('소금만 / 잔뜩'처럼 갈라지지 않게. 줄은 항목 사이에서만 바뀐다)
    // 폭은 그릴 때와 같은 글(<b> 포함)과 모두 굵은 글꼴로 잰 것 가운데 큰 쪽으로 넉넉히 본다
    // (영어는 굵은 낱말이 많아 태그를 빼고 재면 한 줄을 넘겨 글자 중간에서 잘린다. <b> 는 굵은 글꼴 파일보다 넓게 그려질 때가 있다)
    static string Joined(string[] items, Color color, GUIStyle st, GUIStyle bold, float width)
    {
        string dot = "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">•</color>\u00A0";
        var sb = new System.Text.StringBuilder();
        foreach (var it in items)
        {
            if (sb.Length > 0) sb.Append("   ");
            string one = Mathf.Max(Ui.Width("• " + it, st), Ui.Width("• " + Strip(it), bold)) * 1.03f <= width ? it.Replace(' ', '\u00A0') : it;
            sb.Append(dot).Append(one);
        }
        return sb.ToString();
    }

    // icon 이 null 이면 금지 표시(원에 빗금)를 그린다
    // skip·take: 이 무리의 수칙 가운데 skip 번째부터 take 개만 (두 단에 나눠 쓸 때)
    float NoteGroup(float x, float y, float w, string act, string only, string head, Color color, string icon, bool draw, int skip = 0, int take = int.MaxValue)
    {
        const float NameW = 104f;
        var nameSt = Ui.St(notesFont, true);
        var ptSt = Ui.St(notesFont);
        bool any = false;
        float kw = act == "patrol" ? GroupKeyCol(act, only, ptSt, nameSt, w - 18) : 0f;   // 점검표의 항목 칸 (무리 안에서 같게)
        foreach (var rule in repo.Rules)
        {
            if (!InGroup(rule, act, only)) continue;
            if (skip-- > 0) continue;
            if (take-- <= 0) break;
            if (!any)
            {
                any = true;
                if (draw)
                {
                    Ui.Box(new Rect(x, y, w, 31), color, 3f);
                    var ic = new Rect(x, y, 31, 31);
                    Ui.Box(ic, new Color(0f, 0f, 0f, 0.22f), new Vector4(3f, 0f, 0f, 3f));
                    if (icon != null) Ui.Label(ic, icon, Ui.St(18, true, TextAnchor.MiddleCenter, false, false), Color.white);
                    else
                    {
                        Ui.Circle(ic.center, 9f, Color.white, 2f);
                        Ui.Rotated(ic.center, -45f, () => Ui.Box(new Rect(ic.center.x - 8f, ic.center.y - 1f, 16f, 2f), Color.white));
                    }
                    Ui.Label(new Rect(x + 43, y, w - 53, 31), head, Ui.St(17, true, TextAnchor.MiddleLeft, false, false), Color.white);
                }
                y += 39;
            }
            // 형광펜은 오늘 새로 생긴 수칙에만. 1일차 교대·시재(R15)는 하은과 함께 이미 끝냈으니 칠하지 않는다 (PLAN_POLISH 3-1)
            bool names = act != "patrol", fresh = NoteFresh(rule);
            // 간단히 보기: 오늘 새로 생긴 것은 원래 문장으로 펼치고 (펼치면 한 화면을 넘칠 때는 짧게, FitNotes), 나머지는 짧은 항목(cues)을 한 덩어리로
            bool brief = Brief(rule);
            var pts = brief && rule.cues != null && rule.cues.Length > 0 ? rule.cues : rule.points;
            float tx = names ? x + 10 + NameW : x + 10, tw = x + w - tx - 8, top = y;
            y += brief ? 3 : 4;
            float titleH = Ui.Height(rule.title, nameSt, NameW - 10);
            float nameH = titleH + (fresh ? 26 : 0);
            if (names && brief)
            {
                string para = Joined(pts, color, ptSt, nameSt, tw);
                float ph = Ui.Height(para, ptSt, tw);
                if (draw) Ui.Label(new Rect(tx, y, tw, ph), para, ptSt, Ui.Ink);
                y += ph + 3;
            }
            else foreach (var pt in pts)
            {
                // 순찰 기준: "<b>항목</b>  평소 모습" 을 점검표로
                int cut = names ? -1 : pt.IndexOf("  ");
                if (cut > 0)
                {
                    string k = pt.Substring(0, cut).Trim(), v = pt.Substring(cut + 2).Trim();
                    float kh = Ui.Height(k, ptSt, kw - 30), vh = Ui.Height(v, ptSt, tw - kw - 6);
                    float rh = Mathf.Max(kh, vh);
                    if (draw)
                    {
                        Ui.Outline(new Rect(tx, y + 4, 15, 15), Ui.A(Ui.Ink, 0.6f), 1.5f, 2f);
                        Ui.Label(new Rect(tx + 26, y, kw - 30, kh), k, ptSt, Ui.Ink);
                        Ui.Label(new Rect(tx + kw, y, tw - kw - 6, vh), v, ptSt, Ui.InkSoft);
                        Ui.Dashed(tx + 26, y + rh + (brief ? 3 : 5), tw - 26, Ui.A(Ui.Ink, 0.12f), 2f, 3f);
                    }
                    y += rh + (brief ? 7 : 12);
                    continue;
                }
                float ph = Ui.Height(pt, ptSt, tw - 16);
                if (draw)
                {
                    Ui.Box(new Rect(tx, y + 8, 6, 6), color, 1f);
                    Ui.Label(new Rect(tx + 16, y, tw - 16, ph), pt, ptSt, Ui.Ink);
                }
                y += ph + (names ? 4 : 9);
            }
            if (names) y = Mathf.Max(y, top + 4 + nameH);
            y += brief ? 2 : 6;
            if (draw && names)
            {
                if (fresh)   // 형광펜
                    Ui.Box(new Rect(x + 6, top + 4, Mathf.Min(Ui.Width(rule.title, nameSt), NameW - 10) + 8, titleH), new Color(1f, 0.85f, 0.2f, 0.5f), 2f);
                Ui.Label(new Rect(x + 10, top + 4, NameW - 10, titleH), rule.title, nameSt, Ui.Ink);
                if (fresh)
                {
                    var tag = new Rect(x + 10, top + 4 + titleH + 4, 42, 20);
                    var red = new Color(0.75f, 0.14f, 0.12f);
                    Ui.Rotated(tag.center, -6f, () =>
                    {
                        Ui.Box(tag, Ui.A(red, 0.08f), 3f);
                        Ui.Outline(tag, Ui.A(red, 0.85f), 1.5f, 3f);
                        Ui.Label(tag, Lang.T("새로"), Ui.St(12, true, TextAnchor.MiddleCenter, false, false), red);
                    });
                }
            }
            if (draw) Ui.HLine(x, y, w, Ui.A(Ui.Ink, 0.14f));
            y += 1;
        }
        return any ? y + GroupGap : y;
    }
}
