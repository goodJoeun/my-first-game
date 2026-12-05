using System.Collections.Generic;
using UnityEngine;

// 가끔 놀라는 일 (RunRules.Scare*, 3D 쪽 World/StoreWorld.Scares.cs). 이상현상·위협이 아니다: 신고할 것도, 급여·위험도도 없다.
//  순찰(매장·바깥): 순찰을 시작할 때 이번에 놀랄 때를 정한다 (RunRules.ScareCount, 날이 갈수록 는다).
//   그때가 와도 호출벨·워크인 차임이 울리는 중이거나 등 뒤의 형체가 있으면 미룬다. 종류는 그날 나올 수 있는 것 중
//   이번 순찰에 아직 안 나온 것을 섞어서, 지금 조건이 맞는 것(볼 수 있는 자리, 거리 …)을 한다. 맞는 것이 없으면 조금 뒤 다시.
//   숨소리(breath)는 잡무를 하는 동안에만: 잡무 중에 다음 놀랄 때가 가까우면 그것을 앞당겨 숨소리로 쓴다.
//  계산대: 손님이 판단을 받고 나가는 동안(Reaction)에만, 하루 많아야 한 번 (판단 단서와 겹치지 않게).
public partial class GameController
{
    readonly List<float> scareTimes = new List<float>();   // 이번 순찰에서 놀랄 때 (patrolElapsed 기준, 차례대로)
    readonly List<string> scareDone = new List<string>();  // 이번 순찰에 나온 종류
    float scareLastAt = -100f, scareFailSince = -1f;
    string scareLast;              // 바로 앞에 나온 종류 (다음 순찰에 또 먼저 나오지 않게)
    bool counterScareToday, counterScareDone;
    int counterScareSlot, reactionCount;
    float reactionSince = -1f;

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
        if (world == null) return;
        world.EndScares();
        world.SetScareDay(state.day);
        int n = RunRules.ScareCount(state.day, Random.value);
        float last = PatrolLimit - 20f;
        for (int tries = 0; tries < 60 && scareTimes.Count < n; tries++)
        {
            float t = Random.Range(RunRules.ScareFirstSec, last);
            bool ok = true;
            foreach (var o in scareTimes) if (Mathf.Abs(o - t) < RunRules.ScareGapSec) ok = false;
            if (bellAt > 0f && Mathf.Abs(bellAt - t) < 8f) ok = false;
            if (stalkerAt > 0f && t > stalkerAt - 6f) ok = false;   // 형체가 나오는 날은 그 전에만
            if (ok) scareTimes.Add(t);
        }
        scareTimes.Sort();
    }

    bool ScareBlocked
    {
        get
        {
            return notesOpen || eatOpen || (bellRung && !bellLate) || (chimeRung && !chimeLate)
                   || world.StalkerActive || patrolLeftWarnSoon;
        }
    }
    bool patrolLeftWarnSoon { get { return PatrolLeft < 12f; } }

    // Update 의 순찰 단계에서 (UpdateThreats 다음)
    void UpdateScares()
    {
        if (phase != Phase.Patrol || world == null || scareTimes.Count == 0) return;
        var kinds = RunRules.ScareKinds(patrolOutside ? RunRules.ScareOutside : RunRules.ScareInside, state.day);
        // 잡무 중 숨소리: 다음 놀랄 때가 30초 안이면 앞당긴다
        if (ChoreBusy && kinds.Contains("breath") && !scareDone.Contains("breath") && scareTimes[0] - patrolElapsed < 30f
            && patrolElapsed >= RunRules.ScareFirstSec && patrolElapsed - scareLastAt >= RunRules.ScareGapSec * 0.6f && !ScareBlocked
            && Time.time - choreFrom >= 0.5f)
        {
            if (world.Scare("breath", true)) { Did("breath"); return; }
        }
        if (patrolElapsed < scareTimes[0]) return;
        if (ScareBlocked || patrolElapsed - scareLastAt < RunRules.ScareGapSec * 0.6f) { scareTimes[0] = patrolElapsed + 3f; return; }
        kinds.RemoveAll(k => scareDone.Contains(k) || k == "breath");
        if (kinds.Count > 1) kinds.Remove(scareLast);
        Shuffle(kinds);
        foreach (var k in kinds)
            if (world.Scare(k, ChoreBusy)) { Did(k); return; }
        // 지금은 맞는 것이 없다: 조금 뒤 다시 (15초 넘게 안 되면 이번 것은 버린다)
        if (scareFailSince < 0f) scareFailSince = patrolElapsed;
        if (patrolElapsed - scareFailSince > 15f) { scareTimes.RemoveAt(0); scareFailSince = -1f; }
        else scareTimes[0] = patrolElapsed + 2.5f;
    }

    void Did(string kind)
    {
        scareDone.Add(kind);
        scareLast = kind;
        scareLastAt = patrolElapsed;
        scareFailSince = -1f;
        if (scareTimes.Count > 0) scareTimes.RemoveAt(0);
        Debug.Log("[scare] D" + state.day + " " + (patrolOutside ? "outside " : "inside ") + kind + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
    }

    // Update 에서 (계산대 일): 판단을 받은 손님이 나가는 동안 한 번
    void UpdateCounterScare()
    {
        if (phase != Phase.Reaction) { reactionSince = -1f; return; }
        if (reactionSince < 0f) { reactionSince = Time.time; reactionCount++; }
        if (!counterScareToday || counterScareDone || world == null || reactionCount < counterScareSlot) return;
        float t = Time.time - reactionSince;
        if (t < 1.3f || t > 5f) return;
        var kinds = RunRules.ScareKinds(RunRules.ScareCounter, state.day);
        Shuffle(kinds);
        foreach (var k in kinds)
            if (world.Scare(k, false, true))
            {
                counterScareDone = true;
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

    static void Shuffle(List<string> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            var x = list[i]; list[i] = list[j]; list[j] = x;
        }
    }
}
