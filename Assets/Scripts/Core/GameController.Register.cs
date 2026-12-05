using System.Collections.Generic;
using UnityEngine;

// 포스기 직접 계산 (PLAN_NEXT 3-1): 계산대 위 물건을 하나씩 눌러 바코드를 찍어야 '계산해 주기'가 열린다.
// 한국 편의점의 물음(봉투·할인·적립·현금영수증·행사 안내)은 묻지 않고 넘어가면 그 손님이 원했던 것만큼 급여가 조금 깎인다.
// 포스기 단서(6일차부터, 수칙 R04B)는 EventData.pos 로 정한다: zero_price / double_scan / clock_off.
// 사람과 괴물은 같은 확률로 봉투를 원하고 적립 카드를 낸다 (포스기 단서만 다르다).
public partial class GameController
{
    class PosLine
    {
        public string name;
        public int price;     // 한 개 값 (0원 단서는 0)
        public int qty;
        public string tag;    // 1+1 / 2+1 / 증정 / 봉투 / 할인
        public int Sum { get { return price * qty; } }
    }

    public const int ServiceMissPay = -300;    // 봉투·적립·현금영수증을 묻지 않아 손님이 서운해함 (원했던 것만)
    public const int PromoMissPay = -500;      // 행사(1+1·2+1)를 안내하지 않음 (본사 점검 항목)
    const int BagPrice = 100;

    readonly List<PosLine> posLines = new List<PosLine>();
    readonly Dictionary<string, int> posScannedUnits = new Dictionary<string, int>();   // 품목(id/이름)마다 찍은 개수
    bool askedBag, askedPoint, askedReceipt, toldPromo;
    bool wantsBag, hasPoint, wantsReceipt;
    bool pointDiscount;          // 통신사 할인 (아니면 적립)
    bool discountOn;             // 통신사 할인을 받았다 (찍은 물건값의 10%, 백 원 단위)
    string promoKey, promoName, promoId, promoTag;   // 행사가 덜 채워진 품목 (찍은 뒤에 알 수 있다)
    bool posClue;                // 포스기 단서가 이미 나왔다 (0원·두 번 찍힘은 첫 물건에서 한 번)
    int posFallbackScanned;      // 3D 매장이 없을 때 찍은 수
    int dayServiceMiss, dayServicePay;
    bool posGuide;               // 이 손님 동안 포스기 쓰는 법을 띄운다 (1일차 첫 손님, 한 번만)
    string posMessage;           // 포스기 화면 아래 한 줄 (방금 찍은 것)
    float posMessageAt;

    static bool IsCash(string payment)
    {
        return !string.IsNullOrEmpty(payment) && (payment.StartsWith("cash") || payment.StartsWith("현금"));
    }

    static string ItemKey(string id, string name) { return id + "/" + name; }

    void BeginRegister(EventData ev)
    {
        posLines.Clear();
        posScannedUnits.Clear();
        askedBag = askedPoint = askedReceipt = toldPromo = discountOn = false;
        promoKey = promoName = promoId = promoTag = null;
        posClue = false;
        posFallbackScanned = 0;
        posMessage = null;
        posGuide = false;
        // 손님의 바람은 이벤트마다 늘 같다 (그 날을 다시 해도 같다). 많이 살수록 봉투를 원한다.
        var rng = new System.Random((ev.id + "/pos").GetHashCode());
        int units = 0;
        if (ev.items != null) foreach (var it in ev.items) units += Mathf.Max(1, it.qty);
        double r = rng.NextDouble();
        wantsBag = units >= 3 ? r < 0.85 : units == 2 ? r < 0.45 : r < 0.15;
        hasPoint = rng.NextDouble() < 0.4;
        pointDiscount = rng.NextDouble() < 0.5;
        wantsReceipt = IsCash(ev.payment) && rng.NextDouble() < 0.35;
        if (units == 0 || RunRules.IsDelivery(ev)) wantsBag = hasPoint = wantsReceipt = false;   // 살 물건이 없으면 (물류 기사 등) 물을 것도 없다
    }

    bool HasGoods { get { return current != null && current.items != null && current.items.Length > 0 && RunRules.IsCustomer(current); } }

    // 3D 매장이 없을 때 찍어야 하는 수 (3D 와 같이 품목마다 3개까지 놓인다)
    int FallbackUnits()
    {
        int n = 0;
        if (current.items != null) foreach (var it in current.items) n += Mathf.Min(3, Mathf.Max(1, it.qty));
        return n;
    }

    // 계산대 위 물건을 다 찍었는지 (담배는 꺼내 건넨 뒤 계산대에 놓이므로 그것도 찍어야 한다)
    bool AllScanned()
    {
        if (!HasGoods) return true;
        if (world == null) return posFallbackScanned >= FallbackUnits();
        return world.CounterReady && world.Unscanned == 0;
    }

    bool NeedScan(string choice) { return choice == "sell" && !AllScanned(); }

    // 물건 하나를 찍는다 (index: 계산대 위 물건 번호, 3D 가 없으면 남은 품목 순서)
    void ScanItem(int index)
    {
        if (!HasGoods || !arrived) return;
        string id, name;
        bool extra = false, fetched = false;
        if (world != null)
        {
            if (index < 0 || index >= world.CounterCount) return;
            var c = world.CounterAt(index);
            if (c.scanned) return;
            id = c.id; name = c.name; extra = c.extra; fetched = c.fetched;
        }
        else
        {
            if (!FallbackNext(out id, out name)) return;
            posFallbackScanned++;
        }

        var item = fetched ? null : FindItem(id, name);   // 창고에서 꺼내 온 것은 따로 한 개씩
        string key = ItemKey(id, name);
        int done;
        posScannedUnits.TryGetValue(key, out done);
        // 계산대에는 품목마다 3개까지만 놓인다: 실제 수량을 놓인 개수로 나눠 찍는다 (흰 우유 6개 → 2개씩 세 번)
        int qty = 1;
        if (item != null && !extra)
        {
            int placed = Mathf.Min(3, Mathf.Max(1, item.qty)), nth = done;   // done: 이 품목을 몇 번 찍었나
            qty = item.qty / placed + (nth < item.qty % placed ? 1 : 0);
            qty = Mathf.Max(1, qty);
        }
        posScannedUnits[key] = done + 1;

        var price = repo.PriceOf(id, name);
        int unit = price != null ? price.price : 1000;
        string display = id == "cigarette" && cigWant >= 0 ? BrandName(repo.Cigarettes[cigWant]) : (string.IsNullOrEmpty(name) ? id : name);
        int beeps = 1;
        string clue = current.pos;
        if (!posClue && clue == "zero_price") { unit = 0; posClue = true; }
        else if (!posClue && clue == "double_scan") { qty *= 2; beeps = 2; posClue = true; }

        if (extra)
            AddPosLine(display, 0, 1, "증정");
        else
            AddPosLine(display, unit, qty, price != null ? price.promo : null);
        if (world != null) world.ScanItem(index, beeps);
        if (state.day == 1 && !state.Has("tut_pos")) { state.Add("tut_pos"); posGuide = true; }   // 포스기 쓰는 법은 첫 물건을 찍을 때 한 번 (PLAN_POLISH 3-1)
        posMessage = display + (qty > 1 ? " x" + qty : "") + "  " + Won(unit * qty);
        posMessageAt = Time.unscaledTime;

        // 행사 품목을 다 찍었는데 덜 채워졌으면 안내할 수 있다 (1+1 은 홀수, 2+1 은 2개)
        if (!extra && item != null && price != null && !string.IsNullOrEmpty(price.promo) && promoKey == null && !toldPromo)
        {
            int placed = Mathf.Min(3, Mathf.Max(1, item.qty));
            bool allOfIt = posScannedUnits[key] >= placed;
            bool short1 = price.promo == "1+1" && item.qty % 2 == 1;
            bool short2 = price.promo == "2+1" && item.qty % 3 == 2;
            if (allOfIt && (short1 || short2)) { promoKey = key; promoId = id; promoName = name; promoTag = price.promo; }
        }
    }

    void AddPosLine(string name, int price, int qty, string tag)
    {
        foreach (var l in posLines)
            if (l.name == name && l.price == price && l.tag == tag) { l.qty += qty; return; }
        posLines.Add(new PosLine { name = name, price = price, qty = qty, tag = tag });
    }

    Item FindItem(string id, string name)
    {
        if (current.items == null) return null;
        Item byId = null;
        foreach (var it in current.items)
        {
            if (it.id != id) continue;
            if (it.name == name || id == "cigarette") return it;
            if (byId == null) byId = it;
        }
        return byId;
    }

    // 3D 매장이 없을 때 다음에 찍을 품목
    bool FallbackNext(out string id, out string name)
    {
        id = name = null;
        if (current.items == null) return false;
        int k = posFallbackScanned;
        foreach (var it in current.items)
        {
            int n = Mathf.Min(3, Mathf.Max(1, it.qty));
            if (k < n) { id = it.id; name = it.name; return true; }
            k -= n;
        }
        return false;
    }

    // 통신사 할인: 봉투를 뺀 물건값의 10% 를 백 원 단위로
    int PosDiscount()
    {
        if (!discountOn) return 0;
        int goods = 0;
        foreach (var l in posLines) if (l.tag != "봉투") goods += l.Sum;
        return goods / 10 / 100 * 100;
    }

    int PosTotal()
    {
        int t = 0;
        foreach (var l in posLines) t += l.Sum;
        return Mathf.Max(0, t - PosDiscount());
    }

    public const int PosClockOff = 333;   // clock_off: 포스기 시계가 다섯 시간 남짓 어긋난다

    // 포스기 시계. 벽시계를 따라가되, clock_off 손님이 있는 동안은 다른 시각을 가리킨다 (수칙 R04B).
    string PosClock()
    {
        if (world != null) return world.PosClockText;
        int off = current != null && current.pos == "clock_off" ? PosClockOff : 0;
        var p = (currentTime ?? "00:00").Split(':');
        int h, m;
        if (p.Length != 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return currentTime;
        int t = (h * 60 + m + off) % 1440;
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }

    // ---------------------------------------------------------------- 묻기

    void AskBag()
    {
        if (askedBag) return;
        askedBag = true;
        log.Add("(봉투 필요하세요? 100원이에요.)");
        log.Add(Pick(wantsBag ? new[] { "네, 하나 주세요.", "봉투 주세요. 손이 모자라서요.", "아, 네. 하나요." } : new[] { "아뇨, 그냥 들고 갈게요.", "괜찮아요.", "봉투는 됐어요." }));
        if (wantsBag) AddPosLine("봉투", BagPrice, 1, "봉투");
    }

    void AskPoint()
    {
        if (askedPoint) return;
        askedPoint = true;
        log.Add("(할인이나 적립 카드 있으세요?)");
        if (!hasPoint) { log.Add(Pick(new[] { "없어요.", "아뇨.", "그런 거 없어요." })); return; }
        if (pointDiscount)
        {
            log.Add(Pick(new[] { "통신사 할인 되죠? (휴대폰 화면을 내민다)", "아 맞다, 통신사 할인이요." }));
            discountOn = true;
        }
        else log.Add(Pick(new[] { "적립이요. 번호로 할게요.", "포인트 적립해 주세요. (바코드를 내민다)" }));
    }

    void AskReceipt()
    {
        if (askedReceipt) return;
        askedReceipt = true;
        log.Add("(현금영수증 해 드릴까요?)");
        log.Add(Pick(wantsReceipt ? new[] { "네, 번호 불러 드릴게요. 공일공…", "해 주세요." } : new[] { "괜찮아요.", "됐어요." }));
    }

    void TellPromo()
    {
        if (toldPromo || promoKey == null) return;
        toldPromo = true;
        log.Add("(이거 " + promoTag + " 행사예요. 하나 더 가져오세요.)");
        log.Add(Pick(new[] { "아 그래요? 하나 더 가져올게요.", "어, 몰랐네. 잠깐만요.", "오, 공짜면 좋죠." }));
        log.Add("(행사 매대에서 하나 더 집어 와 계산대에 올려놓는다.)");
        if (world != null) world.AddCounterItem(promoId, promoName);
        else posFallbackScanned--;   // 3D 가 없으면 하나 더 찍어야 한다
    }

    // 손님 나이대: 24세 이하·미성년자 young, 55세 이상 elder, 그 사이(나이를 모르면) adult
    string GrumbleWho()
    {
        var a = current.appearance;
        int age = a != null ? a.age : 0;
        if (current.minor || (age > 0 && age <= 24)) return "young";
        return age >= 55 ? "elder" : "adult";
    }

    // 불평 한 줄. 이 손님에게는 늘 같은 줄 (손님 id 로 고른다)
    string Grumble(string kind, string fallback)
    {
        var g = repo.Grumbles;
        if (g == null || g.sets == null) return fallback;
        string who = GrumbleWho();
        foreach (var s in g.sets)
        {
            if (s == null || s.kind != kind || s.who != who || s.lines == null || s.lines.Length == 0) continue;
            int h = (current.id + "/" + kind).GetHashCode() & 0x7fffffff;
            return s.lines[h % s.lines.Length];
        }
        return fallback;
    }

    string Pick(string[] lines)
    {
        int h = (current.id + "/" + log.Count).GetHashCode();
        return lines[(h & 0x7fffffff) % lines.Length];
    }

    // 계산해 줄 때: 원했는데 묻지 않은 것만큼 깎인다. 사람 손님은 한마디 한다 (나이대마다 다른 말, Data/story/grumbles.json).
    // 1일차는 봉투·적립·현금영수증을 묻지 않아도 깎지 않고 손님의 말로만 알려 준다 (PLAN_POLISH 3-3). 행사 안내는 그대로.
    string ServiceCheck()
    {
        int miss = 0, pay = 0;
        int svc = state.day == 1 ? 0 : ServiceMissPay;
        string said = null;
        if (wantsBag && !askedBag) { miss++; pay += svc; said = said ?? Grumble("bag", "(물건을 품에 한 아름 안는다) …봉투 좀 물어봐 주시지."); }
        if (hasPoint && !askedPoint) { miss++; pay += svc; said = said ?? (pointDiscount ? Grumble("discount", "아, 통신사 할인 받으려고 했는데… 됐어요.") : Grumble("point", "적립하려고 했는데. 됐어요.")); }
        if (wantsReceipt && !askedReceipt) { miss++; pay += svc; said = said ?? Grumble("receipt", "현금영수증 해 달라고 하려 했는데. 다음엔 물어봐 주세요."); }
        if (promoKey != null && !toldPromo) { miss++; pay += PromoMissPay; said = Grumble("promo", "이거 {promo}이었네? 말 좀 해 주지.").Replace("{promo}", promoTag); }
        if (miss == 0) return null;
        dayServiceMiss += miss;
        dayServicePay += pay;
        dayPay += pay;
        return current.truth == "human" ? said : null;
    }
}
