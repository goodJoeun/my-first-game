using UnityEngine;

// 물류 입고 (PLAN_NEXT 4단계 잡무, 수칙 R14). 3일차부터 하루 한 번, RunRules.DeliveryAfter 이후 첫 슬롯 바로 앞에 물류 기사가 온다.
// 기사는 손수레의 상자를 계산대에 올리고 송장을 내민다(포스기 자리에 송장이 뜬다). 상자를 하나씩 눌러 세어야 서명할 수 있다.
//  - 평범한 입고: 서명(sell)이 정답. 돌려보내도 대가는 없다 (급여는 12-09 에 뺐다).
//  - 송장에 없는 상자(delivery.extra): 서명하지 않고 돌려보내기(refuse)가 정답. 서명하면 위험도 +, 그 상자가 계산대 뒤에서 밤새 두드린다.
//  - 사람이 아닌 기사: 손님과 같은 수칙(그림자 R01, CCTV R07)으로 본다. 비상벨이 정답.
// 손님 수·엔딩 집계(RunTracker)에 넣지 않고, 다음 날 문밖·매장 안에 다시 오지도 않는다 (위험도만).
// 어느 입고가 올지는 회차 배치(DayPlan.delivery)에 정해져 있다 (RunPlanner.PickDelivery).
public partial class GameController
{
    EventData deliveryToday;
    int deliveryAt = -1;          // 이 슬롯 바로 앞에 끼어든다
    bool deliveryDone;
    int deliveryCountedFallback;  // 3D 매장이 없을 때 센 상자 수

    bool Delivering { get { return current != null && RunRules.IsDelivery(current); } }

    // 계산대에 오를 상자 (송장 + 송장에 없는 것)
    int DeliveryBoxes
    {
        get
        {
            if (!Delivering || current.delivery == null) return 0;
            return Mathf.Min(RunRules.DeliveryMaxBoxes, current.delivery.Listed + Mathf.Max(0, current.delivery.extra));
        }
    }

    int DeliveryCounted { get { return world != null ? world.BoxesChecked : deliveryCountedFallback; } }

    // 상자가 다 계산대에 올라와 셀 수 있다
    bool BoxesReady { get { return Delivering && arrived && (world == null || world.BoxesReady); } }

    // 서명하려면 상자를 다 세야 한다 (돌려보내기·비상벨은 언제든)
    bool NeedCount(string choice) { return choice == "sell" && Delivering && DeliveryCounted < DeliveryBoxes; }

    // StartDay 에서 (PlanQueue 보다 먼저: 입고 바로 앞 손님 뒤에는 줄을 세우지 않는다)
    void DeliveryStartDay()
    {
        deliveryToday = null;
        deliveryAt = -1;
        deliveryDone = false;
        deliveryCountedFallback = 0;
        if (state.day < RunRules.DeliveryFromDay || day.slots == null) return;
        var p = state.PlanFor(state.day);
        string id = p != null ? p.delivery : null;
        if (string.IsNullOrEmpty(id) && p != null) id = RunPlanner.PickDelivery(repo.PlannerSource(), state.rackSeed, state.day);   // 예전 저장 파일
        deliveryToday = string.IsNullOrEmpty(id) ? null : repo.Get(id);
        if (deliveryToday == null) return;
        for (int i = 0; i < day.slots.Length; i++)
            if (string.CompareOrdinal(day.slots[i].time ?? "", RunRules.DeliveryAfter) >= 0) { deliveryAt = i; break; }
        if (deliveryAt < 0) deliveryToday = null;
    }

    // AdvanceSlot 에서: 이 슬롯 앞에 입고가 끼어들 차례면 시작한다 (슬롯은 그대로 남는다)
    bool DeliveryNow(Slot slot)
    {
        if (!DeliveryBefore(slotIndex)) return false;
        deliveryDone = true;
        slotIndex--;
        deliveryCountedFallback = 0;
        BeginEvent(deliveryToday, MinutesBefore(slot.time, 8));
        MessengerOn("delivery");
        return true;
    }

    // index 번 슬롯 앞에 아직 오지 않은 입고가 끼어드는지
    bool DeliveryBefore(int index) { return !deliveryDone && deliveryToday != null && deliveryAt >= 0 && index >= deliveryAt; }

    // 상자 하나를 센다 (계산대 위 상자를 누르면). 다 세면 송장과 맞는지 한마디.
    void CountBox(int index)
    {
        if (!BoxesReady || DeliveryCounted >= DeliveryBoxes) return;
        if (world != null) { if (!world.CheckBox(index)) return; }
        else deliveryCountedFallback++;
        if (DeliveryCounted >= DeliveryBoxes)
        {
            int listed = current.delivery != null ? current.delivery.Listed : 0;
            log.Add(DeliveryBoxes == listed
                ? Lang.F("(상자 {0}개. 송장과 맞는다.)", DeliveryBoxes)
                : Lang.F("(상자 {0}개. 송장에는 {1}상자뿐이다.)", DeliveryBoxes, listed));
        }
    }

    static string DeliveryLabel(string choice)
    {
        switch (choice)
        {
            case "sell": return Lang.T("검수 서명하기");
            case "refuse": return Lang.T("서명 거부 · 돌려보내기");
        }
        return null;
    }
}
