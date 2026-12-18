using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 하루의 흐름: 브리핑 → 슬롯(손님/이벤트) → 정산. 마지막 날 정산 뒤 엔딩 판정.
// 화면은 IMGUI(OnGUI)로 그린다: UI/GameController.Screens.cs (화면), UI/NightUi.cs (테마·그리기 도구).
public partial class GameController : MonoBehaviour
{
    enum Phase { Title, Briefing, Event, Reaction, Patrol, Settlement, DayEnd, BadEnding, Ending, Errand, Commute, Home, Wake }   // Errand: 손님 부탁을 들어주는 중 (GameController.Request.cs), Commute: 출근길 (GameController.Commute.cs), Home: 퇴근길·집 (GameController.Home.cs), Wake: 붙잡혀 계산대에서 정신을 차리는 중 (GameController.Threat.cs)

    const int RiskLimit = 10;

    // why: 오른 까닭 한 줄 (이미 옮긴 글). 배드 엔딩 화면이 그날 오른 것을 차례로 보여 준다 (PLAN_RELEASE 3-6)
    void AddRisk(int n, string why = null)
    {
        int before = state.risk;
        state.risk = Mathf.Clamp(state.risk + n, 0, RiskLimit);
        if (state.risk > before && !string.IsNullOrEmpty(why)) riskLog.Add(new RiskLine { up = state.risk - before, why = why });
    }

    struct RiskLine { public int up; public string why; }
    readonly List<RiskLine> riskLog = new List<RiskLine>();   // 오늘 위험도가 오른 일들
    int riskAtStart;                                          // 오늘 아침의 위험도

    // 위험도가 한도에 닿았으면 정전 → 배드 엔딩 (true)
    bool TryBadEnding()
    {
        if (state.risk < RiskLimit) return false;
        if (world != null) world.Blackout();
        phase = Phase.BadEnding;
        return true;
    }

    class Record
    {
        public EventData ev;
        public string choice;
        public Outcome outcome;
        public string time;   // 그 손님이 온 시각 (정산에 이벤트 ID 대신 보여 준다)
        public bool idle;     // 고르지 않고 그냥 두어서 저절로 정해졌다 (GameController.Idle.cs)
    }

    // 결제 수단 코드를 화면 문구로 (데이터에 이미 문장으로 쓴 것은 그대로)
    static string PaymentText(string code)
    {
        switch (code)
        {
            case "card": return Lang.T("카드");
            case "cash": return Lang.T("현금");
            case "cash_crumpled": return Lang.T("구겨진 현금");
            default: return code;
        }
    }

    static string Who(Record r) { return r.time + " " + r.ev.label; }

    // 매장 이름: 간판(Tools/story/store_sign.py)·영수증·인수인계·송장·포스기 화면·통장 입금 (PLAN_POLISH 4-5). 게임 제목 "새벽 3시 편의점"과 다르다.
    public static string StoreName { get { return Lang.T("NU24 새벽시장점"); } }   // 12-13 개편: 체인 이름 NU24 + 지점(버스 정류장 '새벽시장 입구' 앞). 그림 쪽은 Tools/store/brand.py

    static readonly Dictionary<string, string> ChoiceLabels = new Dictionary<string, string>
    {
        { "sell", Lang.K("계산해 주기") },
        { "refuse", Lang.K("거절하고 내보내기") },
        { "alarm", Lang.K("비상벨 누르기") },
        { "answer", Lang.K("전화 받기") },
        { "ignore", Lang.K("무시하기") },
    };

    public StoreWorld world;   // 없으면 UI 만으로 동작

    DataRepository repo;
    GameState state = new GameState();
    string startSnapshot;

    Phase phase = Phase.Title;
    DayData day;
    int slotIndex;
    int customerIndex;   // 오늘 배치(plan)에서 다음 손님 순번
    readonly List<Record> records = new List<Record>();

    // 순찰 (그 날 한 번)
    readonly Dictionary<string, AnomalyData> patrolActive = new Dictionary<string, AnomalyData>();   // kind → 데이터
    readonly List<AnomalyData> patrolFound = new List<AnomalyData>();
    readonly List<AnomalyData> patrolMissed = new List<AnomalyData>();
    readonly List<string> patrolMissedWhere = new List<string>();   // 놓친 이상현상의 실제 위치 (매번 다르다)
    int patrolFalse;
    bool patrolDone;
    bool patrolOutside;   // 지금 순찰이 바깥 순찰인지
    string patrolMessage;
    readonly HashSet<string> usedIds = new HashSet<string>();

    // 오판의 결과 (다음 날): 벨 없이 돌려보낸 괴물은 문밖에 다시 오고, 계산해 준 괴물은 매장 안에 서 있다.
    // state.followups 에 "return:이벤트ID@날" / "lurk:이벤트ID@날" 로 남긴다.
    const string ReturnEventId = "FU_return";
    const string FinaleTime = "05:40";
    readonly List<EventData> returnsToday = new List<EventData>();
    int returnAt;
    bool finaleDone;
    string dayNote;   // 브리핑 나레이션에 덧붙는 글

    EventData briefing, settle, current;
    string currentTime = "00:00";
    float eventStart;
    bool arrived, stareShown, idleShown, flicker, paid, askedId, askedLast, kindDone, notesRead, notesOpen;
    float payAt, stareAt, idleAt;   // 손님마다 대사가 나오는 때를 조금씩 다르게
    // 담배 찾기: 담배를 사는 손님은 원하는 담배를 말하고, 진열장에서 그걸 찾아 건네야 계산할 수 있다.
    int[] rackOrder;                      // 오늘 진열장 칸(0~) → 상표 번호. 날마다 다시 진열한다
    int cigWant = -1, cigQty;             // 원하는 상표 번호와 갑 수 (-1 이면 담배 손님 아님)
    string cigRequest;
    bool cigFetched, rackOpen;
    List<Banknote> bills;   // 손님이 낸 지폐 (없으면 null) — 지폐 확인 화면에서 일련번호를 직접 본다
    bool billsOpen;

    IdCard card;            // 지금 손님이 보여 줄 신분증 (없으면 null)
    Texture2D cardPhoto;
    bool cardPhotoPending;  // 손님 모델로 신분증 사진을 찍어야 함 (카메라를 돌리므로 OnGUI 가 아니라 Update 에서)
    System.Threading.Tasks.Task<Color[]> cardPhotoTask;   // 실사 사진으로 만드는 중 (작업 스레드, IdPhoto.PortraitJob)
    bool cardOpen;
    readonly List<string> log = new List<string>();
    string reaction;
    Vector2 scroll, notesScroll, dialogScroll;
    int dialogLines;     // 대화창이 마지막으로 그린 줄 수 (새 줄이 오면 맨 아래로 내린다)
    string settlementText;

    void Awake()
    {
        repo = new DataRepository();
        repo.Load();
        IdCardArt.Prewarm();   // 신분증 바탕·홀로그램 그림을 작업 스레드에서 미리 (처음 카드를 볼 때 멈추지 않게, 12-17)
        SoundWarm.Begin();     // 효과음 목록 (처음 울릴 때 압축을 푸느라 멈추지 않게 Update 에서 조금씩 푼다, 12-17)
    }

    // ---------------------------------------------------------------- 흐름

    void NewGame()
    {
        state = new GameState();
        state.rackSeed = SeedArg() > 0 ? SeedArg() : Random.Range(1, int.MaxValue);   // 회차 시드 (일시정지 구석에 보인다. 명령줄 -seed N 으로 그 회차를 다시 짠다, PLAN_RELEASE 3-8)
        EndingBook.NewRun();   // 엔딩 모음의 회차 수
        EnsurePlan();
        StartDay();
    }

    void Continue()
    {
        var saved = SaveFile.Load();
        state = saved ?? new GameState();
        if (!string.IsNullOrEmpty(state.ending)) { phase = Phase.Ending; return; }
        if (DemoLocked) { phaseAt = GameTime.Now; phase = Phase.DayEnd; return; }   // 데모는 여기까지 (GameController.DemoScreen.cs)
        if (!repo.HasDay(state.day)) state.day = 1;
        EnsurePlan();
        StartDay();
    }

    static int SeedArg() { return CmdArgs.Int("-seed", 0); }

    // 7일 회차의 손님 배치를 정한다. 저장 파일에 같이 남아서 다시 하기를 해도 같은 손님이 온다.
    void EnsurePlan()
    {
        if (state.plan != null && state.plan.Count > 0) return;
        var problems = new List<string>();
        state.plan = RunPlanner.Build(repo.PlannerSource(), unchecked(state.rackSeed * 1103515245 + 12345), problems);   // 회차 시드 하나로 손님 배치까지 (12-08 전에는 따로 굴렸다)
        foreach (var p in problems) Debug.LogWarning("회차 배치: " + p);
        RunRules.PlanSetPieces(state.rackSeed, state.plan, PatrolKinds);   // 7일치 공포 연출 (PLAN_STEAM 2-1, GameController.SetPiece.cs)
    }

    void StartDay()
    {
        if (DemoLocked) { phaseAt = GameTime.Now; phase = Phase.DayEnd; return; }   // 데모 끝 화면 (다음 날은 없다)
        day = repo.Days[state.day];
        idToolSeen = false;   // 1일차 화면 덜기 (UI/GameController.RegisterScreen.cs)
        EndingBook.Reach(state.day);   // 엔딩 모음의 '가장 멀리 간 날'
        state.followups.RemoveAll(f => FollowupDay(f) < state.day);
        startSnapshot = JsonUtility.ToJson(state);
        SaveFile.Save(state);
        riskLog.Clear(); riskAtStart = state.risk;
        records.Clear();
        patrolActive.Clear();
        patrolFound.Clear();
        patrolMissed.Clear();
        patrolMissedWhere.Clear();
        patrolFalse = 0;
        patrolDone = false;
        dayRequestMonster = 0;
        if (state.rackSeed == 0) state.rackSeed = Random.Range(1, int.MaxValue);   // 예전 저장 파일
        rackOrder = BuildRack(state.rackSeed, state.day, repo.Cigarettes.Count);
        usedIds.Clear();
        slotIndex = -1;
        customerIndex = 0;
        DeliveryStartDay();    // 물류 입고 (GameController.Delivery.cs). 줄보다 먼저 정한다
        PoliceStartDay();      // 5일차 경찰 (GameController.Police.cs). 물류 입고 다음, 줄보다 먼저
        PlanQueue();   // 대기 줄 (GameController.Queue.cs)
        MessengerStartDay();   // 점장 메신저 (GameController.Messenger.cs)
        ComplaintStartDay();   // 사람을 잘못 내보낸 민원 알림 (GameController.Complaint.cs)
        ChoresStartDay();      // 잡무 (GameController.Chores.cs)
        ThreatsStartDay();     // 순찰 위협 (GameController.Threat.cs)
        PatrolJudgeStartDay(); // '이상 없음' 보고·다시 나오는 이상현상 (GameController.PatrolJudge.cs)
        ScaresStartDay();      // 가끔 놀라는 일 (GameController.Scares.cs)
        CounterPieceStartDay(); // 계산대 연출 (GameController.CounterPiece.cs)
        UneaseStartDay();      // 불쾌한 일상 (GameController.Unease.cs)
        JumpStartDay();        // 깜짝 놀라는 일 (GameController.Jump.cs)
        HandoverStartDay();    // 교대·인수인계 메모 (GameController.Handover.cs)
        SkipStartDay();        // 둘러보지 않은 순찰·남긴 잡무 (GameController.PatrolSkip.cs)
        briefing = repo.Get(day.briefing);
        settle = repo.Get(day.settle);
        currentTime = "00:00";
        notesRead = false;
        notesOpen = false;
        if (world != null)
        {
            world.ResetDay();
            world.QuickShopping = RunRules.QuickShopping(state.day);   // 1~4일차: 손님 사이 기다림을 줄인다 (PLAN_POLISH 3-4)
            world.SetClock(currentTime);
            world.SetMood(briefing != null && briefing.direction != null ? briefing.direction.bgm : null);   // 그 밤의 배경 소리 (StoreWorld.Music.cs)
            PoliceDayWorld();   // 6·7일차: 출입문 옆 실종 전단 (GameController.Police.cs)
        }
        PrepareAftermath();
        if (world != null) world.PreloadModels(PreloadList());   // 처음 보는 얼굴을 들어오는 순간 만들면 화면이 멈춘다 (프레임마다 하나씩, 12-17)
        phase = Phase.Briefing;
        TryStartCommute();   // 1·4·7일차는 출근길부터 (GameController.Commute.cs)
        if (phase == Phase.Briefing) SeniorStart();   // 1~3일차 하은의 인수인계. 출근길이 있는 날은 출근길이 끝날 때 (GameController.Senior.cs)
    }

    void StartWork() { if (world != null) world.FlushPreload(); SeniorFinish(); MessengerOn("start"); AdvanceSlot(); }   // 남은 모델은 손님이 오기 전에 (12-17)

    void AdvanceSlot()
    {
        while (true)
        {
            slotIndex++;
            if (day.slots == null || slotIndex >= day.slots.Length)
            {
                var last = finaleDone ? null : PickFinale();
                finaleDone = true;
                if (last != null) BeginEvent(last, FinaleTime); else EnterSettlement();
                return;
            }
            var slot = day.slots[slotIndex];
            // 어제 돌려보낸 것이 문밖에 온다 (손님 사이에 끼어든다. 슬롯은 그대로 남는다)
            if (returnsToday.Count > 0 && slotIndex >= returnAt && repo.Get(ReturnEventId) != null)
            {
                var src = returnsToday[0];
                returnsToday.RemoveAt(0);
                returnAt = slotIndex + 1;
                slotIndex--;
                BeginEvent(repo.Get(ReturnEventId), MinutesBefore(slot.time, 10));
                if (world != null) world.ShowDoorFigure(src);
                return;
            }
            // 물류 입고: 02시 넘어 첫 슬롯 바로 앞에 기사가 온다 (GameController.Delivery.cs)
            if (DeliveryNow(slot)) return;
            // 5일차: 실종된 윤 간호사에 대해 물으러 경찰이 온다 (GameController.Police.cs)
            if (PoliceNow(slot)) return;
            // 회차 배치에 하루 순서가 있으면 그 순서로 채운다 (시간대는 슬롯 시간 그대로).
            string seq = SequenceAt(slotIndex);
            bool outdoor = seq == RunRules.OutsideToken || (seq == null && slot.pool == "outside");
            if (outdoor || seq == RunRules.PatrolToken || (seq == null && slot.pool == "patrol"))
            {
                // 3D 매장이 없으면 걸어 다닐 수 없으니 건너뛴다.
                if (world == null) continue;
                BeginPatrolLead(slot.time, outdoor);   // 계산대에서 점검 알림을 받고 나간다 (GameController.PatrolLead.cs)
                return;
            }
            var ev = seq != null ? repo.Get(seq) : ResolveSlot(slot);
            if (ev == null)
            {
                Debug.LogWarning("슬롯 " + slot.time + " 에 넣을 이벤트가 없어 건너뜁니다.");
                continue;
            }
            usedIds.Add(ev.id);
            if (gaveUp.Contains(ev.id)) continue;   // 줄 서 있다 기다리다 나갔다
            BeginEvent(ev, slot.time);
            return;
        }
    }

    // 미리 만들 모델 (12-17): 출근길이 있는 날은 그 길의 사람(점장·지나가는 사람·하은)을 먼저, 그다음 오늘 올 사람들.
    // 7일차 마지막 손님(점장)은 출근길 점장과 같은 얼굴이라 함께 만들어진다 (PickFinale)
    IEnumerable<EventData> PreloadList()
    {
        if (world != null && repo.Commute != null && repo.Commute.days != null && commuteSeenDay != state.day)
            foreach (var c in repo.Commute.days)
                if (c != null && c.day == state.day)
                {
                    yield return ManagerLook();
                    var s = StrangerLook(); if (s != null) yield return s;
                    yield return SeniorLook();
                    break;
                }
        foreach (var e in TodayVisitors()) yield return e;
    }

    // 오늘 올 수 있는 사람들 (회차 배치·고정·골라 쓰는 후보·물류·경찰·어제 돌려보낸 것)
    IEnumerable<EventData> TodayVisitors()
    {
        if (day == null || day.slots == null) yield break;
        for (int i = 0; i < day.slots.Length; i++)
        {
            var s = day.slots[i];
            string seq = SequenceAt(i);
            if (seq != null) yield return repo.Get(seq);
            if (!string.IsNullOrEmpty(s.@fixed)) yield return repo.Get(s.@fixed);
            if (s.choice != null) foreach (var id in s.choice) yield return repo.Get(id);
        }
        if (deliveryToday != null) yield return deliveryToday;
        if (policeToday != null) yield return policeToday;
        foreach (var r in returnsToday) yield return r;
    }

    string SequenceAt(int index)
    {
        var p = state.PlanFor(state.day);
        if (p == null || p.sequence == null || day.slots == null || p.sequence.Count != day.slots.Length) return null;
        return p.sequence[index];
    }

    EventData ResolveSlot(Slot slot)
    {
        if (!string.IsNullOrEmpty(slot.@fixed)) return repo.Get(slot.@fixed);
        if (slot.choice != null)   // 골라 쓰는 슬롯인데 배치에 하루 순서가 없다 (그럴 일은 없다): 아직 안 나온 첫 후보
            foreach (var id in slot.choice) if (!usedIds.Contains(id) && repo.Get(id) != null) return repo.Get(id);

        // 회차 배치에서 꺼낸다 (2~7일차)
        if (slot.pool == "customer" || slot.pool == "phone")
        {
            var p = state.PlanFor(state.day);
            string id = null;
            if (p != null)
            {
                if (slot.pool == "phone") id = p.phone;
                else if (customerIndex < p.customers.Count) id = p.customers[customerIndex++];
            }
            return string.IsNullOrEmpty(id) ? null : repo.Get(id);
        }

        var candidates = new List<EventData>();
        foreach (var e in repo.Events.Values)
        {
            if (e.type != slot.pool || usedIds.Contains(e.id)) continue;
            if (e.condition != null)
            {
                if (e.condition.day > state.day) continue;
                if (!string.IsNullOrEmpty(e.condition.flag) && !state.Has(e.condition.flag)) continue;
                if (e.condition.risk_min > state.risk) continue;
            }
            if (slot.tags != null && !HasAll(e.tags, slot.tags)) continue;
            candidates.Add(e);
        }
        if (candidates.Count == 0) return null;
        return candidates[Random.Range(0, candidates.Count)];
    }

    static bool HasAll(string[] have, string[] need)
    {
        foreach (var n in need)
        {
            bool ok = false;
            if (have != null) foreach (var h in have) if (h == n) ok = true;
            if (!ok) return false;
        }
        return true;
    }

    void BeginEvent(EventData ev, string time)
    {
        current = ev;
        currentTime = time;
        eventStart = Time.time;
        arrived = stareShown = idleShown = flicker = paid = askedId = askedLast = kindDone = talked = talkOpen = false;
        payAt = Random.Range(1.0f, 2.5f);
        stareAt = Random.Range(2.5f, 4.5f);
        idleAt = Random.Range(8f, 13f);
        cardOpen = false;
        rackOpen = false;
        cigFetched = false;
        cigRequest = null;
        cigWant = -1;
        if (RunRules.IsCustomer(ev) && ev.items != null && repo.Cigarettes.Count > 0)
            foreach (var it in ev.items)
                if (it.id == "cigarette")
                {
                    cigWant = Random.Range(0, repo.Cigarettes.Count);
                    cigQty = Mathf.Max(1, it.qty);
                    cigRequest = CigaretteRequest(repo.Cigarettes[cigWant], cigQty);
                }
        card = IdCards.For(ev);
        BeginRegister(ev);   // 포스기 (GameController.Register.cs)
        BeginRequest(ev);    // 손님의 부탁 (GameController.Request.cs)
        QueueOnBegin(ev);    // 대기 줄 (GameController.Queue.cs)
        if (CounterCam != null) CounterCam.locked = false;
        bills = Banknotes.For(ev);
        billsOpen = false;
        if (cardPhoto != null) Destroy(cardPhoto);
        cardPhoto = null;
        cardPhotoTask = null;   // 앞 손님 것이 아직 돌고 있으면 결과를 버린다
        cardPhotoPending = card != null;
        log.Clear();
        dialogLines = -1;
        dialogScroll = Vector2.zero;
        reaction = null;
        if (world != null) { world.SetClock(time); world.BeginEvent(ev); world.posClockOffset = ev.pos == "clock_off" ? PosClockOff : 0; }
        phase = Phase.Event;
    }

    void Choose(string choice)
    {
        var o = current.outcomes != null ? current.outcomes.Get(choice) : null;
        if (o == null) return;
        if (PoliceBusy) return;                                         // 경찰이 아직 묻는 중 (GameController.Police.cs)
        if (choice == "sell" && cigWant >= 0 && !cigFetched) return;   // 담배를 건네야 계산할 수 있다
        if (NeedScan(choice)) return;                                   // 물건을 다 찍어야 계산할 수 있다
        if (NeedCount(choice)) return;                                  // 입고 상자를 다 세야 서명할 수 있다
        string reqGrumble = RequestOnChoose(choice);                    // 부탁을 모른 척 계산했으면 한마디 (GameController.Request.cs)
        cardOpen = false;
        rackOpen = false;
        billsOpen = false;

        AddRisk(RunRules.ChoiceRisk(current, choice, o), currentTime + " " + current.label + " — " + (neglecting ? LeftAlone : Label(current, choice)));
        ComplaintOnChoice(choice, o);   // 사람을 잘못 내보냈다: 잠시 뒤 고객센터 민원 알림 (GameController.Complaint.cs)
        // 여러 날에 나올 수 있는 이벤트는 플래그에 {day} 를 써서 그 날의 플래그로 남긴다.
        if (o.flags != null) foreach (var f in o.flags) state.Add(f.Replace("{day}", state.day.ToString()));
        AddFollowup(current, choice);
        records.Add(new Record { ev = current, choice = choice, outcome = o, time = currentTime, idle = neglecting });
        MessengerOn("after:" + records.Count);
        MessengerOnChoice(choice);   // 그냥 둔 손님·사람에게 누른 벨·자꾸 돌려보내기 (GameController.Messenger.cs)
        RunTracker.Apply(state, current, choice, o);

        var d = current.dialogue;
        switch (choice)
        {
            case "sell": reaction = d != null ? d.on_sell : null; break;
            case "refuse": reaction = d != null ? d.on_refuse : null; break;
            case "alarm": reaction = d != null ? d.on_alarm : null; break;
            case "answer": reaction = d != null ? d.on_answer : null; break;
            case "ignore": reaction = d != null ? d.on_ignore : null; break;
        }
        if (neglectLine != null) reaction = neglectLine;               // 그냥 두어서 나간다 (GameController.Idle.cs)
        if (RunRules.IsPolice(current)) reaction = PoliceReaction();   // 나가며 실종 전단을 붙인다
        bool followed = YoonLeavesLast(current);   // 진짜 윤 간호사의 마지막 방문: 나가면 누가 따라간다 (GameController.Police.cs)
        if (string.IsNullOrEmpty(reaction)) reaction = "…";
        if (choice == "sell")
        {
            if (!string.IsNullOrEmpty(reqGrumble)) reaction = reqGrumble + " " + reaction;
        }
        if (world != null)
        {
            world.posClockOffset = 0;   // 포스기 시계가 제자리로
            packSkip = false;
            world.BagWanted = choice == "sell" && wantsBag;   // 물건이 많으면 봉투에 담아 들고 간다
            if (followed) world.FollowLeaving();   // Resolve 가 손님 자리를 비우기 전에
            if (choice == "alarm") { world.AlarmRevealFirst = !state.Has(AlarmRevealSeen); world.AlarmRevealDay = state.day; }
            world.HumansBeforeMonster = HumansBeforeMonster();   // 머무는 손님(컵라면·파라솔)은 괴물 손님이 오기 전에 떠난다 (GameController.Queue.cs)
            world.Resolve(current, choice);
            if (world.AlarmRevealOn) state.Add(AlarmRevealSeen);   // 비상벨에 괴물이 정체를 드러냈다: 회차의 첫 번째만 늘 가장 센 것 (StoreWorld.AlarmReveal.cs)
            if (choice == "alarm" && world.AlarmRevealLine != null) reaction = world.AlarmRevealLine;   // 아무 일 없는 척하는 셋은 on_alarm 글과 맞지 않는다 (12-11)
            if (current.id == ReturnEventId) world.ResolveDoorFigure(choice == "answer");
        }
        if (followed) reaction += YoonFollowedLine;
        phase = Phase.Reaction;
    }

    // ---------------------------------------------------------------- 오판의 결과·마지막 손님

    static int FollowupDay(string f)
    {
        int at = f.LastIndexOf('@'), d;
        return at > 0 && int.TryParse(f.Substring(at + 1), out d) ? d : 0;   // 예전 저장 파일의 값은 0 (버린다)
    }

    // 괴물(마지막 손님 제외)에게 계산해 줬으면 내일 매장 안에 서 있고, 미믹을 벨 없이 돌려보냈으면 내일 문밖에 온다.
    // 위장 단골·하은은 거절이 정답이라 돌아오지 않는다.
    void AddFollowup(EventData e, string choice)
    {
        if (!RunRules.IsMonster(e) || e.type == "finale" || RunRules.IsVisitor(e) || !repo.HasDay(state.day + 1)) return;
        string kind = choice == "sell" ? "lurk" : (choice == "refuse" && !RunRules.PosesAsKnown(e) ? "return" : null);
        if (kind == null) return;
        string f = kind + ":" + e.id + "@" + (state.day + 1);
        if (!state.followups.Contains(f)) state.followups.Add(f);
    }

    void PrepareAftermath()
    {
        returnsToday.Clear();
        finaleDone = false;
        var lurk = new List<EventData>();
        foreach (var f in state.followups)
        {
            if (FollowupDay(f) != state.day) continue;
            int colon = f.IndexOf(':'), at = f.LastIndexOf('@');
            var src = colon > 0 ? repo.Get(f.Substring(colon + 1, at - colon - 1)) : null;
            if (src == null) continue;
            if (f.StartsWith("return:")) returnsToday.Add(src); else lurk.Add(src);
        }
        returnAt = day.slots != null ? Mathf.Max(1, day.slots.Length / 2) : 0;
        dayNote = "";
        if (lurk.Count > 0) dayNote += Lang.T("\n어제 계산해 준 손님의 젖은 발자국. 들어온 자국뿐이다.");
        if (returnsToday.Count > 0) dayNote += Lang.T("\n어제 돌려보낸 손님이 길 건너에 서 있다. 벨을 안 누른 것은 다시 온다.");
        dayNote += UndoneNote();   // 어제 남긴 잡무 (GameController.PatrolSkip.cs)
        if (world != null) world.SetLurkers(lurk);
    }

    // 마지막 손님 (7일차 점장, 언제나 가짜): 1일차 출근길에 노트를 건넨 점장과 같은 모델(ManagerFace)을 쓴다.
    // 그 모델이 없으면(예전 자원) 이번 회차에 손님으로 나오지 않은 얼굴을 준다.
    EventData PickFinale()
    {
        if (day.finale == null || day.finale.Length == 0) return null;
        var ev = repo.Get(day.finale[(state.rackSeed & 0x7fffffff) % day.finale.Length]);
        if (ev == null || ev.appearance == null) return ev;
        var seen = new HashSet<string>();
        foreach (var p in state.plan)
            if (p.customers != null)
                foreach (var id in p.customers)
                {
                    var c = repo.Get(id);
                    if (c != null && c.appearance != null) seen.Add(c.appearance.face);
                }
        if (Resources.Load<TextAsset>("Characters/" + ManagerFace) != null) { ev.appearance.face = ManagerFace; return ev; }
        foreach (var face in StrangerFaces) if (!seen.Contains(face)) { ev.appearance.face = face; break; }
        return ev;
    }

    // "HH:MM" 에 minutes 분을 더한 시각. wrap 이면 자정을 넘어 돈다, 아니면 00:00 아래로 가지 않는다. 읽을 수 없으면 그대로
    static string ClockShift(string time, int minutes, bool wrap)
    {
        var p = (time ?? "").Split(':');
        int h, m;
        if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return time;
        int t = h * 60 + m + minutes;
        t = wrap ? (t % 1440 + 1440) % 1440 : Mathf.Max(0, t);
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }

    static string MinutesBefore(string time, int minutes) { return ClockShift(time, -minutes, false); }

    // ---------------------------------------------------------------- 순찰

    // outdoor: 매장 밖(인도·도로·골목·뒷마당)을 손전등을 들고 도는 바깥 순찰
    void BeginPatrol(string time, bool outdoor)
    {
        currentTime = time;
        patrolOutside = outdoor;
        patrolActive.Clear();
        var p = state.PlanFor(state.day);
        var ids = new List<string>();
        if (p != null && p.anomalies != null)
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (repo.Anomalies.TryGetValue(id, out a) && RunRules.IsOutside(a) == outdoor) ids.Add(id);
            }
        if (ids.Count == 0 && !PlanEmpty(outdoor)) ids = FallbackAnomalies(outdoor);   // 이상 없는 순찰은 배치가 정한다 (GameController.PatrolJudge.cs)
        foreach (var id in ids)
        {
            AnomalyData a;
            if (repo.Anomalies.TryGetValue(id, out a) && !patrolActive.ContainsKey(a.kind)) patrolActive[a.kind] = a;
        }
        AddReturning(outdoor);   // 어제 놓친 것이 더 가까이 다시 나온다
        patrolFoundAt = patrolFound.Count;
        patrolFalseAt = patrolFalse;
        patrolStartedAt = GameTime.Now;
        patrolMessage = outdoor
            ? Lang.T("손전등을 들고 인도와 골목, 뒷마당까지 돈다.")
            : Lang.T("매장을 한 바퀴 돌며 평소와 다른 것을 찾는다.");
        if (!patrolLedIn) world.SetClock(time);   // 알림에서 이미 맞췄다 (GameController.PatrolLead.cs)
        patrolLedIn = false;
        world.BeginPatrol(new List<string>(patrolActive.Keys), outdoor, patrolReturning);
        ChoresBeginPatrol();
        BlindBeginPatrol();    // 4일차부터 신고는 기록만 된다 (GameController.PatrolJudge.cs)
        ThreatsBeginPatrol();  // 제한 시간·호출벨·등 뒤의 형체 (GameController.Threat.cs)
        ScaresBeginPatrol();   // 이번 순찰에 놀랄 때 (GameController.Scares.cs)
        SetPieceBeginPatrol(); // 이번 순찰의 공포 연출 (GameController.SetPiece.cs)
        UneaseBeginPatrol();   // 이번 순찰의 불쾌한 일상 (GameController.Unease.cs)
        JumpBeginPatrol();     // 이번 순찰의 깜짝 놀라는 일 (GameController.Jump.cs)
        SkipBeginPatrol();     // 걸은 거리·가만히 있는 시간 (GameController.PatrolSkip.cs)
        Dip();                 // 나가던 손님·앉아 있던 손님을 치우는 것이 보이지 않게
        PatrolNoteClear();
        patrolEmpty = patrolActive.Count == 0;   // 잡무 이상 변형까지 넣은 뒤 (등 뒤의 형체는 이상 없는 순찰엔 오지 않는다)
        phase = Phase.Patrol;
        MessengerOn(outdoor ? "outside" : "patrol");
    }

    // 예전 저장 파일처럼 배치에 이상현상이 없으면 그 날 나올 수 있는 것 중 하나를 고른다.
    List<string> FallbackAnomalies(bool outdoor)
    {
        var list = new List<string>();
        foreach (var a in repo.Anomalies.Values) if (a.day <= state.day && RunRules.IsOutside(a) == outdoor) list.Add(a.id);
        var pick = new List<string>();
        if (list.Count > 0) pick.Add(list[Random.Range(0, list.Count)]);
        return pick;
    }

    void ReportAnomaly()
    {
        if (ReportCreeper()) return;   // 다가오는 것은 신고할 것이 아니다 (GameController.Jump.cs)
        string what, spot;
        string kind = world.Report(out what, out spot, patrolBlind);
        AnomalyData a;
        if (kind == null) patrolMessage = Lang.T("너무 멀다. 가까이 가서 확인하자.");
        else if (ReportsFull(kind, spot)) patrolMessage = Lang.F("신고는 한 순찰에 {0}번까지다. 더는 신고할 수 없다.", RunRules.PatrolReportMax);   // GameController.PatrolJudge.cs
        else if (patrolBlind && BlindReport(kind, what, spot)) { }   // 기록만 된다: 맞았는지는 정산에서 (GameController.PatrolJudge.cs)
        else if (kind == "" || !patrolActive.TryGetValue(kind, out a))
        {
            patrolFalse++;
            patrolMessage = Lang.F("{0}: …아무 이상도 없다. 괜히 신고했다.", what);
        }
        else
        {
            patrolActive.Remove(kind);
            patrolFound.Add(a);
            patrolMessage = kind == RunRules.StalkerKind || kind == "out_figure"
                ? Lang.F("신고했다: {0}. 눈을 깜빡이자 아무도 없다.", a.label)
                : Lang.F("신고했다: {0}. 다시 보니 원래대로 돌아와 있다.", a.label);
        }
    }

    void EndPatrol()
    {
        if (phase != Phase.Patrol) return;
        ThreatsEndPatrol();  // 호출벨에 제때 돌아왔는지 (GameController.Threat.cs)
        PatrolNoteClear();   // 순찰이 끝나면 못 띄운 글은 버린다
        ChoresEndPatrol();   // 못 한 잡무 (GameController.Chores.cs)
        var missed = world.EndPatrol();
        if (world.TakeRunnerRan() && patrolOutside) runnerVisit = true;   // 달려온 것이 손님으로 온다 (StoreWorld.RunnerVisit.cs)
        Dip();
        BlindEndPatrol();    // 기록만 되는 신고를 마친다
        int missedBefore = patrolMissed.Count;   // 하루에 순찰이 둘이라 목록에는 앞 순찰에서 놓친 것도 들어 있다
        foreach (var kind in missed)
        {
            AnomalyData a;
            if (patrolActive.TryGetValue(kind, out a)) { patrolMissed.Add(a); patrolMissedWhere.Add(world.WhereOf(kind)); }
        }
        patrolActive.Clear();
        patrolDone = true;
        bool skipped = SkipEndPatrol(patrolMissed.Count > missedBefore);   // 둘러보지 않고 그냥 돌아왔다 (GameController.PatrolSkip.cs)
        msgReported = !NothingReported;
        MessengerOn(skipped ? (patrolOutside ? "outside_skip" : "patrol_skip") : patrolOutside ? "outside_end" : "patrol_end");
        // 놓친 이상현상은 위험도로 돌아온다 (엔딩 조건은 바꾸지 않는다). 이번 순찰에서 놓친 것만 센다.
        for (int i = missedBefore; i < patrolMissed.Count; i++)
            AddRisk(RunRules.MissedAnomalyRisk, Lang.F("순찰에서 놓침: {0}", patrolMissed[i].label));
        RememberMissed(missedBefore);                       // 놓친 것은 내일 더 가까이 다시 나온다 (GameController.PatrolJudge.cs)
        if (!skipped) JudgeEmpty(patrolMissed.Count > missedBefore);      // 이상 없는 순찰을 '이상 없음'으로 마쳤는지
        if (TryBadEnding()) return;
        if (HoldForWake()) return;   // 붙잡혀 끝난 순찰: 계산대에서 정신을 차린 뒤에 다음으로 (GameController.Threat.cs)
        AdvanceSlot();
    }

    const string AlarmRevealSeen = "seen_alarm_reveal";

    void AfterReaction()
    {
        if (world != null && world.AlarmRevealOn) return;   // 비상벨에 괴물이 정체를 드러내는 중 (StoreWorld.AlarmReveal.cs)
        if (PatrolLeadGo()) return;   // 순찰 알림을 보고 나간다 (GameController.PatrolLead.cs)
        if (counterPieceStage == 1) return;   // 계산대 연출 중 (GameController.CounterPiece.cs)
        if (counterPieceStage == 2) { counterPieceStage = 3; AdvanceSlot(); return; }
        if (TryBadEnding()) return;
        if (CounterPieceBegin()) return;   // 다음 손님 전에 조용한 틈 (GameController.CounterPiece.cs)
        AdvanceSlot();
    }

    void EnterSettlement()
    {
        currentTime = "06:00";
        if (world != null) { world.Morning(); world.SetClock(currentTime); }
        MessengerSettle();
        SkipSettle();   // 남긴 잡무 (GameController.PatrolSkip.cs)
        settlementText = BuildSettlement();
        scroll = Vector2.zero;
        phase = Phase.Settlement;
    }

    // 정산 글의 변형 (12-19 스토리 점검): 플래그가 섰고, 단골(served)이 그날 진짜로 와서 계산까지 했을 때.
    // 예전에는 단골 근황이 날마다 한 문장이라 그날 안 온 단골(또는 위장을 내보낸 날의 진짜)의 말을 전했다.
    bool VariantOk(TextVariant v)
    {
        if (v == null) return false;
        if (!string.IsNullOrEmpty(v.flag) && !state.Has(v.flag)) return false;
        return string.IsNullOrEmpty(v.served) || ServedToday(v.served);
    }

    bool ServedToday(string npc)
    {
        foreach (var r in records)
            if (r.ev != null && r.ev.npc == npc && r.ev.truth == "human" && r.choice == "sell") return true;
        return false;
    }

    string PickVariant(TextVariant[] list, string fallback)
    {
        if (list != null)
            foreach (var v in list)
                if (VariantOk(v)) return v.text;
        return fallback;
    }

    string SettleNarration() { return settle == null ? null : PickVariant(settle.narration_texts, settle.narration); }

    string BuildSettlement()
    {
        var sb = new StringBuilder();
        // 정산 나레이션(settle.narration)은 화면 위쪽에 따로 띄운다. 이 글은 영수증에 찍힌다.
        // 급여는 12-09 에 뺐다 (공포와 이상현상 찾기가 중심이라서): 영수증은 CCTV 리플레이부터.

        var wrong = new List<Record>();
        foreach (var r in records)
            if ((r.ev.truth == "human" || r.ev.truth == "mimic") && !r.outcome.correct) wrong.Add(r);

        sb.AppendLine(Lang.T("<b>CCTV 리플레이</b>"));
        if (wrong.Count == 0) sb.AppendLine(Lang.T("놓친 판단이 없습니다."));
        foreach (var r in wrong)
        {
            sb.AppendLine(Lang.F("[{0}]  선택: {1}", Who(r), r.idle ? LeftAlone : Label(r.ev, r.choice)) + ComplaintNote(r));
            if (r.ev.replay != null && !string.IsNullOrEmpty(r.ev.replay.text))
                sb.AppendLine("  \"" + r.ev.replay.text + "\"");
        }
        sb.AppendLine();

        if (settle != null && settle.manager_texts != null)
        {
            foreach (var v in settle.manager_texts)
            {
                if (VariantOk(v))
                {
                    sb.AppendLine(Lang.T("<b>점장 문자</b>")).AppendLine("\"" + v.text + "\"").AppendLine();
                    break;
                }
            }
            string news = PickVariant(settle.regular_texts, settle.regular_news);
            if (!string.IsNullOrEmpty(news))
                sb.AppendLine(Lang.T("<b>단골 근황</b>")).AppendLine(news).AppendLine();
        }

        if (patrolDone)
        {
            sb.AppendLine(Lang.T("<b>순찰</b>"));
            sb.AppendLine(Lang.F("찾은 이상현상 {0}개, 놓친 이상현상 {1}개, 오인 신고 {2}번", patrolFound.Count, patrolMissed.Count, patrolFalse));
            BlindSettleLines(sb);   // 기록만 된 신고 하나하나가 맞았는지 (GameController.PatrolJudge.cs)
            for (int i = 0; i < patrolMissed.Count; i++)
            {
                string at = patrolMissedWhere[i];
                sb.AppendLine(Lang.F("  놓침: \"{0}\"{1}  (위험도 +{2})", patrolMissed[i].text, (string.IsNullOrEmpty(at) ? "" : "  — " + at), RunRules.MissedAnomalyRisk));
            }
            if (dayChimeRisk > 0) sb.AppendLine(Lang.F("  워크인에서 차임을 듣고도 늦게 돌아옴  (위험도 +{0})", dayChimeRisk));
            ThreatSettleLines(sb);   // 시간 초과·호출벨·등 뒤의 형체 (GameController.Threat.cs)
            PatrolJudgeSettleLines(sb);   // '이상 없음' 보고·다시 나온 이상현상 (GameController.PatrolJudge.cs)
            SkipSettleLines(sb);          // 둘러보지 않은 순찰·남긴 잡무 (GameController.PatrolSkip.cs)
            sb.AppendLine();
        }

        sb.AppendLine(Lang.F("위험도  {0} / {1}", state.risk, RiskLimit));
        return sb.ToString();
    }

    void FinishDay()
    {
        state.Add("D" + state.day + "_cleared");
        if (state.day == 1) Achievements.Unlock(Achievements.FirstNight);   // 업적 (Core/Achievements.cs)
        if (repo.HasDay(state.day + 1))
        {
            int done = state.day;
            state.day++;
            state.scaresYesterday = state.scaresToday ?? new List<string>();   // 어제 놀란 것은 오늘 먼저 안 나온다 (GameController.Scares.cs)
            state.scaresToday = new List<string>();
            SaveFile.Save(state);
            phase = Phase.DayEnd;
            TryStartHome(done);   // 퇴근길·집 (GameController.Home.cs)
            return;
        }
        // 마지막 날 정산이 끝났다: 우선순위대로 엔딩 하나를 고른다.
        state.ending = RunRules.Judge(state);
        SaveFile.Save(state);
        phase = Phase.Ending;
    }

    void RetryDay()
    {
        state = JsonUtility.FromJson<GameState>(startSnapshot);
        StartDay();
    }

    // ---------------------------------------------------------------- 타이머

    // 걸어 다니는 동안(순찰·창고 심부름·출근길)은 커서를 숨기고 마우스만 움직여 둘러본다. Alt 를 누르고 있거나
    // 노트·전화기·폐기 고르기처럼 눌러야 하는 창이 열리면 커서가 다시 나온다. 계산대 시점은 커서를 늘 보이고 화면 가장자리로 돈다.
    void UpdateCursor()
    {
        bool overlay = notesOpen || phoneOpen || eatOpen || menu != Menu.None;
        bool walking = world != null && world.FreeWalking && (phase == Phase.Patrol || phase == Phase.Errand || phase == Phase.Commute);
        bool look = (walking || Caught || phase == Phase.Patrol && world != null && world.CreeperHolds || GazeLocked && phase == Phase.Patrol) && !overlay && Application.isFocused && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt);   // 붙잡힌 동안도 커서는 숨긴다 (고개는 돌아가지 않는다)
        if (world != null) world.MouseLook = look;
        var want = look ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != want) Cursor.lockState = want;
        Cursor.visible = !look;
        CounterCamera.EdgeBlocked = overlay || cardOpen || rackOpen || billsOpen || talkOpen || reqOpen || transitOpen;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        UpdateCursor();
        IdCardArt.PrewarmStep();   // 다 계산된 신분증 그림을 한 프레임에 하나씩 텍스처로 (12-17)
        SoundWarm.Step();          // 효과음을 프레임마다 3ms 안에서 미리 푼다 (World/SoundWarm.cs)
        if (GameTime.Paused) return;   // 일시정지 (UI/GameController.PauseScreen.cs): 입력도 시간도 멈춘다
        UpdateMessenger();   // 점장 메신저 (모든 단계)
        UpdateComplaints();  // 고객센터 민원 알림 (GameController.Complaint.cs)
        UpdateIdle();        // 아무것도 하지 않고 그냥 둔다 (GameController.Idle.cs)
        // 위험도에 따라 창밖에 선 사람·냉장고 소리 (StoreWorld.Watchers.cs). 계산대 일을 하는 동안만.
        if (world != null) world.SetRiskAmbience(RunRules.RiskFeel(state.risk, state.day), phase == Phase.Briefing || phase == Phase.Event || phase == Phase.Reaction || phase == Phase.Errand || phase == Phase.Wake);
        if (phase == Phase.Wake) { UpdateWake(); return; }
        if (phase == Phase.Commute) { UpdateCommute(); return; }
        if (phase == Phase.Errand) { UpdateQueue(); UpdateErrand(); return; }
        if (phase == Phase.Patrol && world != null)
        {
            bool caught = Caught || world.CreeperHolds;   // 붙잡혀 얼굴을 보는 중: 고개도 걸음도 내 것이 아니다 (GameController.Threat.cs)
            UpdateWitness();   // 일어나는 일을 끝까지 본다 (GameController.Witness.cs)
            world.SetPatrolInput(!notesOpen && !ChoreBusy && !eatOpen && !caught && !GazeLocked);
            if (!caught && !notesOpen && !ChoreBusy && !eatOpen && !GazeLocked && Input.GetKeyDown(KeyCode.E)) ReportAnomaly();
            if (!caught && !notesOpen && !phoneOpen && !ChoreBusy && !eatOpen && Input.GetKeyDown(KeyCode.R)) { Ui.Click(); AskReturn(); if (phase != Phase.Patrol) return; }   // 커서 없이 돌아가기
            if (!caught) UpdateChores();
            UpdateThreats();   // 시간이 다 되면 여기서 순찰이 끝난다
            UpdateScares();    // 가끔 놀라는 일 (GameController.Scares.cs)
            UpdateSetPiece();  // 공포 연출 (GameController.SetPiece.cs)
            UpdateUnease();    // 불쾌한 일상 (GameController.Unease.cs)
            UpdateJump();      // 깜짝 놀라는 일 (GameController.Jump.cs)
            if (phase == Phase.Patrol) UpdateSkip();   // 돌지 않고 서 있다 (GameController.PatrolSkip.cs)
            UpdatePatrolNote();   // 이상한 일의 글은 끝난 뒤에 짧게 (GameController.PatrolNote.cs)
            return;
        }
        UpdateCounterScare();   // 판단을 받은 손님이 나가는 동안 (GameController.Scares.cs)
        UpdateCounterPiece();   // 손님을 보낸 뒤 조용한 틈 (GameController.CounterPiece.cs)
        if (phase != Phase.Event || current == null) return;

        // 실제 모델이 있는 손님은 그 얼굴로 신분증 사진을 찍고, 없으면 실사 얼굴 사진(Resources/Faces)을 쓴다.
        // 둘 다 없으면 DrawIdCard 가 그림 사진을 그린다.
        if (cardPhotoPending)
        {
            cardPhotoPending = false;
            // 실사 신분증 사진이 먼저 (3D 손님도 이 사진으로 만들었다). 픽셀 계산은 작업 스레드에서 (IdPhoto.PortraitJob). 없으면 손님 모델을 찍는다.
            var job = IdPhoto.PreparePortrait(current, card, IdCards.Glasses(current));
            if (job != null)
                cardPhotoTask = System.Threading.Tasks.Task.Run(() => { job.Run(); IdCardArt.PrintPixels(job.Pixels, IdPhoto.PhotoW, IdPhoto.PhotoH); return job.Pixels; });
            else
            {
                var shot = world != null ? world.TakeIdPhoto(current, card) : null;
                if (shot != null)
                {
                    if (cardPhoto != null) Destroy(cardPhoto);
                    cardPhoto = IdCardArt.Print(shot);   // 카드에 인쇄된 사진처럼 (UI/IdCardArt.cs)
                }
            }
        }
        if (cardPhotoTask != null && cardPhotoTask.IsCompleted)
        {
            var task = cardPhotoTask;
            cardPhotoTask = null;
            if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                if (cardPhoto != null) Destroy(cardPhoto);
                cardPhoto = IdPhoto.ToTexture(task.Result);
            }
            else Debug.LogWarning("신분증 사진 만들기 실패: " + task.Exception);
        }

        // 손님이 계산대 앞에 도착한 뒤부터 대사와 타이머를 시작한다.
        if (!arrived)
        {
            if (world != null && !world.CustomerArrived) return;
            arrived = true;
            arrivedAt = GameTime.Now;
            eventStart = Time.time;
            if (current.dialogue != null && !string.IsNullOrEmpty(current.dialogue.enter)) log.Add(current.dialogue.enter);
            if (cigRequest != null) log.Add(cigRequest);
            SayRequest();
            ServeView();   // 얼굴과 계산대 위 물건이 같이 보이게 고개를 조금 숙인다 (UI/GameController.RegisterScreen.cs)
            QueueOnArrive();
            if (Policing) PoliceArrive();   // 경찰의 말과 물음 (GameController.Police.cs)
        }
        UpdateQueue();
        UpdatePolice();

        if (current.dialogue == null) return;
        float t = Time.time - eventStart;
        // 계산 중 대사는 버튼 없이 자동으로 나온다. 단골의 고정 사실과 위장의 거짓말이 여기 들어 있어서
        // 플레이어가 반드시 보게 한다.
        if (!paid && t >= payAt)
        {
            paid = true;
            if (!string.IsNullOrEmpty(current.dialogue.pay)) log.Add(current.dialogue.pay);
        }
        if (!stareShown && t >= stareAt)
        {
            stareShown = true;
            if (!string.IsNullOrEmpty(current.dialogue.stare_3s)) log.Add(current.dialogue.stare_3s);
        }
        if (!idleShown && t >= idleAt)
        {
            idleShown = true;
            if (!string.IsNullOrEmpty(current.dialogue.idle_10s)) log.Add(current.dialogue.idle_10s);
            if (current.direction != null && current.direction.idle_10s_fx == "light_flicker")
            {
                flicker = true;
                if (world != null) world.SetFlicker(true);
            }
        }
    }

    // ---------------------------------------------------------------- 화면용 글 도우미
    // 화면 그리기는 Assets/Scripts/UI/GameController.Screens.cs

    static string Won(int v)
    {
        string s = Lang.F("{0}원", Mathf.Abs(v).ToString("N0"));
        return v < 0 ? "-" + s : s;
    }

    // 전화가 아닌 이벤트(문밖에 온 것)는 선택지 글을 따로 쓴다
    static string Label(EventData e, string choice)
    {
        if (RunRules.IsDelivery(e) && DeliveryLabel(choice) != null) return DeliveryLabel(choice);   // 물류 입고
        if (RunRules.IsPolice(e) && PoliceLabel(choice) != null) return PoliceLabel(choice);         // 5일차 경찰
        if (e != null && choice == "answer" && !string.IsNullOrEmpty(e.answer_label)) return e.answer_label;
        if (e != null && choice == "ignore" && !string.IsNullOrEmpty(e.ignore_label)) return e.ignore_label;
        return Label(choice);
    }

    static string Label(string choice)
    {
        string s;
        return ChoiceLabels.TryGetValue(choice, out s) ? Lang.T(s) : choice;
    }

    // ---------------------------------------------------------------- 담배 진열장

    // 날마다 진열을 다시 한다: 같은 회차·같은 날이면 같은 배치 (다시 하기에도 같다)
    static int[] BuildRack(int seed, int day, int count)
    {
        var order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        var rng = new System.Random(seed * 31 + day);
        for (int i = count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = order[i]; order[i] = order[j]; order[j] = t; }
        return order;
    }

    int SlotOf(int brand)
    {
        for (int i = 0; i < rackOrder.Length; i++) if (rackOrder[i] == brand) return i;
        return -1;
    }

    static string BrandName(CigaretteBrand b) { return b.family + " " + b.variant; }

    // 손님이 담배를 찾는 말. 뒤로 갈수록 번호 → 이름 → 생김새로 어려워진다.
    string CigaretteRequest(CigaretteBrand b, int qty)
    {
        float roll = Random.value;
        string count = Lang.F("{0}갑", qty);
        if (state.day <= 2 && roll < 0.5f) return Lang.F("{0}번 {1}이요.", (SlotOf(cigWant) + 1), count);
        if (state.day >= 5 ? roll < 0.6f : (state.day >= 3 && roll < 0.5f))
            return Lang.F("{0} 중에 {1} 갑으로 {2}이요. 이름이 기억이 안 나네.", b.family, b.color, count);
        return Lang.F("{0} {1}이요.", BrandName(b), count);
    }

    void PickCigarette(int slot)
    {
        if (rackOrder[slot] == cigWant)
        {
            cigFetched = true;
            if (world != null) world.ShowCigarettes(cigQty);
            rackOpen = false;
            log.Add(Lang.F("({0} {1}갑을 꺼내 건넸다.)", BrandName(repo.Cigarettes[cigWant]), cigQty));
            return;
        }
        log.Add(Lang.F("아뇨, 그거 말고요. {0}", cigRequest));
    }

    // 전에 온 적 있는 단골에게만 물을 수 있다. 위장한 것도 같은 얼굴이라 똑같이 물을 수 있다.
    bool CanAskLast()
    {
        return RunRules.IsRegular(current.npc) && state.MemoryOf(current.npc) != null;
    }

    string AskLastLine()
    {
        if (current.dialogue != null && !string.IsNullOrEmpty(current.dialogue.ask_last)) return current.dialogue.ask_last;
        var m = state.MemoryOf(current.npc);
        var npc = repo.Npc(current.npc);
        string template = npc == null ? null : (m.sold ? npc.recall : npc.recall_refused);
        if (string.IsNullOrEmpty(template)) template = Lang.T("지난번엔 {items} 샀죠.");
        return template.Replace("{items}", m.items);
    }
}
