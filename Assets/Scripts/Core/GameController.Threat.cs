using System.Collections.Generic;
using UnityEngine;

// 순찰 위협 (PLAN_NEXT 작은 수정 "순찰에 위협이 없다", 수칙 R10). 3D 연출은 World/StoreWorld.Stalker.cs.
//  - 제한 시간: 매장 순찰 RunRules.PatrolLimitSec, 바깥 순찰 OutsidePatrolLimitSec. 수칙 노트를 보는 동안은 멈춘다.
//    PatrolWarnSec 남으면 알리고, 다 되면 계산대로 돌아간다(못 찾은 이상현상·못 한 잡무는 평소처럼 센다).
//  - 호출벨(bell, 3일차~): 매장 순찰 중 계산대 호출벨이 울린다. BellSec 안에 계산대 앞(RunRules.CounterAnswerDist)까지 가거나
//    순찰을 마치지 않으면 위험도 +1. 계산대 앞에 가면 받은 것이고 순찰은 이어서 한다 (12-06: 전에는 순찰을 끝내야만 해서
//    남은 것이 적으면 어느 쪽이든 +1 이라 고를 것이 없었다). 워크인 차임(R13)도 같다 (GameController.Chores.cs).
//  - 등 뒤의 형체(stalker, 5일차~): 보지 않을 때만 통로를 건너 다가온다(옮길 때 발소리). 바라보면 멈춘다.
//    신고(E)하면 사라지고(찾은 이상현상), 붙잡히면 위험도 +1(놓친 것으로는 세지 않는다), 끝까지 두면 놓친 이상현상(+1).
//  - 바깥: 달려오는 사람(out_figure, RunnerFromDay~)이 덮치면 위험도 +OutsideCatchRisk (놓친 것으로는 세지 않는다). StoreWorld.OutsideFear.cs
// 하루 매장 순찰에 위협은 많아야 하나(RunRules.PatrolThreat). 엔딩 조건은 바꾸지 않는다.
public partial class GameController
{
    // 호출벨을 받았다: 가끔 무언가 있다 (RunRules.BellTrace*, StoreWorld.BellTrace.cs). 받았을 때의 문구를 돌려준다.
    string BellAnswered()
    {
        const string plain = "계산대 앞에는 아무도 없다. 호출벨만 아직 조금 떨고 있다… 하던 순찰을 마저 하자.";
        if (world == null || state.day < RunRules.BellTraceFromDay || Random.Range(0, 100) >= RunRules.BellTraceChance) return plain;
        var kinds = new List<string> { "ring", "breath" };
        if (state.day >= RunRules.BellCctvFromDay) { kinds.Add("cctv"); kinds.Add("cctv"); }
        Shuffle(kinds);
        foreach (var k in kinds)
        {
            if (!world.BellTrace(k)) continue;
            scareLastAt = patrolElapsed;   // 바로 뒤에 다른 놀람이 겹치지 않게
            bellTrace = k;
            return k == "cctv"
                ? "계산대 앞에는 아무도 없다. …계산대 안쪽 CCTV 모니터에서 지직거리는 소리가 난다."
                : "계산대 앞에는 아무도 없다. 하던 순찰을 마저 하자.";
        }
        return plain;
    }
    string bellTrace;   // 봇·로그용: 이번에 호출벨을 받았을 때 있었던 것

    string threatToday;           // 오늘 매장 순찰의 위협 ("bell" / "stalker" / "")
    float patrolElapsed;          // 이번 순찰에서 흐른 시간 (노트를 보는 동안은 멈춘다)
    bool patrolWarned, patrolTimeUp;
    bool bellRung, bellLate;
    float bellAt, bellDeadline, bellAgainAt;
    int dayBellRisk, dayStalkerRisk, dayOutsideRisk, dayBellAnswered;
    bool dayTimeUp, dayStalkerCaught;
    float stalkerAt;              // 형체가 나타나는 때 (이번 순찰 시간 기준, 0 이면 없음)
    float catchFlashAt = -10f;    // 붙잡힌 때 (화면이 잠깐 검게 번쩍인다)

    float PatrolLimit { get { return patrolOutside ? RunRules.OutsidePatrolLimitSec : RunRules.PatrolLimitSec; } }
    float PatrolLeft { get { return Mathf.Max(0f, PatrolLimit - patrolElapsed); } }

    // StartDay 에서
    void ThreatsStartDay()
    {
        threatToday = null;
        dayBellRisk = dayStalkerRisk = dayOutsideRisk = dayBellAnswered = 0;
        dayTimeUp = dayStalkerCaught = false;
        catchFlashAt = -10f;
    }

    // 오늘 매장 순찰의 위협 (회차 시드로 정한다)
    string TodayThreat()
    {
        if (threatToday != null) return threatToday;
        var kinds = new List<string>();
        var p = state.PlanFor(state.day);
        if (p != null && p.anomalies != null)
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (repo.Anomalies.TryGetValue(id, out a)) kinds.Add(a.kind);
            }
        var chores = new List<string>();
        foreach (var run in choresToday) chores.Add(run.data.id + (run.odd != null ? ":" + run.odd.id : ""));
        threatToday = RunRules.PatrolThreat(state.rackSeed, state.day, kinds, chores, p != null && p.empty_store);   // 이상 없는 순찰엔 등 뒤의 형체도 없다
        return threatToday;
    }

    // BeginPatrol 에서
    void ThreatsBeginPatrol()
    {
        patrolElapsed = 0f;
        patrolWarned = patrolTimeUp = false;
        bellRung = bellLate = false;
        bellAt = bellDeadline = bellAgainAt = 0f;
        stalkerAt = 0f;
        if (patrolOutside) return;
        string t = TodayThreat();
        if (t == "bell") bellAt = Random.Range(25f, 55f);
        else if (t == RunRules.StalkerKind) stalkerAt = Random.Range(18f, 40f);
    }

    // 봇·검사용: 이번 순찰에 위협 하나를 곧바로 건다
    void ForceThreat(string kind, float after)
    {
        if (kind == "bell") { bellRung = bellLate = false; bellAt = patrolElapsed + after; }
        else if (kind == RunRules.StalkerKind) stalkerAt = patrolElapsed + Mathf.Max(0.01f, after);
    }

    // Update 의 순찰 단계에서
    void UpdateThreats()
    {
        if (phase != Phase.Patrol || world == null) return;
        if (!notesOpen) patrolElapsed += Time.deltaTime;

        // 등 뒤의 형체: 나타나기, 붙잡기
        if (stalkerAt > 0f && patrolElapsed >= stalkerAt)
        {
            stalkerAt = 0f;
            if (!patrolActive.ContainsKey(RunRules.StalkerKind) && world.BeginStalker(state.day))
                patrolActive[RunRules.StalkerKind] = new AnomalyData
                {
                    id = "threat_stalker", kind = RunRules.StalkerKind, day = state.day,
                    label = "등 뒤의 형체", text = "등을 돌릴 때마다 새카만 사람이 조금씩 다가오고 있었습니다."
                };
        }
        if (world.TakeStalkerCatch())
        {
            patrolActive.Remove(RunRules.StalkerKind);   // 붙잡혔으면 놓친 것으로 또 세지는 않는다
            dayStalkerCaught = true;
            dayStalkerRisk += RunRules.StalkerRisk;
            state.risk = Mathf.Clamp(state.risk + RunRules.StalkerRisk, 0, RiskLimit);
            catchFlashAt = Time.unscaledTime;
            patrolMessage = "차가운 손이 어깨에 얹혔다. 돌아보니 아무도 없다. 어깨가 젖어 있다. (위험도 +" + RunRules.StalkerRisk + ")";
        }

        // 바깥: 달려온 것에 덮쳤다
        string caughtBy;
        if (world.TakeOutsideCatch(out caughtBy))
        {
            patrolActive.Remove(caughtBy);   // 덮쳤으면 놓친 것으로 또 세지는 않는다
            dayOutsideRisk += RunRules.OutsideCatchRisk;
            state.risk = Mathf.Clamp(state.risk + RunRules.OutsideCatchRisk, 0, RiskLimit);
            catchFlashAt = Time.unscaledTime;
            patrolMessage = "어둠 속에서 달려든 것이 나를 덮쳤다. 정신을 차리니 아무도 없다. 손전등이 바닥을 비추고 있다. (위험도 +" + RunRules.OutsideCatchRisk + ")";
        }

        // 계산대 호출벨
        if (bellAt > 0f && !bellRung && patrolElapsed >= bellAt)
        {
            bellRung = true;
            bellDeadline = patrolElapsed + RunRules.BellSec;
            bellAgainAt = patrolElapsed + 8f;
            world.CounterBell(1);
            patrolMessage = "…계산대 쪽에서 호출벨이 울렸다. 누가 계산대 앞에서 기다린다. (" + (int)RunRules.BellSec + "초 안에 계산대 앞으로)";
        }
        if (bellRung && !bellLate && patrolElapsed >= bellDeadline - RunRules.BellSec + 1.5f && world.NearCounterDesk)   // 계산대까지 왔으면 받은 것이다. 순찰은 이어서 한다 (울린 바로 그 순간은 빼고)
        {
            bellLate = true;
            dayBellAnswered++;
            patrolMessage = BellAnswered();
        }
        if (bellRung && !bellLate)
        {
            if (patrolElapsed >= bellAgainAt)
            {
                bellAgainAt = patrolElapsed + 6f;
                world.CounterBell(patrolElapsed >= bellDeadline - 7f ? 3 : 2);   // 갈수록 다급하게
            }
            if (patrolElapsed >= bellDeadline)
            {
                bellLate = true;
                dayBellRisk += RunRules.BellRisk;
                state.risk = Mathf.Clamp(state.risk + RunRules.BellRisk, 0, RiskLimit);
                patrolMessage = "벨 소리가 뚝 그쳤다. 계산대를 너무 오래 비웠다. (위험도 +" + RunRules.BellRisk + ")";
            }
        }

        // 제한 시간
        if (!patrolWarned && PatrolLeft <= RunRules.PatrolWarnSec)
        {
            patrolWarned = true;
            if (!bellRung || bellLate)
                patrolMessage = "곧 다음 손님이 올 시간이다. " + (int)RunRules.PatrolWarnSec + "초 안에 " + (patrolOutside ? "매장으로" : "계산대로") + " 돌아가야 한다.";
        }
        if (PatrolLeft <= 0f && !patrolTimeUp)
        {
            patrolTimeUp = dayTimeUp = true;
            EndPatrol();
        }
    }

    // EndPatrol 에서 (월드의 순찰이 끝나기 전에)
    void ThreatsEndPatrol()
    {
        if (bellRung && !bellLate) bellLate = true;   // 제때 돌아왔다
        bellAt = 0f;
        stalkerAt = 0f;
        if (world != null) world.EndStalker();
    }

    // 정산 순찰 칸
    void ThreatSettleLines(System.Text.StringBuilder sb)
    {
        if (dayTimeUp) sb.AppendLine("  시간이 다 돼 순찰을 마치지 못하고 돌아옴");
        if (dayBellRisk > 0) sb.AppendLine("  계산대 호출벨을 듣고도 늦게 돌아옴  (위험도 +" + dayBellRisk + ")");
        if (dayBellAnswered > 0) sb.AppendLine("  호출벨을 듣고 계산대로 감 (아무도 없었다)");
        if (dayStalkerRisk > 0) sb.AppendLine("  등 뒤에서 다가온 것에 붙잡힘  (위험도 +" + dayStalkerRisk + ")");
        if (dayOutsideRisk > 0) sb.AppendLine("  바깥에서 달려든 것에 덮침  (위험도 +" + dayOutsideRisk + ")");
    }

    // 순찰 화면: 패널 머리의 남은 시간, 붙잡힌 순간의 검은 번쩍임
    void DrawPatrolTimer(Rect panel)
    {
        float left = PatrolLeft;
        bool warn = left <= RunRules.PatrolWarnSec;
        int s = Mathf.CeilToInt(left);
        string txt = "남은 시간  " + (s / 60) + ":" + (s % 60).ToString("00");
        var st = Ui.St(14, true, TextAnchor.UpperRight, false, false);
        var col = warn ? Ui.A(Ui.Danger, 0.65f + 0.35f * Ui.Pulse(5f)) : Ui.Dim;
        Ui.Label(new Rect(panel.xMax - 222, panel.y + 15, 200, 18), txt, st, col);
    }

    // 문구 패널이 없을 때: 오른쪽 아래 작은 남은 시간
    void DrawPatrolClock(float W, float bottom, float alpha)
    {
        int s = Mathf.CeilToInt(PatrolLeft);
        var st = Ui.St(15, true, TextAnchor.LowerRight, false, false);
        Ui.LabelShadow(new Rect(W - 40 - 200, bottom - 26, 200, 22), (s / 60) + ":" + (s % 60).ToString("00"), st, Ui.A(Ui.Dim, 0.75f * alpha));
    }

    void DrawCatchFlash(float W, float H)
    {
        float t = Time.unscaledTime - catchFlashAt;
        if (t < 0f || t > 1.4f) return;
        float a = t < 0.12f ? 1f : Mathf.Clamp01(1f - (t - 0.12f) / 1.28f);
        Ui.Box(new Rect(0, 0, W, H), new Color(0.02f, 0f, 0f, a * 0.96f));
    }
}
