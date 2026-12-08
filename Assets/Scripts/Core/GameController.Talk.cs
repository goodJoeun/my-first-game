using UnityEngine;

// 말 걸기 (PLAN_NEXT 3-2): 손님마다 세 질문 가운데 하나만 물을 수 있다. 최종 판단이 아니다.
// 대답은 이벤트의 dialogue.ask → NPC 기본 대답(NpcData.ask) → 흔한 대답 순서로 찾는다.
// 괴물(위장 단골 제외)은 말투 수칙(R06)이 나온 4일차부터 세 질문 가운데 '하나'에서만 말이 어긋난다:
// 묻는 말을 토씨까지 똑같이 되묻거나, 맑은 밤인데 비가 온다고 하거나, 반말과 존댓말을 섞는다.
// 어느 질문에서 어긋나는지는 변형마다 정해져 있어서, 묻는다고 늘 드러나지는 않는다.
// 위장 단골은 진짜의 고정 사실과 어긋나는 대답을 이벤트 dialogue.ask 에 직접 적는다 (R05).
public partial class GameController
{
    static readonly string[] AskKeys = { "where", "rain", "time" };
    static readonly string[] AskQuestions = { Lang.K("어디 다녀오세요?"), Lang.K("밖에 비 와요?"), Lang.K("늘 이 시간에 오세요?") };
    const int TalkSlipFromDay = 4;   // 말투 수칙 R06 이 나오는 날

    bool talked, talkOpen;
    int dayTalkPay, dayTalkAngry;

    static string SlipKey(EventData e)
    {
        return AskKeys[((e.id + "/slip").GetHashCode() & 0x7fffffff) % AskKeys.Length];
    }

    // 괴물이 어긋나는 대답 (말투 수칙 R06: 되풀이·반말 섞기, 보이는 것과 다른 말)
    static string SlipLine(string key)
    {
        switch (key)
        {
            case "where": return Lang.T("밖에서 왔어. …왔어요. 밖에서.");
            case "rain": return Lang.T("네, 와요. 많이 와요. 우산 없으면 다 젖어요.");
            default: return Lang.T(AskQuestions[2]);   // 묻는 말을 그대로 되묻는다
        }
    }

    static AskLine Find(AskLine[] list, string key)
    {
        if (list == null) return null;
        foreach (var l in list) if (l != null && l.q == key && !string.IsNullOrEmpty(l.a)) return l;
        return null;
    }

    AskLine AnswerFor(EventData e, string key)
    {
        var own = Find(e.dialogue != null ? e.dialogue.ask : null, key);
        if (own != null) return own;
        if (e.truth == "mimic" && !RunRules.PosesAsKnown(e) && state.day >= TalkSlipFromDay && SlipKey(e) == key)
            return new AskLine { q = key, a = SlipLine(key) };
        var npc = repo.Npc(e.npc);
        var def = Find(npc != null ? npc.ask : null, key);
        if (def != null) return def;
        switch (key)
        {
            case "where": return new AskLine { q = key, a = Lang.T("그냥 좀 나왔어요.") };
            case "rain": return new AskLine { q = key, a = Lang.T("아뇨, 안 오던데요.") };
            default: return new AskLine { q = key, a = Lang.T("가끔요.") };
        }
    }

    void AskQuestion(int k)
    {
        if (talked || k < 0 || k >= AskKeys.Length) return;
        talked = true;
        talkOpen = false;
        log.Add("(" + Lang.T(AskQuestions[k]) + ")");
        var a = AnswerFor(current, AskKeys[k]);
        log.Add(a.a);
        if (a.pay != 0)
        {
            dayPay += a.pay;
            dayTalkPay += a.pay;
            dayTalkAngry++;
        }
    }
}
