using UnityEngine;

// 계산대에서 아무것도 하지 않고 그냥 둔다 (12-13 사용자: "계산대에서 계산 안해주고 그냥 방치한다").
// 예전에는 손님도 전화도 경찰도 고를 때까지 끝없이 기다렸다. 이제 밤은 스스로 흘러간다:
//  - 손님: 두 번 재촉하고, 그래도 두면 물건을 두고 나간다. 규칙으로는 '돌려보내기'와 같다 (사람이면 오판, 괴물이면 내일 다시 온다).
//    사람과 괴물은 같은 때에 같은 말로 재촉한다: 기다려 보는 것이 판별법이 되면 안 된다.
//  - 전화·유리문 밖: 혼자 울리다 그친다 ('모른 척'). 물류 기사: 상자를 도로 싣는다. 경찰: 한 번 더 묻고 수첩에 적고 넘어간다.
//  - 손님을 보낸 뒤 '다음'을 누르지 않으면 다음 손님이 그냥 들어온다. 순찰 알림은 다시 울리다가, 끝내 나가게 된다.
// 천천히 하는 사람을 벌하지 않는다: 시간은 손을 놓고 있을 때만 다 흐르고, 마우스를 움직이는 동안은 절반,
// 노트·신분증·CCTV·계산대 위를 보는 동안은 4분의 1만 흐른다. 물건을 찍거나 말을 걸면 처음부터 다시 센다.
public partial class GameController
{
    const float AwaySec = 300f;        // 이만큼 아무 입력도 없으면 자리를 비운 것: 일시정지 메뉴를 띄운다
    const float IdleReadSec = 60f;     // 무언가 펼쳐 놓고도 이만큼 손대지 않으면 읽는 것이 아니다

    float idleSec;         // 무게를 둔, 아무것도 하지 않은 시간
    float idleQuiet;       // 마지막 입력 뒤로
    int idleStage;         // 재촉한 번수
    float idlePace = 1f;   // 손님마다 조금씩 다르다
    int idleKey, idleMark;
    Vector3 idleMouse;
    string neglectLine;    // Choose 가 반응 글 대신 쓴다 (그냥 두어서 나간 손님)
    bool neglecting;       // 지금 Choose 는 내가 고른 것이 아니다
    static string LeftAlone { get { return Lang.T("아무것도 하지 않음"); } }   // 정산·배드 엔딩의 '선택'

    static readonly string[] NudgeActs = { Lang.K("(헛기침을 한다.)"), Lang.K("(손끝으로 계산대를 톡톡 두드린다.)"), Lang.K("(벽시계를 올려다보고, 다시 이쪽을 본다.)") };
    static readonly string[] NudgeSays = { Lang.K("저기요. …계산 안 해 주세요?"), Lang.K("…저 아까부터 여기 있었는데요."), Lang.K("저기… 안 되는 거예요?") };
    static readonly string[] NudgeLooks = { Lang.K("(출입문 쪽을 한 번 돌아본다.)"), Lang.K("(한참 이쪽만 본다.)") };
    static readonly string[] LeaveSays = { Lang.K("…됐어요. 그냥 갈게요."), Lang.K("…다음에 올게요.") };
    static readonly string[] LeaveActs = { Lang.K("(한참 기다리다, 물건을 두고 돌아선다.)"), Lang.K("(말없이 돌아선다. 물건은 그대로 남았다.)") };

    // Update 에서 (일시정지 중에는 부르지 않는다)
    void UpdateIdle()
    {
        bool moved = Input.anyKey || (Input.mousePosition - idleMouse).sqrMagnitude > 4f || Input.mouseScrollDelta.sqrMagnitude > 0.01f
                     || Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.05f;
        idleMouse = Input.mousePosition;
        idleQuiet = moved ? 0f : idleQuiet + Time.deltaTime;
        if (idleQuiet > AwaySec && !BotRun && menu == Menu.None && CanPause) { idleQuiet = 0f; OpenPause(); return; }   // 정말 자리를 비웠다: 벌하지 않고 멈춰 둔다

        bool atEvent = phase == Phase.Event && current != null && arrived;
        if (!atEvent && phase != Phase.Reaction) { idleSec = 0f; idleStage = 0; idleKey = 0; return; }
        int key, mark;
        unchecked
        {
            key = (int)phase * 31 + records.Count * 7 + slotIndex * 1009 + (current != null ? current.id.GetHashCode() : 0) + (patrolLeadOn ? 3 : 0) + counterPieceStage * 5;
            mark = atEvent ? IdleMark() : 0;
        }
        if (key != idleKey) { idleKey = key; idleMark = mark; idleSec = 0f; idleStage = 0; idlePace = Random.Range(0.92f, 1.12f); return; }
        if (mark != idleMark) { idleMark = mark; idleSec = 0f; idleStage = 0; return; }   // 무언가 했다: 처음부터 다시

        if (!IdleTalking(atEvent)) idleSec += Time.deltaTime * IdleRate() / idlePace;
        if (atEvent) IdleEvent(); else IdleReaction();
    }

    // 지금 화면에 글이 찍히는 중이거나 무언가 벌어지는 중: 시간이 흐르지 않는다
    bool IdleTalking(bool atEvent)
    {
        if (atEvent) return Policing ? policeSay.Count > 0 || !PoliceTyped : log.Count > 0 && !Ui.TypedDone(log[log.Count - 1], GameTime.Now - typedAt);
        if (world != null && (world.AlarmRevealOn || PackingShown)) return true;
        return counterPieceStage == 1 || !Ui.TypedDone(reaction, GameTime.Now - reactionAt);
    }

    float IdleRate()
    {
        var cam = world != null ? CounterCam : null;
        bool reading = notesOpen || phoneOpen || cardOpen || rackOpen || billsOpen || talkOpen || reqOpen || transitOpen || (cam != null && (cam.Zoomed || cam.LookingDown));
        float rate = reading && idleQuiet < IdleReadSec ? 0.25f : idleQuiet < 1.5f ? 0.5f : 1f;
        return state.day == 1 ? rate * 0.7f : rate;   // 첫날은 화면을 익히는 중이다
    }

    // 내가 한 일의 표시. 바뀌면 손을 놓고 있는 것이 아니다
    int IdleMark()
    {
        unchecked
        {
            int m = 17;
            foreach (var kv in posScannedUnits) m += kv.Value * 101;
            m = m * 31 + posFallbackScanned + (askedId ? 1 : 0) + (askedLast ? 2 : 0) + (kindDone ? 4 : 0) + (talked ? 8 : 0) + (cigFetched ? 16 : 0) + (int)req * 32;
            m = m * 31 + (transitInput != null ? transitInput.Length : 0) + (Delivering ? DeliveryCounted * 7 : 0) + policeStage * 53 + (policeOptions != null ? 1 : 0);
            return m;
        }
    }

    // ------------------------------------------------------------ 손님·전화·경찰·물류

    void IdleEvent()
    {
        if (Policing) { IdlePolice(); return; }
        bool customer = current.truth == "human" || current.truth == "mimic";
        if (!customer) { IdleCall(); return; }
        float first = Delivering ? 40f : 28f, second = Delivering ? 70f : 52f, leave = Delivering ? 105f : 78f;
        int h = (current.id.GetHashCode() & 0x7fffffff) + state.day;
        bool speaks = current.dialogue != null && !string.IsNullOrEmpty(current.dialogue.enter) && !current.dialogue.enter.StartsWith("(") && current.type != "finale";   // 말을 하지 않는 손님은 끝까지 말하지 않는다
        if (idleStage == 0 && idleSec >= first)
        {
            idleStage = 1;
            int act = h % NudgeActs.Length;
            log.Add(Lang.T(NudgeActs[act]));
            if (world != null) world.CustomerWaits(act);
        }
        else if (idleStage == 1 && idleSec >= second)
        {
            idleStage = 2;

            log.Add(Delivering && speaks ? Lang.T("…저, 다음 집도 가야 해서요.") : speaks ? Lang.T(NudgeSays[h % NudgeSays.Length]) : Lang.T(NudgeLooks[h % NudgeLooks.Length]));
            if (world != null && !speaks && h % NudgeLooks.Length == 0) world.CustomerWaits(StoreWorld.WaitDoor);
        }
        else if (idleStage == 2 && idleSec >= leave)
        {
            // 물류 기사·하은·마지막 손님은 저마다의 나가는 말이 있다 (on_refuse)
            bool own = Delivering || RunRules.IsSeniorFake(current) || current.type == "finale";
            Neglect("refuse", own ? null : speaks ? Lang.T(LeaveSays[h % LeaveSays.Length]) : HasGoods ? Lang.T(LeaveActs[h % LeaveActs.Length]) : Lang.T("(한참 기다리다, 말없이 돌아선다.)"));
        }
    }

    // 전화벨은 혼자 그친다. 유리문 밖의 것은 두 번 더 두드린다
    void IdleCall()
    {
        bool door = current.id == ReturnEventId;
        if (door && idleStage < 2 && idleSec >= (idleStage == 0 ? 18f : 36f))
        {
            idleStage++;
            log.Add(idleStage == 1 ? Lang.T("(똑. 똑. 똑.)") : Lang.T("(똑똑똑똑. 손바닥이 유리에 붙어 있다.)"));
            if (world != null) world.DoorFigureKnocks(idleStage);
            return;
        }
        if (idleSec >= (door ? 56f : 40f)) Neglect("ignore", null);
    }

    // 경찰: 한 번 더 묻고, 그래도 말이 없으면 수첩에 적고 다음으로
    void IdlePolice()
    {
        if (idleStage == 0 && idleSec >= 25f)
        {
            idleStage = 1;
            log.Add(PoliceAsking ? Lang.T("(경찰이 펜을 든 채 대답을 기다린다.)") : Lang.T("(경찰이 명함을 이쪽으로 조금 더 민다.)"));
            return;
        }
        if (idleStage != 1 || idleSec < 50f) return;
        idleStage = 2;
        if (PoliceAsking) PoliceSilence();
        else if (!PoliceBusy) Neglect("see_off", null);
    }

    // 그냥 두어서 저절로 정해졌다 (고르지 않은 것도 선택이다)
    void Neglect(string choice, string line)
    {
        Debug.Log("[idle] D" + state.day + " " + current.id + " left alone -> " + choice);
        cardOpen = rackOpen = billsOpen = talkOpen = reqOpen = transitOpen = false;
        neglectLine = line;
        neglecting = true;
        int before = records.Count;
        Choose(choice);
        neglectLine = null;
        neglecting = false;
        if (records.Count == before) idleSec = 0f;   // 고를 수 없는 때였다: 조금 뒤 다시
    }

    // ------------------------------------------------------------ 손님을 보낸 뒤·순찰 알림

    void IdleReaction()
    {
        if (!patrolLeadOn)
        {
            if (idleSec >= 40f) { idleSec = 0f; AfterReaction(); }   // 다음 손님은 기다려 주지 않는다
            return;
        }
        if (idleStage < 2 && idleSec >= (idleStage == 0 ? 25f : 50f))
        {
            idleStage++;
            reaction = idleStage == 1 ? Lang.T("(점검 알림이 다시 울린다. 순찰 시간이다.)") : Lang.T("(알림이 그치지 않는다. 나가 봐야 한다.)");
            reactionAt = GameTime.Now;
            reactionScroll = Vector2.zero;
            if (world != null) world.PatrolCall(StoreWorld.LeadPos);
        }
        else if (idleStage == 2 && idleSec >= 85f) { Debug.Log("[idle] D" + state.day + " patrol starts by itself"); AfterReaction(); }
    }
}
