using UnityEngine;

// 순찰 앞의 계산대 장면 (12-10 사용자: "순찰에 대한 개연성을 부여해 줘. 지금은 갑자기 돌아야 하는 것 같다").
// 순찰 시간이 되면 곧바로 걸어 나가지 않는다. 계산대에서 포스기가 '삐빅' 하고 점검 알림(CHECK)을 띄우고(수칙 R10 첫 줄),
// 왜 지금 나가는지 한 줄이 나온 뒤 '순찰 시작'을 눌러 나간다. 늦은 날에는 알림에 이유가 하나 더 붙는다:
// CCTV 화면이 지직거리거나(3일차~), 매장 안쪽에서 툭 소리가 나거나(4일차~), 바깥 인도에서 무언가 넘어진다(4일차~, 바깥 순찰).
// 화면은 손님을 보낸 뒤의 대화창(Phase.Reaction)을 그대로 쓴다: 말하는 사람 없이, 단추만 '순찰 시작'.
public partial class GameController
{
    bool patrolLeadOn;          // 지금 대화창이 순찰 알림이다 (AfterReaction 이 순찰을 시작한다)
    string patrolLeadTime;
    bool patrolLeadOutdoor;
    bool patrolLedIn;           // 알림에서 벽시계를 맞췄다: BeginPatrol 이 시계를 되돌리지 않게

    void BeginPatrolLead(string time, bool outdoor)
    {
        patrolLeadOn = true;
        patrolLeadTime = time;
        patrolLeadOutdoor = outdoor;
        currentTime = time;
        world.SetClock(time);
        patrolLedIn = true;
        int cue;
        reaction = PatrolLeadLine(time, outdoor, out cue);
        world.PatrolCall(cue);
        reactionAt = GameTime.Now;
        reactionScroll = Vector2.zero;
        phase = Phase.Reaction;
        Debug.Log("[patrol-lead] D" + state.day + " " + time + (outdoor ? " outside" : " inside") + " cue=" + cue);
    }

    // AfterReaction 맨 앞에서: 알림이면 순찰을 시작한다
    bool PatrolLeadGo()
    {
        if (!patrolLeadOn) return false;
        patrolLeadOn = false;
        world.PatrolCallEnd();
        BeginPatrol(patrolLeadTime, patrolLeadOutdoor);
        return true;
    }

    string PatrolLeadLine(string time, bool outdoor, out int cue)
    {
        int d = state.day, k = (d + slotIndex) % 3;
        if (outdoor)
        {
            if (d >= 4 && k != 0)
            {
                cue = StoreWorld.LeadThudOutside;
                return Lang.F("{0}, 바깥 점검 시간. …방금 유리문 밖 인도에서 무언가 넘어졌다.", time);
            }
            cue = StoreWorld.LeadPos;
            return Lang.F("{0}, 바깥 점검 시간. 쓰레기 수거차가 오기 전에 밖을 돌자.", time);
        }
        if (d >= 3 && k == 1)
        {
            cue = StoreWorld.LeadCctv;
            return Lang.F("{0}, 매장 점검 시간. …방금 CCTV 속 안쪽 통로가 지직거렸다.", time);
        }
        if (d >= 4 && k == 2)
        {
            cue = StoreWorld.LeadThudInside;
            return Lang.F("{0}, 매장 점검 시간. …매장 안쪽에서 툭, 무언가 떨어졌다.", time);
        }
        cue = StoreWorld.LeadPos;
        return Lang.F("{0}, 본사가 정한 매장 점검 시간이다. 한 바퀴 돌고 오자.", time);
    }
}
