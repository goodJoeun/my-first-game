using System.Collections.Generic;
using UnityEngine;

// 포스기 직접 계산 (PLAN_NEXT 3-1): 계산대 위 물건을 하나씩 눌러 바코드를 찍어야 '계산해 주기'가 열린다.
// 봉투·할인·적립·현금영수증·행사 안내를 묻는 일은 없앴다 (PLAN_STEAM 5-1, 12-07): 판별과 상관없는 감점이 하루 3~7번 붙었다.
// 물건이 BagAutoUnits 개 이상이면 봉투에 담아 준다 (손님이 담아서 들고 간다).
// 포스기 단서(6일차부터, 수칙 R04B)는 EventData.pos 로 정한다: zero_price / double_scan / clock_off.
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

    const int BagAutoUnits = 3;

    readonly List<PosLine> posLines = new List<PosLine>();
    readonly Dictionary<string, int> posScannedUnits = new Dictionary<string, int>();   // 품목(id/이름)마다 찍은 개수
    bool wantsBag;               // 봉투에 담아 준다 (물건 BagAutoUnits 개 이상)
    bool posClue;                // 포스기 단서가 이미 나왔다 (0원·두 번 찍힘은 첫 물건에서 한 번)
    int posFallbackScanned;      // 3D 매장이 없을 때 찍은 수
    bool posGuide;               // 이 손님 동안 포스기 쓰는 법을 띄운다 (1일차 첫 손님, 한 번만)
    string posMessage;           // 포스기 화면 아래 한 줄 (방금 찍은 것)
    float posMessageAt;

    static bool IsCash(string payment)
    {
        return !string.IsNullOrEmpty(payment) && (payment.StartsWith("cash") || Lang.Ko(payment).StartsWith("현금"));
    }

    static string ItemKey(string id, string name) { return id + "/" + name; }

    void BeginRegister(EventData ev)
    {
        posLines.Clear();
        posScannedUnits.Clear();
        posClue = false;
        posFallbackScanned = 0;
        posMessage = null;
        posGuide = false;
        int units = 0;
        if (ev.items != null) foreach (var it in ev.items) units += Mathf.Max(1, it.qty);
        wantsBag = units >= BagAutoUnits && !RunRules.IsDelivery(ev);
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
            AddPosLine(display, 0, 1, Lang.T("증정"));
        else
            AddPosLine(display, unit, qty, price != null ? price.promo : null);
        if (world != null) world.ScanItem(index, beeps);
        if (state.day == 1 && !state.Has("tut_pos")) { state.Add("tut_pos"); posGuide = true; }   // 포스기 쓰는 법은 첫 물건을 찍을 때 한 번 (PLAN_POLISH 3-1)
        posMessage = display + (qty > 1 ? " x" + qty : "") + "  " + Won(unit * qty);
        posMessageAt = GameTime.Now;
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

    int PosTotal()
    {
        int t = 0;
        foreach (var l in posLines) t += l.Sum;
        return t;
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
}
