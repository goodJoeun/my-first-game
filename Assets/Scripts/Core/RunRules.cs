using System.Collections.Generic;

// 7일 회차에서 합의한 규칙 값. 문서: Docs/RULES.md
public static class RunRules
{
    public const int CustomersPerDay = 6;

    // 회차당 최소 등장 (위장 단골은 단골 최소치에 넣지 않는다)
    public const int MinMonsters = 4;          // 위장 단골 포함
    public const int MinMinors = 2;
    public const int MinSuspiciousCalls = 2;
    public const int MinPark = 2;
    public const int MinChoi = 2;
    // 윤 간호사(진짜)는 1~YoonLastDay 일차에만 3~4번 온다. 그 뒤로는 실종됐다 (5일차에 경찰이 찾아와 묻는다, GameController.Police.cs).
    // 실종 뒤에 오는 '윤 간호사'는 위장 단골뿐이다.
    public const int YoonMin = 3, YoonMax = 4, YoonLastDay = 4;

    // 계산대 앞에 서 있는데 CCTV 화면에는 없는 괴물 (appearance.fx 에 no_cctv). CCTV 수칙(R07)이 나오는 5일차부터.
    public const int MinCctvHidden = 1;

    public const int MinDisguises = 2;
    public const int MaxDisguises = 3;
    public const int DisguiseFromDay = 3;

    // 엔딩 문턱값
    public const int TakeoverServed = 3;
    // 해고: 사람을 잘못 내보낸 수. 3 이던 때(12-16 평가)는 손님 판단을 90% 맞히는 사람도 회차 48% 가 해고였다
    // (사람 손님이 회차에 30명 남짓이라 10% 면 평균 3명). 5 면 90% 는 12%, 80% 는 49% (RiskCheck 'misjudged humans' 줄).
    public const int FiredMisjudged = 5;
    // 영업 정지: 미성년자에게 제한 품목을 판 수. 첫 번째 뒤에 점장이 "한 번만 더 그러면 가게 문 닫아요"라고 하는데
    // 한 번에 정지였다(80% 플레이어의 20%). 글대로 두 번째에 (D2/D3_99_settle manager_texts).
    public const int SuspensionSales = 2;
    public const int ReceiverCalls = 2;

    public static readonly string[] Regulars = { "park", "yoon", "choi" };

    // 순찰 이상현상 종류 (StoreWorld.Patrol 에 연출이 있는 것)
    public static readonly string[] AnomalyKinds =
    {
        "light_off", "fridge_open", "counter_object", "standing_figure", "products_reversed", "wet_footprints",
        "phone_off_hook", "clock_backward", "cctv_figure", "handprints", "empty_shelf", "ceiling_stain",
        "storage_door_open", "unseen_steps",
    };
    // 같은 날 함께 나오면 헷갈리는 매장 이상현상 짝 (12-08: 둘 다 바닥의 발자국). 회차 배치에서 한 날에 하나만 고른다
    public static readonly string[][] AnomalyClash = { new[] { "unseen_steps", "wet_footprints" } };
    public static bool AnomalyClashes(string kind, ICollection<string> picked)
    {
        foreach (var pair in AnomalyClash)
            if ((pair[0] == kind && picked.Contains(pair[1])) || (pair[1] == kind && picked.Contains(pair[0]))) return true;
        return false;
    }
    // 바깥 순찰 이상현상 종류 (StoreWorld.Outside 에 연출이 있는 것). 매장 밖 인도·도로·골목·뒷마당을 손전등을 들고 돈다.
    public static readonly string[] OutsideKinds =
    {
        "out_figure", "out_payphone_ring", "out_red_streetlight", "out_manhole_open", "out_road_footprints",
        "out_shutter_open", "out_lying_figure", "out_window_face", "out_eyes", "out_vend_cans",
    };
    public const string PatrolToken = "@patrol";   // DayPlan.sequence 에서 순찰 자리
    public const string OutsideToken = "@outside"; // DayPlan.sequence 에서 바깥 순찰 자리
    // 바깥 순찰이 처음 있는 날 (PLAN_STEAM 5-3, 12-07: 2일차에 몰린 것을 덜려고 2 → 3).
    // 수칙 R11 의 공개일, 바깥 이상현상의 가장 이른 day, 'outside' 칸이 있는 첫날이 모두 이것과 같아야 한다 (DataCheck).
    public const int OutsideFromDay = 3;

    // 데모 (PLAN_STEAM 7단계, 12-08): DEMO 기호로 빌드하면(Editor/BuildGame.Demo) 1~DemoLastDay 일차만 한다. 봇 빌드에서는 명령줄 -demo.
    // 회차 배치(RunPlanner)는 7일치를 그대로 짠다: 그래야 데모의 1~3일차가 정식판과 같다.
    public const int DemoLastDay = 3;
#if DEMO
    public static readonly bool Demo = true;
#else
    public static readonly bool Demo = CmdArgs.Has("-demo");
#endif
    public static bool DemoLocked(int day) { return Demo && day > DemoLastDay; }   // 데모에서 이 날은 할 수 없다 (데모 끝 화면)
    // Steam 상점 App ID (6-6, 사용자가 등록한 뒤 넣는다). 0 이면 데모 끝 화면에 찜하기 단추가 없다
    public const uint StoreAppId = 0;
    // 데모의 App ID (Steam 은 데모에 따로 App ID 를 준다). 이 빌드가 Steam 에 붙는 번호 = SteamAppId. 0 이면 Steam 을 켜지 않는다 (SteamManager)
    public const uint DemoAppId = 0;
#if DEMO
    public const uint SteamAppId = DemoAppId;
#else
    public const uint SteamAppId = StoreAppId;
#endif

    public static bool IsOutside(AnomalyData a) { return a != null && a.area == "outside"; }

    // 그날 그 순찰(매장/바깥)에 배치된 이상현상 종류 (게임의 연출 고르기와 DataCheck·FearCheck 가 같이 쓴다)
    public static List<string> PatrolKinds(Dictionary<string, AnomalyData> anomalies, DayPlan p, bool outside)
    {
        var kinds = new List<string>();
        if (p != null && p.anomalies != null)
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (anomalies.TryGetValue(id, out a) && IsOutside(a) == outside) kinds.Add(a.kind);
            }
        return kinds;
    }
    public const int MissedAnomalyRisk = 1;      // 놓친 이상현상 하나당 위험도
    // 사람을 잘못 내보냄 (12-16 평가: 급여를 뺀 뒤로 사람 거절·벨은 위험도가 그대로라 "애매하면 거절·벨"이 가장 안전했다).
    // 사람을 돌려보내면 +HumanRefuseRisk, 사람에게 벨을 누르면 +HumanAlarmRisk. 그 밤 안에 고객센터 민원 알림이 온다 (GameController.Complaint.cs).
    // 괴물은 계산 +3, 거절 +1(내일 문밖에 온다), 벨 −1 이라 이제 어느 쪽으로 틀려도 그 밤에 값을 치른다.
    // RiskCheck (12-16, 2000회차): 위험도 10 에 한 번이라도 닿는 회차 — 꼼꼼(손님 90%) 5.8→13.2%, 보통(80%) 65.7→88.2%.
    //  벨 +2 로 두면 꼼꼼 20.7%·보통 93.8% 라 너무 가팔라 둘 다 +1.
    public const int HumanRefuseRisk = 1, HumanAlarmRisk = 1;
    public static bool MisjudgedHuman(EventData e, string choice, Outcome o)
    {
        return o != null && !o.correct && e != null && e.truth == "human" && !IsVisitor(e) && (choice == "refuse" || choice == "alarm");
    }
    // 손님·전화 하나를 고른 값의 위험도 (데이터의 risk + 사람을 잘못 내보낸 값). 게임·DataCheck·RiskCheck 가 같이 쓴다.
    public static int ChoiceRisk(EventData e, string choice, Outcome o)
    {
        if (o == null) return 0;
        int r = o.risk;
        if (MisjudgedHuman(e, choice, o)) r += choice == "alarm" ? HumanAlarmRisk : HumanRefuseRisk;
        return r;
    }
    // 잡무 (PLAN_NEXT 4단계, Data/chores). 날마다 순찰 잡무 둘, 고른 잡무마다 이상 변형이 있을 확률
    public const int ChoresPerDay = 2;
    // 회차에 한 번은 꼭 맡는 잡무 (12-10): 새 공간(워크인 냉장고, 창고)이라 회차마다 한 번은 들어가 보게 한다.
    // 회차 시드로 날을 하나씩 정해 두고(서로 다른 날), 그날까지 한 번도 안 나왔으면 그날 넣는다 (RunPlanner.PickChoreIds).
    public static readonly string[] ChoreOnceIds = { "walkin", "backroom" };
    public const int ChoreLastDay = 7;
    public const double ChoreOddChance = 0.5;
    public const int WasteOddRisk = 1;           // 유통기한이 10년 전인 것을 먹었다
    // 잡무의 이상 변형 중 순찰 신고로 찾는 것 (StoreWorld.Chores 에 연출이 있는 것). 놓치면 순찰 이상현상과 같이 위험도.
    public static readonly string[] ChoreOddKinds = { "waste_back", "mop_prints", "walkin_watcher", "recycle_shoes", "freezer_hands", "parcel_moved", "walkin_posters", "storage_figure" };
    // 같은 날 함께 나오면 헷갈리는 짝 (잡무 이상 변형, 순찰 이상현상): 그 날은 그 이상 변형을 고르지 않는다
    public static readonly string[][] ChoreOddClash =
    {
        new[] { "mop_prints", "wet_footprints" }, new[] { "walkin_watcher", "standing_figure" }, new[] { "freezer_hands", "handprints" },
        new[] { "recycle_shoes", "wet_footprints" }, new[] { "parcel_moved", "counter_object" }, new[] { "walkin_posters", "handprints" },
        new[] { "mop_prints", "unseen_steps" }, new[] { "recycle_shoes", "unseen_steps" },
        new[] { "storage_figure", "standing_figure" },
    };
    // 회차 배치의 잡무 한 줄: "잡무[:이상 변형][|단계,단계]" (단계를 고르는 잡무만 | 뒤가 있다). 예: "clean:prints|mop,tray"
    public static string ChoreHead(string entry) { int i = entry.IndexOf('|'); return i < 0 ? entry : entry.Substring(0, i); }
    public static string[] ChoreStepIds(string entry) { int i = entry.IndexOf('|'); return i < 0 ? null : entry.Substring(i + 1).Split(','); }
    // 워크인 냉장고: 안에서 출입문 차임이 울리면 이 시간 안에 계산대로 돌아가야 한다 (늦으면 위험도)
    public const float WalkInChimeSec = 20f;
    public const int WalkInChimeRisk = 1;
    // 신고는 한 순찰(매장·바깥 따로)에 PatrolReportMax 번까지 (12-09, 급여를 뺀 뒤 오인 신고의 대가). 맞든 틀리든 센다.
    // 맞서는 것(VanishOnReport)이 정말 있을 때의 신고와 "이미 기록했다"는 세지 않는다. 한 순찰의 이상현상은 보통 4개 이하.
    public const int PatrolReportMax = 5;
    // 순찰 위협 (PLAN_NEXT 작은 수정, GameController.Threat.cs, 수칙 R10).
    //  제한 시간: 매장 순찰 PatrolLimitSec, 바깥 순찰 OutsidePatrolLimitSec. 다 되면 계산대로 돌아간다 (놓친 것·못 한 일은 평소처럼 센다).
    //  호출벨(bell): 3일차~ 매장 순찰 중 계산대 호출벨이 울린다. BellSec 안에 계산대까지 가거나 순찰을 끝내지 않으면 위험도 +BellRisk.
    //  등 뒤의 형체(stalker): 5일차~ 보지 않을 때만 다가온다. 붙잡히면 위험도 +StalkerRisk 이고 그 순찰은 끝난다(GameController.Threat.cs), 신고하면 사라진다, 놓치면 이상현상처럼 +1.
    // 하루 매장 순찰에 위협은 많아야 하나. 엔딩 조건은 바꾸지 않는다 (위험도에 작게 더할 뿐).
    //  바깥은 길·골목·뒷마당을 왕복해야 해서 매장과 같은 3분이다 (2분 30초는 되돌아가면 늘 모자랐다, 12-06 평가).
    public const float PatrolLimitSec = 180f, OutsidePatrolLimitSec = 180f, PatrolWarnSec = 30f;
    public const int BellFromDay = 3, BellChance = 35, BellRisk = 1;
    public const float BellSec = 20f;
    //  호출벨·워크인 차임은 계산대(호출벨에서 CounterAnswerDist m 안)까지 걸어가면 받은 것이고, 순찰은 그대로 이어진다.
    //  그래서 고르는 일이 된다: 걸어갔다 오는 시간 / 순찰을 끝내고 돌아가기(남은 것은 놓침) / 무시하기(위험도 +BellRisk).
    public const float CounterAnswerDist = 2.2f;

    // 이상 없는 순찰 (12-06 평가): 8번 출구처럼 '아무것도 없는' 순찰이 있어서, 없으면 없다고 판단해야 한다.
    // 회차마다 EmptyFromDay~7일차 중 매장 순찰 하루, 바깥 순찰 하루(같은 날이 아니게), EmptyExtraChance 로 하나 더.
    // 그날은 그 순찰의 이상현상·잡무 이상 변형·등 뒤의 형체가 없다(호출벨·놀람은 있다).
    // 아무것도 신고하지 않고 시간 안에 돌아오면 '이상 없음' 보고다. 정말 없었으면 위험도 EmptyReportRisk.
    public const int EmptyFromDay = 3;
    public const double EmptyExtraChance = 0.4;
    public const int EmptyReportRisk = -1;
    // 놓친 이상현상은 다음 날 같은 순찰(매장/바깥)에 다시 나온다: 순찰을 시작하는 곳(계산대 / 출입문 밖)에서 가장 가까운 자리에.
    // 하루에 ReturnMax 개까지. 등 뒤의 형체·잡무 이상 변형은 다시 나오지 않는다. 또 놓치면 또 +1, 다음 날 또 나온다.
    public const int ReturnMax = 2;
    // 4일차부터 신고는 '기록'만 된다 (12-06): 맞든 틀리든 "기록했다"로 같게 답하고, 이상현상은 그대로 남는다.
    // 맞았는지는 정산에서만 보여 준다. 같은 곳을 또 신고하면 "이미 기록했다"(신고 수에 세지 않는다).
    // 맞서는 것(VanishOnReport)은 그래도 사라진다: 신고가 곧 돌아보고 맞서는 일이라서.
    public const int BlindReportFromDay = 4;
    // 호출벨을 받으러 계산대에 가면 가끔 무언가 있다 (StoreWorld.BellTrace.cs, 12-06): 놀라는 일일 뿐 위험도·신고와 상관없다.
    // 호출벨 첫 날(3일차)은 늘 아무것도 없다. BellTraceFromDay~ BellTraceChance% 로 ring(벨이 한 번 더)·breath(내 자리에서 숨소리),
    // BellCctvFromDay~ cctv(모니터 속 내 바로 뒤에 누가 서 있다) 중 하나.
    public const int BellTraceFromDay = 4, BellTraceChance = 65, BellCctvFromDay = 5;
    public static bool BlindReports(int day) { return day >= BlindReportFromDay; }
    public static bool VanishOnReport(string kind) { return kind == StalkerKind || kind == "out_figure" || kind == "walkin_watcher"; }
    public const int StalkerFromDay = 5, StalkerChance = 40, StalkerRisk = 1;
    public const string StalkerKind = "stalker";
    // 위험도에 따라 매장이 변한다 (StoreWorld.Watchers.cs): 창밖에 선 새카만 사람 수. 형광등은 건드리지 않는다.
    // 밤이 깊어 갈수록 (12-16 재평가: 다 맞히는 사람은 7일 내내 위험도 0~1 이라 창밖 사람·김·냉장고 소리를 한 번도 못 봤다).
    // 위험 체감 효과(창밖 사람·김·냉장고 소리·비네트…)만 그날의 바닥값까지는 나온다. 위험도 숫자·배드 엔딩은 그대로다.
    // 바닥은 6 까지라 7~ 의 냉장고 불 깜빡임·화면 가장자리 어둠과 9 의 심장 소리·색 빠짐은 실제 위험도로만 나온다.
    static readonly int[] NightFeel = { 0, 0, 0, 0, 3, 4, 5, 6 };   // 날짜(1~7)별
    public static int RiskFeel(int risk, int day) { return System.Math.Max(risk, NightFeel[System.Math.Min(System.Math.Max(day, 0), NightFeel.Length - 1)]); }

    public static int RiskWatchers(int risk) { return risk >= 9 ? 4 : risk >= 7 ? 3 : risk >= 5 ? 2 : risk >= 3 ? 1 : 0; }
    // 창밖 사람은 한자리에 오래 있지 않는다: 이만큼 보다가 떠나고(보이지 않을 때), 잠시 뒤 다른 자리로 다시 온다 (StoreWorld.Watchers.cs)
    public const float WatcherStayMin = 25f, WatcherStayMax = 70f, WatcherAwayMin = 8f, WatcherAwayMax = 22f;

    // 가끔 놀라는 일 (GameController.Scares.cs, StoreWorld.Scares.cs). 이상현상이 아니라 신고할 것도, 급여·위험도도 없다.
    // 소리와 잠깐의 움직임뿐이고 달라진 채로 남는 것은 없다(구르던 캔도 멈춘 뒤 안 보는 사이 없어진다. 충돌체가 없어 신고하면 "너무 멀다").
    // 순찰(매장·바깥) 한 번에 평균 ScarePerPatrol[day] 번, 날이 갈수록 조금씩 는다. 첫 ScareFirstSec 초는 비우고 ScareGapSec 초 넘게 띄운다.
    // 호출벨·워크인 차임이 울리는 동안, 등 뒤의 형체가 있는 동안은 미룬다.
    // 계산대: 손님이 판단을 받고 나가는 동안(Reaction)에만, 하루 많아야 한 번 CounterScareChance[day]% (판단 단서와 겹치지 않게).
    // 6~7일차는 늘리지 않고 조용한 틈을 남긴다: 7일차 매장 순찰 128초에 6번(21초마다)이 되자 '소리 = 무시'로 익숙해졌다 (12-06 평가).
    public static readonly float[] ScarePerPatrol = { 0f, 0f, 0.6f, 1.0f, 1.3f, 1.5f, 1.6f, 1.7f };
    public static readonly int[] CounterScareChance = { 0, 0, 40, 40, 45, 60, 75, 85 };   // 12-10: 2일차도 (계산대 연출이 쉬는 날)
    public const float ScareFirstSec = 10f, ScareGapSec = 28f;
    // 종류와 나오는 날 (매장 / 바깥 / 계산대). 잡무 중에만 나는 것은 ScareChore 에 따로 둔다.
    // flicker: 매장 형광등이 다 같이 잠깐 깜빡인다 (하나만 꺼진 채 남는 '꺼진 형광등' 이상현상과 다르다 — R10).
    // out_store_dark: 바깥에서 볼 때 매장 불이 잠깐 다 꺼졌다 켜진다.
    public static readonly string[] ScareInside = { "can_fall:2", "ceiling:2", "storage_knock:3", "freezer:3", "curtain:3", "flicker:3", "music_dip:5" };
    public static readonly string[] ScareOutside = { "out_can:2", "out_car:2", "out_trash:3", "out_store_dark:3", "out_steps:4", "out_glass:5" };
    public static readonly string[] ScareCounter = { "cctv_glimpse:2", "ceiling:3", "storage_knock:3", "can_fall:4", "freezer:4", "music_dip:5" };   // cctv_glimpse: 계산대 CCTV 화면 속에만 잠깐 (12-10)
    // 잡무를 하는 동안(F 를 누르고 일하는 몇 초) 바로 곁에서 나는 것: 잡무 한 단계를 시작할 때마다 ChoreScareChance[day]% 로
    // 그 단계 도중에 하나 (한 순찰에 ChoreScareMax[day] 번까지, 다른 놀람과 ChoreScareGapSec 초 넘게 띄운다).
    //  shelf_spill  가까운 진열대에서 물건이 우르르 떨어진다 (4일차부터는 반대쪽에서 밀어낸 듯 튀어나오고 건너편 통로에서 발소리)
    //  flicker      형광등이 다 같이 떨리다 잠깐 꺼진다 (5일차부터는 꺼진 사이 바로 등 뒤에서 숨소리)
    //  microwave    조리대 전자레인지가 혼자 삑삑 켜져 돌다가 띵
    //  breath       바로 등 뒤에서 숨소리
    public static readonly string[] ScareChore = { "shelf_spill:2", "flicker:3", "microwave:3", "breath:4" };
    public static readonly int[] ChoreScareChance = { 0, 0, 22, 28, 32, 36, 40, 42 };
    public static readonly int[] ChoreScareMax = { 0, 0, 1, 1, 1, 2, 2, 2 };
    public const float ChoreScareGapSec = 18f;
    // 12-10 (REVIEW_FEAR_1210 3): 순찰 놀람·잡무 중 놀람·연출이 처음 1분에 몰려(4일차 매장 48초에 다섯) 그 뒤 1~1.5분은 걷기만 했다.
    // 순찰 놀람은 순찰 시간을 토막 내 토막마다 하나, 연출의 신호가 난 뒤 SetPieceQuietSec 초는 다른 놀람이 쉬고,
    // 잡무 중 놀람은 앞의 놀람과 ChoreScareAfterSec 초 넘게 띄운다 (전엔 6초).
    public const float SetPieceQuietSec = 20f, ChoreScareAfterSec = 12f;
    public const float ScareInsideFirstSec = 45f;   // 매장 순찰 놀람의 첫 토막 시작 (봇 12-10: 매장 순찰 놀람의 61%가 처음 60초에)

    // 계산대 연출 (GameController.CounterPiece.cs, StoreWorld.CounterPiece.cs). 12-10 REVIEW_FEAR_1210 1:
    // 손님 시간(하루의 절반)에는 소리 놀람뿐이고 첫 센 장면이 2일차 순찰(15분)이었다. 그래서 손님이 나간 뒤 하루 한 번,
    // 그날 손님 시간이 가장 긴 토막의 가운데쯤에서 (1일차는 셋째 손님 뒤) 조용한 틈을 하나 만든다. 대화창을 내리고 끝나면 한 줄 적는다.
    // 놀람처럼 이상현상이 아니다: 신고할 것도, 위험도도, 남는 것도 없다. 2일차는 쉰다(첫 순찰의 '계산대 안의 나'가 처음 보는 나다).
    //  door_steps  1 아무도 없는데 출입문 차임. 젖은 맨발 자국이 하나씩 찍히며 계산대 바로 앞까지 와서 멈추고, 호출벨이 한 번 (1일차 그림자 손님의 '차임 없음'과 짝)
    //              2 그리고 CCTV 화면 속, 발자국이 멈춘 계산대 앞에 누가 서서 나를 본다 (내 눈앞에는 아무도 없다). 숨소리
    //  cctv_behind 1 CCTV 모니터가 지직거리고 화면 속 내 바로 뒤에 누가 서 있다 (계산대에서는 뒤를 돌아볼 수 없다). 모니터를 보면 지직, 없다
    //              2 내 어깨 바로 뒤에 얼굴을 대고 선다. 보든 안 보든 끝에 귓가에서 숨소리
    //  desk_rise   1 계산대 밑에서 손톱 긁는 소리, 똑, 똑. 한참 조용하다가 바로 앞에서 새카만 것이 벌떡 일어선다. 불이 들어오면 없다
    //              2 깜깜해졌다 켜지면 계산대 위로 몸을 내밀고 더 가까이. (12-15: 유리 밖의 나 glass_me 를 뺐다 — 사용자: 창문의 실루엣은 무섭지 않다)
    //  cctv_aisle  1 계산대 CCTV 화면 속 가운데 통로 끝에 누가 서 있다. 모니터를 보는 동안엔 가만히, 눈을 떼면 지직 하고 한 칸씩 다가온다.
    //                계산대 앞 통로 끝까지 와서 한참 보면 없다 (눈앞의 통로는 내내 비어 있다. 빈 통로에서 발 끄는 소리만) 12-10
    //              2 끝내 계산대 바로 앞(손님 자리)까지. 모니터에서 눈을 떼 앞을 보면 한순간 진짜로 눈앞에 서 있다
    // 7일치를 회차 씨앗으로 한 번에 정한다 (CounterPiecePlan): 안 나온 것부터, 어제 것은 피하고, 다시 나오면 한 단계 위 (늦은 날은 처음이어도 2).
    //  cctv_turn   1 CCTV 가 지직거리다 화면 속 내 앞 통로에 등을 돌린 새카만 것. 모니터로 보면 천천히 돌아서서 계산대까지 걸어온다 (멈추지 않는다)
    //              2 계산대 앞에 서면, 앞을 볼 때 한순간 진짜로 서 있다 (12-16 사용자)
    //  runner_visit (배치에 없다) 바깥에서 나에게 달려온 것이 있던 날, 계산대로 돌아와 그것이 손님으로 와서 묻는다 (StoreWorld.RunnerVisit.cs)
    //  under_hand  1 발끝을 톡톡, 내려다보면 하얀 손이 계산대 밑으로 / 2 + 발목을 잡아당긴다 (StoreWorld.CounterMore.cs)
    //  twin_queue  1 지갑을 찾는 손님 뒤 줄에 똑같은 사람, 눈을 떼면 없다 / 2 + 손님 어깨 바로 뒤에 붙어 있다
    //  repeat_visit 1 같은 손님이 두 번 와서 똑같이 묻는다, 고개가 더 꺾여 / 2 세 번, 마지막엔 나가지 않는다
    public static readonly string[] CounterPieces = { "door_steps:1", "cctv_behind:3", "desk_rise:3", "cctv_aisle:3", "cctv_turn:3", "under_hand:2", "twin_queue:3", "repeat_visit:2" };
    public const int CounterPieceMaxLevel = 2;
    public const int CounterPieceRestDay = 2;

    // 앞서 나온 단계보다 하나 위. 늦은 날(SetPieceLevel2FromDay~)에는 처음 나와도 단계 2 (12-10: 넷이 되자 5일차에 처음 나오는 것이 생겼다)
    public static int CounterPieceLevel(int prev, int day)
    {
        return System.Math.Min(CounterPieceMaxLevel, System.Math.Max(prev + 1, day >= SetPieceLevel2FromDay ? 2 : 1));
    }

    // [day] = "kind:level" ("" 이면 그날은 없다)
    public static string[] CounterPiecePlan(int seed)
    {
        var plan = new string[8];
        var rng = new System.Random(seed ^ 0x2C0A71E);
        var level = new Dictionary<string, int>();
        var shown = new HashSet<string>();   // '아직 안 나온 것부터'의 나온 것. 1일차 것은 넣지 않는다 (아래)
        string yesterday = null;
        for (int d = 1; d < plan.Length; d++)
        {
            plan[d] = "";
            if (d == CounterPieceRestDay) { yesterday = null; continue; }
            var all = new List<string>();
            foreach (var k in ScareKinds(CounterPieces, d)) if (k != yesterday) all.Add(k);
            if (all.Count == 0) continue;
            var fresh = all.FindAll(k => !shown.Contains(k));
            var pool = fresh.Count > 0 ? fresh : all;
            string pick = pool[rng.Next(pool.Count)];
            int prev;
            level.TryGetValue(pick, out prev);
            int lv = CounterPieceLevel(prev, d);
            level[pick] = lv;
            // 1일차는 언제나 젖은 발자국 단계 1(그날 나올 수 있는 것이 그것뿐)이라 나온 것으로 치지 않는다: 3일차부터 다른 것들과 같이 처음 것처럼 뽑혀
            // 다시 나오면 단계 2(CCTV 속 그 자리에 선 사람). 12-19: 계산대 연출이 여덟이 되자(12-16) 3~7일차 다섯 날을 늘 처음 것이 채워
            // 젖은 발자국 단계 2가 어느 회차에도 안 나왔다 (DataCheck). 순찰을 건너뛴 벌(GameController.PatrolSkip)로만 나왔다.
            if (d > 1) shown.Add(pick);
            plan[d] = pick + ":" + lv;
            yesterday = pick;
        }
        return plan;
    }

    // 바깥 이상현상이 다가가면 움직인다 (StoreWorld.OutsideFear.cs). 이상현상 자체·신고·놓친 것의 셈은 그대로다.
    //  out_figure: RunnerFromDay 부터는 나를 보면 뛰어온다. 몇 m 앞에서 멈칫했다가 달려들고, 붙잡히면 위험도 +OutsideCatchRisk 이고 그 순찰은 끝난다
    //              (놓친 것으로는 세지 않는다 — 등 뒤의 형체와 같다). 그 전 날에는 고개를 돌려 나를 따라 보며 몇 걸음 다가온다.
    //  out_window_face: 방 안쪽에 서 있다가 가까이 가면 유리로 달려들어 두 손바닥으로 친다.
    //  out_shutter_open: 셔터 밑 얼굴이 어둠으로 물러나고, 셔터가 덜컹 흔들리며 손이 바닥을 긁고 뻗어 나왔다가 더 다가가면 들어간다.
    //  out_eyes: 손전등으로 똑바로 비추면 감았다가 더 가까운 곳에서 다시 뜬다 (처음엔 바닥 가까이, 다음엔 눈높이).
    //  out_lying_figure: 가까이 가면 고개를 홱 돌려 나를 보고 따라 본다. 6일차부터는 바로 곁에서 상체가 들린다.
    public const int RunnerFromDay = 4, OutsideCatchRisk = 1;
    public const float RunnerSpeed = 4.6f, RunnerHaltDist = 3.4f, RunnerHaltSec = 1.4f, RunnerSeeDist = 20f;
    public static int ScareCount(int day, double roll)
    {
        float e = ScarePerPatrol[System.Math.Max(0, System.Math.Min(day, ScarePerPatrol.Length - 1))];
        int n = (int)System.Math.Floor(e);
        return n + (roll < e - n ? 1 : 0);
    }
    public static List<string> ScareKinds(string[] table, int day)
    {
        var list = new List<string>();
        foreach (var k in table)
        {
            int c = k.IndexOf(':');
            if (int.Parse(k.Substring(c + 1)) <= day) list.Add(k.Substring(0, c));
        }
        return list;
    }

    // 공포 연출 (12-07, GameController.SetPiece.cs, World/StoreWorld.SetPiece.cs). 놀람처럼 이상현상이 아니다:
    // 신고할 것도, 급여·위험도도 없고, 달라진 채 남는 것도 없다 (보고 나면 사라진다). 엔딩 조건과 상관없다.
    // 워크인 전단처럼 '안 보는 사이' 소리가 나고, 돌아보면 무언가 있다. 순찰 하나에 많아야 하나.
    // 무서운 순간이 운에 달려 있지 않게 (FearCheck 시뮬레이션: 2·3일차 순찰엔 강한 순간이 거의 없었고, 4~7일차에도 매장 순찰의 15~48%,
    // 바깥 순찰의 21~35%가 강한 순간 없이 끝났다):
    //  SetPieceFromDay 부터는 그 순찰에 강한 것(StrongPlanned)이 배치되지 않았으면 반드시 하나, 배치돼 있어도 SetPieceExtraToDay 일차까지 SetPieceExtraChance%.
    //  2일차는 매장 순찰에 SetPieceDay2Chance% 로 하나. 바깥 순찰이 3일차로 미뤄져(PLAN_STEAM 5-3) 60 → 80.
    //  12-08 (PLAN_RELEASE 3-1): 데모의 첫 센 장면이 3일차(사람 시간 25분 넘어)라 2일차를 100% 로, 그날 후보는 counter_me 하나(단계 2: 계산대 안의 나).
    //  얼음 두드림은 3일차부터.
    //  어느 것이 나올지는 회차를 새로 시작할 때 7일치를 한 번에 정한다 (PlanSetPieces, PLAN_STEAM 2-1): 그 회차에 덜 나온 것부터,
    //  어제 나온 것은 다른 것이 있으면 피한다. 예전 저장 파일은 그날그날 SetPiece (회차마다 섞은 차례를 날마다 한 칸씩 민다).
    //  매장 (잡무를 하는 동안 시작한다. 하는 동안은 고개를 돌릴 수 없다)
    //   counter_me        아무도 없는 계산대에서 바코드 찍는 소리. 2일차부터(12-08, 전엔 4일차) 계산대를 보는 순간 불이 깜빡이고, 그 한순간 계산대 안 내 자리에
    //                     초록 조끼를 입은 내가 서서 나를 본다
    //   ice_knock         냉동고에 얼음을 채우는 동안 얼음 봉지 밑, 냉동고 안쪽에서 두드린다 (4일차부터는 돌아서면 뚜껑을 안에서 한 번 더)
    //   parcel_me         송장의 받는 사람이 내 이름, 보내는 곳이 이 매장, 보낸 날이 내일. 그리고 상자 안에서 두드린다
    //   photo_me          일하는 동안 주머니 속 휴대폰이 떨고, 일을 마치면 모르는 번호가 보낸 사진: 방금 일하던 내 뒷모습 (매장 안, 내 뒤에서 찍었다).
    //                     6일차부터는 사진 속 내 바로 뒤에 새카만 사람이 서 있다
    //   cctv_me           계산대 쪽 CCTV 모니터가 지직거린다. 모니터를 보면 화면 속 내가(늘 나를 따라 하는 CCTV 속 나) 나를 따라 하지 않고
    //                     멈춰 서서 천천히 카메라 쪽으로 돌아서 렌즈를 올려다본다 (2단계: 화면이 튈 때마다 카메라에 더 가까이, 마지막엔 카메라 바로 밑). 지직, 하고 다시 나를 따라 한다
    //   tag_door          창고 문 밑에서 플라스틱 긁히는 소리. 가 보면 문 밑으로 내 사원증이 반쯤 밀려 나와 있다 (내 사진, 이름 칸은 손톱으로 긁혔다).
    //                     주우려고 다가가면 문 밑으로 홱 끌려 들어간다 (2단계: 그리고 문 안쪽에서 쿵)
    //   shadow_me         오래 걸리는 일(2.4초~)을 하는 동안 일하는 자리에 비친 내 그림자 뒤로 그림자가 하나 더 다가와 선다 (뒤에서 숨소리).
    //                     일을 마치고 돌아보면 아무도 없다. 12-09 (PLAN_RELEASE 3-1 A: 3일차 이후 되풀이를 줄이려고 매장 것을 하나 더)
    //   잡무에 매인 것(ice_knock·parcel_me)은 그 잡무가 있는 날만 나온다.
    //  바깥
    //   out_store_me      매장 불이 다 꺼졌다 깜빡이며 돌아오는 사이 유리문 바로 안쪽에 초록 조끼를 입은 내가 서서 나를 본다
    //   out_glass_writing 매장 앞이 안 보이는 곳(골목·뒷마당)에 있는 동안 멀리서 유리를 손가락으로 문지르는 소리. 돌아와 보면
    //                     출입문 왼쪽 유리 안쪽에 김이 서려 있고 손가락 글씨 '들어오지 마'(6일차~ '왜 나갔어'). 밖에서 읽히게 썼다.
    //                     보고 있으면 그 아래에 한 글자씩 한 줄이 더 써지고 유리 안쪽에서 두드린다
    //   out_bus           안 보는 사이 정류장에 불이 다 꺼진 버스가 선다 (치익, 공회전). 보면 버스 안 불이 한순간 켜지고, 창가마다 앉은 사람이
    //                     이쪽을 본다. 내 쪽 창 하나엔 초록 조끼를 입은 내가. 다시 켜지면 비어 있다 (2단계: 빈자리 없이 꽉 차 있다). 그리고 불 꺼진 채 떠난다
    //   out_cctv_pole     골목 벽의 방범 카메라(늘 있다)가 내가 움직이는 대로 따라 돈다. 내가 멈추면 카메라는 계속 돌아 등 뒤 어둠을 향하고,
    //                     돌아보면 한순간 거기 누가 서 있다 (StoreWorld.SetPieceOutside.cs)
    //   out_store_call    골목·뒷마당에 있는 동안 휴대폰이 울린다. 걸어온 번호는 이 매장 전화다 (매장엔 아무도 없다).
    //                     이것만 중간 세기다(SetPieceMid): 센 것이 없는 순찰을 채우는 자리에는 고르지 않는다 (PlanSetPieces)
    //   out_vend          안 보는 사이 길 건너 자판기에서 캔 떨어지는 소리가 이어진다. 보면 자판기 불빛 앞에 누가 등을 지고 서서
    //                     버튼을 누르고 있다 (StoreWorld.Vend.cs, 12-10 사용자 요청)
    //  그 순찰의 이상현상과 같은 자리·같은 화면을 쓰는 연출은 고르지 않는다 (SetPieceClash)
    public static readonly string[] SetPieceStore = { "counter_me:2", "ice_knock:3", "parcel_me:3", "photo_me:4", "cctv_me:3", "tag_door:3", "shadow_me:3" };
    public static readonly string[] SetPieceOutside = { "out_store_me:3", "out_glass_writing:4", "out_bus:3", "out_cctv_pole:3", "out_store_call:3", "out_vend:3" };
    public const int SetPieceFromDay = 3, SetPieceDay2Chance = 100, SetPieceExtraChance = 30, SetPieceExtraToDay = 5;
    public const int SetPieceAlwaysFromDay = 6;   // 12-10: 이날부터는 순찰마다 연출 하나 (센 것이 배치돼 있어도)
    public const int FullCounterUiFromDay = 2;   // 이날부터 계산대 단추·조작 안내를 처음부터 다 보인다 (1일차는 처음 필요할 때, PLAN_RELEASE 3-2)
    public const int CounterMeSeenFromDay = 2;   // counter_me 에서 내가 보이기 시작하는 날 (그 전엔 소리만): 단계 2 의 바닥. 12-08 PLAN_RELEASE 3-1 에서 4 → 2
    public const int PhotoSomeoneFromDay = 6;    // photo_me 사진 속 내 뒤에 누가 서 있기 시작하는 날: 단계 2 의 바닥

    // 연출 단계 (12-07, PLAN_STEAM 2-2). 같은 연출이 다시 나오면 그 회차에 앞서 보여 준 단계보다 하나 위 (SetPieceMaxLevel 까지).
    // 날짜로 정한 바닥(SetPieceFloor)보다 낮지는 않다: 늦은 날 처음 나와도 예전보다 약해지지 않게. shown: GameState.setPiecesShown ("counter_me:2")
    //  counter_me        1 바코드 소리만 / 2 깜빡일 때 계산대 안의 나 / 3 깜빡일 때마다 내가 다가온다: 계산대 안 → 앞 → 내 눈앞
    //  ice_knock         1 얼음 밑 두드림 / 2 돌아서면 뚜껑을 안에서 쿵
    //  parcel_me         1 내 이름 송장, 상자 안 두드림 / 2 들어 올리면 손톱으로 긁는다
    //  photo_me          1 내 뒷모습 사진 / 2 사진 속 내 바로 뒤에 새카만 사람
    //  out_store_me      1 깜빡일 때 유리 안쪽의 나 / 2 깜빡일 때마다 내 앞으로 따라와 유리에 붙고, 불이 돌아오면 내 등 뒤에서 숨소리
    //  out_glass_writing 1 '들어오지 마', 보는 앞에서 아래에 '아직', 안에서 똑 / 2 '왜 나갔어', 보는 앞에서 '들어와', 안에서 손바닥으로 쾅 쾅
    //  cctv_me           1 화면 속 내가 멈춰 카메라 쪽으로 돌아서 렌즈를 올려다본다 / 2 그리고 화면이 튈 때마다 카메라에 더 가까이, 마지막엔 카메라 바로 밑
    //  tag_door          1 문 밑의 내 사원증이 다가가면 끌려 들어간다 / 2 그리고 문 안쪽에서 쿵, 문이 들썩인다
    //  out_bus           1 한순간 켜진 불에 창가마다 이쪽을 보는 사람과 나, 다시 켜지면 비었다 / 2 다시 켜지면 빈자리 없이 꽉 차 이쪽을 본다
    //  out_cctv_pole     1 따라 돌다 등 뒤 어둠(3.6m), 돌아보면 한순간 사람 / 2 등 뒤 1.7m, 카메라가 도는 동안 바로 뒤에서 숨소리
    //  out_store_call    1 매장 번호로 걸려 온 전화, 부재중 / 2 끊긴 뒤 그 번호로 문자 '밖에 추워요. 들어와요.'
    //  out_vend          1 한참 보면 자판기 불이 깜빡, 아무도 없고 덜컹 — 발치로 캔이 굴러온다 / 2 깜빡일 때마다 돌아서 나를 보고 → 길 한가운데로 다가오고 → 없다. 발치로 캔이 굴러온다
    //  shadow_me         1 내 그림자 뒤로 그림자가 다가와 선다 / 2 그 그림자가 고개를 내 그림자 어깨 옆으로 기울이고 손을 내 그림자 어깨에 얹는다, 돌아서면 뒤쪽 등이 한 번 깜빡
    public static int SetPieceLevel(string kind, int day, IList<string> shown)
    {
        int prev = 0;
        if (shown != null)
            foreach (var s in shown)
            {
                int i = s.LastIndexOf(':'), l;
                if (i > 0 && s.Substring(0, i) == kind && int.TryParse(s.Substring(i + 1), out l) && l > prev) prev = l;
            }
        return System.Math.Min(SetPieceMaxLevel(kind), System.Math.Max(SetPieceFloor(kind, day), prev + 1));
    }

    // 12-10 (REVIEW_FEAR_1210 2): 단계는 다시 나와야만 올랐는데 되풀이를 줄인 뒤로 거의 다시 나오지 않아, 3일차와 7일차가 같은 세기였다.
    // 그래서 SetPieceLevel2FromDay 부터는 모두 단계 2, 마지막 날(SetPieceFinaleDay) 계산대 안의 나는 단계 3 (내 눈앞까지 다가온다).
    public const int SetPieceLevel2FromDay = 5, SetPieceFinaleDay = 7;
    public static int SetPieceFloor(string kind, int day)
    {
        int f = 1;
        switch (kind)
        {
            case "counter_me": f = day >= SetPieceFinaleDay ? 3 : day >= CounterMeSeenFromDay ? 2 : 1; break;
            case "ice_knock": case "parcel_me": f = day >= 4 ? 2 : 1; break;
            case "photo_me": f = day >= PhotoSomeoneFromDay ? 2 : 1; break;
        }
        if (day >= SetPieceLevel2FromDay) f = System.Math.Max(f, 2);
        return System.Math.Min(f, SetPieceMaxLevel(kind));
    }

    public static int SetPieceMaxLevel(string kind) { return kind == "counter_me" ? 3 : 2; }

    // 중간 세기 연출 (FearCheck 점수 3~5): 그 순찰에 센 것이 없어 연출이 그 자리를 채워야 할 때는 고르지 않는다
    public static bool SetPieceMid(string kind) { return kind == "out_store_call"; }

    // 그 순찰의 이상현상과 부딪치는가 (같은 자리·같은 화면을 쓴다. 연출을 이상현상으로, 이상현상을 연출로 여기지 않게)
    //  cctv_me  ↔ 'CCTV에만 보이는 사람' (CCTV 화면)
    //  tag_door ↔ '열린 창고 문' (문 밑)
    //  out_bus  ↔ '도로 위 맨발 자국'·'창 안쪽 하얀 사람' (버스가 도로와 건너편 창을 가린다)
    //  out_cctv_pole ↔ '서 있는 사람'·'어둠 속 눈' (등 뒤 어둠에 한순간 선 사람을 이상현상으로 여기지 않게, 골목 안쪽을 같이 쓴다)
    //  out_vend ↔ '줄지어 선 캔'(같은 자판기)·'바깥에 서 있는 사람' (자판기 앞의 사람을 이상현상으로 여기지 않게)
    //  shadow_me ↔ '서 있는 사람' (돌아본 매장에 정말 사람이 서 있으면 그림자의 주인으로 여긴다). 순찰 위협 '등 뒤의 형체'도 피한다 (SetPieceNotWith)
    public static bool SetPieceClash(string kind, ICollection<string> kinds)
    {
        if (kinds == null) return false;
        switch (kind)
        {
            case "cctv_me": return kinds.Contains("cctv_figure");
            case "tag_door": return kinds.Contains("storage_door_open");
            case "out_bus": return kinds.Contains("out_road_footprints") || kinds.Contains("out_window_face");
            case "out_cctv_pole": return kinds.Contains("out_figure") || kinds.Contains("out_eyes");
            case "shadow_me": return kinds.Contains("standing_figure");
            case "out_vend": return kinds.Contains("out_vend_cans") || kinds.Contains("out_figure");
        }
        return false;
    }

    // 그 순찰의 위협과 같이 나오면 안 되는 연출: 등 뒤 그림자는 '등 뒤의 형체'(돌아보면 안 된다)와 헷갈린다
    static bool SetPieceNotWith(string kind, string threat) { return kind == "shadow_me" && threat == StalkerKind; }
    // 바깥에서 다가가면 움직이는(덮치는) 이상현상: 이것이 있는 바깥 순찰은 강한 순간이 있다
    public static readonly string[] StrongOutside = { "out_shutter_open", "out_lying_figure", "out_window_face", "out_eyes" };

    // 그 순찰에 강한 순간이 배치돼 있는가 (회차 배치·순찰 위협만 본다. 그때그때 굴리는 놀람은 넣지 않는다)
    public static bool StrongPlanned(int day, bool outside, ICollection<string> kinds, IList<string> chores, string threat)
    {
        if (outside)
        {
            if (kinds != null)
                foreach (var k in kinds)
                    if (System.Array.IndexOf(StrongOutside, k) >= 0 || (k == "out_figure" && day >= RunnerFromDay)) return true;
            return false;
        }
        if (threat == StalkerKind) return true;
        if (chores != null)
            foreach (var c in chores)
            {
                var h = ChoreHead(c);
                if (h == "walkin:watcher" || h == "walkin:posters" || h == "backroom:figure") return true;
            }
        return false;
    }

    // 그날 그 순찰의 공포 연출 ("" 이면 없다). kinds: 그 순찰의 이상현상 종류, chores: 회차 배치의 잡무 줄(단계까지), threat: PatrolThreat.
    // 회차 시드와 날로 정해서 그 날을 다시 해도 같다.
    // 예전 저장 파일(DayPlan.setpiece_planned 가 false)만 쓴다. 잡무에 매인 것이 되면 그것을, 아니면 아무 잡무에나 되는 것을 날마다 번갈아.
    public static string SetPiece(int seed, int day, bool outside, ICollection<string> kinds, IList<string> chores, string threat)
    {
        if (!SetPieceDue(seed, day, outside, kinds, chores, threat)) return "";
        var all = ScareKinds(outside ? SetPieceOutside : SetPieceStore, day).FindAll(k => !SetPieceClash(k, kinds) && !SetPieceNotWith(k, threat) && !SetPieceChoreClash(k, chores));
        var bound = all.FindAll(k => SetPieceBound(k) && SetPieceFits(k, chores));
        var pick = bound.Count > 0 ? bound : all.FindAll(k => !SetPieceBound(k));
        if (pick.Count == 0) return "";
        int start = (int)(((long)seed * 2654435761L) & 0x7fffffff) % 101 + day;
        return pick[start % pick.Count];
    }

    // 그 순찰에 연출이 나오는가 (SetPiece 와 PlanSetPieces 가 같이 쓴다: 나올 날·확률·강한 순간이 이미 있는지)
    static bool SetPieceDue(int seed, int day, bool outside, ICollection<string> kinds, IList<string> chores, string threat)
    {
        if (day < 2) return false;
        var rng = new System.Random(unchecked(seed * 613 + day * 7331 + (outside ? 977 : 0) + 29));
        int roll = rng.Next(100);
        if (day < SetPieceFromDay) return !outside && roll < SetPieceDay2Chance;
        if (day >= SetPieceAlwaysFromDay) return true;   // 12-10: 늦은 날은 센 이상현상·위협이 있어도 연출 하나 (그날의 절정이 운에 달리지 않게)
        return !(StrongPlanned(day, outside, kinds, chores, threat) && (day > SetPieceExtraToDay || roll >= SetPieceExtraChance));
    }

    // 그 순찰에 나올 수 있는 연출 (나오지 않는 순찰이면 빈 목록). 잡무에 매인 것은 그 잡무가 있을 때만, 이상현상과 부딪치는 것은 빼고
    public static List<string> SetPieceCandidates(int seed, int day, bool outside, ICollection<string> kinds, IList<string> chores, string threat)
    {
        if (!SetPieceDue(seed, day, outside, kinds, chores, threat)) return new List<string>();
        return ScareKinds(outside ? SetPieceOutside : SetPieceStore, day).FindAll(k => (!SetPieceBound(k) || SetPieceFits(k, chores)) && !SetPieceClash(k, kinds) && !SetPieceNotWith(k, threat) && !SetPieceChoreClash(k, chores));
    }

    // 회차 7일치 연출을 한 번에 정한다 (12-07, PLAN_STEAM 2-1). 그날 그 순찰에 나오는지는 SetPiece 와 같다(SetPieceDue).
    // 고르는 차례: 어제 나온 것이 아닌 것 → 나와도 이미 보여 준 단계가 되풀이되지 않는 것(SetPieceLevel, 2-2) → 그 회차에 덜 나온 것
    // → 잡무에 매인 것(그 잡무가 있는 날이 드물다) → 회차 시드로 섞은 차례.
    // 그래서 후보가 다 떨어지기 전에는 같은 연출이 다시 나오지 않고, 다른 것이 있으면 이틀 연속 나오지 않으며, 다시 나오면 되도록 다른 단계다.
    // (단계는 보여 줄 것으로 셈한다. 게임에서 신호가 나기 전에 순찰이 끝나면 그 단계는 다음에 나온다)
    // seed: 게임은 저장 파일의 rackSeed (순찰 위협과 같은 시드), 검사는 회차 시드. kindsOf(그날 배치, 바깥?) = 그 순찰의 이상현상 종류.
    public static void PlanSetPieces(int seed, List<DayPlan> plan, System.Func<DayPlan, bool, List<string>> kindsOf)
    {
        if (plan == null) return;
        var used = new Dictionary<string, int>();
        var yesterday = new HashSet<string>();
        var shown = new List<string>();
        var rng = new System.Random(unchecked(seed * 389 + 17));
        for (int day = 1; day <= 7; day++)
        {
            var p = plan.Find(x => x.day == day);
            if (p == null) { yesterday.Clear(); continue; }
            var today = new HashSet<string>();
            foreach (bool outside in new[] { false, true })
            {
                string pick = "";
                bool has = p.sequence == null || p.sequence.Count == 0 || p.sequence.Contains(outside ? OutsideToken : PatrolToken);
                if (has)
                {
                    var kinds = kindsOf(p, outside);
                    string threat = outside ? "" : PatrolThreat(seed, day, kinds, p.chores, p.empty_store);
                    var cands = SetPiecePlanCandidates(seed, day, outside, kinds, p.chores, threat);
                    for (int i = cands.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = cands[i]; cands[i] = cands[j]; cands[j] = t; }
                    int best = int.MaxValue;
                    foreach (var k in cands)
                    {
                        int u;
                        used.TryGetValue(k, out u);
                        bool sameLevel = shown.Contains(k + ":" + SetPieceLevel(k, day, shown));
                        int score = (yesterday.Contains(k) ? 1000 : 0) + (sameLevel ? 100 : 0) + u * 10 + (SetPieceBound(k) ? 0 : 1);
                        if (score < best) { best = score; pick = k; }
                    }
                }
                if (pick != "")
                {
                    int u;
                    used.TryGetValue(pick, out u);
                    used[pick] = u + 1;
                    today.Add(pick);
                    shown.Add(pick + ":" + SetPieceLevel(pick, day, shown));
                }
                if (outside) p.setpiece_outside = pick; else p.setpiece_store = pick;
            }
            p.setpiece_planned = true;
            yesterday = today;
        }
    }

    // 회차 배치가 고르는 후보 (DataCheck 도 같은 것으로 센다): 센 것이 없는 순찰(3일차~)이면 연출이 그 자리를 채우니 중간 세기는 뺀다 (남는 것이 있을 때만)
    public static List<string> SetPiecePlanCandidates(int seed, int day, bool outside, ICollection<string> kinds, IList<string> chores, string threat)
    {
        var cands = SetPieceCandidates(seed, day, outside, kinds, chores, threat);
        // 늦은 날(SetPieceAlwaysFromDay~)은 센 것이 있어도 중간 세기는 뺀다 (12-10: 6·7일차 바깥의 30%가 '매장 번호로 온 전화'였다)
        if (day >= SetPieceFromDay && (!StrongPlanned(day, outside, kinds, chores, threat) || day >= SetPieceAlwaysFromDay) && cands.Exists(k => !SetPieceMid(k)))
            cands.RemoveAll(SetPieceMid);
        // 12-10: 계산대 안의 나는 2일차(처음 보는 나)와 마지막 날(단계 3, 절정)에만. 그 사이엔 다른 것이 있으면 아껴 둔다
        if (!outside && cands.Contains("counter_me"))
        {
            if (day >= SetPieceFinaleDay) return new List<string> { "counter_me" };
            if (day >= SetPieceFromDay && cands.Count > 1) cands.Remove("counter_me");
        }
        return cands;
    }

    static bool SetPieceBound(string kind) { return kind == "ice_knock" || kind == "parcel_me"; }

    // 그날 잡무와 부딪치는 연출: 문 밑 사원증(tag_door)은 창고 문이 닫혀 있어야 한다 → 창고 정리 날(문을 연다)엔 고르지 않는다 (12-10)
    public static bool SetPieceChoreClash(string kind, IList<string> chores)
    {
        if (kind != "tag_door" || chores == null) return false;
        foreach (var c in chores) if (ChoreHead(c).Split(':')[0] == "backroom") return true;
        return false;
    }

    // 그 연출을 시작할 잡무가 오늘 있는가
    static bool SetPieceFits(string kind, IList<string> chores)
    {
        if (!SetPieceBound(kind)) return true;
        if (chores == null) return false;
        foreach (var c in chores)
        {
            var head = ChoreHead(c);
            if (kind == "parcel_me" && head.Split(':')[0] == "parcel") return true;
            if (kind == "ice_knock" && head.Split(':')[0] == "restock" && head != "restock:hands")   // 냉동고 손자국 날은 겹친다
            {
                var steps = ChoreStepIds(c);
                if (steps != null && System.Array.IndexOf(steps, "ice") >= 0) return true;
            }
        }
        return false;
    }

    // 그날 매장 순찰의 위협: "stalker" / "bell" / "". 회차 시드와 날로 정해서 그 날을 다시 해도 같다.
    // 사람이 서 있는 이상현상('통로에 선 사람', 워크인 '들여다보는 사람')이 있는 날은 형체를, 워크인 차임이 있는 날은 호출벨을 고르지 않는다.
    // 이상 없는 매장 순찰(empty)에는 형체가 없다 (형체도 신고할 이상현상이다). 호출벨은 있다.
    public static string PatrolThreat(int seed, int day, ICollection<string> anomalyKinds, IList<string> chores, bool empty = false)
    {
        var rng = new System.Random(unchecked(seed * 31 + day * 7919 + 4421));
        int a = rng.Next(100), b = rng.Next(100);
        bool person = anomalyKinds != null && anomalyKinds.Contains("standing_figure");
        bool watcher = false, chime = false;
        if (chores != null)
            foreach (var c in chores)
            {
                if (ChoreHead(c) == "walkin:watcher" || ChoreHead(c) == "backroom:figure") watcher = true;   // 창고 구석의 사람도 (12-10)
                if (ChoreHead(c) == "walkin:chime") chime = true;
            }
        if (day >= StalkerFromDay && a < StalkerChance && !person && !watcher && !empty) return "stalker";
        if (day >= BellFromDay && b < BellChance && !chime) return "bell";
        return "";
    }
    // 물류 입고 (Data/events type "delivery", 수칙 R14): 3일차부터 하루 한 번, DeliveryAfter 이후 첫 슬롯 바로 앞에 끼어든다.
    // 손님 수·엔딩 집계에 넣지 않는다 (위험도만). 송장에 없는 상자(extra)는 서명하지 않고 돌려보낸다.
    public const int DeliveryFromDay = 3;
    public const string DeliveryAfter = "02:10";
    public const int DeliveryMaxBoxes = 6;      // 계산대 위에 올릴 수 있는 상자 (3칸 2단)
    // 머무는 손님 (EventData.stay): 다음 손님 몇 명이 끝날 때까지 매장에 남는다 (순찰·아침이 오면 먼저 나간다)
    public static readonly string[] StayKinds = { "ramen", "parasol" };
    public const int StayRamenCustomers = 1;
    public const int StayParasolCustomers = 2;

    // 출근길 (PLAN_NEXT 5단계, Data/story/commute.json): 1·4·7일차만 걷는다. 실종 전단 그림은 Resources/Posters/missing_0..N-1 과 missing_senior.
    public static readonly int[] CommuteDays = { 1, 4, 7 };
    public const int MissingPosters = 5;
    // 전 타임 알바 하은 (PLAN_NEXT 5단계): 1~3일차 교대 때 계산대 앞에서 인수인계를 하고(handover.json senior), 4일차부터 안 나온다.
    // 6일차에 하은의 얼굴을 한 것이 손님으로 온다(고정 슬롯). 7일차 출근길 전단에 하은이 있다.
    public const string SeniorEvent = "D6_F1_haeun";
    public const int SeniorDay = 6;
    public const int SeniorLastShift = 3;

    public static bool IsRegular(string npc) { return System.Array.IndexOf(Regulars, npc) >= 0; }

    public static bool IsCustomer(EventData e) { return e != null && (e.truth == "human" || e.truth == "mimic"); }
    public static bool IsMonster(EventData e) { return e != null && e.truth == "mimic"; }
    public static bool IsDelivery(EventData e) { return e != null && e.type == "delivery"; }
    // 5일차 경찰 (Data/events type "police", GameController.Police.cs): 실종된 윤 간호사에 대해 묻는다. 이야기뿐이다:
    // 손님 수·엔딩 집계에 넣지 않고 급여·위험도도 없다. PoliceAfter 이후 첫 슬롯(물류 입고 자리가 아닌 것) 바로 앞에 들어온다.
    public static bool IsPolice(EventData e) { return e != null && e.type == "police"; }
    // 손님이 아니라 찾아온 사람 (물류 기사·경찰): 단골 집계·줄 세우기·다음 날 다시 오기에서 뺀다
    public static bool IsVisitor(EventData e) { return IsDelivery(e) || IsPolice(e); }
    public const int PoliceDay = 5;
    public const string PoliceEvent = "D5_P1_police";
    public const string PoliceAfter = "01:20";

    // 손님 사이 기다림 (PLAN_POLISH 3-4). 손님이 장 보는 동안 볼 것(CCTV 수칙 R07 5일차, 시계 수칙 R08 6일차)이 생기기 전에는
    // 손님이 바깥에서 조금 서둘러 오고, 여러 개를 살수록 먼 냉장고·옆 통로 대신 계산대 가까운 행사 매대에서 집는다.
    public const int WatchFromDay = 5;
    public static bool QuickShopping(int day) { return day < WatchFromDay; }
    public static bool IsDisguise(EventData e) { return e != null && e.type == "disguise"; }
    // 전 타임 알바(하은)를 흉내 낸 것 (6일차 고정, type "senior"). 단골이 아니라 단골 집계·위장 수에는 넣지 않지만,
    // 판별은 위장 단골과 같다(R05: 보여 준 모습과 다른 말, 거꾸로 찍힌 발자국 → 조용히 거절).
    public static bool IsSeniorFake(EventData e) { return e != null && e.type == "senior"; }
    // 아는 얼굴을 흉내 낸 괴물 (위장 단골·하은): 발자국이 거꾸로, R06 말실수 없음, 거절당하면 돌아오지 않는다.
    public static bool PosesAsKnown(EventData e) { return IsDisguise(e) || IsSeniorFake(e); }
    public static bool IsTrap(EventData e) { return e != null && e.truth == "human" && (e.trap || e.type == "trap"); }
    public static bool IsRealRegular(EventData e) { return e != null && e.truth == "human" && IsRegular(e.npc); }
    public static bool IsPhone(EventData e) { return e != null && e.type == "event" && Has(e.tags, "phone"); }
    public static bool HidesFromCctv(EventData e) { return IsMonster(e) && e.appearance != null && Has(e.appearance.fx, "no_cctv"); }

    public static bool HasRestricted(EventData e)
    {
        if (e == null || e.items == null) return false;
        foreach (var it in e.items) if (it.restricted) return true;
        return false;
    }

    public static bool Has(string[] arr, string v)
    {
        if (arr == null) return false;
        foreach (var a in arr) if (a == v) return true;
        return false;
    }

    // 7일차 정산이 끝난 뒤 우선순위대로 하나를 고른다.
    public static string Judge(GameState s)
    {
        if (s.minor_restricted_sales >= SuspensionSales) return "suspension";
        if (s.monster_served_count >= TakeoverServed) return "takeover";
        if (s.misjudged_human_count >= FiredMisjudged) return "fired";
        if (s.suspicious_calls_answered >= ReceiverCalls) return "receiver";
        if (s.all_correct) return "manager";
        if (s.regulars_all_correct) return "regulars";
        if (s.monsters_expelled_all) return "happy";
        return "ordinary";
    }

    public static readonly string[] EndingOrder =
        { "suspension", "takeover", "fired", "receiver", "manager", "regulars", "happy", "ordinary" };
}

// 손님/전화 하나에 대한 최종 선택을 회차 누적 값에 반영한다.
// GameController 와 에디터의 회차 시뮬레이션(DataCheck)이 같이 쓴다.
public static class RunTracker
{
    public static void Apply(GameState s, EventData e, string choice, Outcome o)
    {
        if (e == null || o == null) return;

        if (RunRules.IsPhone(e))
        {
            if (e.suspicious && choice == "answer") s.suspicious_calls_answered++;
            return;
        }
        if (!RunRules.IsCustomer(e) || RunRules.IsVisitor(e)) return;   // 물류 기사·경찰은 손님이 아니다 (위험도만)

        s.customers_met++;
        if (!o.correct) s.customers_wrong++;

        if (RunRules.IsMonster(e))
        {
            s.monsters_met++;
            if (choice == "sell") s.monster_served_count++;
        }
        else if (!o.correct && (choice == "refuse" || choice == "alarm"))
        {
            s.misjudged_human_count++;
        }

        if (e.minor && choice == "sell" && RunRules.HasRestricted(e))
        {
            s.minor_restricted_sale = true; s.minor_restricted_sales++;
            // 정산 점장 문자가 몇 번째인지에 맞게 고른다 (12-19): D{n}_minor_1 첫 민원, D{n}_minor_2 영업 정지가 정해짐
            s.Add("D" + s.day + "_minor_" + System.Math.Min(s.minor_restricted_sales, RunRules.SuspensionSales));
        }

        if (RunRules.IsRegular(e.npc))
        {
            s.regulars_met++;
            if (!o.correct) s.regulars_wrong++;
        }

        if (RunRules.IsRealRegular(e))
        {
            var m = s.MemoryOf(e.npc);
            if (m == null) { m = new NpcMemory { npc = e.npc }; s.memories.Add(m); }
            m.day = s.day;
            m.items = ItemText(e.items);
            m.sold = choice == "sell";
        }
    }

    // 친절 행동 (윤 간호사에게 핫팩·캔커피 건네기). 엔딩과는 상관없고, 5일차 경찰이 그 얘기를 꺼낸다 (GameController.Police.cs).
    // 위장한 것에게 건넨 것은 남기지 않는다.
    public static void Kindness(GameState s, EventData e)
    {
        if (e == null || e.npc != "yoon" || e.truth != "human" || e.kindness == null) return;
        s.yoon_gift = GiftName(e.kindness.label);
    }

    // "핫팩 하나 건네기" → "핫팩", "온장고 캔커피 건네기" → "따뜻한 캔커피", "따뜻한 두유 하나 더 얹어 주기" → "따뜻한 두유"
    public static string GiftName(string label)
    {
        if (string.IsNullOrEmpty(label)) return "";
        label = Lang.Ko(label);   // 한국어 원문으로 가린다
        // 12-18: 한국어 원문으로 남긴다(보여 줄 때 Lang.T). 예전에는 그때 언어로 바꿔 남겨, 한국어로 한 저장을 영어로 이어 하면 경찰 메모가 'gave me 핫팩' 이 됐다
        if (label.Contains("캔커피")) return Lang.K("따뜻한 캔커피");   // lang:ko
        if (label.Contains("핫팩")) return Lang.K("핫팩");   // lang:ko
        if (label.Contains("두유")) return Lang.K("따뜻한 두유");   // lang:ko
        foreach (var cut in new[] { " 건네기", " 얹어 주기", " 하나 더", " 하나", " 한 개" }) label = label.Replace(cut, "");   // lang:ko 원문에서 덜어 낸다
        return label.Trim();
    }

    public static string ItemText(Item[] items)
    {
        if (items == null || items.Length == 0) return "";
        var parts = new List<string>();
        foreach (var it in items) parts.Add(it.name);
        return string.Join(", ", parts.ToArray());
    }
}
