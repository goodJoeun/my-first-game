using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// 번역할 글을 모두 모은다 (PLAN_STEAM 6-1, 12-08).
// Unity -batchmode -nographics -executeMethod LangCheck.Run -quit
//  - 코드: Lang.T("…")·Lang.F("…")·Lang.K("…") 의 첫 문자열 (열쇠)
//  - 데이터: DataRepository 가 불러온 JSON 의 한글 칸 (DataRepository.CollectText)
//  - 표: Resources/Lang/en.json
// → Docs/lang/strings.tsv (원문, 영어, 쓰는 곳 수, 글자 수, 어디) 와 로그
//   LANGCHECK keys=… code=… data=… chars=… translated=… missing=… unused=… left=…
//   left = 감싸지 않은 한글 문자열 (Debug.Log·특성·주석, 'lang:ko' 를 단 줄, Lang.Ko 로 원문과 비교하는 줄은 뺀다)
public static class LangCheck
{
    class Entry { public string ko; public readonly List<string> where = new List<string>(); public bool code, data; }

    static readonly Regex Key = new Regex("Lang\\.(?:T|F|K)\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
    static readonly Regex Lit = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
    static readonly Regex Hangul = new Regex("[\uac00-\ud7a3]");

    [MenuItem("Tools/Lang Check")]
    public static void Run()
    {
        Lang.Set("ko");
        var all = new Dictionary<string, Entry>();
        var order = new List<string>();
        System.Action<string, string, bool> add = (ko, where, code) =>
        {
            Entry e;
            if (!all.TryGetValue(ko, out e)) { e = new Entry { ko = ko }; all[ko] = e; order.Add(ko); }
            if (e.where.Count < 6) e.where.Add(where);
            if (code) e.code = true; else e.data = true;
        };

        // 코드
        var left = new List<string>();
        foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories).OrderBy(x => x, System.StringComparer.Ordinal))
        {
            if (f.EndsWith("Lang.cs")) continue;
            var lines = File.ReadAllLines(f);
            string rel = f.Replace('\\', '/').Substring("Assets/Scripts/".Length);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = StripComment(lines[i]);
                bool hangul = Hangul.IsMatch(line);
                if (!hangul && line.IndexOf('|') < 0) continue;
                var keyAt = new HashSet<int>();
                foreach (Match m in Key.Matches(line))
                {
                    string k = Unescape(m.Groups[1].Value);
                    int bar = k.IndexOf('|');
                    // 한글이 든 열쇠, 또는 한글이 없어도 문맥이 붙은 열쇠 ("date|{0}. {1}. {2}." 처럼 언어마다 차례가 다른 틀)
                    if (Hangul.IsMatch(k) || (bar > 0 && bar < 24 && !Hangul.IsMatch(k.Substring(0, bar)))) add(k, rel + ":" + (i + 1), true);
                    keyAt.Add(m.Groups[1].Index - 1);
                }
                if (!hangul) continue;
                if (line.Contains("Debug.Log") || line.TrimStart().StartsWith("[") || lines[i].Contains("lang:ko") || line.Contains("Lang.Ko(")) continue;
                foreach (Match m in Lit.Matches(line))
                    if (!keyAt.Contains(m.Index) && Hangul.IsMatch(m.Value)) left.Add(rel + ":" + (i + 1) + "  " + m.Value);
            }
        }
        int codeKeys = all.Count;

        // 데이터
        var repo = new DataRepository();
        repo.Load();
        repo.CollectText((ko, where) => add(ko, where, false));

        // 표
        var table = new Dictionary<string, string>();
        var ta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Lang/en.json");
        if (ta != null)
        {
            var t = JsonUtility.FromJson<Lang.LangTable>(ta.text);
            if (t != null && t.items != null) foreach (var it in t.items) if (!string.IsNullOrEmpty(it.ko)) table[it.ko] = it.en;
        }

        int chars = 0, translated = 0, dataKeys = 0;
        var sb = new StringBuilder("ko\ten\tuses\tchars\twhere\n");
        foreach (var k in order)
        {
            var e = all[k];
            if (e.data && !e.code) dataKeys++;
            int n = Hangul.Matches(k).Count;
            chars += n;
            string en;
            bool has = table.TryGetValue(k, out en) && !string.IsNullOrEmpty(en);
            if (has) translated++;
            sb.Append(Esc(k)).Append('\t').Append(has ? Esc(en) : "").Append('\t').Append(e.where.Count).Append('\t').Append(n).Append('\t')
              .Append(string.Join(" ", e.where.ToArray())).Append('\n');
        }
        int unused = table.Keys.Count(k => !all.ContainsKey(k));
        Directory.CreateDirectory("Docs/lang");
        File.WriteAllText("Docs/lang/strings.tsv", sb.ToString(), new UTF8Encoding(false));
        foreach (var l in left) Debug.Log("LANGCHECK left " + l);
        foreach (var k in table.Keys.Where(k => !all.ContainsKey(k)).Take(40)) Debug.Log("LANGCHECK unused " + Esc(k));
        // 게임 글꼴에 없는 글자 (12-11: 글꼴은 Tools/fonts/subset.py 로 줄였다. 새 한자·가나·드문 기호를 쓰면 여기 나온다 → subset.py 를 다시)
        //   Font.HasCharacter 는 OS 글꼴까지 보고 참을 주므로 글꼴 파일의 cmap 을 직접 읽는다
        var fonts = new[] { "NotoSansKR", "NotoSansKR-Bold", "NotoSerifKR" }.Select(n => "Assets/Resources/Fonts/" + n + ".ttf").Where(File.Exists).Select(CmapChars).ToArray();
        var noGlyph = new SortedSet<char>();
        foreach (var s in all.Keys.Concat(table.Values.Where(v => v != null)))
            foreach (char ch in s)
                if (ch > ' ' && !char.IsSurrogate(ch) && fonts.Any(f => !f.Contains(ch))) noGlyph.Add(ch);
        if (noGlyph.Count > 0) Debug.Log("LANGCHECK font missing " + new string(noGlyph.Take(80).ToArray()));
        Debug.Log("LANGCHECK keys=" + all.Count + " code=" + codeKeys + " data=" + dataKeys + " chars=" + chars + " translated=" + translated +
                  " missing=" + (all.Count - translated) + " unused=" + unused + " left=" + left.Count + " font=" + noGlyph.Count + "/" + fonts.Length + " → Docs/lang/strings.tsv");
    }

    // TrueType 글꼴의 cmap (3,10) 형식 12 에 있는 글자 (BMP 만)
    static HashSet<int> CmapChars(string path)
    {
        var b = File.ReadAllBytes(path);
        System.Func<int, int> u16 = o => (b[o] << 8) | b[o + 1];
        System.Func<int, int> u32 = o => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
        var set = new HashSet<int>();
        for (int i = 0, n = u16(4); i < n; i++)
        {
            int rec = 12 + 16 * i;
            if (Encoding.ASCII.GetString(b, rec, 4) != "cmap") continue;
            int cm = u32(rec + 8);
            for (int k = 0, m = u16(cm + 2); k < m; k++)
            {
                int so = cm + u32(cm + 4 + 8 * k + 4);
                if (u16(cm + 4 + 8 * k) != 3 || u16(cm + 4 + 8 * k + 2) != 10 || u16(so) != 12) continue;
                for (int g = 0, ng = u32(so + 12); g < ng; g++)
                    for (int c = u32(so + 16 + 12 * g), e = System.Math.Min(u32(so + 20 + 12 * g), 0xFFFF); c <= e; c++) set.Add(c);
            }
        }
        return set;
    }

    // 문자열 밖의 // 주석을 뺀다
    static string StripComment(string s)
    {
        bool str = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && str) { i++; continue; }
            if (c == '"') str = !str;
            else if (!str && c == '/' && i + 1 < s.Length && s[i + 1] == '/') return s.Substring(0, i);
        }
        return s;
    }

    static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
            char d = s[++i];
            switch (d)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case '0': sb.Append('\0'); break;
                default: sb.Append(d); break;
            }
        }
        return sb.ToString();
    }

    static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }
}
