using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 출시 빌드 (PLAN_STEAM 6-6, 12-08). 봇 빌드(playproj 의 PlayBuild)와 달리 Development 가 아니다: 제목 화면의 '개발 중 빌드'가 없다.
//   정식판: Unity.exe -batchmode -projectPath D:/game -executeMethod BuildGame.Release -quit -logFile build.log
//   데모:   ... -executeMethod BuildGame.Demo   (DEMO 기호, 7단계: 3일차까지)
//   선택:   -version 1.0.1 (PlayerSettings.bundleVersion 을 바꾼다), -out D:/somewhere (기본 Build/Release·Build/Demo)
// 결과: 빌드 폴더, 크기, 오류를 로그의 BUILDGAME 줄에 적는다. companyName 이 DefaultCompany 면 경고한다(저장 위치가 그 이름을 쓴다).
// 데모는 제품 이름 뒤에 ' Demo' 를 붙여 빌드한다: 저장 폴더·설정이 정식판과 따로다 (결정 7, 데모 저장은 이어 하지 않는다). 끝나면 되돌린다.
// 빌드 폴더의 Licenses/ 에 글꼴(SIL OFL)·Steamworks.NET(MIT) 라이선스를 넣는다 (함께 나눠 줄 때 같이 있어야 한다).
// 메뉴: Tools > Build > Release / Demo
public static class BuildGame
{
    const string Exe = "ConvenienceStore3AM.exe";
    const string DemoSymbol = "DEMO";

    [MenuItem("Tools/Build/Release")] public static void Release() { Run(false); }
    [MenuItem("Tools/Build/Demo")] public static void Demo() { Run(true); }

    static void Run(bool demo)
    {
        string version = Arg("-version");
        if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
        if (PlayerSettings.companyName == "DefaultCompany")
            Debug.LogWarning("BUILDGAME 경고: companyName 이 DefaultCompany 다. 저장 폴더가 그 이름 아래에 생긴다 (출시 전에 정한다).");

        string outDir = Arg("-out") ?? Path.Combine("Build", demo ? "Demo" : "Release");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        var target = NamedBuildTarget.Standalone;
        string before = PlayerSettings.GetScriptingDefineSymbols(target);
        var symbols = before.Split(';').Where(s => s.Length > 0 && s != DemoSymbol).ToList();
        if (demo) symbols.Add(DemoSymbol);
        PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
        string product = PlayerSettings.productName;
        if (demo) PlayerSettings.productName = product + " Demo";
        BuildReport r;
        try
        {
            r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = Path.Combine(outDir, Exe),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
        }
        finally { PlayerSettings.SetScriptingDefineSymbols(target, before); PlayerSettings.productName = product; }

        if (r.summary.result == BuildResult.Succeeded) CopyLicenses(outDir);
        foreach (var st in r.steps)
            foreach (var m in st.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Assert) Debug.Log("BUILDGAME-ERR [" + st.name + "] " + m.content.Split('\n')[0]);
        long bytes = Directory.GetFiles(outDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        Debug.Log("BUILDGAME " + (demo ? "demo" : "release") + " v" + PlayerSettings.bundleVersion + " " + r.summary.result + " errors=" + r.summary.totalErrors +
                  " size=" + (bytes / (1024f * 1024f)).ToString("F1") + "MB → " + Path.GetFullPath(outDir));
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static readonly string[] Licenses =
    {
        "Assets/Resources/Fonts/OFL-NotoSansKR.txt",
        "Assets/Resources/Fonts/OFL-NotoSerifKR.txt",
        "Assets/com.rlabrecque.steamworks.net/LICENSE.md",
    };

    static void CopyLicenses(string outDir)
    {
        string dir = Path.Combine(outDir, "Licenses");
        Directory.CreateDirectory(dir);
        foreach (var f in Licenses)
        {
            if (!File.Exists(f)) { Debug.LogWarning("BUILDGAME 경고: 라이선스 파일이 없다 " + f); continue; }
            string name = Path.GetFileName(f) == "LICENSE.md" ? "Steamworks.NET-LICENSE.md" : Path.GetFileName(f);
            File.Copy(f, Path.Combine(dir, name), true);
        }
    }

    static string Arg(string name)
    {
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }
}
