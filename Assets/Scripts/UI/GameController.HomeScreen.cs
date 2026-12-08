using UnityEngine;

// 퇴근길·집 화면 (GameController.Home.cs). 3D 매장은 가리고, 왼쪽에 속말, 오른쪽에 휴대폰 알림.
// 퇴근길(road)은 새벽빛이 도는 남색, 집(room)은 스탠드 불빛의 어두운 주황.
public partial class GameController
{
    void DrawHome(float W, float H)
    {
        var d = homeToday;
        if (d == null || repo.Home == null) return;
        bool room = d.place == "room";
        float t = HomeSince;

        // 배경
        Ui.Box(new Rect(0, 0, W, H), room ? new Color(0.045f, 0.035f, 0.03f, 1f) : new Color(0.035f, 0.045f, 0.07f, 1f));
        if (room) Ui.FadeUp(new Rect(0, H * 0.3f, W, H * 0.7f), new Color(0.55f, 0.3f, 0.1f, 0.12f));   // 스탠드 불빛
        else Ui.FadeDown(new Rect(0, 0, W, H * 0.6f), new Color(0.25f, 0.34f, 0.5f, 0.28f));   // 새벽빛
        Ui.FadeUp(new Rect(0, H - 140, W, 140), new Color(0f, 0f, 0f, 0.6f));

        // 왼쪽 위: 날짜·장소·시각
        Ui.LabelShadow(new Rect(30, 16, 300, 18), Lang.F("{0}일차 · {1}", homeDayNo, (room ? Lang.T("집") : Lang.T("퇴근길"))), Ui.St(13, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
        Ui.LabelShadow(new Rect(28, 29, 200, 40), d.time, Ui.St(32, true, TextAnchor.UpperLeft, false, false), Ui.Text);

        // 왼쪽: 속말 (한 줄씩 타자)
        var ls = Ui.St(21, false, TextAnchor.UpperLeft, true);
        float lx = 96f, lw = Mathf.Min(560f, W * 0.5f - 130f), ly = 230f;
        if (d.lines != null)
            for (int i = 0; i < d.lines.Length; i++)
            {
                float since = t - HomeLineAt(i);
                if (since < 0f) break;
                float h = Ui.Height(d.lines[i], ls, lw);
                Ui.Label(new Rect(lx, ly, lw, h + 4), Ui.Typed(d.lines[i], since), ls, Ui.A(Ui.Text, 0.92f));   // 그림자 글은 아직 안 나온 글자까지 그린다
                ly += h + 20f;
            }

        // 오른쪽: 휴대폰
        float pw = 340f, ph = Mathf.Min(560f, H - 150f);
        var r = new Rect(Mathf.Max(W * 0.5f + 90f, W - 60f - pw - 120f), 82f, pw, ph);
        float shownFrom = HomeItemAt(0) - 0.4f;
        if (t >= shownFrom)
        {
            float a = Mathf.Clamp01((t - shownFrom) / 0.4f);
            GUI.color = new Color(1f, 1f, 1f, a);
            DrawHomePhone(r, t);
            GUI.color = Color.white;
        }

        // 아래: 조작
        bool done = t >= HomeTotal;
        float hx = Ui.Hint(40, HintY, Lang.T("Enter · 클릭"), done ? Lang.T("계속") : Lang.T("넘기기"));
        if (!done) Ui.Hint(hx, HintY, "Esc", Lang.T("건너뛰기"));
    }

    void DrawHomePhone(Rect r, float t)
    {
        var d = homeToday;
        var h = repo.Home;
        Ui.Box(r, PhoneBezel, 26f);
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.1f), 1f, 26f);
        var s = new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18);
        Ui.Box(s, PhoneScreen, 19f);
        Ui.Label(new Rect(s.x + 16, s.y + 8, 80, 16), d.time, Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        Ui.Label(new Rect(s.xMax - 96, s.y + 8, 80, 16), "LTE  ▮▮▮", Ui.St(11, false, TextAnchor.MiddleRight, false, false), Ui.Mute);

        float x = s.x + 12, w = s.width - 24, y = s.y + 34;
        int j = 0;
        var bs = Ui.St(14, false, TextAnchor.UpperLeft, false, true);

        // 은행 알림
        int bal = HomeBalance;
        int balBeforeLoan = bal + (HomeLoanToday ? h.loan : 0);
        if (t >= HomeItemAt(j++)) y = HomeCard(x, y, w, Lang.T("새벽은행"), Lang.F("입금 {0}  {1} 일당\n잔액 {2}", Won(homePay), StoreName, Won(balBeforeLoan)), bs);
        if (HomeLoanToday && t >= HomeItemAt(j++)) y = HomeCard(x, y, w, Lang.T("새벽은행"), Lang.F("출금 {0}  한국장학재단 학자금 상환\n잔액 {1}", Won(h.loan), Won(bal)), bs);
        if (t >= HomeItemAt(j++))
        {
            string rent = bal >= h.rent
                ? Lang.F("월세 {0} ({1})\n내고 나면 {2} 남는다", Won(h.rent), h.rent_day, Won(bal - h.rent))
                : Lang.F("월세 {0} ({1})까지\n{2} 모자란다", Won(h.rent), h.rent_day, Won(h.rent - bal));
            y = HomeCard(x, y, w, Lang.T("메모"), rent, bs, bal >= h.rent ? Ui.Dim : Ui.Accent);
        }
        if (d.missed > 0 && t >= HomeItemAt(j++))
            y = HomeCard(x, y, w, Lang.T("전화"), Lang.F("부재중 전화 {0}통 · 엄마", d.missed), bs, Ui.Danger);

        // 엄마 문자
        int momN = d.mom != null ? d.mom.Length : 0;
        bool header = false;
        float maxText = w * 0.76f - 20f;
        for (int k = 0; k < momN; k++)
        {
            if (t < HomeItemAt(j++)) break;
            if (!header)
            {
                header = true;
                y += 6f;
                Ui.HLine(x, y, w, new Color(1f, 1f, 1f, 0.07f));
                Ui.Label(new Rect(x, y + 6, w, 18), Lang.T("엄마"), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
                y += 30f;
            }
            y = HomeBubble(x, y, w, d.mom[k], bs, false, maxText);
        }
        if (!string.IsNullOrEmpty(d.reply) && t >= HomeItemAt(j++))
            HomeBubble(x, y, w, d.reply, bs, true, maxText);
    }

    float HomeCard(float x, float y, float w, string app, string text, GUIStyle st, Color? accent = null)
    {
        float th = Ui.Height(text, st, w - 24f);
        var c = new Rect(x, y, w, th + 36f);
        Ui.Box(c, new Color(0.15f, 0.16f, 0.19f, 1f), 12f);
        Ui.Label(new Rect(c.x + 12, c.y + 8, w - 24, 16), app, Ui.St(11, true, TextAnchor.MiddleLeft, false, false), accent ?? Ui.Accent);
        Ui.Label(new Rect(c.x + 12, c.y + 26, w - 24, th), text, st, Ui.Text);
        return c.yMax + 8f;
    }

    float HomeBubble(float x, float y, float w, string text, GUIStyle st, bool mine, float maxText)
    {
        float bw = Mathf.Min(Ui.Width(text, st) + 2f, maxText), bh = Ui.Height(text, st, bw);
        var b = new Rect(mine ? x + w - bw - 20f : x, y, bw + 20f, bh + 16f);
        Ui.Box(b, mine ? BubbleMine : BubbleThem, 12f);
        Ui.Label(new Rect(b.x + 10, b.y + 8, bw, bh), text, st, mine ? Ui.Ink : Ui.Text);
        return b.yMax + 8f;
    }
}
