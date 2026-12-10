using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 등 뒤의 형체가 서 있는 통로의 형광등 (PLAN_STEAM 4-2, 12-07).
// 환한 형광등 아래에서는 새카만 형체가 '검은 마네킹'으로 보였다. 형체가 서 있는 동안 가장 가까운 매장 형광등 둘이
// StalkerDimLevel 까지 낮아지고 가끔 더 떨어지듯 깜빡이며, 안정기가 웅웅거린다. 형체가 옮기면 불도 따라 옮기고,
// 사라지면(신고·붙잡힘·순찰 끝) StalkerDimBack 초 동안 돌아온다.
//  - 이상현상 '꺼진 형광등'(light_off)과 헷갈리지 않게: 끄지 않고 낮추기만 하고, 형체와 같이 돌아온다. 꺼진 등은 건드리지 않는다.
//  - 낮아진 형광등을 겨눠 신고해도 형체를 신고한 것으로 친다 (그 불이 낮아진 것이 형체 때문이라서; 틀린 신고 벌금 없음).
//  - SetLights·StoreLightsFromOutside 가 불을 다시 켜도 ApplyStalkerDim 으로 이 등들만 다시 낮춘다 (offLight 처럼).
public partial class StoreWorld
{
    const float StalkerDimLevel = 0.32f;   // 형체 가까운 형광등의 밝기 (원래의 몇 배)
    const float StalkerDimIn = 0.5f;       // 낮아지는 데 걸리는 시간 (초)
    const float StalkerDimBack = 0.8f;     // 돌아오는 데 걸리는 시간 (초)
    readonly List<int> stalkerDimNow = new List<int>();                  // 지금 형체 가까이 있는 등 (lights / lightTubes 번호)
    readonly Dictionary<int, float> stalkerDimAmt = new Dictionary<int, float>();   // 등마다 얼마나 낮아졌는지 (0 그대로 ~ 1 다 낮아짐)
    GameObject stalkerDimRoot;              // 낮아진 형광등의 신고 판정 영역
    AudioSource stalkerDimBuzz;
    float stalkerDimFlick = 1f, stalkerDimFlickAt;
    float lightK = 1f;                      // SetLights·StoreLightsFromOutside 가 마지막으로 준 세기

    // 형체가 서거나 옮길 때: 그 자리에서 가장 가까운 매장 형광등 둘. 워크인 안이면 없다.
    void StalkerDimAt(Vector3 pos)
    {
        stalkerDimNow.Clear();
        if (!StoreLayout.InWalkIn(pos))
        {
            var order = new List<int>();
            for (int i = 1; i <= StoreLayout.StoreLights.Length && i < lights.Length && i < lightTubes.Length; i++)
                if (i != offLight && lightTubes[i] != null) order.Add(i);
            order.Sort((x, y) => FlatDist(StoreLayout.StoreLights[x - 1] - pos).CompareTo(FlatDist(StoreLayout.StoreLights[y - 1] - pos)));
            for (int k = 0; k < 2 && k < order.Count; k++) stalkerDimNow.Add(order[k]);
        }
        foreach (var i in stalkerDimNow) if (!stalkerDimAmt.ContainsKey(i)) stalkerDimAmt[i] = 0f;
        StalkerDimTargets();
        if (stalkerDimNow.Count > 0)
        {
            if (stalkerDimBuzz == null)
            {
                var go = new GameObject("StalkerDimBuzz");
                stalkerDimBuzz = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
                stalkerDimBuzz.clip = BallastBuzzClip();
                stalkerDimBuzz.loop = true;
                stalkerDimBuzz.spatialBlend = 1f;
                stalkerDimBuzz.minDistance = 1.2f;
                stalkerDimBuzz.maxDistance = 8f;
                stalkerDimBuzz.rolloffMode = AudioRolloffMode.Linear;
                stalkerDimBuzz.volume = 0f;
                stalkerDimBuzz.Play();
            }
            stalkerDimBuzz.transform.position = lightTubes[stalkerDimNow[0]].bounds.center;
        }
    }

    // 낮아진 형광등을 겨누면 형체를 겨눈 것: 형체 이상현상의 판정 영역을 형광등마다 하나씩
    void StalkerDimTargets()
    {
        Anomaly a;
        anomalies.TryGetValue(RunRules.StalkerKind, out a);
        if (stalkerDimRoot != null)
        {
            if (a != null)
            {
                a.spawned.Remove(stalkerDimRoot);
                foreach (var c in stalkerDimRoot.GetComponentsInChildren<BoxCollider>(true)) { a.targets.Remove(c); targetInfo.Remove(c); }
            }
            Destroy(stalkerDimRoot);
            stalkerDimRoot = null;
        }
        if (a == null || stalkerDimNow.Count == 0) return;
        stalkerDimRoot = new GameObject("StalkerDimTargets");
        a.spawned.Add(stalkerDimRoot);
        foreach (var i in stalkerDimNow)
            Target(RunRules.StalkerKind, a, stalkerDimRoot.transform, lightTubes[i].bounds.center, new Vector3(1.6f, 0.4f, 0.6f), Lang.T("형광등"));
    }

    readonly List<int> stalkerDimKeys = new List<int>();   // 도는 동안 사전을 바꾸므로 열쇠를 옮겨 둔다 (매 프레임 새 목록 없이)

    // UpdatePatrol 에서 (형체가 사라진 뒤 돌아오는 것까지)
    void UpdateStalkerDim()
    {
        if (stalkerDimAmt.Count == 0) return;
        bool on = stalker != null;
        if (!on && stalkerDimNow.Count > 0) { stalkerDimNow.Clear(); StalkerDimTargets(); }
        if (on && Time.time >= stalkerDimFlickAt)
        {
            // 가끔 한 번 더 떨어진다 (안정기가 나간 형광등처럼)
            bool dip = stalkerDimFlick >= 1f && Random.value < 0.3f;
            stalkerDimFlick = dip ? Random.Range(0.3f, 0.65f) : 1f;
            stalkerDimFlickAt = Time.time + (dip ? Random.Range(0.06f, 0.16f) : Random.Range(0.7f, 2.0f));
        }
        stalkerDimKeys.Clear();
        stalkerDimKeys.AddRange(stalkerDimAmt.Keys);
        foreach (var i in stalkerDimKeys)
        {
            bool want = stalkerDimNow.Contains(i);
            float v = Mathf.MoveTowards(stalkerDimAmt[i], want ? 1f : 0f, Time.deltaTime / (want ? StalkerDimIn : StalkerDimBack));
            if (v <= 0f && !want) { stalkerDimAmt.Remove(i); LightAt(i, 1f); continue; }
            stalkerDimAmt[i] = v;
        }
        ApplyStalkerDim();
        if (stalkerDimBuzz != null)
        {
            float most = 0f;
            foreach (var v in stalkerDimAmt.Values) most = Mathf.Max(most, v);
            stalkerDimBuzz.volume = 0.2f * most * lightK;
            if (stalkerDimAmt.Count == 0) { Destroy(stalkerDimBuzz.gameObject); stalkerDimBuzz = null; }
        }
    }

    // SetLights·StoreLightsFromOutside 뒤에 다시 낮춘다
    void ApplyStalkerDim()
    {
        foreach (var kv in stalkerDimAmt)
            LightAt(kv.Key, 1f - kv.Value * (1f - StalkerDimLevel * stalkerDimFlick));
    }

    void LightAt(int i, float f)
    {
        if (i <= 0 || i >= lights.Length || i >= lightTubes.Length || i == offLight) return;
        lights[i].intensity = baseIntensity[i] * lightK * f;
        TubeGlow(lightTubes[i], lightK * f);
    }

    // 순찰이 끝날 때 (EndStalker): 바로 원래대로
    void StalkerDimClear()
    {
        stalkerDimNow.Clear();
        StalkerDimTargets();
        foreach (var i in stalkerDimAmt.Keys) LightAt(i, 1f);
        stalkerDimAmt.Clear();
        if (stalkerDimBuzz != null) { Destroy(stalkerDimBuzz.gameObject); stalkerDimBuzz = null; }
    }
}
