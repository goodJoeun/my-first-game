using System.Collections.Generic;
using UnityEngine;

// 순찰 판단 (12-06 평가, Docs/RULES.md 10-1절). 엔딩 조건은 바꾸지 않는다 (위험도에 작게 더하고 뺄 뿐).
//  - 이상 없는 순찰: 회차 배치(DayPlan.empty_store / empty_outside)가 정한 순찰엔 이상현상이 하나도 없다.
//    아무것도 신고하지 않고 시간 안에 돌아오면 '이상 없음' 보고다. 정말 없었으면 위험도 RunRules.EmptyReportRisk.
//    (있었는데 '이상 없음'으로 돌아오면 놓친 것을 평소처럼 센다.)
//  - 다시 나오는 이상현상: 놓친 이상현상은 다음 날 같은 순찰에, 순찰을 시작하는 곳 가까이 다시 나온다 (GameState.returning).
//    자리는 StoreWorld.PickSpot 이 고른다. 그날 그 순찰이 이상 없는 순찰이면 그다음 날로 미룬다 (이상 없는 밤이 먼저다).
//  - 계산대 호출(호출벨 GameController.Threat.cs, 워크인 차임 GameController.Chores.cs)은 계산대까지 걸어가면 받은 것이다.
//  - 기록만 되는 신고 (RunRules.BlindReports, 4일차~): 맞든 틀리든 "기록했다"로 같게 답하고 이상현상은 그대로 남는다.
//    하나하나가 맞았는지는 정산에서 보여 준다.
//  - 신고는 한 순찰에 RunRules.PatrolReportMax 번까지 (12-09, 급여를 빼며 오인 신고의 대가를 이것으로 바꿨다).
//    맞든 틀리든 센다. 정말 있는 맞서는 것(VanishOnReport)을 신고한 것과 "이미 기록했다"는 세지 않는다.
public partial class GameController
{
    bool patrolEmpty;                  // 이번 순찰엔 처음부터 이상현상이 하나도 없었다
    int patrolFoundAt, patrolFalseAt;  // 이번 순찰을 시작할 때의 하루 누적 (이번 순찰에서 신고한 수를 셀 때)
    float patrolStartedAt = -99f;      // 이번 순찰을 시작한 때 (unscaled). 바깥 순찰 뒤 곧장 매장 순찰이 이어지면 phase 는 그대로라 따로 둔다
    int dayEmptyCleared, dayEmptyMissed;   // '이상 없음' 보고가 맞은 수 / 이상 없는 순찰을 '이상 없음'으로 마치지 못한 수
    readonly List<AnomalyData> dayReturned = new List<AnomalyData>();   // 오늘 다시 나온 이상현상
    readonly HashSet<string> patrolReturning = new HashSet<string>();   // 이번 순찰에 다시 나온 종류
    bool patrolBlind;                  // 이번 순찰은 신고가 기록만 된다
    readonly HashSet<string> patrolLogged = new HashSet<string>();   // 이번 순찰에 기록한 곳 (StoreWorld.Report 의 spot)
    readonly List<string> dayReportLog = new List<string>();         // 오늘 기록만 된 신고와 그 결과 (정산)

    // 이번 순찰에서 아무것도 신고하지 않았다 (돌아가기가 곧 '이상 없음' 보고)
    bool NothingReported { get { return patrolFound.Count == patrolFoundAt && patrolFalse == patrolFalseAt; } }

    // 이번 순찰에서 쓴 신고 수 (맞서는 것을 신고한 것은 빼고)
    int PatrolReportsUsed
    {
        get
        {
            int n = patrolFalse - patrolFalseAt;
            for (int i = patrolFoundAt; i < patrolFound.Count; i++)
                if (patrolFound[i] == null || !RunRules.VanishOnReport(patrolFound[i].kind)) n++;
            return n;
        }
    }
    int PatrolReportsLeft { get { return Mathf.Max(0, RunRules.PatrolReportMax - PatrolReportsUsed); } }

    // ReportAnomaly 에서: 신고를 다 썼으면 true. 정말 있는 맞서는 것과 이미 기록한 곳은 그래도 받는다
    bool ReportsFull(string kind, string spot)
    {
        if (PatrolReportsLeft > 0) return false;
        if (kind != "" && RunRules.VanishOnReport(kind) && patrolActive.ContainsKey(kind)) return false;
        if (patrolBlind && spot != null && patrolLogged.Contains(spot)) return false;
        return true;
    }

    // StartDay 에서
    void PatrolJudgeStartDay()
    {
        dayEmptyCleared = dayEmptyMissed = 0;
        dayReturned.Clear();
        patrolReturning.Clear();
        dayReportLog.Clear();
        patrolLogged.Clear();
        patrolBlind = false;
    }

    // ---------------------------------------------------------------- 기록만 되는 신고

    // BeginPatrol 에서 (잡무가 시작 문구를 정한 뒤)
    void BlindBeginPatrol()
    {
        patrolBlind = RunRules.BlindReports(state.day);
        patrolLogged.Clear();
        if (!patrolBlind) return;
        patrolMessage += state.day == RunRules.BlindReportFromDay
            ? Lang.T(" 오늘부터 신고는 기록만 남고, 결과는 아침에 안다.")
            : Lang.T(" 신고는 기록만 남는다.");
    }

    // ReportAnomaly 에서. 처리했으면 true (맞서는 것을 맞게 신고했으면 false: 평소처럼 사라지고 바로 안다)
    bool BlindReport(string kind, string what, string spot)
    {
        string place = string.IsNullOrEmpty(what) ? Lang.T("그쪽") : what;
        if (spot != null && patrolLogged.Contains(spot)) { patrolMessage = Lang.F("{0}: 이미 기록했다.", place); return true; }
        AnomalyData a = null;
        bool right = kind != "" && patrolActive.TryGetValue(kind, out a);
        if (right && RunRules.VanishOnReport(kind)) return false;
        if (spot != null) patrolLogged.Add(spot);
        if (right)
        {
            patrolActive.Remove(kind);
            patrolFound.Add(a);
            dayReportLog.Add(Lang.F("  기록: {0}  — 맞음: {1}", place, a.label));
        }
        else
        {
            patrolFalse++;
            dayReportLog.Add(Lang.F("  기록: {0}  — 아무 이상 없었다", place));
        }
        patrolMessage = Lang.F("기록했다: {0}.", place);
        return true;
    }

    // EndPatrol 에서
    void BlindEndPatrol()
    {
        patrolBlind = false;
        patrolLogged.Clear();
    }

    // 정산 순찰 칸 (요약 줄 바로 밑)
    void BlindSettleLines(System.Text.StringBuilder sb)
    {
        if (dayReportLog.Count == 0) return;
        sb.AppendLine(Lang.F("  아침에 확인한 기록 {0}건", dayReportLog.Count));
        foreach (var line in dayReportLog) sb.AppendLine(line);
    }

    bool PlanEmpty(bool outdoor)
    {
        var p = state.PlanFor(state.day);
        return p != null && (outdoor ? p.empty_outside : p.empty_store);
    }

    // BeginPatrol 에서 (오늘 이상현상을 고른 뒤, 월드 순찰 전에): 전에 놓친 것을 오늘 순찰에 더한다
    void AddReturning(bool outdoor)
    {
        patrolReturning.Clear();
        if (state.returning == null) state.returning = new List<string>();
        if (PlanEmpty(outdoor)) return;   // 이상 없는 순찰이 먼저다: 자주 놓치는 사람일수록 '아무것도 없는 밤'을 겪어 봐야 한다. 다시 나올 것은 다음 날로 미룬다 (12-06)
        var keep = new List<string>();
        foreach (var id in state.returning)
        {
            AnomalyData a;
            if (!repo.Anomalies.TryGetValue(id, out a)) continue;
            if (RunRules.IsOutside(a) != outdoor || patrolReturning.Count >= RunRules.ReturnMax || a.day > state.day) { keep.Add(id); continue; }
            if (a.kind == "storage_door_open" && choresToday.Exists(r => r.data.id == "backroom")) { keep.Add(id); continue; }   // 창고 정리 날은 문을 연다: 다음 날로 (12-10)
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
        for (int i = 0; i < dayEmptyCleared; i++) sb.AppendLine(Lang.F("  이상이 없던 순찰을 '이상 없음'으로 보고함  (위험도 {0})", RunRules.EmptyReportRisk));
        for (int i = 0; i < dayEmptyMissed; i++) sb.AppendLine(Lang.T("  이상이 하나도 없던 순찰이었다"));
        foreach (var a in dayReturned)
            sb.AppendLine(Lang.F("  전에 놓친 것이 더 가까이 다시 나옴: {0}{1}", a.label, (patrolMissed.Contains(a) ? Lang.T("  (또 놓침)") : Lang.T("  (이번엔 찾음)"))));
        int back = 0;
        foreach (var a in patrolMissed) if (a != null && state.returning != null && state.returning.Contains(a.id)) back++;
        if (back > 0 && repo.HasDay(state.day + 1)) sb.AppendLine(Lang.F("  놓친 것 {0}개는 다음에 그곳을 돌 때 더 가까이 다시 나온다", back));
    }
}
