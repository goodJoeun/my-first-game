using UnityEngine;

// 손님의 부탁 (PLAN_NEXT 3-3). 일부 손님이 계산대 앞에 서자마자 부탁한다. 최종 판단이 아니다.
// 들어주려면 시선을 돌리거나(전자레인지·계산대 밑 서랍) 자리를 떠야(창고) 한다. 그동안 손님은 등 뒤에 있다.
//  - 사람의 부탁을 거절하거나 모른 척 계산하면 급여가 깎인다. 교통카드 금액을 틀려도 깎인다.
//  - 괴물의 부탁을 들어주면 위험도가 오르고, 돌아보면 그 손님이 계산대 안쪽 바로 옆에 서 있다 (수칙 R06B).
//  - 부탁하는 말·거절당했을 때의 말은 사람과 괴물이 똑같다. 급여는 부탁을 거절한 순간이 아니라
//    판단할 때 깎는다 (화면의 급여가 바로 줄지 않아야 급여로 사람·괴물을 가려낼 수 없다).
public partial class GameController
{
    public const int RequestRefusePay = -500;   // 사람의 부탁을 거절함
    public const int TransitWrongPay = -500;    // 교통카드 충전 금액을 틀림
    public const int RequestMonsterRisk = 1;    // 괴물의 부탁을 들어줌
    public const string RequestRule = "R06B";
    const float MicrowaveSec = 10f;             // 전자레인지 30초 (화면에는 30초로 센다)
    const float DrawerSec = 3.2f;               // 계산대 밑 서랍 뒤지기
    const float PeekSec = 1.8f;                 // 계산대 안쪽에 선 괴물을 보는 시간
    const float MicrowaveYaw = 70f, MicrowavePitch = 8f, DrawerPitch = 52f;   // 피치는 + 가 아래

    enum Req { None, Pending, Doing, Done, Refused }
    Req req;
    bool reqOpen, transitOpen, transitWrong, errandWalk, errandPeek;
    string transitInput = "";
    float errandStart, errandEnd, peekEnd;
    int dayRequestRefused, dayRequestPay, dayRequestMonster;

    RequestData Request
    {
        get { return current != null && current.request != null && !string.IsNullOrEmpty(current.request.kind) ? current.request : null; }
    }

    void BeginRequest(EventData e)
    {
        req = e.request != null && !string.IsNullOrEmpty(e.request.kind) && RunRules.IsCustomer(e) ? Req.Pending : Req.None;
        reqOpen = transitOpen = transitWrong = errandWalk = errandPeek = false;
        transitInput = "";
    }

    // 손님이 계산대 앞에 서면 (enter 대사 다음에) 부탁을 말한다
    void SayRequest()
    {
        var r = Request;
        if (r != null && req == Req.Pending && !string.IsNullOrEmpty(r.line)) log.Add(r.line);
    }

    static string RequestAction(RequestData r)
    {
        switch (r.kind)
        {
            case "microwave": return Lang.T("전자레인지 돌리기");
            case "storage": return Lang.T("창고에서 꺼내 오기");
            case "key": return Lang.T("화장실 열쇠 찾기");
            case "charger": return Lang.T("충전기 찾아 주기");
            case "transit": return Lang.T("교통카드 충전하기");
        }
        return Lang.T("들어주기");
    }

    // 들어준다
    void DoRequest()
    {
        var r = Request;
        if (r == null || req != Req.Pending) return;
        reqOpen = talkOpen = rackOpen = cardOpen = billsOpen = false;
        if (r.kind == "transit") { transitOpen = true; transitInput = ""; return; }   // 포스기에서 금액을 넣는다

        req = Req.Doing;
        errandStart = Time.time;
        var cam = CounterCam;
        switch (r.kind)
        {
            case "microwave":
                errandEnd = Time.time + MicrowaveSec;
                if (cam != null) { cam.locked = true; cam.LookAt(MicrowaveYaw, MicrowavePitch); }
                if (world != null) world.RunMicrowave(MicrowaveSec);
                break;
            case "storage":
                errandWalk = world != null;
                errandEnd = Time.time + DrawerSec;   // 3D 매장이 없으면 그냥 잠깐 다녀온다
                if (world != null) world.BeginErrandWalk();
                break;
            default:   // key, charger: 계산대 밑 서랍을 내려다보며 찾는다
                errandEnd = Time.time + DrawerSec;
                if (cam != null) { cam.locked = true; cam.LookAt(0f, DrawerPitch); }
                break;
        }
        phase = Phase.Errand;
    }

    void RefuseRequest()
    {
        var r = Request;
        if (r == null || req != Req.Pending) return;
        req = Req.Refused;
        reqOpen = transitOpen = false;
        log.Add(Lang.T("(부탁을 거절했다.)"));
        if (!string.IsNullOrEmpty(r.refused)) log.Add(r.refused);
    }

    // Update 에서 부른다 (Phase.Errand)
    void UpdateErrand()
    {
        if (errandPeek)
        {
            if (Time.time >= peekEnd) EndPeek();
            return;
        }
        if (errandWalk)
        {
            world.SetPatrolInput(!notesOpen);
            if (!notesOpen && Input.GetKeyDown(KeyCode.E)) world.TryFetch();
            if (world.ErrandBackAtCounter) FinishErrand();
            return;
        }
        if (Time.time >= errandEnd) FinishErrand();
    }

    void FinishErrand()
    {
        var r = Request;
        req = Req.Done;
        if (errandWalk && world != null) world.EndErrandWalk();
        errandWalk = false;
        if (r != null && r.kind == "storage" && r.item != null && !string.IsNullOrEmpty(r.item.id) && world != null)
            for (int i = 0; i < Mathf.Clamp(r.item.qty, 1, 3); i++) world.AddCounterItem(r.item.id, r.item.name, true);

        var cam = CounterCam;
        if (RunRules.IsMonster(current))
        {
            // 돌아보면 계산대 안쪽, 바로 옆에 서 있다
            state.risk = Mathf.Clamp(state.risk + RequestMonsterRisk, 0, RiskLimit);
            dayRequestMonster++;
            if (world != null && world.PeekInsideCounter(PeekSec))
            {
                var eye = Camera.main != null ? Camera.main.transform.position : new Vector3(0f, 1.62f, -0.9f);
                var to = StoreWorld.InsideCounterSpot - new Vector3(eye.x, 0f, eye.z);
                if (cam != null) { cam.locked = true; cam.LookAt(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 3f); }
            }
            log.Add(Lang.T("(돌아보니 손님이 계산대 안쪽, 바로 옆에 서 있다.)"));
            errandPeek = true;
            peekEnd = Time.time + PeekSec + 0.3f;
            return;
        }
        if (cam != null) { cam.locked = false; cam.LookAt(0f, 0f); }
        if (r != null && !string.IsNullOrEmpty(r.done)) log.Add(r.done);
        phase = Phase.Event;
    }

    void EndPeek()
    {
        errandPeek = false;
        var cam = CounterCam;
        if (cam != null) { cam.locked = false; cam.LookAt(0f, 0f); }
        log.Add(Lang.T("(형광등이 깜빡이자, 손님은 계산대 앞 제자리에 서 있다.)"));
        var r = Request;
        if (r != null && !string.IsNullOrEmpty(r.done)) log.Add(r.done);
        phase = Phase.Event;
    }

    // ---------------------------------------------------------------- 교통카드 충전 (포스기에서 금액을 직접 넣는다)

    int TransitAmount()
    {
        int v;
        return int.TryParse(transitInput, out v) ? v : 0;
    }

    void TransitKey(char c)
    {
        if (!transitOpen) return;
        if (c == '<') { if (transitInput.Length > 0) transitInput = transitInput.Substring(0, transitInput.Length - 1); return; }
        if (c < '0' || c > '9' || transitInput.Length >= 6) return;
        if (transitInput.Length == 0 && c == '0') return;
        transitInput += c;
    }

    void TransitAdd(int won)
    {
        if (!transitOpen) return;
        transitInput = Mathf.Min(TransitAmount() + won, 999999).ToString();
    }

    void ConfirmTransit()
    {
        var r = Request;
        int amount = TransitAmount();
        if (r == null || !transitOpen || amount <= 0) return;
        transitOpen = false;
        req = Req.Done;
        AddPosLine(Lang.T("교통카드 충전"), amount, 1, Lang.T("충전"));
        posMessage = Lang.F("교통카드 충전  {0}", Won(amount));
        posMessageAt = GameTime.Now;
        if (world != null) world.ScanBeep();
        if (amount != r.amount)
        {
            transitWrong = true;
            log.Add(string.IsNullOrEmpty(r.wrong) ? Lang.T("…그 금액 아닌데요.") : r.wrong);
        }
        else if (!string.IsNullOrEmpty(r.done)) log.Add(r.done);
    }

    // ---------------------------------------------------------------- 판단할 때

    // 모른 척 계산하면 거절한 것으로 본다 (그 말은 사람·괴물이 똑같이 한다). 급여는 사람만 깎인다.
    string RequestOnChoose(string choice)
    {
        var r = Request;
        if (r == null) return null;
        transitOpen = reqOpen = false;
        string grumble = null;
        if (req == Req.Pending && choice == "sell")
        {
            req = Req.Refused;
            grumble = r.refused;
        }
        if (RunRules.IsMonster(current)) return grumble;
        int pay = 0;
        if (req == Req.Refused) { pay += RequestRefusePay; dayRequestRefused++; }
        if (transitWrong) { pay += TransitWrongPay; dayRequestRefused++; }
        dayPay += pay;
        dayRequestPay += pay;
        return grumble;
    }
}
