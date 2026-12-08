using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 엔딩 모음 기록 (PLAN_STEAM 6-4, 12-08). save.json 과 따로 persistentDataPath/endings.json 에 둔다
// (새로 시작해도 지워지지 않는다. Steam 클라우드 저장은 6-6 에서 이 파일도 올린다).
//  - 본 엔딩: 엔딩 id (RunRules.EndingOrder 의 8개와 위험도 10 의 "bad"), 처음 본 날짜, 그때의 회차 번호
//  - 회차 수: '새로 시작'을 누른 수. 가장 멀리 간 날: 출근한 날 가운데 가장 큰 일차.
public static class EndingBook
{
    public const string Bad = "bad";

    [Serializable] public class Seen { public string id; public string date; public int run; }
    [Serializable] public class Data { public List<Seen> seen = new List<Seen>(); public int runs; public int furthest; }

    static Data data;
    static string Path { get { return System.IO.Path.Combine(Application.persistentDataPath, "endings.json"); } }

    public static Data Get()
    {
        if (data != null) return data;
        try { if (File.Exists(Path)) data = JsonUtility.FromJson<Data>(File.ReadAllText(Path)); }
        catch (Exception ex) { Debug.LogWarning("엔딩 기록 불러오기 실패: " + ex.Message); }
        if (data == null) data = new Data();
        if (data.seen == null) data.seen = new List<Seen>();
        return data;
    }

    static void Save()
    {
        try { File.WriteAllText(Path, JsonUtility.ToJson(Get(), true)); }
        catch (Exception ex) { Debug.LogWarning("엔딩 기록 저장 실패: " + ex.Message); }
    }

    public static Seen Find(string id)
    {
        foreach (var s in Get().seen) if (s.id == id) return s;
        return null;
    }

    // 엔딩을 보았다 (처음일 때만 적는다)
    public static void Saw(string id)
    {
        if (string.IsNullOrEmpty(id) || Find(id) != null) return;
        Get().seen.Add(new Seen { id = id, date = DateTime.Now.ToString("yyyy-MM-dd"), run = Mathf.Max(1, Get().runs) });
        Save();
    }

    public static void NewRun() { Get().runs++; Save(); }

    public static void Reach(int day)
    {
        if (day <= Get().furthest) return;
        Get().furthest = day;
        Save();
    }

    // "2026-12-08" → 언어에 맞춘 날짜
    public static string DateText(string iso)
    {
        DateTime d;
        if (!DateTime.TryParse(iso, out d)) return iso;
        return Lang.F("date|{0}. {1}. {2}.", d.Year, d.Month, d.Day);
    }
}
