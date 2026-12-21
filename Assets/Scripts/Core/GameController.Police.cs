using System.Collections.Generic;
using UnityEngine;

// 윤 간호사 실종과 5일차 경찰 (12-07). 이야기뿐이다: 손님 수·엔딩·급여·위험도와 상관없다 (RunRules.IsVisitor).
//  - 진짜 윤 간호사는 1~4일차에만 온다 (RunRules.YoonLastDay). 마지막으로 다녀간 밤, 그녀가 나가면 조금 뒤 어두운 사람이
//    유리 앞을 지나 같은 쪽으로 걸어간다 (YoonLeavesLast → StoreWorld.FollowLeaving).
//  - 5일차 PoliceAfter 이후 첫 슬롯(물류 입고 자리가 아닌 것) 바로 앞에 경찰관이 들어와 그녀에 대해 묻는다.
//    경찰은 이번 회차의 실제 기록과 내 대답을 맞춰 본다: 마지막으로 온 밤(NpcMemory yoon), 그날 들고 온 것·계산해 줬는지,
//    그 뒤에 온 '윤 간호사'(위장 단골, 회차 배치), 건넨 것(GameState.yoon_gift → 그녀 휴대폰의 마지막 메모).
//  - 말은 한 줄씩 (앞 줄이 다 찍히고 잠깐 뒤) 나온다. 물을 때는 오른쪽 판단 자리에 대답 단추가 뜬다 (숫자 키로도).
//    다 묻고 나면 판단 자리에 '명함 받고 배웅하기' 하나. 나가서 출입문 옆 유리에 실종 전단을 붙인다 (6·7일차에도 붙어 있다).
//  - 실종 뒤(5~7일차)에 오는 '윤 간호사'는 위장 단골뿐이다 (조용히 거절이 정답, 수칙 R05).
public partial class GameController
{
    const float PoliceGap = 0.85f;      // 앞 줄이 다 찍힌 뒤 다음 줄까지
    const int PoliceDoneStage = 5;

    EventData policeToday;
    int policeAt = -1;                  // 이 슬롯 바로 앞에 들어온다
    bool policeDone;
    readonly List<string> policeSay = new List<string>();   // 아직 하지 않은 말 ("@" 로 시작하면 3D 동작)
    float policeNextAt;
    string[] policeOptions;             // 지금 고를 대답 (말이 다 나온 뒤에 뜬다)
    int[] policeDayOpts;                // 1단계 대답마다 가리키는 날 (-1 = 기억 안 남)
    string[] policeItemOpts;            // 2단계 대답마다 물건 글 (null = 안 팔았다)
    int policeStage;
    bool policeFakeTold;                // 실종 뒤에 온 '윤 간호사' 얘기가 이미 나왔다
    bool policePhoto;                   // 계산대에 사진이 놓였다
    int policeLast;                     // 진짜 윤 간호사가 마지막으로 온 날
    string policeItems;                 // 그날 들고 온 것
    bool policeSold;                    // 그날 계산해 줬다
    readonly List<int> policeReal = new List<int>();   // 진짜가 온 날 (policeLast 까지)
    readonly List<int> policeFake = new List<int>();   // 위장한 것이 '윤 간호사'로 온 날 (오늘 경찰보다 먼저 온 것 포함)

    bool Policing { get { return current != null && RunRules.IsPolice(current); } }
    // 방금 넣은 줄까지 다 찍혔다 (typedAt·typedCount 는 화면이 센다: UI/GameController.Screens.cs)
    bool PoliceTyped { get { return log.Count == typedCount && (log.Count == 0 || Ui.TypedDone(log[log.Count - 1], GameTime.Now - typedAt)); } }
    // 아직 말하거나 묻는 중: 판단 단추를 숨긴다
    bool PoliceBusy { get { return Policing && (!arrived || policeStage < PoliceDoneStage || policeSay.Count > 0 || !PoliceTyped); } }
    bool PoliceAsking { get { return Policing && arrived && policeOptions != null && policeSay.Count == 0 && PoliceTyped; } }
    // 봇·로그용
    public string[] PoliceChoices { get { return PoliceAsking ? policeOptions : null; } }

    // StartDay 에서 (PlanQueue 보다 먼저: 경찰 바로 앞 손님 뒤에는 줄을 세우지 않는다). 물류 입고(DeliveryStartDay) 다음에.
    void PoliceStartDay()
    {
        policeToday = null;
        policeAt = -1;
        policeDone = false;
        PoliceReset();
        if (world != null) world.YoonPoster = YoonPosterName();
        if (state.day != RunRules.PoliceDay || day.slots == null) return;
        policeToday = repo.Get(RunRules.PoliceEvent);
        if (policeToday == null) return;
        for (int i = 0; i < day.slots.Length; i++)
            if (string.CompareOrdinal(day.slots[i].time ?? "", RunRules.PoliceAfter) >= 0 && !(deliveryToday != null && i == deliveryAt)) { policeAt = i; break; }
        if (policeAt < 0) policeToday = null;
    }

    // world.ResetDay 뒤에: 6·7일차에는 하루 시작부터 출입문 옆에 전단이 붙어 있다
    void PoliceDayWorld()
    {
        if (world != null && state.day > RunRules.PoliceDay) world.ShowYoonPoster();
    }

    // 실종 전단 그림 (Resources/Posters/missing_yoon_3·4: 마지막으로 온 날마다 실종 일시가 다르다). 아직 실종 전이면 null.
    string YoonPosterName()
    {
        if (state.day < RunRules.PoliceDay) return null;
        int last = YoonLastSeen();
        return "missing_yoon_" + Mathf.Clamp(last, 3, RunRules.YoonLastDay);
    }

    // 진짜 윤 간호사를 마지막으로 본 날 (만나서 판단한 기록이 먼저, 없으면 회차 배치)
    int YoonLastSeen()
    {
        var m = state.MemoryOf("yoon");
        if (m != null && m.day > 0 && m.day <= RunRules.YoonLastDay) return m.day;
        int last = 0;
        foreach (var p in state.plan)
        {
            if (p == null || p.customers == null || p.day > RunRules.YoonLastDay) continue;
            foreach (var id in p.customers)
            {
                var e = repo.Get(id);
                if (e != null && e.npc == "yoon" && e.truth == "human") last = Mathf.Max(last, p.day);
            }
        }
        return last > 0 ? last : RunRules.YoonLastDay;
    }

    // Choose 에서: 진짜 윤 간호사가 이번 회차에 마지막으로 다녀가는 참이다 (이 뒤로 회차 배치에 진짜가 없다)
    bool YoonLeavesLast(EventData e)
    {
        if (e == null || e.npc != "yoon" || e.truth != "human" || state.day > RunRules.YoonLastDay) return false;
        foreach (var p in state.plan)
        {
            if (p == null || p.customers == null || p.day <= state.day) continue;
            foreach (var id in p.customers)
            {
                var o = repo.Get(id);
                if (o != null && o.npc == "yoon" && o.truth == "human") return false;
            }
        }
        return true;
    }

    // 그녀의 인사 다음 줄에 (말과 행동을 한 줄에 잇지 않는다)
    static string YoonFollowedLine { get { return Lang.T("\n(그녀가 나간 뒤, 누가 유리 앞을 지나 그녀 쪽으로 따라간다.)"); } }

    // AdvanceSlot 에서: 이 슬롯 앞에 경찰이 들어올 차례면 시작한다 (슬롯은 그대로 남는다)
    bool PoliceNow(Slot slot)
    {
        if (!PoliceBefore(slotIndex)) return false;
        policeDone = true;
        slotIndex--;
        PoliceReset();
        PoliceFacts();
        BeginEvent(policeToday, MinutesBefore(slot.time, 12));
        MessengerOn("police");
        return true;
    }

    // index 번 슬롯 앞에 아직 오지 않은 경찰이 들어오는지
    bool PoliceBefore(int index) { return !policeDone && policeToday != null && policeAt >= 0 && index >= policeAt; }

    void PoliceReset()
    {
        policeSay.Clear();
        policeOptions = null;
        policeDayOpts = null;
        policeItemOpts = null;
        policeStage = 0;
        policeFakeTold = false;
        policePhoto = false;
        policeNextAt = 0f;
    }

    // 이번 회차에 윤 간호사가 온 날들 (진짜·위장)과 마지막으로 온 날의 기록
    void PoliceFacts()
    {
        policeReal.Clear();
        policeFake.Clear();
        var m = state.MemoryOf("yoon");
        policeLast = YoonLastSeen();
        EventData lastEv = null;
        foreach (var p in state.plan)
        {
            if (p == null || p.customers == null || p.day >= state.day) continue;
            foreach (var id in p.customers)
            {
                var e = repo.Get(id);
                if (e == null || e.npc != "yoon") continue;
                if (e.truth == "human")
                {
                    if (p.day > policeLast) continue;   // 줄 서 있다 그냥 나가서 못 본 날
                    if (!policeReal.Contains(p.day)) policeReal.Add(p.day);
                    if (p.day == policeLast) lastEv = e;
                }
                else if (!policeFake.Contains(p.day)) policeFake.Add(p.day);
            }
        }
        foreach (var r in records)   // 오늘 경찰보다 먼저 온 '윤 간호사'
            if (r.ev != null && r.ev.npc == "yoon" && r.ev.truth == "mimic" && !policeFake.Contains(state.day)) policeFake.Add(state.day);
        if (!policeReal.Contains(policeLast)) policeReal.Add(policeLast);
        policeReal.Sort();
        policeFake.Sort();
        if (m != null && m.day == policeLast) { policeItems = m.items; policeSold = m.sold; }
        else { policeItems = lastEv != null ? RunTracker.ItemText(lastEv.items) : ""; policeSold = false; }
    }

    // Update 의 손님 도착에서
    void PoliceArrive()
    {
        PoliceReset();
        PoliceLines(Lang.T("늦은 시간에 죄송합니다. 새벽시장 지구대 경위 강태준입니다."),
            "@photo",
            Lang.T("(병원 출입증 사진을 계산대에 내려놓는다. …윤 간호사다.)"),
            Lang.T("이분 아시죠? 길 건너 병원 응급실 간호사, 윤서연 씨."));
        PoliceAsk(Lang.T("네. 자주 오시는 분이에요."), Lang.T("…잘 모르겠는데요."));
    }

    // Update 에서: 기다리는 말을 한 줄씩
    void UpdatePolice()
    {
        if (!Policing || !arrived || policeSay.Count == 0) return;
        if (!PoliceTyped) { policeNextAt = GameTime.Now + PoliceGap; return; }
        if (GameTime.Now < policeNextAt) return;
        string s = policeSay[0];
        policeSay.RemoveAt(0);
        if (s.StartsWith("@"))
        {
            switch (s)
            {
                case "@photo": policePhoto = true; break;
                case "@look": if (world != null) world.PoliceLook(true); break;
                case "@unlook": if (world != null) world.PoliceLook(false); break;
            }
            policeNextAt = GameTime.Now + (s == "@look" ? 0.6f : 0f);
            return;
        }
        log.Add(s);
        policeNextAt = GameTime.Now + PoliceGap;
    }

    // Enter: 줄이 다 찍혀 있으면 기다리지 않고 다음 줄로 (찍히는 중이면 먼저 다 찍기만 한다)
    void PoliceHurry() { if (Policing && PoliceTyped) policeNextAt = 0f; }

    void PoliceLines(params string[] lines) { policeSay.AddRange(lines); }
    void PoliceAsk(params string[] options) { policeOptions = options; }

    // 대답 단추 (숫자 키로도)
    void PoliceAnswer(int i)
    {
        if (!PoliceAsking || i < 0 || i >= policeOptions.Length) return;
        var opts = policeOptions;
        policeOptions = null;
        log.Add("(" + opts[i] + ")");
        switch (policeStage)
        {
            case 0: PoliceKnows(i == 0); break;
            case 1: PoliceLastSeen(policeDayOpts != null && i < policeDayOpts.Length ? policeDayOpts[i] : -1); break;
            case 2: PoliceBought(policeItemOpts != null && i < policeItemOpts.Length ? policeItemOpts[i] : null); break;
            case 3: PoliceCameBack(i == 1); break;
        }
    }

    // 끝내 대답하지 않았다 (GameController.Idle.cs): 경찰이 알아서 넘어간다
    void PoliceSilence()
    {
        if (!PoliceAsking) return;
        policeOptions = null;
        log.Add(Lang.T("(나는 대답하지 않았다.)"));
        switch (policeStage)
        {
            case 0: PoliceKnows(false); break;
            case 1: PoliceLastSeen(-1); break;
            case 2: PoliceLines(Lang.T("(수첩에 무언가 적는다.)")); PoliceStrange(); break;
            case 3: PoliceCameBack(false); break;
        }
    }

    // 0단계: 아는 사람이냐
    void PoliceKnows(bool yes)
    {
        if (yes) PoliceLines(Lang.T("(경찰이 고개를 끄덕인다.) 야간 근무 쉬는 시간마다 꼭 여기 들렀다더라고요. 이 시간에요."));
        else PoliceLines(Lang.T("(경찰이 잠깐 나를 본다.)"), Lang.T("…병원 사람들 말로는 거의 매일 여기 들렀다던데요. 꼭 이 시간에요."));
        PoliceLines(Lang.F("{0}부터 연락이 안 됩니다. 병원에서 실종 신고가 들어왔어요.", Rel(policeLast)));
        policeStage = 1;
        PoliceLines(Lang.T("마지막으로 보신 게 언제예요?"));
        var opts = new List<string>();
        var days = new List<int>();
        for (int d = state.day - 1; d >= Mathf.Max(1, state.day - 3); d--)
        {
            opts.Add(Lang.F("{0} ({1}일차)", Upper(Rel(d)), d));   // 단추 글은 대문자로 시작 (영어 'Last night (Day 4)', 한국어는 그대로)
            days.Add(d);
        }
        opts.Add(Lang.T("아까요. 오늘 밤에."));
        days.Add(state.day);
        opts.Add(Lang.T("기억이 안 나요."));
        days.Add(-1);
        policeDayOpts = days.ToArray();
        PoliceAsk(opts.ToArray());
    }

    // 1단계: 마지막으로 본 날
    void PoliceLastSeen(int c)
    {
        int L = policeLast;
        bool fake = policeFake.Contains(c);
        if (c < 0)
        {
            PoliceLines(Lang.T("(수첩에 무언가 적는다.)"), Lang.T("…거의 매일 보던 사람인데요."),
                Lang.F("마지막은 {0}{1}{2}", Rel(L), Josa(Rel(L), Lang.T("이에요."), Lang.T("예요.")), (policeSold ? Lang.T(" 카드 내역이 거기서 끝나요.") : Lang.T(" 동료한테 보낸 문자가 마지막이고요."))));
        }
        else if (c == L)
        {
            if (policeSold) PoliceLines(Lang.F("(경찰이 수첩을 넘긴다.) 맞아요. 카드 내역도 {0}, 여기서 끝나요.", Rel(L)));
            else PoliceLines(Lang.T("(경찰이 수첩을 넘긴다.) 맞아요. 결제는 없지만요."), Lang.T("그날 동료한테 '편의점 잠깐 다녀올게'라고 문자를 보냈어요."));
        }
        else if (c > L && fake)
        {
            policeFakeTold = true;
            PoliceLines(Lang.T("(경찰의 펜이 멈춘다.)"),
                Lang.F("{0} …그럴 리가 없어요.", Rel(c) + Josa(Rel(c), Lang.T("이요?"), Lang.T("요?"))),
                Lang.F("윤서연 씨 휴대폰은 {0}부터 꺼져 있어요. 병원에도 집에도 안 돌아왔고요.", Rel(L)),
                Lang.T("(경찰이 나를 똑바로 본다.)"),
                Lang.T("…그날 여기 온 사람이, 윤서연 씨였어요?"),
                Lang.T("(경찰이 수첩으로 눈을 내린다.) …그건 다시 여쭐게요."));
        }
        else if (c > L)
        {
            PoliceLines(Lang.T("(경찰의 펜이 멈춘다.)"), Lang.F("{0} 그분 휴대폰은 {1}부터 꺼져 있어요.", Rel(c) + Josa(Rel(c), Lang.T("이요?"), Lang.T("요?")), Rel(L)));
            if (c == state.day) PoliceLines(Lang.T("(경찰이 출입문 쪽을 돌아본다. 아무도 없다.)"));
            PoliceLines(Lang.T("(수첩에 무언가 적는다.)"), Lang.T("…착각하셨겠죠. 그날은 이 가게에 그분 기록이 없어요."));
        }
        else if (policeReal.Contains(c) || fake)
            PoliceLines(Lang.F("(경찰이 수첩을 넘긴다.) 그 뒤로도 한 번 더 왔어요. {0}에요.", Rel(L)));
        else
            PoliceLines(Lang.T("그날은 이 가게 기록이 없는데요."), Lang.T("(수첩에 무언가 적는다.)"), Lang.F("마지막은 {0}{1}", Rel(L), Josa(Rel(L), Lang.T("이에요."), Lang.T("예요."))));

        if (string.IsNullOrEmpty(policeItems)) { PoliceStrange(); return; }
        policeStage = 2;
        PoliceLines(Lang.F("{0} 뭘 들고 왔는지 기억나세요?", Rel(L)));
        // 그날 것 하나와 다른 날 그녀가 사던 것 둘 (같은 글은 빼고), 그리고 '안 팔았다'
        var pool = new List<string>();
        foreach (var e in repo.Events.Values)
        {
            if (e == null || e.npc != "yoon" || e.truth != "human") continue;
            string t = RunTracker.ItemText(e.items);
            if (!string.IsNullOrEmpty(t) && t != policeItems && !pool.Contains(t)) pool.Add(t);
        }
        pool.Sort(System.StringComparer.Ordinal);
        var rng = new System.Random(state.rackSeed * 17 + state.day);
        var items = new List<string> { policeItems };
        while (items.Count < 3 && pool.Count > 0)
        {
            int k = rng.Next(pool.Count);
            items.Add(pool[k]);
            pool.RemoveAt(k);
        }
        for (int i = items.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = items[i]; items[i] = items[j]; items[j] = t; }
        var opts = new List<string>(items);
        opts.Add(Lang.T("그날은 안 팔았어요."));
        items.Add(null);
        policeItemOpts = items.ToArray();
        PoliceAsk(opts.ToArray());
    }

    // 2단계: 그날 들고 온 것
    void PoliceBought(string pick)
    {
        string items = policeItems;
        if (policeSold)
        {
            if (pick == items) PoliceLines(Lang.F("(경찰이 수첩을 넘긴다.) 카드 내역하고 똑같네요. {0}.", items), Lang.T("그게 그분이 마지막으로 산 거예요."));
            else if (pick == null) PoliceLines(Lang.F("(경찰이 고개를 든다.) 판 기록이 있는데요. {0}.", items), Lang.T("…계산해 준 게 그쪽 맞죠?"));
            else PoliceLines(Lang.F("(경찰이 수첩을 본다.) 아뇨. 카드 내역엔 {0}{1}", items, Josa(items, Lang.T("이에요."), Lang.T("예요."))), Lang.T("(수첩에 무언가 적는다.)"));
        }
        else
        {
            if (pick == null) PoliceLines(Lang.T("(경찰이 고개를 끄덕인다.) 결제 기록이 없더라고요."), Lang.T("…왜 안 파셨어요?"),
                                  Lang.T("(대답을 기다리지 않는다.) 그분을 마지막으로 본 사람이 여기 알바생이에요."));
            else PoliceLines(Lang.T("(경찰이 수첩을 본다.) 그날 결제 기록은 없는데요."), Lang.T("그걸 들고 오긴 했어요? …계산은 안 해 주셨고요."), Lang.T("(수첩에 무언가 적는다.)"));
        }
        PoliceStrange();
    }

    // 3단계: 나가는 것이 찍히지 않았다. 그녀의 마지막 메모. 그 뒤로 다시 왔느냐
    void PoliceStrange()
    {
        policeStage = 3;
        int L = policeLast;
        PoliceLines(Lang.T("근데 이상한 게 하나 있어요."),
            Lang.F("{0}, 입구 카메라에 그분이 들어오는 건 찍혔는데—", Rel(L)),
            Lang.T("나가는 게 없어요."),
            Lang.T("길 건너 약국 카메라에도, 정류장 카메라에도요."),
            "@look",
            Lang.T("(경찰의 눈이 계산대 옆, 창고 문에 가 멈춘다. 한참 본다.)"),
            "@unlook");
        if (!string.IsNullOrEmpty(state.yoon_gift))
            PoliceLines(Lang.T("(경찰이 휴대폰을 꺼내 사진 한 장을 보여 준다. 메모장 화면이다.)"),
                Lang.T("그분 휴대폰 메모장에 마지막으로 적힌 거예요."),
                Lang.F("'편의점 알바생이 {0} 줬다. 내일 또 가야지.'", Lang.T(Lang.Ko(state.yoon_gift))),   // 남긴 것은 한국어 원문(예전 저장은 그때 언어)
                Lang.T("(경찰이 나를 본다.) …친하셨나 봐요."));
        if (policeFakeTold) { PoliceClosing(); return; }
        PoliceLines(Lang.T("그 뒤로… 그분, 다시 온 적 있어요?"));
        PoliceAsk(Lang.T("아뇨. 그 뒤로는 못 봤어요."), Lang.T("…왔었어요."));
    }

    // 4단계: 다시 왔다고 했는지
    void PoliceCameBack(bool came)
    {
        policeStage = 4;
        bool fakes = policeFake.Exists(d => d > policeLast);
        if (came && fakes)
            PoliceLines(Lang.T("(경찰의 얼굴이 굳는다.)"),
                Lang.F("…그분 휴대폰은 {0}부터 꺼져 있어요.", Rel(policeLast)),
                Lang.T("그 사람, 손은 봤어요? …발밑은요?"));
        else if (came) PoliceLines(Lang.T("(경찰이 수첩을 덮는다.) 피곤하신가 봐요. 기록엔 없어요."));
        else if (fakes) PoliceLines(Lang.T("(경찰이 나를 잠깐 본다.)"), Lang.T("…그래요."));
        else PoliceLines(Lang.T("…그래요."));
        PoliceClosing();
    }

    void PoliceClosing()
    {
        policeStage = PoliceDoneStage;
        PoliceLines(Lang.T("혹시라도 그분이 오면—"),
            Lang.T("(경찰이 말을 멈춘다.)"),
            Lang.T("…그분처럼 보이는 사람이 오면, 문 열어 주지 마시고 바로 연락 주세요."),
            // 12-19 (REVIEW_STORY_1218 상 4): 이틀 전 이 가게 저녁 알바가 사라졌는데 같은 가게에 온 경찰이 모를 리 없다. 대답 단추 없이 말로만
            Lang.T("아, 그리고 여기 저녁 타임 하던 서하은 씨요. 29일부터 집에 안 들어갔대요."),
            Lang.T("(경찰이 내 얼굴을 잠깐 본다.) 아세요? …그분도 보이면 연락 주세요."),
            // 12-19: 전 야간 알바 한동욱(10월 26일 새벽, 근무 중 실종)도 같은 가게라 경찰이 안다
            Lang.T("그 전엔 여기 야간 하던 한동욱 씨가 근무 중에 없어졌고요."),
            Lang.T("이 가게에서만 세 번째예요. 밤엔 조심하세요."),
            Lang.T("(명함을 올려놓는다. 볼펜으로 휴대폰 번호가 적혀 있다.)"),
            Lang.T("실종 전단 하나, 문에 붙여도 되죠?"));
    }

    // Choose 에서: 배웅한 뒤
    string PoliceReaction()
    {
        return Lang.T("(경찰이 문 옆 유리에 전단을 붙인다. 무전기에서 여자 목소리: '…문 좀 열어 줄래요?')");
    }

    static string PoliceLabel(string choice) { return choice == "see_off" ? Lang.T("명함 받고 배웅하기") : null; }

    // 5일차에 본 날: 어젯밤, 그저께 밤, 사흘 전 밤
    static string Upper(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

    string Rel(int d)
    {
        int diff = state.day - d;
        switch (diff)
        {
            case 0: return Lang.T("오늘 밤");
            case 1: return Lang.T("어젯밤");
            case 2: return Lang.T("그저께 밤");
            case 3: return Lang.T("사흘 전 밤");
            case 4: return Lang.T("나흘 전 밤");
        }
        return Lang.F("{0}일 전 밤", diff);
    }

    // 받침이 있으면 a, 없으면 b ("어젯밤이에요", "진통제예요")
    static string Josa(string word, string a, string b)
    {
        if (string.IsNullOrEmpty(word)) return b;
        char c = word[word.Length - 1];
        if (c < 0xAC00 || c > 0xD7A3) return b;
        return (c - 0xAC00) % 28 != 0 ? a : b;
    }

    // ------------------------------------------------------------ 화면 (UI/GameController.Screens.cs 의 DrawEvent 가 부른다)

    // 계산대 위 병원 출입증 (포스기 자리).
    // 12-12 (사용자: "경찰이 제시하는 병원 출입증 사진이 너무 작아. 비율 맞춰줘"): 예전에는 실종 전단 한 장을 통째로 줄여 그려
    // 얼굴이 손톱만 했고, 그림은 가상 좌표 그대로(Ui.P 없이) 그려 틀과 어긋났다. 이제 세로 사원증(54×86mm, 0.63) 비율의 출입증에
    // 윤 간호사의 증명사진(Faces/f_05, 4:5)이 폭의 70% 로 크게 들어간다.
    Texture2D policePhotoTex;
    void DrawPolicePhoto()
    {
        posRect = new Rect();
        if (!policePhoto || phoneOpen) return;
        if (policePhotoTex == null) policePhotoTex = Resources.Load<Texture2D>("Faces/f_05");
        const float x = 44f, y = 78f;
        float h = Mathf.Min(400f, DialogY - 18f - y), w = h * 0.63f;
        var r = new Rect(x, y, w, h);
        float show = Ui.Appear(GameTime.Now - arrivedAt, 0.4f);
        var teal = new Color(0.10f, 0.42f, 0.47f, show);
        var ink = new Color(0.10f, 0.11f, 0.12f, show);
        Ui.Rotated(r.center, -2.5f, () =>
        {
            Ui.Shadow(r, 14f, new Color(0f, 0f, 0f, 0.5f * show), 6f);
            Ui.Box(r, new Color(0.96f, 0.96f, 0.94f, show), 9f);
            Ui.Box(new Rect(r.center.x - 20f, r.y + 9f, 40f, 8f), new Color(0.22f, 0.24f, 0.27f, show), 4f);   // 목걸이 끈 구멍
            var band = new Rect(r.x, r.y + 26f, w, h * 0.10f);
            Ui.Box(band, teal);
            Ui.Label(band, Lang.T("새벽시장 종합병원"), Ui.St(Mathf.RoundToInt(h * 0.042f), true, TextAnchor.MiddleCenter, false, false), new Color(1f, 1f, 1f, show));
            float pw = w * 0.70f, ph = pw * 1.25f;
            var pr = new Rect(r.center.x - pw / 2f, band.yMax + h * 0.035f, pw, ph);
            Ui.Box(new Rect(pr.x - 2f, pr.y - 2f, pr.width + 4f, pr.height + 4f), new Color(0.75f, 0.77f, 0.78f, show));
            if (policePhotoTex != null) Ui.Image(pr, policePhotoTex, new Color(1f, 1f, 1f, show));
            float ty = pr.yMax + h * 0.03f;
            Ui.Label(new Rect(r.x, ty, w, h * 0.07f), Lang.T("윤서연"), Ui.St(Mathf.RoundToInt(h * 0.06f), true, TextAnchor.MiddleCenter, false, false), ink);
            Ui.Label(new Rect(r.x, ty + h * 0.07f, w, h * 0.05f), Lang.T("응급실 · 간호사"), Ui.St(Mathf.RoundToInt(h * 0.036f), false, TextAnchor.MiddleCenter, false, false), Ui.A(ink, 0.7f * show));
            Ui.Box(new Rect(r.x, r.yMax - h * 0.045f, w, h * 0.045f), teal, new Vector4(0f, 0f, 9f, 9f));
        });
    }

    // 대답 단추: 판단 자리에 세로로. 눌렀으면 true
    bool DrawPoliceOptions(float W, float top)
    {
        var opts = PoliceChoices;
        if (opts == null) return false;
        int n = opts.Length;
        const float gap = 8f;
        float bh = Mathf.Min(52f, (DialogH - gap * (n - 1)) / n);
        float cx = W - 40 - ChoiceW, cy = top + (DialogH - (bh * n + gap * (n - 1))) / 2f;
        choiceRect = new Rect(cx, DialogY, ChoiceW, DialogH);
        for (int i = 0; i < n; i++)
            if (Ui.Button(new Rect(cx, cy + (bh + gap) * i, ChoiceW, bh), opts[i], Ui.Look.Choice, (i + 1).ToString()))
            {
                PoliceAnswer(i);
                return true;
            }
        return false;
    }
}
