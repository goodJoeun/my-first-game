using System.Collections.Generic;
using UnityEngine;

// 공포 연출 (RunRules.SetPiece, 3D 쪽 World/StoreWorld.SetPiece.cs). 12-07
// 놀람(GameController.Scares.cs)처럼 이상현상이 아니다: 신고할 것도, 급여·위험도도 없고 남는 것도 없다.
// 순찰을 시작할 때 이번 순찰의 연출을 정하고(회차 시드), 때가 되면 단계별로 진행한다:
//  안 보는 사이 소리(신호) → 보러 오면 무언가 있다(드러남). 드러나지 않고 지나가도 된다 (그날은 소리만 난 것이다).
// 글은 잡무를 하는 동안에는 미뤘다가 일을 마친 뒤에 띄운다 ("했다: …" 에 덮이지 않게).
public partial class GameController
{
    string setPiece = "";            // 이번 순찰의 연출 ("" 이면 없다)
    int setPieceStage;               // 0 신호 전, 1 신호가 났다, 2 드러났다(또는 끝), 3 끝 (택배의 마지막 단계)
    float setPieceSince, setPieceAt, setPieceHidden, setPieceFreeSince;
    bool setPieceWasBusy;
    string setPieceSay;              // 일을 마치면 띄울 글
    string setPieceForce;            // 봇·검사용: 다음 순찰에 이것을 건다 (리플렉션으로 넣는다)
    Texture2D setPiecePhoto;         // photo_me: 받은 사진
    float setPiecePhotoAt = -100f;
    const float PhotoShowSec = 7f;

    // BeginPatrol 에서 (ScaresBeginPatrol 다음)
    void SetPieceBeginPatrol()
    {
        setPieceStage = 0;
        setPieceAt = -1f;
        setPieceHidden = 0f;
        setPieceSay = null;
        setPieceWasBusy = false;
        setPieceFreeSince = Time.time;
        if (setPiecePhoto != null) Destroy(setPiecePhoto);
        setPiecePhoto = null;
        setPiecePhotoAt = -100f;
        setPiece = TodaySetPiece(patrolOutside);
        if (!string.IsNullOrEmpty(setPieceForce)) { setPiece = setPieceForce; setPieceForce = null; }
        if (world != null) world.TakeSetPieceNote();
        if (setPiece != "") Debug.Log("[setpiece] D" + state.day + " " + (patrolOutside ? "outside " : "store ") + setPiece);
    }

    // 오늘 이 순찰의 연출 (회차 배치·잡무·순찰 위협으로 정한다: FearCheck 와 같은 함수)
    string TodaySetPiece(bool outside)
    {
        var p = state.PlanFor(state.day);
        var kinds = new List<string>();
        if (p != null && p.anomalies != null)
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (repo.Anomalies.TryGetValue(id, out a) && RunRules.IsOutside(a) == outside) kinds.Add(a.kind);
            }
        var chores = new List<string>();
        foreach (var run in choresToday)
        {
            var ids = new List<string>();
            foreach (var s in run.steps) ids.Add(s.id);
            chores.Add(run.data.id + (run.odd != null ? ":" + run.odd.id : "") + "|" + string.Join(",", ids.ToArray()));
        }
        return RunRules.SetPiece(state.rackSeed, state.day, outside, kinds, chores, outside ? "" : TodayThreat());
    }

    // 이번 순찰에 연출과 겹치는 놀람은 빼 둔다 (UpdateScares·UpdateChoreScare 가 부른다)
    bool SetPieceOverlaps(string scare)
    {
        switch (setPiece)
        {
            case "ice_knock": return scare == "freezer";
            case "out_store_me": return scare == "out_store_dark";
            case "out_glass_writing": return scare == "out_glass";
        }
        return false;
    }

    // 다른 것이 울리거나 방금 놀란 참이 아니다
    bool SetPieceCalm { get { return !ScareBlocked && patrolElapsed - scareLastAt > 6f; } }

    // 신호가 났다: 다른 놀람은 한동안 쉰다
    void SetPieceCue()
    {
        setPieceStage = 1;
        setPieceSince = Time.time;
        scareLastAt = patrolElapsed;
    }

    // Update 의 순찰 단계에서 (UpdateScares 다음)
    void UpdateSetPiece()
    {
        if (phase != Phase.Patrol || world == null) return;
        if (setPieceWasBusy && !ChoreBusy) setPieceFreeSince = Time.time;
        setPieceWasBusy = ChoreBusy;
        var note = world.TakeSetPieceNote();
        if (note != null) setPieceSay = note;
        if (setPieceSay != null && !ChoreBusy && Time.time - setPieceFreeSince > 0.7f) { patrolMessage = setPieceSay; setPieceSay = null; }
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
                        setPieceSay = "…방금 계산대 쪽에서 바코드 찍는 소리가 났다. 삑. …삑. 계산대에는 아무도 없을 텐데.";
                        if (state.day < RunRules.CounterMeSeenFromDay) setPieceStage = 3;
                    }
                }
                else if (setPieceStage == 1)
                {
                    if (Time.time - setPieceSince > 40f) { setPieceStage = 3; break; }
                    // 계산대를 보는 순간 불이 깜빡이고, 그 한순간 계산대 안에 내가 서 있다
                    if (!ChoreBusy && Time.time - setPieceFreeSince > 0.5f && !ScareBlocked && world.CounterMe())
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
                        setPieceSay = "…얼음 봉지 밑, 냉동고 안쪽에서 누가 두드렸다. 똑. 똑. 똑. 냉동고 바닥까지 얼음뿐이다.";
                        if (state.day < 4) setPieceStage = 3;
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
                        setPieceSay = "등 뒤에서 냉동고 뚜껑이 쿵, 하고 들썩였다. 안에서 밀어 올린 것처럼.";
                    }
                }
                break;

            case "parcel_me":
                if (setPieceStage == 0)
                {
                    if (key == "parcel.check" && worked > 0.3f)
                    {
                        // 송장: 일하는 동안 읽힌다. 다 확인하고 나면 상자 안에서 두드린다
                        patrolMessage = "송장을 확인한다. 받는 사람… 내 이름이다. 주소는 이 매장. 보낸 날짜가 내일이다.";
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
                        patrolMessage = "…내 이름이 적힌 상자 안에서 두드린다. 똑, 똑, 똑. 안쪽에서.";
                        setPieceStage = state.day >= 4 ? 2 : 3;
                    }
                }
                else if (setPieceStage == 2)
                {
                    // 4일차부터: 그 상자를 옮기려고 들면 안에서 손톱으로 긁는다
                    if (key == "parcel.stack" && worked > 0.7f)
                    {
                        world.ParcelKnock(true);
                        scareLastAt = patrolElapsed;
                        setPieceSay = "들어 올린 상자 안에서 손톱으로 긁는 소리가 났다. 상자를 받친 손바닥으로 전해졌다.";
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
                        setPiecePhoto = world.PhotoBehindMe(state.day >= RunRules.PhotoSomeoneFromDay);
                        if (setPiecePhoto == null) break;
                        world.PhoneBuzz();
                        SetPieceCue();
                    }
                }
                else if (setPieceStage == 1 && !ChoreBusy && Time.time - setPieceFreeSince > 0.6f)
                {
                    setPieceStage = 3;
                    setPiecePhotoAt = Time.unscaledTime;
                    patrolMessage = state.day >= RunRules.PhotoSomeoneFromDay
                        ? "모르는 번호가 사진을 보냈다. 방금 일하던 내 뒷모습. …내 바로 뒤에 누가 서서 이쪽을 보고 있다."
                        : "모르는 번호가 사진을 보냈다. 방금 일하던 내 뒷모습이다. 매장 안, 내 뒤에서 찍었다. …매장에는 나밖에 없다.";
                }
                break;

            case "out_store_me":
                if (setPieceStage == 0 && patrolElapsed > 15f && SetPieceCalm && world.StoreMe())
                {
                    SetPieceCue();
                    setPieceStage = 3;   // 글은 StoreWorld 가 드러난 뒤에 넘긴다 (TakeSetPieceNote)
                }
                break;

            case "out_glass_writing":
                if (setPieceStage == 0)
                {
                    // 매장 앞이 안 보이는 곳(골목·뒷마당)에 한동안 있으면
                    setPieceHidden = patrolElapsed > 20f && world.FrontHidden() ? setPieceHidden + Time.deltaTime : 0f;
                    if (setPieceHidden > 3.5f && SetPieceCalm)
                    {
                        world.GlassWriting(state.day);
                        SetPieceCue();
                        patrolMessage = "…멀리 매장 쪽에서 유리를 손가락으로 문지르는 소리가 난다. 끼익… 끼이익.";
                    }
                }
                else if (setPieceStage == 1 && world.GlassWritingSeen())
                {
                    setPieceStage = 3;
                    patrolMessage = "출입문 왼쪽 유리 안쪽에 김이 서려 있다. 손가락으로 쓴 글씨: '" + StoreWorld.GlassWritingText(state.day)
                                    + "'. …밖에서 읽히게 써 놓았다. 매장 안에는 아무도 없다.";
                }
                break;
        }
    }

    // photo_me: 받은 사진을 휴대폰 화면으로 잠깐 (순찰 HUD 위, 오른쪽). DrawPatrol 이 부른다
    void DrawSetPiecePhoto(float W, float H)
    {
        if (setPiecePhoto == null) return;
        float since = Time.unscaledTime - setPiecePhotoAt;
        if (since < 0f || since > PhotoShowSec) return;
        float a = Ui.Appear(since, 0.3f) * Mathf.Clamp01((PhotoShowSec - since) / 0.6f);
        var keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, keep.a * a);
        float w = 250f, ph = (w - 24f) * 4f / 3f, h = ph + 96f;
        var r = new Rect(W - w - 44f, H / 2f - h / 2f - 40f + (1f - Ui.Appear(since, 0.3f)) * 24f, w, h);
        Ui.Box(r, PhoneBezel, 18f);
        var screen = new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f);
        Ui.Box(screen, PhoneScreen, 12f);
        Ui.Label(new Rect(screen.x + 12f, screen.y + 10f, screen.width - 24f, 20f), "모르는 번호", Ui.St(15, true), Ui.Text);
        Ui.Label(new Rect(screen.x + 12f, screen.y + 32f, screen.width - 24f, 18f), "방금 · 사진 1장", Ui.St(12), Ui.Mute);
        GUI.DrawTexture(new Rect(screen.x + 4f, screen.y + 58f, screen.width - 8f, ph), setPiecePhoto, ScaleMode.ScaleAndCrop);
        GUI.color = keep;
    }

    // 봇·검사용: 이번 순찰의 연출을 바꾼다 (진행 중인 것은 처음부터)
    void ForceSetPiece(string kind)
    {
        setPiece = kind ?? "";
        setPieceStage = 0;
        setPieceHidden = 0f;
        Debug.Log("[setpiece] force " + setPiece);
    }
}
