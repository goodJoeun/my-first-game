using UnityEngine;

// 엔딩 모음·크레딧 (PLAN_STEAM 6-4, 12-08). 기록은 Core/EndingBook.cs.
//  - 엔딩 모음: 제목 화면. 9칸 = 엔딩 8개(판정 순서) + 위험도 10 (배드 엔딩).
//    본 것은 이름·첫 줄·처음 본 날, 안 본 것은 ??? 와 조건(엔딩 JSON 의 hint). 위에 본 수·회차 수·가장 멀리 간 날.
//  - 크레딧: 제목 화면과 엔딩 화면. 출처는 각 CREDITS.md 를 줄인 것이다 (자세한 것은 그 파일들).
//  - 둘 다 일시정지 메뉴와 같은 겹쳐 그리는 창이다 (GameController.PauseScreen.cs 의 Menu). Esc·닫기로 닫는다.
public partial class GameController
{
    Vector2 creditsScroll;

    void OpenEndings() { menu = Menu.Endings; menuAt = Time.unscaledTime; }
    void OpenCredits() { menu = Menu.Credits; menuAt = Time.unscaledTime; creditsScroll = Vector2.zero; }

    // 엔딩 화면으로 바뀌는 순간 기록한다 (OnGUI 의 단계 바뀜에서). 업적도 (Core/Achievements.cs)
    void NoteEnding()
    {
        string id = phase == Phase.BadEnding ? EndingBook.Bad : phase == Phase.Ending ? state.ending : null;
        if (string.IsNullOrEmpty(id)) return;
        EndingBook.Saw(id);
        Achievements.Unlock(Achievements.ForEnding(id));
        bool all = EndingBook.Find(EndingBook.Bad) != null;
        foreach (var e in RunRules.EndingOrder) if (EndingBook.Find(e) == null) all = false;
        if (all) Achievements.Unlock(Achievements.AllEndings);
    }

    void DrawEndings(float W, float H)
    {
        const float cw = 372f, ch = 152f, gx = 16f, gy = 14f;
        float gridW = cw * 3 + gx * 2;
        float x0 = W / 2 - gridW / 2, y0 = 132f;
        var book = EndingBook.Get();

        Ui.Label(new Rect(x0, 36, 500, 40), Lang.T("엔딩 모음"), Ui.St(30, true, TextAnchor.MiddleLeft, true, false), Ui.Text);
        int seen = 0;
        foreach (var id in RunRules.EndingOrder) if (EndingBook.Find(id) != null) seen++;
        if (EndingBook.Find(EndingBook.Bad) != null) seen++;
        string summary = Lang.F("본 엔딩 {0} / {1}", seen, RunRules.EndingOrder.Length + 1) + "   ·   " + Lang.F("회차 {0}", book.runs) +
                         (book.furthest > 0 ? "   ·   " + Lang.F("가장 멀리 간 날 {0}일차", book.furthest) : "");
        Ui.Label(new Rect(x0, 80, gridW - 160, 24), summary, Ui.St(15, false, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        if (Ui.Button(new Rect(x0 + gridW - 124, 40, 124, 36), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) { MenuBack(); return; }
        Ui.HLine(x0, 116, gridW, new Color(1f, 1f, 1f, 0.1f));

        for (int i = 0; i < 9; i++)
        {
            var r = new Rect(x0 + (cw + gx) * (i % 3), y0 + (ch + gy) * (i / 3), cw, ch);
            if (i < RunRules.EndingOrder.Length) DrawEndingCard(r, RunRules.EndingOrder[i], i + 1);
            else DrawEndingCard(r, EndingBook.Bad, 0);
        }
    }

    void DrawEndingCard(Rect r, string id, int n)
    {
        var got = EndingBook.Find(id);
        bool bad = id == EndingBook.Bad;
        EndingData e = null;
        if (!bad) repo.Endings.TryGetValue(id, out e);
        string title = bad ? Lang.T("배드 엔딩") : (e != null ? e.title : id);
        string text = bad ? Lang.T("위험도가 한계에 닿았다. 형광등이 모두 꺼지고, 카운터 앞에 서 있는 것이 누구인지 이제야 알 것 같다.") : (e != null ? e.text : "");
        string hint = bad ? Lang.T("위험도가 한계(10)에 닿으면.") : (e != null ? e.hint : "");
        string tag = bad ? Lang.T("위험도 10") : Lang.F("엔딩 {0}", n);

        Ui.Panel(r, 8f);
        if (got != null) Ui.Box(new Rect(r.x + 1, r.y + 1, 3, r.height - 2), bad ? Ui.A(Ui.Danger, 0.8f) : Ui.A(Ui.Accent, 0.8f), 1.5f);
        var tagSt = Ui.St(12, true, TextAnchor.MiddleLeft, false, false);
        Ui.Label(new Rect(r.x + 18, r.y + 12, r.width - 36, 18), tag, tagSt, got != null ? (bad ? Ui.Danger : Ui.Accent) : Ui.Mute);
        if (got != null)
        {
            Ui.Label(new Rect(r.x + 18, r.y + 32, r.width - 36, 30), title, Ui.St(20, true, TextAnchor.MiddleLeft, true, false), Ui.Text);
            string first = text;
            int nl = first.IndexOf('\n');
            if (nl > 0) first = first.Substring(0, nl);
            Ui.Label(new Rect(r.x + 18, r.y + 66, r.width - 36, 56), first, Ui.St(13), Ui.Dim);
            Ui.Label(new Rect(r.x + 18, r.yMax - 26, r.width - 36, 18), Lang.F("처음 본 날 {0}  ·  {1}회차", EndingBook.DateText(got.date), got.run),
                Ui.St(12, false, TextAnchor.MiddleLeft, false, false), Ui.Mute);
        }
        else
        {
            Ui.Label(new Rect(r.x + 18, r.y + 32, r.width - 36, 30), "???", Ui.St(22, true, TextAnchor.MiddleLeft, true, false), Ui.Mute);
            Ui.Label(new Rect(r.x + 18, r.y + 68, r.width - 36, 70), hint, Ui.St(13), Ui.A(Ui.Dim, 0.8f));
        }
    }

    // ---------------------------------------------------------------- 엔딩 장면 (PLAN_STEAM 6-5, 12-08)
    // 엔딩 화면에 들어오면 StoreWorld.BeginEndingScene 이 엔딩마다의 장면을 세운다 (StoreWorld.Endings.cs).
    // 처음 EndingSceneSec 동안은 장면만(위아래 검은 띠), 그다음 엔딩 글이 옅은 어둠 위로 떠오른다. Enter·Esc·Space·클릭이면 바로 글로.
    // fired·ordinary 는 휴대폰 화면을 덧그린다 (점장 문자, 급여 입금 문자).

    bool EndingScenePlaying { get { return world != null && world.EndingSceneOn && GameTime.Now - phaseAt < StoreWorld.EndingSceneSec; } }

    void StartEndingScene()
    {
        if (world == null || string.IsNullOrEmpty(state.ending)) return;
        world.BeginEndingScene(state.ending, RegularLook("park"), RegularLook("choi"));
        world.SetMood(state.ending == "fired" || state.ending == "receiver" ? null : "morning_birds");
    }

    void SkipEndingScene() { phaseAt = GameTime.Now - StoreWorld.EndingSceneSec; }

    // 엔딩 화면 → 제목: 장면을 거두고 그날 처음 모습으로
    void EndingToTitle()
    {
        if (world != null) { world.ResetDay(); world.SetMood(null); }
        phase = Phase.Title;
    }

    // 단골의 겉모습: 그 npc 의 사람 이벤트 가운데 id 가 가장 앞선 것 (1일차 첫 방문)
    EventData RegularLook(string npc)
    {
        EventData best = null;
        foreach (var e in repo.Events.Values)
            if (e.npc == npc && e.truth == "human" && (best == null || string.CompareOrdinal(e.id, best.id) < 0)) best = e;
        return best;
    }

    void DrawEndingScene(float W, float H, float t)
    {
        var full = new Rect(0, 0, W, H);
        float lb = 78f * Ui.Appear(t, 0.9f);   // 위아래 검은 띠
        Ui.Box(new Rect(0, 0, W, lb), Color.black);
        Ui.Box(new Rect(0, H - lb, W, lb), Color.black);
        float black = 1f - Ui.Appear(t, 1.4f);   // 정산 화면에서 검게 넘어온다
        if (black > 0.001f) Ui.Box(full, new Color(0f, 0f, 0f, black));

        string id = state.ending;
        if (id == "fired" || id == "ordinary")
        {
            float at = id == "fired" ? 1.5f : 2.4f;
            float a = Ui.Appear(t - at, 0.5f) * (1f - Ui.Appear(t - (StoreWorld.EndingSceneSec - 0.5f), 0.5f));
            if (a > 0.001f)
            {
                GUI.color = new Color(1f, 1f, 1f, a);
                EndingPhone(new Rect(W / 2 - 150, H / 2 - 175 + 14f * (1f - a), 300, 350), id, t - at);
                GUI.color = Color.white;
            }
        }
        if (t > 1.6f)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.7f * Ui.Appear(t - 1.6f, 0.6f));
            Ui.Hint(40, H - 50, Lang.T("Enter · 클릭"), Lang.T("넘기기"));
            GUI.color = Color.white;
        }
    }

    // 휴대폰 화면 하나 (DrawHomePhone 과 같은 모양): fired = 점장 문자, ordinary = 급여 입금
    void EndingPhone(Rect r, string id, float t)
    {
        Ui.Box(r, PhoneBezel, 26f);
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.1f), 1f, 26f);
        var s = new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18);
        Ui.Box(s, PhoneScreen, 19f);
        Ui.Label(new Rect(s.x + 16, s.y + 8, 80, 16), id == "fired" ? "10:41" : "09:12", Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.Dim);
        Ui.Label(new Rect(s.xMax - 96, s.y + 8, 80, 16), "LTE  ▮▮▮", Ui.St(11, false, TextAnchor.MiddleRight, false, false), Ui.Mute);
        float x = s.x + 12, w = s.width - 24, y = s.y + 34;
        var bs = Ui.St(14, false, TextAnchor.UpperLeft, false, true);
        if (id == "fired")
        {
            Ui.Label(new Rect(x, y + 4, w, 18), Lang.T("점장"), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
            y += 30f;
            Ui.HLine(x, y, w, new Color(1f, 1f, 1f, 0.07f));
            y += 12f;
            if (t > 0.5f) HomeBubble(x, y, w, Lang.T("미안해요. 오늘부터 안 나와도 돼요."), bs, false, w * 0.8f - 20f);
        }
        else
        {
            if (t > 0.4f) HomeCard(x, y, w, Lang.T("새벽은행"), Lang.F("입금 {0}  {1} 급여", Won(state.money), StoreName), bs);
        }
    }

    // ---------------------------------------------------------------- 크레딧

    // 제목 → 줄들. 줄 앞의 '·' 는 작은 글씨 (출처의 자세한 것)
    static readonly string[][] Credits =
    {
        new[] { Lang.K("만든 곳"), "@company", Lang.K("엔진: Unity") },
        new[] { Lang.K("그림·모델"),
            Lang.K("손님·인물 얼굴, 신분증 사진, 상품 포장 그림: AI 이미지 생성 (RealVisXL V5.0)"),
            Lang.K("·CreativeML OpenRAIL++-M. 실제 인물이 아니다."),
            Lang.K("3D 인물: 신분증 사진으로 만든 형상 (TripoSR, Tripo AI · Stability AI, MIT)"),
            Lang.K("소품 모델: Poly Haven (CC0)"),
            Lang.K("·CCTV, 소화기, 미끄럼 주의 표지판, 우유 상자, 골판지 상자, 의자"),
            Lang.K("바닥·천장·벽·도로·벽돌 재질: ambientCG (CC0)"),
            Lang.K("상품 상표·간판·전단·연출 그림: 이 게임을 위해 만든 것 (실제 상표를 쓰지 않는다)") },
        new[] { Lang.K("소리"),
            Lang.K("발소리·매장 소리·공포 소리 녹음: BigSoundBank (CC0), Internet Archive Red Library: Footsteps 1 (CC0)"),
            Lang.K("·나머지 소리는 게임이 합성한다") },
        new[] { Lang.K("글꼴"), "@fonts" },
        new[] { Lang.K("AI 사용 안내"),
            Lang.K("인물 얼굴과 신분증 사진, 3D 인물, 상품 그림, 일부 연출 그림은 AI 생성 모델로 미리 만든 뒤 다듬었습니다."),
            Lang.K("게임을 하는 동안 AI 로 새로 만드는 것은 없습니다.") },
        new[] { Lang.K("고마운 분들"), Lang.K("플레이해 주셔서 고맙습니다.") },
    };

    void DrawCredits(float W, float H)
    {
        const float pw = 820f;
        float ph = H - 80f;
        var r = new Rect(W / 2 - pw / 2, 40, pw, ph);
        Ui.Panel(r, 10f);
        Ui.Label(new Rect(r.x + 32, r.y + 18, 400, 34), Lang.T("크레딧"), Ui.St(26, true, TextAnchor.MiddleLeft, true, false), Ui.Text);
        if (Ui.Button(new Rect(r.xMax - 152, r.y + 18, 124, 36), Lang.T("닫기"), Ui.Look.Secondary, "Esc")) { MenuBack(); return; }
        Ui.HLine(r.x + 24, r.y + 66, r.width - 48, new Color(1f, 1f, 1f, 0.1f));

        var headSt = Ui.St(15, true, TextAnchor.UpperLeft, false, true);
        var lineSt = Ui.St(15);
        var smallSt = Ui.St(13);
        float tw = r.width - 80;
        // 높이를 먼저 잰다
        float total = 0f;
        foreach (var sec in Credits)
        {
            total += 30f;
            for (int i = 1; i < sec.Length; i++) total += LineHeight(CreditLine(sec[i]), sec[i].StartsWith("·") ? smallSt : lineSt, tw) + 6f;
            total += 18f;
        }
        var view = new Rect(r.x + 40, r.y + 80, r.width - 56, r.height - 96);
        creditsScroll = Ui.BeginScroll(view, creditsScroll, new Rect(0, 0, tw, total));
        float y = 0f;
        foreach (var sec in Credits)
        {
            Ui.Label(new Rect(0, y, tw, 24), Lang.T(sec[0]), headSt, Ui.Accent);
            y += 30f;
            for (int i = 1; i < sec.Length; i++)
            {
                string line = CreditLine(sec[i]);
                if (string.IsNullOrEmpty(line)) continue;
                bool small = sec[i].StartsWith("·");
                var st = small ? smallSt : lineSt;
                float h = LineHeight(line, st, tw - (small ? 16f : 0f));
                Ui.Label(new Rect(small ? 16f : 0f, y, tw - (small ? 16f : 0f), h), line, st, small ? Ui.Mute : Ui.Text);
                y += h + 6f;
            }
            y += 18f;
        }
        Ui.EndScroll();
    }

    static float LineHeight(string s, GUIStyle st, float w) { return string.IsNullOrEmpty(s) ? 0f : Mathf.Max(20f, Ui.Height(s, st, w)); }

    // 크레딧 한 줄: @company 는 플레이어 설정의 회사 이름(DefaultCompany 면 비운다), @fonts 는 지금 쓰는 글꼴
    static string CreditLine(string key)
    {
        if (key == "@company")
            return string.IsNullOrEmpty(Application.companyName) || Application.companyName == "DefaultCompany" ? "" : Application.companyName;
        if (key == "@fonts") return Ui.FontCredit;
        string t = Lang.T(key);   // 표의 열쇠는 '·' 까지 넣은 원문이다
        return t.StartsWith("·") ? t.Substring(1) : t;
    }
}
