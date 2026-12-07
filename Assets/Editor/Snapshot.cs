using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 계산대 시점을 PNG 로 저장해 장면을 확인한다. (그래픽 장치가 필요하므로 -nographics 없이 실행)
// 왼쪽 손님은 그림자 있음(사람), 오른쪽 손님은 그림자 없음(닮은 것).
public static class Snapshot
{
    [MenuItem("Tools/Snapshot Counter View")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 20f;
        // 화면 질감 시안 (PLAN_STEAM 4-1): -look a|b|c
        var args = System.Environment.GetCommandLineArgs();
        int li = System.Array.IndexOf(args, "-look");
        char look = li >= 0 && li + 1 < args.Length ? char.ToLowerInvariant(args[li + 1][0]) : NightLook.Default;
        NightLook.Apply(look);

        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Customer.mat");
        var left = Dummy(StoreLayout.CounterSpot, mat, true);
        Dummy(StoreLayout.CounterSpot + new Vector3(1.0f, 0, 0), mat, false);

        var cam = Camera.main;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        // URP 후처리(색 보정)는 첫 프레임에 준비되지 않아 색이 틀어진다. 몇 번 그린 뒤 찍는다.
        var shot = Grab(cam, rt);
        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", look == NightLook.Default ? "snapshot.png" : "snapshot_" + look + ".png"));
        File.WriteAllBytes(outPath, shot.EncodeToPNG());
        Debug.Log("SNAPSHOT " + outPath);

        // 그림자 대비 (단서가 화면 질감에 가려지지 않는지): 왼쪽 손님의 그림자를 끈 화면, 손님을 숨긴 화면과 견준다.
        // 그림자 자리 = 손님이 없는 바닥(숨긴 화면과 같은 곳)인데 그림자를 켜면 어두워지는 곳. 대비 = 1 − 그림자 밝기 / 그림자 없는 밝기.
        foreach (var r in left.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        var noShadow = Grab(cam, rt);
        foreach (var r in left.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; }
        var hiddenWithShadow = Grab(cam, rt);   // 몸은 안 보이고 그림자만 (몸이 가린 곳이 아닌 바닥만 고르려고)
        foreach (var r in left.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var hidden = Grab(cam, rt);
        cam.targetTexture = null;
        var a = shot.GetPixels(); var b = noShadow.GetPixels(); var h = hidden.GetPixels(); var hs = hiddenWithShadow.GetPixels();
        double sa = 0, sb = 0; int n = 0;
        for (int i = 0; i < a.Length; i++)
        {
            float la = Lum(hs[i]), lb = Lum(h[i]);
            if (Mathf.Abs(Lum(b[i]) - lb) > 0.01f) continue;   // 손님 몸이 있는 자리
            if (lb - la < 0.02f) continue;                      // 그림자가 안 지는 자리
            sa += la; sb += lb; n++;
        }
        float contrast = n > 0 && sb > 0 ? 1f - (float)(sa / sb) : 0f;
        Debug.Log("SNAPSHOT shadow look=" + look + " contrast=" + contrast.ToString("0.000") + " px=" + n + " lit=" + (n > 0 ? (sb / n).ToString("0.000") : "-"));
        // 씬은 저장하지 않는다 (더미 손님은 버려짐)
    }

    static float Lum(Color c) { return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }

    static Texture2D Grab(Camera cam, RenderTexture rt)
    {
        for (int i = 0; i < 4; i++) cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        return tex;
    }

    static GameObject Dummy(Vector3 pos, Material mat, bool shadow)
    {
        var root = new GameObject("Dummy");
        root.transform.position = pos;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0, 0.82f, 0);
        body.transform.localScale = new Vector3(0.5f, 0.62f, 0.32f);
        var legs = GameObject.CreatePrimitive(PrimitiveType.Cube);
        legs.transform.SetParent(root.transform, false);
        legs.transform.localPosition = new Vector3(0, 0.4f, 0);
        legs.transform.localScale = new Vector3(0.36f, 0.8f, 0.24f);
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0, 1.6f, 0);
        head.transform.localScale = new Vector3(0.26f, 0.3f, 0.26f);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        return root;
    }
}
