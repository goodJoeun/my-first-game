using System.Collections.Generic;
using UnityEngine;

// 대기 줄 (PLAN_NEXT 3-4). 2일차부터 하루에 1~2번, 앞 손님을 보는 동안 다음 손님이 들어와 뒤에 선다 (StoreWorld.Queue.cs).
// 처음으로 시간 압박이 생긴다: 오래 끌면 줄 선 손님이 헛기침하고 발을 구르고, 앞 손님도 재촉하고,
// 사람 손님은 끝내 물건을 바닥에 두고 나간다. 나간 손님은 그날 다시 오지 않는다 (판단 없이 지나간다).
// 단골은 끝까지 기다린다 (단골 이야기가 끊기지 않게). 괴물도 나가지 않는다: 끝까지 서서 이쪽을 본다.
// 어느 손님 뒤에 줄이 생길지는 회차·날마다 정해져 있다 (그 날을 다시 해도 같다).
// 12-12 (사용자: "괴물 손님이 온 경우, 다른 정상 손님이 들어와 있는데 공포스러운 장면이 나온다. 처리할 때까지 다른 손님이 오지 않게"):
// 괴물 손님 앞뒤로는 줄을 세우지 않는다. 머무는 손님(컵라면·파라솔)도 괴물 손님이 오기 전에 떠난다 (HumansBeforeMonster).
public partial class GameController
{
    public const int QueueFromDay = 2;
    const float QueueEnterMin = 2.5f, QueueEnterMax = 6f;   // 앞 손님이 계산대 앞에 선 뒤 이만큼 지나 다음 손님이 들어온다
    const float QueueCoughSec = 12f, QueueHurrySec = 20f, QueueLeaveSec = 34f;   // 줄에 선 뒤로

    readonly HashSet<int> queueSlots = new HashSet<int>();   // 이 슬롯 손님을 보는 동안 다음 슬롯 손님이 줄을 선다
    readonly HashSet<string> gaveUp = new HashSet<string>(); // 기다리다 나간 손님 (그날 건너뛴다)
    string queuedId;
    float queueSpawnAt;
    bool queueCoughed, queueHurried;

    static readonly string[] HurryLines =
    {
        Lang.K("(뒤를 힐끔 돌아보고) 저기… 뒤에 기다리시는데, 빨리 좀 해 주세요."),
        Lang.K("(뒤를 돌아본다) …아, 죄송해요. 빨리 할게요. 빨리요."),
        Lang.K("(뒤에 선 사람을 의식하며) 아직 멀었어요?"),
    };

    // StartDay 에서: 오늘 줄이 생길 자리를 정한다
    void PlanQueue()
    {
        queueSlots.Clear();
        gaveUp.Clear();
        queuedId = null;
        queueSpawnAt = 0f;
        if (state.day < QueueFromDay || day.slots == null) return;
        var cand = new List<int>();
        for (int i = 0; i + 1 < day.slots.Length; i++)
            if (QueueCandidate(i) != null && QueueCandidate(i + 1) != null && !RunRules.IsMonster(QueueCandidate(i)) && !RunRules.IsMonster(QueueCandidate(i + 1)) && !(deliveryToday != null && i + 1 == deliveryAt) && !(policeToday != null && i + 1 == policeAt)) cand.Add(i);   // 입고·경찰이 끼어드는 자리는 빼고
        var rng = new System.Random(state.rackSeed * 131 + state.day * 7919);
        int want = 1 + rng.Next(2);
        while (want-- > 0 && cand.Count > 0)
        {
            int pick = cand[rng.Next(cand.Count)];
            queueSlots.Add(pick);
            cand.RemoveAll(x => Mathf.Abs(x - pick) <= 1);   // 줄은 한 번에 한 명
        }
    }

    // 회차 배치의 그 자리가 손님이면 그 손님
    EventData QueueCandidate(int index)
    {
        if (day == null || day.slots == null || index < 0 || index >= day.slots.Length) return null;
        string seq = SequenceAt(index);
        if (seq == null) return null;
        var e = repo.Get(seq);
        return e != null && RunRules.IsCustomer(e) && e.id != ReturnEventId ? e : null;
    }

    // 손님이 계산대 앞에 섰을 때: 이 자리 뒤에 줄이 생기면 잠시 뒤 다음 손님이 들어온다
    void QueueOnArrive()
    {
        queueSpawnAt = 0f;
        if (world == null || !queueSlots.Contains(slotIndex) || !RunRules.IsCustomer(current)) return;
        var here = QueueCandidate(slotIndex);
        if (here == null || here.id != current.id) return;   // 끼어든 이벤트(문밖의 것)는 아니다
        queueSpawnAt = Time.time + Random.Range(QueueEnterMin, QueueEnterMax);
    }

    // BeginEvent 에서: 줄 선 손님의 차례면 그대로 이어서 (StoreWorld 가 손님을 올린다)
    void QueueOnBegin(EventData ev)
    {
        queueSpawnAt = 0f;
        if (queuedId != null && ev != null && ev.id == queuedId) queuedId = null;
        else if (queuedId != null) queuedId = null;   // 다른 이벤트가 먼저 왔다 (StoreWorld 가 줄을 비운다)
        queueCoughed = queueHurried = false;
    }

    // 지금 손님 다음으로, 괴물 손님이 오기 전에 사람 손님이 몇 명 더 오나 (머무는 손님이 그만큼만 머문다). 3명이 넘으면 3.
    int HumansBeforeMonster()
    {
        int n = 0;
        for (int i = slotIndex + 1; day != null && day.slots != null && i < day.slots.Length && n < 3; i++)
        {
            if (returnsToday.Count > 0 && i >= returnAt) return n;   // 그 슬롯 앞에 어제 돌려보낸 것이 문밖에 온다
            string seq = SequenceAt(i);
            var e = seq != null ? repo.Get(seq) : null;
            if (RunRules.IsMonster(e)) return n;
            if (RunRules.IsCustomer(e)) n++;
        }
        return n;
    }

    // Update 에서 (손님 응대·부탁 중)
    void UpdateQueue()
    {
        if (world == null) return;
        if (queueSpawnAt > 0f && Time.time >= queueSpawnAt)
        {
            queueSpawnAt = 0f;
            var next = QueueCandidate(slotIndex + 1);
            bool returnFirst = (returnsToday.Count > 0 && slotIndex + 1 >= returnAt) || DeliveryBefore(slotIndex + 1) || PoliceBefore(slotIndex + 1);   // 문밖의 것·물류 기사·경찰이 먼저 끼어든다
            if (next != null && !returnFirst && !usedIds.Contains(next.id) && !RunRules.IsMonster(next) && !RunRules.IsMonster(current))
            {
                world.QueueNext(next);
                queuedId = next.id;
                MessengerOn("queue");
                queueCoughed = queueHurried = false;
            }
        }
        if (queuedId == null || !world.HasQueue || !world.QueueReady) return;
        float t = Time.time - world.QueueSince;
        if (!queueCoughed && t >= QueueCoughSec)
        {
            queueCoughed = true;
            world.QueueFidget();
            log.Add(Lang.T("(뒤에 선 손님이 헛기침을 하고 발을 구른다.)"));
        }
        if (!queueHurried && t >= QueueHurrySec && RunRules.IsCustomer(current))
        {
            queueHurried = true;
            log.Add(Lang.T(HurryLines[(current.id.GetHashCode() & 0x7fffffff) % HurryLines.Length]));
        }
        var q = repo.Get(queuedId);
        if (t >= QueueLeaveSec && q != null && !RunRules.IsMonster(q) && !RunRules.IsRegular(q.npc))
        {
            world.QueueGiveUp();
            gaveUp.Add(queuedId);
            queuedId = null;
            log.Add(Lang.T("(뒤의 손님이 한숨을 쉬고, 물건을 내려놓고 나가 버린다.)"));
        }
    }
}
