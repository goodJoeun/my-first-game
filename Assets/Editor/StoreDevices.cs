using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static StoreShapes;

// 계산대 둘레의 기기와 생활 소품: 포스기(영수증 프린터·자판), 바코드 스캐너, 카드 단말기, CCTV 모니터, 고무 매트, 동전 접시, 쓰레기통, 잡지, 붙여 둔 종이.
// 모두 모서리가 둥글고, 케이블이 늘어지고, 조금씩 비뚤게 놓여 있다. 이름 앞부분(Register·Counter_·Monitor_·Hotwater_)은 조준 이름표와 굽기 규칙이 쓴다.
// 붙인 종이의 그림: Assets/Art/Textures/store_notes.png (Tools/portraits/store_notes.py)
public static class StoreDevices
{
    const string NotesPath = "Assets/Art/Textures/store_notes.png";
    static Material black, dark, key, steel, rubber, paper, glass, led;

    static void Mats()
    {
        black = SceneBuilder.Mat("Fixture_Black", new Color(0.045f, 0.048f, 0.055f), 0.6f);
        dark = SceneBuilder.Mat("Fixture_Dark", new Color(0.13f, 0.14f, 0.16f), 0.45f);
        steel = SceneBuilder.Mat("Fixture_Steel", new Color(0.62f, 0.64f, 0.66f), 0.62f);
        key = SceneBuilder.Mat("Device_Key", new Color(0.24f, 0.245f, 0.26f), 0.38f);
        rubber = SceneBuilder.Mat("Counter_Mat", new Color(0.11f, 0.13f, 0.155f), 0.18f);
        glass = SceneBuilder.Mat("Device_Glass", new Color(0.012f, 0.014f, 0.017f), 0.88f);
        led = SceneBuilder.Mat("Device_Led", new Color(0.1f, 0.6f, 0.25f), 0.5f, new Color(0.15f, 1.3f, 0.45f));
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(NotesPath);
        paper = SceneBuilder.Mat("Store_Notes", Color.white, 0.12f);
        paper.mainTexture = tex;
        if (paper.HasProperty("_BaseMap")) paper.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(paper);
    }

    static Quaternion FaceBack { get { return Quaternion.Euler(-90f, 0, 0); } }   // 윗면이 -z 를 보게

    static GameObject Put(Transform root, string name, Geo g, Material m, Vector3 at, Quaternion? rot = null) { return Make(root, name, g, m, at, rot ?? Quaternion.identity); }

    static Geo Slab1(float w, float d, float y0, float y1, float round, float bevel, System.Func<float, float, float> top = null)
    {
        var g = new Geo();
        Slab(g, w / 2, d / 2, round, bevel, y0, top ?? ((x, z) => y1), 7, 4);
        return g;
    }

    static Geo Cable(Vector3[] keys, float r, int n = 60)
    {
        var g = new Geo();
        Sweep(g, Curve(keys, n), t => new Vector2(r, r), 8, 1f, Vector3.up);
        return g;
    }

    // 종이 한 장 (store_notes.png 의 칸). 살짝 말려 있다.
    static void Note(Transform parent, string name, Vector3 at, Quaternion rot, float w, int cell)
    {
        int c = cell % 4, r = cell / 4;
        float h = w * 0.75f;
        var p = new Vector3[7, 5];
        for (int i = 0; i < 7; i++)
            for (int j = 0; j < 5; j++)
            {
                float u = i / 6f - 0.5f, v = j / 4f - 0.5f;
                float curl = Mathf.Pow(Mathf.Clamp01(-v + 0.1f) * 1.6f, 3f) * 0.012f * (0.6f + u) + 0.0006f;
                p[i, j] = new Vector3(u * w, v * h, -curl);
            }
        var g = new Geo();
        int k = 0;
        for (int i = 0; i < 7; i++)
            for (int j = 0; j < 5; j++, k++)
            {
                g.v.Add(p[i, j]);
                g.n.Add(Vector3.back);
                g.uv.Add(new Vector2((c + 0.01f + i / 6f * 0.98f) / 4f, 1f - (r + 0.01f + (1f - j / 4f) * 0.98f) / 4f));
            }
        for (int i = 0; i + 1 < 7; i++)
            for (int j = 0; j + 1 < 5; j++) { int q = i * 5 + j; g.t.AddRange(new[] { q, q + 1, q + 6, q, q + 6, q + 5 }); }
        var go = Make(parent, name, g, paper, Vector3.zero, Quaternion.identity);
        go.transform.SetPositionAndRotation(at, rot);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------ 포스기

    public static void Pos(Transform counter, Material signs)
    {
        Mats();
        float top = 0.96f;
        var root = new GameObject("Register_Group").transform;
        root.SetParent(counter, false);
        root.position = new Vector3(0.9f, top, 0.02f);
        root.rotation = Quaternion.Euler(0, -2.5f, 0);

        // 본체: 앞이 낮은 자판부, 뒤에 프린터
        Put(root, "Register", Slab1(0.34f, 0.30f, 0.004f, 0.05f, 0.018f, 0.007f, (x, z) => Mathf.Lerp(0.030f, 0.052f, Mathf.InverseLerp(-0.15f, 0.05f, z))), black, Vector3.zero);
        Put(root, "Register_Foot", Slab1(0.31f, 0.27f, 0f, 0.006f, 0.014f, 0.001f), dark, Vector3.zero);
        float tilt = -Mathf.Atan2(0.022f, 0.20f) * Mathf.Rad2Deg;
        System.Func<float, float> deck = z => Mathf.Lerp(0.030f, 0.052f, Mathf.InverseLerp(-0.15f, 0.05f, z));
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 9; c++)
            {
                float z = -0.122f + r * 0.026f, x = -0.138f + c * 0.0285f + (r % 2) * 0.002f;
                bool wide = r == 0 && c == 8;
                if (r == 0 && c == 7) continue;
                var k = Slab1(wide ? 0.052f : 0.0235f, 0.0205f, -0.003f, 0.0062f, 0.0035f, 0.0016f);
                Put(root, "Register_Key", k, c == 8 ? SceneBuilder.Mat("Device_KeyBlue", new Color(0.12f, 0.19f, 0.33f), 0.38f) : key, new Vector3(wide ? x - 0.014f : x, deck(z) + 0.0005f, z), Quaternion.Euler(tilt, 0, 0));
            }
        // 영수증 프린터와 말려 나온 종이
        Put(root, "Register_Printer", Slab1(0.130f, 0.170f, 0.002f, 0.128f, 0.016f, 0.010f), dark, new Vector3(0.245f, 0f, 0.060f), Quaternion.Euler(0, 2f, 0));
        Put(root, "Register_PrinterSlot", Slab1(0.088f, 0.006f, 0.1255f, 0.1295f, 0.002f, 0.001f), black, new Vector3(0.245f, 0f, 0.027f));
        var strip = new Vector3[14, 2];
        for (int i = 0; i < 14; i++)
        {
            float t = i / 13f, a = t * 2.5f;
            var p = new Vector3(0, 0.126f + Mathf.Sin(a) * 0.040f, 0.027f - (1f - Mathf.Cos(a)) * 0.040f);
            strip[i, 0] = p + new Vector3(0.245f - 0.037f, 0, 0); strip[i, 1] = p + new Vector3(0.245f + 0.037f, 0, t * 0.004f);
        }
        var rec = new Geo();
        for (int i = 0; i < 14; i++) for (int j = 0; j < 2; j++) { rec.v.Add(strip[i, j]); rec.n.Add((Vector3.up + Vector3.back * 0.4f).normalized); rec.uv.Add(new Vector2(Mathf.Lerp(0.255f, 0.495f, j), 1f - Mathf.Lerp(0.99f, 0.755f, i / 13f))); }
        for (int i = 0; i + 1 < 14; i++) { int q = i * 2; rec.t.AddRange(new[] { q, q + 1, q + 3, q, q + 3, q + 2, q, q + 3, q + 1, q, q + 2, q + 3 }); }
        Put(root, "Register_Receipt", rec, paper, Vector3.zero).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // 화면: 목, 관절, 둥근 테두리
        var neck = new Geo();
        Sweep(neck, Curve(new[] { new Vector3(0, 0.045f, 0.085f), new Vector3(0, 0.10f, 0.088f), new Vector3(0, 0.16f, 0.072f), new Vector3(0, 0.21f, 0.050f) }, 16), t => new Vector2(0.026f, 0.014f), 16, 2.2f, Vector3.forward);
        Put(root, "Register_Stand", neck, dark, Vector3.zero);
        var screen = new GameObject("Register_ScreenGroup").transform;
        screen.SetParent(root, false);
        screen.localPosition = new Vector3(0, 0.212f, 0.030f);
        screen.localRotation = Quaternion.Euler(-14f, 1.5f, 0);
        Put(screen, "Register_Screen", Slab1(0.362f, 0.256f, -0.016f, 0.0125f, 0.012f, 0.005f), black, Vector3.zero, FaceBack);
        Put(screen, "Register_ScreenBack", Slab1(0.20f, 0.15f, -0.020f, 0.020f, 0.02f, 0.012f), dark, new Vector3(0, -0.01f, 0.022f), Quaternion.Euler(90f, 0, 0));
        // 유리판은 테두리보다 조금 들어가 있다
        foreach (var e in new[] { new Vector4(0, 0.1195f, 0.352f, 0.011f), new Vector4(0, -0.1185f, 0.352f, 0.013f), new Vector4(-0.1715f, 0, 0.011f, 0.248f), new Vector4(0.1715f, 0, 0.011f, 0.248f) })
            Put(screen, "Register_Bezel", Slab1(e.z, e.w, 0, 0.0062f, 0.004f, 0.0022f), black, new Vector3(e.x, e.y, -0.0120f), FaceBack);
        StoreGoods.SignOn(screen, "Register_Display", screen.TransformPoint(new Vector3(0, 0, -0.0152f)), screen.right, screen.up, 0.332f, 0.226f, 1792, 2048, 0, 0.249f);
        Put(screen, "Register_PowerLed", Slab1(0.004f, 0.004f, 0, 0.0012f, 0.0018f, 0.0006f), led, new Vector3(0.158f, -0.1185f, -0.0165f), FaceBack);
        // 손님 쪽 금액 표시기
        var pole = new Geo();
        Sweep(pole, Curve(new[] { new Vector3(-0.125f, 0.045f, 0.115f), new Vector3(-0.125f, 0.12f, 0.117f), new Vector3(-0.122f, 0.20f, 0.12f) }, 8), t => new Vector2(0.009f, 0.009f), 12, 1f, Vector3.forward);
        Put(root, "Register_Pole", pole, dark, Vector3.zero);
        Put(root, "Register_Vfd", Slab1(0.17f, 0.06f, -0.018f, 0.018f, 0.010f, 0.006f), dark, new Vector3(-0.105f, 0.222f, 0.122f), Quaternion.Euler(90f, 0, 0));
        Put(root, "Register_VfdGlass", Slab1(0.142f, 0.034f, 0, 0.0016f, 0.004f, 0.0008f), glass, new Vector3(-0.105f, 0.222f, 0.140f), Quaternion.Euler(90f, 0, 0));
        // 붙임쪽지
        Note(screen, "Register_Note", screen.TransformPoint(new Vector3(-0.150f, -0.140f, -0.0185f)), screen.rotation * Quaternion.Euler(0, 0, -5f), 0.070f, 0);
        // 뒤로 늘어진 케이블
        Put(counter, "Register_Cable", Cable(new[] { new Vector3(0.93f, 1.02f, 0.14f), new Vector3(0.97f, 0.99f, 0.22f), new Vector3(1.06f, 0.9645f, 0.27f), new Vector3(1.22f, 0.9645f, 0.24f), new Vector3(1.40f, 0.9645f, 0.33f), new Vector3(1.52f, 0.955f, 0.53f), new Vector3(1.52f, 0.80f, 0.545f) }, 0.0036f), black, Vector3.zero);

        Scanner(counter, top);
        CardReader(counter, top);
        DeskBell(counter, top);

        // 고무 매트: 귀퉁이가 조금 들렸다
        Put(counter, "Counter_Mat", Slab1(0.42f, 0.24f, 0f, 0.0034f, 0.014f, 0.0014f, (x, z) => 0.0032f + 0.0055f * Mathf.Pow(Mathf.Clamp01((x * 4.2f + z * 5f) - 0.95f), 1.5f) + 0.0030f * Mathf.Pow(Mathf.Clamp01((-x * 4.2f - z * 5f) - 1.05f), 1.5f)), rubber, new Vector3(-0.06f, top + 0.0006f, 0.28f), Quaternion.Euler(0, 1.6f, 0));
        // 동전 접시
        Put(counter, "Counter_Tray", Slab1(0.150f, 0.112f, 0f, 0.013f, 0.030f, 0.003f, (x, z) => { float d = Mathf.Max(Mathf.Abs(x) / 0.075f, Mathf.Abs(z) / 0.056f); return Mathf.Lerp(0.0035f, 0.0135f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.66f, 0.90f, d))); }), SceneBuilder.Mat("Device_Tray", new Color(0.30f, 0.20f, 0.13f), 0.42f), new Vector3(0.34f, top + 0.0004f, 0.16f), Quaternion.Euler(0, -7f, 0));
        var coin = SceneBuilder.Mat("Device_Coin", new Color(0.60f, 0.56f, 0.48f), 0.6f);
        var rng = new System.Random(4);
        for (int i = 0; i < 5; i++)
        {
            var g = new Geo();
            float r = i < 2 ? 0.0120f : 0.0105f;
            Lathe(g, Prof(0, 0, r, 0, r, 0.0016f, r * 0.94f, 0.0018f, r * 0.90f, 0.0014f, 0, 0.0014f), 20);
            Put(counter, "Counter_Coin", g, coin, new Vector3(0.34f + (float)(rng.NextDouble() - 0.5) * 0.05f, top + 0.0042f + (i == 4 ? 0.0016f : 0f), 0.16f + (float)(rng.NextDouble() - 0.5) * 0.035f), Quaternion.Euler(i == 4 ? 3f : 0f, i * 70f, 0));
        }
        // 계산대 앞판과 윗면에 붙은 종이 (가장자리가 말렸다)
        Note(counter, "Counter_Note", new Vector3(0.62f, 0.9612f, -0.175f), Quaternion.Euler(90f, 7f, 0), 0.13f, 1);
        Note(counter, "Counter_Note", new Vector3(0.55f, 0.66f, 0.5065f), Quaternion.Euler(0, 180f, 1.5f), 0.22f, 2);
    }

    static void Scanner(Transform counter, float top)
    {
        var root = new GameObject("Counter_ScannerGroup").transform;
        root.SetParent(counter, false);
        root.position = new Vector3(0.54f, top, 0.10f);
        root.rotation = Quaternion.Euler(0, 24f, 0);
        // 받침: 무거운 원반과 휘어 올라온 목
        var foot = new Geo();
        Lathe(foot, Prof(0, 0, 0.050f, 0, 0.053f, 0.002f, 0.053f, 0.007f, 0.050f, 0.011f, 0.030f, 0.016f, 0.014f, 0.020f, 0.010f, 0.026f, 0, 0.027f), 36);
        Put(root, "Counter_ScannerBase", foot, dark, Vector3.zero);
        var neck = new Geo();
        Sweep(neck, Curve(new[] { new Vector3(0, 0.02f, 0), new Vector3(0, 0.06f, 0.012f), new Vector3(0, 0.105f, 0.018f) }, 14), t => new Vector2(0.0075f, 0.0075f), 14, 1f, Vector3.forward);
        Put(root, "Counter_ScannerNeck", neck, steel, Vector3.zero);
        Put(root, "Counter_ScannerCup", Slab1(0.050f, 0.036f, -0.014f, 0.012f, 0.014f, 0.005f), dark, new Vector3(0, 0.108f, 0.016f), Quaternion.Euler(-22f, 0, 0));
        // 총 모양 본체: 손잡이와 머리
        var body = new GameObject("Counter_Scanner").transform;
        body.SetParent(root, false);
        body.localPosition = new Vector3(0, 0.118f, 0.010f);
        body.localRotation = Quaternion.Euler(-24f, 0, 0);
        var grip = new Geo();
        Sweep(grip, Curve(new[] { new Vector3(0, -0.005f, 0.004f), new Vector3(0, 0.040f, 0.000f), new Vector3(0, 0.085f, -0.006f), new Vector3(0, 0.108f, -0.014f) }, 20), t => new Vector2(Mathf.Lerp(0.0165f, 0.019f, t), Mathf.Lerp(0.0135f, 0.017f, t)), 22, 1.5f, Vector3.forward);
        Put(body, "Counter_ScannerGrip", grip, black, Vector3.zero);
        var head = new Geo();
        Sweep(head, Curve(new[] { new Vector3(0, 0.104f, 0.028f), new Vector3(0, 0.112f, 0.004f), new Vector3(0, 0.112f, -0.030f), new Vector3(0, 0.107f, -0.056f) }, 22), t => new Vector2(Mathf.Lerp(0.020f, 0.033f, Mathf.SmoothStep(0, 1, t)), Mathf.Lerp(0.017f, 0.0205f, t)), 26, 2.0f, Vector3.up);
        Put(body, "Counter_ScannerHead", head, black, Vector3.zero);
        // 앞면: 고무 테두리와 붉은 창 (조금 아래를 본다)
        Put(body, "Counter_ScannerFace", Slab1(0.066f, 0.041f, -0.006f, 0.0045f, 0.014f, 0.003f), dark, new Vector3(0, 0.1068f, -0.0550f), Quaternion.Euler(-98f, 0, 0));
        Put(body, "Counter_ScannerWindow", Slab1(0.052f, 0.026f, 0, 0.0014f, 0.006f, 0.0006f), SceneBuilder.Mat("Device_RedGlass", new Color(0.16f, 0.015f, 0.012f), 0.85f, new Color(0.28f, 0.01f, 0.008f)), new Vector3(0, 0.1062f, -0.0594f), Quaternion.Euler(-98f, 0, 0));
        Put(body, "Counter_ScannerTrigger", Slab1(0.016f, 0.026f, -0.006f, 0.006f, 0.006f, 0.003f), SceneBuilder.Mat("Device_KeyBlue", new Color(0.12f, 0.19f, 0.33f), 0.38f), new Vector3(0, 0.074f, -0.0215f), Quaternion.Euler(-82f, 0, 0));
        Put(counter, "Counter_ScannerCable", Cable(new[] { new Vector3(0.545f, 1.075f, 0.115f), new Vector3(0.56f, 1.02f, 0.165f), new Vector3(0.585f, 0.972f, 0.185f), new Vector3(0.64f, 0.9635f, 0.16f), new Vector3(0.69f, 0.9635f, 0.20f), new Vector3(0.76f, 0.9635f, 0.17f), new Vector3(0.80f, 0.975f, 0.12f) }, 0.0026f, 70), black, Vector3.zero);
    }

    // 호출벨 (12-12 사용자: "호출벨이 계산대에 없다"): 순찰 중 울리는 그 벨. 계산대 손님 쪽 왼편, 매트 왼쪽.
    // 소리도 여기서 난다 (StoreWorld.DeskBellAt). 검은 받침 위 크롬 반구, 꼭대기에 누르는 꼭지.
    public static readonly Vector3 DeskBellAt = new Vector3(-0.46f, 0.96f, 0.42f);
    static void DeskBell(Transform counter, float top)
    {
        var root = new GameObject("Counter_Bell").transform;
        root.SetParent(counter, false);
        root.position = new Vector3(DeskBellAt.x, top, DeskBellAt.z);
        root.rotation = Quaternion.Euler(0, 17f, 0);
        var chrome = SceneBuilder.Mat("Device_Chrome", new Color(0.80f, 0.81f, 0.83f), 0.9f);
        var g = new Geo();
        Lathe(g, Prof(0f, 0f, 0.044f, 0f, 0.047f, 0.003f, 0.047f, 0.014f, 0.045f, 0.018f, 0.030f, 0.019f, 0f, 0.019f), 28);
        Put(root, "Counter_BellBase", g, black, Vector3.zero);
        var d = new List<float> { 0f, 0.019f, 0.043f, 0.019f };   // 아래 테두리에서 반구를 따라 꼭대기까지
        for (int i = 0; i <= 8; i++) { float a = i / 8f * Mathf.PI * 0.5f; d.Add(Mathf.Cos(a) * 0.041f); d.Add(0.019f + Mathf.Sin(a) * 0.031f); }
        g = new Geo();
        Lathe(g, Prof(d.ToArray()), 28);
        Put(root, "Counter_BellDome", g, chrome, Vector3.zero);
        g = new Geo();
        Lathe(g, Prof(0f, 0.049f, 0.0045f, 0.049f, 0.0045f, 0.058f, 0.0085f, 0.059f, 0.0095f, 0.063f, 0.0085f, 0.067f, 0.005f, 0.069f, 0f, 0.0695f), 14);
        Put(root, "Counter_BellKnob", g, chrome, Vector3.zero);
    }

    static void CardReader(Transform counter, float top)
    {
        var root = new GameObject("Counter_CardReader").transform;
        root.SetParent(counter, false);
        root.position = new Vector3(0.235f, top, 0.405f);
        root.rotation = Quaternion.Euler(0, 180f - 14f, 0);       // 손님 쪽을 본다
        System.Func<float, float> deck = z => Mathf.Lerp(0.020f, 0.048f, Mathf.InverseLerp(-0.080f, 0.080f, z));
        Put(root, "Counter_CardBody", Slab1(0.086f, 0.165f, 0.002f, 0.04f, 0.013f, 0.006f, (x, z) => deck(z)), dark, Vector3.zero);
        Put(root, "Counter_CardFoot", Slab1(0.074f, 0.150f, 0f, 0.004f, 0.010f, 0.001f), black, Vector3.zero);
        float tilt = -Mathf.Atan2(0.028f, 0.16f) * Mathf.Rad2Deg;
        Put(root, "Counter_CardGlass", Slab1(0.068f, 0.056f, 0, 0.0014f, 0.005f, 0.0007f), glass, new Vector3(0, deck(0.044f) + 0.0004f, 0.044f), Quaternion.Euler(tilt, 0, 0));
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                float z = 0.002f - r * 0.0175f;
                var m = r == 3 && c == 0 ? SceneBuilder.Mat("Phone_Red", new Color(0.50f, 0.09f, 0.07f), 0.4f) : r == 3 && c == 2 ? SceneBuilder.Mat("Device_KeyGreen", new Color(0.10f, 0.38f, 0.16f), 0.4f) : key;
                Put(root, "Counter_CardKey", Slab1(0.0175f, 0.0118f, -0.002f, 0.0040f, 0.0036f, 0.0015f), m, new Vector3(-0.0215f + c * 0.0215f, deck(z) + 0.0004f, z), Quaternion.Euler(tilt, 0, 0));
            }
        Put(root, "Counter_CardSlot", Slab1(0.060f, 0.004f, 0, 0.0022f, 0.0015f, 0.0006f), black, new Vector3(0, 0.0125f, -0.0815f), Quaternion.Euler(-90f, 0, 0));
        Put(root, "Counter_CardStripe", Slab1(0.006f, 0.12f, 0, 0.004f, 0.002f, 0.001f), black, new Vector3(0.040f, deck(0f) - 0.001f, 0f), Quaternion.Euler(tilt, 0, 0));
        Put(counter, "Counter_CardCable", Cable(new[] { new Vector3(0.205f, 0.972f, 0.325f), new Vector3(0.215f, 0.9632f, 0.285f), new Vector3(0.275f, 0.9632f, 0.255f), new Vector3(0.36f, 0.9632f, 0.285f), new Vector3(0.44f, 0.9632f, 0.24f), new Vector3(0.58f, 0.9632f, 0.245f), new Vector3(0.72f, 0.9632f, 0.235f), new Vector3(0.80f, 0.972f, 0.17f) }, 0.0022f, 80), black, Vector3.zero);
    }

    // ------------------------------------------------------------ CCTV 모니터 (화면 판은 SceneBuilder 가 붙인다)
    // 12-10 (사용자: "CCTV 를 좀 더 잘 보이게"): 계산대 왼쪽 끝에 세워 두던 것을 천장에 매달았다가,
    // 같은 날 (사용자: "CCTV 를 전화기 자리로 옮겨줘") 계산대 위 전화기 자리에 받침 기둥으로 세운다. 전화기는 받침 앞 왼쪽(점원 쪽)으로.
    // 계산대에 바로 세우면 계산대 시점(1280×720)의 y 400~610 이라 손님과 말하는 내내 대화창(y 445~)에 가리고, 천장은 포스기 창(y ~285 까지)에 가렸다.
    // 그래서 기둥으로 올려 화면이 그 둘 사이 왼쪽 빈 띠(x 220~420, y 290~440)에 오게 하고, 그 띠에 맞게 17인치쯤으로 줄인다.
    // 12-11 (사용자: "CCTV 화면을 좀 더 크게, 완벽히 내 방향을 바라보도록, 좀 더 안쪽으로"):
    //  - 계산대 안쪽(점원 쪽, z 0.24 → -0.03)으로 27cm 당기고 몸통을 37×28cm 로 키운다. 화면 위 크기는 1.46배 (x 163~425, y 258~455):
    //    위 포스기 창의 빈 아래 여백에 조금 걸치고 대화창 위에서 끝난다.
    //  - 화면(-z)은 눈을 보지 않고 계산대 시점의 시선과 나란히 선다 (CounterCamera.HomeLook). 눈을 보게 세우면 화면 왼쪽 끝이라
    //    원근 때문에 오른쪽이 짧은 사다리꼴(돌아앉은 것처럼)로 보였다. 나란하면 반듯한 직사각형으로 보인다.
    //    C(CCTV 보기)는 고개를 돌리지 않고 시야를 모니터 쪽으로 옮겨 당겨 보므로(CounterCamera.ApplyZoom) 그때도 반듯하다.
    //  - 받침 발은 계산대 가운데(z 0.07)에 서서 손님 물건·소지품·입고 상자 자리(z 0.27~)와 겹치지 않는다. 선은 점원 쪽 모서리로 떨어진다.
    public static readonly Vector3 MonitorAt = new Vector3(-0.495f, 1.528f, -0.03f);
    const float MonitorScale = 0.74f;   // 몸통 37×28cm
    static Quaternion MonitorFacing { get { return Quaternion.LookRotation(CounterCamera.HomeLook - CounterCamera.Home); } }   // 계산대 시점의 시선

    public static Transform Monitor(Transform counter)
    {
        Mats();
        var body = SceneBuilder.Mat("Monitor_Body", new Color(0.06f, 0.06f, 0.066f), 0.42f);
        var root = new GameObject("Monitor_Group").transform;
        root.SetParent(counter, false);
        root.position = MonitorAt;
        root.rotation = MonitorFacing;   // 화면(-z)이 계산대 시점의 시선과 마주 본다 (화면에서 반듯하게)
        root.localScale = Vector3.one * MonitorScale;
        Put(root, "Monitor_Body", Slab1(0.500f, 0.380f, -0.030f, 0.044f, 0.016f, 0.007f), body, Vector3.zero, FaceBack);
        Put(root, "Monitor_Back", Slab1(0.34f, 0.26f, -0.03f, 0.052f, 0.04f, 0.028f), body, new Vector3(0, 0.005f, 0.03f), Quaternion.Euler(90f, 0, 0));
        foreach (var e in new[] { new Vector4(0, 0.172f, 0.486f, 0.026f), new Vector4(0, -0.176f, 0.486f, 0.018f), new Vector4(-0.233f, 0, 0.022f, 0.366f), new Vector4(0.233f, 0, 0.022f, 0.366f) })
            Put(root, "Monitor_Bezel", Slab1(e.z, e.w, 0, 0.0155f, 0.006f, 0.004f), body, new Vector3(e.x, e.y, -0.0435f), FaceBack);
        Put(root, "Monitor_Led", Slab1(0.005f, 0.005f, 0, 0.0014f, 0.002f, 0.0006f), led, new Vector3(0.215f, -0.176f, -0.0585f), FaceBack);
        for (int i = 0; i < 4; i++) Put(root, "Monitor_Button", Slab1(0.012f, 0.005f, 0, 0.0018f, 0.002f, 0.0008f), dark, new Vector3(0.125f + i * 0.020f, -0.176f, -0.0585f), FaceBack);
        Note(root, "Monitor_Note", root.TransformPoint(new Vector3(-0.185f, 0.168f, -0.0600f)), root.rotation * Quaternion.Euler(0, 0, 4f), 0.10f, 3);
        // 받침: 뒤판의 걸쇠 → 짧은 팔 → 계산대에 선 기둥 → 둥근 무거운 발 (발 밑면이 계산대 윗면 0.96)
        const float top = 0.96f;
        var flat = root.forward; flat.y = 0f; flat.Normalize();
        var side = Vector3.Cross(Vector3.up, flat);
        Put(root, "Monitor_Bracket", Slab1(0.12f, 0.10f, -0.02f, 0.03f, 0.01f, 0.004f), dark, new Vector3(0f, 0f, 0.062f), Quaternion.Euler(90f, 0, 0));
        var mount = root.TransformPoint(new Vector3(0f, 0f, 0.088f));
        var pole = mount + flat * 0.035f; pole.y = top;
        // 12-19 (점검: "가늘게 휜 철사 한 줄이라 모니터가 떠 있는 듯"): 지름 3cm 둥근 기둥과 늘어진 선 대신
        // 모니터 스탠드답게 넓적한 목(8×2.6cm)과 네모난 무거운 받침으로. 선은 목 뒤 홈을 따라 곧게 내려온다.
        // 받침은 예전 둥근 발 자리(기둥에서 반지름 9cm) 안: 입고 상자·낯선 물건 자리를 그대로 지킨다.
        var stand = new GameObject("Monitor_Stand").transform;
        stand.SetParent(counter, false);
        stand.position = pole;
        stand.rotation = Quaternion.LookRotation(flat);   // +z 가 손님 쪽(모니터 뒤)
        float neckTop = mount.y - top + 0.060f;
        Put(stand, "Monitor_Foot", Slab1(0.180f, 0.176f, 0f, 0.013f, 0.034f, 0.005f), body, new Vector3(0, 0, -0.004f));
        Put(stand, "Monitor_FootBoss", Slab1(0.104f, 0.052f, 0.012f, 0.030f, 0.014f, 0.006f), body, Vector3.zero);
        Put(stand, "Monitor_Pole", Slab1(0.080f, 0.026f, 0.026f, neckTop, 0.009f, 0.004f), body, Vector3.zero);
        Put(stand, "Monitor_PoleGroove", Slab1(0.022f, 0.004f, 0.045f, neckTop - 0.10f, 0.0015f, 0.001f), black, new Vector3(0, 0, 0.0125f));
        // 높이 조절 슬라이더와 머리(틸트 경첩): 뒤판 걸쇠까지 잇는다
        Put(stand, "Monitor_Collar", Slab1(0.092f, 0.036f, mount.y - top - 0.075f, mount.y - top + 0.045f, 0.010f, 0.004f), dark, new Vector3(0, 0, -0.002f));
        Put(stand, "Monitor_Arm", Slab1(0.058f, 0.040f, mount.y - top - 0.030f, mount.y - top + 0.030f, 0.008f, 0.004f), dark, new Vector3(0, 0, -0.026f));
        var knob = new Geo();
        Lathe(knob, Prof(0, 0, 0.011f, 0, 0.012f, 0.003f, 0.012f, 0.008f, 0.009f, 0.011f, 0, 0.011f), 14);
        foreach (float sx in new[] { -1f, 1f })
            Put(stand, "Monitor_Knob", knob, black, new Vector3(sx * 0.046f, mount.y - top, -0.002f), Quaternion.Euler(0, 0, -sx * 90f));
        // 선: 뒤판에서 목 뒤 홈으로 들어가 곧게 내려와, 받침 뒤를 돌아 점원 쪽 모서리 너머로 떨어진다 (손님 쪽 계산대 위는 비워 둔다)
        var back = pole + flat * 0.017f;
        const float clerkEdge = -0.245f;   // 계산대 윗판 점원 쪽 끝 (Counter_Top z 0.15 ± 0.39)
        Put(counter, "Monitor_Cable", Cable(new[] { root.TransformPoint(new Vector3(-0.06f, -0.04f, 0.075f)), new Vector3(back.x, mount.y - 0.085f, back.z) + flat * 0.022f, new Vector3(back.x, mount.y - 0.14f, back.z), new Vector3(back.x, top + 0.07f, back.z), new Vector3(back.x, top + 0.020f, back.z) + flat * 0.012f, pole + flat * 0.094f - side * 0.02f + Vector3.up * 0.0045f, pole + flat * 0.07f - side * 0.115f + Vector3.up * 0.0045f, new Vector3(pole.x - 0.118f, top + 0.0045f, clerkEdge + 0.05f), new Vector3(pole.x - 0.118f, 0.955f, clerkEdge - 0.005f), new Vector3(pole.x - 0.118f, 0.78f, clerkEdge - 0.006f) }, 0.0040f), black, Vector3.zero);
        foreach (float cy in new[] { 0.12f, 0.27f })
            Put(stand, "Monitor_CableClip", Slab1(0.030f, 0.012f, cy, cy + 0.012f, 0.003f, 0.0015f), dark, new Vector3(0, 0, 0.016f));
        return root;
    }

    // ------------------------------------------------------------ 매장 소품

    // 쓰레기통: 둥근 몸통과 여닫이 뚜껑 (조금 비뚤게 놓였다)
    public static void Bin(Transform parent, Vector3 at, float yaw, Material m, int cell)
    {
        Mats();
        var root = new GameObject("Hotwater_BinGroup").transform;
        root.SetParent(parent, false);
        root.position = at;
        root.rotation = Quaternion.Euler(0, yaw, 0);
        Put(root, "Hotwater_Bin", Slab1(0.335f, 0.335f, 0f, 0.60f, 0.045f, 0.010f), m, Vector3.zero);
        Put(root, "Hotwater_BinRim", Slab1(0.350f, 0.350f, 0.585f, 0.625f, 0.050f, 0.009f), dark, Vector3.zero);
        Put(root, "Hotwater_BinLid", Slab1(0.330f, 0.330f, 0.60f, 0.72f, 0.050f, 0.030f, (x, z) => 0.715f - 0.40f * (x * x + z * z) - 0.10f * Mathf.Max(0, z)), dark, Vector3.zero);
        Put(root, "Hotwater_BinHole", Slab1(0.205f, 0.115f, -0.010f, 0.0040f, 0.030f, 0.002f), black, new Vector3(0, 0.698f, 0.060f), Quaternion.Euler(13f, 0, 0));
        Note(root, "Hotwater_BinNote", root.TransformPoint(new Vector3(0.01f, 0.42f, 0.1685f)), root.rotation * Quaternion.Euler(0, 180f, -2f), 0.16f, cell);
    }

    // 벽·유리·기기에 붙은 종이들
    public static void Notes(Transform store)
    {
        Mats();
        var root = new GameObject("Notes").transform;
        root.SetParent(store, false);
        var hw = StoreLayout.HotwaterStation;
        Note(root, "Hotwater_Note", new Vector3(hw.x - 0.30f, 1.62f, hw.z - 0.183f), Quaternion.Euler(0, 180f, 2f), 0.17f, 7);
        float ff = StoreLayout.FridgeFrontX, z0 = StoreLayout.FridgeCenter.z - StoreLayout.FridgeLength / 2f + 0.1f;
        for (int k = 0; k < 6; k++)
        {
            var leaf = store.Find("Fridge/Fridge_Door_" + k);
            if (leaf == null) continue;
            Note(leaf, "Fridge_Front_Note", new Vector3(ff - 0.0245f, 1.39f + (k % 3) * 0.008f, z0 + 1.1f * k + 1.1f - 0.030f), Quaternion.Euler(0, 90f, (k * 37 % 5) - 2f), 0.040f, 8);
            if (k % 2 == 0) Note(leaf, "Fridge_Front_Note", new Vector3(ff - 0.0060f, 0.46f, z0 + 1.1f * k + 0.35f), Quaternion.Euler(0, 90f, k - 2.5f), 0.20f, 9 + k / 2);
        }
        // 뒷벽(담배장 옆)의 근무표와 안내문
        Note(root, "Wall_Note", new Vector3(1.95f, 1.62f, StoreLayout.BackZ + 0.004f), Quaternion.Euler(0, 180f, -1.5f), 0.30f, 12);
        Note(root, "Wall_Note", new Vector3(2.32f, 1.55f, StoreLayout.BackZ + 0.004f), Quaternion.Euler(0, 180f, 2.2f), 0.24f, 13);
        Note(root, "Wall_Note", new Vector3(-2.0f, 1.58f, StoreLayout.BackZ + 0.004f), Quaternion.Euler(0, 180f, 1f), 0.26f, 14);
    }
}
