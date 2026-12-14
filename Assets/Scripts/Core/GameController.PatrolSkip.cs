using System.Collections.Generic;
using UnityEngine;

// 순찰을 돌지 않는다 (12-13 사용자: "실내 잡무, 야외 순찰을 안하고 바로 돌아간다").
//  - 둘러봤는지: 걸은 거리와 가장 멀리 간 곳으로 본다 (LookedWalk·LookedFar). 하나라도 신고했으면 둘러본 것이다.
//    둘러보지 않고 R 을 누르면 한 번 되묻고, 또 누르면 막지 않고 돌아간다. 그러면 '이상 없음' 보고로 치지 않는다 (위험도가 내리지 않는다).
//  - 안 본 것은 계산대로 온다: 거기 무언가 있었으면 다음 손님 뒤의 조용한 틈에 계산대 연출이 하나 생긴다
//    (매장을 안 돌았으면 CCTV 속 통로, 바깥을 안 돌았으면 문으로 들어오는 발자국. 계산대는 하루 둘까지라는 셈은 그대로).
//  - 점장이 한마디 한다 (messenger.json 의 patrol_skip / outside_skip).
//  - 남긴 잡무: 정산에 적히고, 다음 날 아침 그대로 남아 있다. 5일차부터는 다 되어 있다 — 누가 했는지는 모른다.
//  - 한자리에 가만히 서 있으면 먼저 먼 데서 소리가 나고(보러 오라고), 그래도 서 있으면 발소리가 내 바로 뒤까지 온다.
public partial class GameController
{
    const float LookedWalk = 14f, LookedFar = 5f, LookedWalkOut = 22f, LookedFarOut = 8f;   // 매장 / 바깥 (m)
    const float StillRadius = 1.6f;
    float patrolWalk, patrolFar;       // 이번 순찰에서 걸은 거리, 시작한 자리에서 가장 멀리 간 거리
    Vector3 patrolFrom, patrolLast, stillAt;
    bool patrolTracking;
    float returnAskedAt = -99f;        // 둘러보지 않고 R 을 처음 누른 때
    float stillSec;
    int stillStage;
    bool bumpNoted;
    int daySkipped;                    // 오늘 둘러보지 않고 돌아온 순찰
    readonly List<string> undoneToday = new List<string>();   // 오늘 못 한 잡무 (정산·다음 날 아침)

    bool PatrolLooked
    {
        get { return !NothingReported || (patrolWalk >= (patrolOutside ? LookedWalkOut : LookedWalk) && patrolFar >= (patrolOutside ? LookedFarOut : LookedFar)); }
    }

    // BeginPatrol 에서
    void SkipBeginPatrol()
    {
        patrolWalk = patrolFar = 0f;
        patrolTracking = false;
        returnAskedAt = -99f;
        bumpNoted = false;
        stillSec = 0f;
        stillStage = 0;
    }

    // 순찰에서 돌아간다 (R·단추). 둘러보지 않았으면 한 번 되묻는다
    void AskReturn()
    {
        if (StayToSee()) return;   // 일어나는 일을 다 보기 전에는 못 간다 (GameController.Witness.cs)
        float since = GameTime.Now - returnAskedAt;
        if (!PatrolLooked && (since > 8f || since < 0.35f))
        {
            if (since < 0.35f) return;   // 두 번 눌린 것은 하나로
            returnAskedAt = GameTime.Now;
            patrolMessage = patrolOutside
                ? Lang.T("문 앞밖에 안 봤다. 그래도 돌아가려면 R 을 한 번 더.")
                : Lang.T("아직 둘러보지 않았다. 그래도 돌아가려면 R 을 한 번 더.");
            return;
        }
        EndPatrol();
    }

    // Update 의 순찰 단계에서
    void UpdateSkip()
    {
        var cam = Camera.main;
        if (cam == null || Caught) return;
        var p = cam.transform.position;
        p.y = 0f;
        if (!patrolTracking) { patrolTracking = true; patrolFrom = patrolLast = stillAt = p; return; }
        float step = Vector3.Distance(p, patrolLast);
        patrolLast = p;
        if (step < 2f) patrolWalk += step;   // 자리를 옮겨 준 것(문 앞으로)은 걸은 것이 아니다
        else patrolFrom = stillAt = p;
        patrolFar = Mathf.Max(patrolFar, Vector3.Distance(p, patrolFrom));

        if (world.FigureBumps > 0 && !bumpNoted)   // 꿈쩍 않는 것에 부딪혔다 (StoreWorld.Bodies.cs)
        {
            bumpNoted = true;
            scareLastAt = patrolElapsed;
            PatrolNote(Lang.T("부딪쳤는데 꿈쩍도 하지 않았다. 차가웠다."));
        }
        if (Vector3.Distance(p, stillAt) > StillRadius) { stillAt = p; stillSec = 0f; stillStage = 0; return; }
        if (notesOpen || eatOpen || ChoreBusy || ScareBlocked || world.ScareShowing || GazeLocked) return;
        stillSec += Time.deltaTime;
        if (stillStage == 0 && stillSec >= 25f)
        {
            stillStage = 1;
            if (!world.LureThud()) return;
            scareLastAt = patrolElapsed;
            PatrolNote(patrolOutside ? Lang.T("저쪽에서 무언가 넘어지는 소리가 났다.") : Lang.T("저쪽에서 무언가 떨어지는 소리가 났다."));
        }
        else if (stillStage == 1 && stillSec >= 52f)
        {
            stillStage = 2;
            if (!world.StepsBehindMe()) return;
            scareLastAt = patrolElapsed;
            PatrolNote(Lang.T("발소리가 내 바로 뒤까지 왔다가 멎었다."));
            Debug.Log("[skip] D" + state.day + " standing still: steps come t=" + patrolElapsed.ToString("F0"));
        }
        else if (stillStage == 2 && stillSec >= 80f)
        {
            stillStage = 3;
            if (stalkerAt > patrolElapsed) stalkerAt = patrolElapsed;   // 오늘 올 것이었으면 지금 온다
            else if (world.Scare("flicker", false)) scareLastAt = patrolElapsed;
        }
    }

    // EndPatrol 에서 (놓친 것을 세고 다음 칸으로 가기 전에). 둘러보지 않고 돌아왔으면 true
    bool SkipEndPatrol(bool missedAny)
    {
        if (patrolTimeUp || wakeHold || PatrolLooked) return false;
        daySkipped++;
        Debug.Log("[skip] D" + state.day + (patrolOutside ? " outside" : " store") + " patrol skipped walk=" + patrolWalk.ToString("F0") + " far=" + patrolFar.ToString("F0") + " missed=" + missedAny);
        if (missedAny || (setPiece != "" && !setPieceMarked)) SkipFollows(patrolOutside);
        return true;
    }

    // 안 본 것이 계산대로 온다: 다음 손님을 보낸 뒤의 틈에. 오늘 남은 계산대 연출이 있으면 새로 만들지 않고 그것을 앞당긴다
    void SkipFollows(bool outside)
    {
        int next = slotIndex + 1;
        if (counterPiece != "" && counterPieceStage == 0) { counterPieceAfter = Mathf.Min(counterPieceAfter, next); return; }
        if (uneaseCounter != "") { uneaseCounterAfter = Mathf.Min(uneaseCounterAfter, next); return; }
        uneaseCounter = (outside || state.day < 3 ? "door_steps:" : "cctv_aisle:") + (state.day >= 5 ? 2 : 1);
        uneaseCounterAfter = next;
    }

    // StartDay 에서
    void SkipStartDay()
    {
        daySkipped = 0;
        undoneToday.Clear();
        if (state.undone == null) state.undone = new List<string>();
    }

    // EnterSettlement 에서: 오늘 남긴 잡무를 내일로 넘긴다
    void SkipSettle()
    {
        undoneToday.Clear();
        if (patrolDone) foreach (var run in choresToday) if (!run.AllDone) undoneToday.Add(run.data.id);
        state.undone = new List<string>(undoneToday);
    }

    string ChoreNames(List<string> ids)
    {
        var names = new List<string>();
        foreach (var id in ids) { ChoreData c; if (repo.Chores.TryGetValue(id, out c)) names.Add(c.label); }
        return string.Join(", ", names.ToArray());
    }

    // 출근 나레이션에 덧붙는 글 (PrepareAftermath)
    string UndoneNote()
    {
        if (state.undone == null || state.undone.Count == 0) return "";
        string names = ChoreNames(state.undone);
        if (names == "") return "";
        return state.day >= 5
            ? Lang.F("\n어제 남긴 일이 다 끝나 있다: {0}. 누가 했는지는 모른다.", names)
            : Lang.F("\n어제 남긴 일이 그대로 있다: {0}.", names);
    }

    // 정산 순찰 칸
    void SkipSettleLines(System.Text.StringBuilder sb)
    {
        if (daySkipped > 0) sb.AppendLine(Lang.F("  둘러보지 않고 돌아온 순찰 {0}번", daySkipped));
        if (undoneToday.Count > 0) sb.AppendLine(Lang.F("  남긴 잡무: {0}", ChoreNames(undoneToday)));
    }
}
