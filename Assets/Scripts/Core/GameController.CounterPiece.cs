using UnityEngine;

// 계산대 연출 (RunRules.CounterPieces, 3D 쪽 World/StoreWorld.CounterPiece.cs). 12-10 REVIEW_FEAR_1210 1
// 손님이 판단을 받고 나간 뒤 '다음'을 누르면, 오늘 연출이 남아 있고 그 칸이 왔을 때 바로 다음 손님을 부르지 않고 대화창을 내린다.
// 연출이 끝나면 한 줄(무엇이 있었나)을 대화창에 적고, 그다음 '다음'으로 손님을 부른다.
// 줄 선 손님이 있거나(아무도 없어야 한다) 유리 앞에 사람이 남아 있으면 이번엔 쉬고 다음 손님 뒤에 다시.
public partial class GameController
{
    string counterPiece = "";        // 오늘 연출 ("" 이면 없다)
    int counterPieceLevel = 1;
    int counterPieceAfter = 99;      // 이 칸(slotIndex) 손님을 보낸 뒤부터
    int counterPieceStage;           // 0 아직, 1 하는 중(대화창 없음), 2 한 줄 보이는 중, 3 오늘은 끝
    float counterPieceSince;
    int counterScareReaction = -1;   // 계산대 놀람이 난 손님 차례 (같은 손님 뒤에 연출까지 겹치지 않게)
    string counterPieceForce;        // 봇·검사용: "kind:level" 을 넣으면 오늘 것 대신 이것을, 다음 손님 뒤에 곧바로 (리플렉션으로 넣는다)
    bool runnerVisit;                // 오늘 바깥에서 달려온 것이 있었다: 오늘 연출이 끝났거나 없으면 다음 손님 뒤에 그것이 손님으로 (StoreWorld.RunnerVisit.cs)
    const float CounterPieceMaxSec = 80f;   // 손님이 들어왔다 나가는 것까지 (불쾌한 일상 point_fall 이 가장 길다, 45초 안팎)

    bool CounterPieceOn { get { return counterPieceStage == 1 || counterPieceStage == 2; } }

    // StartDay 에서 (ScaresStartDay 다음)
    void CounterPieceStartDay()
    {
        counterPieceStage = 0;
        counterScareReaction = -1;
        counterPiece = "";
        runnerVisit = false;
        counterPieceLevel = 1;
        var plan = RunRules.CounterPiecePlan(state.rackSeed);
        string today = state.day > 0 && state.day < plan.Length ? plan[state.day] : "";
        ParseCounterPiece(today);
        counterPieceAfter = CounterPieceAfterSlot();
    }

    void ParseCounterPiece(string s)
    {
        int c = string.IsNullOrEmpty(s) ? -1 : s.IndexOf(':');
        if (c < 0) return;
        counterPiece = s.Substring(0, c);
        int.TryParse(s.Substring(c + 1), out counterPieceLevel);
    }

    // 순찰이 아닌 칸이 가장 길게 이어진 토막의 가운데쯤 (1일차는 셋째 손님 뒤: 첫 센 장면이 일찍 오게)
    int CounterPieceAfterSlot()
    {
        if (day == null || day.slots == null) return 99;
        if (state.day == 1) return 2;
        int bestFrom = -1, bestLen = 0, from = -1;
        for (int i = 0; i <= day.slots.Length; i++)
        {
            if (i < day.slots.Length && !PatrolSlot(i)) { if (from < 0) from = i; continue; }
            if (from >= 0 && i - from > bestLen) { bestLen = i - from; bestFrom = from; }
            from = -1;
        }
        if (bestLen == 0) return 99;
        int mid = bestFrom + (bestLen - 1) / 2;
        if (bestLen >= 4 && Random.value < 0.5f) mid++;
        return mid;
    }

    bool PatrolSlot(int i)
    {
        string seq = SequenceAt(i);
        if (seq != null) return seq == RunRules.PatrolToken || seq == RunRules.OutsideToken;
        var pool = day.slots[i].pool;
        return pool == "patrol" || pool == "outside";
    }

    // AfterReaction 에서: true 면 연출을 시작했다 (다음 손님은 연출이 끝난 뒤에)
    bool CounterPieceBegin()
    {
        if (runnerVisit && string.IsNullOrEmpty(counterPieceForce) && (counterPiece == "" || counterPieceStage == 3))
        {
            // 오늘 연출이 없거나 끝난 뒤, 다음 손님을 보내고 곧바로
            runnerVisit = false;
            counterPieceForce = "runner_visit:" + (state.day >= RunRules.SetPieceLevel2FromDay ? 2 : 1);
        }
        if (!string.IsNullOrEmpty(counterPieceForce))
        {
            counterPiece = "";
            ParseCounterPiece(counterPieceForce);
            counterPieceForce = null;
            counterPieceStage = 0;
            counterPieceAfter = -1;
        }
        else UneaseCounterTurn();   // 하루에 둘이면 차례인 것을 싣는다 (GameController.Unease.cs)
        if (counterPieceStage != 0 || counterPiece == "" || world == null || slotIndex < counterPieceAfter || current == null) return false;
        if (RunRules.IsVisitor(current) || RunRules.IsSeniorFake(current) || current.id == ReturnEventId) return false;   // 경찰·물류·하은·돌아온 것: 그 장면이 먼저다
        if (reaction != null && reaction.EndsWith(YoonFollowedLine)) return false;   // 윤 간호사를 누가 따라간다
        if (counterScareReaction == reactionCount) return false;   // 방금 계산대 놀람이 났다
        UneaseCounterPrepare();
        if (!world.CounterPiece(counterPiece, counterPieceLevel)) return false;
        counterPieceStage = 1;
        counterPieceSince = Time.time;
        Debug.Log("[setpiece] D" + state.day + " counter " + counterPiece + " level " + counterPieceLevel + " after slot " + slotIndex);
        return true;
    }

    // Update 에서 (계산대 일)
    void UpdateCounterPiece()
    {
        if (counterPieceStage != 1 || world == null) return;
        if (world.CounterPieceRunning && Time.time - counterPieceSince < CounterPieceMaxSec * (counterPiece == "repeat_visit" ? 1.5f : 1f)) return;   // 같은 손님이 세 번 들어왔다 나간다
        if (world.CounterPieceRunning) world.EndScares();   // 너무 오래 걸린다: 거둔다
        string note = world.TakeCounterPieceNote();
        if (world.CounterPieceAborted)
        {
            Debug.Log("[setpiece] D" + state.day + " counter " + counterPiece + " put off (someone in front of the glass)");
            counterPieceStage = 0;
            AdvanceSlot();
            return;
        }
        Debug.Log("[setpiece] D" + state.day + " counter " + counterPiece + " done: " + note);
        if (string.IsNullOrEmpty(note)) { counterPieceStage = 3; AdvanceSlot(); return; }
        counterPieceStage = 2;
        var cam = CounterCam;
        if (cam != null && cam.Zoomed) cam.LookAt(0f, 0f);   // CCTV 를 보고 있었으면 앞으로 (다음 손님이 온다)
        reaction = note;
        reactionAt = GameTime.Now;   // 한 글자씩 다시
        reactionScroll = Vector2.zero;
    }
}
