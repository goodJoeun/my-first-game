using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Unity -batchmode -nographics -executeMethod SoundDump.Run -quit [-dumpdir D:/sdgen/sounds/now] (PLAN_STEAM 3-2, 12-07)
// 게임이 코드로 합성하는 소리(SynthClips.SynthSoundTiers)를 모두 WAV 로 꺼낸다. 녹음본이 있어도 합성본을 꺼낸다(SynthClips.SynthOnly).
// index.tsv: 이름·차례·길이·평균 크기(소리 나는 부분의 RMS, dBFS)·가장 큰 값·쓰는 곳.
// 쓰임: 녹음본 후보와 나란히 들어 볼 기준, 녹음본의 크기를 합성본에 맞출 기준(Tools/portraits/sounds.py), PLAN_NEXT 8-1 소리 크기 표.
public static class SoundDump
{
    [MenuItem("Tools/Dump Synth Sounds")]
    public static void Run()
    {
        string dir = CmdArgs.Value("-dumpdir") ?? "D:/sdgen/sounds/now";
        Directory.CreateDirectory(dir);
        SynthClips.SynthOnly = true;
        try { Dump(dir); }
        finally { SynthClips.SynthOnly = false; }
    }

    static void Dump(string dir)
    {
        var sources = Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
            .ToDictionary(p => p.Replace('\\', '/'), p => File.ReadAllLines(p));
        var clips = new Dictionary<string, AudioClip>();
        var where = new Dictionary<string, List<string>>();
        var flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // 1) 인자 없는 합성 함수: 부르면 이름 붙은 클립이 나온다
        foreach (var m in typeof(SynthClips).GetMethods(flags))
        {
            if (m.ReturnType != typeof(AudioClip) || m.GetParameters().Length != 0) continue;
            AudioClip c = null;
            try { c = (AudioClip)m.Invoke(null, null); }
            catch (System.Exception e) { Debug.LogWarning("SOUND skip " + m.Name + ": " + e.InnerException?.Message); }
            if (c == null) continue;
            clips[c.name] = c;
            where[c.name] = Callers(sources, m.Name + "()", "static AudioClip " + m.Name);
        }
        // 2) Thud("이름", 노크 수, 간격, 높이, 잡음, 세기): 부르는 곳의 인자 그대로
        var thud = typeof(SynthClips).GetMethod("Thud", flags, null,
            new[] { typeof(string), typeof(int), typeof(float), typeof(float), typeof(float), typeof(float) }, null);
        var rx = new Regex("Thud\\(\"(\\w+)\",\\s*(\\d+),\\s*([\\d.]+)f?,\\s*([\\d.]+)f?,\\s*([\\d.]+)f?,\\s*([\\d.]+)f?\\)");
        foreach (var kv in sources)
            for (int i = 0; i < kv.Value.Length; i++)
                foreach (Match mt in rx.Matches(kv.Value[i]))
                {
                    string n = mt.Groups[1].Value;
                    if (!clips.ContainsKey(n))
                    {
                        var ci = System.Globalization.CultureInfo.InvariantCulture;
                        clips[n] = (AudioClip)thud.Invoke(null, new object[] { n, int.Parse(mt.Groups[2].Value),
                            float.Parse(mt.Groups[3].Value, ci), float.Parse(mt.Groups[4].Value, ci), float.Parse(mt.Groups[5].Value, ci), float.Parse(mt.Groups[6].Value, ci) });
                        where[n] = new List<string>();
                    }
                    where[n].Add(Short(kv.Key) + ":" + (i + 1));
                }
        // 3) 봉투 비닐 소리 (종류 0~3)
        var rustle = typeof(SynthClips).GetMethod("Rustle", flags, null, new[] { typeof(int) }, null);
        for (int k = 0; k < 4 && rustle != null; k++)
        {
            var c = (AudioClip)rustle.Invoke(null, new object[] { k });
            clips[c.name] = c;
            where[c.name] = Callers(sources, "Rustle(", "static AudioClip Rustle");
        }

        var sb = new StringBuilder("name\ttier\tseconds\trms_db\tpeak\tused_at\n");
        int missing = 0;
        for (int t = 0; t < SynthClips.SynthSoundTiers.Length; t++)
            foreach (var n in SynthClips.SynthSoundTiers[t])
            {
                AudioClip c;
                if (!clips.TryGetValue(n, out c)) { missing++; Debug.LogWarning("SOUND missing synth: " + n); continue; }
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                WriteWav(Path.Combine(dir, n + ".wav"), d, c.frequency, c.channels);
                float peak = d.Length == 0 ? 0f : d.Max(x => Mathf.Abs(x));
                sb.Append(n).Append('\t').Append(t + 1).Append('\t').Append((c.samples / (float)c.frequency).ToString("0.00"))
                  .Append('\t').Append(ActiveRmsDb(d).ToString("0.0")).Append('\t').Append(peak.ToString("0.00"))
                  .Append('\t').Append(string.Join(" ", where[n].Distinct().Take(10))).Append('\n');
            }
        var extra = clips.Keys.Where(n => !SynthClips.KnownSoundName(n) && !n.StartsWith("step_")).ToList();
        // 목록 밖 합성음(녹음본으로 못 바꾸는 것: 심장 소리 등)도 들어 볼 수 있게 꺼낸다. 차례는 x.
        foreach (var n in extra)
        {
            var c = clips[n];
            var d = new float[c.samples * c.channels];
            c.GetData(d, 0);
            WriteWav(Path.Combine(dir, n + ".wav"), d, c.frequency, c.channels);
            float peak = d.Length == 0 ? 0f : d.Max(x => Mathf.Abs(x));
            sb.Append(n).Append("\tx\t").Append((c.samples / (float)c.frequency).ToString("0.00"))
              .Append('\t').Append(ActiveRmsDb(d).ToString("0.0")).Append('\t').Append(peak.ToString("0.00"))
              .Append('\t').Append(string.Join(" ", where[n].Distinct().Take(10))).Append('\n');
        }
        File.WriteAllText(Path.Combine(dir, "index.tsv"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("SOUND dump " + clips.Count + " clips → " + dir + "  missing=" + missing + "  unlisted=" + string.Join(",", extra));
    }

    static string Short(string path) { return path.Substring(path.LastIndexOf('/') + 1); }

    static List<string> Callers(Dictionary<string, string[]> sources, string call, string def)
    {
        var r = new List<string>();
        foreach (var kv in sources)
            for (int i = 0; i < kv.Value.Length; i++)
                if (kv.Value[i].Contains(call) && !kv.Value[i].Contains(def)) r.Add(Short(kv.Key) + ":" + (i + 1));
        return r;
    }

    // 소리 나는 부분만의 평균 크기: 1024 샘플 마디마다 RMS, 가장 큰 마디보다 30dB 이상 작은 마디(꼬리·쉼)는 뺀다
    public static float ActiveRmsDb(float[] d)
    {
        const int F = 1024;
        var frames = new List<float>();
        for (int s = 0; s < d.Length; s += F)
        {
            double sum = 0; int n = Mathf.Min(F, d.Length - s);
            for (int i = 0; i < n; i++) sum += d[s + i] * d[s + i];
            frames.Add((float)System.Math.Sqrt(sum / Mathf.Max(1, n)));
        }
        if (frames.Count == 0) return -120f;
        float top = frames.Max(), gate = top * 0.0316f;
        var act = frames.Where(f => f >= gate).ToList();
        double ms = act.Sum(f => (double)f * f) / act.Count;
        return 20f * Mathf.Log10(Mathf.Max(1e-6f, (float)System.Math.Sqrt(ms)));
    }

    static void WriteWav(string path, float[] d, int rate, int ch)
    {
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = d.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch);
            w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var x in d) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(x * 32767f), -32768, 32767));
        }
    }
}
