using System.Collections.Generic;
using UnityEngine;

// 가끔 놀라는 일 (RunRules.Scare*, 3D 쪽 World/StoreWorld.Scares.cs). 이상현상·위협이 아니다: 신고할 것도, 급여·위험도도 없다.
//  순찰(매장·바깥): 순찰을 시작할 때 이번에 놀랄 때를 정한다 (RunRules.ScareCount, 날이 갈수록 는다).
//   그때가 와도 호출벨·워크인 차임이 울리는 중이거나 등 뒤의 형체가 있으면 미룬다. 종류는 그날 나올 수 있는 것 중
//   이번 순찰에 아직 안 나온 것을 섞어서, 지금 조건이 맞는 것(볼 수 있는 자리, 거리 …)을 한다. 맞는 것이 없으면 조금 뒤 다시.
//  잡무 중 (RunRules.ScareChore): 잡무 한 단계를 시작할 때 ChoreScareChance 로 정해, 하는 동안(고개를 못 돌린다) 한 번.
//   순찰 한 번에 많아야 ChoreScareMax, 앞의 것과 ChoreScareGapSec 넘게 떨어져서. 물건이 쏟아진다, 형광등이 깜빡인다,
//   전자레인지가 혼자 돈다, 등 뒤의 숨소리.
//  계산대: 손님이 판단을 받고 나가는 동안(Reaction)에만, 하루 많아야 한 번 (판단 단서와 겹치지 않게).
//  어제 나온 종류(GameState.scaresYesterday, 순찰·잡무 중·계산대 모두)는 다른 것이 남아 있으면 후보에서 뺀다 (12-07 PLAN_STEAM 2-4:
//  전자레인지가 3·5·6일차에 나왔다). 오늘 나온 것은 scaresToday 에 적고, 날이 바뀔 때 어제 것이 된다 (FinishDay).
public partial class GameController
{
    readonly List<float> scareTimes = new List<float>();   // 이번 순찰에서 놀랄 때 (patrolElapsed 기준, 차례대로)
    readonly List<string> scareDone = new List<string>();  // 이번 순찰에 나온 종류
    float scareLastAt = -100f, scareFailSince = -1f;
    float scareQuietUntil = -1f;   // 공포 연출의 신호가 난 뒤 이때까지는 다른 놀람이 쉰다 (patrolElapsed, RunRules.SetPieceQuietSec)
    string scareLast;              // 바로 앞에 나온 종류 (다음 순찰에 또 먼저 나오지 않게)
    bool counterScareToday, counterScareDone;
    int counterScareSlot, reactionCount;
    float reactionSince = -1f;
    // 잡무 중 놀람
    float choreScareAt = -1f, choreRolledFrom = -1f, choreScareLast = -100f;
    int choreScareCount;

    // StartDay 에서
    void ScaresStartDay()
    {
        int d = Mathf.Clamp(state.day, 0, RunRules.CounterScareChance.Length - 1);
        counterScareToday = Random.Range(0, 100) < RunRules.CounterScareChance[d];
        counterScareDone = false;
        counterScareSlot = Random.Range(2, 6);   // 그날 몇 번째 손님이 나갈 때 (첫 손님은 빼고)
        reactionCount = 0;
        reactionSince = -1f;
        if (world != null) world.EndScares();
    }

    // BeginPatrol 에서 (ThreatsBeginPatrol 다음: 호출벨·형체 때를 피한다)
    void ScaresBeginPatrol()
    {
        scareTimes.Clear();
        scareDone.Clear();
        scareLastAt = -100f;
        scareFailSince = -1f;
        choreScareAt = choreRolledFrom = -1f;
        choreScareLast = -100f;
        choreScareCount = 0;
        if (world == null) return;
        world.EndScares();
        world.SetScareDay(state.day);
        int n = RunRules.ScareCount(state.day, Random.value);
        // 순찰 시간을 n 토막으로 나눠 토막마다 하나 (12-10 REVIEW_FEAR_1210 3: 아무 때나 고르니 처음 1분에 몰리는 날이 많았다)
        // 매장 순찰은 처음엔 잡무 중 놀람·연출이 있으니 순찰 놀람은 ScareInsideFirstSec 부터 (형체가 나오는 날은 그 전이 짧아 그대로)
        float first = !patrolOutside && stalkerAt <= 0f ? RunRules.ScareInsideFirstSec : RunRules.ScareFirstSec, last = PatrolLimit - 20f;
        float part = (last - first) / Mathf.Max(1, n);
        for (int i = 0; i < n; i++)
            for (int tries = 0; tries < 20; tries++)
            {
                float t = Random.Range(first + part * i, first + part * (i + 1));
                bool ok = true;
                foreach (var o in scareTimes) if (Mathf.Abs(o - t) < RunRules.ScareGapSec) ok = false;
                if (bellAt > 0f && Mathf.Abs(bellAt - t) < 8f) ok = false;
                if (stalkerAt > 0f && t > stalkerAt - 6f) ok = false;   // 형체가 나오는 날은 그 전에만
                if (ok) { scareTimes.Add(t); break; }
            }
        scareTimes.Sort();
        scareQuietUntil = -1f;
    }

    bool ScareBlocked
    {
        get
        {
            return notesOpen || eatOpen || (bellRung && !bellLate) || (chimeRung && !chimeLate)
                   || PrankCalling || world.StalkerActive || world.CreeperActive || patrolLeftWarnSoon || caughtBy != null;
        }
    }
    bool patrolLeftWarnSoon { get { return PatrolLeft < 12f; } }

    // Update 의 순찰 단계에서 (UpdateThreats 다음)
    void UpdateScares()
    {
        if (phase != Phase.Patrol || world == null) return;
        UpdateChoreScare();
        if (scareTimes.Count == 0) return;
        var kinds = RunRules.ScareKinds(patrolOutside ? RunRules.ScareOutside : RunRules.ScareInside, state.day);
        if (patrolElapsed < scareTimes[0]) return;
        if (patrolElapsed < scareQuietUntil) { scareTimes[0] = scareQuietUntil; return; }   // 연출 뒤 조용한 틈
        if (ScareBlocked || patrolElapsed - scareLastAt < RunRules.ScareGapSec * 0.6f) { scareTimes[0] = patrolElapsed + 3f; return; }
        kinds.RemoveAll(k => scareDone.Contains(k) || SetPieceOverlaps(k));
        if (kinds.Count > 1) kinds.Remove(scareLast);
        NotYesterday(kinds);
        Shuffle(kinds);
        foreach (var k in kinds)
            if (world.Scare(k, ChoreBusy)) { Did(k); return; }
        // 지금은 맞는 것이 없다: 조금 뒤 다시 (15초 넘게 안 되면 이번 것은 버린다)
        if (scareFailSince < 0f) scareFailSince = patrolElapsed;
        if (patrolElapsed - scareFailSince > 15f) { scareTimes.RemoveAt(0); scareFailSince = -1f; }
        else scareTimes[0] = patrolElapsed + 2.5f;
    }

    // 잡무 한 단계를 시작하면 한 번 정한다: 이번 단계에 놀랄지, 언제 (하는 도중)
    void UpdateChoreScare()
    {
        if (patrolOutside) return;
        if (ChoreBusy && choreRolledFrom != choreFrom)
        {
            choreRolledFrom = choreFrom;
            int d = Mathf.Clamp(state.day, 0, RunRules.ChoreScareChance.Length - 1);
            if (choreScareCount < RunRules.ChoreScareMax[d] && Time.time - choreScareLast >= RunRules.ChoreScareGapSec
                && Random.Range(0, 100) < RunRules.ChoreScareChance[d])
                choreScareAt = choreFrom + Mathf.Max(0.6f, choreSec - Random.Range(0.25f, 0.7f));   // 일이 끝날 즈음: 끝나자마자 고개가 그쪽으로 돌아간다 (12-14)
        }
        if (choreScareAt < 0f || Time.time < choreScareAt) return;
        if (!ChoreBusy || Time.time > choreScareAt + 1.5f) { choreScareAt = -1f; return; }   // 단계가 끝났다: 이번엔 없다
        if (ScareBlocked || patrolElapsed - scareLastAt < RunRules.ChoreScareAfterSec || patrolElapsed < scareQuietUntil) return;
        var kinds = RunRules.ScareKinds(RunRules.ScareChore, state.day);
        kinds.RemoveAll(k => scareDone.Contains(k));
        NotYesterday(kinds);
        Shuffle(kinds);
        foreach (var k in kinds)
            if (world.Scare(k, true))
            {
                choreScareAt = -1f;
                choreScareCount++;
                choreScareLast = Time.time;
                scareDone.Add(k);
                scareLast = k;
                scareLastAt = patrolElapsed;
                ScaredToday(k);
                Debug.Log("[scare] D" + state.day + " chore " + k + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
                return;
            }
        choreScareAt = -1f;
    }

    void Did(string kind)
    {
        scareDone.Add(kind);
        scareLast = kind;
        scareLastAt = patrolElapsed;
        scareFailSince = -1f;
        ScaredToday(kind);
        if (scareTimes.Count > 0) scareTimes.RemoveAt(0);
        Debug.Log("[scare] D" + state.day + " " + (patrolOutside ? "outside " : "inside ") + kind + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
    }

    // Update 에서 (계산대 일): 판단을 받은 손님이 나가는 동안 한 번
    void UpdateCounterScare()
    {
        if (phase != Phase.Reaction || patrolLeadOn) { reactionSince = -1f; return; }   // 순찰 알림은 손님을 보낸 뒤가 아니다
        if (reactionSince < 0f) { reactionSince = Time.time; reactionCount++; }
        if (world != null && (world.AlarmRevealOn || world.Packing)) { reactionSince = Time.time; return; }   // 비상벨에 정체를 드러내는 괴물이 끝난 뒤부터 센다
        if (!counterScareToday || counterScareDone || world == null || reactionCount < counterScareSlot || CounterPieceOn) return;
        float t = Time.time - reactionSince;
        if (t < 1.3f || t > 5f) return;
        var kinds = RunRules.ScareKinds(RunRules.ScareCounter, state.day);
        NotYesterday(kinds);
        Shuffle(kinds);
        foreach (var k in kinds)
            if (world.Scare(k, false, true))
            {
                counterScareDone = true;
                counterScareReaction = reactionCount;
                ScaredToday(k);
                Debug.Log("[scare] D" + state.day + " counter " + k + " after customer " + reactionCount + " " + world.LastScareNote);
                return;
            }
    }

    // 봇·검사용: 지금 곧바로 하나 (조건이 안 맞으면 false)
    bool ForceScare(string kind)
    {
        if (world == null) return false;
        world.SetScareDay(state.day);
        bool ok = world.Scare(kind, ChoreBusy, phase != Phase.Patrol);
        Debug.Log("[scare] force " + kind + " -> " + ok + " " + world.LastScareNote);
        return ok;
    }

    // 어제 나온 종류는 뺀다. 다 빠지면 그대로 둔다 (후보가 모자라면 다시 넣는다)
    void NotYesterday(List<string> kinds)
    {
        var y = state.scaresYesterday;
        if (y == null || y.Count == 0) return;
        if (kinds.Exists(k => !y.Contains(k))) kinds.RemoveAll(y.Contains);
    }

    void ScaredToday(string kind)
    {
        if (state.scaresToday == null) state.scaresToday = new List<string>();
        if (!state.scaresToday.Contains(kind)) state.scaresToday.Add(kind);
    }

    static void Shuffle(List<string> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            var x = list[i]; list[i] = list[j]; list[j] = x;
        }
    }
}
