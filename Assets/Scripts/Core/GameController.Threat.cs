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
//  - 붙잡히면 (PLAN_STEAM 1-1·1-2, 12-07) 그것이 얼굴을 화면 가까이 들이대고(StoreWorld.CatchSceneSec, World/StoreWorld.Catch.cs)
//    화면이 검게 꺼진다. 그 순찰은 거기서 끝나고 계산대 안에서 정신을 차린다 ("시계가 20분 지나 있다").
//    새 셈은 없다: 남은 이상현상은 놓친 것(+1씩, 다음 날 더 가까이), 못 한 잡무는 급여 −, 붙잡힌 것 +1 그대로.
//    잡무를 하는 동안은 다가오기만 하고 붙잡지 않는다 (StoreWorld.Stalker.cs).
// 하루 매장 순찰에 위협은 많아야 하나(RunRules.PatrolThreat). 엔딩 조건은 바꾸지 않는다.
public partial class GameController
{
    // 호출벨을 받았다: 가끔 무언가 있다 (RunRules.BellTrace*, StoreWorld.BellTrace.cs). 받았을 때의 문구를 돌려준다.
    string BellAnswered()
    {
        string plain = Lang.T("계산대 앞에는 아무도 없다. 호출벨만 아직 조금 떨고 있다… 하던 순찰을 마저 하자.");
        if (world == null || state.day < RunRules.BellTraceFromDay || Random.Range(0, 100) >= RunRules.BellTraceChance) return plain;
        var kinds = new List<string> { "ring", "breath" };
        if (state.day >= RunRules.BellCctvFromDay && setPiece != "cctv_me") { kinds.Add("cctv"); kinds.Add("cctv"); }   // CCTV 화면은 연출 cctv_me 가 쓴다
        Shuffle(kinds);
        foreach (var k in kinds)
        {
            if (!world.BellTrace(k)) continue;
            scareLastAt = patrolElapsed;   // 바로 뒤에 다른 놀람이 겹치지 않게
            bellTrace = k;
            return k == "cctv"
                ? Lang.T("계산대 앞에는 아무도 없다. …계산대 안쪽 CCTV 모니터에서 지직거리는 소리가 난다.")
                : Lang.T("계산대 앞에는 아무도 없다. 하던 순찰을 마저 하자.");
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

    // 붙잡혔다 → 얼굴 → 암전 → 계산대 (PLAN_STEAM 1-1)
    string caughtBy;              // 이번 순찰에서 붙잡은 것 (StalkerKind / 바깥 이상현상 종류). 없으면 null
    float caughtAt = -100f;       // 붙잡힌 때 (GameTime.Now)
    bool caughtOutside;           // 바깥에서 붙잡혔다 (깨어났을 때의 글)
    float wakeAt = -100f;         // 계산대 안에서 정신을 차린 때 (GameTime.Now, 그 전 검은 화면부터 센다)
    const float CatchBlackSec = 0.8f;   // 얼굴이 사라지고 검은 화면에서 순찰을 끝내기까지
    const float WakeBlackSec = 1.6f, WakeFadeSec = 2.4f, WakeHoldSec = 2.5f;
    bool wakeHold;          // UpdateCaught 가 부른 EndPatrol 이다
    float wakeTextEnd;      // 정신을 차리는 글이 다 사라지는 때 (wakeAt 부터 초). 넘기면 앞당겨진다
    public const int CaughtMinutes = 20;   // 깨어나 보니 지나 있는 시간
    bool Caught { get { return caughtBy != null && phase == Phase.Patrol; } }

    float PatrolLimit { get { return patrolOutside ? RunRules.OutsidePatrolLimitSec : RunRules.PatrolLimitSec; } }
    float PatrolLeft { get { return Mathf.Max(0f, PatrolLimit - patrolElapsed); } }

    // StartDay 에서
    void ThreatsStartDay()
    {
        threatToday = null;
        dayBellRisk = dayStalkerRisk = dayOutsideRisk = dayBellAnswered = 0;
        dayTimeUp = dayStalkerCaught = false;
        caughtBy = null;
        caughtAt = wakeAt = -100f;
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
        caughtBy = null;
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
        if (caughtBy != null) { UpdateCaught(); return; }   // 붙잡혔다: 얼굴 → 암전 → 계산대 (시간도 벨도 멈춘다)
        if (!notesOpen) patrolElapsed += Time.deltaTime;

        // 등 뒤의 형체: 나타나기, 붙잡기
        if (stalkerAt > 0f && patrolElapsed >= stalkerAt)
        {
            stalkerAt = 0f;
            if (!patrolActive.ContainsKey(RunRules.StalkerKind) && world.BeginStalker(state.day))
                patrolActive[RunRules.StalkerKind] = new AnomalyData
                {
                    id = "threat_stalker", kind = RunRules.StalkerKind, day = state.day,
                    label = Lang.T("등 뒤의 형체"), text = Lang.T("등을 돌릴 때마다 새카만 사람이 조금씩 다가오고 있었습니다.")
                };
        }
        if (world.TakeStalkerCatch())
        {
            dayStalkerCaught = true;
            dayStalkerRisk += RunRules.StalkerRisk;
            BeginCaught(RunRules.StalkerKind, RunRules.StalkerRisk);
            return;
        }

        // 바깥: 달려온 것에 덮쳤다
        string by;
        if (world.TakeOutsideCatch(out by))
        {
            dayOutsideRisk += RunRules.OutsideCatchRisk;
            BeginCaught(by, RunRules.OutsideCatchRisk);
            return;
        }

        // 계산대 호출벨
        if (bellAt > 0f && !bellRung && patrolElapsed >= bellAt)
        {
            bellRung = true;
            bellDeadline = patrolElapsed + RunRules.BellSec;
            bellAgainAt = patrolElapsed + 8f;
            world.CounterBell(1);
            patrolMessage = Lang.F("…계산대 쪽에서 호출벨이 울렸다. 누가 계산대 앞에서 기다린다. ({0}초 안에 계산대 앞으로)", (int)RunRules.BellSec);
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
                patrolMessage = Lang.F("벨 소리가 뚝 그쳤다. 계산대를 너무 오래 비웠다. (위험도 +{0})", RunRules.BellRisk);
            }
        }

        // 제한 시간
        if (!patrolWarned && PatrolLeft <= RunRules.PatrolWarnSec)
        {
            patrolWarned = true;
            if (!bellRung || bellLate)
                patrolMessage = Lang.F("곧 다음 손님이 올 시간이다. {0}초 안에 {1} 돌아가야 한다.", (int)RunRules.PatrolWarnSec, (patrolOutside ? Lang.T("매장으로") : Lang.T("계산대로")));
        }
        if (PatrolLeft <= 0f && !patrolTimeUp)
        {
            patrolTimeUp = dayTimeUp = true;
            EndPatrol();
        }
    }

    // 붙잡혔다: 위험도는 지금 더하고(놓친 것으로는 세지 않는다), 월드가 얼굴을 들이대는 동안 기다렸다가 검은 화면에서 순찰을 끝낸다
    void BeginCaught(string kind, int risk)
    {
        patrolActive.Remove(kind);
        state.risk = Mathf.Clamp(state.risk + risk, 0, RiskLimit);
        caughtBy = kind;
        caughtAt = GameTime.Now;
        caughtOutside = patrolOutside;
        notesOpen = phoneOpen = eatOpen = false;
        patrolMessage = null;
        Debug.Log("[caught] D" + state.day + " " + kind + " t=" + patrolElapsed.ToString("F0") + " risk=" + state.risk);
    }

    void UpdateCaught()
    {
        if (GameTime.Now - caughtAt < StoreWorld.CatchSceneSec + CatchBlackSec) return;
        // 검은 화면 속에서: 순찰이 여기서 끝난다 (남은 이상현상·못 한 잡무는 평소처럼 센다)
        wakeAt = GameTime.Now;
        wakeTextEnd = WakeBlackSec + WakeFadeSec + WakeHoldSec + 0.6f;
        wakeHold = true;
        EndPatrol();   // 위험도 10 이면 여기서 배드 엔딩, 아니면 HoldForWake 가 Phase.Wake 로
        wakeHold = false;
    }

    // EndPatrol 끝에서: 붙잡혀 끝난 순찰이면 다음 슬롯(손님·다른 순찰·정산)으로 바로 가지 않고 계산대에서 정신을 차린다.
    // 다음 슬롯이 바깥 순찰이거나 정산이어도 "계산대 안이다"가 맞게. 시계는 순찰 시각 + CaughtMinutes (슬롯 사이는 25분 넘게 떨어져 있다)
    bool HoldForWake()
    {
        if (!wakeHold) return false;
        phase = Phase.Wake;
        currentTime = ClockAfter(currentTime, CaughtMinutes);
        if (world != null) world.SetClock(currentTime);
        return true;
    }

    // 검은 화면이 걷히고 글을 읽을 만큼 두었다가 (그 뒤엔 아무 키·클릭으로 넘긴다) 다음 슬롯으로
    void UpdateWake()
    {
        float w = GameTime.Now - wakeAt;
        bool cleared = w > WakeBlackSec + WakeFadeSec;
        if (w > WakeBlackSec + WakeFadeSec + WakeHoldSec || (cleared && Input.anyKeyDown))
        {
            wakeTextEnd = Mathf.Min(wakeTextEnd, w + 0.6f);   // 글은 다음 손님 위에 남지 않게 곧 사라진다
            AdvanceSlot();
        }
    }

    static string ClockAfter(string time, int minutes)
    {
        var p = (time ?? "").Split(':');
        int h, m;
        if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return time;
        int t = ((h * 60 + m + minutes) % (24 * 60) + 24 * 60) % (24 * 60);
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }

    // 깨어나는 화면: 검게 있다가 걷히며 계산대가 보인다. OnGUI 맨 끝에서 (단계와 상관없이)
    void DrawCaught(float W, float H)
    {
        float now = GameTime.Now;
        float a = 0f;
        if (Caught)
        {
            float t = now - caughtAt;
            if (t >= StoreWorld.CatchSceneSec) a = 1f;   // 얼굴이 사라지는 순간 뚝 끊긴다
            else if (t < 0.09f) a = 0.85f;              // 붙잡힌 순간 한 번 꺼졌다 켜진다
        }
        float w = now - wakeAt;
        if (phase == Phase.BadEnding || w < 0f || w > Mathf.Max(wakeTextEnd, WakeBlackSec + WakeFadeSec)) { if (a > 0f) Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, a)); return; }
        if (w < WakeBlackSec) a = 1f;
        else a = Mathf.Max(a, 1f - Mathf.SmoothStep(0f, 1f, (w - WakeBlackSec) / WakeFadeSec));
        if (a > 0f) Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, a));
        // 글: 검은 화면 가운데에서 걷히는 동안까지 보이다가 사라진다
        float ta = Mathf.Clamp01((w - 0.5f) / 0.6f) * Mathf.Clamp01((wakeTextEnd - w) / 0.6f);
        if (ta <= 0f) return;
        string text = caughtOutside
            ? Lang.F("정신을 차리니 계산대 안이다. 어떻게 들어왔는지 모르겠다.\n시계가 {0}분 지나 있다.", CaughtMinutes)
            : Lang.F("정신을 차리니 계산대 안이다.\n시계가 {0}분 지나 있다.", CaughtMinutes);
        var st = Ui.St(22, false, TextAnchor.MiddleCenter, true);
        var r = new Rect(W / 2 - 420, H * 0.36f, 840, 90);
        var keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, ta);
        Ui.LabelShadow(r, Ui.Typed(text, w - 0.5f), st, Ui.Text);
        GUI.color = keep;
    }

    // 붙잡혀 계산대로 돌아온 화면이 아직 검다 (그동안은 계산대 일을 받지 않는다)
    bool WakeDark { get { return GameTime.Now - wakeAt < WakeBlackSec + WakeFadeSec * 0.5f; } }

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
        if (dayTimeUp) sb.AppendLine(Lang.T("  시간이 다 돼 순찰을 마치지 못하고 돌아옴"));
        if (dayBellRisk > 0) sb.AppendLine(Lang.F("  계산대 호출벨을 듣고도 늦게 돌아옴  (위험도 +{0})", dayBellRisk));
        if (dayBellAnswered > 0) sb.AppendLine(Lang.T("  호출벨을 듣고 계산대로 감 (아무도 없었다)"));
        if (dayStalkerRisk > 0) sb.AppendLine(Lang.F("  등 뒤에서 다가온 것에 붙잡힘. 정신을 차리니 계산대 안, 순찰은 거기서 끝남  (위험도 +{0})", dayStalkerRisk));
        if (dayOutsideRisk > 0) sb.AppendLine(Lang.F("  바깥에서 달려든 것에 덮침. 정신을 차리니 계산대 안, 순찰은 거기서 끝남  (위험도 +{0})", dayOutsideRisk));
    }

    // 순찰 화면: 패널 머리의 남은 시간, 붙잡힌 순간의 검은 번쩍임
    void DrawPatrolTimer(Rect panel)
    {
        float left = PatrolLeft;
        bool warn = left <= RunRules.PatrolWarnSec;
        int s = Mathf.CeilToInt(left);
        string txt = Lang.F("남은 시간  {0}:{1}", (s / 60), (s % 60).ToString("00"));
        var st = Ui.St(14, true, TextAnchor.UpperRight, false, false);
        var col = warn ? Ui.A(Ui.Danger, 0.65f + 0.35f * Ui.Pulse(5f)) : Ui.Dim;
        Ui.Label(new Rect(panel.xMax - 222, panel.y + 15, 200, 18), txt, st, col);
        // 남은 신고 (한 순찰에 RunRules.PatrolReportMax 번, GameController.PatrolJudge.cs): 남은 시간 왼쪽
        float tw = Ui.Width(txt, st);
        Ui.Label(new Rect(panel.xMax - 22 - tw - 18 - 200, panel.y + 15, 200, 18), ReportsLeftText, st, ReportsLeftColor);
    }

    string ReportsLeftText { get { return Lang.F("남은 신고  {0}", PatrolReportsLeft); } }
    Color ReportsLeftColor { get { return PatrolReportsLeft == 0 ? Ui.A(Ui.Danger, 0.85f) : Ui.Dim; } }

    // 문구 패널이 없을 때: 오른쪽 아래 작은 남은 시간
    void DrawPatrolClock(float W, float bottom, float alpha)
    {
        int s = Mathf.CeilToInt(PatrolLeft);
        var st = Ui.St(15, true, TextAnchor.LowerRight, false, false);
        Ui.LabelShadow(new Rect(W - 40 - 200, bottom - 26, 200, 22), (s / 60) + ":" + (s % 60).ToString("00"), st, Ui.A(Ui.Dim, 0.75f * alpha));
        Ui.LabelShadow(new Rect(W - 40 - 200, bottom - 46, 200, 18), ReportsLeftText, Ui.St(13, true, TextAnchor.LowerRight, false, false), Ui.A(ReportsLeftColor, 0.75f * alpha));
    }
}
