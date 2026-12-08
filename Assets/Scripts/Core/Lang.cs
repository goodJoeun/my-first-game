using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

// 글 번역 (PLAN_STEAM 6-1, 12-07). 한국어 원문이 열쇠다.
//  - 코드의 글: Lang.T("정신을 차리니 계산대 안이다."), 끼워 넣는 글: Lang.F("{0}님", 이름) (string.Format 과 같다).
//  - JSON 의 글: DataRepository 가 불러온 뒤 Lang.Data 가 한글이 든 칸을 모두 표에 거친다.
//  - 표: Resources/Lang/<언어>.json = {"items":[{"ko":"원문","en":"번역"}, …]}. 표에 없으면 원문(한국어)이 그대로 나온다.
//  - 같은 원문이 다른 뜻이면 T("문맥|원문"). 표의 ko 도 "문맥|원문"이고, 한국어로는 '|' 뒤만 나온다.
//  - 그림: Lang.Res("Story/glass_writing") 는 영어일 때 "Story/glass_writing_en" 이 있으면 그것을 준다.
// 언어 고르기: 명령줄 -lang ko|en|pseudo > PlayerPrefs "lang" > 시스템 언어(한국어면 ko, 아니면 en).
// pseudo(가짜 영어): 번역 대신 한글 한 자를 영문자 2~3자로 늘린 글. 영어로 바꾸면 칸이 넘치는지 미리 보는 시험용이다.
// 언어를 바꾸면 다시 시작해야 모두 바뀐다 (정적 필드에 이미 만든 글, 불러온 JSON).
public static class Lang
{
    public const string PrefKey = "lang";
    public static readonly string[] Codes = { "ko", "en" };
    public static readonly string[] Names = { "한국어", "English" };   // 고르는 화면에는 언어마다 그 언어로 쓴 이름이 나온다

    static string current;
    static Dictionary<string, string> table;
    static readonly HashSet<string> missing = new HashSet<string>();

    public static string Current { get { if (current == null) Init(false); return current; } }
    public static bool Korean { get { return Current == "ko"; } }
    public static bool Pseudo { get { return Current == "pseudo"; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() { Init(true); }

    // full=false: Boot 보다 먼저 글이 필요할 때 (MonoBehaviour 를 만드는 중의 정적 초기값 등). 그때는 Unity API 를 부를 수 없어
    // 명령줄만 보고 표도 읽지 않는다 (한국어·가짜 영어만). 그래서 정적 필드에는 Lang.T 대신 Lang.K 로 원문을 두고 쓸 때 번역한다.
    static void Init(bool full)
    {
        string c = Arg();
        if (!full) { current = c == "pseudo" ? "pseudo" : "ko"; return; }
        if (c == null) { c = PlayerPrefs.GetString(PrefKey, ""); if (c == "") c = null; }
        if (c == null) c = Application.systemLanguage == SystemLanguage.Korean ? "ko" : "en";
        Set(c);
    }

    // 번역할 글이라는 표시만 (값은 원문 그대로). 정적 필드처럼 언어가 정해지기 전에 만드는 글에 쓰고, 쓰는 곳에서 Lang.T 를 거친다.
    public static string K(string ko) { return ko; }

    static string Arg()
    {
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, "-lang");
        return i >= 0 && i + 1 < a.Length ? a[i + 1].ToLowerInvariant() : null;
    }

    // 지금 실행에서 바로 쓰는 언어를 바꾼다 (설정 화면은 Save 도 부른다)
    public static void Set(string code)
    {
        current = code == "en" || code == "pseudo" ? code : "ko";
        table = null; missing.Clear(); back.Clear();
        if (current == "en")
        {
            table = new Dictionary<string, string>();
            var t = Resources.Load<TextAsset>("Lang/" + current);
            if (t != null)
            {
                var list = JsonUtility.FromJson<LangTable>(t.text);
                if (list != null && list.items != null)
                    foreach (var it in list.items)
                        if (!string.IsNullOrEmpty(it.ko) && !string.IsNullOrEmpty(it.en)) table[it.ko] = it.en;
            }
        }
    }

    public static void Save(string code) { PlayerPrefs.SetString(PrefKey, code); PlayerPrefs.Save(); }

    // 언어 이름 (그 언어로)
    public static string NameOf(string code) { int i = System.Array.IndexOf(Codes, code); return i >= 0 ? Names[i] : code; }

    public static string T(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;
        if (current == null) Init(false);
        string ko = Strip(key), en;
        if (current == "ko") return ko;
        if (ko.Length == key.Length && !HasHangul(key)) return key;   // 한글도 문맥도 없으면 표를 보지 않는다 ("name|{0}{1}" 은 본다)
        if (current == "pseudo") en = HasHangul(ko) ? PseudoOf(ko) : ko;
        else if (table == null || !table.TryGetValue(key, out en)) { missing.Add(key); return ko; }
        back[en] = ko;
        return en;
    }

    // 번역된 글의 한국어 원문 (번역된 데이터를 한국어 낱말로 가려 보는 곳: 결제 방법의 '오만', 이름표의 '사람' 등). 모르면 그대로.
    static readonly Dictionary<string, string> back = new Dictionary<string, string>();
    public static string Ko(string shown)
    {
        string ko;
        if (shown == null || Korean) return shown;
        return back.TryGetValue(shown, out ko) ? ko : shown;
    }

    public static string F(string format, params object[] args) { return string.Format(T(format), args); }

    // 그림: 영어면 <path>_en 이 있을 때 그것
    public static string Res(string path)
    {
        if (Korean || path == null) return path;
        string en = path + "_en";
        return Resources.Load(en) != null ? en : path;
    }

    // 번역이 없어 원문이 나간 글 (LangCheck·봇이 본다)
    public static IEnumerable<string> Missing { get { return missing; } }

    static string Strip(string key)
    {
        int bar = key.IndexOf('|');
        return bar > 0 && bar < 24 && !HasHangul(key.Substring(0, bar)) ? key.Substring(bar + 1) : key;
    }

    public static bool HasHangul(string s)
    {
        if (s == null) return false;
        foreach (char c in s) if (c >= '가' && c <= '힣') return true;
        return false;
    }

    // 가짜 영어: 한글 한 자 → 영문자 2~3자 (평균 2.6자, 맑은 고딕에서 한글 폭의 1.4배쯤). 앞뒤에 [ ] 를 붙여 잘리면 보이게 한다.
    static readonly string Cons = "bcdfghklmnprstvwz", Vow = "aeiou";
    public static string PseudoOf(string s)
    {
        var sb = new StringBuilder(s.Length * 3 + 2);
        sb.Append('[');
        foreach (char c in s)
        {
            if (c < '가' || c > '힣') { sb.Append(c); continue; }
            int k = c - 0xAC00;
            sb.Append(Cons[k % Cons.Length]).Append(Vow[(k / 7) % Vow.Length]);
            if (k % 5 < 3) sb.Append(Cons[(k / 3) % Cons.Length]);
        }
        sb.Append(']');
        return sb.ToString();
    }

    // 불러온 데이터의 한글 칸을 모두 표에 거친다 (DataRepository.Load 뒤). 한국어면 아무것도 하지 않는다.
    public static void Data(object o) { if (!Korean) Walk(o, 0); }

    // LangCheck 가 쓴다: 데이터의 한글 칸을 모두 모은다
    public static void Collect(object o, string where, System.Action<string, string> add) { CollectWalk(o, where, add, 0); }

    static object Walk(object o, int depth)
    {
        if (o == null || depth > 12) return o;
        var s = o as string;
        if (s != null) return HasHangul(s) ? T(s) : s;
        var type = o.GetType();
        if (type.IsPrimitive || type.IsEnum || o is Object) return o;
        var arr = o as string[];
        if (arr != null) { for (int i = 0; i < arr.Length; i++) arr[i] = (string)Walk(arr[i], depth + 1); return o; }
        var ls = o as List<string>;
        if (ls != null) { for (int i = 0; i < ls.Count; i++) ls[i] = (string)Walk(ls[i], depth + 1); return o; }
        var en = o as IEnumerable;
        if (en != null) { foreach (var x in en) Walk(x, depth + 1); return o; }
        foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.IsInitOnly || f.IsLiteral) continue;
            var v = f.GetValue(o);
            if (v == null) continue;
            if (v is string) { var t = (string)v; if (HasHangul(t)) f.SetValue(o, T(t)); }
            else if (!f.FieldType.IsValueType) Walk(v, depth + 1);
        }
        return o;
    }

    static void CollectWalk(object o, string where, System.Action<string, string> add, int depth)
    {
        if (o == null || depth > 12) return;
        var s = o as string;
        if (s != null) { if (HasHangul(s)) add(s, where); return; }
        var type = o.GetType();
        if (type.IsPrimitive || type.IsEnum || o is Object) return;
        var en = o as IEnumerable;
        if (en != null) { int i = 0; foreach (var x in en) CollectWalk(x, where + "[" + (i++) + "]", add, depth + 1); return; }
        foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            if (!f.IsLiteral) CollectWalk(f.GetValue(o), where + "." + f.Name, add, depth + 1);
    }

    [System.Serializable] public class LangTable { public List<LangItem> items = new List<LangItem>(); }
    [System.Serializable] public class LangItem { public string ko; public string en; }
}
