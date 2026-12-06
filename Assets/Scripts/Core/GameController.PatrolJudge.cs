using System.Collections.Generic;
using UnityEngine;

// 순찰 판단 (12-06 평가, Docs/RULES.md 10-1절). 엔딩 조건은 바꾸지 않는다 (위험도에 작게 더하고 뺄 뿐).
//  - 이상 없는 순찰: 회차 배치(DayPlan.empty_store / empty_outside)가 정한 순찰엔 이상현상이 하나도 없다.
//    아무것도 신고하지 않고 시간 안에 돌아오면 '이상 없음' 보고다. 정말 없었으면 위험도 RunRules.EmptyReportRisk.
//    (있었는데 '이상 없음'으로 돌아오면 놓친 것을 평소처럼 센다.)
//  - 다시 나오는 이상현상: 놓친 이상현상은 다음 날 같은 순찰에, 순찰을 시작하는 곳 가까이 다시 나온다 (GameState.returning).
//    자리는 StoreWorld.PickSpot 이 고른다.
//  - 계산대 호출(호출벨 GameController.Threat.cs, 워크인 차임 GameController.Chores.cs)은 계산대까지 걸어가면 받은 것이다.
public partial class GameController
{
    bool patrolEmpty;                  // 이번 순찰엔 처음부터 이상현상이 하나도 없었다
    int patrolFoundAt, patrolFalseAt;  // 이번 순찰을 시작할 때의 하루 누적 (이번 순찰에서 신고한 수를 셀 때)
    float patrolStartedAt = -99f;      // 이번 순찰을 시작한 때 (unscaled). 바깥 순찰 뒤 곧장 매장 순찰이 이어지면 phase 는 그대로라 따로 둔다
    int dayEmptyCleared, dayEmptyMissed;   // '이상 없음' 보고가 맞은 수 / 이상 없는 순찰을 '이상 없음'으로 마치지 못한 수
    readonly List<AnomalyData> dayReturned = new List<AnomalyData>();   // 오늘 다시 나온 이상현상
    readonly HashSet<string> patrolReturning = new HashSet<string>();   // 이번 순찰에 다시 나온 종류

    // 이번 순찰에서 아무것도 신고하지 않았다 (돌아가기가 곧 '이상 없음' 보고)
    bool NothingReported { get { return patrolFound.Count == patrolFoundAt && patrolFalse == patrolFalseAt; } }

    // StartDay 에서
    void PatrolJudgeStartDay()
    {
        dayEmptyCleared = dayEmptyMissed = 0;
        dayReturned.Clear();
        patrolReturning.Clear();
    }

    bool PlanEmpty(bool outdoor)
    {
        var p = state.PlanFor(state.day);
        return p != null && (outdoor ? p.empty_outside : p.empty_store);
    }

    // BeginPatrol 에서 (오늘 이상현상을 고른 뒤, 월드 순찰 전에): 어제 놓친 것을 오늘 순찰에 더한다
    void AddReturning(bool outdoor)
    {
        patrolReturning.Clear();
        if (state.returning == null) state.returning = new List<string>();
        var keep = new List<string>();
        foreach (var id in state.returning)
        {
            AnomalyData a;
            if (!repo.Anomalies.TryGetValue(id, out a)) continue;
            if (RunRules.IsOutside(a) != outdoor || patrolReturning.Count >= RunRules.ReturnMax || a.day > state.day) { keep.Add(id); continue; }
            if (!patrolActive.ContainsKey(a.kind)) patrolActive[a.kind] = a;   // 오늘도 나올 것이었으면 자리만 가까워진다
            patrolReturning.Add(a.kind);
            dayReturned.Add(patrolActive[a.kind]);
        }
        state.returning = keep;
    }

    // EndPatrol 에서: 이번 순찰에서 놓친 것은 내일 같은 순찰에 다시 나온다 (등 뒤의 형체·잡무 이상 변형은 아니다)
    void RememberMissed(int from)
    {
        if (state.returning == null) state.returning = new List<string>();
        for (int i = from; i < patrolMissed.Count; i++)
        {
            var a = patrolMissed[i];
            if (a == null || !repo.Anomalies.ContainsKey(a.id) || state.returning.Contains(a.id)) continue;
            state.returning.Add(a.id);
        }
    }

    // EndPatrol 에서 (놓친 것을 센 뒤): '이상 없음' 보고
    void JudgeEmpty(bool missedAny)
    {
        if (!patrolEmpty) return;
        if (NothingReported && !patrolTimeUp && !missedAny)
        {
            dayEmptyCleared++;
            state.risk = Mathf.Clamp(state.risk + RunRules.EmptyReportRisk, 0, RiskLimit);
        }
        else dayEmptyMissed++;
    }

    // 정산 순찰 칸
    void PatrolJudgeSettleLines(System.Text.StringBuilder sb)
    {
        for (int i = 0; i < dayEmptyCleared; i++) sb.AppendLine("  이상이 없던 순찰을 '이상 없음'으로 보고함  (위험도 " + RunRules.EmptyReportRisk + ")");
        for (int i = 0; i < dayEmptyMissed; i++) sb.AppendLine("  이상이 하나도 없던 순찰이었다");
        foreach (var a in dayReturned)
            sb.AppendLine("  어제 놓친 것이 더 가까이 다시 나옴: " + a.label + (patrolMissed.Contains(a) ? "  (또 놓침)" : "  (이번엔 찾음)"));
        int back = 0;
        foreach (var a in patrolMissed) if (a != null && state.returning != null && state.returning.Contains(a.id)) back++;
        if (back > 0 && repo.HasDay(state.day + 1)) sb.AppendLine("  놓친 것 " + back + "개는 내일 순찰에 더 가까이 다시 나온다");
    }
}
