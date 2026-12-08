using System.Collections.Generic;
using UnityEngine;

// 시재 점검·교대 (그리기). 규칙은 Core/GameController.Handover.cs.
// 출근(브리핑) 화면 오른쪽: 왼쪽 칸에 전 타임 알바의 말과 인수인계 메모, 오른쪽 칸에 금고(권종 넷).
// 권종 칸을 누르면 지폐를 펼쳐 센다. 펼친 지폐는 눌러서 빼 두거나 도로 넣는다.
// 어느 지폐가 이상한지는 알려 주지 않는다 (옛날 돈은 빛바랜 색에 조금 더 크다: 손님에게 받는 지폐와 같은 단서).
public partial class GameController
{
    static readonly string[] TrayNames = { Lang.K("5만"), Lang.K("1만"), Lang.K("5천"), Lang.K("1천") };

    // 1~3일차 출근: 하은이 계산대 건너편(손님 자리)에 서서 말한다. 말 칸은 손님 대화창과 같은 아래쪽에 둔다.
    // 수칙 노트·메모·라디오·금고는 하은이 나간 뒤에 보인다 (GameController.Senior.cs).
    void DrawSeniorTalk(float W, float H)
    {
        var lines = handoverToday.lines;
        float now = GameTime.Now;
        if (now >= seniorLineAt && seniorLine < lines.Length)
            CommuteSpeech(W, Lang.T("하은 · 전 타임 알바"), lines[seniorLine], now - seniorLineAt, seniorLine + 1 < lines.Length ? Lang.T("다음") : Lang.T("인수인계 받기"));
        float hx = Ui.Hint(40, HintY, Lang.T("마우스를 화면 끝으로"), Lang.T("둘러보기"));
        Ui.Hint(hx, HintY, "Esc", Lang.T("건너뛰기"));
    }

    void DrawHandover(float W, float H, float top)
    {
        var d = handoverToday;
        if (d == null) return;
        float pw = 640f, x = Mathf.Max(598f, W - 40f - pw);
        pw = W - 40f - x;
        if (pw < 560f) { pw = 560f; x = W - 40f - pw; }
        float y0 = top + 2f;
        const float pad = 18f, lw = 250f;
        float lx = x + pad, rx = lx + lw + pad, rw = x + pw - pad - rx;
        bool done = handoverDone;

        // ---- 높이부터 잰다 (판을 먼저 그려야 하므로)
        var speechSt = Ui.St(15);
        var actSt = Ui.St(13);
        var parts = SpeechParts(d);   // (지문, 말) 차례로
        float speechH = 0f;
        foreach (var sp in parts) speechH += Ui.Height(sp.Value, sp.Key ? actSt : speechSt, lw) + (sp.Key ? 2f : 6f);
        if (parts.Count > 0) speechH += (d.senior ? 18f : 0f) + 8f;
        string[] memo = (d.memo ?? "").Split('\n');
        bool other = d.hand == "other";
        float memoH = 16f + 20f + 6f;
        for (int i = 0; i < memo.Length; i++) memoH += Ui.Height(memo[i], MemoStyle(i, other), lw - 32f) + 4f;
        memoH += 8f + 22f + 14f;
        float leftH = speechH + memoH;
        var resultSt = Ui.St(15);
        float rightH = 20f + 4f * 42f + 40f + 28f + (done ? Ui.Height(handoverResult ?? "", resultSt, rw) + 6f : 82f);
        float bodyY = y0 + 14f + 26f;
        var r = new Rect(x, y0, pw, Mathf.Min(bodyY - y0 + Mathf.Max(leftH, rightH) + 16f, H - 112f - y0));

        Ui.Panel(r);
        bool turn = notesRead || FirstDayStep == 1;   // 1일차는 노트보다 시재가 먼저다 (PLAN_POLISH 3-1)
        if (!done) Ui.Outline(r, Ui.A(Ui.Accent, turn ? 0.25f + 0.25f * Ui.Pulse(3f) : 0.12f), 1.5f, 8f);
        Ui.Label(new Rect(lx, y0 + 14f, 300, 22), Lang.T("인수인계 · 시재 점검"), Ui.St(15, true, TextAnchor.MiddleLeft, false, false), Ui.Accent);
        Ui.Label(new Rect(x, y0 + 14f, pw - pad, 22), done ? Lang.T("서명 끝") : Lang.T("근무 시작 전에"), Ui.St(13, true, TextAnchor.MiddleRight, false, false), done ? Ui.Calm : Ui.Dim);

        // ---- 왼쪽: 전 타임 알바의 말 (없으면 한 줄) + 메모
        float ly = bodyY;
        if (parts.Count > 0)
        {
            if (d.senior)
            {
                Ui.Label(new Rect(lx, ly, lw, 18), Lang.T("하은 · 전 타임 알바"), Ui.St(13, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
                ly += 18f;
            }
            foreach (var sp in parts)
            {
                var st = sp.Key ? actSt : speechSt;
                float h = Ui.Height(sp.Value, st, lw);
                Ui.Label(new Rect(lx, ly, lw, h), sp.Value, st, sp.Key || !d.senior ? Ui.Dim : Ui.Text);
                ly += h + (sp.Key ? 2f : 6f);
            }
            ly += 8f;
        }
        DrawHandoverMemo(new Rect(lx, ly, lw, memoH - 6f), d, memo, other);

        // ---- 오른쪽: 금고
        float ry = bodyY;
        bool all = TraysCounted;
        Ui.Label(new Rect(rx, ry, rw, 18), Lang.T("금고"), Ui.St(13, true, TextAnchor.UpperLeft, false, false), Ui.Dim);
        Ui.Label(new Rect(rx, ry, rw, 18), done ? "" : all ? Lang.T("지폐를 누르면 빼 둔다") : Lang.T("칸을 눌러 센다"),
            Ui.St(12, false, TextAnchor.UpperRight, false, false), Ui.Dim);
        ry += 20f;
        var e = Event.current;
        bool live = !done && !notesOpen;
        for (int t = 0; t < 4; t++, ry += 42f) DrawTray(t, new Rect(rx, ry, rw, 38f), live, e);

        // 빼 둔 돈
        var aside = new Rect(rx, ry, rw, 34f);
        Ui.Box(aside, new Color(1f, 1f, 1f, 0.03f), 5f);
        Ui.Label(new Rect(aside.x + 10, aside.y, 70, aside.height), Lang.T("빼 둔 돈"), Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        float ax = aside.x + 76f;
        var asideBills = new List<HandoverBill>();
        for (int t = 0; t < 4; t++)
            foreach (var b in trayBills[t]) if (b.aside) asideBills.Add(b);
        int asideN = asideBills.Count;
        // 많이 빼 두면 칸을 벗어나지 않게 겹쳐 놓는다 (금고 칸과 같은 방식)
        float asideStep = asideN > 1 ? Mathf.Min(60f, (aside.xMax - 8f - ax - 58f) / (asideN - 1)) : 0f;
        HandoverBill asideHit = null;
        for (int k = 0; k < asideN; k++)
        {
            var br = BillRect(ax + k * asideStep, aside.y + 4f, asideBills[k]);
            // 눌리는 곳: 다음 지폐에 가려지지 않은 왼쪽 띠 (마지막 장은 전체)
            var hr = k < asideN - 1 ? new Rect(br.x, br.y, Mathf.Min(asideStep, br.width), br.height) : br;
            bool over = live && asideHit == null && Ui.Over(hr);
            DrawTrayBill(br, asideBills[k], false);
            if (over) asideHit = asideBills[k];
            if (over && e.type == EventType.Repaint) Ui.Outline(new Rect(hr.x - 1, br.y - 2, hr.width + 2, br.height + 4), Ui.Accent, 1.5f, 2f);
        }
        if (asideHit != null && e.type == EventType.MouseDown && e.button == 0) { e.Use(); ToggleBill(asideHit); }
        if (asideN == 0) Ui.Label(new Rect(ax, aside.y, 120, aside.height), Lang.T("없음"), Ui.St(12, false, TextAnchor.MiddleLeft, false, false), Ui.Mute);
        ry += 40f;

        // 합계
        if (all) Ui.Label(new Rect(rx, ry, rw, 24), Lang.F("센 돈  {0}", Won(DrawerShown)), Ui.St(17, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
        else
        {
            int n = 0; for (int t = 0; t < 4; t++) if (trayCounted[t]) n++;
            Ui.Label(new Rect(rx, ry, rw, 24), Lang.F("센 칸 {0} / 4", n), Ui.St(15, true, TextAnchor.MiddleLeft, false, false), Ui.Mute);
        }
        ry += 28f;

        if (done)
        {
            Ui.Label(new Rect(rx, ry, rw, 80), handoverResult ?? "", resultSt, dayHandoverPay < 0 ? Ui.Accent : Ui.Calm);
            return;
        }
        bool was = GUI.enabled;
        GUI.enabled = was && all && !notesOpen;
        if (Ui.Button(new Rect(rx, ry, rw, 38), Lang.T("시재 맞음 · 서명"), turn && all ? Ui.Look.Primary : Ui.Look.Secondary)) SignHandover(true);
        if (Ui.Button(new Rect(rx, ry + 44f, rw, 38), Lang.T("차액 있음 · 메모에 적기"), Ui.Look.Secondary)) SignHandover(false);
        GUI.enabled = was;
    }

    // 선배의 말을 지문 "(…)" 과 말로 나눈다 (true = 지문). 없는 날은 그날의 한 줄.
    static List<KeyValuePair<bool, string>> SpeechParts(HandoverDay d)
    {
        var list = new List<KeyValuePair<bool, string>>();
        if (!d.senior)
        {
            if (!string.IsNullOrEmpty(d.absent)) list.Add(new KeyValuePair<bool, string>(false, d.absent));
            return list;
        }
        if (d.lines == null) return list;
        foreach (var raw in d.lines)
        {
            string line = (raw ?? "").Trim();
            if (line.StartsWith("(") && line.IndexOf(')') > 0)
            {
                int k = line.IndexOf(')');
                list.Add(new KeyValuePair<bool, string>(true, line.Substring(0, k + 1)));
                line = line.Substring(k + 1).Trim();
            }
            if (line.Length > 0) list.Add(new KeyValuePair<bool, string>(false, "“" + line + "”"));
        }
        return list;
    }

    // 손글씨 메모: 평소(하은) 글씨는 남색 명조, 바뀐 글씨는 검붉은 고딕이 줄마다 기운다
    static GUIStyle MemoStyle(int line, bool other)
    {
        return line == 0 ? Ui.St(18, true, TextAnchor.UpperLeft, !other) : Ui.St(15, other, TextAnchor.UpperLeft, !other);
    }

    void DrawHandoverMemo(Rect r, HandoverDay d, string[] memo, bool other)
    {
        var ink = other ? new Color(0.36f, 0.07f, 0.05f) : new Color(0.12f, 0.17f, 0.38f);
        Ui.Rotated(r.center, other ? 0.8f : -1.2f, () =>
        {
            Ui.Shadow(r, 12f, new Color(0f, 0f, 0f, 0.5f), 5f);
            Ui.Box(r, new Color(0.97f, 0.95f, 0.88f), 2f);
            Ui.Grain(r, new Color(0.5f, 0.45f, 0.3f, 0.12f));
            for (float gy = r.y + 44f; gy < r.yMax - 10f; gy += 22f) Ui.HLine(r.x + 12, gy, r.width - 24, new Color(0.35f, 0.5f, 0.75f, 0.16f));
            Ui.Box(new Rect(r.x + 26f, r.y, 1.5f, r.height), new Color(0.85f, 0.3f, 0.3f, 0.25f));   // 왼쪽 여백 줄
            Ui.Label(new Rect(r.x + 34, r.y + 14, 200, 20), Lang.T("인수인계"), Ui.St(12, true, TextAnchor.UpperLeft, false, false), Ui.A(Ui.InkSoft, 0.7f));
            float y = r.y + 16f + 20f + 6f;
            for (int i = 0; i < memo.Length; i++)
            {
                var st = MemoStyle(i, other);
                float h = Ui.Height(memo[i], st, r.width - 32f);
                var lr = new Rect(r.x + 34f, y, r.width - 40f, h);
                var c = ink;
                if (d.wet && i == memo.Length - 1) c = Ui.A(c, 0.55f);
                string text = memo[i];
                if (other) Ui.Rotated(new Vector2(lr.x, lr.center.y), (i % 2 == 0 ? 1.6f : -1.3f), () => Ui.Label(lr, text, st, c));
                else Ui.Label(lr, text, st, c);
                y += h + 4f;
            }
            Ui.Label(new Rect(r.x, r.yMax - 34f, r.width - 16f, 22), d.sign ?? "", Ui.St(15, other, TextAnchor.MiddleRight, !other, false), ink);
            if (d.wet)   // 끝이 젖어 번졌다: 옅게 번진 얼룩과 마른 가장자리
            {
                var blot = new Color(0.45f, 0.42f, 0.30f, 0.10f);
                var rim = new Color(0.42f, 0.36f, 0.22f, 0.22f);
                var c1 = new Vector2(r.x + r.width * 0.60f, r.yMax - 40f);
                var c2 = new Vector2(r.x + r.width * 0.80f, r.yMax - 26f);
                Ui.Circle(c1, 38f, blot); Ui.Circle(c1, 38f, rim, 1.2f);
                Ui.Circle(c2, 24f, blot); Ui.Circle(c2, 24f, rim, 1f);
                Ui.Box(new Rect(r.x, r.yMax - 10f, r.width, 10f), new Color(0.45f, 0.42f, 0.30f, 0.12f), 2f);
            }
        });
    }

    // 권종 한 칸. 세기 전에는 지폐가 겹쳐 있고, 누르면 펼쳐서 장 수를 센다.
    void DrawTray(int t, Rect row, bool live, Event e)
    {
        Ui.Box(row, new Color(0.055f, 0.06f, 0.07f, 0.95f), 5f);
        Ui.Outline(row, new Color(1f, 1f, 1f, 0.08f), 1f, 5f);
        Ui.Label(new Rect(row.x + 10, row.y, 44, row.height), Lang.T(TrayNames[t]), Ui.St(14, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
        float fx = row.x + 52f, fw = row.width - 52f - 86f;
        var bills = new List<HandoverBill>();
        foreach (var b in trayBills[t]) if (!b.aside) bills.Add(b);
        int n = bills.Count;
        if (!trayCounted[t])
        {
            for (int k = 0; k < Mathf.Min(n, 4); k++)
                DrawTrayBill(new Rect(fx + k * 1.5f, row.y + 6f - k * 0.5f, 54f, 26f), new HandoverBill { tray = t }, false);
            bool over = live && Ui.Over(row);
            if (over && e.type == EventType.Repaint) Ui.Outline(row, Ui.A(Ui.Accent, 0.6f + 0.4f * Ui.Pulse(6f)), 2f, 5f);
            Ui.Label(new Rect(row.xMax - 86f, row.y, 76f, row.height), Lang.T("세기"), Ui.St(14, true, TextAnchor.MiddleRight, false, false),
                over ? Ui.Accent : Ui.Mute);
            if (over && e.type == EventType.MouseDown && e.button == 0) { e.Use(); CountTray(t); }
            return;
        }
        float step = n > 1 ? Mathf.Min(11f, (fw - 58f) / (n - 1)) : 0f;
        HandoverBill hit = null;
        for (int k = 0; k < n; k++)
        {
            var br = BillRect(fx + k * step, row.y + 6f, bills[k]);
            // 눌리는 곳: 다음 지폐에 가려지지 않은 왼쪽 띠 (마지막 장은 전체)
            var hr = k < n - 1 ? new Rect(br.x, br.y, step, br.height) : br;
            bool over = live && hit == null && Ui.Over(hr);
            DrawTrayBill(br, bills[k], false);
            if (over) hit = bills[k];
            if (over && e.type == EventType.Repaint) Ui.Outline(new Rect(hr.x - 1, br.y - 2, hr.width + 2, br.height + 4), Ui.Accent, 1.5f, 2f);
        }
        Ui.Label(new Rect(row.xMax - 86f, row.y + 3f, 76f, 18f), Lang.F("{0}장", n), Ui.St(15, true, TextAnchor.MiddleRight, false, false), Ui.Text);
        Ui.Label(new Rect(row.xMax - 96f, row.y + 19f, 86f, 16f), Won(TrayValue(t)), Ui.St(11, false, TextAnchor.MiddleRight, false, false), Ui.Dim);
        if (hit != null && e.type == EventType.MouseDown && e.button == 0) { e.Use(); ToggleBill(hit); }
    }

    // 옛날 돈은 요즘 돈보다 조금 크다
    static Rect BillRect(float x, float y, HandoverBill b)
    {
        return b.old ? new Rect(x, y - 1.5f, 58f, 29f) : new Rect(x, y, 54f, 26f);
    }

    static void DrawTrayBill(Rect r, HandoverBill b, bool over)
    {
        int v = RunRules.HandoverDenoms[Mathf.Clamp(b.tray, 0, 3)];
        Color c = b.old ? new Color(0.70f, 0.62f, 0.50f)
            : v == 50000 ? new Color(0.93f, 0.82f, 0.55f)
            : v == 10000 ? new Color(0.70f, 0.82f, 0.66f)
            : v == 5000 ? new Color(0.92f, 0.72f, 0.55f)
            : new Color(0.66f, 0.76f, 0.90f);
        Ui.Box(r, c, 2f);
        Ui.Box(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), new Color(1f, 1f, 1f, b.old ? 0.06f : 0.14f), 1f);
        Ui.Box(new Rect(r.x + r.width * 0.55f, r.y + 5, r.height - 10, r.height - 10), new Color(1f, 1f, 1f, b.old ? 0.12f : 0.22f), 9f);   // 초상 자리
        Ui.Outline(r, new Color(0f, 0f, 0f, b.old ? 0.4f : 0.3f), 1f, 2f);
        if (over) Ui.Outline(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Ui.Accent, 1.5f, 3f);
    }
}
