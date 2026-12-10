using System.Collections.Generic;
using UnityEngine;

// 공포 연출 (RunRules.SetPiece, 3D 쪽 World/StoreWorld.SetPiece.cs). 12-07
// 놀람(GameController.Scares.cs)처럼 이상현상이 아니다: 신고할 것도, 급여·위험도도 없고 남는 것도 없다.
// 순찰을 시작할 때 이번 순찰의 연출(회차를 시작할 때 정해 둔 것)과 그 단계(RunRules.SetPieceLevel: 다시 나오면 하나 위)를 정하고,
// 때가 되면 차례대로 진행한다:
//  안 보는 사이 소리(신호) → 보러 오면 무언가 있다(드러남). 드러나지 않고 지나가도 된다 (그날은 소리만 난 것이다).
// 글은 일이 다 끝나고 조용해진 뒤에 짧게 (GameController.PatrolNote.cs, 12-10). 잡무를 하는 동안에도 미룬다 ("했다: …" 에 덮이지 않게).
public partial class GameController
{
    string setPiece = "";            // 이번 순찰의 연출 ("" 이면 없다)
    int setPieceLevel = 1;           // 그 연출의 단계 (RunRules.SetPieceLevel, PLAN_STEAM 2-2)
    bool setPieceMarked;             // 이번 순찰에 GameState.setPiecesShown 에 적었다
    int setPieceStage;               // 0 신호 전, 1 신호가 났다, 2 드러났다(또는 끝), 3 끝 (택배의 마지막 단계)
    float setPieceSince, setPieceAt, setPieceHidden, setPieceFreeSince;
    bool setPieceWasBusy;
    string setPieceForce;            // 봇·검사용: 다음 순찰에 이것을 건다 (리플렉션으로 넣는다)
    Texture2D setPiecePhoto;         // photo_me: 받은 사진
    float setPiecePhotoAt = -100f;
    const float PhotoShowSec = 7f;
    float setPieceCallAt = -100f, setPieceBuzzLast;   // out_store_call: 울리기 시작한 때 (Time.time), 마지막 진동
    const float CallRingSec = 5.6f, CallShowSec = 11f;
    const float ShadowMeHold = 0.9f;                  // shadow_me: 그 잡무 단계를 이만큼 늘인다

    // BeginPatrol 에서 (ScaresBeginPatrol 다음)
    void SetPieceBeginPatrol()
    {
        setPieceStage = 0;
        setPieceAt = -1f;
        setPieceHidden = 0f;
        setPieceWasBusy = false;
        setPieceFreeSince = Time.time;
        if (setPiecePhoto != null) Destroy(setPiecePhoto);
        setPiecePhoto = null;
        setPiecePhotoAt = -100f;
        setPieceCallAt = -100f;
        setPiece = TodaySetPiece(patrolOutside);
        // 배치에 없던 이상현상(어제 놓쳐 다시 나온 것·대신 고른 것)과 부딪치면 이번 순찰엔 쉰다 (RunRules.SetPieceClash)
        if (setPiece != "" && RunRules.SetPieceClash(setPiece, patrolActive.Keys))
        {
            Debug.Log("[setpiece] D" + state.day + " " + setPiece + " skipped: clashes with " + string.Join(",", new List<string>(patrolActive.Keys).ToArray()));
            setPiece = "";
        }
        if (!string.IsNullOrEmpty(setPieceForce)) { setPiece = setPieceForce; setPieceForce = null; }
        setPieceLevel = RunRules.SetPieceLevel(setPiece, state.day, state.setPiecesShown);
        setPieceMarked = false;
        if (world != null) world.TakeSetPieceNote();
        if (world != null) world.ShadowMePrepare(setPiece == "shadow_me");   // 쓸 스포트를 미리 (조명 목록이 순찰 도중 바뀌지 않게)
        if (setPiece != "") Debug.Log("[setpiece] D" + state.day + " " + (patrolOutside ? "outside " : "store ") + setPiece + " level " + setPieceLevel);
    }

    // 오늘 이 순찰의 연출: 회차를 새로 시작할 때 7일치를 정해 둔 것 (RunRules.PlanSetPieces, PLAN_STEAM 2-1).
    // 예전 저장 파일은 회차 배치·잡무·순찰 위협으로 그날 고른다 (RunRules.SetPiece)
    string TodaySetPiece(bool outside)
    {
        var p = state.PlanFor(state.day);
        if (p != null && p.setpiece_planned) return (outside ? p.setpiece_outside : p.setpiece_store) ?? "";
        var kinds = PatrolKinds(p, outside);
        var chores = new List<string>();
        foreach (var run in choresToday)
        {
            var ids = new List<string>();
            foreach (var s in run.steps) ids.Add(s.id);
            chores.Add(run.data.id + (run.odd != null ? ":" + run.odd.id : "") + "|" + string.Join(",", ids.ToArray()));
        }
        return RunRules.SetPiece(state.rackSeed, state.day, outside, kinds, chores, outside ? "" : TodayThreat());
    }

    // 그날 그 순찰(매장/바깥)에 배치된 이상현상 종류
    List<string> PatrolKinds(DayPlan p, bool outside)
    {
        var kinds = new List<string>();
        if (p != null && p.anomalies != null)
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (repo.Anomalies.TryGetValue(id, out a) && RunRules.IsOutside(a) == outside) kinds.Add(a.kind);
            }
        return kinds;
    }

    // 이번 순찰에 연출과 겹치는 놀람은 빼 둔다 (UpdateScares·UpdateChoreScare 가 부른다)
    bool SetPieceOverlaps(string scare)
    {
        switch (setPiece)
        {
            case "ice_knock": return scare == "freezer";
            case "out_store_me": return scare == "out_store_dark";
            case "out_glass_writing": return scare == "out_glass";
            case "tag_door": return scare == "storage_knock";   // 창고 문 안쪽 두드림
            case "out_bus": return scare == "out_car";          // 지나가는 차
            case "out_cctv_pole": return scare == "out_steps";  // 따라오는 발소리 (등 뒤에 선 사람과 섞이지 않게)
            case "out_vend": return scare == "out_can";          // 굴러오는 캔 (마지막에 발치로 캔이 굴러온다)
        }
        return false;
    }

    // 다른 것이 울리거나 방금 놀란 참이 아니다
    bool SetPieceCalm { get { return !ScareBlocked && patrolElapsed - scareLastAt > 6f; } }

    // 신호가 났다: 다른 놀람은 한동안 쉰다
    void SetPieceCue()
    {
        MarkSetPieceShown();
        setPieceStage = 1;
        setPieceSince = Time.time;
        scareLastAt = patrolElapsed;
        scareQuietUntil = patrolElapsed + RunRules.SetPieceQuietSec;   // 연출 뒤 조용한 틈 (12-10)
    }

    // 이 회차에 이 연출을 이 단계로 보여 줬다 (다음에 나오면 하나 위). 신호가 난 때 한 번
    void MarkSetPieceShown()
    {
        if (setPieceMarked || setPiece == "") return;
        setPieceMarked = true;
        if (state.setPiecesShown == null) state.setPiecesShown = new List<string>();
        state.setPiecesShown.Add(setPiece + ":" + setPieceLevel);
    }

    // Update 의 순찰 단계에서 (UpdateScares 다음)
    void UpdateSetPiece()
    {
        if (phase != Phase.Patrol || world == null || Caught) return;
        if (setPieceWasBusy && !ChoreBusy) setPieceFreeSince = Time.time;
        setPieceWasBusy = ChoreBusy;
        var note = world.TakeSetPieceNote();
        if (note != null) PatrolNote(note);   // 끝나고 조용해지면 띄운다 (GameController.PatrolNote.cs)
        if (setPiece == "" || setPieceStage >= 3) return;
        string key = ChoreBusy ? choreRun.Key(choreStep) : null;
        float worked = ChoreBusy ? Time.time - choreFrom : 0f;
        switch (setPiece)
        {
            case "counter_me":
                if (setPieceStage == 0)
                {
                    // 계산대에서 먼 곳에서 일하는 동안 (끝날 때까지 돌아볼 수 없다). 그런 일이 없으면 순찰 후반에 계산대가 안 보일 때
                    bool busyAway = ChoreBusy && worked > 0.4f && worked < choreSec - 0.6f && world.AwayFromCounter(4.5f);
                    bool late = !ChoreBusy && patrolElapsed > PatrolLimit * 0.5f && world.AwayFromCounter(6f) && !world.CounterInSight(40f);
                    if ((busyAway || late) && patrolElapsed > 12f && SetPieceCalm)
                    {
                        world.CounterBeeps();
                        SetPieceCue();
                        PatrolNote(Lang.T("계산대 쪽에서 바코드 찍는 소리가 났었다. 계산대엔 아무도 없었다."));
                        if (setPieceLevel < 2) setPieceStage = 3;
                    }
                }
                else if (setPieceStage == 1)
                {
                    if (Time.time - setPieceSince > 40f) { setPieceStage = 3; break; }
                    // 계산대를 보는 순간 불이 깜빡이고, 그 한순간 계산대 안에 내가 서 있다 (단계 3: 깜빡일 때마다 다가온다)
                    if (!ChoreBusy && Time.time - setPieceFreeSince > 0.5f && !ScareBlocked && world.CounterMe(setPieceLevel >= 3))
                    {
                        setPieceStage = 3;
                        scareLastAt = patrolElapsed;
                    }
                }
                break;

            case "ice_knock":
                if (setPieceStage == 0)
                {
                    if (key == "restock.ice" && worked > 0.9f && SetPieceCalm)
                    {
                        world.IceKnock();
                        SetPieceCue();
                        PatrolNote(Lang.T("냉동고 안쪽에서 누가 두드렸다. 안에는 얼음뿐이다."));
                        if (setPieceLevel < 2) setPieceStage = 3;
                    }
                }
                else if (setPieceStage == 1)
                {
                    // 돌아서서 몇 걸음 가면 뚜껑을 안에서 한 번 더 친다
                    if (Time.time - setPieceSince > 30f) { setPieceStage = 3; break; }
                    if (!ChoreBusy && Time.time - setPieceFreeSince > 3.5f && !ScareBlocked && world.IceKnockAgain())
                    {
                        setPieceStage = 3;
                        scareLastAt = patrolElapsed;
                        PatrolNote(Lang.T("냉동고 뚜껑이 안에서 밀려 올라왔었다."));
                    }
                }
                break;

            case "parcel_me":
                if (setPieceStage == 0)
                {
                    if (key == "parcel.check" && worked > 0.3f)
                    {
                        // 송장: 일하는 동안 읽힌다. 다 확인하고 나면 상자 안에서 두드린다
                        patrolMessage = Lang.T("송장을 확인한다. 받는 사람… 내 이름이다. 주소는 이 매장. 보낸 날짜가 내일이다.");
                        MarkSetPieceShown();
                        setPieceStage = 1;
                        setPieceSince = Time.time;
                        setPieceAt = choreFrom + choreSec + 0.9f;
                    }
                }
                else if (setPieceStage == 1)
                {
                    if (Time.time >= setPieceAt && !ScareBlocked)
                    {
                        world.ParcelKnock(false);
                        scareLastAt = patrolElapsed;
                        PatrolNote(Lang.T("내 이름이 적힌 상자 안에서 누가 두드렸다."));
                        setPieceStage = setPieceLevel >= 2 ? 2 : 3;
                    }
                }
                else if (setPieceStage == 2)
                {
                    // 단계 2: 그 상자를 옮기려고 들면 안에서 손톱으로 긁는다
                    if (key == "parcel.stack" && worked > 0.7f)
                    {
                        world.ParcelKnock(true);
                        scareLastAt = patrolElapsed;
                        PatrolNote(Lang.T("들어 올린 상자 안에서 손톱이 긁었다."));
                        setPieceStage = 3;
                    }
                }
                break;

            case "photo_me":
                if (setPieceStage == 0)
                {
                    // 일하는 동안 (돌아볼 수 없다) 내 뒤에서 찍는다. 찍을 자리가 없으면 다음 일에서
                    if (ChoreBusy && worked > 0.5f && worked < choreSec - 0.5f && patrolElapsed > 15f && SetPieceCalm && !world.InWalkIn)
                    {
                        setPiecePhoto = world.PhotoBehindMe(setPieceLevel >= 2);
                        if (setPiecePhoto == null) break;
                        world.PhoneBuzz();
                        SetPieceCue();
                    }
                }
                else if (setPieceStage == 1 && !ChoreBusy && Time.time - setPieceFreeSince > 0.6f)
                {
                    setPieceStage = 3;
                    setPiecePhotoAt = GameTime.Now;
                    PatrolNote(setPieceLevel >= 2
                        ? Lang.T("모르는 번호가 보낸 사진. 방금의 내 뒷모습, 그리고 내 바로 뒤에 선 누군가.")
                        : Lang.T("모르는 번호가 보낸 사진. 방금 일하던 내 뒷모습이었다."));
                }
                break;

            case "out_store_me":
                if (setPieceStage == 0 && patrolElapsed > 15f && SetPieceCalm && world.StoreMe(setPieceLevel >= 2))
                {
                    SetPieceCue();
                    setPieceStage = 3;   // 글은 StoreWorld 가 드러난 뒤에 넘긴다 (TakeSetPieceNote)
                }
                break;

            case "cctv_me":
                if (setPieceStage == 0)
                {
                    // counter_me 와 같다: 계산대에서 먼 곳에서 일하는 동안, 그런 일이 없으면 순찰 후반에 계산대가 안 보일 때
                    bool busyAway = ChoreBusy && worked > 0.4f && worked < choreSec - 0.6f && world.AwayFromCounter(4.5f);
                    bool late = !ChoreBusy && patrolElapsed > PatrolLimit * 0.5f && world.AwayFromCounter(6f) && !world.CounterInSight(40f);
                    if ((busyAway || late) && patrolElapsed > 12f && SetPieceCalm && world.CctvMe(setPieceLevel))
                    {
                        SetPieceCue();
                        setPieceStage = 3;   // 모니터를 보면 StoreWorld 가 드러내고 글을 넘긴다 (TakeSetPieceNote)
                        PatrolNote(Lang.T("계산대 쪽 CCTV 모니터가 지직거렸다."));
                    }
                }
                break;

            case "tag_door":
                if (setPieceStage == 0)
                {
                    // 창고 문 밑이 안 보이는 곳에 있을 때 (일하는 중이어도 된다: 소리만 난다)
                    if (patrolElapsed > 12f && SetPieceCalm && world.TagDoor(setPieceLevel))
                    {
                        SetPieceCue();
                        setPieceStage = 3;   // 보면 StoreWorld 가 글을 넘긴다
                        PatrolNote(Lang.T("창고 문 쪽에서 플라스틱 긁히는 소리가 났었다."));
                    }
                }
                break;

            case "out_bus":
                if (setPieceStage == 0 && patrolElapsed > 15f && SetPieceCalm && world.DarkBus(setPieceLevel))
                {
                    SetPieceCue();
                    setPieceStage = 3;   // 보면 StoreWorld 가 드러내고 글을 넘긴다
                    PatrolNote(Lang.T("불 꺼진 버스가 정류장에 섰다 갔다. 이 시간엔 버스가 없다."));
                }
                break;

            case "out_vend":
                // 매장 앞 인도·도로에서 길 건너 자판기 쪽을 안 보는 사이 (StoreWorld.Vend.cs). 보면 그쪽이 드러내고 글을 넘긴다
                if (setPieceStage == 0 && patrolElapsed > 10f && SetPieceCalm && world.VendFigure(setPieceLevel))
                {
                    SetPieceCue();
                    setPieceStage = 3;
                }
                break;

            case "out_cctv_pole":
                if (setPieceStage == 0 && patrolElapsed > 12f && SetPieceCalm && world.AlleyCamFollow(setPieceLevel))
                {
                    SetPieceCue();
                    setPieceStage = 3;   // 그다음 글은 StoreWorld 가 넘긴다 (TakeSetPieceNote)
                    PatrolNote(Lang.T("골목 벽의 방범 카메라가 나를 따라 돌았다."));
                }
                break;

            case "out_store_call":
                if (setPieceStage == 0)
                {
                    // 매장 앞이 안 보이는 곳(골목·뒷마당)에 한동안 있으면 휴대폰이 울린다
                    setPieceHidden = patrolElapsed > 20f && world.FrontHidden() ? setPieceHidden + Time.deltaTime : 0f;
                    if (setPieceHidden > 3f && SetPieceCalm)
                    {
                        SetPieceCue();
                        setPieceCallAt = Time.time;
                        setPieceBuzzLast = 0f;
                        world.PhoneBuzz();
                        PatrolNote(Lang.T("비어 있는 매장의 번호로 전화가 걸려 왔었다."));
                    }
                }
                else if (setPieceStage == 1)
                {
                    float since = Time.time - setPieceCallAt;
                    if (since < CallRingSec && since - setPieceBuzzLast >= 1.4f) { world.PhoneBuzz(); setPieceBuzzLast = since; }
                    if (since >= CallRingSec + 2.6f)
                    {
                        // 단계 2: 끊긴 뒤 그 번호로 문자
                        if (setPieceLevel >= 2) { world.PhoneBuzz(); PatrolNote(Lang.T("매장 번호로 온 문자: '밖에 추워요. 들어와요.'")); }
                        else PatrolNote(Lang.T("부재중 전화 1통. 이 매장 번호였다."));
                        setPieceStage = 3;
                    }
                }
                break;

            case "shadow_me":
                if (setPieceStage == 0)
                {
                    // 오래 걸리는 일(2.4초~)을 막 시작했을 때 (끝날 때까지 돌아볼 수 없다). 그림자가 비칠 등이 없는 자리면 다음 일에서.
                    // 그림자가 다 다가와 선 모습을 볼 틈이 있게 그 단계를 ShadowMeHold 초 늘인다 (일찍 시작해 진행 막대는 거의 그대로)
                    if (ChoreBusy && choreSec >= 2.4f && worked > 0.1f && worked < 0.6f && patrolElapsed > 12f && SetPieceCalm
                        && world.ShadowMe(setPieceLevel))
                    {
                        SetPieceCue();
                        choreSec += ShadowMeHold;
                    }
                }
                else if (setPieceStage == 1 && !ChoreBusy)
                {
                    // 일을 마쳐 고개를 돌릴 수 있게 되는 그 순간 치운다: 돌아보면 아무도 없다 (글은 StoreWorld 가 넘긴다)
                    world.ShadowMeEnd(setPieceLevel);
                    setPieceStage = 3;
                    scareLastAt = patrolElapsed;
                }
                break;

            case "out_glass_writing":
                if (setPieceStage == 0)
                {
                    // 매장 앞이 안 보이는 곳(골목·뒷마당)에 한동안 있으면
                    setPieceHidden = patrolElapsed > 20f && world.FrontHidden() ? setPieceHidden + Time.deltaTime : 0f;
                    if (setPieceHidden > 3.5f && SetPieceCalm)
                    {
                        world.GlassWriting(setPieceLevel);
                        SetPieceCue();
                        PatrolNote(Lang.T("매장 쪽에서 유리를 문지르는 소리가 났었다."));
                    }
                }
                else if (setPieceStage == 1 && world.GlassWritingSeen())
                {
                    setPieceStage = 3;
                    PatrolNote(Lang.F("출입문 유리 안쪽에 손가락 글씨: '{0}'. 밖에서 읽히게 썼다.", StoreWorld.GlassWritingText(setPieceLevel)));
                }
                break;
        }
    }

    // out_store_call: 걸려 온 전화 → 부재중 → (단계 2) 문자. 휴대폰 화면 (순찰 HUD 위, 오른쪽). DrawPatrol 이 부른다
    void DrawSetPieceCall(float W, float H)
    {
        if (setPieceCallAt < 0f || setPiece != "out_store_call") return;
        float since = Time.time - setPieceCallAt, show = CallShowSec + (setPieceLevel >= 2 ? 2f : 0f);
        if (since < 0f || since > show) return;
        float a = Ui.Appear(since, 0.3f) * Mathf.Clamp01((show - since) / 0.6f);
        var keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, keep.a * a);
        float w = 250f, h = 300f;
        var r = new Rect(W - w - 44f, H / 2f - h / 2f - 40f + (1f - Ui.Appear(since, 0.3f)) * 24f, w, h);
        Ui.Box(r, PhoneBezel, 18f);
        var screen = new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f);
        Ui.Box(screen, PhoneScreen, 12f);
        float x = screen.x + 14f, cw = screen.width - 28f;
        if (since < CallRingSec)
        {
            // 걸려 오는 전화: 가운데 이름, 번호 밑에 '매장 전화', 숨 쉬듯 커졌다 작아지는 동그라미
            Ui.Label(new Rect(x, screen.y + 18f, cw, 18f), Lang.T("수신 전화"), Ui.St(12, false, TextAnchor.MiddleCenter, false, false), Ui.Mute);
            Ui.Label(new Rect(x, screen.y + 44f, cw, 28f), StoreName, Ui.St(20, true, TextAnchor.MiddleCenter, true, false), Ui.Text);
            Ui.Label(new Rect(x, screen.y + 74f, cw, 18f), Lang.T("매장 전화"), Ui.St(13, false, TextAnchor.MiddleCenter, false, false), Ui.Dim);
            float pulse = 0.5f + 0.5f * Mathf.Sin(since * 5f);
            var c = new Vector2(screen.center.x, screen.yMax - 62f);
            Ui.Circle(c, 26f + pulse * 6f, Ui.A(Ui.Calm, 0.18f + 0.12f * pulse));
            Ui.Circle(c, 22f, Ui.A(Ui.Calm, 0.85f));
        }
        else
        {
            Ui.Label(new Rect(x, screen.y + 14f, cw, 18f), StoreName, Ui.St(14, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
            Ui.HLine(x, screen.y + 40f, cw, new Color(1f, 1f, 1f, 0.07f));
            var bs = Ui.St(14, false, TextAnchor.UpperLeft, false, true);
            float y = HomeCard(x, screen.y + 52f, cw, Lang.T("전화"), Lang.T("부재중 전화 1통 · 매장 전화"), bs, Ui.Danger);
            if (setPieceLevel >= 2 && since >= CallRingSec + 2.6f)
                HomeBubble(x, y + 4f, cw, Lang.T("밖에 추워요. 들어와요."), bs, false, cw * 0.8f - 20f);
        }
        GUI.color = keep;
    }

    // photo_me: 받은 사진을 휴대폰 화면으로 잠깐 (순찰 HUD 위, 오른쪽). DrawPatrol 이 부른다
    void DrawSetPiecePhoto(float W, float H)
    {
        if (setPiecePhoto == null) return;
        float since = GameTime.Now - setPiecePhotoAt;
        if (since < 0f || since > PhotoShowSec) return;
        float a = Ui.Appear(since, 0.3f) * Mathf.Clamp01((PhotoShowSec - since) / 0.6f);
        var keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, keep.a * a);
        float w = 250f, ph = (w - 24f) * 4f / 3f, h = ph + 96f;
        var r = new Rect(W - w - 44f, H / 2f - h / 2f - 40f + (1f - Ui.Appear(since, 0.3f)) * 24f, w, h);
        Ui.Box(r, PhoneBezel, 18f);
        var screen = new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f);
        Ui.Box(screen, PhoneScreen, 12f);
        Ui.Label(new Rect(screen.x + 12f, screen.y + 10f, screen.width - 24f, 20f), Lang.T("모르는 번호"), Ui.St(15, true), Ui.Text);
        Ui.Label(new Rect(screen.x + 12f, screen.y + 32f, screen.width - 24f, 18f), Lang.T("방금 · 사진 1장"), Ui.St(12), Ui.Mute);
        GUI.DrawTexture(new Rect(screen.x + 4f, screen.y + 58f, screen.width - 8f, ph), setPiecePhoto, ScaleMode.ScaleAndCrop);
        GUI.color = keep;
    }

    // 봇·검사용: 이번 순찰의 연출을 바꾼다 (진행 중인 것은 처음부터). level 0 이면 게임처럼 정한다
    void ForceSetPiece(string kind) { ForceSetPieceLevel(kind, 0); }

    void ForceSetPieceLevel(string kind, int level)
    {
        setPiece = kind ?? "";
        setPieceLevel = level > 0 ? level : RunRules.SetPieceLevel(setPiece, state.day, state.setPiecesShown);
        setPieceMarked = false;
        setPieceStage = 0;
        setPieceHidden = 0f;
        if (world != null) world.ShadowMePrepare(setPiece == "shadow_me");
        Debug.Log("[setpiece] force " + setPiece + " level " + setPieceLevel);
    }
}
