using UnityEngine;

// 포스기 화면과 계산대 위 물건 찍기 (그리기·입력). 계산 규칙은 Core/GameController.Register.cs.
// 포스기 화면은 왼쪽 위(신분증·진열장·지폐 창과 같은 자리)에 뜨고, 그 창들이 열리면 잠깐 숨는다.
// 계산대 위 물건은 가운데에 보이고(정면에선 넓은 대화창 밑이라도 눌러 찍는다, 12-08), Q(계산대 보기)로 고개를 숙이면 크게 보인다. 찍을 물건에 마우스를 올리면 테두리가 생긴다.
public partial class GameController
{
    const float PosW = 400f;
    Rect posRect, obsRect;         // 이번 프레임에 그린 패널 (그 위를 누르면 물건을 찍지 않는다)
    bool dialogWide;               // 대화창이 넓게 그려졌다 (정면): 그 밑의 계산대 물건도 눌러 찍는다

    // 1일차 화면 덜기 (12-08, PLAN_RELEASE 3-2): 첫날은 처음 필요한 때 단추·안내를 보인다. 키는 처음부터 다 된다.
    //  - 신분증 요청: 그날 처음 술·담배를 사거나 미성년자인 손님부터 (그 뒤로는 그날 내내)
    //  - 말 걸기, 조작 안내 'C CCTV 보기': 2일차부터 (첫날은 단골 질문·CCTV 단서가 없다)
    bool idToolSeen;
    bool FirstDayLean { get { return state != null && state.day < RunRules.FullCounterUiFromDay; } }
    bool ShowIdTool
    {
        get
        {
            if (!FirstDayLean || idToolSeen) return true;
            if (current != null && (current.minor || RunRules.HasRestricted(current))) idToolSeen = true;
            return idToolSeen;
        }
    }

    CounterCamera CounterCam { get { return Camera.main != null ? Camera.main.GetComponent<CounterCamera>() : null; } }

    void ToggleCounterView()
    {
        var cam = CounterCam;
        if (cam == null) return;
        if (cam.LookingDown) cam.LookAt(0f, HasGoods || Delivering ? CounterCamera.ServePitch : 0f);
        else cam.LookAt(0f, CounterCamera.CounterPitch);
    }

    // 물건을 든 손님이 계산대 앞에 서면 응대 시점으로 (얼굴과 계산대 위 물건이 같이 보인다, 12-16).
    // 플레이어가 다른 쪽을 보고 있거나 CCTV 를 당겨 보고 있으면 건드리지 않는다.
    void ServeView()
    {
        var cam = world != null ? CounterCam : null;
        if (cam == null || cam.locked || cam.Zoomed || !cam.enabled) return;
        if (!(HasGoods || Delivering) || !cam.NearFront) return;
        cam.LookAt(0f, CounterCamera.ServePitch);
    }

    // CCTV 보기 (C, 12-08): 계산대 왼쪽 모니터를 당겨 본다. 다시 누르면 정면으로
    void ToggleCctvView()
    {
        var cam = CounterCam;
        Vector3 c;
        if (cam == null || cam.locked || world == null || !world.CctvScreenCenter(out c)) return;
        if (cam.Zoomed) cam.LookAt(0f, 0f);
        else cam.LookAtCctv(c);
    }

    // 계산대 위 물건을 찍을 수 있는 때
    bool CanScan { get { return phase == Phase.Event && arrived && HasGoods && !notesOpen && !rackOpen && !cardOpen && !billsOpen; } }

    void DrawRegister(float W)
    {
        posRect = new Rect();
        if (!HasGoods || !arrived || rackOpen || cardOpen || billsOpen || phoneOpen) return;
        const float x = 40f, y = 86f;
        float maxH = DialogY - 26f - y;
        var bezel = new Color(0.075f, 0.08f, 0.09f, 0.97f);
        var screen = new Color(0.035f, 0.075f, 0.12f, 0.97f);
        var ink = new Color(0.86f, 0.93f, 1f);
        var soft = new Color(0.55f, 0.66f, 0.78f);
        var lineSt = Ui.St(15, false, TextAnchor.MiddleLeft, false, false);
        var numSt = Ui.St(15, false, TextAnchor.MiddleRight, false, false);
        var smallSt = Ui.St(12, true, TextAnchor.MiddleLeft, false, false);

        int rows = posLines.Count;
        const float rowH = 24f;
        bool cash = IsCash(current.payment);
        bool chipRow = transitOpen || world == null;   // 단추 줄: 교통카드 충전, 3D 가 없을 때 '다음 물건 찍기'
        // 1일차 첫 손님의 첫 물건을 찍으면 한 번만: 포스기 쓰는 법 (PLAN_POLISH 3-1). 묻기 단추 아래에 붙인다.
        // 패널은 대화창 위까지만 자랄 수 있어 메모 자리만큼 품목 줄을 줄인다 (720p 기준 두 줄, 새로 찍은 것이 보인다).
        // 188 = 테두리·머리줄·합계·남은 물건·단추 줄까지의 높이 (품목 줄 제외, 단추 줄이 없으면 42 덜), 메모 98 = 사이 10 + 메모 82 + 아래 6
        bool guide = posGuide && !transitOpen;
        const float guideH = 98f;
        float baseH = chipRow ? 188f : 146f;
        int maxRows = guide ? Mathf.Clamp(Mathf.FloorToInt((maxH - baseH - guideH) / rowH), 1, 3) : 6;
        float listH = Mathf.Clamp(rows, 1, maxRows) * rowH;
        float h = guide
            ? Mathf.Min(maxH, baseH + listH + guideH)
            : Mathf.Min(maxH, 52f + 26f + listH + 14f + 46f + 30f + (chipRow ? 50f : 8f) + (transitOpen ? 40f : 0f));
        var r = new Rect(x, y, PosW, h);
        posRect = r;

        Ui.Shadow(r, 16f, new Color(0f, 0f, 0f, 0.55f), 6f);
        Ui.Box(r, bezel, 10f);
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.08f), 1f, 10f);
        var s = new Rect(r.x + 10, r.y + 10, r.width - 20, r.height - 20);
        Ui.Box(s, screen, 4f);
        Ui.FadeDown(new Rect(s.x, s.y, s.width, 60), new Color(1f, 1f, 1f, 0.035f));

        // 머리 줄: 포스 번호, 시계 (clock_off 손님은 벽시계와 다르다)
        Ui.Box(new Rect(s.x, s.y, s.width, 30), new Color(0.10f, 0.22f, 0.36f, 0.95f), new Vector4(4f, 4f, 0f, 0f));
        Ui.Label(new Rect(s.x + 12, s.y, 200, 30), Lang.T("POS 01  ·  판매"), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), ink);
        Ui.Label(new Rect(s.xMax - 132, s.y, 120, 30), PosClock(), Ui.St(16, true, TextAnchor.MiddleRight, false, false), ink);

        // 품목
        float ly = s.y + 36;
        Ui.Label(new Rect(s.x + 12, ly, 180, 18), Lang.T("상품"), smallSt, soft);
        Ui.Label(new Rect(s.xMax - 170, ly, 60, 18), Lang.T("수량"), Ui.St(12, true, TextAnchor.MiddleRight, false, false), soft);
        Ui.Label(new Rect(s.xMax - 100, ly, 88, 18), Lang.T("금액"), Ui.St(12, true, TextAnchor.MiddleRight, false, false), soft);
        ly += 20;
        Ui.HLine(s.x + 10, ly, s.width - 20, new Color(1f, 1f, 1f, 0.12f));
        ly += 4;
        // 넘치면 마지막 여섯 줄만 (새로 찍은 것이 보이게)
        int first = Mathf.Max(0, posLines.Count - maxRows);
        if (posLines.Count == 0)
            Ui.Label(new Rect(s.x + 12, ly, s.width - 24, rowH), Lang.T("찍은 상품이 없습니다"), lineSt, soft);
        for (int i = first; i < posLines.Count; i++)
        {
            var l = posLines[i];
            bool fresh = i == posLines.Count - 1 && GameTime.Now - posMessageAt < 0.6f;
            if (fresh) Ui.Box(new Rect(s.x + 4, ly, s.width - 8, rowH), new Color(0.3f, 0.6f, 1f, 0.18f), 2f);
            float nx = s.x + 12;
            Ui.Label(new Rect(nx, ly, 190, rowH), l.name, lineSt, ink);
            if (!string.IsNullOrEmpty(l.tag) && Lang.Ko(l.tag) != "봉투")
            {
                float tw = Ui.Width(l.name, lineSt) + 8f;
                var badge = new Rect(nx + Mathf.Min(tw, 180f), ly + 4, Ui.Width(l.tag, smallSt) + 12f, rowH - 8);
                var bc = Lang.Ko(l.tag) == "증정" ? new Color(0.35f, 0.75f, 0.55f) : new Color(0.95f, 0.45f, 0.35f);
                Ui.Box(badge, Ui.A(bc, 0.25f), 3f);
                Ui.Label(new Rect(badge.x + 6, badge.y, badge.width, badge.height), l.tag, smallSt, bc);
            }
            Ui.Label(new Rect(s.xMax - 150, ly, 40, rowH), l.qty.ToString(), numSt, ink);
            Ui.Label(new Rect(s.xMax - 110, ly, 98, rowH), Won(l.Sum), numSt, l.price == 0 && Lang.Ko(l.tag) != "증정" ? new Color(1f, 0.85f, 0.5f) : ink);
            ly += rowH;
        }
        ly = Mathf.Max(ly, s.y + 60 + listH) + 6;
        Ui.HLine(s.x + 10, ly, s.width - 20, new Color(1f, 1f, 1f, 0.18f));
        ly += 6;
        Ui.Label(new Rect(s.x + 12, ly, 120, 34), Lang.T("합계"), Ui.St(15, true, TextAnchor.MiddleLeft, false, false), soft);
        Ui.Label(new Rect(s.x + 60, ly, 120, 34), cash ? Lang.T("현금") : Lang.T("카드"), Ui.St(13, false, TextAnchor.MiddleLeft, false, false), soft);
        Ui.Label(new Rect(s.xMax - 212, ly, 200, 34), Won(PosTotal()), Ui.St(24, true, TextAnchor.MiddleRight, false, false), Color.white);
        ly += 38;

        // 남은 물건 / 방금 찍은 것
        int left = world != null ? world.Unscanned : FallbackUnits() - posFallbackScanned;
        string status;
        Color sc;
        if (left > 0) { status = Lang.F("남은 물건 {0}개  ·  계산대 위 물건을 눌러 찍으세요", left); sc = Ui.A(Ui.Accent, 0.6f + 0.4f * Ui.Pulse(4f)); }
        else if (cigWant >= 0 && !cigFetched) { status = Lang.T("담배를 꺼내 건네면 계산대에 놓입니다"); sc = Ui.Accent; }
        else { status = Lang.T("모두 찍었습니다  ·  계산할 수 있습니다"); sc = Ui.Calm; }
        Ui.Label(new Rect(s.x + 12, ly, s.width - 24, 22), status, Ui.St(13, true, TextAnchor.MiddleLeft, false, false), sc);
        ly += 26;
        if (guide) DrawPosGuide(new Rect(s.x + 8, ly + (chipRow ? 42 : 0), s.width - 16, 82f));   // 단추 줄(높이 32) 아래 10

        // 단추 줄 (최종 판단이 아니다)
        float bx = s.x + 10;
        bool Chip(string text, bool done)
        {
            var cs = Ui.St(14, true, TextAnchor.MiddleCenter, false, false);
            float w = Ui.Width(text, cs) + 26f;
            if (bx + w > s.xMax - 6) return false;
            GUI.enabled = !done;
            bool hit = Ui.Button(new Rect(bx, ly, w, 32), text, Ui.Look.Secondary);
            GUI.enabled = true;
            bx += w + 6f;
            return hit;
        }
        // 교통카드 충전 (손님 부탁): 금액을 직접 넣는다. 숫자 키로도 넣는다.
        if (transitOpen && Request != null)
        {
            var box = new Rect(s.x + 10, ly, s.width - 20, 34);
            Ui.Box(box, new Color(0f, 0f, 0f, 0.35f), 4f);
            Ui.Outline(box, Ui.A(Ui.Accent, 0.55f + 0.45f * Ui.Pulse(3f)), 1.5f, 4f);
            Ui.Label(new Rect(box.x + 12, box.y, 160, 34), Lang.T("교통카드 충전 금액"), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), soft);
            bool caret = Mathf.Repeat(GameTime.Now, 1f) < 0.55f;
            string amt = transitInput.Length > 0 ? Won(TransitAmount()) : Lang.T("0원");
            Ui.Label(new Rect(box.xMax - 222, box.y, 200, 34), amt, Ui.St(20, true, TextAnchor.MiddleRight, false, false), transitInput.Length > 0 ? Color.white : soft);
            if (caret) Ui.Box(new Rect(box.xMax - 18, box.y + 8, 2, 18), Ui.Accent);
            ly += 40;
            if (Chip(Lang.T("+1천"), false)) TransitAdd(1000);
            if (Chip(Lang.T("+5천"), false)) TransitAdd(5000);
            if (Chip(Lang.T("+1만"), false)) TransitAdd(10000);
            if (Chip(Lang.T("정정"), transitInput.Length == 0)) transitInput = "";
            if (Chip(Lang.T("충전"), TransitAmount() <= 0)) ConfirmTransit();
            return;
        }
        if (world == null && left > 0 && Chip(Lang.T("다음 물건 찍기"), false)) ScanItem(0);
    }

    // 포스기 쓰는 법 (1일차 첫 손님 한 번만). 하은이 포스기 테두리에 붙여 둔 메모처럼 보인다. 손님이 나가면 사라진다.
    void DrawPosGuide(Rect r)
    {
        var ink = new Color(0.12f, 0.17f, 0.38f);
        Ui.Box(r, new Color(0.97f, 0.88f, 0.52f), 3f);
        Ui.Grain(r, new Color(0.55f, 0.42f, 0.10f, 0.14f));
        Ui.Tape(new Rect(r.xMax - 64, r.y - 6, 52, 14), 4f);
        Ui.Label(new Rect(r.x + 12, r.y + 5, r.width - 24, 16), Lang.T("포스기 쓰는 법 · 하은"), Ui.St(12, true, TextAnchor.UpperLeft, false, false), Ui.A(Ui.Ink, 0.6f));
        string[] lines =
        {
            Lang.T("① 계산대 위 물건을 하나씩 눌러 다 찍기"),
            Lang.T("② 수칙에 걸리는 손님이면 계산하지 말고 수칙대로"),
            Lang.T("③ 다 됐으면 오른쪽 아래 「계산해 주기」"),
        };
        var st = Ui.St(14, false, TextAnchor.UpperLeft, false, false);
        float y = r.y + 22;
        foreach (var l in lines) { Ui.Label(new Rect(r.x + 12, y, r.width - 20, 20), l, st, ink); y += 19f; }
    }

    // 계산대 위 물건: 마우스를 올리면 테두리, 누르면 찍는다. UI 패널 위는 제외.
    void CounterPicking()
    {
        bool boxes = CanCount;   // 물류 입고: 상자를 눌러 센다 (UI/GameController.InvoiceScreen.cs)
        if (world == null || (!CanScan && !boxes) || !Ui.Interactive) return;
        var e = Event.current;
        if (e.type != EventType.Repaint && e.type != EventType.MouseDown) return;
        var mouse = e.mousePosition;
        if (OverPanels(mouse)) return;
        Rect px;
        int i = boxes ? world.PickBox(mouse, out px) : world.PickCounterItem(mouse, out px);
        if (i < 0) return;
        if (e.type == EventType.Repaint)
        {
            var v = new Rect(px.x / Ui.S, px.y / Ui.S, px.width / Ui.S, px.height / Ui.S);
            var pad = new Rect(v.x - 5, v.y - 5, v.width + 10, v.height + 10);
            Ui.Outline(pad, Ui.A(Ui.Accent, 0.65f + 0.35f * Ui.Pulse(6f)), 2f, 5f);
            var st = Ui.St(13, true, TextAnchor.MiddleCenter, false, false);
            var tag = new Rect(pad.center.x - 34, pad.y - 26, 68, 22);
            Ui.Box(tag, new Color(0f, 0f, 0f, 0.7f), 11f);
            Ui.Label(tag, boxes ? Lang.T("세기") : Lang.T("찍기"), st, Ui.Accent);
        }
        else if (e.button == 0)
        {
            e.Use();
            if (boxes) CountBox(i); else ScanItem(i);
        }
    }

    bool OverPanels(Vector2 px)
    {
        var v = new Vector2(px.x / Ui.S, px.y / Ui.S);
        float W = Ui.W;
        if (posRect.width > 0 && posRect.Contains(v)) return true;
        if (obsRect.width > 0 && obsRect.Contains(v)) return true;
        if (phoneOpen && phoneRect.width > 0 && phoneRect.Contains(v)) return true;
        if ((dialogRect.Contains(v) && !dialogWide) || choiceRect.Contains(v) || v.y >= ToolY - 8f) return true;   // 대화창·판단 버튼·도구 줄 (가운데 계산대 위는 열어 둔다)
        if (v.y < 74f && (v.x < 600f || v.x > W - 240f)) return true;           // 위쪽 정보·수칙 노트 버튼
        return false;
    }
}
