using UnityEngine;

// 시재 점검·교대 (PLAN_NEXT 4단계 잡무, 수칙 R15, Data/chores/handover.json). 출근(브리핑) 화면에서
// 금고 지폐를 권종마다 세어 인수인계 메모와 맞추고 서명해야 근무를 시작할 수 있다.
//  - 맞으면 "시재 맞음 · 서명". 모자란데 맞다고 서명하면 모자란 만큼 내 급여에서 채운다.
//  - 모자라면 "차액 있음 · 메모에 적기". 맞는데 차액을 적으면 점장이 다시 세느라 급여 −.
//  - 금고에 옛날 돈이 섞여 있으면(옛날 돈은 시재가 아니다) 눌러서 빼 둔다. 그대로 두고 서명하면 위험도 +.
// 1~3일차는 전 타임 알바(하은)가 직접 건네고, 4일차부터는 메모만 있다. 메모 글씨가 바뀐다(hand).
// 손님 수·엔딩 집계에는 넣지 않는다 (급여·위험도만).
public partial class GameController
{
    class HandoverBill { public int tray; public bool old, aside; }

    HandoverDay handoverToday;
    bool handoverDone;
    readonly bool[] trayCounted = new bool[4];
    readonly System.Collections.Generic.List<HandoverBill>[] trayBills = new System.Collections.Generic.List<HandoverBill>[4];
    string handoverResult;
    int dayHandoverPay, dayHandoverRisk;
    float handoverAt;

    bool HandoverPending { get { return handoverToday != null && !handoverDone; } }

    // StartDay 에서
    void HandoverStartDay()
    {
        handoverToday = null;
        handoverDone = true;
        handoverResult = null;
        dayHandoverPay = dayHandoverRisk = 0;
        handoverAt = GameTime.Now;
        for (int t = 0; t < 4; t++) { trayCounted[t] = false; trayBills[t] = new System.Collections.Generic.List<HandoverBill>(); }
        if (repo.Handover == null || repo.Handover.days == null) return;
        foreach (var d in repo.Handover.days)
            if (d != null && d.day == state.day) { handoverToday = d; break; }
        if (handoverToday == null || handoverToday.cash == null || handoverToday.cash.Length != 4) { handoverToday = null; return; }
        handoverDone = false;

        for (int t = 0; t < 4; t++)
            for (int k = 0; k < Mathf.Max(0, handoverToday.cash[t]); k++) trayBills[t].Add(new HandoverBill { tray = t });
        // 옛날 돈 한 장: 그 권종 칸 어딘가에 끼어 있다 (회차·날마다 자리가 다르다)
        int ot = System.Array.IndexOf(RunRules.HandoverDenoms, handoverToday.old);
        if (ot >= 0)
        {
            var rng = new System.Random(state.rackSeed ^ (state.day * 7919));
            int n = trayBills[ot].Count;
            trayBills[ot].Insert(n < 2 ? n : rng.Next(1, n), new HandoverBill { tray = ot, old = true });
        }
    }

    bool TraysCounted { get { for (int t = 0; t < 4; t++) if (!trayCounted[t]) return false; return true; } }

    // 금고에 든 돈 (빼 둔 것 제외, 옛날 돈도 액면대로 센다)
    int TrayValue(int t)
    {
        int v = 0;
        foreach (var b in trayBills[t]) if (!b.aside) v += RunRules.HandoverDenoms[t];
        return v;
    }
    int TrayCount(int t) { int n = 0; foreach (var b in trayBills[t]) if (!b.aside) n++; return n; }
    int DrawerShown { get { int v = 0; for (int t = 0; t < 4; t++) v += TrayValue(t); return v; } }

    // 진짜 시재 (옛날 돈 제외). 빼 둔 진짜 지폐는 서명할 때 도로 넣는다.
    int DrawerReal { get { int v = 0; for (int t = 0; t < 4; t++) v += handoverToday.cash[t] * RunRules.HandoverDenoms[t]; return v; } }
    bool OldLeft { get { for (int t = 0; t < 4; t++) foreach (var b in trayBills[t]) if (b.old && !b.aside) return true; return false; } }

    void CountTray(int t)
    {
        if (!HandoverPending || t < 0 || t > 3 || trayCounted[t]) return;
        trayCounted[t] = true;
        Ui.PaperSound();
    }

    void ToggleBill(HandoverBill b)
    {
        if (!HandoverPending || b == null || !trayCounted[b.tray]) return;
        b.aside = !b.aside;
        Ui.PaperSound();
    }

    // matched: "시재 맞음 · 서명" / false: "차액 있음 · 메모에 적기"
    void SignHandover(bool matched)
    {
        if (!HandoverPending || !TraysCounted) return;
        var d = handoverToday;
        int real = DrawerReal;
        int shortBy = Mathf.Max(0, d.memo_total - real);
        bool oldLeft = OldLeft;
        handoverDone = true;
        handoverAt = GameTime.Now;
        Ui.Click();
        if (matched)
        {
            if (shortBy > 0)
            {
                dayHandoverPay -= shortBy;
                handoverResult = Lang.F("시재 맞음에 서명했다. 모자란 {0}은 내 급여에서 채운다.", Won(shortBy));
            }
            else handoverResult = Lang.T("시재 맞음에 서명했다.");
        }
        else
        {
            if (shortBy > 0) handoverResult = Lang.F("메모에 차액 {0}을 적고 서명하지 않았다.", Won(shortBy));
            else
            {
                dayHandoverPay += RunRules.HandoverFalseNotePay;
                handoverResult = Lang.T("메모에 차액을 적었다. (시재는 맞았다. 점장이 다시 세게 된다)");
            }
        }
        if (oldLeft)
        {
            dayHandoverRisk += RunRules.HandoverOldRisk;
            state.risk = Mathf.Clamp(state.risk + RunRules.HandoverOldRisk, 0, RiskLimit);
        }
        dayPay += dayHandoverPay;
        // 빼 둔 진짜 지폐는 도로 넣고, 옛날 돈은 금고 밖에 둔다
        for (int t = 0; t < 4; t++)
            for (int k = trayBills[t].Count - 1; k >= 0; k--)
                if (trayBills[t][k].aside && !trayBills[t][k].old) trayBills[t][k].aside = false;
    }

    // 정산 영수증 줄
    void HandoverSettle(System.Text.StringBuilder sb)
    {
        if (dayHandoverPay != 0) sb.AppendLine(Lang.F("시재 차액·메모 실수  {0}", Won(dayHandoverPay, true)));
    }
    void HandoverSettleRisk(System.Text.StringBuilder sb)
    {
        if (dayHandoverRisk > 0) sb.AppendLine(Lang.T("<b>교대</b>")).AppendLine(Lang.F("  금고에 옛날 돈을 그대로 두고 서명함  (위험도 +{0})", dayHandoverRisk)).AppendLine();
    }
}
