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
        var bg = HomeBackdrop(d);
        if (bg != null)
        {
            // 사진: 천천히 다가간다 (20초에 6%). 처음 1.2초에 어둠에서 떠오르고, 글·휴대폰이 읽히게 어둡게 덮는다
            float z = 1f + 0.06f * Mathf.Clamp01(t / 20f), img = bg.width / (float)bg.height, scr = W / H;
            float uw = (scr >= img ? 1f : scr / img) / z, uh = (scr >= img ? img / scr : 1f) / z;   // 화면을 꽉 채우게 자른다
            Ui.ImageUV(new Rect(0, 0, W, H), bg, new Rect((1f - uw) * 0.5f, (1f - uh) * 0.55f, uw, uh), new Color(1f, 1f, 1f, Mathf.Clamp01(t / 1.2f)));
            Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.32f));
            Ui.FadeRight(new Rect(0, 0, W * 0.55f, H), new Color(0f, 0f, 0f, 0.5f));   // 속말 쪽
        }
        else if (room) Ui.FadeUp(new Rect(0, H * 0.3f, W, H * 0.7f), new Color(0.55f, 0.3f, 0.1f, 0.12f));   // 스탠드 불빛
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
                const float gap = 10f;   // 한 줄 안의 줄 사이 (12-12 사용자: "날짜가 바뀔 때 나의 일기도 줄 간격이 좁다")
                float h = Ui.ParaHeight(d.lines[i], ls, lw, gap);
                Ui.Para(new Rect(lx, ly, lw, h + 4), d.lines[i], ls, Ui.A(Ui.Text, 0.92f), gap, Ui.TypedCount(d.lines[i], since));
                ly += h + 24f;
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

    // 배경 사진 (Resources/Home, Tools/story/home_art.py. 12-16 평가: "집 장면이 글과 휴대폰뿐").
    // 길: 퇴근길 / 발소리가 따라오는 날은 돌아본 길. 방: 원룸 / 문밖에서 발소리가 멈춘 날은 도어스코프 속 복도
    readonly System.Collections.Generic.Dictionary<string, Texture2D> homeArt = new System.Collections.Generic.Dictionary<string, Texture2D>();

    Texture2D HomeBackdrop(HomeDay d)
    {
        bool room = d.place == "room";
        string name = room ? (d.steps == "door" ? "home_door" : "home_room") : (d.steps == "follow" ? "home_back" : "home_road");
        Texture2D tex;
        if (!homeArt.TryGetValue(name, out tex)) homeArt[name] = tex = Resources.Load<Texture2D>("Home/" + name);
        return tex;
    }

    void DrawHomePhone(Rect r, float t)
    {
        var d = homeToday;
        Ui.Box(r, PhoneBezel, 26f);
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.1f), 1f, 26f);
        var s = new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18);
        Ui.Box(s, PhoneScreen, 19f);
        Ui.Label(new Rect(s.x + 16, s.y + 8, 80, 16), d.time, Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        Ui.Label(new Rect(s.xMax - 96, s.y + 8, 80, 16), "LTE  ▮▮▮", Ui.St(11, false, TextAnchor.MiddleRight, false, false), Ui.Mute);

        float x = s.x + 12, w = s.width - 24, y = s.y + 34;
        int j = 0;
        var bs = Ui.St(14, false, TextAnchor.UpperLeft, false, true);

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
