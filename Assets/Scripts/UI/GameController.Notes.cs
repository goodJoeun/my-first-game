using System.Collections.Generic;
using UnityEngine;

// 수칙 노트 화면 (12-11, GameController.Screens.cs 에서 떼어 냈다). 펼침·쪽·스크롤 상태(notesOpen·notesRead·notesDuty·
// notesWork·notesFull·notesScroll)는 봇(PlayBot)이 이름으로 읽고 쓰므로 GameController 의 필드로 둔다.
public partial class GameController
{
    bool notesShown;
    float notesAt;
    bool notesDuty;           // 노트의 '업무' 쪽 (순찰·잡무·물류·교대, PLAN_STEAM 5-2)
    bool notesWork;           // 업무 쪽 가운데 '업무'(잡무·워크인·물류·교대) 쪽. false 면 '순찰'(평소 매장·바깥 점검표) 쪽 (12-08)
    bool notesFull;           // 자세히 보기: 모든 수칙을 원래 문장(points)으로. 기본은 간단히 (cues, 수칙 하나를 한 덩어리로)

    // ---------------------------------------------------------------- 수칙 노트
    // 벽에 테이프로 붙인 인쇄물. 할 일(비상벨·거절·판매 금지·순찰)로 묶어 짧은 항목으로 보여 준다.
    // 오늘 처음 생긴 수칙에는 형광펜과 '새로' 도장.
    // 세 쪽 (12-08, 수칙이 많아 읽기 어렵다는 말에): '수칙'은 살아남는 규칙(kind rule: 판별·전화·마지막 밤),
    // '순찰'은 평소 매장·바깥 점검표(R10·R11), '업무'는 하는 일(교대·물류·잡무·워크인). 쪽마다 한 화면에 들어가게 한다.
    // 기본은 간단히 보기: 수칙 하나를 제목 옆 한 덩어리(cues)로. 오늘 새로 생긴 것만 원래 문장으로 펼친다. 자세히 보기(Space)는 모두 원래 문장.
    // 고르지 않은 쪽에 오늘 새로 생긴 것이 있으면 그 탭에 빨간 점. 쪽은 탭이나 1·2·3 키로 고른다.

    const string PatrolSheets = "R10,R11";   // '순찰' 쪽의 점검표

    // 0 수칙, 1 순찰, 2 업무
    int NotesPage { get { return !notesDuty ? 0 : notesWork ? 2 : 1; } }

    void SetNotesPage(int page)
    {
        notesDuty = page != 0;
        notesWork = page == 2;
        notesScroll = Vector2.zero;
    }

    static bool InList(string list, string id) { return ("," + list + ",").IndexOf("," + id + ",") >= 0; }

    static int PageOf(RuleData rule) { return rule.kind != "duty" ? 0 : InList(PatrolSheets, rule.id) ? 1 : 2; }

    // 오늘까지 보이는 수칙이 있는 쪽, 오늘 새로 생긴 것이 있는 쪽
    void NotesPages(bool[] has, bool[] fresh)
    {
        for (int i = 0; i < 3; i++) has[i] = fresh[i] = false;
        foreach (var rule in repo.Rules)
        {
            if (rule.hidden || rule.day > state.day) continue;
            int p = PageOf(rule);
            has[p] = true;
            if (NoteFresh(rule) || LinesOf(rule).anyFresh) fresh[p] = true;
        }
        has[0] = true;
    }

    readonly bool[] pageHas = new bool[3], pageFresh = new bool[3];

    // 노트를 펼친 동안의 키: 1·2·3 쪽, Space 자세히·간단히
    void NotesKey(KeyCode k, Event e)
    {
        int page = k == KeyCode.Alpha1 || k == KeyCode.Keypad1 ? 0 : k == KeyCode.Alpha2 || k == KeyCode.Keypad2 ? 1 : k == KeyCode.Alpha3 || k == KeyCode.Keypad3 ? 2 : -1;
        if (page >= 0)
        {
            NotesPages(pageHas, pageFresh);
            if (pageHas[page] && page != NotesPage) { Ui.Click(); SetNotesPage(page); }
            e.Use();
            return;
        }
        if (k == KeyCode.Space) { Ui.Click(); notesFull = !notesFull; notesScroll = Vector2.zero; e.Use(); }
    }

    void DrawNotes(float W, float H)
    {
        float a = Ui.Appear(GameTime.Now - notesAt, 0.25f);
        GUI.color = new Color(1f, 1f, 1f, a);
        Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.72f));
        Ui.Vignette(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.8f));

        float pw = Mathf.Min(1100f, W - 80f);
        var r = new Rect((W - pw) / 2, 72 + (1f - a) * 18f, pw, H - 72 - 18);

        // 쪽: 수칙 / 순찰 / 업무 (순찰 중에 열면 순찰 쪽이 먼저). 없는 쪽을 골랐으면 있는 쪽으로
        NotesPages(pageHas, pageFresh);
        if (!pageHas[NotesPage]) SetNotesPage(NotesPage == 1 && pageHas[2] ? 2 : NotesPage == 2 && pageHas[1] ? 1 : 0);
        int cur = NotesPage;
        string[] tabNames = { Lang.T("수칙"), Lang.T("순찰"), Lang.T("업무") };
        var tabs = new Rect[3];
        float tx0 = r.x + 30;
        for (int i = 0; i < 3; i++)
        {
            if (!pageHas[i]) continue;
            tabs[i] = new Rect(tx0, r.y - 38, 152, 42);
            tx0 += 158;
        }
        // 고르지 않은 탭은 종이 뒤에, 고른 탭은 종이와 이어지게 앞에 그린다
        for (int i = 0; i < 3; i++)
        {
            if (!pageHas[i] || i == cur) continue;
            if (Ui.Tab(tabs[i], tabNames[i], false)) SetNotesPage(i);
            if (pageFresh[i]) Ui.Circle(new Vector2(tabs[i].xMax - 18, tabs[i].y + 13), 5f, new Color(0.80f, 0.16f, 0.12f, 0.6f + 0.4f * Ui.Pulse(3f)));
        }
        // 자세히·간단히 (탭 줄 오른쪽)
        if (Ui.Button(new Rect(r.xMax - 330, r.y - 40, 210, 34), notesFull ? Lang.T("간단히 보기") : Lang.T("자세히 보기"), Ui.Look.Paper, "Space"))
        { notesFull = !notesFull; notesScroll = Vector2.zero; }

        Ui.Shadow(r, 26f, new Color(0f, 0f, 0f, 0.7f), 10f);
        Ui.Box(r, Ui.Paper);
        Ui.Grain(r, new Color(0.45f, 0.36f, 0.22f, 0.16f));
        Ui.Vignette(r, new Color(0.45f, 0.33f, 0.16f, 0.32f));   // 바랜 가장자리
        Ui.Tape(new Rect(r.xMax - 70, r.y - 6, 110, 28), 36f);
        Ui.Tape(new Rect(r.x - 40, r.yMax - 22, 110, 28), 36f);
        Ui.Tab(tabs[cur], tabNames[cur], true);

        // 머리글
        float x = r.x + 36, y = r.y + 16;
        var head = Ui.St(32, true, TextAnchor.MiddleLeft, true, false);
        string title = cur == 0 ? Lang.T("근무 수칙") : cur == 1 ? Lang.T("순찰 점검표") : Lang.T("야간 업무");
        string sub = cur == 0 ? Lang.T("야간 근무자 필독  ·  반드시 지킬 것") : cur == 1 ? Lang.T("순찰 때 평소와 같은지 하나씩 확인할 것")
            : Lang.T("맡은 일 — 하는 법과 평소 모습");
        Ui.Label(new Rect(x, y, 400, 44), title, head, Ui.Ink);
        float hw = Ui.Width(title, head);
        Ui.Label(new Rect(x + hw + 18, y + 13, 420, 22), sub, Ui.St(15, false, TextAnchor.MiddleLeft, false, false), Ui.InkSoft);
        var close = new Rect(r.xMax - 36 - 130, y + 3, 130, 38);
        Ui.Stamp(new Vector2(close.x - 58, y + 24), 64f, Lang.T("점장\n확인"), new Color(0.75f, 0.14f, 0.12f, 0.8f), -14f);
        Ui.Label(new Rect(close.x - 300, y + 13, 200, 22), Lang.F("{0}일차 기준", state.day), Ui.St(15, true, TextAnchor.MiddleRight, false, false), Ui.InkSoft);
        if (Ui.Button(close, Lang.T("닫기"), Ui.Look.Paper, "Esc")) ToggleNotes();
        Ui.HLine(r.x + 28, r.y + 72, r.width - 56, Ui.A(Ui.Ink, 0.75f), 2f);
        Ui.HLine(r.x + 28, r.y + 77, r.width - 56, Ui.A(Ui.Ink, 0.45f));

        // 본문 (두 단)
        var view = new Rect(r.x + 28, r.y + 90, r.width - 44, r.height - 90 - 40);
        const float gap = 30f;
        float col = (view.width - 18f - gap) / 2;
        // 높이를 먼저 잰 뒤 그린다
        notesViewH = view.height;
        int shown = 0;
        foreach (var rule in repo.Rules) if (!rule.hidden && rule.day <= state.day) shown++;
        string fit = state.day + "|" + shown + "|" + cur + "|" + notesFull + "|" + notesDuty + "|" + Lang.Current + "|" + col + "|" + view.height;
        if (fit != notesFitKey) { notesFitKey = fit; FitNotes(col, view.height); }
        float h = Mathf.Max(NoteColumn(0, 0, col, true, false), NoteColumn(0, 0, col, false, false)) - NotesTail;
        GUI.backgroundColor = Ui.Ink;
        notesScroll = Ui.BeginScroll(view, notesScroll, new Rect(0, 0, view.width - 18f, h));
        GUI.backgroundColor = Color.white;
        NoteColumn(0, 0, col, true, true);
        NoteColumn(col + gap, 0, col, false, true);
        Ui.EndScroll();

        Ui.HLine(r.x + 28, r.yMax - 34, r.width - 56, Ui.A(Ui.Ink, 0.25f));
        var foot = Ui.St(13, false, TextAnchor.UpperLeft, false, false);
        Ui.Label(new Rect(r.x + 28, r.yMax - 27, 520, 18), StoreName + (cur != 0 ? Lang.T("  ·  야간 업무 안내  ·  무단 반출 금지") : Lang.T("  ·  야간 근무 수칙  ·  무단 반출 금지")), foot, Ui.A(Ui.InkSoft, 0.8f));
        if (h > view.height)
            Ui.Label(new Rect(r.xMax - 328, r.yMax - 27, 300, 18), Lang.T("마우스 휠로 넘겨 보기"), Ui.St(13, false, TextAnchor.UpperRight, false, false), Ui.A(Ui.InkSoft, 0.8f));
        GUI.color = Color.white;
    }

    // 한 단을 그리고 높이를 돌려준다 (draw 가 false 면 재기만 한다)
    float NoteColumn(float x, float y, float w, bool left, bool draw)
    {
        var green = new Color(0.16f, 0.40f, 0.30f);
        switch (NotesPage)
        {
            case 1:   // 순찰: 왼쪽 매장, 오른쪽 바깥
                return left ? NoteGroup(x, y, w, "patrol", "R10", Lang.T("평소 매장 — 다르면 신고"), green, "◎", draw)
                            : NoteGroup(x, y, w, "patrol", "R11", Lang.T("평소 바깥 — 다르면 신고"), green, "◎", draw);
            case 2:   // 업무: 왼쪽 물류, 오른쪽 잡무·워크인 (12-11: 교대·시재 R15 를 뺐다)
                if (left) return NoteGroup(x, y, w, "refuse", "R14", Lang.T("물류 입고 — 송장과 맞춰 서명"), new Color(0.28f, 0.34f, 0.40f), "□", draw);
                return NoteGroup(x, y, w, "patrol", "R12,R13", Lang.T("잡무 — 요령과 평소 모습"), new Color(0.36f, 0.30f, 0.18f), "F", draw);   // 잡무 (PLAN_NEXT 4단계), 워크인 냉장고
        }
        // 수칙: 왼쪽 비상벨, 오른쪽 거절·판매 금지·무시·기억할 것. 비상벨이 길어 넘치면 남는 것을 오른쪽 위에 이어 쓴다
        var red = new Color(0.68f, 0.15f, 0.12f);
        int split = AlarmSplit(w);
        if (left) return NoteGroup(x, y, w, "alarm", null, Lang.T("비상벨 — 팔지 말고 벨을 누른다"), red, "!", draw, 0, split);
        y = NoteGroup(x, y, w, "alarm", null, Lang.T("비상벨 — 이어서"), red, "!", draw, split);
        return NoteRest(x, y, w, draw);
    }

    float NoteRest(float x, float y, float w, bool draw)
    {
        y = NoteGroup(x, y, w, "refuse", null, Lang.T("조용히 거절 — 벨은 누르지 않는다"), new Color(0.20f, 0.30f, 0.52f), "×", draw);
        y = NoteGroup(x, y, w, "nosale", null, Lang.T("판매 금지 — 거절하고 내보낸다"), new Color(0.62f, 0.38f, 0.08f), null, draw);
        y = NoteGroup(x, y, w, "ignore", null, Lang.T("무시"), new Color(0.34f, 0.34f, 0.37f), "—", draw);
        return NoteGroup(x, y, w, "note", null, Lang.T("기억할 것"), new Color(0.30f, 0.22f, 0.36f), "※", draw);
    }

    float notesViewH = 9999f;   // 본문 칸 높이 (DrawNotes 가 잰다)
    const float GroupGap = 13f;     // 무리 사이 간격
    const float NotesTail = GroupGap + 4f;   // 단 맨 끝 무리 뒤의 여백·밑줄은 한 화면에 들어가는지 볼 때 빼고 본다 (글 아래 3 만 남는다)
    int notesFont = 17;             // 본문 글자 크기. 한 화면에 안 들어가면 16 (FitNotes)
    bool notesExpandFresh = true;   // 오늘 새로 생긴 수칙을 원래 문장으로 펼칠지 (넘치면 짧게. 새로 표시와 형광펜은 그대로)
    string notesFitKey;

    // 넘겨 보지 않아도 한 화면에 들어가는 가장 큰 보기를 고른다: 17 펼침 → 16 펼침 → 17 짧게 → 16 짧게.
    // 어느 것도 안 들어가면 16 펼침 (넘겨 보기는 하되 덜 넘기게, 새 수칙은 문장 그대로)
    void FitNotes(float col, float viewH)
    {
        int[] fonts = { 17, 16, 17, 16 };
        bool[] expand = { true, true, false, false };
        int pick = 1;
        for (int i = 0; i < fonts.Length; i++)
        {
            if (i >= 2 && (notesFull || !pageFresh[NotesPage])) break;
            notesFont = fonts[i]; notesExpandFresh = expand[i]; splitFrame = -1;
            if (Mathf.Max(NoteColumn(0, 0, col, true, false), NoteColumn(0, 0, col, false, false)) - NotesTail <= viewH) { pick = i; break; }
        }
        notesFont = fonts[pick]; notesExpandFresh = expand[pick]; splitFrame = -1;
    }

    // 노트의 한 무리에 드는 수칙인지
    bool InGroup(RuleData rule, string act, string only)
    {
        return !rule.hidden && rule.day <= state.day && rule.act == act && (rule.kind == "duty") == notesDuty && rule.points != null && (only == null || InList(only, rule.id));
    }

    // 짧은 항목(cues)으로 보일지: 자세히 보기가 아니고, 오늘 새로 생겨 원래 문장으로 펼친 것이 아니면
    bool Brief(RuleData rule) { return !notesFull && !(NoteFresh(rule) && notesExpandFresh); }

    // 점검표("<b>항목</b>  평소 모습")의 항목 칸 너비. 한 무리(R12·R13 처럼 수칙이 여럿이어도)는 같은 칸을 쓴다.
    // 낱말이 글자 중간에서 잘리지 않을 만큼은 넓게 ('천 / 장' 막기), 그 안에서 줄 수가 가장 적게. 같으면 0.44 에 가까운 쪽
    readonly Dictionary<string, float> keyColCache = new Dictionary<string, float>();
    float GroupKeyCol(string act, string only, GUIStyle st, GUIStyle bold, float tw)
    {
        string gk = act + "|" + only + "|" + notesDuty + "|" + notesFull + "|" + notesExpandFresh + "|" + state.day + "|" + Lang.Current + "|" + tw + "|" + st.fontSize;
        float kw;
        if (keyColCache.TryGetValue(gk, out kw)) return kw;
        var pts = new List<string>();
        foreach (var rule in repo.Rules)
            if (InGroup(rule, act, only))
                pts.AddRange(LinesOf(rule).text[Brief(rule) ? 1 : 0]);
        kw = pts.Count > 0 ? KeyCol(pts, st, bold, tw) : tw * 0.44f;
        keyColCache[gk] = kw;
        return kw;
    }

    static float KeyCol(List<string> pts, GUIStyle st, GUIStyle bold, float tw)
    {
        float need = 0f;
        foreach (var pt in pts)
        {
            int cut = pt.IndexOf("  ");
            if (cut <= 0) continue;
            foreach (var word in Strip(pt.Substring(0, cut)).Trim().Split(' '))
                need = Mathf.Max(need, Ui.Width(word, bold));
        }
        float best = -1f, bestH = float.MaxValue;
        for (int i = 0; i <= 14; i++)
        {
            float f = 0.34f + 0.02f * i, c = tw * f;
            if (c - 30f < need + 2f) continue;
            float sum = 0f;
            foreach (var pt in pts)
            {
                int cut = pt.IndexOf("  ");
                if (cut <= 0) continue;
                string k = pt.Substring(0, cut).Trim(), v = pt.Substring(cut + 2).Trim();
                sum += Mathf.Max(Ui.Height(k, st, c - 30), Ui.Height(v, st, tw - c - 6));
            }
            if (sum < bestH - 0.5f || (sum <= bestH + 0.5f && Mathf.Abs(f - 0.44f) < Mathf.Abs(best / tw - 0.44f))) { bestH = sum; best = c; }
        }
        if (best < 0f) best = Mathf.Min(tw * 0.62f, need + 32f);
        return best;
    }

    int splitFrame = -1, splitAt;
    float splitW;

    // 비상벨 수칙 가운데 왼쪽 단에 둘 개수. 한 화면에 다 들어가면 모두 왼쪽. 넘치면 두 단 높이가 가장 고르게 나눈다
    int AlarmSplit(float w)
    {
        if (splitFrame == Time.frameCount && Mathf.Approximately(splitW, w)) return splitAt;
        int n = 0;
        foreach (var rule in repo.Rules)
            if (!rule.hidden && rule.day <= state.day && rule.act == "alarm" && rule.kind != "duty" && rule.points != null) n++;
        float rest = NoteRest(0, 0, w, false);
        int best = n;
        float bestH = Mathf.Max(NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, 0, n), rest);
        if (bestH - NotesTail > notesViewH)
            for (int k = n - 1; k >= 1; k--)
            {
                float hl = NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, 0, k);
                float hr = NoteGroup(0, 0, w, "alarm", null, "", Color.clear, null, false, k) + rest;
                float m = Mathf.Max(hl, hr);
                if (m < bestH - 1f) { bestH = m; best = k; }
            }
        splitFrame = Time.frameCount; splitW = w; splitAt = best;
        return best;
    }

    // 오늘 새로 생긴 것 (형광펜·탭의 빨간 점)
    bool NoteFresh(RuleData rule)
    {
        return rule.day == state.day;
    }

    // 오늘까지 나온 줄만 (RuleData.pointDays·cueDays, PLAN_RELEASE 3-3): 순찰 점검표는 그 줄이 가리키는 일이 생기는 날에 한 줄씩 늘어난다.
    // text[0] 은 문장(points), text[1] 은 짧은 항목(cues, 없으면 points). fresh 는 수칙은 전부터 있었고 그 줄만 오늘 새로 생긴 것 (형광펜)
    class NoteLines
    {
        public string stamp;
        public readonly string[][] text = new string[2][];
        public readonly bool[][] fresh = new bool[2][];
        public bool anyFresh;
    }
    readonly Dictionary<RuleData, NoteLines> noteLines = new Dictionary<RuleData, NoteLines>();

    NoteLines LinesOf(RuleData rule)
    {
        NoteLines n;
        if (!noteLines.TryGetValue(rule, out n)) noteLines[rule] = n = new NoteLines();
        string stamp = state.day + "|" + Lang.Current;
        if (n.stamp == stamp) return n;
        n.stamp = stamp; n.anyFresh = false;
        for (int c = 0; c < 2; c++)
        {
            bool cue = c == 1 && rule.cues != null && rule.cues.Length > 0;
            var src = (cue ? rule.cues : rule.points) ?? new string[0];
            var text = new List<string>(); var fresh = new List<bool>();
            for (int i = 0; i < src.Length; i++)
            {
                int d = rule.LineDay(cue, i);
                if (d > state.day) continue;
                text.Add(src[i]); fresh.Add(d == state.day && rule.day < state.day);
                if (d == state.day && rule.day < state.day) n.anyFresh = true;
            }
            n.text[c] = text.ToArray(); n.fresh[c] = fresh.ToArray();
        }
        return n;
    }

    // 줄 맨 앞의 굵은 낱말 ("<b>호출벨</b>이 울리면 …" 의 '호출벨'): 오늘 새로 생긴 줄의 형광펜 자리
    static string BoldLead(string pt)
    {
        if (!pt.StartsWith("<b>")) return null;
        int e = pt.IndexOf("</b>");
        return e > 3 ? pt.Substring(3, e - 3) : null;
    }

    // 간단히 보기의 한 덩어리: 항목마다 무리 색 점을 앞에 붙여 이어 쓴다. 점은 바로 뒤 낱말과 붙어 다니고,
    // 한 줄에 들어가는 항목은 그 안에서 줄을 바꾸지 않는다 ('소금만 / 잔뜩'처럼 갈라지지 않게. 줄은 항목 사이에서만 바뀐다)
    // 폭은 그릴 때와 같은 글(<b> 포함)과 모두 굵은 글꼴로 잰 것 가운데 큰 쪽으로 넉넉히 본다
    // (영어는 굵은 낱말이 많아 태그를 빼고 재면 한 줄을 넘겨 글자 중간에서 잘린다. <b> 는 굵은 글꼴 파일보다 넓게 그려질 때가 있다)
    static string Joined(string[] items, Color color, GUIStyle st, GUIStyle bold, float width)
    {
        string dot = "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">•</color>\u00A0";
        var sb = new System.Text.StringBuilder();
        foreach (var it in items)
        {
            if (sb.Length > 0) sb.Append("   ");
            string one = Mathf.Max(Ui.Width("• " + it, st), Ui.Width("• " + Strip(it), bold)) * 1.03f <= width ? it.Replace(' ', '\u00A0') : it;
            sb.Append(dot).Append(one);
        }
        return sb.ToString();
    }

    // icon 이 null 이면 금지 표시(원에 빗금)를 그린다
    // skip·take: 이 무리의 수칙 가운데 skip 번째부터 take 개만 (두 단에 나눠 쓸 때)
    float NoteGroup(float x, float y, float w, string act, string only, string head, Color color, string icon, bool draw, int skip = 0, int take = int.MaxValue)
    {
        const float NameW = 104f;
        var nameSt = Ui.St(notesFont, true);
        var ptSt = Ui.St(notesFont);
        bool any = false;
        float kw = act == "patrol" ? GroupKeyCol(act, only, ptSt, nameSt, w - 18) : 0f;   // 점검표의 항목 칸 (무리 안에서 같게)
        foreach (var rule in repo.Rules)
        {
            if (!InGroup(rule, act, only)) continue;
            if (skip-- > 0) continue;
            if (take-- <= 0) break;
            if (!any)
            {
                any = true;
                if (draw)
                {
                    Ui.Box(new Rect(x, y, w, 31), color, 3f);
                    var ic = new Rect(x, y, 31, 31);
                    Ui.Box(ic, new Color(0f, 0f, 0f, 0.22f), new Vector4(3f, 0f, 0f, 3f));
                    if (icon != null) Ui.Label(ic, icon, Ui.St(18, true, TextAnchor.MiddleCenter, false, false), Color.white);
                    else
                    {
                        Ui.Circle(ic.center, 9f, Color.white, 2f);
                        Ui.Rotated(ic.center, -45f, () => Ui.Box(new Rect(ic.center.x - 8f, ic.center.y - 1f, 16f, 2f), Color.white));
                    }
                    Ui.Label(new Rect(x + 43, y, w - 53, 31), head, Ui.St(17, true, TextAnchor.MiddleLeft, false, false), Color.white);
                }
                y += 39;
            }
            // 형광펜은 오늘 새로 생긴 수칙에만
            bool names = act != "patrol", fresh = NoteFresh(rule);
            // 간단히 보기: 오늘 새로 생긴 것은 원래 문장으로 펼치고 (펼치면 한 화면을 넘칠 때는 짧게, FitNotes), 나머지는 짧은 항목(cues)을 한 덩어리로
            bool brief = Brief(rule);
            var lines = LinesOf(rule);
            var pts = lines.text[brief ? 1 : 0];
            var ptFresh = lines.fresh[brief ? 1 : 0];
            var mark = new Color(1f, 0.85f, 0.2f, 0.5f);
            float tx = names ? x + 10 + NameW : x + 10, tw = x + w - tx - 8, top = y;
            y += brief ? 3 : 4;
            float titleH = Ui.Height(rule.title, nameSt, NameW - 10);
            float nameH = titleH + (fresh ? 26 : 0);
            if (names && brief)
            {
                string para = Joined(pts, color, ptSt, nameSt, tw);
                float ph = Ui.Height(para, ptSt, tw);
                if (draw) Ui.Label(new Rect(tx, y, tw, ph), para, ptSt, Ui.Ink);
                y += ph + 3;
            }
            else for (int pi = 0; pi < pts.Length; pi++)
            {
                string pt = pts[pi];
                // 순찰 기준: "<b>항목</b>  평소 모습" 을 점검표로
                int cut = names ? -1 : pt.IndexOf("  ");
                if (cut > 0)
                {
                    string k = pt.Substring(0, cut).Trim(), v = pt.Substring(cut + 2).Trim();
                    float kh = Ui.Height(k, ptSt, kw - 30), vh = Ui.Height(v, ptSt, tw - kw - 6);
                    float rh = Mathf.Max(kh, vh);
                    if (draw)
                    {
                        if (ptFresh[pi])   // 오늘 새로 생긴 줄: 항목에 형광펜
                            Ui.Box(new Rect(tx + 22, y + 1, Mathf.Min(Ui.Width(k, ptSt), kw - 30) + 8, kh - 1), mark, 2f);
                        Ui.Outline(new Rect(tx, y + 4, 15, 15), Ui.A(Ui.Ink, 0.6f), 1.5f, 2f);
                        Ui.Label(new Rect(tx + 26, y, kw - 30, kh), k, ptSt, Ui.Ink);
                        Ui.Label(new Rect(tx + kw, y, tw - kw - 6, vh), v, ptSt, Ui.InkSoft);
                        Ui.Dashed(tx + 26, y + rh + (brief ? 3 : 5), tw - 26, Ui.A(Ui.Ink, 0.12f), 2f, 3f);
                    }
                    y += rh + (brief ? 7 : 12);
                    continue;
                }
                float ph = Ui.Height(pt, ptSt, tw - 16);
                if (draw)
                {
                    string lead = ptFresh[pi] ? BoldLead(pt) : null;
                    if (lead != null) Ui.Box(new Rect(tx + 12, y + 1, Mathf.Min(Ui.Width(lead, nameSt), tw - 16) + 8, ptSt.lineHeight - 1), mark, 2f);
                    Ui.Box(new Rect(tx, y + 8, 6, 6), color, 1f);
                    Ui.Label(new Rect(tx + 16, y, tw - 16, ph), pt, ptSt, Ui.Ink);
                }
                y += ph + (names ? 4 : 9);
            }
            if (names) y = Mathf.Max(y, top + 4 + nameH);
            y += brief ? 2 : 6;
            if (draw && names)
            {
                if (fresh)   // 형광펜
                    Ui.Box(new Rect(x + 6, top + 4, Mathf.Min(Ui.Width(rule.title, nameSt), NameW - 10) + 8, titleH), mark, 2f);
                Ui.Label(new Rect(x + 10, top + 4, NameW - 10, titleH), rule.title, nameSt, Ui.Ink);
                if (fresh)
                {
                    var tag = new Rect(x + 10, top + 4 + titleH + 4, 42, 20);
                    var red = new Color(0.75f, 0.14f, 0.12f);
                    Ui.Rotated(tag.center, -6f, () =>
                    {
                        Ui.Box(tag, Ui.A(red, 0.08f), 3f);
                        Ui.Outline(tag, Ui.A(red, 0.85f), 1.5f, 3f);
                        Ui.Label(tag, Lang.T("새로"), Ui.St(12, true, TextAnchor.MiddleCenter, false, false), red);
                    });
                }
            }
            if (draw) Ui.HLine(x, y, w, Ui.A(Ui.Ink, 0.14f));
            y += 1;
        }
        return any ? y + GroupGap : y;
    }
}
