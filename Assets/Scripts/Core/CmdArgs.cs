// 실행 인자 (-seed 3, -lang en, -look b, -botmode …). 12-11 여러 곳에서 따로 읽던 것을 모았다. 에디터 도구도 쓴다.
public static class CmdArgs
{
    static readonly string[] all = System.Environment.GetCommandLineArgs();

    public static bool Has(string name) { return System.Array.IndexOf(all, name) >= 0; }

    // name 바로 뒤의 값 (없으면 null)
    public static string Value(string name)
    {
        int i = System.Array.IndexOf(all, name);
        return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
    }

    public static int Int(string name, int fallback)
    {
        int v;
        return int.TryParse(Value(name), out v) ? v : fallback;
    }
}
