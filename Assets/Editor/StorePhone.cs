using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static StoreShapes;

// 계산대 전화기 (유선 탁상 전화기). 실물 크기: 본체 18.5 × 20 cm, 수화기 길이 20.5 cm.
// 앞이 낮고 뒤가 높은 쐐기 본체, 왼쪽에 수화기 받침(오목), 오른쪽에 액정·기능 단추·숫자 단추, 꼬인 줄.
// 모든 모서리를 둥글려서 빛이 걸리게 하고, 글자는 Assets/Art/Textures/phone_labels.png (Tools/portraits/phone_art.py).
// 좌표: 원점이 바닥 가운데, -z 가 쓰는 사람(점원) 쪽, +x 가 쓰는 사람의 오른쪽.
public static class StorePhone
{
    const string MeshPath = "Assets/Art/Meshes/StorePhone.asset", LabelPath = "Assets/Art/Textures/phone_labels.png";
    static Object container;
    const float W = 0.185f, D = 0.200f, FrontH = 0.030f, BackH = 0.074f;

    // ------------------------------------------------------------ 전화기

    static float Deck(float z) { return Mathf.Lerp(FrontH, BackH, Mathf.InverseLerp(-D / 2, D / 2, z)); }
    static float Tilt { get { return -Mathf.Atan2(BackH - FrontH, D) * Mathf.Rad2Deg; } }

    static GameObject Make(Transform parent, string name, Geo g, Material m)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh(name, MeshPath, ref container);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    static void OnDeck(GameObject go, float x, float z, float lift)
    {
        go.transform.localPosition = new Vector3(x, Deck(z) + lift, z);
        go.transform.localRotation = Quaternion.Euler(Tilt, 0, 0);
    }

    public static Transform Build(Transform counter, Vector3 at, float yaw)
    {
        container = null;
        var labels = AssetDatabase.LoadAssetAtPath<Texture2D>(LabelPath);
        var body = SceneBuilder.Mat("Phone", new Color(0.105f, 0.11f, 0.12f), 0.46f);
        var key = SceneBuilder.Mat("Phone_Key", new Color(0.30f, 0.31f, 0.33f), 0.40f);
        var soft = SceneBuilder.Mat("Phone_Soft", new Color(0.055f, 0.057f, 0.062f), 0.30f);
        var lampM = SceneBuilder.Mat("Phone_Lamp", new Color(0.28f, 0.05f, 0.04f), 0.7f, new Color(0.02f, 0.003f, 0.002f));
        var print = LabelMat("Phone_Label", labels, 0.25f, false);
        var lcdM = LabelMat("Phone_Lcd", labels, 0.75f, true);

        var root = new GameObject("Phone").transform;
        root.SetParent(counter, false);
        root.position = at;
        root.rotation = Quaternion.Euler(0, yaw, 0);

        // 본체: 쐐기. 왼쪽은 수화기가 들어앉는 오목한 홈
        float cradleX = -0.052f;
        var g = new Geo();
        Slab(g, W / 2, D / 2, 0.016f, 0.0065f, 0.004f, (x, z) =>
        {
            float dip = Mathf.Exp(-Mathf.Pow((x - cradleX) / 0.023f, 4f)) * 0.0055f;
            float crown = 0.0014f * (1f - Mathf.Pow(Mathf.Abs(x) / (W / 2), 2f));
            return Deck(z) + crown - dip;
        }, 7, 5);
        Make(root, "Phone_Body", g, body);
        // 고무발과 밑판 (본체가 바닥에서 조금 떠 있다)
        var feet = new Geo();
        Slab(feet, W / 2 - 0.010f, D / 2 - 0.010f, 0.012f, 0.001f, 0f, (x, z) => 0.005f);
        Make(root, "Phone_Foot", feet, soft);

        // 수화기 받침: 귀·입 쪽 두 군데 오목한 턱
        foreach (float z in new[] { -0.066f, 0.068f })
        {
            var cup = new Geo();
            Slab(cup, 0.0285f, 0.0235f, 0.020f, 0.003f, -0.010f, (x, y) => 0.0035f - 0.003f * Mathf.Exp(-(x * x + y * y) / 0.00022f));
            OnDeck(Make(root, "Phone_Cup", cup, soft), cradleX, z, 0.001f);
        }
        // 훅 스위치
        var hook = new Geo();
        Slab(hook, 0.0055f, 0.0035f, 0.002f, 0.0012f, -0.004f, (x, y) => 0.0060f);
        OnDeck(Make(root, "Phone_Hook", hook, key), cradleX, 0.036f, 0.001f);

        // 액정: 테두리와 화면
        float padX = 0.032f;
        var bezel = new Geo();
        Slab(bezel, 0.046f, 0.0165f, 0.004f, 0.0016f, -0.006f, (x, y) => 0.0032f);
        OnDeck(Make(root, "Phone_Bezel", bezel, soft), padX, 0.070f, 0.0008f);
        OnDeck(Make(root, "Phone_Lcd", Plate(0.080f, 0.0245f, 0, 0, 512, 156), lcdM), padX, 0.070f, 0.0045f);

        // 숫자 단추 4×3. 글자는 단추마다 한 장
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 3; c++)
            {
                float x = padX - 0.0245f + c * 0.0245f, z = 0.022f - r * 0.0210f;
                var k = new Geo();
                Slab(k, 0.0093f, 0.0071f, 0.0034f, 0.0016f, -0.003f, (a, b) => 0.0042f, 4, 3);
                OnDeck(Make(root, "Phone_Key", k, key), x, z, 0.0012f);
                int i = r * 3 + c;
                OnDeck(Make(root, "Phone_KeyLabel", Plate(0.0150f, 0.0112f, i % 6 * 85, 168 + i / 6 * 64, i % 6 * 85 + 85, 168 + i / 6 * 64 + 64), print), x, z, 0.0012f + 0.0045f);
            }
        // 기능 단추 (액정 아래 네 개)와 빨간 '끊기'
        for (int c = 0; c < 4; c++)
        {
            var k = new Geo();
            Slab(k, 0.0082f, 0.0036f, 0.0030f, 0.0012f, -0.003f, (a, b) => 0.0034f, 4, 3);
            float x = padX - 0.0315f + c * 0.021f;
            OnDeck(Make(root, "Phone_Key", k, c == 3 ? SceneBuilder.Mat("Phone_Red", new Color(0.50f, 0.09f, 0.07f), 0.4f) : soft), x, 0.0435f, 0.0012f);
            OnDeck(Make(root, "Phone_KeyLabel", Plate(0.0150f, 0.0060f, c * 128, 300, c * 128 + 128, 351), print), x, 0.0435f, 0.0012f + 0.0038f);
        }
        // 붙여 둔 비상 연락처 종이, 스피커 구멍
        OnDeck(Make(root, "Phone_Note", Plate(0.066f, 0.0145f, 0, 362, 512, 474), print), padX, -0.0665f, 0.0022f);
        for (int i = 0; i < 5; i++)
        {
            var slot = new Geo();
            Slab(slot, 0.0011f, 0.0075f, 0.001f, 0.0003f, -0.001f, (a, b) => 0.0006f, 3, 2);
            OnDeck(Make(root, "Phone_Slot", slot, soft), padX - 0.010f + i * 0.005f, -0.0855f, 0.0010f);
        }
        // 벨 램프
        var lamp = new Geo();
        Slab(lamp, 0.0065f, 0.0022f, 0.0021f, 0.0015f, -0.002f, (a, b) => 0.0030f, 4, 3);
        var lampGo = Make(root, "Phone_Lamp", lamp, lampM);
        OnDeck(lampGo, padX + 0.036f, 0.0915f, 0.0008f);

        Handset(root, cradleX, body, soft);
        Cord(root, "Phone_Cord", new Vector3(cradleX - 0.004f, 0.037f, -0.100f), new Vector3(-W / 2 - 0.004f, 0.014f, -0.030f), soft, false);
        Cord(root, "Phone_CordOff", new Vector3(0.165f, 0.018f, -0.080f), new Vector3(-W / 2 + 0.02f, 0.010f, -D / 2 - 0.002f), soft, true);
        // 벽으로 가는 전화선 (뒤로)
        var line = new Geo();
        var path = Curve(new[] { new Vector3(0.03f, 0.016f, D / 2 - 0.004f), new Vector3(0.035f, 0.010f, D / 2 + 0.02f), new Vector3(0.06f, 0.004f, D / 2 + 0.06f), new Vector3(0.02f, 0.003f, D / 2 + 0.13f), new Vector3(0.03f, 0.003f, D / 2 + 0.20f) }, 40);
        Sweep(line, path, t => new Vector2(0.0022f, 0.0015f), 8, 1f, Vector3.up);
        Make(root, "Phone_Line", line, soft);

        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            if (r.name.Contains("Label") || r.name == "Phone_Lcd" || r.name == "Phone_Note" || r.name == "Phone_Slot") r.shadowCastingMode = ShadowCastingMode.Off;
        AssetDatabase.SaveAssets();
        return root;
    }

    // 수화기: 양 끝 컵이 아래를 보고 가운데가 휘어 오른 손잡이
    static void Handset(Transform root, float x, Material body, Material soft)
    {
        var h = new GameObject("Phone_Handset").transform;
        h.SetParent(root, false);
        float z = 0.001f;
        h.localPosition = new Vector3(x, Deck(z) + 0.0175f, z);
        h.localRotation = Quaternion.Euler(Tilt, 0, 0);

        var g = new Geo();
        var path = new List<Vector3>();
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f * 2f - 1f;                         // -1 (입) ~ 1 (귀)
            path.Add(new Vector3(0, 0.0165f * (1f - t * t) - 0.004f * Mathf.Pow(Mathf.Abs(t), 6f), t * 0.1000f));
        }
        Sweep(g, path, t =>
        {
            float a = Mathf.Abs(t * 2f - 1f), end = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.InverseLerp(0.90f, 1f, a), 2f)));
            float wide = Mathf.SmoothStep(0.0165f, 0.0262f, Mathf.InverseLerp(0.42f, 0.80f, a)), tall = Mathf.Lerp(0.0098f, 0.0125f, Mathf.InverseLerp(0.35f, 0.8f, a));
            return new Vector2(Mathf.Max(0.0005f, wide * end), Mathf.Max(0.0005f, tall * Mathf.Lerp(0.35f, 1f, end)));
        }, 28, 1.75f, Vector3.up);
        Make(h, "Phone_HandsetBody", g, body);
        // 귀·입 컵: 아래로 내민 둥근 통과 구멍판
        foreach (float s in new[] { -1f, 1f })
        {
            var cup = new Geo();
            Slab(cup, 0.0225f, 0.0200f, 0.0180f, 0.0035f, 0f, (a, b) => 0.0135f, 7, 4);
            var go = Make(h, "Phone_HandsetCup", cup, body);
            go.transform.localPosition = new Vector3(0, 0.001f, s * 0.0745f);
            go.transform.localRotation = Quaternion.Euler(180f - s * 5f, 0, 0);
            var pad = new Geo();
            Slab(pad, 0.0165f, 0.0145f, 0.0130f, 0.0006f, 0f, (a, b) => 0.0010f, 6, 2);
            var pg = Make(go.transform, "Phone_HandsetPad", pad, soft);
            pg.transform.localPosition = new Vector3(0, 0.0130f, 0);
            for (int i = 0; i < (s > 0 ? 7 : 3); i++)
            {
                var hole = new Geo();
                Slab(hole, 0.0011f, 0.0011f, 0.0010f, 0.0003f, 0f, (a, b) => 0.0003f, 3, 2);
                var hg = Make(go.transform, "Phone_HandsetHole", hole, body);
                float a0 = i * Mathf.PI / 3f, rr = i == 6 ? 0f : s > 0 ? 0.0065f : 0.0045f;
                hg.transform.localPosition = new Vector3(Mathf.Cos(a0) * rr, 0.0141f, Mathf.Sin(a0) * rr);
            }
        }
        // 줄이 꽂히는 자리
        var plug = new Geo();
        Slab(plug, 0.0050f, 0.0040f, 0.0020f, 0.001f, 0f, (a, b) => 0.0090f, 4, 2);
        var p = Make(h, "Phone_HandsetPlug", plug, soft);
        p.transform.localPosition = new Vector3(0, -0.002f, -0.0960f);
        p.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
    }

    // 꼬인 줄: 늘어진 길을 따라 나선
    static void Cord(Transform root, string name, Vector3 from, Vector3 to, Material m, bool off)
    {
        var keys = off
            ? new[] { from, from + new Vector3(0.004f, -0.004f, -0.035f), new Vector3(0.11f, 0.0075f, -0.155f), new Vector3(0.0f, 0.0075f, -0.160f), new Vector3(-0.06f, 0.0075f, -0.130f), to }
            : new[] { from, from + new Vector3(-0.004f, -0.014f, -0.028f), new Vector3(-0.085f, 0.0075f, -0.150f), new Vector3(-0.140f, 0.0075f, -0.115f), new Vector3(-0.125f, 0.0075f, -0.050f), to };
        var spine = Curve(keys, 60);
        const int turns = 34, per = 10;
        int n = turns * per;
        var path = new List<Vector3>();
        var up = Vector3.up;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, s = t * (spine.Count - 1);
            int a = Mathf.Min((int)s, spine.Count - 2);
            var c = Vector3.Lerp(spine[a], spine[a + 1], s - a);
            var dir = (spine[a + 1] - spine[a]).normalized;
            up = (up - dir * Vector3.Dot(up, dir)).normalized;
            var side = Vector3.Cross(up, dir);
            float r = 0.0048f * Mathf.Clamp01(Mathf.Min(t, 1f - t) * 14f), w = t * turns * Mathf.PI * 2f;
            path.Add(c + (up * Mathf.Sin(w) + side * Mathf.Cos(w)) * r);
        }
        var g = new Geo();
        Sweep(g, path, t => new Vector2(0.00165f, 0.00165f), 6, 1f, Vector3.up);
        Make(root, name, g, m);
    }

    static Material LabelMat(string name, Texture2D tex, float smooth, bool lcd)
    {
        var m = SceneBuilder.Mat(name, Color.white, smooth, lcd ? (Color?)(Color.white * 0.28f) : null);
        m.mainTexture = tex;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (lcd) m.SetTexture("_EmissionMap", tex);
        else if (m.HasProperty("_AlphaClip"))
        {
            // 글자만 남기고 오려 낸다
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
