using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 회차 배치 보기 (12-10): 시드 1~6 의 날마다 손님 NPC(*는 괴물)를 찍고, 시드 300개로
// NPC별 회차당 등장 날 수(PLANDAYS)·어제 온 사람이 오늘 또 오는 비율·1일차 조합 수(PLANREPEAT)를 센다.
// 배치 모드: -executeMethod PlanDump.Run. "같은 손님이 매일 온다"는 느낌을 수치로 보려고 만들었다 (RULES 1절).
public static class PlanDump
{
    [MenuItem("Tools/Dump Run Plans")]
    public static void Run()
    {
        var repo = new DataRepository();
        repo.Load();
        var src = repo.PlannerSource();
        var sb = new System.Text.StringBuilder();
        var dayNpcs = new Dictionary<string, int>();
        int seeds = 300;
        var perRunDays = new Dictionary<string, float>();
        int total = 0, consecutive = 0;
        var lineups = new HashSet<string>();
        var firsts = new HashSet<string>();
        for (int seed = 1; seed <= seeds; seed++)
        {
            var plan = RunPlanner.Build(src, seed, new List<string>());
            var sched = RunPlanner.Expand(src, plan);
            var seen = new Dictionary<string, HashSet<int>>();
            foreach (var ds in sched)
            {
                if (seed <= 6) sb.Append("PLAN s" + seed + " D" + ds.day + ":");
                foreach (var e in ds.customers)
                {
                    string n = e.npc ?? e.id;
                    if (seed <= 6) sb.Append(" " + n + (RunRules.IsMonster(e) ? "*" : ""));
                    HashSet<int> h; if (!seen.TryGetValue(n, out h)) seen[n] = h = new HashSet<int>(); h.Add(ds.day);
                }
                if (seed <= 6) sb.Append("\n");
            }
            foreach (var kv in seen) { float v; perRunDays.TryGetValue(kv.Key, out v); perRunDays[kv.Key] = v + kv.Value.Count; }
            foreach (var kv in seen) foreach (var d in kv.Value) { total++; if (kv.Value.Contains(d - 1)) consecutive++; }
            var d1 = sched.Find(x => x.day == 1);
            if (d1 != null) { var ids = new List<string>(); foreach (var e in d1.customers) ids.Add(e.id); ids.Sort(); lineups.Add(string.Join(",", ids.ToArray())); }
            if (d1 != null && d1.sequence.Count > 0) firsts.Add(d1.sequence[0]);
        }
        Debug.Log(sb.ToString());
        var keys = new List<string>(perRunDays.Keys); keys.Sort((a, b) => perRunDays[b].CompareTo(perRunDays[a]));
        var s2 = new System.Text.StringBuilder("PLANDAYS days-per-run:");
        foreach (var k in keys) s2.Append(" " + k + "=" + (perRunDays[k] / seeds).ToString("0.0"));
        Debug.Log(s2.ToString());
        Debug.Log("PLANREPEAT visits=" + total + " seen_yesterday=" + consecutive + " (" + (100f * consecutive / Mathf.Max(1, total)).ToString("0.0") + "%) day1_lineups=" + lineups.Count + " day1_firsts=" + firsts.Count);
    }
}
