using UnityEngine;
using UnityEngine.Rendering;
using static StoreShapes;

// 한국 골목의 자잘한 것 (12-09): 전봇대와 전선, 에어컨 실외기, 노란 가스 배관, 주차 금지 고깔, 가게 앞에 쌓아 둔 상자.
// 바깥 순찰의 '평소 모습'이다. 이름 Street_* (조준 이름표는 StoreWorld.Outside.OutsideLabel). 이상현상이 쓰는 자리
// (창문 Window_i, 셔터, 맨홀, 쓰레기 더미, 지켜보는 것들이 서는 왼쪽 유리 앞)는 가리지 않는다.
public static class StoreStreet
{
    public static void Build(Transform root, Transform props)
    {
        var st = new GameObject("Street").transform;
        st.SetParent(root, false);
        var concrete = SceneBuilder.Mat("Street_Pole", new Color(0.46f, 0.45f, 0.43f), 0.15f);
        var metal = SceneBuilder.Mat("Pole_Metal", new Color(0.32f, 0.33f, 0.34f), 0.45f);
        var black = SceneBuilder.Mat("Street_Wire", new Color(0.03f, 0.03f, 0.035f), 0.3f);
        float front = StoreLayout.FrontZ;

        // --- 전봇대: 골목 어귀 연석 앞. 완금 둘, 변압기, 감긴 통신선 뭉치, 발판 못
        var pole = new Vector3(10.4f, 0, OutsideLayout.SidewalkFar - 0.35f);
        var g = new Geo();
        Lathe(g, Prof(0.17f, 0f, 0.16f, 0.4f, 0.115f, 8.6f, 0.0f, 8.62f), 14);
        Make(st, "Street_UtilityPole", g, concrete, pole, Quaternion.identity);
        foreach (float y in new[] { 8.1f, 7.3f })
            SceneBuilder.Box(st, "Street_PoleArm", pole + new Vector3(0, y, 0), new Vector3(0.07f, 0.07f, 1.9f), metal);
        var tr = new Geo();
        Lathe(tr, Prof(0.0f, 0f, 0.21f, 0.02f, 0.22f, 0.55f, 0.16f, 0.62f, 0.0f, 0.63f), 16);
        Make(st, "Street_Transformer", tr, SceneBuilder.Mat("Street_Transformer", new Color(0.36f, 0.38f, 0.39f), 0.35f), pole + new Vector3(-0.34f, 6.3f, 0), Quaternion.identity);
        SceneBuilder.Box(st, "Street_PoleArm", pole + new Vector3(-0.2f, 6.55f, 0), new Vector3(0.4f, 0.05f, 0.06f), metal);
        var coil = new Geo();
        Lathe(coil, Prof(0.19f, 0f, 0.235f, 0.03f, 0.235f, 0.10f, 0.19f, 0.13f), 14);
        Make(st, "Street_WireCoil", coil, black, pole + new Vector3(0, 5.3f, 0), Quaternion.identity);
        SceneBuilder.Box(st, "Street_PoleBand", pole + new Vector3(0, 1.5f, 0), new Vector3(0.31f, 0.9f, 0.31f), StoreExtras.TexMat("Street_PoleBand", "Pole_Band", new Color(0.62f, 0.60f, 0.56f), 0.2f));   // 노랑·검정 띠 자리
        // 전선: 길을 따라 양쪽으로 (가운데가 처진다), 건물로 들어가는 인입선
        foreach (float y in new[] { 8.1f, 7.3f })
            foreach (float dz in new[] { -0.85f, 0f, 0.85f })
            {
                Wire(st, pole + new Vector3(0, y + 0.06f, dz), new Vector3(OutsideLayout.LeftEnd - 8f, y + 0.4f, pole.z + dz), 0.9f, black);
                Wire(st, pole + new Vector3(0, y + 0.06f, dz), new Vector3(OutsideLayout.RightEnd + 8f, y + 0.3f, pole.z + dz), 0.5f, black);
            }
        Wire(st, pole + new Vector3(0, 5.4f, 0), new Vector3(8.2f, 5.6f, front + 0.05f), 0.5f, black);
        Wire(st, pole + new Vector3(0, 5.4f, 0), new Vector3(12.5f, 6.4f, front + 0.05f), 0.4f, black);
        Wire(st, pole + new Vector3(0, 5.35f, 0), new Vector3(-2f, 6.0f, front + 0.05f), 1.1f, black);
        Wire(st, pole + new Vector3(0, 5.3f, 0), new Vector3(6f, 7.4f, OutsideLayout.FarFacade - 0.05f), 0.8f, black);

        // --- 에어컨 실외기: 매장 위 건물 앞벽(창 사이), 오른쪽 옆 건물, 건너편 건물
        Condenser(st, new Vector3(0.2f, 4.25f, front), Vector3.forward);
        Condenser(st, new Vector3(-0.6f, 6.95f, front), Vector3.forward);
        Condenser(st, new Vector3(6.6f, 6.95f, front), Vector3.forward);
        Condenser(st, new Vector3(14f, 3.2f, front), Vector3.forward);
        Condenser(st, new Vector3(11f, 4.3f, OutsideLayout.FarFacade), Vector3.back);
        Condenser(st, new Vector3(-9f, 4.3f, OutsideLayout.FarFacade), Vector3.back);
        Condenser(st, new Vector3(-3f, 7.1f, OutsideLayout.FarFacade), Vector3.back);

        // --- 노란 가스 배관: 오른쪽 옆 건물 앞벽을 타고 올라가 가로로 뻗는다. 계량기 둘
        var gas = SceneBuilder.Mat("Street_GasPipe", new Color(0.78f, 0.62f, 0.1f), 0.35f);
        Pipe(st, "Street_GasPipe", new Vector3(10.2f, 0f, front + 0.07f), new Vector3(10.2f, 5.9f, front + 0.07f), 0.028f, gas);
        Pipe(st, "Street_GasPipe", new Vector3(10.2f, 5.9f, front + 0.07f), new Vector3(17.6f, 5.9f, front + 0.07f), 0.028f, gas);
        Pipe(st, "Street_GasPipe", new Vector3(10.2f, 2.9f, front + 0.07f), new Vector3(11.3f, 2.9f, front + 0.07f), 0.022f, gas);
        Pipe(st, "Street_GasPipe", new Vector3(15f, 5.9f, front + 0.07f), new Vector3(15f, 3.6f, front + 0.07f), 0.022f, gas);
        var meter = SceneBuilder.Mat("Street_GasMeter", new Color(0.62f, 0.64f, 0.62f), 0.4f);
        foreach (float x in new[] { 10.5f, 10.95f })
            SceneBuilder.Box(st, "Street_GasMeter", new Vector3(x, 1.15f, front + 0.12f), new Vector3(0.26f, 0.3f, 0.16f), meter);
        Pipe(st, "Street_GasPipe", new Vector3(10.2f, 1.36f, front + 0.07f), new Vector3(11.1f, 1.36f, front + 0.07f), 0.018f, gas);

        // --- 주차 금지 고깔: 매장 앞 연석과 옆 가게 셔터 앞
        var cone = SceneBuilder.Mat("Street_Cone", new Color(0.86f, 0.3f, 0.08f), 0.3f);
        var band = SceneBuilder.Mat("Street_ConeBand", new Color(0.86f, 0.86f, 0.84f), 0.5f);
        foreach (var p in new[] { new Vector3(-3.6f, 0, 13.15f), new Vector3(5.6f, 0, 13.2f), new Vector3(12.2f, 0, 10.75f), new Vector3(13.9f, 0, 10.7f) })
        {
            var c = new Geo();
            Lathe(c, Prof(0.0f, 0f, 0.17f, 0f, 0.17f, 0.025f, 0.115f, 0.035f, 0.022f, 0.62f, 0.0f, 0.63f), 12);
            var go = Make(st, "Street_Cone", c, cone, p, Quaternion.Euler(0, p.x * 31f, p.x > 13f ? 3f : 0f));
            var b = new Geo();
            Lathe(b, Prof(0.083f, 0.24f, 0.066f, 0.36f), 12);
            Make(go.transform, "Street_Cone", b, band, Vector3.zero, Quaternion.identity).transform.localPosition = Vector3.zero;
        }

        // --- 가게 앞에 쌓아 둔 것: 왼쪽 끝 유리 밑 맥주 상자, 골목 어귀 골판지 상자와 봉투
        var crate = StoreProps.Place(props, "plastic_crate_01", "Crate", new Vector3(-5.45f, 0, front + 0.42f), 4f);
        float ch = crate.GetComponentInChildren<Renderer>().bounds.max.y;
        StoreProps.Place(props, "plastic_crate_01", "Crate", new Vector3(-5.43f, ch, front + 0.43f), -6f);
        StoreProps.Place(props, "plastic_crate_01", "Crate", new Vector3(-5.46f, ch * 2f, front + 0.41f), 2f);
        StoreProps.Place(props, "plastic_crate_01", "Crate", new Vector3(-5.9f, 0, front + 0.45f), 93f);
        StoreProps.Place(props, "cardboard_box_01", "Box", new Vector3(9.9f, 0, 12.55f), 20f);
        StoreProps.Place(props, "cardboard_box_01", "Box", new Vector3(10.55f, 0, 12.4f), -35f);
        StoreProps.Place(props, "trashbag", "Trash", new Vector3(10.9f, 0, 12.95f), 60f);
        StoreProps.Place(props, "trashbag", "Trash", new Vector3(9.75f, 0, 13.0f), 190f);
    }

    // 두 점 사이에 처진 전선 (여섯 토막)
    static void Wire(Transform parent, Vector3 a, Vector3 b, float sag, Material m)
    {
        const int N = 6;
        Vector3 prev = a;
        for (int i = 1; i <= N; i++)
        {
            float t = i / (float)N;
            var p = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
            var go = SceneBuilder.Box(parent, "Street_Wire", (prev + p) / 2f, new Vector3(0.018f, 0.018f, (p - prev).magnitude + 0.01f), m);
            go.transform.rotation = Quaternion.LookRotation(p - prev);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            prev = p;
        }
    }

    static void Pipe(Transform parent, string name, Vector3 a, Vector3 b, float r, Material m)
    {
        var go = SceneBuilder.Prim(parent, name, PrimitiveType.Cylinder, (a + b) / 2f, new Vector3(r * 2f, (b - a).magnitude / 2f, r * 2f), m);
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
    }

    // 벽걸이 실외기: 받침대, 몸통, 둥근 송풍구(어두운 원판과 살), 옆으로 빠지는 배관
    static void Condenser(Transform parent, Vector3 wall, Vector3 n)
    {
        var body = SceneBuilder.Mat("Street_Condenser", new Color(0.72f, 0.71f, 0.66f), 0.3f);
        var dark = SceneBuilder.Mat("Street_CondenserFan", new Color(0.07f, 0.075f, 0.08f), 0.3f);
        var metal = SceneBuilder.Mat("Pole_Metal", new Color(0.32f, 0.33f, 0.34f), 0.45f);
        var t = new GameObject("Street_Condenser").transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(wall, Quaternion.LookRotation(n));
        System.Func<string, Vector3, Vector3, Material, Transform> part = (name, lp, s, m) =>
        {
            var go = SceneBuilder.Box(t, name, Vector3.zero, s, m);
            go.transform.localPosition = lp; go.transform.localRotation = Quaternion.identity;
            return go.transform;
        };
        part("Street_Condenser", new Vector3(0, 0.30f, 0.21f), new Vector3(0.82f, 0.58f, 0.30f), body);
        foreach (float x in new[] { -0.3f, 0.3f })
        {
            part("Street_CondenserBracket", new Vector3(x, -0.01f, 0.2f), new Vector3(0.04f, 0.04f, 0.42f), metal);
            part("Street_CondenserBracket", new Vector3(x, -0.2f, 0.03f), new Vector3(0.04f, 0.4f, 0.04f), metal);
        }
        var fan = SceneBuilder.Prim(t, "Street_CondenserFan", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.46f, 0.006f, 0.46f), dark);
        fan.transform.localPosition = new Vector3(-0.12f, 0.30f, 0.362f); fan.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        for (int i = 0; i < 5; i++)
            part("Street_CondenserGrille", new Vector3(-0.12f, 0.30f - 0.18f + i * 0.09f, 0.37f), new Vector3(0.44f, 0.008f, 0.008f), body);
        part("Street_CondenserPipe", new Vector3(0.46f, 0.2f, 0.1f), new Vector3(0.1f, 0.035f, 0.035f), dark);
        part("Street_CondenserPipe", new Vector3(0.5f, -0.3f, 0.03f), new Vector3(0.03f, 1.0f, 0.03f), dark);
    }
}
